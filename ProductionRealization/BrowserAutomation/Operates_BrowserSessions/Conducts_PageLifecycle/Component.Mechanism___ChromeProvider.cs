// ◆ PuppeteerSharp CDP mechanics over a B1-launched Chrome; the SDK browser, transport and pages stay in this file's
//   private classes behind IChromeProvider and IProviderPage.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using PuppeteerSharp;
using PuppeteerSharp.Transport;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    // [Constraint] One provider, one browser, one control connection. The first Open launches the image through the
    //   received IOwnedProcessControl only (inheritance disabled, a fresh nondefault profile under ProfileRoot,
    //   loopback port 0, about:blank, headless) and reads the endpoint only from that profile's DevToolsActivePort;
    //   then ConnectAsync over this file's own transport. Each Open gets its own browser context and page. Never
    //   LaunchAsync, BrowserFetcher, Node, BrowserURL discovery, reflection or a second CDP engine.
    // [Constraint] One launch attempt per provider: once a launch was submitted, whatever its outcome (refused, failed,
    //   expired, unknown, or a browser later lost), no later Open launches again; those Opens answer Failed
    //   (browser-not-connected) or Closed (browser-lost). A new browser needs a new provider.
    // [Constraint] Lifetime: every SDK task this provider starts (connect, sends, page calls, closes, acks) is held in
    //   one ledger until it actually completes, however late; a result arriving after its call answered is never
    //   published. The transport's receive task is the scheduler's own task, held and joined; the socket is the one
    //   this file created and disposed. Every SDK callback enters and leaves a counted section; Retire answers Done
    //   only when the ledger is empty, no callback runs, the receive task ended, the transport was disposed and every
    //   subscription ended. Disconnect, StopReading or Dispose returning is never taken as that join.
    // [Constraint] Owed (not proved): that no SDK event reaches a handler after the receive task ended. PuppeteerSharp
    //   20.2.5 dispatches received messages through its own queue, and the handlers are never detached, so an event
    //   queued before the disconnect may still enter a handler after Retire counted zero. Such a late callback only
    //   records into retired state: the cast handler is detached and its closed flag stops any enqueue. Proving the
    //   join is left to the Pair.
    // [Constraint] Containment course (a): the root is launched into the scope's own B1 OwnedJob (no breakaway, a
    //   member before it runs, never uncontained), so once a launch was submitted ReadMembership answers Contained and
    //   B1's Retire of the scope is the whole browser's end under the supported launch profile (limit at the
    //   Protocol's coverage Constraint). Open's members are only the B1-launched root. The browser's children are
    //   pinned only by B1, through ObserveContainedMembers on a held task started after each Open and each completed
    //   Navigate, as the scope's exact members for its samplers and retirement; they are never this provider's
    //   session members, so a child's routine exit (a renderer swap, a page close) is not a boundary loss here.
    //   Proof limit: the real-child unit tests launch through a test-owned Job launcher, not B1; the B1 launch route
    //   is owed to the Pair.
    // [Constraint] Every wait reads the received clock: elapsed first, then cancellation; a lapse answers Expired and
    //   a withdrawal leaves the call unsettled (Unknown/CompletionUnknown), its task still held.
    // [Constraint] Admission: every SDK or launch submission, the first of a call and each one after an internal
    //   wait, is preceded by Admitted on the call's own cut and token (elapsed first). Once either has ended nothing
    //   further is submitted: the call answers Expired or Unknown/CompletionUnknown. Owned cleanup (closing a context
    //   or session this call created, ending the connection) still runs after the cut.
    internal sealed class ChromeProvider : IChromeProvider
    {
        private const int DiagnosticCharacters = 2048;
        private static readonly TimeSpan EndpointPoll = TimeSpan.FromMilliseconds(50);
        private static readonly TimeSpan ObservationBudget = TimeSpan.FromSeconds(2);

        private readonly IOwnedProcessControl _processes;
        private readonly IHostObservation _observation;
        private readonly IFrameIngress _ingress;
        private readonly TimeProvider _time;
        private readonly object _gate = new object();
        private readonly List<Task> _pending = new List<Task>();
        private readonly List<SdkPage> _pages = new List<SdkPage>();
        private readonly List<Profile> _profiles = new List<Profile>();
        private int _opens;
        private bool _startingBrowser;
        private bool _removingProfiles;
        private bool _retired;
        private bool _launched;
        private int _disconnectingThread;
        private IBrowser _browser;
        private Task<IBrowser> _connecting;
        private ClientWebSocket _socket;
        private OwnedTransport _transport;
        private Task _receive;
        private readonly CutAttempts _cut = new CutAttempts();
        private IBrowser _cutBrowser;
        private IBrowser _cutLate;
        private OwnedTransport _cutTransport;
        private ClientWebSocket _cutSocket;
        private ProviderDisconnect _disconnect = new ProviderDisconnect(false, null);
        private int _callbacks;
        private int _losses;
        private ProcessRef _root;
        private OwnedScope _scope;
        private Task _observing;

        internal ChromeProvider(IOwnedProcessControl processes, IHostObservation observation, IFrameIngress ingress, TimeProvider time)
        {
            if (processes == null) throw new ArgumentNullException(nameof(processes));
            if (observation == null) throw new ArgumentNullException(nameof(observation));
            if (ingress == null) throw new ArgumentNullException(nameof(ingress));
            if (time == null) throw new ArgumentNullException(nameof(time));
            _processes = processes;
            _observation = observation;
            _ingress = ingress;
            _time = time;
        }

        public ProviderStatus Open(BrowserLaunchTerms launch, OwnedScope scope, SessionRef session, MonotonicCut cut, CancellationToken cancellation, out IProviderPage page, out ImmutableArray<ProcessRef> members, out string providerCode, out ProviderDiagnostics diagnostics)
        {
            diagnostics = new ProviderDiagnostics(ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.NotCollected);
            page = null;
            members = ImmutableArray<ProcessRef>.Empty;
            providerCode = null;
            lock (_gate)
            {
                if (_retired) { providerCode = "provider-retired"; return ProviderStatus.Failed; }
                _opens++;
            }
            try { return OpenAdmitted(launch, scope, session, cut, cancellation, out page, out members, out providerCode, out diagnostics); }
            finally { lock (_gate) _opens--; }
        }

        private ProviderStatus OpenAdmitted(BrowserLaunchTerms launch, OwnedScope scope, SessionRef session, MonotonicCut cut, CancellationToken cancellation, out IProviderPage page, out ImmutableArray<ProcessRef> members, out string providerCode, out ProviderDiagnostics diagnostics)
        {
            diagnostics = new ProviderDiagnostics(ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.NotCollected);
            page = null;
            members = ImmutableArray<ProcessRef>.Empty;
            providerCode = null;
            if (launch == null || scope == null || session == null || string.IsNullOrEmpty(session.SessionId) || string.IsNullOrEmpty(launch.BrowserImage) || string.IsNullOrEmpty(launch.ProfileRoot))
            {
                providerCode = "invalid-launch-terms";
                return ProviderStatus.Failed;
            }
            IBrowser browser;
            bool launched;
            lock (_gate)
            {
                if (_retired)
                {
                    providerCode = "provider-retired";
                    return ProviderStatus.Failed;
                }
                browser = _browser;
                launched = _launched;
            }
            if (browser == null)
            {
                lock (_gate)
                {
                    if (_retired || _startingBrowser) { providerCode = "browser-start-closed"; return ProviderStatus.Failed; }
                    launched = _launched;
                    if (!launched) _startingBrowser = true;
                }
                if (launched)
                {
                    providerCode = Disconnected() ? "browser-lost" : "browser-not-connected";
                    return Disconnected() ? ProviderStatus.Closed : ProviderStatus.Failed;
                }
                ProviderStatus started;
                try { started = Start(launch, scope, cut, cancellation, ref members, out browser, out providerCode); }
                finally { lock (_gate) _startingBrowser = false; }
                if (started != ProviderStatus.Done) return started;
            }
            ProviderStatus opened = OpenPage(browser, launch, session, cut, cancellation, out page, ref providerCode, out diagnostics);
            if (opened == ProviderStatus.Done) ObserveContained(cut);
            return opened;
        }

        // [Constraint] requests every page's stop first (screencast stop, context close). Only the first Retire, and
        //   only within its own cut, lets those requested closes complete before the connection is cut; a zero or
        //   lapsed cut cuts it at once. It never asks the browser to close itself (Browser.close): the process exit is
        //   B1's, and a browser-side close would end the connection in a way this file cannot tell from a crash.
        public ProviderCloseOutcome Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            SdkPage[] pages;
            bool first;
            lock (_gate)
            {
                first = !_retired;
                _retired = true;
                pages = _pages.ToArray();
            }
            foreach (SdkPage owned in pages)
            {
                try { owned.RequestClose(); }
                catch (Exception) { }
            }
            if (first)
            {
                foreach (SdkPage owned in pages)
                {
                    Task close = owned.Closing();
                    if (close != null) Await(close, cut, cancellation);
                }
            }
            DisconnectOwned();
            Ended ended = AwaitQuiet(cut, cancellation);
            int running = Acting();
            if (ended == Ended.Completed && running == 0) return new ProviderCloseOutcome(ProviderStatus.Done, 0);
            if (ended == Ended.Cancelled) return new ProviderCloseOutcome(ProviderStatus.Unknown, running);
            return new ProviderCloseOutcome(ProviderStatus.Expired, running);
        }

        public ProviderDisconnect ReadDisconnect()
        {
            lock (_gate) return _disconnect;
        }

        public ProcessMembership ReadMembership()
        {
            lock (_gate) return _launched ? ProcessMembership.Contained : ProcessMembership.None;
        }

        // [Constraint] asks B1 to pin what the scope's OwnedJob holds now, so the browser's children become the scope's
        //   exact members for its samplers and retirement. It runs on a held task of its own, started once the calling
        //   Open or Navigate was classified, so its time never moves that call's answer or spends its budget; its own
        //   cut is ObservationBudget, never past the calling cut's remainder, admitted elapsed first, and it carries no
        //   operation token. One observation acts at a time: a request while one acts, or after Retire began, starts
        //   none (the next Open or Navigate observes again). Its answer decides nothing here: B1 keeps the pins, and a
        //   lapsed, refused or unknown observation stops nothing.
        private void ObserveContained(MonotonicCut cut)
        {
            TimeSpan remaining = cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp));
            TimeSpan bound = remaining < ObservationBudget ? remaining : ObservationBudget;
            if (bound <= TimeSpan.Zero) return;
            Task observing;
            lock (_gate)
            {
                if (_scope == null || _retired || (_observing != null && !_observing.IsCompleted)) return;
                OwnedScope scope = _scope;
                var own = new MonotonicCut(_time.GetTimestamp(), bound);
                observing = Task.Run(() => Observe(scope, own));
                _observing = observing;
            }
            Own(observing);
        }

        private void Observe(OwnedScope scope, MonotonicCut cut)
        {
            if (Admitted(cut, CancellationToken.None) != Ended.Completed) return;
            _processes.ObserveContainedMembers(scope, cut, CancellationToken.None);
        }

        // [Constraint] the first Open's launch, endpoint and connection under one cut, the root requested into the
        //   scope's OwnedJob. A root created but not published by B1, or an unidentified creation, is never a member,
        //   but it is inside that Job or was never created, so membership is still Contained. A root that exits before
        //   the connection is a Closed Open with its disconnect kept.
        // [Constraint] A successful exclusive leaf creation is retained before launch, including later failed or
        //   withdrawn setup. A refused existing candidate is never owned. Removal is separate from SDK retirement
        //   and requires the complete B1 scope/provider/page-use/operation conjunction supplied by the Lifetime.
        private ProviderStatus Start(BrowserLaunchTerms launch, OwnedScope scope, MonotonicCut cut, CancellationToken cancellation, ref ImmutableArray<ProcessRef> members, out IBrowser browser, out string providerCode)
        {
            browser = null;
            providerCode = null;
            Ended admitted = Admitted(cut, cancellation);
            if (admitted != Ended.Completed) return Unsettled(admitted, "launch-not-admitted", ref providerCode);
            string profile;
            try
            {
                if (!PrepareProfileParent(launch.ProfileRoot, cut, cancellation))
                {
                    admitted = Admitted(cut, cancellation);
                    if (admitted != Ended.Completed) return Unsettled(admitted, "profile-parent-not-admitted", ref providerCode);
                    providerCode = "profile-parent-refused";
                    return ProviderStatus.Failed;
                }
                admitted = Admitted(cut, cancellation);
                if (admitted != Ended.Completed) return Unsettled(admitted, "profile-not-admitted", ref providerCode);
                string leaf = "mega-profile-" + Guid.NewGuid().ToString("N");
                profile = Path.Combine(launch.ProfileRoot, leaf);
                admitted = Admitted(cut, cancellation);
                if (admitted != Ended.Completed) return Unsettled(admitted, "profile-not-admitted", ref providerCode);
                if (!CreateDirectory(profile, IntPtr.Zero))
                {
                    providerCode = Marshal.GetLastWin32Error() == 183 ? "profile-not-fresh" : "profile-create-refused";
                    return ProviderStatus.Failed;
                }
                lock (_gate) _profiles.Add(new Profile(profile, launch.ProfileRoot, leaf));
            }
            catch (Exception failure)
            {
                providerCode = "profile:" + Describe(failure);
                return ProviderStatus.Failed;
            }
            admitted = Admitted(cut, cancellation);
            if (admitted != Ended.Completed) return Unsettled(admitted, "launch-not-admitted", ref providerCode);
            lock (_gate)
            {
                if (_retired) { providerCode = "provider-retired"; return ProviderStatus.Failed; }
                _launched = true;
                _scope = scope;
            }
            LaunchResult result = _processes.Launch(new LaunchRequest(scope, launch.BrowserImage, Arguments(launch, profile), ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.Disabled, ProcessContainment.OwnedJob, cut), cancellation);
            if (result == null)
            {
                providerCode = "launch:none";
                return ProviderStatus.Unknown;
            }
            providerCode = "launch:" + result.Status.ToString();
            if (result.Status != LaunchStatus.Launched || result.Process == null)
            {
                if (result.Status == LaunchStatus.Failed) providerCode += ":" + result.Win32Error.ToString(CultureInfo.InvariantCulture);
                if (result.Status == LaunchStatus.Refused) providerCode += ":" + result.Refusal.ToString();
                if (result.Status == LaunchStatus.Failed || result.Status == LaunchStatus.Refused) return ProviderStatus.Failed;
                return result.Status == LaunchStatus.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown;
            }
            lock (_gate) _root = result.Process;
            members = ImmutableArray.Create(result.Process);
            string endpoint;
            ProviderStatus found = ReadEndpoint(profile, result.Process, cut, cancellation, out endpoint, out providerCode);
            if (found != ProviderStatus.Done) return found;
            return Connect(endpoint, cut, cancellation, out browser, out providerCode);
        }

        public ImmutableArray<BrowserProfileCleanup> ReadProfiles()
        {
            lock (_gate)
            {
                var facts = new BrowserProfileCleanup[_profiles.Count];
                for (int at = 0; at < facts.Length; at++) facts[at] = _profiles[at].Fact;
                return ImmutableArray.Create(facts);
            }
        }

        public ImmutableArray<BrowserProfileCleanup> RemoveOwnedProfiles()
        {
            Profile[] profiles;
            lock (_gate)
            {
                if (_removingProfiles || !_retired || _opens != 0) return ReadProfiles();
                _removingProfiles = true;
                profiles = _profiles.ToArray();
            }
            try
            {
                foreach (Profile profile in profiles)
                {
                    lock (_gate)
                        if (profile.Fact.Status != BrowserProfileCleanupStatus.Pending) continue;
                    BrowserProfileCleanup fact = RemoveProfile(profile);
                    lock (_gate) profile.Fact = fact;
                }
            }
            finally { lock (_gate) _removingProfiles = false; }
            return ReadProfiles();
        }

        // [Constraint] Ordinary protected local storage, as TemporaryFrames: observed reparse points are refused;
        //   a swap between the check and native call is a disclosed platform limit. Only the recorded direct child
        //   is deleted. Neither the shared parent nor discovered/refused/old leaves are cleanup targets.
        private static BrowserProfileCleanup RemoveProfile(Profile profile)
        {
            try
            {
                if (!PlainChain(profile.Parent)) return ProfileFact(profile, BrowserProfileCleanupStatus.Retained, "parent-unavailable");
                FileAttributes attributes;
                if (AbsentBelow(profile.Path, out attributes)) return ProfileFact(profile, BrowserProfileCleanupStatus.AlreadyAbsent, null);
                if ((attributes & FileAttributes.Directory) == 0 || (attributes & FileAttributes.ReparsePoint) != 0 || !PlainTree(profile.Path))
                    return ProfileFact(profile, BrowserProfileCleanupStatus.Retained, "tree-refused");
                Directory.Delete(profile.Path, true);
                if (PlainChain(profile.Parent) && AbsentBelow(profile.Path, out attributes))
                    return ProfileFact(profile, BrowserProfileCleanupStatus.Removed, null);
                return ProfileFact(profile, BrowserProfileCleanupStatus.Retained, "absence-unestablished");
            }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException || failure is System.Security.SecurityException || failure is ArgumentException || failure is NotSupportedException)
            {
                return ProfileFact(profile, BrowserProfileCleanupStatus.Retained, "filesystem-refused");
            }
        }

        private static BrowserProfileCleanup ProfileFact(Profile profile, BrowserProfileCleanupStatus status, string reason)
        { return new BrowserProfileCleanup(profile.Leaf, status, reason); }

        private bool PrepareProfileParent(string root, MonotonicCut cut, CancellationToken cancellation)
        {
            if (Admitted(cut, cancellation) != Ended.Completed) return false;
            if (string.IsNullOrEmpty(root) || !Path.IsPathRooted(root) || !string.Equals(Path.GetFullPath(root).TrimEnd('\\'), root.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return false;
            string volume = Path.GetPathRoot(root);
            if (volume == null || volume.Length != 3 || volume[1] != ':') return false;
            if (Admitted(cut, cancellation) != Ended.Completed) return false;
            DriveType kind = new DriveInfo(volume).DriveType;
            if (kind != DriveType.Fixed && kind != DriveType.Removable && kind != DriveType.Ram) return false;
            string parent = Path.GetDirectoryName(root.TrimEnd('\\'));
            if (!SetupPlainChain(parent, cut, cancellation)) return false;
            FileAttributes attributes;
            if (Admitted(cut, cancellation) != Ended.Completed) return false;
            if (AbsentBelow(root, out attributes))
            {
                if (Admitted(cut, cancellation) != Ended.Completed) return false;
                if (!CreateDirectory(root, IntPtr.Zero) && Marshal.GetLastWin32Error() != 183) return false;
            }
            return SetupPlainChain(root, cut, cancellation);
        }

        // [Constraint] Each setup query has the same original cut/token. A prior admitted call may finish late;
        //   that return never authorizes a subsequent query or mutation. Cleanup uses its own separate course.
        private bool SetupPlainChain(string path, MonotonicCut cut, CancellationToken cancellation)
        {
            if (string.IsNullOrEmpty(path) || Admitted(cut, cancellation) != Ended.Completed) return false;
            for (string at = Path.GetFullPath(path); !string.IsNullOrEmpty(at); at = Path.GetDirectoryName(at))
            {
                if (Admitted(cut, cancellation) != Ended.Completed) return false;
                FileAttributes attributes = File.GetAttributes(at);
                if ((attributes & FileAttributes.Directory) == 0 || (attributes & FileAttributes.ReparsePoint) != 0) return false;
            }
            return true;
        }

        private static bool PlainChain(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string full = Path.GetFullPath(path);
            for (string at = full; !string.IsNullOrEmpty(at); at = Path.GetDirectoryName(at))
            {
                FileAttributes attributes = File.GetAttributes(at);
                if ((attributes & FileAttributes.Directory) == 0 || (attributes & FileAttributes.ReparsePoint) != 0) return false;
            }
            return true;
        }

        private static bool PlainTree(string root)
        {
            var pending = new Stack<string>();
            pending.Push(root);
            while (pending.Count != 0)
            {
                foreach (string entry in Directory.EnumerateFileSystemEntries(pending.Pop()))
                {
                    FileAttributes attributes = File.GetAttributes(entry);
                    if ((attributes & FileAttributes.ReparsePoint) != 0) return false;
                    if ((attributes & FileAttributes.Directory) != 0) pending.Push(entry);
                }
            }
            return true;
        }

        // [Constraint] The caller first established the parent reachable. Only an actual not-found response is
        //   absence; denied/unavailable/failed queries throw and become Retained, never Directory.Exists false.
        private static bool AbsentBelow(string path, out FileAttributes attributes)
        {
            attributes = default(FileAttributes);
            try { attributes = File.GetAttributes(path); return false; }
            catch (FileNotFoundException) { return true; }
            catch (DirectoryNotFoundException) { return true; }
        }

        private sealed class Profile
        {
            internal Profile(string path, string parent, string leaf)
            { Path = path; Parent = parent; Leaf = leaf; Fact = new BrowserProfileCleanup(leaf, BrowserProfileCleanupStatus.Pending, null); }
            internal readonly string Path;
            internal readonly string Parent;
            internal readonly string Leaf;
            internal BrowserProfileCleanup Fact;
        }

        [DllImport("kernel32.dll", EntryPoint = "CreateDirectoryW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CreateDirectory(string pathName, IntPtr securityAttributes);

        private static ImmutableArray<string> Arguments(BrowserLaunchTerms launch, string profile)
        {
            return ImmutableArray.Create(
                "--user-data-dir=" + profile,
                "--remote-debugging-port=0",
                "--headless=new",
                "--no-first-run",
                "--no-default-browser-check",
                "--disable-background-networking",
                "--disable-component-update",
                "--disable-sync",
                "--disable-default-apps",
                "--disable-extensions",
                "--disable-domain-reliability",
                "--disable-client-side-phishing-detection",
                "--no-pings",
                "--metrics-recording-only",
                "--disable-features=Translate,OptimizationHints,MediaRouter,AutofillServerCommunication",
                "--window-size=" + launch.ViewportWidth.ToString(CultureInfo.InvariantCulture) + "," + launch.ViewportHeight.ToString(CultureInfo.InvariantCulture),
                "about:blank");
        }

        // [Constraint] DevToolsActivePort of the owned profile: its port line and browser path line, loopback only.
        private ProviderStatus ReadEndpoint(string profile, ProcessRef root, MonotonicCut cut, CancellationToken cancellation, out string endpoint, out string providerCode)
        {
            endpoint = null;
            providerCode = null;
            string file = Path.Combine(profile, "DevToolsActivePort");
            while (true)
            {
                CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                if (end == CutEnd.Expired)
                {
                    providerCode = "endpoint:expired";
                    return ProviderStatus.Expired;
                }
                if (end == CutEnd.Withdrawn)
                {
                    providerCode = "endpoint:withdrawn";
                    return ProviderStatus.Unknown;
                }
                string[] lines = null;
                try
                {
                    if (File.Exists(file))
                    {
                        Ended admitted = Admitted(cut, cancellation);
                        if (admitted != Ended.Completed) return Unsettled(admitted, "endpoint-not-admitted", ref providerCode);
                        lines = File.ReadAllLines(file);
                    }
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
                int port;
                if (lines != null && lines.Length >= 2 && int.TryParse(lines[0].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out port) && port > 0 && port < 65536 && lines[1].Trim().StartsWith("/devtools/browser/", StringComparison.Ordinal))
                {
                    endpoint = "ws://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture) + lines[1].Trim();
                    return ProviderStatus.Done;
                }
                if (Exited(root, cut, cancellation))
                {
                    RecordDisconnect();
                    providerCode = "browser-exited-before-endpoint";
                    return ProviderStatus.Closed;
                }
                Pause(EndpointPoll, cut, cancellation);
            }
        }

        private bool Exited(ProcessRef root, MonotonicCut cut, CancellationToken cancellation)
        {
            ObserveProcessesResult observed = _observation.ObserveProcesses(new ObserveProcessesRequest(ImmutableArray.Create(root), cut), cancellation);
            if (observed == null || observed.Status != ReadingStatus.Found || observed.Standings.IsDefault) return false;
            foreach (ProcessStanding standing in observed.Standings)
            {
                if (standing != null && standing.State == ProcessState.Exited) return true;
            }
            return false;
        }

        // [Constraint] a connection that completes after its Open answered is never published: Retire disconnects it.
        //   A connection already lost when its handler attaches is recorded as a loss, never missed.
        private ProviderStatus Connect(string endpoint, MonotonicCut cut, CancellationToken cancellation, out IBrowser browser, out string providerCode)
        {
            browser = null;
            providerCode = null;
            Ended admitted = Admitted(cut, cancellation);
            if (admitted != Ended.Completed) return Unsettled(admitted, "connect-not-admitted", ref providerCode);
            var options = new ConnectOptions { BrowserWSEndpoint = endpoint, TransportFactory = CreateTransport, DefaultViewport = null };
            Task<IBrowser> connect = Run(() => Puppeteer.ConnectAsync(options, null));
            lock (_gate) _connecting = connect;
            Ended ended = Await(connect, cut, cancellation);
            lock (_gate)
            {
                if (ended != Ended.Completed || _retired)
                {
                    providerCode = ended == Ended.Completed ? "provider-retired" : "connect:" + ended.ToString();
                    return ended == Ended.Expired ? ProviderStatus.Expired : ended == Ended.Completed ? ProviderStatus.Failed : ProviderStatus.Unknown;
                }
            }
            if (connect.Status != TaskStatus.RanToCompletion || connect.Result == null)
            {
                providerCode = "connect:" + Describe(connect.Exception);
                return Disconnected() ? ProviderStatus.Closed : ProviderStatus.Failed;
            }
            browser = connect.Result;
            browser.Disconnected += OnDisconnected;
            lock (_gate)
            {
                _browser = browser;
                _connecting = null;
            }
            if (!browser.IsConnected) RecordDisconnect();
            providerCode = "connected";
            return ProviderStatus.Done;
        }

        // [Constraint] an Open that does not answer Done leaves nothing open behind it: a context it created is closed
        //   (at once, or when its late creation completes), and a page it already holds is listed and closed through
        //   its own close request, so Retire joins it.
        private ProviderStatus OpenPage(IBrowser browser, BrowserLaunchTerms launch, SessionRef session, MonotonicCut cut, CancellationToken cancellation, out IProviderPage page, ref string providerCode, out ProviderDiagnostics diagnostics)
        {
            diagnostics = new ProviderDiagnostics(ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.NotCollected);
            page = null;
            Ended ended = Admitted(cut, cancellation);
            if (ended != Ended.Completed) return Unsettled(ended, "context-not-admitted", ref providerCode);
            Task<IBrowserContext> context = Run(() => browser.CreateBrowserContextAsync(null));
            ended = Await(context, cut, cancellation);
            if (ended != Ended.Completed)
            {
                Abandon(context);
                return Unsettled(ended, "context", ref providerCode);
            }
            if (context.Status != TaskStatus.RanToCompletion || context.Result == null)
            {
                providerCode = "context:" + Describe(context.Exception);
                return Disconnected() ? ProviderStatus.Closed : ProviderStatus.Failed;
            }
            ended = Admitted(cut, cancellation);
            if (ended != Ended.Completed)
            {
                Abandon(context);
                return Unsettled(ended, "page-not-admitted", ref providerCode);
            }
            Task<IPage> created = Run(() => context.Result.NewPageAsync());
            ended = Await(created, cut, cancellation);
            if (ended != Ended.Completed)
            {
                Abandon(context);
                return Unsettled(ended, "page", ref providerCode);
            }
            if (created.Status != TaskStatus.RanToCompletion || created.Result == null)
            {
                Abandon(context);
                providerCode = "page:" + Describe(created.Exception);
                return Disconnected() ? ProviderStatus.Closed : ProviderStatus.Failed;
            }
            if (Disconnected())
            {
                Abandon(context);
                providerCode = "page:connection-lost-before-attachment";
                return ProviderStatus.Closed;
            }
            var opened = new SdkPage(this, context.Result, created.Result, session);
            bool retired;
            lock (_gate)
            {
                _pages.Add(opened);
                retired = _retired;
            }
            if (retired) return Withdrawn(opened, "provider-retired", ProviderStatus.Failed, ref providerCode, out diagnostics);
            ended = Admitted(cut, cancellation);
            if (ended != Ended.Completed) return Withdrawn(opened, "viewport-not-admitted:" + ended.ToString(), ended == Ended.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown, ref providerCode, out diagnostics);
            Task viewport = Run(() => created.Result.SetViewportAsync(new ViewPortOptions { Width = launch.ViewportWidth, Height = launch.ViewportHeight }));
            ended = Await(viewport, cut, cancellation);
            lock (_gate) retired = _retired;
            if (retired) return Withdrawn(opened, "provider-retired", ProviderStatus.Failed, ref providerCode, out diagnostics);
            if (ended != Ended.Completed) return Withdrawn(opened, "viewport:" + ended.ToString(), ended == Ended.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown, ref providerCode, out diagnostics);
            if (viewport.Status != TaskStatus.RanToCompletion) return Withdrawn(opened, "viewport:" + Describe(viewport.Exception), Disconnected() ? ProviderStatus.Closed : ProviderStatus.Failed, ref providerCode, out diagnostics);
            diagnostics = opened.OpeningDiagnostics();
            page = opened;
            providerCode = "opened";
            return ProviderStatus.Done;
        }

        // [Constraint] owned cleanup of a context created for an Open that did not answer Done; the wait for its
        //   creation and the close request are both held in the ledger.
        private void Abandon(Task<IBrowserContext> context)
        {
            Own(context.ContinueWith(created =>
            {
                if (created.Status == TaskStatus.RanToCompletion && created.Result != null) Run(() => created.Result.CloseAsync());
            }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default));
        }

        private static ProviderStatus Withdrawn(SdkPage opened, string code, ProviderStatus status, ref string providerCode, out ProviderDiagnostics diagnostics)
        {
            opened.RequestClose();
            diagnostics = opened.EndOperationSpan();
            providerCode = code;
            return status;
        }

        // [Constraint] elapsed first, then the token: Completed only while the cut is open and the caller still waits.
        private Ended Admitted(MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return Ended.Expired;
            if (end == CutEnd.Withdrawn) return Ended.Cancelled;
            return Ended.Completed;
        }

        private static ProviderStatus Unsettled(Ended ended, string stage, ref string providerCode)
        {
            providerCode = stage + ":" + ended.ToString();
            return ended == Ended.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown;
        }

        private Task<IConnectionTransport> CreateTransport(Uri url, IConnectionOptions options, CancellationToken cancellation)
        {
            return Run(() => CreateTransportAsync(url, options, cancellation));
        }

        // [Constraint] the socket is created and held here before it connects, so a late or failed connect still
        //   leaves it owned for disposal; the receive loop is started through Schedule and held.
        private async Task<IConnectionTransport> CreateTransportAsync(Uri url, IConnectionOptions options, CancellationToken cancellation)
        {
            var socket = new ClientWebSocket();
            socket.Options.KeepAliveInterval = TimeSpan.Zero;
            lock (_gate) _socket = socket;
            await socket.ConnectAsync(url, cancellation).ConfigureAwait(false);
            var transport = new OwnedTransport(socket, Schedule, options == null || options.EnqueueTransportMessages);
            lock (_gate) _transport = transport;
            return transport;
        }

        private void Schedule(Func<CancellationToken, Task> receive, CancellationToken cancellation)
        {
            Task loop = Task.Run(() => receive(cancellation));
            lock (_gate) _receive = loop;
            Own(loop);
        }

        // [Constraint] the browser disconnects its connection; the transport this file created is then disposed
        //   too, so the socket's own disposal is this file's act. PuppeteerSharp 20.2.5's own disposal waits without
        //   bound for the message handler or socket send it is running (TaskQueue.Dispose), so the cut runs on a held
        //   task of its own, never on the caller's thread: Retire stays bounded by its cut and counts the cut as
        //   acting. One cut attempt runs at a time (CutAttempts); a later call starts another for an object the last
        //   one did not cover, or again after an attempt that threw. A browser stop (B1's kill) that closes the
        //   connection before this cut does is not this file's own disconnect and is recorded as a loss.
        private void DisconnectOwned()
        {
            Task cutting;
            lock (_gate)
            {
                IBrowser late = _connecting != null && _connecting.Status == TaskStatus.RanToCompletion && _connecting.Result != null && !ReferenceEquals(_connecting.Result, _browser) ? _connecting.Result : null;
                // [Constraint] With no acquired SDK/transport object there is no disposal task to schedule;
                //   synchronous setup remains a separate quiet predicate, never a fabricated callback count.
                if (_browser == null && late == null && _transport == null && _socket == null) return;
                bool fresh = !ReferenceEquals(_browser, _cutBrowser) || !ReferenceEquals(late, _cutLate) || !ReferenceEquals(_transport, _cutTransport) || !ReferenceEquals(_socket, _cutSocket);
                if (!_cut.TryBegin(fresh)) return;
                IBrowser browser = _browser;
                OwnedTransport transport = _transport;
                ClientWebSocket socket = _socket;
                _cutBrowser = browser;
                _cutLate = late;
                _cutTransport = transport;
                _cutSocket = socket;
                cutting = Task.Run(() => Attempt(browser, late, transport, socket));
            }
            Own(cutting);
        }

        // [Constraint] one held cut attempt; its outcome reaches CutAttempts before the task completes, so the ledger
        //   never empties ahead of a recorded throw.
        private void Attempt(IBrowser browser, IBrowser late, OwnedTransport transport, ClientWebSocket socket)
        {
            try
            {
                Cut(browser, late, transport, socket);
            }
            catch (Exception failure)
            {
                _cut.Ended(Describe(failure));
                return;
            }
            _cut.Ended(null);
        }

        // [Constraint] every step runs even when an earlier one threw; the first failure is then thrown.
        private void Cut(IBrowser browser, IBrowser late, OwnedTransport transport, ClientWebSocket socket)
        {
            Exception failure = null;
            if (late != null) failure = Quietly(late);
            if (browser != null)
            {
                Exception disconnect = Quietly(browser);
                failure = failure ?? disconnect;
            }
            try
            {
                if (transport != null) transport.Dispose();
                else if (socket != null) socket.Dispose();
            }
            catch (Exception thrown)
            {
                failure = failure ?? thrown;
            }
            if (failure != null) throw failure;
        }

        // [Constraint] this provider's own disconnect request. PuppeteerSharp 20.2.5 raises the browser's Disconnected
        //   synchronously inside Disconnect when that call is the one that closes the connection (and no Browser.close
        //   is pending), so only an event raised on this thread while this call runs is this file's own. Answers what
        //   Disconnect threw, or null when it returned.
        private Exception Quietly(IBrowser browser)
        {
            int thread = Environment.CurrentManagedThreadId;
            lock (_gate) _disconnectingThread = thread;
            try
            {
                browser.Disconnect();
                return null;
            }
            catch (Exception failure)
            {
                return failure;
            }
            finally
            {
                lock (_gate)
                {
                    if (_disconnectingThread == thread) _disconnectingThread = 0;
                }
            }
        }

        // [Constraint] quiet: the ledger is empty, no callback runs, the receive task ended, the transport (or an
        //   unconnected socket) was disposed, the last cut attempt did not throw, and a connection still being made
        //   has completed.
        private int Acting()
        {
            lock (_gate)
            {
                int acting = _pending.Count + _callbacks;
                if (_cut.Faulted) acting++;
                if (_receive != null && !_receive.IsCompleted) acting++;
                if (_transport != null && !_transport.Disposed) acting++;
                if (_transport == null && _socket != null && _socket.State != WebSocketState.Closed && _socket.State != WebSocketState.Aborted && _socket.State != WebSocketState.None) acting++;
                if (_connecting != null && !_connecting.IsCompleted) acting++;
                foreach (SdkPage page in _pages) acting += page.ActingLocked();
                return acting;
            }
        }

        private int SetupsActing()
        {
            lock (_gate) return _opens;
        }

        // [Constraint] Retire drives every page's subscription end itself (no Unsubscribe or Close need come first):
        //   each pass ends a reservation that became quiet before counting what still acts.
        private Ended AwaitQuiet(MonotonicCut cut, CancellationToken cancellation)
        {
            while (true)
            {
                SdkPage[] pages;
                lock (_gate) pages = _pages.ToArray();
                foreach (SdkPage page in pages) page.TryEndCast();
                if (Acting() == 0 && SetupsActing() == 0) return Ended.Completed;
                CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                if (end == CutEnd.Expired) return Ended.Expired;
                if (end == CutEnd.Withdrawn) return Ended.Cancelled;
                DisconnectOwned();
                Pause(EndpointPoll, cut, cancellation);
            }
        }

        // [Constraint] starts an SDK call and holds its task in the ledger until it completes; a synchronous throw
        //   becomes that task's fault.
        private Task Run(Func<Task> start)
        {
            Task task;
            try
            {
                task = start() ?? Task.FromResult(true);
            }
            catch (Exception failure)
            {
                var faulted = new TaskCompletionSource<bool>();
                faulted.SetException(failure);
                task = faulted.Task;
            }
            Own(task);
            return task;
        }

        private Task<T> Run<T>(Func<Task<T>> start)
        {
            Task<T> task;
            try
            {
                task = start();
                if (task == null)
                {
                    var missing = new TaskCompletionSource<T>();
                    missing.SetException(new InvalidOperationException("the SDK returned no task"));
                    task = missing.Task;
                }
            }
            catch (Exception failure)
            {
                var faulted = new TaskCompletionSource<T>();
                faulted.SetException(failure);
                task = faulted.Task;
            }
            Own(task);
            return task;
        }

        private void Own(Task task)
        {
            lock (_gate)
            {
                if (task.IsCompleted) return;
                _pending.Add(task);
            }
            task.ContinueWith(Settled, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }

        private void Settled(Task task)
        {
            lock (_gate) _pending.Remove(task);
        }

        // [Constraint] waits for the task, the cut's lapse on the received clock or the caller's withdrawal; elapsed
        //   is read first after every wake.
        private Ended Await(Task task, MonotonicCut cut, CancellationToken cancellation)
        {
            while (true)
            {
                if (task.IsCompleted) return Ended.Completed;
                CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                if (end == CutEnd.Expired) return Ended.Expired;
                if (end == CutEnd.Withdrawn) return Ended.Cancelled;
                TimeSpan remaining = cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp));
                var lapse = new TaskCompletionSource<bool>();
                using (ITimer wake = _time.CreateTimer(state => ((TaskCompletionSource<bool>)state).TrySetResult(true), lapse, MonotonicCut.ArmInterval(remaining), Timeout.InfiniteTimeSpan))
                {
                    try
                    {
                        Task.WaitAny(new[] { task, lapse.Task }, cancellation);
                    }
                    catch (OperationCanceledException)
                    {
                    }
                }
            }
        }

        private void Pause(TimeSpan interval, MonotonicCut cut, CancellationToken cancellation)
        {
            TimeSpan remaining = cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp));
            TimeSpan due = interval < remaining ? interval : remaining;
            if (due <= TimeSpan.Zero) return;
            var lapse = new TaskCompletionSource<bool>();
            using (ITimer wake = _time.CreateTimer(state => ((TaskCompletionSource<bool>)state).TrySetResult(true), lapse, MonotonicCut.ArmInterval(due), Timeout.InfiniteTimeSpan))
            {
                try
                {
                    lapse.Task.Wait(cancellation);
                }
                catch (OperationCanceledException)
                {
                }
            }
        }

        private bool Disconnected()
        {
            lock (_gate) return _disconnect.Disconnected;
        }

        // [Constraint] Only the disconnect this provider's own Disconnect call actually raised (on its thread, inside
        //   that call) is known as its own and is not a loss. Every other disconnect is recorded, whenever it arrives,
        //   Retire included: a crash, a kill or a broken socket after retirement began, an event raised on another
        //   thread, or one whose cause cannot be told; never "no loss" because Retire was acting.
        private void OnDisconnected(object sender, EventArgs args)
        {
            if (!EnterCallback()) return;
            try
            {
                bool own;
                lock (_gate) own = _disconnectingThread != 0 && _disconnectingThread == Environment.CurrentManagedThreadId;
                if (!own) RecordDisconnect();
            }
            finally
            {
                ExitCallback();
            }
        }

        // [Constraint] the first control-connection loss only, with this box's receipt reading (null when unread).
        private void RecordDisconnect()
        {
            ClockReading reading = _observation.ReadClock();
            lock (_gate)
            {
                _losses++;
                if (!_disconnect.Disconnected) _disconnect = new ProviderDisconnect(true, reading == null ? null : reading.Observed);
            }
        }

        private bool EnterCallback()
        {
            lock (_gate)
            {
                _callbacks++;
                return true;
            }
        }

        private void ExitCallback()
        {
            lock (_gate) _callbacks--;
        }

        private int Losses()
        {
            lock (_gate) return _losses;
        }

        // [Constraint] a fixed category for a provider code, never free text from the SDK or the page.
        private static string Describe(Exception failure)
        {
            Exception inner = Unwrap(failure);
            if (inner == null) return "unknown";
            if (inner is TargetClosedException) return "target-closed";
            if (inner is NavigationException) return "navigation";
            if (inner is SelectorException) return "selector";
            if (inner is EvaluationFailedException) return "evaluation";
            if (inner is TimeoutException) return "timeout";
            if (inner is WebSocketException) return "websocket";
            if (inner is OperationCanceledException) return "cancelled";
            if (inner is ObjectDisposedException) return "disposed";
            if (inner is IOException) return "io";
            if (inner is UnauthorizedAccessException) return "access";
            if (inner is PuppeteerException) return "puppeteer";
            return "other";
        }

        private static Exception Unwrap(Exception failure)
        {
            var aggregate = failure as AggregateException;
            while (aggregate != null && aggregate.InnerExceptions.Count == 1)
            {
                failure = aggregate.InnerExceptions[0];
                aggregate = failure as AggregateException;
            }
            return failure;
        }

        // [Constraint] Framework 4.7.2 exposes a char-array slice, not a string slice. Bounded scratch and
        //   surrogate-safe block boundaries preserve the existing Encoding.UTF8 count without copying the tail.
        private static int CountOmittedUtf8(string text, int start)
        {
            var block = new char[256];
            int total = 0;
            while (start < text.Length)
            {
                int count = Math.Min(block.Length, text.Length - start);
                if (start + count < text.Length && char.IsHighSurrogate(text[start + count - 1]) && char.IsLowSurrogate(text[start + count])) count--;
                text.CopyTo(start, block, 0, count);
                total = checked(total + Encoding.UTF8.GetByteCount(block, 0, count));
                start += count;
            }
            return total;
        }

        // [Constraint] the bounded text a diagnostic keeps and the UTF-8 bytes it omits.
        private static string Bounded(string text, out int omittedBytes)
        {
            omittedBytes = 0;
            if (text == null) return null;
            if (text.Length <= DiagnosticCharacters) return text;
            omittedBytes = CountOmittedUtf8(text, DiagnosticCharacters);
            return text.Substring(0, DiagnosticCharacters);
        }

        // [Constraint] a JPEG's pixel size from its first start-of-frame marker; 0 x 0 when none is found.
        private static void JpegSize(byte[] jpeg, out int width, out int height)
        {
            width = 0;
            height = 0;
            if (jpeg == null || jpeg.Length < 4 || jpeg[0] != 0xFF || jpeg[1] != 0xD8) return;
            int at = 2;
            while (at + 4 <= jpeg.Length)
            {
                if (jpeg[at] != 0xFF)
                {
                    at++;
                    continue;
                }
                byte marker = jpeg[at + 1];
                if (marker == 0xFF)
                {
                    at++;
                    continue;
                }
                if (marker == 0xD8 || marker == 0x01 || marker >= 0xD0 && marker <= 0xD7)
                {
                    at += 2;
                    continue;
                }
                int length = (jpeg[at + 2] << 8) | jpeg[at + 3];
                bool frame = marker >= 0xC0 && marker <= 0xCF && marker != 0xC4 && marker != 0xC8 && marker != 0xCC;
                if (frame && at + 8 < jpeg.Length)
                {
                    height = (jpeg[at + 5] << 8) | jpeg[at + 6];
                    width = (jpeg[at + 7] << 8) | jpeg[at + 8];
                    return;
                }
                if (length < 2) return;
                at += 2 + length;
            }
        }

        private enum Ended { Completed, Expired, Cancelled }

        // [Constraint] the protected transport constructor with this file's scheduler: the socket and receive task
        //   stay held by the provider; Disposed records that this transport's own disposal actually ran.
        private sealed class OwnedTransport : WebSocketTransport
        {
            private int _disposed;

            internal OwnedTransport(WebSocket socket, TransportTaskScheduler scheduler, bool queueRequests) : base(socket, scheduler, queueRequests)
            {
            }

            internal bool Disposed { get { return Volatile.Read(ref _disposed) != 0; } }

            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);
                Interlocked.Exchange(ref _disposed, 1);
            }
        }

        // [Constraint] Holds the SDK context and page objects for one session. Its callbacks only record (console and
        //   page-error and actual server-error response entries, the page's closure, each with its receipt reading) or
        //   enqueue into ingress; the screencast callback also submits that frame's ack, held in the ledger. None calls
        //   back into the Protocol.
        // [Constraint] a call that returned unsettled (Expired or withdrawn) keeps its SDK task held; the next Execute
        //   or Observe on this page waits for it within its own cut and dispatches nothing while it acts (answering
        //   Expired or CompletionUnknown), then is re-admitted on its own cut and token before it dispatches. Close
        //   never waits for it: closing the context is how it is stopped. No call registers on an operation token
        //   beyond its own return.
        // [Constraint] diagnostics: finite independent console/page-error and server-error windows. Console byte
        //   quota is stored UTF16 Kind+Message bytes; each entry's OmittedBytes remains UTF8. Polls renew neither
        //   quota. Idle console text is discarded; only marked HTTP windows carry into the next line. No final
        //   undrained idle/crash tail is claimed durable. Each call returns entries since its previous cursor.
        // [Constraint] console and page-error entries since the operation's BeginOperationSpan, each call
        //   returning those received since the previous call; Collection is Observed when the page and connection
        //   stayed attached through the call's span, Interrupted when a loss or closure fell inside it, NotCollected
        //   when nothing was attached.
        // [Constraint] closure: the page's first Close or crash (Error) event is kept with its receipt reading. It is
        //   left out only when it is a Close event that arrived while Mega's own Close acted and that Close then
        //   answered Done (the completion of Mega's own close). A crash is never left out, whenever it arrives.
        private sealed class SdkPage : IProviderPage
        {
            private readonly ChromeProvider _owner;
            private readonly IBrowserContext _context;
            private readonly IPage _page;
            private readonly List<DiagnosticEntry> _entries = new List<DiagnosticEntry>();
            private int _cursor;
            private int _spanLosses;
            private int _operationLosses;
            private bool _operationAttached;
            private bool _operationEverAttached;
            private readonly SessionRef _diagnosticSession;
            private readonly BrowserDiagnosticWindow _diagnosticWindow;
            private long _windowOrdinal;
            private long _responseOrdinal;
            private string _association;
            private int _httpCallbacks;
            private int _consoleCallbacks;
            private bool _httpAttached;
            private bool _windowAttachedAtStart;
            private bool _identityExact = true;
            private const string HttpResponseKind = "mega.http.response.v1";
            private const string HttpCollectionKind = "mega.http.collection.v1";
            private const string ConsoleOmissionKind = "mega.diagnostics.omitted.v1";
            private bool _attached = true;
            private ProviderPageClosure _closure = new ProviderPageClosure(false, null);
            private bool _closing;
            private bool _closureDuringOwnClose;
            private bool _crashed;
            private Task _close;
            private SessionRef _session;
            private FrameBounds _bounds;
            private ICDPSession _cast;
            private bool _reserved;
            private bool _castClosed;
            private bool _ended;
            private bool _subscribing;
            private bool _starting;
            private int _castCallbacks;
            private Task _castStop;
            private Task _castDetach;
            private Task _unsettled;

            internal SdkPage(ChromeProvider owner, IBrowserContext context, IPage page, SessionRef session)
            {
                _owner = owner;
                _context = context;
                _page = page;
                _diagnosticSession = session;
                _diagnosticWindow = new BrowserDiagnosticWindow();
                StartDiagnosticWindow("establish", HttpTime());
                page.Response += OnResponse;
                page.Console += OnConsole;
                page.PageError += OnPageError;
                page.Close += OnClose;
                page.Error += OnCrash;
                _httpAttached = true;
                _operationEverAttached = true;
                _spanLosses = owner.Losses();
                _operationLosses = _spanLosses;
                // [Constraint] page attachment occurs after establishment began.
                _operationAttached = false;
            }

            public ProviderOperationOutcome Execute(CommandIntent intent, string authoredTarget, string value, MonotonicCut cut, CancellationToken cancellation)
            {
                ProviderOperationStatus lost = Lost();
                if (lost != ProviderOperationStatus.Completed) return Outcome(lost, false, "lost-before-call");
                ProviderOperationStatus previous = AwaitPrevious(cut, cancellation);
                if (previous != ProviderOperationStatus.Completed) return Outcome(previous, false, "previous-call-acting");
                ProviderOperationStatus admitted = Admitted(cut, cancellation);
                if (admitted != ProviderOperationStatus.Completed) return Outcome(admitted, false, "not-admitted");
                Task call;
                switch (intent)
                {
                    case CommandIntent.Navigate:
                        int timeout = Milliseconds(cut);
                        call = _owner.Run(() => _page.GoToAsync(authoredTarget, new NavigationOptions { Timeout = timeout, WaitUntil = new[] { WaitUntilNavigation.Load } }));
                        break;
                    case CommandIntent.ActivateTarget:
                        call = _owner.Run(() => _page.ClickAsync(authoredTarget, null));
                        break;
                    case CommandIntent.EnterText:
                        call = _owner.Run(() => _page.TypeAsync(authoredTarget, value ?? "", null));
                        break;
                    case CommandIntent.SelectOption:
                        call = _owner.Run(() => _page.SelectAsync(authoredTarget, new[] { value ?? "" }));
                        break;
                    case CommandIntent.ConfigureViewport:
                        int width;
                        int height;
                        if (!Viewport(value, out width, out height)) return Outcome(ProviderOperationStatus.Failed, false, "viewport:invalid");
                        call = _owner.Run(() => _page.SetViewportAsync(new ViewPortOptions { Width = width, Height = height }));
                        break;
                    default:
                        return Outcome(ProviderOperationStatus.Failed, false, "unsupported:" + intent.ToString());
                }
                Ended ended = _owner.Await(call, cut, cancellation);
                if (ended != Ended.Completed) Unsettled(call);
                if (ended == Ended.Expired) return Outcome(ProviderOperationStatus.Expired, false, "call:Expired");
                if (ended == Ended.Cancelled) return Outcome(ProviderOperationStatus.CompletionUnknown, false, "call:Cancelled");
                if (call.Status == TaskStatus.RanToCompletion)
                {
                    if (intent == CommandIntent.Navigate) _owner.ObserveContained(cut);
                    return Outcome(ProviderOperationStatus.Completed, true, "completed");
                }
                return Outcome(Classify(call.Exception, cut), false, "call:" + Describe(call.Exception));
            }

            // [Constraint] A read observes exactly one target. Text is raw textContent; value is only the native
            //   INPUT/SELECT/TEXTAREA value. Neither null nor an unreadable getter becomes an empty string. A table
            //   is HTML TABLE or role=table, with exactly one all-header row, scoped rows/cells belonging to that
            //   closest table/row, equal widths and span attributes absent or exactly literal 1. Header names and
            //   keys are ordinal raw text. Data-row ordinals are zero-based in scoped DOM row order, header excluded.
            //   Only key cells are scanned across data rows; only the unique selected row's requested cells are read.
            //   No expected value reaches this mechanism, and an evaluation/getter failure is unknown, not absence.
            public ProviderObservation Observe(BrowserReadSelection selection, string authoredTarget, MonotonicCut cut, CancellationToken cancellation)
            {
                ProviderOperationStatus lost = Lost();
                if (lost != ProviderOperationStatus.Completed) return Observation(lost, ImmutableArray<CommandDetail>.Empty);
                if (selection == null || selection.Kind == BrowserReadKind.None || selection.Columns.IsDefault) return Observation(ProviderOperationStatus.Failed, ImmutableArray<CommandDetail>.Empty, "read:unsupported-selection");
                ProviderOperationStatus previous = AwaitPrevious(cut, cancellation);
                if (previous != ProviderOperationStatus.Completed) return Observation(previous, ImmutableArray<CommandDetail>.Empty);
                ProviderOperationStatus admitted = Admitted(cut, cancellation);
                if (admitted != ProviderOperationStatus.Completed) return Observation(admitted, ImmutableArray<CommandDetail>.Empty);
                const string script = @"(target, kind, keyColumn, rowKey, columns) => {
                    const answer = (Code, Row = -1, Values = []) => ({Code, Row, Values});
                    const text = cell => { const value = cell.textContent; if (typeof value !== 'string') throw new Error('unreadable'); return value; };
                    try {
                        const targets = document.querySelectorAll(target);
                        if (targets.length === 0) return answer('target-missing');
                        if (targets.length !== 1) return answer('target-duplicate');
                        const element = targets[0];
                        if (kind === 1) return answer('observed', 0, [text(element)]);
                        if (kind === 2) {
                            if (!['INPUT','SELECT','TEXTAREA'].includes(element.tagName)) return answer('control-unsupported');
                            const value = element.value;
                            return typeof value === 'string' ? answer('observed', 0, [value]) : answer('query-unreadable');
                        }
                        if (kind === 3) {
                            const style = getComputedStyle(element), box = element.getBoundingClientRect();
                            const visible = element.isConnected && style.display !== 'none' && style.visibility !== 'hidden' && style.visibility !== 'collapse' && box.width > 0 && box.height > 0;
                            return answer('observed', 0, [visible ? 'true' : 'false']);
                        }
                        if (kind !== 4 || !(element.tagName === 'TABLE' || element.getAttribute('role') === 'table')) return answer('table-unsupported');
                        const tableSelector = 'table,[role=table]', rowSelector = 'tr,[role=row]';
                        const rows = Array.from(element.querySelectorAll(rowSelector)).filter(row => row.closest(tableSelector) === element);
                        const cells = row => Array.from(row.querySelectorAll('th,td,[role=columnheader],[role=cell]')).filter(cell => cell.closest(rowSelector) === row && cell.closest(tableSelector) === element);
                        const header = cell => cell.tagName === 'TH' || cell.getAttribute('role') === 'columnheader';
                        const spans = cell => ['colspan','rowspan','aria-colspan','aria-rowspan'].some(name => cell.hasAttribute(name) && cell.getAttribute(name) !== '1');
                        let headerRow = null, headers = null;
                        for (const row of rows) {
                            const own = cells(row);
                            if (own.some(spans)) return answer('table-span-unsupported');
                            if (!own.some(header)) continue;
                            if (headerRow !== null) return answer('header-duplicate');
                            if (!own.every(header)) return answer('header-unsupported');
                            headerRow = row; headers = own.map(text);
                        }
                        if (headerRow === null || headers.length === 0) return answer('header-missing');
                        if (new Set(headers).size !== headers.length) return answer('header-duplicate');
                        const keyIndex = headers.indexOf(keyColumn);
                        if (keyIndex < 0) return answer('key-column-missing');
                        const indices = columns.map(column => headers.indexOf(column));
                        if (indices.some(index => index < 0)) return answer('column-missing');
                        let matched = null, ordinal = -1, at = 0;
                        for (const row of rows) {
                            if (row === headerRow) continue;
                            const own = cells(row);
                            if (own.length !== headers.length) return answer('row-shape-unsupported');
                            if (text(own[keyIndex]) === rowKey) {
                                if (matched !== null) return answer('row-duplicate');
                                matched = own; ordinal = at;
                            }
                            at++;
                        }
                        if (matched === null) return answer('row-missing');
                        return answer('observed', ordinal, indices.map(index => text(matched[index])));
                    } catch (_) { return answer('query-unreadable'); }
                }";
                Task<JsonElement> read = _owner.Run(() => _page.EvaluateFunctionAsync<JsonElement>(script, authoredTarget, (int)selection.Kind, selection.KeyColumn, selection.RowKey, selection.Columns.ToArray()));
                Ended ended = _owner.Await(read, cut, cancellation);
                if (ended != Ended.Completed) Unsettled(read);
                if (ended == Ended.Expired) return Observation(ProviderOperationStatus.Expired, ImmutableArray<CommandDetail>.Empty);
                if (ended == Ended.Cancelled) return Observation(ProviderOperationStatus.CompletionUnknown, ImmutableArray<CommandDetail>.Empty);
                if (read.Status != TaskStatus.RanToCompletion)
                {
                    ProviderOperationStatus status = Classify(read.Exception, cut);
                    return Observation(status == ProviderOperationStatus.Failed ? ProviderOperationStatus.CompletionUnknown : status, ImmutableArray<CommandDetail>.Empty, "read:query-unreadable");
                }
                JsonElement result = read.Result;
                JsonElement codeValue;
                JsonElement rowValue;
                JsonElement values;
                if (result.ValueKind != JsonValueKind.Object || !result.TryGetProperty("Code", out codeValue) || codeValue.ValueKind != JsonValueKind.String || !result.TryGetProperty("Row", out rowValue) || rowValue.ValueKind != JsonValueKind.Number || !result.TryGetProperty("Values", out values) || values.ValueKind != JsonValueKind.Array || !rowValue.TryGetInt32(out int row)) return Observation(ProviderOperationStatus.CompletionUnknown, ImmutableArray<CommandDetail>.Empty, "read:unreadable-response");
                string code = codeValue.GetString();
                bool observed = code == "observed";
                bool missing = code == "target-missing" || code == "header-missing" || code == "key-column-missing" || code == "column-missing" || code == "row-missing";
                bool refused = code == "target-duplicate" || code == "control-unsupported" || code == "table-unsupported" || code == "table-span-unsupported" || code == "header-duplicate" || code == "header-unsupported" || code == "row-shape-unsupported" || code == "row-duplicate";
                int count = selection.Kind == BrowserReadKind.TableRow ? selection.Columns.Length : 1;
                if (observed && (row < 0 || values.GetArrayLength() != count)) return Observation(ProviderOperationStatus.CompletionUnknown, ImmutableArray<CommandDetail>.Empty, "read:unreadable-response");
                ClockReading reading = _owner._observation.ReadClock();
                var compared = new ComparisonCell[observed ? count : 0];
                for (int at = 0; at < compared.Length; at++)
                {
                    if (values[at].ValueKind != JsonValueKind.String) return Observation(ProviderOperationStatus.CompletionUnknown, ImmutableArray<CommandDetail>.Empty, "read:unreadable-response");
                    string column = selection.Kind == BrowserReadKind.TableRow ? selection.Columns[at] : selection.Kind == BrowserReadKind.Visibility ? "visibility" : selection.Kind == BrowserReadKind.ControlValue ? "value" : "text";
                    compared[at] = new ComparisonCell(row, column, null, Disposition.Observed, values[at].GetString(), null, false);
                }
                var detail = new CommandDetail(selection.Kind == BrowserReadKind.TableRow ? selection.RowKey : authoredTarget, selection.Kind == BrowserReadKind.TableRow ? authoredTarget : null, code, observed ? Disposition.Observed : missing ? Disposition.Absent : Disposition.Unavailable, reading == null ? null : reading.Observed, ImmutableArray.Create(compared));
                return Observation(observed || missing ? ProviderOperationStatus.Completed : refused ? ProviderOperationStatus.Failed : ProviderOperationStatus.CompletionUnknown, ImmutableArray.Create(detail), "read:" + code);
            }

            public ScreencastOutcome Subscribe(FrameBounds bounds, SessionRef session, MonotonicCut cut, CancellationToken cancellation)
            {
                if (bounds == null || session == null) return new ScreencastOutcome(ProviderStatus.Failed, "subscribe:invalid");
                lock (_owner._gate)
                {
                    if (_reserved || _subscribing || _closing || _owner._retired) return new ScreencastOutcome(ProviderStatus.Failed, "subscribe:not-admitted");
                    _subscribing = true;
                }
                try
                {
                    Ended admitted = _owner.Admitted(cut, cancellation);
                    if (admitted != Ended.Completed) return new ScreencastOutcome(admitted == Ended.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown, "subscribe-not-admitted:" + admitted.ToString());
                    if (!_owner._ingress.BeginSubscription()) return new ScreencastOutcome(ProviderStatus.Failed, "ingress:closed");
                    bool closing;
                    lock (_owner._gate)
                    {
                        _reserved = true;
                        _session = session;
                        _bounds = bounds;
                        closing = _closing || _castClosed || _owner._retired;
                        if (closing) _castClosed = true;
                    }
                    if (closing) return new ScreencastOutcome(ProviderStatus.Unknown, "cast:closed-during-setup");
                    return Subscribing(bounds, cut, cancellation);
                }
                finally
                {
                    lock (_owner._gate) _subscribing = false;
                }
            }

            // [Constraint] the reserved subscription's registration; the subscribing flag is raised under the gate
            //   before the ingress reservation, so Retire never counts this page quiet while it is being reserved. A
            //   stop requested before the session is published makes it detach that session and attach nothing; a stop
            //   requested after it is published but before the start is submitted withholds the start; a stop
            //   requested while the start is being submitted is sent after it (by this call), so no start follows a
            //   stop. Each later submission is re-admitted on the call's cut and token.
            private ScreencastOutcome Subscribing(FrameBounds bounds, MonotonicCut cut, CancellationToken cancellation)
            {
                Task<ICDPSession> create = _owner.Run(() => _page.CreateCDPSessionAsync());
                Ended ended = _owner.Await(create, cut, cancellation);
                if (ended != Ended.Completed) return new ScreencastOutcome(ended == Ended.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown, "cast-session:" + ended.ToString());
                if (create.Status != TaskStatus.RanToCompletion || create.Result == null) return new ScreencastOutcome(_owner.Disconnected() ? ProviderStatus.Closed : ProviderStatus.Failed, "cast-session:" + Describe(create.Exception));
                ICDPSession cast = create.Result;
                ended = _owner.Admitted(cut, cancellation);
                if (ended != Ended.Completed)
                {
                    _owner.Run(() => cast.DetachAsync());
                    return new ScreencastOutcome(ended == Ended.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown, "cast-start-not-admitted:" + ended.ToString());
                }
                bool closing;
                lock (_owner._gate)
                {
                    closing = _closing || _castClosed;
                    if (!closing)
                    {
                        _cast = cast;
                        _starting = true;
                    }
                }
                if (closing)
                {
                    _owner.Run(() => cast.DetachAsync());
                    return new ScreencastOutcome(ProviderStatus.Unknown, "cast:closed-during-setup");
                }
                cast.MessageReceived += OnCastMessage;
                bool stopped;
                lock (_owner._gate) stopped = _castClosed;
                Task started = null;
                if (!stopped)
                {
                    var start = new Dictionary<string, object> { { "format", "jpeg" }, { "quality", bounds.JpegQuality }, { "maxWidth", bounds.MaxWidth }, { "maxHeight", bounds.MaxHeight }, { "everyNthFrame", 1 } };
                    started = _owner.Run(() => cast.SendAsync("Page.startScreencast", start, true, null));
                }
                lock (_owner._gate)
                {
                    _starting = false;
                    stopped = _castClosed;
                }
                if (stopped)
                {
                    EndCast(cast);
                    return new ScreencastOutcome(ProviderStatus.Unknown, "cast:closed-during-setup");
                }
                ended = _owner.Await(started, cut, cancellation);
                if (ended != Ended.Completed) return new ScreencastOutcome(ended == Ended.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown, "cast-start:" + ended.ToString());
                if (started.Status != TaskStatus.RanToCompletion) return new ScreencastOutcome(_owner.Disconnected() ? ProviderStatus.Closed : ProviderStatus.Failed, "cast-start:" + Describe(started.Exception));
                return new ScreencastOutcome(ProviderStatus.Done, "screencast");
            }

            public ImmutableArray<DiagnosticEntry> BeginOperationSpan()
            {
                ObservationTime observed = HttpTime();
                lock (_owner._gate)
                {
                    SealDiagnosticWindow(observed, "next-operation");
                    var prefix = new List<DiagnosticEntry>();
                    for (int at = _cursor; at < _entries.Count; at++)
                    {
                        DiagnosticEntry entry = _entries[at];
                        if (entry.Kind == HttpResponseKind || entry.Kind == HttpCollectionKind) prefix.Add(entry);
                    }
                    _entries.Clear();
                    _cursor = 0;
                    _spanLosses = _owner._losses;
                    _operationLosses = _owner._losses;
                    _operationAttached = _attached && !_owner._disconnect.Disconnected;
                    _operationEverAttached = _operationAttached;
                    StartDiagnosticWindow("operation", observed);
                    return ImmutableArray.CreateRange(prefix);
                }
            }

            // [Constraint] Open began before this page existed. Return the actual received prefix without sealing
            //   its establishment window; late attachment is partial, never a certificate about later SDK work.
            internal ProviderDiagnostics OpeningDiagnostics()
            {
                DiagnosticsCollection collection;
                ImmutableArray<DiagnosticEntry> entries = TakeEntries(out collection);
                return new ProviderDiagnostics(entries, _operationEverAttached ? DiagnosticsCollection.Interrupted : collection);
            }

            public ProviderDiagnostics EndOperationSpan()
            {
                ObservationTime observed = HttpTime();
                lock (_owner._gate)
                {
                    SealDiagnosticWindow(observed, "returned-snapshot");
                    DiagnosticsCollection collection = !_operationEverAttached ? DiagnosticsCollection.NotCollected
                        : !_operationAttached || !_attached || _owner._disconnect.Disconnected || _owner._losses != _operationLosses ? DiagnosticsCollection.Interrupted : DiagnosticsCollection.Observed;
                    var entries = new DiagnosticEntry[_entries.Count - _cursor];
                    for (int at = 0; at < entries.Length; at++) entries[at] = _entries[_cursor + at];
                    _entries.Clear();
                    _cursor = 0;
                    StartDiagnosticWindow("idle", observed);
                    return new ProviderDiagnostics(ImmutableArray.Create(entries), collection);
                }
            }

            public ProviderCloseOutcome Unsubscribe(MonotonicCut cut, CancellationToken cancellation)
            {
                RequestUnsubscribe();
                Ended ended = AwaitCast(cut, cancellation);
                int running = CastActing();
                if (ended == Ended.Completed && running == 0) return new ProviderCloseOutcome(ProviderStatus.Done, 0);
                return new ProviderCloseOutcome(ended == Ended.Cancelled ? ProviderStatus.Unknown : ProviderStatus.Expired, running);
            }

            public ProviderCloseOutcome Close(MonotonicCut cut, CancellationToken cancellation)
            {
                RequestClose();
                Task close;
                lock (_owner._gate) close = _close;
                Ended ended = close == null ? Ended.Completed : _owner.Await(close, cut, cancellation);
                Ended cast = AwaitCast(cut, cancellation);
                int running = CastActing();
                bool done = ended == Ended.Completed && cast == Ended.Completed && running == 0 && (close == null || close.Status == TaskStatus.RanToCompletion || _context.IsClosed);
                lock (_owner._gate)
                {
                    if (done && _closureDuringOwnClose && !_crashed) _closure = new ProviderPageClosure(false, null);
                }
                if (done) return new ProviderCloseOutcome(ProviderStatus.Done, 0);
                if (ended == Ended.Completed && cast == Ended.Completed && close != null && close.Status != TaskStatus.RanToCompletion) return new ProviderCloseOutcome(_owner.Disconnected() ? ProviderStatus.Closed : ProviderStatus.Failed, running);
                return new ProviderCloseOutcome(ended == Ended.Cancelled || cast == Ended.Cancelled ? ProviderStatus.Unknown : ProviderStatus.Expired, running);
            }

            public ProviderPageClosure ReadPageClosed()
            {
                lock (_owner._gate) return _closure;
            }

            // [Constraint] requests the screencast stop and the context close once, without waiting; false when an
            //   earlier call already requested them.
            internal bool RequestClose()
            {
                RequestUnsubscribe();
                lock (_owner._gate)
                {
                    if (_close != null) return false;
                    _closing = true;
                }
                Task close = _owner.Run(() => _context.CloseAsync());
                lock (_owner._gate) _close = close;
                return true;
            }

            // [Constraint] the context close this page requested, or null when none was requested.
            internal Task Closing()
            {
                lock (_owner._gate) return _close;
            }

            // [Constraint] under the owner's gate: this page's screencast work still acting (a held callback, an
            //   unfinished stop or detach, or a reservation not yet ended).
            internal int ActingLocked()
            {
                int acting = _castCallbacks;
                if (_castStop != null && !_castStop.IsCompleted) acting++;
                if (_castDetach != null && !_castDetach.IsCompleted) acting++;
                if (_reserved && !_ended) acting++;
                if (_subscribing) acting++;
                return acting;
            }

            // [Constraint] requests the screencast's end once: while Subscribing is submitting the start, that call
            //   sends the stop after it; otherwise this call does.
            private void RequestUnsubscribe()
            {
                ICDPSession cast;
                bool first;
                bool starting;
                lock (_owner._gate)
                {
                    first = _reserved && !_castClosed;
                    _castClosed = true;
                    cast = _cast;
                    starting = _starting;
                }
                if (!first || starting) return;
                if (cast != null) EndCast(cast);
            }

            private void EndCast(ICDPSession cast)
            {
                cast.MessageReceived -= OnCastMessage;
                Task stop = _owner.Run(() => cast.SendAsync("Page.stopScreencast", null, true, null));
                Task detach = _owner.Run(() => cast.DetachAsync());
                lock (_owner._gate)
                {
                    _castStop = stop;
                    _castDetach = detach;
                }
            }

            // [Constraint] the reservation ends exactly once, after the stop request, no callback inside this page's
            //   cast handler, and the stop and detach tasks completed; a late callback sees the closed flag and
            //   enqueues nothing.
            private Ended AwaitCast(MonotonicCut cut, CancellationToken cancellation)
            {
                while (true)
                {
                    if (TryEndCast()) return Ended.Completed;
                    CutEnd lapse = cut.End(_owner._time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                    if (lapse == CutEnd.Expired) return Ended.Expired;
                    if (lapse == CutEnd.Withdrawn) return Ended.Cancelled;
                    _owner.Pause(EndpointPoll, cut, cancellation);
                }
            }

            // [Constraint] non-blocking: ends the reservation once quiet (exactly once); true when none is open.
            internal bool TryEndCast()
            {
                lock (_owner._gate)
                {
                    if (!_reserved || _ended) return true;
                    bool quiet = _castClosed && !_subscribing && _castCallbacks == 0 && (_castStop == null || _castStop.IsCompleted) && (_castDetach == null || _castDetach.IsCompleted);
                    if (!quiet) return false;
                    _ended = true;
                }
                _owner._ingress.EndSubscription();
                return true;
            }

            private void Unsettled(Task call)
            {
                lock (_owner._gate) _unsettled = call;
            }

            // [Constraint] Completed when no earlier unsettled call of this page still acts; otherwise this call's own
            //   lapse (Expired) or withdrawal (CompletionUnknown), with nothing dispatched.
            private ProviderOperationStatus AwaitPrevious(MonotonicCut cut, CancellationToken cancellation)
            {
                Task previous;
                lock (_owner._gate) previous = _unsettled;
                if (previous == null || previous.IsCompleted) return ProviderOperationStatus.Completed;
                Ended ended = _owner.Await(previous, cut, cancellation);
                if (ended == Ended.Completed) return ProviderOperationStatus.Completed;
                return ended == Ended.Expired ? ProviderOperationStatus.Expired : ProviderOperationStatus.CompletionUnknown;
            }

            private int CastActing()
            {
                lock (_owner._gate) return ActingLocked();
            }

            // [Constraint] a screencast frame message is never dropped without a trace. A message this callback cannot
            //   turn into an event (an unreadable message or payload, a clock reading that throws, an ack that cannot
            //   be submitted) is reported through ingress as a provider Degradation of one known lost frame with
            //   unknown source and receipt (stage "frame-unprocessed"). If the ingress call itself throws, the frame's
            //   fate there is unknown (it may have been admitted), so the report carries no count (stage
            //   "enqueue-failed", KnownCount 0, CountComplete false, one unknown-count report). Neither report reads
            //   the clock again, because the clock may be what failed. A message arriving after the cast closed is
            //   trailing, not a loss. Residuals: a report that ingress itself throws on cannot be delivered by any
            //   course this callback has; and a message too malformed to carry its sessionId cannot be acknowledged, so
            //   Chrome sends no further frames for it. The callback never throws into the SDK's receive loop.
            private void OnCastMessage(object sender, MessageEventArgs message)
            {
                if (message == null || message.MessageID != "Page.screencastFrame") return;
                _owner.EnterCallback();
                bool open;
                SessionRef session;
                ICDPSession cast;
                lock (_owner._gate)
                {
                    _castCallbacks++;
                    open = !_castClosed;
                    session = _session;
                    cast = _cast;
                }
                bool handedToIngress = false;
                try
                {
                    if (!open) return;
                    JsonElement data = message.MessageData;
                    int frameSession;
                    JsonElement id;
                    if (data.TryGetProperty("sessionId", out id) && id.TryGetInt32(out frameSession) && cast != null)
                    {
                        var ack = new Dictionary<string, object> { { "sessionId", frameSession } };
                        _owner.Run(() => cast.SendAsync("Page.screencastFrameAck", ack, false, null));
                    }
                    ClockReading reading = _owner._observation.ReadClock();
                    JsonElement encoded;
                    byte[] jpeg = data.TryGetProperty("data", out encoded) && encoded.ValueKind == JsonValueKind.String ? Convert.FromBase64String(encoded.GetString()) : null;
                    FrameEvent produced = reading == null ? Unstamped(session) : Frame(session, jpeg, data, reading);
                    handedToIngress = true;
                    _owner._ingress.Enqueue(produced);
                }
                catch (Exception)
                {
                    ReportUnprocessedFrame(session, handedToIngress);
                }
                finally
                {
                    lock (_owner._gate) _castCallbacks--;
                    _owner.ExitCallback();
                }
            }

            // [Constraint] a frame's represented point is its local receipt reading; the browser's own timestamp is
            //   the image's production UTC only, never a tick in this clock domain.
            private static FrameEvent Frame(SessionRef session, byte[] jpeg, JsonElement data, ClockReading reading)
            {
                int width;
                int height;
                JpegSize(jpeg, out width, out height);
                ObservationTime receipt = reading.Observed;
                Disposition utc = Disposition.Unavailable;
                DateTimeOffset produced = default(DateTimeOffset);
                JsonElement metadata;
                JsonElement timestamp;
                double seconds;
                if (data.TryGetProperty("metadata", out metadata) && metadata.TryGetProperty("timestamp", out timestamp) && timestamp.TryGetDouble(out seconds) && seconds > 0)
                {
                    produced = DateTimeOffset.FromUnixTimeMilliseconds((long)(seconds * 1000));
                    utc = Disposition.Observed;
                }
                var source = new ObservationTime(receipt.ClockDomain, false, 0, receipt.ReceiptTick, utc, produced, produced, TimeShape.Point, receipt.Precision);
                ImmutableArray<byte> image = jpeg == null ? default(ImmutableArray<byte>) : ImmutableArray.Create(jpeg);
                return new FrameEvent(FrameEventKind.Frame, session.ExecutionId, session, image, width, height, source, null, null);
            }

            // [Constraint] best effort, never throwing: reports a frame message that could not be completed as a
            //   provider Degradation (see OnCastMessage). With no session there is nothing to name, so nothing is
            //   reported.
            private void ReportUnprocessedFrame(SessionRef session, bool handedToIngress)
            {
                if (session == null) return;
                try
                {
                    FrameLoss loss = handedToIngress
                        ? new FrameLoss(FrameLossStage.Provider, FrameLossGroup.Ordinary, FrameLossReason.Provider, 0, false, 1, 1, 0, false, null, null, null, null, 0)
                        : new FrameLoss(FrameLossStage.Provider, FrameLossGroup.Ordinary, FrameLossReason.Provider, 1, true, 1, 0, 0, false, null, null, null, null, 0);
                    _owner._ingress.Enqueue(new FrameEvent(FrameEventKind.Degradation, session.ExecutionId, session, default(ImmutableArray<byte>), 0, 0, null, handedToIngress ? "enqueue-failed" : "frame-unprocessed", loss));
                }
                catch (Exception)
                {
                }
            }

            // [Constraint] a frame received when no clock reading could be taken: a provider loss of one known frame
            //   with unknown source and receipt, never a frame with an invented time.
            private static FrameEvent Unstamped(SessionRef session)
            {
                var loss = new FrameLoss(FrameLossStage.Provider, FrameLossGroup.Ordinary, FrameLossReason.Provider, 1, true, 1, 0, 0, false, null, null, null, null, 0);
                return new FrameEvent(FrameEventKind.Degradation, session.ExecutionId, session, default(ImmutableArray<byte>), 0, 0, null, "receipt-unread", loss);
            }

            // [Constraint] actual SDK response metadata only; no body, headers or asynchronous callback work.
            //   A callback crossing a snapshot is admitted to the subsequent window; the earlier cut discloses it.
            private void OnResponse(object sender, ResponseCreatedEventArgs args)
            {
                lock (_owner._gate) { _owner.EnterCallback(); _httpCallbacks++; }
                bool accounted = false;
                try
                {
                    IResponse response = args == null ? null : args.Response;
                    string url = response == null ? null : response.Url;
                    int status = response == null ? 0 : (int)response.Status;
                    IRequest request = response == null ? null : response.Request;
                    string method = request == null ? null : Convert.ToString(request.Method, CultureInfo.InvariantCulture);
                    string resource = request == null ? null : Convert.ToString(request.ResourceType, CultureInfo.InvariantCulture);
                    string requestId = request == null ? null : request.Id;
                    Uri address;
                    bool parsed = url != null && Uri.TryCreate(url, UriKind.Absolute, out address);
                    address = parsed ? new Uri(url, UriKind.Absolute) : null;
                    bool http = address != null && (address.Scheme == "http" || address.Scheme == "https");
                    string endpoint = http && status >= 500 && status <= 599 ? address.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped) : null;
                    ObservationTime observed = HttpTime();
                    lock (_owner._gate)
                    {
                        if (_responseOrdinal == long.MaxValue) _identityExact = false;
                        else _responseOrdinal++;
                        string message = http && status >= 500 && status <= 599 && _identityExact
                            ? ResponseMessage(status, endpoint, method, resource, requestId) : null;
                        bool malformed = response == null || !parsed || http && (status < 100 || status > 599) || http && status >= 500 && message == null;
                        bool keep = _diagnosticWindow.Admit(http, status, malformed, message == null ? 0 : HttpResponseKind.Length + message.Length);
                        accounted = true;
                        if (keep) _entries.Add(new DiagnosticEntry(HttpResponseKind, message, 0, observed));
                    }
                }
                catch (Exception)
                {
                    lock (_owner._gate)
                    {
                        if (!accounted) _diagnosticWindow.Admit(true, 0, true, 0);
                        else _diagnosticWindow.MarkUncertain();
                    }
                }
                finally
                {
                    lock (_owner._gate) { _httpCallbacks--; _owner.ExitCallback(); }
                }
            }

            private ObservationTime HttpTime()
            {
                try { ClockReading reading = _owner._observation.ReadClock(); return reading == null ? null : reading.Observed; }
                catch (Exception) { return null; }
            }

            // [Constraint] the owner gate serializes admission/cursors. Both finite quotas last for this whole
            //   logical window, including every poll; begin/end marker space is reserved before any response.
            private void StartDiagnosticWindow(string association, ObservationTime observed)
            {
                if (_windowOrdinal == long.MaxValue) _identityExact = false;
                else _windowOrdinal++;
                _association = association;
                _windowAttachedAtStart = _httpAttached && _attached && !_owner._disconnect.Disconnected;
                _diagnosticWindow.Reset();
                _entries.Add(new DiagnosticEntry(HttpCollectionKind, CollectionMessage(false, "attached", observed), 0, observed));
            }

            private void SealDiagnosticWindow(ObservationTime observed, string reason)
            {
                ConsoleWindowCounts console = _diagnosticWindow.ReadConsole();
                if (console.Dropped != 0 || _consoleCallbacks != 0) _entries.Add(new DiagnosticEntry(ConsoleOmissionKind, ConsoleOmissionMessage(console, observed), 0, observed));
                _entries.Add(new DiagnosticEntry(HttpCollectionKind, CollectionMessage(true, reason, observed), 0, observed));
            }

            private void Identity(Utf8JsonWriter writer)
            {
                writer.WriteNumber("version", 1);
                writer.WriteString("sessionId", _diagnosticSession.SessionId);
                writer.WriteNumber("sessionOccurrence", _diagnosticSession.Occurrence);
                writer.WriteNumber("windowOrdinal", _windowOrdinal);
                writer.WriteString("association", _association);
            }

            private string ResponseMessage(int status, string endpoint, string method, string resource, string requestId)
            {
                int endpointOmitted, methodOmitted, idOmitted, resourceOmitted;
                endpoint = HttpField(endpoint, 160, out endpointOmitted);
                method = HttpField(method, 16, out methodOmitted);
                resource = HttpField(resource, 16, out resourceOmitted);
                requestId = HttpField(requestId, 32, out idOmitted);
                using (var bytes = new MemoryStream())
                {
                    using (var writer = new Utf8JsonWriter(bytes))
                    {
                        writer.WriteStartObject(); Identity(writer);
                        writer.WriteNumber("responseOrdinal", _responseOrdinal);
                        writer.WriteNumber("status", status);
                        writer.WriteString("endpoint", endpoint);
                        writer.WriteNumber("endpointOmittedBytes", endpointOmitted);
                        writer.WriteBoolean("endpointComplete", endpoint != null && endpointOmitted == 0);
                        writer.WriteString("method", method); writer.WriteNumber("methodOmittedBytes", methodOmitted);
                        writer.WriteString("resourceType", resource); writer.WriteNumber("resourceTypeOmittedBytes", resourceOmitted);
                        writer.WriteString("requestId", requestId); writer.WriteNumber("requestIdOmittedBytes", idOmitted);
                        writer.WriteEndObject(); writer.Flush();
                    }
                    return bytes.Length > DiagnosticCharacters ? null : Encoding.UTF8.GetString(bytes.ToArray());
                }
            }

            private string CollectionMessage(bool end, string reason, ObservationTime observed)
            {
                HttpWindowCounts counts = _diagnosticWindow.Read();
                using (var bytes = new MemoryStream())
                {
                    using (var writer = new Utf8JsonWriter(bytes))
                    {
                        writer.WriteStartObject(); Identity(writer);
                        writer.WriteString("phase", end ? "end" : "begin");
                        writer.WriteNumber("previousWindowOrdinal", _windowOrdinal - 1);
                        writer.WriteNumber("limitResponses", BrowserDiagnosticWindow.MaximumResponses);
                        writer.WriteNumber("limitBytes", BrowserDiagnosticWindow.MaximumBytes);
                        writer.WriteString("byteUnit", "utf8");
                        writer.WriteNumber("reservedMarkerBytes", BrowserDiagnosticWindow.MarkerReservationBytes);
                        writer.WriteBoolean("attached", _windowAttachedAtStart);
                        if (end)
                        {
                            writer.WriteNumber("receivedCallbacks", counts.Received); writer.WriteNumber("retained", counts.Retained);
                            writer.WriteNumber("dropped", counts.Dropped); writer.WriteNumber("malformed", counts.Malformed);
                            writer.WriteNumber("excludedNonHttp", counts.ExcludedNonHttp); writer.WriteNumber("excludedByStatus", counts.ExcludedByStatus);
                            writer.WriteNumber("retainedBytes", counts.RetainedBytes); writer.WriteNumber("lastResponseOrdinal", _responseOrdinal);
                            writer.WriteNumber("callbacksAtCut", _httpCallbacks);
                            writer.WriteBoolean("countsExact", counts.Exact && _identityExact && _httpCallbacks == 0);
                            writer.WriteBoolean("interrupted", !_windowAttachedAtStart || !_attached || _owner._disconnect.Disconnected || _owner._losses != _operationLosses || _httpCallbacks != 0);
                            writer.WriteBoolean("timeKnown", observed != null); writer.WriteString("closeReason", reason);
                        }
                        writer.WriteEndObject(); writer.Flush();
                    }
                    if (bytes.Length > DiagnosticCharacters) throw new InvalidOperationException("HTTP marker exceeds reserved payload");
                    return Encoding.UTF8.GetString(bytes.ToArray());
                }
            }

            private string ConsoleOmissionMessage(ConsoleWindowCounts counts, ObservationTime observed)
            {
                using (var bytes = new MemoryStream())
                {
                    using (var writer = new Utf8JsonWriter(bytes))
                    {
                        writer.WriteStartObject(); Identity(writer);
                        writer.WriteNumber("received", counts.Received); writer.WriteNumber("retained", counts.Retained);
                        writer.WriteNumber("dropped", counts.Dropped); if (counts.Exact && _consoleCallbacks == 0) writer.WriteNumber("droppedBoundedBytes", counts.DroppedBoundedBytes);
                        else writer.WriteNull("droppedBoundedBytes");
                        writer.WriteString("byteUnit", "utf16-code-unit-bytes");
                        writer.WriteNumber("retainedBytes", counts.RetainedBytes);
                        writer.WriteNumber("limitEntries", BrowserDiagnosticWindow.MaximumConsoleEntries);
                        writer.WriteNumber("limitBytes", BrowserDiagnosticWindow.MaximumConsoleBytes);
                        writer.WriteBoolean("countsExact", counts.Exact && _consoleCallbacks == 0);
                        writer.WriteNumber("pendingCallbacks", _consoleCallbacks);
                        writer.WriteBoolean("timeKnown", observed != null); writer.WriteBoolean("finalSnapshot", _consoleCallbacks == 0);
                        writer.WriteEndObject(); writer.Flush();
                    }
                    if (bytes.Length > DiagnosticCharacters) throw new InvalidOperationException("diagnostic omission exceeds reserved payload");
                    return Encoding.UTF8.GetString(bytes.ToArray());
                }
            }

            private static string HttpField(string text, int limit, out int omittedBytes)
            {
                omittedBytes = 0;
                if (text == null || text.Length <= limit) return text;
                if (char.IsHighSurrogate(text[limit - 1]) && char.IsLowSurrogate(text[limit])) limit--;
                omittedBytes = CountOmittedUtf8(text, limit);
                return text.Substring(0, limit);
            }

            private void OnConsole(object sender, ConsoleEventArgs args)
            {
                if (args == null || args.Message == null) return;
                Record("console." + args.Message.Type.ToString().ToLowerInvariant(), args.Message.Text);
            }

            private void OnPageError(object sender, PageErrorEventArgs args)
            {
                if (args == null) return;
                Record("pageerror", args.Message);
            }

            private void Record(string kind, string text)
            {
                lock (_owner._gate) { _owner.EnterCallback(); _consoleCallbacks++; }
                bool accounted = false;
                try
                {
                    int omitted;
                    string kept = Bounded(text, out omitted);
                    ClockReading reading = _owner._observation.ReadClock();
                    var entry = new DiagnosticEntry(kind, kept, omitted, reading == null ? null : reading.Observed);
                    int bytes = 2 * (kind.Length + (kept == null ? 0 : kept.Length));
                    lock (_owner._gate)
                    {
                        bool keep = _diagnosticWindow.AdmitConsole(bytes);
                        accounted = true;
                        if (keep) _entries.Add(entry);
                    }
                }
                catch (Exception)
                {
                    lock (_owner._gate)
                    {
                        if (accounted) _diagnosticWindow.MarkUncertain();
                        else _diagnosticWindow.ConsoleUnprocessed();
                    }
                }
                finally
                {
                    lock (_owner._gate) { _consoleCallbacks--; _owner.ExitCallback(); }
                }
            }

            private void OnClose(object sender, EventArgs args)
            {
                Closed(false);
            }

            private void OnCrash(object sender, PuppeteerSharp.ErrorEventArgs args)
            {
                Closed(true);
            }

            // [Constraint] a crash marks the closure as never Mega's own, even when a Close event came first.
            private void Closed(bool crash)
            {
                _owner.EnterCallback();
                try
                {
                    ClockReading reading = _owner._observation.ReadClock();
                    lock (_owner._gate)
                    {
                        _owner._losses++;
                        _attached = false;
                        if (crash) _crashed = true;
                        if (_closure.Closed) return;
                        _closure = new ProviderPageClosure(true, reading == null ? null : reading.Observed);
                        _closureDuringOwnClose = _closing && !crash;
                    }
                }
                finally
                {
                    _owner.ExitCallback();
                }
            }

            private ProviderOperationStatus Lost()
            {
                lock (_owner._gate)
                {
                    if (_owner._disconnect.Disconnected) return ProviderOperationStatus.ConnectionLost;
                    if (_closure.Closed || !_attached) return ProviderOperationStatus.PageClosed;
                    return ProviderOperationStatus.Completed;
                }
            }

            // [Constraint] Failed only for the SDK's settled negatives (no node for the selector, the page's own
            //   evaluation error, a navigation the browser refused); any other PuppeteerException, which may follow
            //   input already dispatched, and every other failure is CompletionUnknown.
            private ProviderOperationStatus Classify(Exception failure, MonotonicCut cut)
            {
                Exception inner = Unwrap(failure);
                ProviderOperationStatus lost = Lost();
                if (lost != ProviderOperationStatus.Completed) return lost;
                if (inner is TargetClosedException) return _owner.Disconnected() ? ProviderOperationStatus.ConnectionLost : ProviderOperationStatus.CompletionUnknown;
                if (cut.Lapsed(_owner._time.GetElapsedTime(cut.EntryTimestamp))) return ProviderOperationStatus.Expired;
                if (inner is SelectorException || inner is EvaluationFailedException || inner is NavigationException) return ProviderOperationStatus.Failed;
                return ProviderOperationStatus.CompletionUnknown;
            }

            private ProviderOperationStatus Admitted(MonotonicCut cut, CancellationToken cancellation)
            {
                Ended admitted = _owner.Admitted(cut, cancellation);
                if (admitted == Ended.Completed) return ProviderOperationStatus.Completed;
                return admitted == Ended.Expired ? ProviderOperationStatus.Expired : ProviderOperationStatus.CompletionUnknown;
            }

            private ProviderOperationOutcome Outcome(ProviderOperationStatus status, bool delivered, string code)
            {
                DiagnosticsCollection collection;
                return new ProviderOperationOutcome(status, delivered, code, TakeEntries(out collection), collection);
            }

            private ProviderObservation Observation(ProviderOperationStatus status, ImmutableArray<CommandDetail> details, string code = null)
            {
                DiagnosticsCollection collection;
                ImmutableArray<DiagnosticEntry> entries = TakeEntries(out collection);
                return new ProviderObservation(status, details, entries, collection, code);
            }

            // [Constraint] the entries received since the previous call of this span, and the collection fact over it;
            //   the next call's span starts here.
            private ImmutableArray<DiagnosticEntry> TakeEntries(out DiagnosticsCollection collection)
            {
                lock (_owner._gate)
                {
                    var taken = new DiagnosticEntry[_entries.Count - _cursor];
                    for (int at = 0; at < taken.Length; at++) taken[at] = _entries[_cursor + at];
                    _cursor = _entries.Count;
                    bool interrupted = _owner._losses != _spanLosses;
                    bool attached = _attached && !_owner._disconnect.Disconnected;
                    collection = !attached && !interrupted ? DiagnosticsCollection.NotCollected : interrupted ? DiagnosticsCollection.Interrupted : DiagnosticsCollection.Observed;
                    _spanLosses = _owner._losses;
                    return ImmutableArray.Create(taken);
                }
            }

            private int Milliseconds(MonotonicCut cut)
            {
                double remaining = cut.Remaining(_owner._time.GetElapsedTime(cut.EntryTimestamp)).TotalMilliseconds;
                if (remaining < 1) return 1;
                return remaining > int.MaxValue ? int.MaxValue : (int)remaining;
            }

            private static bool Viewport(string value, out int width, out int height)
            {
                width = 0;
                height = 0;
                if (string.IsNullOrEmpty(value)) return false;
                string[] parts = value.Split('x');
                return parts.Length == 2 && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out width) && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out height) && width > 0 && height > 0;
            }
        }
    }
}
