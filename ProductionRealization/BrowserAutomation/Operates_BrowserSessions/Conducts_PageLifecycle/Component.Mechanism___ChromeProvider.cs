//◆ Scope: Owns browser launch, the shared SDK connection, page opening, session diagnostics and shutdown.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Microsoft.Playwright;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Scope:
    //◆   Covers:     One provider, browser, SDK driver and CDP connection. Open uses B1’s owned launch and this
    //◆               profile’s loopback endpoint. Each page has its own context.
    //◆   Excludes:   An independent SDK launch or transport. B1 owns browser-tree exit, including children it pins
    //◆               separately from session members.
    //◆ Invariant:    A submitted launch consumes the sole launch attempt regardless of outcome. A later Open may report
    //◆               disconnected or lost; a new browser requires a new provider.
    //◆ Invariant:    CreateAsync starts the SDK driver outside B1’s Job and browser-launch containment answer. Custody
    //◆               begins before submission, so failed or lapsed start still owes an established exit. B1 adopts only
    //◆               the authenticated exact identity. If it does not adopt, the provider retains its own evidence.
    //◆ Invariant:    SDK tasks, callbacks and subscriptions stay owned until actual join. Late results never become
    //◆               published capabilities. Admit each submission on the original cut, elapsed first, and token; owned
    //◆               cleanup outlives the cut.
    internal sealed partial class ChromeProvider : IChromeProvider
    {
        private const int DiagnosticCharacters = 2048;
        private const int ProcessQueryLimitedInformation = 0x1000;
        //◆ Invariant:    The retained driver pin has wait and creation-time query rights only.
        private const int Synchronize = 0x00100000;
        //◆ BoundInference:
        //◆   From:       Zero-time process poll
        //◆   Warrants:   Signal establishes exit; timeout means still running. Any other result is unestablished.
        private const uint ObjectSignalled = 0;
        private const uint ObjectUnsignalled = 0x00000102;
        private const string NodeOptionsVariable = "NODE_OPTIONS";
        private const string WitnessVariable = "MEGA_PW_WITNESS";
        //◆ Invariant:    Derive the witness watch from the identification cut plus margin. The watch does not extend
        //◆               the retirement lease. A later pass can read persisted evidence; an unanswered challenge after
        //◆               watch expiry stays owed.
        private const int WitnessBoundMarginMilliseconds = 5000;
        private static readonly TimeSpan EndpointPoll = TimeSpan.FromMilliseconds(50);
        private static readonly TimeSpan WitnessPoll = TimeSpan.FromMilliseconds(25);
        private static readonly TimeSpan ObservationBudget = TimeSpan.FromSeconds(2);

        private readonly IOwnedProcessControl _processes;
        private readonly IHostObservation _observation;
        private readonly IFrameIngress _ingress;
        private readonly TimeProvider _time;
        private readonly Func<string> _witnessAsset;
        private readonly object _gate = new object();
        //◆ Invariant:    Keep one ledger entry per Own, even for the same task. Each settlement removes one entry.
        //◆               Caller member name is diagnostic only.
        private readonly List<KeyValuePair<Task, string>> _pending = new List<KeyValuePair<Task, string>>();
        private readonly List<SdkPage> _pages = new List<SdkPage>();
        private readonly List<Profile> _profiles = new List<Profile>();
        private int _opens;
        private bool _startingBrowser;
        private bool _removingProfiles;
        private bool _retired;
        private bool _launched;
        private bool _driverCreated;
        private IBrowser _browser;
        private Task<IBrowser> _connecting;
        private IPlaywright _driver;
        private Task<IPlaywright> _startingDriver;
        private ProcessRef _driverProcess;
        private string _driverIdentity;
        //◆ Invariant:    Keep the latest release and read-only standing, independently of the first adoption outcome.
        private string _driverRelease;
        private string _driverStanding;
        private bool _driverExitObserved;
        private DriverCustody _custody;
        private bool _custodyBusy;
        private string _driverResume;
        private readonly CutAttempts _cut = new CutAttempts();
        private string _cutPhase;
        private IBrowser _cutBrowser;
        private IBrowser _cutLate;
        private IPlaywright _cutDriver;
        private ProviderDisconnect _disconnect = new ProviderDisconnect(false, null);
        private int _callbacks;
        private bool _evidenceCallbacksClosed;
        private int _losses;
        //◆ Invariant:    All pages share this console and page-error cursor. Only durable acknowledgement releases
        //◆               retention. Its quota renews when that acknowledgement drains every retained event. Page
        //◆               windows own HTTP separately.
        private readonly List<SessionDiagnosticEvent> _sessionDiagnostics = new List<SessionDiagnosticEvent>();
        private readonly BrowserDiagnosticWindow _consoleWindow = new BrowserDiagnosticWindow();
        private long _diagnosticSequence;
        private int _consoleActing;
        private bool _diagnosticsEverAttached;
        //◆ Invariant:    Fold counts before renewing console retention; acknowledgement cannot erase prior omissions.
        private long _consoleReceivedFolded;
        private long _consoleDroppedFolded;
        private long _consoleDroppedBytesFolded;
        private bool _consoleCountsExactFolded = true;
        private OwnedScope _scope;
        private Task _observing;

        internal ChromeProvider(IOwnedProcessControl processes, IHostObservation observation, IFrameIngress ingress, TimeProvider time,
            Func<string> witnessAsset = null)
        {
            if (processes == null) throw new ArgumentNullException(nameof(processes));
            if (observation == null) throw new ArgumentNullException(nameof(observation));
            if (ingress == null) throw new ArgumentNullException(nameof(ingress));
            if (time == null) throw new ArgumentNullException(nameof(time));
            _processes = processes;
            _observation = observation;
            _ingress = ingress;
            _time = time;
            _witnessAsset = witnessAsset ?? WitnessAsset;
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

        //◆ Duty:
        //◆   Actor:      Provider
        //◆   Do:         Open with the page-close prefix CloseOwnPages owns, then disconnect; an exhausted cut
        //◆               disconnects at once. Relayed exit evidence changes no SDK join obligation. This answer still
        //◆               depends only on quiet, driver exit and closed evidence admission, never on the prefix answer.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Leave browser process exit to B1.
        //◇   Because:    A browser-side close would look like a crash to this owner.
        public ProviderCloseOutcome Retire(OwnedScope retiredScope, RetireOwnedResult retired, MonotonicCut cut, CancellationToken cancellation)
        {
            CloseOwnPages(cut, cancellation);
            ResumeDriverHandshake(cut, cancellation);
            DisconnectOwned();
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Latch a relayed exact exit before waiting.
            //◇   Because:    It can satisfy a reservation witness that will never arrive over the ended driver
            //◇               connection.
            LatchAndRecordRelayedDriverExit(retiredScope, retired);
            Ended ended = AwaitQuiet(cut, cancellation);
            int running = Acting();
            ProviderStatus drained = DriverEnded(retiredScope, retired, cut, cancellation);
            if (ended == Ended.Completed && running == 0 && drained == ProviderStatus.Done)
            {
                int still;
                if (CloseEvidenceAdmission(out still)) return new ProviderCloseOutcome(ProviderStatus.Done, 0);
                return new ProviderCloseOutcome(ProviderStatus.Unknown, still);
            }
            if (ended == Ended.Completed && running == 0) return new ProviderCloseOutcome(drained, running);
            if (ended == Ended.Cancelled) return new ProviderCloseOutcome(ProviderStatus.Unknown, running);
            return new ProviderCloseOutcome(ProviderStatus.Expired, running);
        }

        //◆ Invariant:    Every call requests the one closure each page already owns and joins it under the caller's own
        //◆               cut. A request after the first changes nothing, and an already settled task joins at once, so
        //◆               repetition adds no wait. Holding no page answers immediately.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Read each page's own established join under the gate for the answer.
        //◇   Because:    A returned task alone cannot distinguish a completed close from one whose own context closure
        //◇               never arrived, and only the page's own established join may be called success.
        public ProviderCloseOutcome CloseOwnPages(MonotonicCut cut, CancellationToken cancellation)
        {
            SdkPage[] pages;
            lock (_gate)
            {
                _retired = true;
                pages = _pages.ToArray();
            }
            foreach (SdkPage owned in pages)
            {
                try { owned.RequestClose(); }
                catch (Exception) { }
            }
            Ended ended = Ended.Completed;
            foreach (SdkPage owned in pages)
            {
                Ended joined = owned.JoinOwnClose(cut, cancellation);
                if (ended == Ended.Completed) ended = joined;
            }
            if (ended != Ended.Completed)
                return new ProviderCloseOutcome(ended == Ended.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown, Acting());
            bool established = true;
            lock (_gate)
            {
                foreach (SdkPage owned in pages)
                {
                    if (!owned.JoinedOwnContextCloseLocked()) established = false;
                }
            }
            if (established) return new ProviderCloseOutcome(ProviderStatus.Done, Acting());
            return new ProviderCloseOutcome(Disconnected() ? ProviderStatus.Closed : ProviderStatus.Failed, Acting());
        }

        //◆ Invariant:    This operation owns the order of its own two steps, so no caller can start the teardown
        //◆               before the join. The detach attempt is owed even when the join throws, it is attempted once
        //◆               either way, and the join's own fault stays the caller's first fault.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Order the join and the teardown start inside one operation rather than offering them apart.
        //◇   Because:    Caller-held order between these two is the exact defect this seam replaces.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the detach out of a finally and drop its own refusal on the failing path.
        //◇   Because:    The detach reads this provider's injected clock, so it can refuse synchronously, and a
        //◇               finally body or a rethrow after it would replace the join fault that caused the failure.
        //◇               Teardown keeps the first failure for the same reason.
        public ProviderCloseOutcome JoinOwnPagesThenDetach(MonotonicCut cut, CancellationToken cancellation)
        {
            ProviderCloseOutcome joined;
            try { joined = CloseOwnPages(cut, cancellation); }
            catch (Exception)
            {
                try { DisconnectOwned(); }
                catch (Exception) { }
                throw;
            }
            DisconnectOwned();
            return joined;
        }

        public ProviderDisconnect ReadDisconnect()
        {
            lock (_gate) return _disconnect;
        }

        public BrowserLaunchContainment ReadBrowserLaunchContainment()
        {
            lock (_gate) return _launched ? BrowserLaunchContainment.Contained : BrowserLaunchContainment.None;
        }

        //◆ Duty:
        //◆   Actor:      Provider
        //◆   Do:         After classifying Open or Navigate, start at most one contained-member observation for B1. Its
        //◆               own cut fits the caller’s remaining budget and uses no caller token. Retirement admits no new
        //◆               observation.
        //◆ BoundInference:
        //◆   From:       Member observation
        //◆   Warrants:   B1 may pin owned children without changing the Open or Navigate answer. Lapse, refusal and
        //◆               uncertainty give no stop authority.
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

        //◆ Invariant:    Retain a newly created exclusive profile leaf before launch, including failed or withdrawn
        //◆               setup. An existing refused leaf is foreign. Remove only after the Lifetime establishes B1,
        //◆               provider, page-use and operation completion.
        //◆ BoundInference:
        //◆   From:       Root launch not published
        //◆   Warrants:   No session member is established. Containment can still stand: the root is in the Job or was
        //◆               never created. An observed exit before connection produces Closed and keeps the loss.
        private ProviderStatus Start(BrowserLaunchTerms launch, OwnedScope scope, MonotonicCut cut, CancellationToken cancellation, ref ImmutableArray<ProcessRef> members, out IBrowser browser, out string providerCode)
        {
            browser = null;
            providerCode = null;
            Ended admitted = Admitted(cut, cancellation);
            if (admitted != Ended.Completed) return Unsettled(admitted, "launch-not-admitted", ref providerCode);
            string asset = _witnessAsset();
            if (asset == null)
            {
                providerCode = "witness-asset-absent";
                return ProviderStatus.Failed;
            }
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
            members = ImmutableArray.Create(result.Process);
            string endpoint;
            ProviderStatus found = ReadEndpoint(profile, result.Process, cut, cancellation, out endpoint, out providerCode);
            if (found != ProviderStatus.Done) return found;
            return Connect(endpoint, asset, cut, cancellation, out browser, out providerCode);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Renew the console window only when acknowledgement drains retention.
        //◇   Because:    A partly drained window keeps its budget charged. A refused callback remains a disclosed drop
        //◇               without a per-entry renewal mechanism.
        public SessionDiagnosticsReading ReadSessionDiagnostics(long afterSequence)
        {
            lock (_gate)
            {
                if (afterSequence > 0)
                {
                    int released = 0;
                    while (released < _sessionDiagnostics.Count && _sessionDiagnostics[released].Sequence <= afterSequence) released++;
                    if (released != 0) _sessionDiagnostics.RemoveRange(0, released);
                    if (_sessionDiagnostics.Count == 0 && released != 0) RenewConsoleWindow();
                }
                var kept = new List<SessionDiagnosticEvent>();
                foreach (SessionDiagnosticEvent each in _sessionDiagnostics)
                {
                    if (each.Sequence > afterSequence) kept.Add(each);
                }
                ConsoleWindowCounts counts = _consoleWindow.ReadConsole();
                //◆ BoundInference:
                //◆   From:       Console collection standing
                //◆   Warrants:   An attached observer covers the application interval even without events. A loss or
                //◆               disconnect interrupts it. Drops remain disclosed omissions.
                DiagnosticsCollection collection = !_diagnosticsEverAttached ? DiagnosticsCollection.NotApplicable
                    : _losses != 0 || _disconnect.Disconnected ? DiagnosticsCollection.Interrupted
                    : DiagnosticsCollection.Observed;
                long last = kept.Count == 0 ? afterSequence : kept[kept.Count - 1].Sequence;
                return new SessionDiagnosticsReading(SessionDiagnosticsReadingStatus.Read,
                    ImmutableArray.CreateRange(kept), last, collection,
                    Total(_consoleReceivedFolded, counts.Received),
                    Total(_consoleDroppedFolded, counts.Dropped),
                    Total(_consoleDroppedBytesFolded, counts.DroppedBoundedBytes),
                    _consoleCountsExactFolded && counts.Exact && _consoleActing == 0,
                    _consoleActing, _retired);
            }
        }

        private void RenewConsoleWindow()
        {
            ConsoleWindowCounts counts = _consoleWindow.ReadConsole();
            _consoleReceivedFolded = Total(_consoleReceivedFolded, counts.Received);
            _consoleDroppedFolded = Total(_consoleDroppedFolded, counts.Dropped);
            _consoleDroppedBytesFolded = Total(_consoleDroppedBytesFolded, counts.DroppedBoundedBytes);
            if (!counts.Exact) _consoleCountsExactFolded = false;
            _consoleWindow.Reset();
        }

        private long Total(long folded, long window)
        {
            if (folded > long.MaxValue - window) { _consoleCountsExactFolded = false; return long.MaxValue; }
            return folded + window;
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

        //◆ Invariant:    Remove only the recorded direct owned leaf. Reject reparse storage; a check-to-native-call
        //◆               directory swap is a protected-storage limit.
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
                return ProfileFact(profile, BrowserProfileCleanupStatus.Retained,
                    "filesystem-refused:" + Describe(failure) + ":0x" + failure.HResult.ToString("x8", CultureInfo.InvariantCulture));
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

        //◆ Invariant:    Only actual not-found beneath the established parent means absence. Query failures remain
        //◆               retained.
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
                "--disable-gpu",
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

        private ProviderStatus Connect(string endpoint, string asset, MonotonicCut cut, CancellationToken cancellation, out IBrowser browser, out string providerCode)
        {
            browser = null;
            providerCode = null;
            Ended admitted = Admitted(cut, cancellation);
            if (admitted != Ended.Completed) return Unsettled(admitted, "connect-not-admitted", ref providerCode);
            IPlaywright driver;
            ProviderStatus started = StartDriver(asset, cut, cancellation, out driver, out providerCode);
            if (started != ProviderStatus.Done) return started;
            admitted = Admitted(cut, cancellation);
            if (admitted != Ended.Completed) return Unsettled(admitted, "connect-not-admitted", ref providerCode);
            int timeout = Milliseconds(cut);
            Task<IBrowser> connect = Run(() => driver.Chromium.ConnectOverCDPAsync(endpoint, new BrowserTypeConnectOverCDPOptions { Timeout = timeout }));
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

        //◆ BoundInference:
        //◆   From:       Announcement census
        //◆   Warrants:   An exclusive-create collision discloses another announcer. An unreadable census provides no
        //◆               count for identification or release.
        //◆ Invariant:    Enumeration failure is answered here so an escaping exception cannot strand this started
        //◆               driver.
        private const int Unreadable = -1;

        //◆ BoundInference:
        //◆   From:       Retirement diagnosis
        //◆   Warrants:   Snapshot of the reached custody phase, pin and identity readings, and unjoined work. Released
        //◆               means channel and pin gone, even after refusal. The text omits the secret and independently
        //◆               establishes no join, identity or exit.
        internal string ReadRetirementDiagnosis()
        {
            bool cutAdmitted;
            int cutFaultsEver;
            string cutLastFault;
            _cut.ReadAttempts(out cutAdmitted, out cutFaultsEver, out cutLastFault);
            lock (_gate)
            {
                string adopted = _driverProcess == null
                    ? "none"
                    : _driverProcess.Pid.ToString(CultureInfo.InvariantCulture) + "@" + _driverProcess.StartTime.UtcDateTime.ToString("o", CultureInfo.InvariantCulture);
                string custody = _custody == null ? "none"
                    : _custody.Pin == IntPtr.Zero && _custody.Witness == null ? "released"
                    : _custody.Authenticated ? "authenticated"
                    : _custody.Pin != IntPtr.Zero ? "pinned" : "channel";
                return (_driverIdentity ?? "none")
                    + "; adopted " + adopted
                    + "; release " + (_driverRelease ?? "not-asked")
                    + "; standing " + (_driverStanding ?? "not-observed")
                    + "; exitObserved " + (_driverExitObserved ? "true" : "false")
                    + "; custody " + custody
                    + "; resume " + (_driverResume ?? "not-asked")
                    + "; pending " + PendingLocked()
                    + "; callbacks " + _callbacks.ToString(CultureInfo.InvariantCulture)
                    + "; evidenceAdmission " + (_evidenceCallbacksClosed ? "closed" : "open")
                    + "; setups " + _opens.ToString(CultureInfo.InvariantCulture)
                    + "; connecting " + Standing(_connecting)
                    + "; startingDriver " + Standing(_startingDriver)
                    + "; cutPhase " + (_cutPhase ?? "none")
                    + "; cutAdmitted " + (cutAdmitted ? "true" : "false")
                    + "; cutFaultsEver " + cutFaultsEver.ToString(CultureInfo.InvariantCulture) + "/" + (cutLastFault ?? "none")
                    + "; pages " + PagesLocked();
            }
        }

        //◆ Scope:        Diagnostic cast trace for branch w/cast-trace-1115 only. Off unless TraceCast(true) is
        //◆               called before Open. Entries append to memory; formatting happens only on read.
        private volatile bool _castTraceOn;
        private readonly object _castTraceGate = new object();
        private readonly List<CastTraceEntry> _castTrace = new List<CastTraceEntry>();

        private sealed class CastTraceEntry
        {
            internal string Kind;
            internal long Tick;
            internal string Text;
            internal string Image;
        }

        internal void TraceCast(bool on)
        {
            _castTraceOn = on;
        }

        //◆ Scope:        Diagnostic cast cures, round 2: 0 none, 1 restart after Load, 2 start after Load, 3 start
        //◆               after the page has drawn the given number of animation frames.
        private volatile int _castCure;
        private volatile int _castCureParameter;

        internal void CureCast(int cure, int parameter)
        {
            _castCureParameter = parameter;
            _castCure = cure;
        }

        private int CastCure
        {
            get { return _castCure; }
        }

        private int CastCureParameter
        {
            get { return _castCureParameter; }
        }

        private bool CastTracing
        {
            get { return _castTraceOn; }
        }

        private long TraceTick()
        {
            return _time.GetTimestamp();
        }

        private void TraceAdd(string kind, long tick, string text, string image)
        {
            var entry = new CastTraceEntry { Kind = kind, Tick = tick, Text = text, Image = image };
            lock (_castTraceGate) _castTrace.Add(entry);
        }

        private void TraceSettled(string kind, Task task)
        {
            if (task == null) return;
            task.ContinueWith(done =>
            {
                long tick = _time.GetTimestamp();
                string text = done.Status.ToString();
                if (done.Exception != null)
                {
                    Exception inner = done.Exception.GetBaseException();
                    text += " " + Describe(done.Exception) + ": " + inner.Message;
                }
                TraceAdd(kind, tick, text, null);
            }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }

        internal string ReadCastTrace()
        {
            var text = new System.Text.StringBuilder();
            lock (_castTraceGate)
            {
                int image = 0;
                foreach (CastTraceEntry entry in _castTrace)
                {
                    text.Append(entry.Kind).Append('\t').Append(entry.Tick.ToString(CultureInfo.InvariantCulture)).Append('\t')
                        .Append(entry.Image == null ? "-" : "img" + (++image).ToString(CultureInfo.InvariantCulture)).Append('\t')
                        .Append(entry.Text ?? "").Append('\n');
                }
            }
            return text.ToString();
        }

        internal ImmutableArray<string> ReadCastTraceImages()
        {
            var images = ImmutableArray.CreateBuilder<string>();
            lock (_castTraceGate)
            {
                foreach (CastTraceEntry entry in _castTrace)
                    if (entry.Image != null) images.Add(entry.Image);
            }
            return images.ToImmutable();
        }

        internal string TraceEvaluate(IProviderPage page, string script)
        {
            var sdk = page as SdkPage;
            if (sdk == null) return "no-sdk-page";
            return sdk.TraceEvaluate(script);
        }

        private ICDPSession _chromeTraceSession;
        private readonly List<string> _chromeTraceChunks = new List<string>();
        private TaskCompletionSource<bool> _chromeTraceDone;

        internal string ChromeTraceStart(string categories)
        {
            IBrowser browser;
            lock (_gate) browser = _browser;
            if (browser == null) return "no-browser";
            Task<ICDPSession> create = Run(() => browser.NewBrowserCDPSessionAsync());
            if (!create.Wait(10000) || create.Status != TaskStatus.RanToCompletion) return "session-failed";
            ICDPSession session = create.Result;
            var done = new TaskCompletionSource<bool>();
            lock (_castTraceGate)
            {
                _chromeTraceSession = session;
                _chromeTraceDone = done;
                _chromeTraceChunks.Clear();
            }
            session.Event("Tracing.dataCollected").OnEvent += (sender, message) =>
            {
                if (message == null) return;
                JsonElement value;
                if (!message.Value.TryGetProperty("value", out value)) return;
                string chunk = value.GetRawText();
                lock (_castTraceGate) _chromeTraceChunks.Add(chunk);
            };
            session.Event("Tracing.tracingComplete").OnEvent += (sender, message) => done.TrySetResult(true);
            var config = new Dictionary<string, object> { { "recordMode", "recordContinuously" }, { "includedCategories", categories.Split(',') } };
            var start = new Dictionary<string, object> { { "transferMode", "ReportEvents" }, { "traceConfig", config } };
            Task started = Run(() => session.SendAsync("Tracing.start", start));
            if (!started.Wait(10000)) return "start-timeout";
            if (started.Status != TaskStatus.RanToCompletion) return "start-" + Describe(started.Exception);
            return "started";
        }

        internal string ChromeTraceStop(out string events)
        {
            events = null;
            ICDPSession session;
            TaskCompletionSource<bool> done;
            lock (_castTraceGate)
            {
                session = _chromeTraceSession;
                done = _chromeTraceDone;
            }
            if (session == null || done == null) return "not-started";
            Task ended = Run(() => session.SendAsync("Tracing.end", null));
            if (!ended.Wait(10000)) return "end-timeout";
            bool complete = done.Task.Wait(20000);
            var text = new StringBuilder("[");
            lock (_castTraceGate)
            {
                for (int at = 0; at < _chromeTraceChunks.Count; at++)
                {
                    string chunk = _chromeTraceChunks[at].Trim();
                    if (chunk.Length < 2) continue;
                    string inner = chunk.Substring(1, chunk.Length - 2).Trim();
                    if (inner.Length == 0) continue;
                    if (text.Length > 1) text.Append(',');
                    text.Append(inner);
                }
                _chromeTraceSession = null;
                _chromeTraceDone = null;
            }
            text.Append(']');
            events = text.ToString();
            Task detached = Run(() => session.DetachAsync());
            detached.Wait(10000);
            return complete ? "complete" : "incomplete";
        }

        private static string Standing(Task task)
        {
            return task == null ? "none" : task.Status.ToString();
        }

        //◆ BoundInference:
        //◆   From:       Pending diagnosis
        //◆   Warrants:   Snapshot of held tasks grouped by their actual state and submitting member. The cut-admission
        //◆               bit records admission only.
        //◆   LeavesOpen: Whether admitted teardown has been scheduled before a task enters the ledger.
        private string PendingLocked()
        {
            if (_pending.Count == 0) return "0";
            var grouped = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach (KeyValuePair<Task, string> each in _pending)
            {
                string standing = (each.Value ?? "unnamed") + ":"
                    + (each.Key == null ? "none" : each.Key.Status.ToString());
                int seen;
                grouped[standing] = grouped.TryGetValue(standing, out seen) ? seen + 1 : 1;
            }
            string described = _pending.Count.ToString(CultureInfo.InvariantCulture) + "[";
            foreach (KeyValuePair<string, int> group in grouped)
                described += group.Key + "=" + group.Value.ToString(CultureInfo.InvariantCulture) + ",";
            return described + "]";
        }

        private string PagesLocked()
        {
            if (_pages.Count == 0) return "0";
            string described = _pages.Count.ToString(CultureInfo.InvariantCulture) + "[";
            foreach (SdkPage page in _pages) described += page.RetirementStandingLocked() + "|";
            return described + "]";
        }

        //◆ Invariant:    SDK receives at least one whole millisecond only after admission under the original cut.
        private int Milliseconds(MonotonicCut cut)
        {
            double remaining = cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp)).TotalMilliseconds;
            if (remaining < 1) return 1;
            return remaining > int.MaxValue ? int.MaxValue : (int)remaining;
        }

        //◆ Invariant:    A failed Open never publishes a page. Close its context even if acquired late; retain any
        //◆               owned page for joined retirement.
        private ProviderStatus OpenPage(IBrowser browser, BrowserLaunchTerms launch, SessionRef session, MonotonicCut cut, CancellationToken cancellation, out IProviderPage page, ref string providerCode, out ProviderDiagnostics diagnostics)
        {
            diagnostics = new ProviderDiagnostics(ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.NotCollected);
            page = null;
            Ended ended = Admitted(cut, cancellation);
            if (ended != Ended.Completed) return Unsettled(ended, "context-not-admitted", ref providerCode);
            Task<IBrowserContext> context = Run(() => browser.NewContextAsync(new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = launch.ViewportWidth, Height = launch.ViewportHeight } }));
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
            Task viewport = Run(() => created.Result.SetViewportSizeAsync(launch.ViewportWidth, launch.ViewportHeight));
            ended = Await(viewport, cut, cancellation);
            lock (_gate) retired = _retired;
            if (retired) return Withdrawn(opened, "provider-retired", ProviderStatus.Failed, ref providerCode, out diagnostics);
            if (ended != Ended.Completed) return Withdrawn(opened, "viewport:" + ended.ToString(), ended == Ended.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown, ref providerCode, out diagnostics);
            if (viewport.Status != TaskStatus.RanToCompletion) return Withdrawn(opened, "viewport:" + Describe(viewport.Exception), Disconnected() ? ProviderStatus.Closed : ProviderStatus.Failed, ref providerCode, out diagnostics);
            string fit;
            ended = FitContents(context.Result, created.Result, launch.ViewportWidth, launch.ViewportHeight, cut, cancellation, out _, out fit);
            lock (_gate) retired = _retired;
            if (retired) return Withdrawn(opened, "provider-retired", ProviderStatus.Failed, ref providerCode, out diagnostics);
            if (ended != Ended.Completed) return Withdrawn(opened, fit + ":" + ended.ToString(), ended == Ended.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown, ref providerCode, out diagnostics);
            if (fit != null) return Withdrawn(opened, fit, Disconnected() ? ProviderStatus.Closed : ProviderStatus.Failed, ref providerCode, out diagnostics);
            diagnostics = opened.OpeningDiagnostics();
            page = opened;
            providerCode = "opened";
            return ProviderStatus.Done;
        }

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

        private Ended Admitted(MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return Ended.Expired;
            if (end == CutEnd.Withdrawn) return Ended.Cancelled;
            return Ended.Completed;
        }

        //◆ Invariant:    A task ends Completed only if it completed and the original cut and withdrawal still admit
        //◆               the caller afterwards; Await alone lets a completed task outrank a lapsed cut.
        private Ended Confirmed(Task task, MonotonicCut cut, CancellationToken cancellation)
        {
            Ended ended = Await(task, cut, cancellation);
            return ended == Ended.Completed ? Admitted(cut, cancellation) : ended;
        }

        //◆ Invariant:    Make the page window's contents size the viewport: look up the window, then set its contents
        //◆               size, each owned, confirmed under the original cut and admitted again before the next
        //◆               submission. Code is null only when the size is set; nothing restores an earlier size.
        //◆               The temporary session is detached only after its last submitted call settles, also when
        //◆               that call or the session itself arrives after the helper returned.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     A contents size that cannot be confirmed fails the open or the viewport change.
        //◇   Because:    Evidence that silently lacks part of the page is worse than a session that says why it
        //◇               could not start. The price is that a browser without this method cannot run.
        //◇ CiteReliedOnFact:
        //◇   Source:     Chrome DevTools Protocol, Browser domain (experimental), observed on Chrome for Testing
        //◇               149 and Chrome 157.
        //◇   Fact:       In new headless the content view follows the window's content area after a relayout;
        //◇               Browser.setContentsSize sizes that area exactly, whatever the window furniture.
        private Ended FitContents(IBrowserContext context, IPage page, int width, int height, MonotonicCut cut,
            CancellationToken cancellation, out Task pending, out string code)
        {
            pending = null;
            code = "contents-session";
            Ended ended = Admitted(cut, cancellation);
            if (ended != Ended.Completed) return ended;
            Task<ICDPSession> session = Run(() => context.NewCDPSessionAsync(page));
            pending = session;
            try
            {
                ended = Confirmed(session, cut, cancellation);
                if (session.Status != TaskStatus.RanToCompletion || session.Result == null)
                {
                    if (ended == Ended.Completed) code += ":" + Describe(session.Exception);
                    return ended;
                }
                if (ended != Ended.Completed) return ended;
                code = "contents-window";
                Task<JsonElement?> window = Run(() => session.Result.SendAsync("Browser.getWindowForTarget"));
                pending = window;
                ended = Confirmed(window, cut, cancellation);
                if (ended != Ended.Completed) return ended;
                JsonElement id;
                int windowId;
                if (window.Status != TaskStatus.RanToCompletion || !window.Result.HasValue || window.Result.Value.ValueKind != JsonValueKind.Object
                    || !window.Result.Value.TryGetProperty("windowId", out id) || id.ValueKind != JsonValueKind.Number || !id.TryGetInt32(out windowId))
                {
                    code += ":" + (window.Status == TaskStatus.RanToCompletion ? "no-window-id" : Describe(window.Exception));
                    return ended;
                }
                code = "contents-size";
                var size = new Dictionary<string, object> { { "windowId", windowId }, { "width", width }, { "height", height } };
                Task<JsonElement?> sized = Run(() => session.Result.SendAsync("Browser.setContentsSize", size));
                pending = sized;
                ended = Confirmed(sized, cut, cancellation);
                if (ended == Ended.Completed) code = sized.Status == TaskStatus.RanToCompletion ? null : code + ":" + Describe(sized.Exception);
                return ended;
            }
            finally
            {
                Own(pending.ContinueWith(last =>
                {
                    lock (_gate) if (_retired) return;
                    if (session.Status == TaskStatus.RanToCompletion && session.Result != null) Run(() => session.Result.DetachAsync());
                }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default));
            }
        }

        private static ProviderStatus Unsettled(Ended ended, string stage, ref string providerCode)
        {
            providerCode = stage + ":" + ended.ToString();
            return ended == Ended.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown;
        }

        //◆ Invariant:    Only one owned teardown attempt acts. Retry after a fault or for an object the prior attempt
        //◆               could not cover. Never request a second successful close of the same object.
        //◆ Duty:
        //◆   Actor:      Provider
        //◆   Do:         Request SDK connection closes before a peer can be stopped. Run waits and blocking driver
        //◆               disposal on owned work. Defer only the driver while unauthenticated custody still needs its
        //◆               answer; the first zero-cut stop can still request connection closes.
        //◇ CiteReliedOnFact:
        //◇   Source:     Pinned Playwright SDK transport
        //◇   Fact:       Close can wait without a bound for driver exit. IsClosed can become true before another close
        //◇               joins.
        private void DisconnectOwned()
        {
            IBrowser closeBrowser;
            IBrowser closeLate;
            IPlaywright disposeDriver;
            lock (_gate)
            {
                IBrowser late = _connecting != null && _connecting.Status == TaskStatus.RanToCompletion && _connecting.Result != null && !ReferenceEquals(_connecting.Result, _browser) ? _connecting.Result : null;
                IPlaywright acquired = _driver ?? (_startingDriver != null && _startingDriver.Status == TaskStatus.RanToCompletion ? _startingDriver.Result : null);
                IPlaywright lateDriver = acquired != null && DeferringDriverLocked() ? null : acquired;
                //◆ Invariant:    Without an acquired SDK object there is no teardown task. Setup remains an independent
                //◆               quiet prerequisite.
                if (_browser == null && late == null && lateDriver == null) return;
                bool fresh = !ReferenceEquals(_browser, _cutBrowser) || !ReferenceEquals(late, _cutLate) || !ReferenceEquals(lateDriver, _cutDriver);
                bool threw = _cut.Faulted;
                if (!_cut.TryBegin(fresh)) return;
                IBrowser browser = _browser;
                IBrowser askBrowser = threw || !ReferenceEquals(browser, _cutBrowser) ? browser : null;
                IBrowser askLate = threw || !ReferenceEquals(late, _cutLate) ? late : null;
                IPlaywright askDriver = threw || !ReferenceEquals(lateDriver, _cutDriver) ? lateDriver : null;
                _cutBrowser = browser;
                _cutLate = late;
                _cutDriver = lateDriver;
                closeBrowser = askBrowser;
                closeLate = askLate;
                disposeDriver = askDriver;
            }
            Own(TeardownAsync(closeBrowser, closeLate, disposeDriver));
        }

        //◆ Invariant:    Only an unauthenticated retained channel can defer driver disposal. An admitted lease expiry
        //◆               ends deferral even when the handshake never gets another look.
        private bool DeferringDriverLocked()
        {
            DriverCustody custody = _custody;
            if (custody == null || custody.Authenticated || custody.Witness == null) return false;
            if (!custody.Leased) return true;
            return custody.Lease.End(_time.GetElapsedTime(custody.Lease.EntryTimestamp), false) == CutEnd.None;
        }

        //◆ Duty:
        //◆   Actor:      Teardown
        //◆   Do:         Start both connection closes before the first await. Await both even after failure, then
        //◆               dispose the driver so transport outlives its requests. Keep the first failure and end the
        //◆               attempt ledger before the task completes.
        //◆ BoundInference:
        //◆   From:       Disposal returned
        //◆   Warrants:   The disposal call ended.
        //◆   LeavesOpen: Whether the driver process exited.
        private async Task TeardownAsync(IBrowser browser, IBrowser late, IPlaywright driver)
        {
            CutPhase("entered");
            Task closingLate = late == null ? null : StartClose(late, "late");
            Task closingBrowser = browser == null ? null : StartClose(browser, "browser");
            Exception failure = await Joined(closingLate, "late-close-awaiting").ConfigureAwait(false);
            Exception closed = await Joined(closingBrowser, "browser-close-awaiting").ConfigureAwait(false);
            Task disposing = null;
            if (driver != null)
            {
                disposing = Task.Run(() => driver.Dispose());
                CutPhase("driver-dispose-queued");
            }
            Exception disposed = await Joined(disposing, "driver-dispose-awaiting").ConfigureAwait(false);
            failure = failure ?? closed ?? disposed;
            CutPhase(failure == null ? "ended" : "ended-throwing");
            _cut.Ended(failure == null ? null : Describe(failure));
        }

        //◆ Duty:
        //◆   Actor:      Teardown
        //◆   Do:         Detach the disconnect handler before CloseAsync. Convert a synchronous throw to the task’s
        //◆               fault; the aggregate attempt owns the wait. Distinguish about-to-call from returned-task
        //◆               diagnostics.
        //◇ CiteReliedOnFact:
        //◇   Source:     Playwright CDP connection API
        //◇   Fact:       CloseAsync is the public end of the connection and can raise Disconnected with Chrome still
        //◇               alive. An actual loss between detach and own close cannot be distinguished here.
        private Task StartClose(IBrowser browser, string which)
        {
            CutPhase(which + "-close-calling");
            try
            {
                browser.Disconnected -= OnDisconnected;
                Task closing = browser.CloseAsync(new BrowserCloseOptions { Reason = "mega-provider-retire" })
                    ?? Task.FromResult(true);
                CutPhase(which + "-close-submitted");
                return closing;
            }
            catch (Exception failure)
            {
                var refused = new TaskCompletionSource<bool>();
                refused.SetException(failure);
                return refused.Task;
            }
        }

        private async Task<Exception> Joined(Task started, string phase)
        {
            if (started == null) return null;
            CutPhase(phase);
            try
            {
                await started.ConfigureAwait(false);
                return null;
            }
            catch (Exception failure)
            {
                return failure;
            }
        }

        //◆ BoundInference:
        //◆   From:       Cut phase
        //◆   Warrants:   The last step entered, under the gate.
        //◆   LeavesOpen: Whether the step returned, settled or faulted.
        private void CutPhase(string phase)
        {
            lock (_gate) _cutPhase = phase;
        }

        //◆ Invariant:    Read cut admission and ledger under the same gate. A teardown is counted from admission
        //◆               through its owned task, including the gap before the task is registered. Keep the gate order:
        //◆               provider then CutAttempts; the latter calls nothing.
        //◆ BoundInference:
        //◆   From:       Quiet
        //◆   Warrants:   No task, callback, setup or cut attempt acts and the last cut did not throw. Exact driver exit
        //◆               requires a separate witness.
        //◆   LeavesOpen: The SDK transport's internal state.
        private int Acting()
        {
            lock (_gate) return ActingLocked();
        }

        private int ActingLocked()
        {
            int acting = _pending.Count + _callbacks;
            _cut.ReadAttempts(out bool admitted, out _, out _);
            if (admitted || _cut.Faulted) acting++;
            if (_connecting != null && !_connecting.IsCompleted) acting++;
            if (_startingDriver != null && !_startingDriver.IsCompleted) acting++;
            foreach (SdkPage page in _pages) acting += page.ActingLocked();
            return acting;
        }

        //◆ Invariant:    The final Done check re-reads quiet and Open setup under the same gate that closes evidence
        //◆               admission. Previously admitted callbacks stay counted. The loss-only disconnect entry stays
        //◆               admissible.
        //◆ BoundInference:
        //◆   From:       Evidence admission closed
        //◆   Warrants:   No further evidence callback is admitted. A loss-only disconnect can still be received.
        //◆   LeavesOpen: Whether context or page closure will be observable after cast ends through exact driver exit.
        private bool CloseEvidenceAdmission(out int acting)
        {
            lock (_gate)
            {
                acting = ActingLocked();
                if (acting != 0 || _opens != 0) return false;
                foreach (SdkPage page in _pages) page.SettleDiagnosticClose(final: true);
                _evidenceCallbacksClosed = true;
                return true;
            }
        }

        private int SetupsActing()
        {
            lock (_gate) return _opens;
        }

        //◆ Invariant:    End quiet subscriptions on each retirement pass before counting acting work; no prior
        //◆               Unsubscribe is required.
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

        //◆ Invariant:    Own a submitted SDK task until completion. A synchronous exception becomes its task’s failure.
        private Task Run(Func<Task> start, [CallerMemberName] string origin = null)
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
            Own(task, origin);
            return task;
        }

        private Task<T> Run<T>(Func<Task<T>> start, [CallerMemberName] string origin = null)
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
            Own(task, origin);
            return task;
        }

        private void Own(Task task, [CallerMemberName] string origin = null)
        {
            lock (_gate)
            {
                if (task.IsCompleted) return;
                _pending.Add(new KeyValuePair<Task, string>(task, origin));
            }
            task.ContinueWith(Settled, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }

        private void Settled(Task task)
        {
            lock (_gate)
            {
                for (int at = 0; at < _pending.Count; at++)
                {
                    if (!ReferenceEquals(_pending[at].Key, task)) continue;
                    _pending.RemoveAt(at);
                    return;
                }
            }
        }

        //◆ Invariant:    The caller waits for task, original elapsed cut or withdrawal. Returning early does not
        //◆               abandon the SDK task.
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

        //◆ Invariant:    Record the first received disconnect as a loss even during or after retirement. Own close
        //◆               detaches its handler first; a previously captured callback can still be genuine. Count the
        //◆               callback through its return.
        //◆ Scope:
        //◆   Covers:     Receipt and loss only.
        //◆   Excludes:   An inferred cause or any new evidence, effect, resource or task.
        private void OnDisconnected(object sender, IBrowser browser)
        {
            EnterLossObservation();
            try
            {
                RecordDisconnect();
            }
            finally
            {
                ExitCallback();
            }
        }

        private void RecordDisconnect()
        {
            ClockReading reading = _observation.ReadClock();
            lock (_gate)
            {
                _losses++;
                if (!_disconnect.Disconnected) _disconnect = new ProviderDisconnect(true, reading == null ? null : reading.Observed);
            }
        }

        //◆ Invariant:    Check admission and increment the evidence-callback count under one gate. Refused entry counts
        //◆               and publishes nothing; loss observations use their own admission.
        private bool EnterEvidenceCallback()
        {
            lock (_gate)
            {
                if (_evidenceCallbacksClosed) return false;
                _callbacks++;
                return true;
            }
        }

        private void EnterLossObservation()
        {
            lock (_gate) _callbacks++;
        }

        private void ExitCallback()
        {
            lock (_gate) _callbacks--;
        }


        //◇ CiteReliedOnFact:
        //◇   Source:     Pinned Playwright SDK
        //◇   Fact:       PlaywrightException is public, TargetClosedException is internal, and elapsed SDK waits use
        //◇               System.TimeoutException. Fixed type categories carry no exception text or outcome authority.
        private static string Describe(Exception failure)
        {
            Exception inner = Unwrap(failure);
            if (inner == null) return "unknown";
            if (inner is OperationCanceledException) return "cancelled";
            if (inner is ObjectDisposedException) return "disposed";
            if (inner is TimeoutException) return "timeout";
            if (inner is IOException) return "io";
            if (inner is UnauthorizedAccessException) return "access";
            if (inner is PlaywrightException) return "playwright";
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Count omitted bytes in bounded surrogate-safe slices.
        //◇   Because:    Framework 4.7.2 offers a character-array slice, not a string slice.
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

        private static string Bounded(string text, out int omittedBytes)
        {
            omittedBytes = 0;
            if (text == null) return null;
            if (text.Length <= DiagnosticCharacters) return text;
            omittedBytes = CountOmittedUtf8(text, DiagnosticCharacters);
            return text.Substring(0, DiagnosticCharacters);
        }

        private enum Ended { Completed, Expired, Cancelled }
    }
}
