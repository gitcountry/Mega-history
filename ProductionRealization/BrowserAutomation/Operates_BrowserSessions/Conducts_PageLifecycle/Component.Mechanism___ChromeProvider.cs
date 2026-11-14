//◆ Scope: Adapt owned Chrome pages to Playwright CDP operations over the SDK connection.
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
    internal sealed class ChromeProvider : IChromeProvider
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

        //◇ CiteReliedOnFact:
        //◇   Source:     Windows process creation time
        //◇   Fact:       Read FILETIME from the retained process handle; this matches B1’s exact birth coordinate.
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(int desiredAccess, bool inheritHandle, int processId);

        [DllImport("kernel32.dll", EntryPoint = "GetProcessTimes", SetLastError = true)]
        private static extern bool GetProcessTimes(IntPtr process, out long creation, out long exit, out long kernel, out long user);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

        [DllImport("kernel32.dll")]
        private static extern int GetCurrentProcessId();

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

        //◆ Invariant:    Identify the driver while CreateAsync is pending. A wedged start may never yield an SDK
        //◆               object. A late result stays for cleanup.
        //◆ Duty:
        //◆   Actor:      Provider
        //◆   Do:         Restore admission environment immediately after synchronous submission, even on failure.
        //◆               Remove the staging directory unless retained custody owns it; only retirement may resume an
        //◆               unfinished handshake.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use the existing serialized create phase.
        //◇   Because:    Only one provider start can reach driver creation.
        private ProviderStatus StartDriver(string asset, MonotonicCut cut, CancellationToken cancellation, out IPlaywright driver, out string providerCode)
        {
            driver = null;
            providerCode = null;
            OwnedScope scope;
            lock (_gate)
            {
                if (_retired) { providerCode = "provider-retired"; return ProviderStatus.Failed; }
                driver = _driver;
                if (driver != null) return ProviderStatus.Done;
                scope = _scope;
            }
            Task<IPlaywright> starting;
            string staged = null;
            try
            {
                staged = StageWitnessDirectory();
                if (staged == null)
                {
                    providerCode = "witness-stage-refused";
                    return ProviderStatus.Failed;
                }
                string priorOptions = Environment.GetEnvironmentVariable(NodeOptionsVariable);
                string priorAdmission = Environment.GetEnvironmentVariable(WitnessVariable);
                bool admissionSet = false;
                bool optionsSet = false;
                //◆ Invariant:    This scope is the whole lifetime of the staged process environment: it ends at the
                //◆               submission that inherits it, before identification waits on the same cut.
                try
                {
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Transfer channel custody before synchronous CreateAsync submission.
                    //◇   Because:    Submission may spend the whole cut before any identification step runs.
                    Environment.SetEnvironmentVariable(WitnessVariable, Admission(staged, asset, priorOptions, cut));
                    admissionSet = true;
                    Environment.SetEnvironmentVariable(NodeOptionsVariable, Required(priorOptions, asset));
                    optionsSet = true;
                    //◆ Invariant:    Submission is this start’s first irreversible act and consumes the sole attempt.
                    //◆               Admit it on the original cut and token after staging, so an elapsed or withdrawn
                    //◆               start submits no driver, retains no custody and leaves its stage to drain.
                    Ended admission = Admitted(cut, cancellation);
                    if (admission != Ended.Completed) return Unsettled(admission, "driver-not-admitted", ref providerCode);
                    Retain(new DriverCustody(staged));
                    lock (_gate) _driverCreated = true;
                    starting = Run(() => Playwright.CreateAsync());
                    lock (_gate) _startingDriver = starting;
                }
                finally
                {
                    try
                    {
                        if (optionsSet) Environment.SetEnvironmentVariable(NodeOptionsVariable, priorOptions);
                    }
                    finally
                    {
                        if (admissionSet) Environment.SetEnvironmentVariable(WitnessVariable, priorAdmission);
                    }
                }
                Identify(scope, cut, cancellation);
            }
            finally { ReleaseStagedWitness(staged); }
            Ended ended = Await(starting, cut, cancellation);
            if (ended != Ended.Completed) return Unsettled(ended, "driver", ref providerCode);
            if (starting.Status != TaskStatus.RanToCompletion || starting.Result == null)
            {
                providerCode = "driver:" + Describe(starting.Exception);
                return ProviderStatus.Failed;
            }
            lock (_gate)
            {
                if (_retired) { providerCode = "provider-retired"; return ProviderStatus.Failed; }
                _driver = starting.Result;
                _startingDriver = null;
            }
            driver = starting.Result;
            return ProviderStatus.Done;
        }

        //◆ Precondition: Adopt only the uniquely authenticated announcement for this start. PID, image, parentage and
        //◆               timing cannot authenticate it.
        //◆ BoundInference:
        //◆   From:       B1 adoption
        //◆   Warrants:   B1 now holds this exact pin. Every other path retains the reached custody phase and owes a
        //◆               truthful exit; unidentified candidates grant no stop authority.
        private void Identify(OwnedScope scope, MonotonicCut cut, CancellationToken cancellation)
        {
            if (scope == null) { RecordDriverIdentity("scope-unknown"); return; }
            DriverCustody custody;
            lock (_gate)
            {
                custody = _custody;
                if (custody == null || custody.Witness == null) { RecordDriverIdentity("channel-unavailable"); return; }
                if (_custodyBusy) { RecordDriverIdentity("custody-busy"); return; }
                _custodyBusy = true;
            }
            try
            {
                if (IdentifyOnce(custody, cut, cancellation) != Reached.Established) return;
                if (Admitted(cut, cancellation) != Ended.Completed) { RecordDriverIdentity("register-not-admitted"); return; }
                RegisterResult adopted;
                try { adopted = _processes.Register(new RegisterRequest(scope, custody.Pid, custody.Birth, cut), cancellation); }
                catch (Exception failure) { RecordDriverIdentity("register:" + Describe(failure)); return; }
                if (adopted == null || adopted.Status != RegisterStatus.Registered || adopted.Process == null)
                {
                    RecordDriverIdentity("register:" + (adopted == null ? "none" : adopted.Status.ToString()));
                    return;
                }
                lock (_gate) _driverProcess = adopted.Process;
                RecordDriverIdentity("registered");
                ReleaseCustody(custody);
            }
            finally
            {
                lock (_gate) _custodyBusy = false;
            }
        }

        //◆ Invariant:    Initial identification may await announcement and answer within its original cut. Retirement
        //◆               instead resumes one phase without waiting.
        private Reached IdentifyOnce(DriverCustody custody, MonotonicCut cut, CancellationToken cancellation)
        {
            if (custody.Pin == IntPtr.Zero)
            {
                int pid;
                string secret;
                Reached announced = AwaitAnnounce(custody.Witness, cut, cancellation, out pid, out secret);
                if (announced != Reached.Established) return announced;
                Reached pinned = Pinned(custody, pid, secret);
                if (pinned != Reached.Established) return pinned;
            }
            Reached issued = Issued(custody);
            if (issued != Reached.Established) return issued;
            Reached answered = AwaitResponse(custody.Witness, custody.Pid, custody.Secret, custody.Nonce, custody.Challenge, cut, cancellation);
            if (answered != Reached.Established) return answered;
            return Confirmed(custody);
        }

        //◆ Invariant:    Skip established phases. Issue the challenge in the pin’s pass; read its answer on a later
        //◆               look.
        private Reached IdentifyStep(DriverCustody custody)
        {
            if (custody.Pin == IntPtr.Zero)
            {
                int announcers = Announcers(custody.Witness);
                if (announcers == Unreadable) { RecordDriverIdentity("announcers-unreadable"); return Reached.Refused; }
                if (announcers > 1) { RecordDriverIdentity("announcer-collision"); return Reached.Refused; }
                int pid;
                string secret;
                if (!ReadAnnounce(Path.Combine(custody.Witness, "announce.json"), out pid, out secret)) return Reached.Pending;
                Reached pinned = Pinned(custody, pid, secret);
                if (pinned != Reached.Established) return pinned;
            }
            Reached issued = Issued(custody);
            if (issued != Reached.Established) return issued;
            string text = ResponseText(custody.Witness);
            if (string.IsNullOrEmpty(text)) return Reached.Pending;
            if (!Verified(text, custody.Pid, custody.Secret, custody.Nonce, custody.Challenge))
            {
                RecordDriverIdentity("response-unverified");
                return Reached.Refused;
            }
            return Confirmed(custody);
        }

        //◆ Invariant:    Pin the announced process and read its birth before issuing a challenge. The pin by itself
        //◆               gives no identity or authority.
        private Reached Pinned(DriverCustody custody, int pid, string secret)
        {
            IntPtr candidate = OpenProcess(Synchronize | ProcessQueryLimitedInformation, false, pid);
            if (candidate == IntPtr.Zero)
            {
                RecordDriverIdentity("pin-refused:" + Marshal.GetLastWin32Error().ToString(CultureInfo.InvariantCulture));
                return Reached.Pending;
            }
            long creation;
            long exited;
            long kernel;
            long user;
            if (!GetProcessTimes(candidate, out creation, out exited, out kernel, out user))
            {
                RecordDriverIdentity("birth-unread:" + Marshal.GetLastWin32Error().ToString(CultureInfo.InvariantCulture));
                CloseHandle(candidate);
                return Reached.Pending;
            }
            lock (_gate)
            {
                custody.Pin = candidate;
                custody.Pid = pid;
                custody.Secret = secret;
                custody.Birth = new DateTimeOffset(DateTime.FromFileTimeUtc(creation), TimeSpan.Zero);
            }
            return Reached.Established;
        }

        //◆ Invariant:    Issue one challenge and retain it exactly. Re-entry must reuse the same challenge.
        private Reached Issued(DriverCustody custody)
        {
            if (custody.Challenge != null) return Reached.Established;
            string nonce = Unguessable();
            string challenge = Unguessable();
            if (nonce == null || challenge == null) { RecordDriverIdentity("challenge-unavailable"); return Reached.Pending; }
            try { File.WriteAllText(Path.Combine(custody.Witness, "challenge.json"), ChallengeDocument(nonce, challenge)); }
            catch (Exception failure) { RecordDriverIdentity("challenge:" + Describe(failure)); return Reached.Pending; }
            lock (_gate)
            {
                custody.Nonce = nonce;
                custody.Challenge = challenge;
            }
            return Reached.Established;
        }

        //◆ Invariant:    Authentication requires the unique holder’s verified post-pin answer before adoption. Release
        //◆               the channel when its purpose ends; the pin outlives it.
        private Reached Confirmed(DriverCustody custody)
        {
            int announcers = Announcers(custody.Witness);
            if (announcers == Unreadable) { RecordDriverIdentity("announcers-unreadable"); return Reached.Refused; }
            if (announcers != 1) { RecordDriverIdentity("announcer-collision"); return Reached.Refused; }
            lock (_gate) custody.Authenticated = true;
            ReleaseWitness(custody);
            return Reached.Established;
        }

        private enum Reached { Established, Pending, Refused }

        private Reached AwaitAnnounce(string staged, MonotonicCut cut, CancellationToken cancellation, out int pid, out string secret)
        {
            pid = 0;
            secret = null;
            string announce = Path.Combine(staged, "announce.json");
            while (true)
            {
                if (Admitted(cut, cancellation) != Ended.Completed) { RecordDriverIdentity("announce-not-admitted"); return Reached.Pending; }
                int announcers = Announcers(staged);
                if (announcers == Unreadable) { RecordDriverIdentity("announcers-unreadable"); return Reached.Refused; }
                if (announcers > 1) { RecordDriverIdentity("announcer-collision"); return Reached.Refused; }
                if (ReadAnnounce(announce, out pid, out secret)) return Reached.Established;
                CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                if (end != CutEnd.None)
                {
                    RecordDriverIdentity(end == CutEnd.Expired ? "announce-expired" : "announce-withdrawn");
                    return Reached.Pending;
                }
                Pause(WitnessPoll, cut, cancellation);
            }
        }

        //◆ Invariant:    Announcement must name this parent and the staged interpreter. Those checks alone do not
        //◆               authenticate the candidate.
        private bool ReadAnnounce(string announce, out int pid, out string secret)
        {
            pid = 0;
            secret = null;
            string text;
            try { text = File.Exists(announce) ? File.ReadAllText(announce) : null; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            if (string.IsNullOrEmpty(text)) return false;
            try
            {
                using (JsonDocument document = JsonDocument.Parse(text))
                {
                    JsonElement root = document.RootElement;
                    JsonElement announced;
                    JsonElement parent;
                    JsonElement image;
                    JsonElement key;
                    if (root.ValueKind != JsonValueKind.Object
                        || !root.TryGetProperty("pid", out announced) || !announced.TryGetInt32(out pid) || pid <= 0
                        || !root.TryGetProperty("ppid", out parent) || parent.ValueKind != JsonValueKind.Number
                        || !root.TryGetProperty("execPath", out image) || image.ValueKind != JsonValueKind.String
                        || !root.TryGetProperty("secret", out key) || key.ValueKind != JsonValueKind.String) return false;
                    int announcedParent;
                    if (!parent.TryGetInt32(out announcedParent) || announcedParent != OwnProcessId()) return false;
                    string interpreter = DriverInterpreter();
                    if (interpreter == null || !string.Equals(Path.GetFullPath(image.GetString()), interpreter, StringComparison.OrdinalIgnoreCase)) return false;
                    secret = key.GetString();
                    return !string.IsNullOrEmpty(secret);
                }
            }
            catch (JsonException) { return false; }
            catch (ArgumentException) { return false; }
        }

        private Reached AwaitResponse(string staged, int pid, string secret, string nonce, string challenge, MonotonicCut cut, CancellationToken cancellation)
        {
            while (true)
            {
                if (Admitted(cut, cancellation) != Ended.Completed) { RecordDriverIdentity("response-not-admitted"); return Reached.Pending; }
                string text = ResponseText(staged);
                if (!string.IsNullOrEmpty(text))
                {
                    if (Verified(text, pid, secret, nonce, challenge)) return Reached.Established;
                    RecordDriverIdentity("response-unverified");
                    return Reached.Refused;
                }
                CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                if (end != CutEnd.None)
                {
                    RecordDriverIdentity(end == CutEnd.Expired ? "response-expired" : "response-withdrawn");
                    return Reached.Pending;
                }
                Pause(WitnessPoll, cut, cancellation);
            }
        }

        private static string ResponseText(string staged)
        {
            try
            {
                string response = Path.Combine(staged, "response.json");
                return File.Exists(response) ? File.ReadAllText(response) : null;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (ArgumentException) { return null; }
        }

        private bool Verified(string text, int pid, string secret, string nonce, string challenge)
        {
            try
            {
                using (JsonDocument document = JsonDocument.Parse(text))
                {
                    JsonElement root = document.RootElement;
                    JsonElement answered;
                    JsonElement proof;
                    int responder;
                    if (root.ValueKind != JsonValueKind.Object
                        || !root.TryGetProperty("pid", out answered) || !answered.TryGetInt32(out responder) || responder != pid
                        || !root.TryGetProperty("mac", out proof) || proof.ValueKind != JsonValueKind.String) return false;
                    return Equal(proof.GetString(), Authentication(secret, pid, nonce, challenge));
                }
            }
            catch (JsonException) { return false; }
            catch (ArgumentException) { return false; }
        }

        private static string Authentication(string secret, int pid, string nonce, string challenge)
        {
            byte[] key = Encoding.UTF8.GetBytes(secret);
            byte[] message = Encoding.UTF8.GetBytes(pid.ToString(CultureInfo.InvariantCulture) + "|" + nonce + "|" + challenge);
            using (var authentication = new System.Security.Cryptography.HMACSHA256(key))
            {
                return Hexadecimal(authentication.ComputeHash(message));
            }
        }

        private static bool Equal(string answered, string expected)
        {
            if (answered == null || expected == null || answered.Length != expected.Length) return false;
            int difference = 0;
            for (int at = 0; at < expected.Length; at++) difference |= answered[at] ^ expected[at];
            return difference == 0;
        }

        private static string Hexadecimal(byte[] bytes)
        {
            var text = new StringBuilder(bytes.Length * 2);
            foreach (byte each in bytes) text.Append(each.ToString("x2", CultureInfo.InvariantCulture));
            return text.ToString();
        }

        private static string Unguessable()
        {
            try
            {
                var bytes = new byte[32];
                using (var source = new System.Security.Cryptography.RNGCryptoServiceProvider())
                {
                    source.GetBytes(bytes);
                }
                return Hexadecimal(bytes);
            }
            catch (Exception)
            {
                return null;
            }
        }

        //◆ BoundInference:
        //◆   From:       Announcement census
        //◆   Warrants:   An exclusive-create collision discloses another announcer. An unreadable census provides no
        //◆               count for identification or release.
        //◆ Invariant:    Enumeration failure is answered here so an escaping exception cannot strand this started
        //◆               driver.
        private const int Unreadable = -1;

        private static int Announcers(string staged)
        {
            try
            {
                int announced = File.Exists(Path.Combine(staged, "announce.json")) ? 1 : 0;
                foreach (string collision in Directory.EnumerateFiles(staged, "collision-*.json")) announced++;
                return announced;
            }
            catch (Exception)
            {
                return Unreadable;
            }
        }

        private string Admission(string staged, string asset, string priorOptions, MonotonicCut cut)
        {
            string interpreterEntry = DriverEntry();
            using (var bytes = new MemoryStream())
            {
                using (var writer = new Utf8JsonWriter(bytes))
                {
                    writer.WriteStartObject();
                    writer.WriteString("dir", staged);
                    writer.WriteString("cli", interpreterEntry);
                    writer.WriteNumber("ppid", OwnProcessId());
                    writer.WriteNumber("boundMs", WatchBound(cut));
                    if (priorOptions == null) writer.WriteNull("priorNodeOptions");
                    else writer.WriteString("priorNodeOptions", priorOptions);
                    writer.WriteEndObject();
                    writer.Flush();
                }
                return Encoding.UTF8.GetString(bytes.ToArray());
            }
        }

        private int WatchBound(MonotonicCut cut)
        {
            int identification = Milliseconds(cut);
            return identification > int.MaxValue - WitnessBoundMarginMilliseconds ? int.MaxValue : identification + WitnessBoundMarginMilliseconds;
        }

        private static string ChallengeDocument(string nonce, string challenge)
        {
            using (var bytes = new MemoryStream())
            {
                using (var writer = new Utf8JsonWriter(bytes))
                {
                    writer.WriteStartObject();
                    writer.WriteString("nonce", nonce);
                    writer.WriteString("value", challenge);
                    writer.WriteEndObject();
                    writer.Flush();
                }
                return Encoding.UTF8.GetString(bytes.ToArray());
            }
        }

        private static string Required(string priorOptions, string asset)
        {
            string requirement = "--require \"" + asset.Replace('\\', '/') + "\"";
            return string.IsNullOrEmpty(priorOptions) ? requirement : priorOptions + " " + requirement;
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     Staged Playwright distribution
        //◇   Fact:       Resolve the witness and SDK driver beside this assembly. Absence is reported rather than
        //◇               guessed around.
        private static string WitnessAsset()
        {
            return Beside("MegaAssets", "DriverStartupWitness.js");
        }

        private static string DriverEntry()
        {
            return Beside(".playwright", "package", "cli.js");
        }

        private static string DriverInterpreter()
        {
            return Beside(".playwright", "node", "win32_x64", "node.exe");
        }

        private static string Beside(params string[] parts)
        {
            try
            {
                string root = AppContext.BaseDirectory;
                if (string.IsNullOrEmpty(root)) return null;
                string path = root;
                foreach (string part in parts) path = Path.Combine(path, part);
                string full = Path.GetFullPath(path);
                return File.Exists(full) ? full : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static int OwnProcessId()
        {
            return GetCurrentProcessId();
        }

        //◆ Invariant:    Use and later remove only an exclusively created directory under the owned temporary root.
        private static string StageWitnessDirectory()
        {
            try
            {
                string staged = Path.Combine(Path.GetTempPath(), "mega-driver-witness-" + Guid.NewGuid().ToString("N"));
                return CreateDirectory(staged, IntPtr.Zero) ? staged : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static void RemoveStagedWitness(string staged)
        {
            if (staged == null) return;
            try { if (Directory.Exists(staged)) Directory.Delete(staged, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private void RecordDriverIdentity(string outcome)
        {
            lock (_gate) { if (_driverIdentity == null) _driverIdentity = outcome; }
        }

        //◆ Invariant:    One custodian sets each phase once: staged channel, pinned announcer, challenge, then
        //◆               authentication. The subject answers once; a new challenge would invalidate the only response.
        //◆ BoundInference:
        //◆   From:       Authenticated custody
        //◆   Warrants:   The verified unique announcer is this driver. Before authentication the pin warrants only an
        //◆               announcer’s identity.
        private sealed class DriverCustody
        {
            internal DriverCustody(string witness)
            {
                Witness = witness;
            }

            internal string Witness;
            internal IntPtr Pin;
            internal int Pid;
            internal DateTimeOffset Birth;
            internal string Secret;
            internal string Nonce;
            internal string Challenge;
            internal bool Authenticated;
            internal MonotonicCut Lease;
            internal bool Leased;
        }

        //◆ Invariant:    Retain custody once. Release any unexpected second handoff instead of replacing a live holder.
        private void Retain(DriverCustody custody)
        {
            bool taken;
            lock (_gate) { taken = _custody == null; if (taken) _custody = custody; }
            if (taken) return;
            RemoveStagedWitness(custody.Witness);
            if (custody.Pin != IntPtr.Zero) CloseHandle(custody.Pin);
        }

        private void ReleaseStagedWitness(string staged)
        {
            if (staged == null) return;
            lock (_gate)
            {
                if (_custody != null && string.Equals(_custody.Witness, staged, StringComparison.Ordinal)) return;
            }
            RemoveStagedWitness(staged);
        }

        private void ReleaseWitness(DriverCustody custody)
        {
            string witness;
            lock (_gate) { witness = custody.Witness; custody.Witness = null; }
            RemoveStagedWitness(witness);
        }

        //◆ Invariant:    Detach the channel and pin under the gate before releasing. Leave only the reached phase for
        //◆               diagnosis.
        private void ReleaseCustody(DriverCustody custody)
        {
            IntPtr pin;
            lock (_gate) { pin = custody.Pin; custody.Pin = IntPtr.Zero; }
            ReleaseWitness(custody);
            if (pin != IntPtr.Zero) CloseHandle(pin);
        }

        //◆ Duty:
        //◆   Actor:      Retirement pass
        //◆   Do:         Open one cleanup lease on the first admitted cut even if setup is still acting. Under both the
        //◆               current cut and that lease, resume the reached phase once when setup is quiet and custody is
        //◆               free, before driver disposal. Make no SDK call, new challenge or B1 request.
        //◆ BoundInference:
        //◆   From:       Resume decision
        //◆   Warrants:   Established keeps the pin; Pending keeps current custody. Refusal or an ended lease releases
        //◆               it and unblocks disposal. A later pass cannot extend the lease.
        private void ResumeDriverHandshake(MonotonicCut cut, CancellationToken cancellation)
        {
            DriverCustody custody;
            lock (_gate)
            {
                custody = _custody;
                if (custody == null || custody.Authenticated || custody.Witness == null) return;
            }
            if (Admitted(cut, cancellation) != Ended.Completed) { RecordDriverResume("not-admitted"); return; }
            bool leased;
            MonotonicCut lease;
            lock (_gate)
            {
                if (!ReferenceEquals(_custody, custody) || custody.Authenticated || custody.Witness == null) return;
                leased = custody.Leased;
                if (!leased) { custody.Lease = cut; custody.Leased = true; }
                lease = custody.Lease;
                if (_opens != 0) { _driverResume = "setup-acting"; return; }
                if (_custodyBusy) { _driverResume = "custody-busy"; return; }
                _custodyBusy = true;
            }
            try
            {
                if (leased && Admitted(lease, CancellationToken.None) != Ended.Completed)
                {
                    RecordDriverResume("lease-ended");
                    ReleaseCustody(custody);
                    return;
                }
                Reached reached = IdentifyStep(custody);
                RecordDriverResume(reached.ToString());
                if (reached == Reached.Refused) ReleaseCustody(custody);
            }
            finally
            {
                lock (_gate) _custodyBusy = false;
            }
        }

        private void RecordDriverResume(string outcome)
        {
            lock (_gate) _driverResume = outcome;
        }

        //◆ Invariant:    Latch exact relayed exit and its route label together under the gate. A missing, unrelated or
        //◆               already established driver observation changes nothing. No native work runs under this gate.
        private void LatchAndRecordRelayedDriverExit(OwnedScope retiredScope, RetireOwnedResult retired)
        {
            lock (_gate)
            {
                if (!_driverCreated || _driverExitObserved || _driverProcess == null) return;
                if (!ScopeRetiredTheDriver(_driverProcess, retiredScope, retired)) return;
                _driverExitObserved = true;
                _driverRelease = "scope-retired:" + Named(_driverProcess.Scope);
            }
        }

        //◆ BoundInference:
        //◆   From:       DriverEnded Done
        //◆   Warrants:   No start, or the exact driver’s observed exit, latched across retries. For registered custody
        //◆               accept exact relayed retirement or the registered pin release. For authenticated unadopted
        //◆               custody require its own pin signal.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Check the relayed exit first.
        //◇   Because:    The scope owner may already have returned the exact pin. NoPin alone establishes no exit.
        private ProviderStatus DriverEnded(OwnedScope retiredScope, RetireOwnedResult retired, MonotonicCut cut, CancellationToken cancellation)
        {
            LatchAndRecordRelayedDriverExit(retiredScope, retired);
            ProcessRef driver;
            bool created;
            bool observed;
            lock (_gate) { driver = _driverProcess; created = _driverCreated; observed = _driverExitObserved; }
            if (!created || observed) return ProviderStatus.Done;
            if (driver == null) return DriverExitedByOwnPin(cut, cancellation);
            ExitPinRelease released;
            try { released = _processes.ReleaseExited(driver, cut, cancellation); }
            catch (Exception failure)
            {
                RecordDriverRelease("threw:" + Describe(failure));
                return ProviderStatus.Unknown;
            }
            RecordDriverRelease(released.ToString());
            if (released == ExitPinRelease.Released)
            {
                lock (_gate) _driverExitObserved = true;
                return ProviderStatus.Done;
            }
            RecordDriverStanding(driver, cut, cancellation);
            return released == ExitPinRelease.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown;
        }

        //◆ Duty:
        //◆   Actor:      Provider
        //◆   Do:         Under the current retirement cut, poll the authenticated retained pin once without waiting.
        //◆               Only its signal proves exit. A live, unreadable, unauthenticated, absent or busy pin remains
        //◆               owed. End expired unauthenticated custody before checking the cut so disposal can proceed.
        //◆ BoundInference:
        //◆   From:       Driver exit from retained pin
        //◆   Warrants:   The exact pre-challenge handle was authenticated and signalled. SDK disposal return supplies
        //◆               no exit witness. This observation grants no authority to kill, reopen, adopt or register.
        private ProviderStatus DriverExitedByOwnPin(MonotonicCut cut, CancellationToken cancellation)
        {
            DriverCustody custody;
            bool expired;
            lock (_gate)
            {
                custody = _custody;
                if (custody == null) { _driverRelease = "no-custody"; return ProviderStatus.Unknown; }
                if (_custodyBusy) { _driverRelease = "custody-busy"; return ProviderStatus.Unknown; }
                expired = !custody.Authenticated && custody.Leased && custody.Witness != null
                    && custody.Lease.End(_time.GetElapsedTime(custody.Lease.EntryTimestamp), false) != CutEnd.None;
                if (!expired)
                {
                    if (custody.Pin == IntPtr.Zero)
                    {
                        _driverRelease = custody.Witness == null ? "custody-released" : "custody-unpinned";
                        return ProviderStatus.Unknown;
                    }
                    if (!custody.Authenticated) { _driverRelease = "pin-unauthenticated"; return ProviderStatus.Unknown; }
                }
                _custodyBusy = true;
            }
            try
            {
                if (expired)
                {
                    RecordDriverRelease("lease-ended");
                    ReleaseCustody(custody);
                    return ProviderStatus.Unknown;
                }
                Ended admitted = Admitted(cut, cancellation);
                if (admitted != Ended.Completed)
                {
                    RecordDriverRelease("pin-not-polled:" + admitted.ToString());
                    return admitted == Ended.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown;
                }
                uint signalled = WaitForSingleObject(custody.Pin, 0);
                if (signalled == ObjectSignalled)
                {
                    lock (_gate) _driverExitObserved = true;
                    RecordDriverRelease("pin-exit-observed");
                    ReleaseCustody(custody);
                    return ProviderStatus.Done;
                }
                if (signalled != ObjectUnsignalled)
                {
                    RecordDriverRelease("pin-query-refused:" + Marshal.GetLastWin32Error().ToString(CultureInfo.InvariantCulture));
                    return ProviderStatus.Unknown;
                }
                RecordDriverRelease("pin-alive");
                return ProviderStatus.Unknown;
            }
            finally
            {
                lock (_gate) _custodyBusy = false;
            }
        }

        //◆ Precondition: Require an exact registered driver and matching scope kind and identity, Retired or Owed, and
        //◆               an established StillOwned with no entry of the driver's PID and start time.
        //◆ BoundInference:
        //◆   From:       Exact relayed retirement
        //◆   Warrants:   B1 observed the adopted driver exit and returned its pin, since a closed scope's pin leaves
        //◆               StillOwned only after an observed exit and release. A foreign scope, Expired, Cancelled,
        //◆               Unavailable, default StillOwned, a null entry or the status alone cannot establish this fact.
        private static bool ScopeRetiredTheDriver(ProcessRef driver, OwnedScope retiredScope, RetireOwnedResult retired)
        {
            if (driver == null || driver.Scope == null || retiredScope == null || retired == null) return false;
            if (driver.Scope.Kind != retiredScope.Kind) return false;
            if (!string.Equals(driver.Scope.ScopeId, retiredScope.ScopeId, StringComparison.Ordinal)) return false;
            if (retired.Status != RetireOwnedStatus.Retired && retired.Status != RetireOwnedStatus.Owed) return false;
            if (retired.StillOwned.IsDefault) return false;
            foreach (ProcessRef owned in retired.StillOwned)
                if (owned == null || (owned.Pid == driver.Pid && owned.StartTime.UtcTicks == driver.StartTime.UtcTicks))
                    return false;
            return true;
        }

        private static string Named(OwnedScope scope)
        {
            return scope == null ? "none" : scope.Kind.ToString() + "/" + scope.ScopeId;
        }

        private void RecordDriverRelease(string outcome)
        {
            lock (_gate) _driverRelease = outcome;
        }

        //◆ BoundInference:
        //◆   From:       Read-only driver standing
        //◆   Warrants:   Diagnostic category from a bounded read of the exact registered identity. It provides no exit
        //◆               witness, authority or change of retirement standing.
        private void RecordDriverStanding(ProcessRef driver, MonotonicCut cut, CancellationToken cancellation)
        {
            string standing = "unread";
            try
            {
                ObserveProcessesResult observed = _observation.ObserveProcesses(new ObserveProcessesRequest(ImmutableArray.Create(driver), cut), cancellation);
                if (observed == null) standing = "none";
                else if (observed.Status != ReadingStatus.Found) standing = "reading:" + observed.Status.ToString();
                else if (observed.Standings.IsDefault) standing = "unestablished";
                else
                {
                    standing = "absent-from-reading";
                    foreach (ProcessStanding each in observed.Standings)
                    {
                        if (each != null) standing = each.State.ToString();
                    }
                }
            }
            catch (Exception failure)
            {
                standing = "threw:" + Describe(failure);
            }
            lock (_gate) _driverStanding = standing;
        }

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

        //◆ Scope:        Hold one session’s SDK context and page. Its callbacks record diagnostics, request-window
        //◆               facts and closure, or hand frames to ingress. They do not call the Protocol.
        //◆ Invariant:    An unsettled provider call retains its task. Execute and Observe wait under their own cut,
        //◆               dispatch nothing while it acts and recheck admission afterward. Close ends the context without
        //◆               waiting for that task. Operation token registration ends at call return.
        //◆ Invariant:    Per-page operation and idle windows retain only HTTP diagnostics. Console and page errors stay
        //◆               in the provider’s separate session stream until acknowledgement, including across operation
        //◆               boundaries. Console memory charges UTF-16 Kind and Message bytes; per-message omissions count
        //◆               UTF-8 bytes.
        //◆ BoundInference:
        //◆   From:       Page closure
        //◆   Warrants:   Keep the first closure and receipt unless it is an observed completion of Mega’s own Close. A
        //◆               crash takes precedence over an earlier Close event. Cleanup in progress does not attribute an
        //◆               external closure.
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
            private readonly RequestObservationWindow _requestWindow;
            private bool _watching;
            private long _watchOrdinal;
            private string _watchMethod;
            private string _watchOrigin;
            private string _watchPath;
            private MonotonicCut _watchCut;
            private TimeSpan _watchClose;
            private IRequest _watchedRequest;
            private long _watchedTicket;
            private long _windowOrdinal;
            private long _responseOrdinal;
            private string _association;
            private int _httpCallbacks;
            private int _consoleCallbacks;
            private bool _diagnosticsAttached;
            private bool _windowAttachedAtStart;
            private bool _identityExact = true;
            private const string ScreencastFrameEvent = "Page.screencastFrame";
            private const string HttpResponseKind = "mega.http.response.v1";
            private const string HttpCollectionKind = "mega.http.collection.v1";
            private bool _attached = true;
            private bool _contextClosed;
            private ProviderPageClosure _closure = new ProviderPageClosure(false, null);
            private bool _closing;
            private bool _closureDuringOwnClose;
            private bool _closeCoverageSettled;
            private bool _crashed;
            private Task _close;
            private SessionRef _session;
            private ICDPSession _cast;
            private bool _reserved;
            private bool _castClosed;
            private bool _castEndPending;
            private bool _castEndsWithContext;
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
                _requestWindow = new RequestObservationWindow();
                page.Request += OnRequest;
                page.Response += OnResponse;
                page.Console += OnConsole;
                page.PageError += OnPageError;
                page.Close += OnClose;
                page.Crash += OnCrash;
                context.Close += OnContextClosed;
                ObservationTime attached = HttpTime();
                lock (owner._gate)
                {
                    _diagnosticsAttached = true;
                    owner._diagnosticsEverAttached = true;
                    _operationEverAttached = true;
                    _spanLosses = owner._losses;
                    _operationLosses = _spanLosses;
                    _operationAttached = _attached && !owner._disconnect.Disconnected;
                    StartDiagnosticWindow("establish", attached);
                }
            }

            public ProviderOperationOutcome Execute(CommandIntent intent, string authoredTarget, string value, MonotonicCut cut, CancellationToken cancellation, ProviderRequestWatch watch = null)
            {
                if (watch != null && intent != CommandIntent.ActivateTarget)
                    return Outcome(ProviderOperationStatus.Failed, false, "watch:unsupported");
                ProviderOperationStatus lost = Lost();
                if (lost != ProviderOperationStatus.Completed) return Outcome(lost, false, "lost-before-call");
                ProviderOperationStatus previous = AwaitPrevious(cut, cancellation);
                if (previous != ProviderOperationStatus.Completed) return Outcome(previous, false, "previous-call-acting");
                ProviderOperationStatus admitted = Admitted(cut, cancellation);
                if (admitted != ProviderOperationStatus.Completed) return Outcome(admitted, false, "not-admitted");
                int timeout = _owner.Milliseconds(cut);
                Task call;
                int width = 0;
                int height = 0;
                switch (intent)
                {
                    case CommandIntent.Navigate:
                        call = _owner.Run(() => _page.GotoAsync(authoredTarget, new PageGotoOptions { Timeout = timeout, WaitUntil = WaitUntilState.Load }));
                        break;
                    case CommandIntent.ActivateTarget:
                    case CommandIntent.EnterText:
                    case CommandIntent.SelectOption:
                    case CommandIntent.ReplaceText:
                        //◆ Invariant:    Locator resolution takes a round trip. Read original cut and withdrawal again
                        //◆               before dispatch.
                        string resolution;
                        ProviderOperationStatus resolved = Resolved(authoredTarget, cut, cancellation, out resolution);
                        if (resolved != ProviderOperationStatus.Completed) return Outcome(resolved, false, resolution);
                        ProviderOperationStatus readmitted = Admitted(cut, cancellation);
                        if (readmitted != ProviderOperationStatus.Completed) return Outcome(readmitted, false, "not-admitted-after-resolve");
                        ProviderOperationStatus stillHeld = Lost();
                        if (stillHeld != ProviderOperationStatus.Completed) return Outcome(stillHeld, false, "lost-after-resolve");
                        timeout = _owner.Milliseconds(cut);
                        if (intent == CommandIntent.ReplaceText) return Replaced(authoredTarget, value, cut, cancellation);
                        if (watch != null) return Watched(authoredTarget, watch, timeout, cut, cancellation);
                        if (intent == CommandIntent.ActivateTarget) call = _owner.Run(() => Target(authoredTarget).ClickAsync(new LocatorClickOptions { Timeout = timeout }));
                        else if (intent == CommandIntent.EnterText) call = _owner.Run(() => Target(authoredTarget).PressSequentiallyAsync(value ?? "", new LocatorPressSequentiallyOptions { Timeout = timeout }));
                        else call = _owner.Run(() => Target(authoredTarget).SelectOptionAsync(new[] { value ?? "" }, new LocatorSelectOptionOptions { Timeout = timeout }));
                        break;
                    case CommandIntent.ConfigureViewport:
                        if (!Viewport(value, out width, out height)) return Outcome(ProviderOperationStatus.Failed, false, "viewport:invalid");
                        call = _owner.Run(() => _page.SetViewportSizeAsync(width, height));
                        break;
                    case CommandIntent.CheckHttpStatus:
                        return Checked(authoredTarget, timeout, cut, cancellation);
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
                    if (intent == CommandIntent.ConfigureViewport)
                    {
                        Task fitting;
                        string fit;
                        ended = _owner.FitContents(_context, _page, width, height, cut, cancellation, out fitting, out fit);
                        if (ended != Ended.Completed && fitting != null) Unsettled(fitting);
                        if (ended == Ended.Expired) return Outcome(ProviderOperationStatus.Expired, false, fit + ":Expired");
                        if (ended == Ended.Cancelled) return Outcome(ProviderOperationStatus.CompletionUnknown, false, fit + ":Cancelled");
                        lost = Lost();
                        if (fit != null) return Outcome(lost != ProviderOperationStatus.Completed ? lost : ProviderOperationStatus.Failed, false, fit);
                    }
                    return Outcome(ProviderOperationStatus.Completed, true, "completed");
                }
                return Outcome(Classify(call.Exception, cut), false, "call:" + Describe(call.Exception));
            }

            //◆ Duty:
            //◆   Actor:      Provider
            //◆   Do:         Join the rooted path to the page's current http or https origin and fail before any
            //◆               request unless the joined address keeps that origin. Wait under the original cut for a
            //◆               fresh driver request context. If it arrives in time, read the cut and withdrawal again
            //◆               and, only while they still admit it, send one GET with no redirect or retry from this
            //◆               calling path, then dispose the context, unread answer included, inside the owned call. A
            //◆               context that arrives after the caller stopped waiting is only disposed, by owned late
            //◆               work that never sends. Only a completed call gives a status.
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     A fresh request context from the driver for each check, never the browser context's own.
            //◇   Because:    The browser context's request context shares the page's cookie jar both ways. A fresh one
            //◇               has its own empty store, which the check discards with it.
            private ProviderOperationOutcome Checked(string path, int timeout, MonotonicCut cut,
                CancellationToken cancellation)
            {
                string origin;
                string pagePath;
                string joinedOrigin;
                string joinedPath;
                if (!Address(_page.Url, out origin, out pagePath)
                    || !Address(origin + path, out joinedOrigin, out joinedPath)
                    || !string.Equals(joinedOrigin, origin, StringComparison.Ordinal))
                    return Outcome(ProviderOperationStatus.Failed, false, "check:origin");
                IPlaywright driver;
                lock (_owner._gate) driver = _owner._driver;
                if (driver == null) return Outcome(ProviderOperationStatus.Failed, false, "check:no-driver");
                string address = origin + path;
                Task<IAPIRequestContext> acquiring = _owner.Run(() => driver.APIRequest.NewContextAsync(
                    new APIRequestNewContextOptions { Timeout = timeout }));
                Ended ended = _owner.Await(acquiring, cut, cancellation);
                if (ended != Ended.Completed)
                {
                    Task discarded = _owner.Run(() => Discard(acquiring));
                    ReadFault(discarded);
                    Unsettled(discarded);
                    return Outcome(ended == Ended.Expired ? ProviderOperationStatus.Expired
                        : ProviderOperationStatus.CompletionUnknown, false, "check:" + ended.ToString());
                }
                if (acquiring.Status != TaskStatus.RanToCompletion)
                    return Outcome(Classify(acquiring.Exception, cut), false, "check:" + Describe(acquiring.Exception));
                Task<int> call = _owner.Run(() => Fetch(acquiring.Result, address, cut, cancellation));
                ReadFault(call);
                ended = _owner.Await(call, cut, cancellation);
                if (ended != Ended.Completed) Unsettled(call);
                if (ended == Ended.Expired) return Outcome(ProviderOperationStatus.Expired, false, "check:Expired");
                if (ended == Ended.Cancelled)
                    return Outcome(ProviderOperationStatus.CompletionUnknown, false, "check:Cancelled");
                if (call.Status != TaskStatus.RanToCompletion)
                    return Outcome(Classify(call.Exception, cut), false, "check:" + Describe(call.Exception));
                return Outcome(ProviderOperationStatus.Completed, true, "completed",
                    checkedStatus: new HttpStatusCheckFacts(origin, call.Result));
            }

            //◇ CiteReliedOnFact:
            //◇   Source:     Pinned Playwright SDK
            //◇   Fact:       A context from IPlaywright.APIRequest has its own cookie storage. MaxRedirects 0 follows
            //◇               no redirect and MaxRetries 0 retries nothing. A status other than 2xx does not throw
            //◇               while FailOnStatusCode is false.
            //◆ Invariant:    Run invokes this on the calling path, which reaches GetAsync before the first await, so
            //◆               the caller is the GET's only issuer and issues it before it can answer. It issues it
            //◆               only while the original cut and withdrawal still admit it, with the remaining time as
            //◆               its timeout; a refused send ends the call cancelled. The context is disposed on every
            //◆               exit.
            private async Task<int> Fetch(IAPIRequestContext isolated, string address, MonotonicCut cut,
                CancellationToken cancellation)
            {
                try
                {
                    if (_owner.Admitted(cut, cancellation) != Ended.Completed)
                        throw new OperationCanceledException("the check was no longer admitted with its context");
                    IAPIResponse answer = await isolated.GetAsync(address, new APIRequestContextOptions
                    {
                        MaxRedirects = 0, MaxRetries = 0, Timeout = _owner.Milliseconds(cut),
                        FailOnStatusCode = false
                    }).ConfigureAwait(false);
                    return answer.Status;
                }
                finally
                {
                    await isolated.DisposeAsync().ConfigureAwait(false);
                }
            }

            //◆ Invariant:    A request context that arrives after the caller stopped waiting is disposed and never
            //◆               used.
            private static async Task Discard(Task<IAPIRequestContext> acquiring)
            {
                IAPIRequestContext late = await acquiring.ConfigureAwait(false);
                await late.DisposeAsync().ConfigureAwait(false);
            }

            //◆ Duty:
            //◆   Actor:      Provider
            //◆   Do:         Open this page's request window after resolution and readmission, immediately before the
            //◆               one click. After a completed click, pause to the close point on the original cut and seal
            //◆               it closed, unless withdrawal or loss came first. Every other exit seals it unclosed.
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Open a local window under the page's always-on Request subscription.
            //◇   Because:    Subscribing here would send a fire-and-forget subscription the driver applies on its own
            //◇               schedule; the resolution round trip already separates earlier request events.
            private ProviderOperationOutcome Watched(string authoredTarget, ProviderRequestWatch watch, int timeout,
                MonotonicCut cut, CancellationToken cancellation)
            {
                string origin;
                string path;
                if (!Address(watch.Origin + watch.Path, out origin, out path) || string.IsNullOrEmpty(watch.Method))
                    return Outcome(ProviderOperationStatus.Failed, false, "watch:invalid");
                Arm(watch, origin, path, cut);
                RequestObservationFacts facts = null;
                try
                {
                    Task call = _owner.Run(() => Target(authoredTarget).ClickAsync(
                        new LocatorClickOptions { Timeout = timeout }));
                    Ended ended = _owner.Await(call, cut, cancellation);
                    if (ended != Ended.Completed) Unsettled(call);
                    if (ended == Ended.Expired) return Outcome(ProviderOperationStatus.Expired, false, "call:Expired");
                    if (ended == Ended.Cancelled)
                        return Outcome(ProviderOperationStatus.CompletionUnknown, false, "call:Cancelled");
                    if (call.Status != TaskStatus.RanToCompletion)
                        return Outcome(Classify(call.Exception, cut), false, "call:" + Describe(call.Exception));
                    while (!cancellation.IsCancellationRequested)
                    {
                        TimeSpan left = watch.CloseAfter - _owner._time.GetElapsedTime(cut.EntryTimestamp);
                        if (left <= TimeSpan.Zero) break;
                        _owner.Pause(left, cut, cancellation);
                    }
                    bool closed = !cancellation.IsCancellationRequested
                        && _owner._time.GetElapsedTime(cut.EntryTimestamp) >= watch.CloseAfter
                        && Lost() == ProviderOperationStatus.Completed;
                    facts = Disarm(closed);
                    return Outcome(ProviderOperationStatus.Completed, true, "completed", facts);
                }
                finally
                {
                    if (facts == null) Disarm(false);
                }
            }

            private void Arm(ProviderRequestWatch watch, string origin, string path, MonotonicCut cut)
            {
                lock (_owner._gate)
                {
                    _requestWindow.Open();
                    _watchOrdinal++;
                    _watchMethod = watch.Method;
                    _watchOrigin = origin;
                    _watchPath = path;
                    _watchCut = cut;
                    _watchClose = watch.CloseAfter;
                    _watchedRequest = null;
                    _watchedTicket = 0;
                    _watching = true;
                }
            }

            private RequestObservationFacts Disarm(bool closed)
            {
                lock (_owner._gate)
                {
                    _watching = false;
                    _watchedRequest = null;
                    _watchedTicket = 0;
                    return _requestWindow.Seal(closed);
                }
            }

            //◆ Precondition: The caller holds the owner gate with a window open.
            private bool PastClose()
            {
                return _owner._time.GetElapsedTime(_watchCut.EntryTimestamp) >= _watchClose;
            }

            //◆ Invariant:    The declared and the observed address pass the same parse: an absolute http or https URI
            //◆               gives its scheme, host and port, and its escaped path without query or fragment.
            private static bool Address(string url, out string origin, out string path)
            {
                origin = null;
                path = null;
                Uri address;
                if (url == null || !Uri.TryCreate(url, UriKind.Absolute, out address)) return false;
                if (address.Scheme != Uri.UriSchemeHttp && address.Scheme != Uri.UriSchemeHttps) return false;
                origin = address.GetComponents(UriComponents.SchemeAndServer, UriFormat.UriEscaped);
                path = address.AbsolutePath;
                return true;
            }

            private static bool Matches(IRequest request, string method, string origin, string path)
            {
                if (request == null || !string.Equals(request.Method, method, StringComparison.Ordinal)) return false;
                string seenOrigin;
                string seenPath;
                return Address(request.Url, out seenOrigin, out seenPath)
                    && string.Equals(seenOrigin, origin, StringComparison.Ordinal)
                    && string.Equals(seenPath, path, StringComparison.Ordinal);
            }

            //◆ Invariant:    Subscribed once with the page. With no open window it returns at once, before callback
            //◆               accounting. While one is open, a request event received before the close point is offered
            //◆               to it. One whose method or address cannot be read counts as a match that can never be
            //◆               answered, so it can only leave the window unknown.
            private void OnRequest(object sender, IRequest args)
            {
                string method;
                string origin;
                string path;
                long window;
                lock (_owner._gate)
                {
                    if (!_watching || !_diagnosticsAttached || !_owner.EnterEvidenceCallback()) return;
                    method = _watchMethod;
                    origin = _watchOrigin;
                    path = _watchPath;
                    window = _watchOrdinal;
                }
                try
                {
                    bool readable = true;
                    bool matches;
                    try { matches = Matches(args, method, origin, path); }
                    catch (Exception) { matches = true; readable = false; }
                    lock (_owner._gate)
                    {
                        if (!_watching || window != _watchOrdinal || PastClose()) return;
                        long ticket = _requestWindow.AdmitRequest(matches);
                        if (ticket != 0 && readable)
                        {
                            _watchedRequest = args;
                            _watchedTicket = ticket;
                        }
                    }
                }
                finally
                {
                    _owner.ExitCallback();
                }
            }

            //◆ Duty:
            //◆   Actor:      Provider
            //◆   Do:         For replacement, focus, select all, delete and type as key events, one strict dispatch
            //◆               each. Recheck liveness and the original remaining cut/token before every step. The first
            //◆               uncompleted step answers for itself; no later step or replay follows.
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Use the same locator grammar for each strict dispatch.
            //◇   Because:    The prior count did not pin the DOM. Another count would change this course.
            private ProviderOperationOutcome Replaced(string authoredTarget, string value, MonotonicCut cut, CancellationToken cancellation)
            {
                bool delivered = false;
                for (int step = 0; step < 4; step++)
                {
                    if (step > 0)
                    {
                        ProviderOperationStatus held = Lost();
                        if (held != ProviderOperationStatus.Completed) return Outcome(held, delivered, "replace:lost-before-" + step);
                        ProviderOperationStatus again = Admitted(cut, cancellation);
                        if (again != ProviderOperationStatus.Completed) return Outcome(again, delivered, "replace:not-admitted-before-" + step);
                    }
                    int remaining = _owner.Milliseconds(cut);
                    ILocator target = Target(authoredTarget);
                    Task call = step == 0
                        ? _owner.Run(() => target.ClickAsync(new LocatorClickOptions { Timeout = remaining }))
                        : step == 1
                        ? _owner.Run(() => target.PressAsync("Control+a", new LocatorPressOptions { Timeout = remaining }))
                        : step == 2
                        ? _owner.Run(() => target.PressAsync("Backspace", new LocatorPressOptions { Timeout = remaining }))
                        : _owner.Run(() => target.PressSequentiallyAsync(value ?? "", new LocatorPressSequentiallyOptions { Timeout = remaining }));
                    Ended ended = _owner.Await(call, cut, cancellation);
                    if (ended != Ended.Completed) Unsettled(call);
                    if (ended == Ended.Expired) return Outcome(ProviderOperationStatus.Expired, delivered, "replace:Expired-at-" + step);
                    if (ended == Ended.Cancelled) return Outcome(ProviderOperationStatus.CompletionUnknown, delivered, "replace:Cancelled-at-" + step);
                    if (call.Status != TaskStatus.RanToCompletion)
                        return Outcome(Classify(call.Exception, cut), delivered, "replace:" + Describe(call.Exception) + "-at-" + step);
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Record delivery on any completed replacement step.
                    //◇   Because:    Click and selection can themselves change the page before a later step fails.
                    delivered = true;
                }
                return Outcome(ProviderOperationStatus.Completed, true, "completed");
            }

            //◆ Scope:
            //◆   Covers:     Observe one raw value or one unique scoped table row. Read textContent or native
            //◆               INPUT/SELECT/TEXTAREA value. A getter failure stays unknown.
            //◆   Excludes:   Expected values or treating unread/null as empty or absent.
            //◆ Invariant:    Table rows and cells belong to their closest table/row, with one all-header row, equal
            //◆               widths and span absent or literal 1. Raw header/key comparisons are ordinal. Count data
            //◆               rows from zero; scan keys only, then read the requested cells of the unique row.
            public ProviderObservation Observe(BrowserReadSelection selection, string authoredTarget, MonotonicCut cut, CancellationToken cancellation)
            {
                ProviderOperationStatus lost = Lost();
                if (lost != ProviderOperationStatus.Completed) return Observation(lost, ImmutableArray<CommandDetail>.Empty);
                bool probe = selection != null && (selection.Kind == BrowserReadKind.TextProbeFull
                    || selection.Kind == BrowserReadKind.TextProbePartial);
                if (selection == null || selection.Kind == BrowserReadKind.None || selection.Columns.IsDefault
                    || selection.Kind == BrowserReadKind.Attribute && string.IsNullOrEmpty(selection.AttributeName)
                    || probe && (selection.ProbeValue == null || selection.ProbeText == null)
                    || selection.KeyElement != null && (selection.Kind != BrowserReadKind.TableRow
                        || selection.KeyElement.Length == 0)) return Observation(ProviderOperationStatus.Failed, ImmutableArray<CommandDetail>.Empty, "read:unsupported-selection");
                ProviderOperationStatus previous = AwaitPrevious(cut, cancellation);
                if (previous != ProviderOperationStatus.Completed) return Observation(previous, ImmutableArray<CommandDetail>.Empty);
                ProviderOperationStatus admitted = Admitted(cut, cancellation);
                if (admitted != ProviderOperationStatus.Completed) return Observation(admitted, ImmutableArray<CommandDetail>.Empty);
            //◆ Invariant:    XPath 1.0 owns normalize-space and ASCII-only case folding over descendant-or-self value
            //◆               or text. Full is equality; Partial is containment.
            //◆ Duty:
            //◆   Actor:      Provider
            //◆   Do:         Pass probe sides as values and quote them as XPath data with bounded concat, never as
            //◆               executable JavaScript. Keep two concat arguments even without an apostrophe. Request the
            //◆               engine’s boolean result.
                const string script = @"(targets, {kind, keyColumn, rowKey, columns, attributeName, probeValue, probeText, keyElement, tables}) => {
                    const answer = (Code, Row = -1, Values = []) => ({Code, Row, Values});
                    const text = cell => { const value = cell.textContent; if (typeof value !== 'string') throw new Error('unreadable'); return value; };
                    const shown = node => {
                        const style = getComputedStyle(node), box = node.getBoundingClientRect();
                        return node.isConnected && style.display !== 'none' && style.visibility !== 'hidden' && style.visibility !== 'collapse' && box.width > 0 && box.height > 0;
                    };
                    try {
                        if (kind === 9) {
                            const matched = targets.length;
                            if (!Number.isInteger(matched) || matched < 0) return answer('query-unreadable');
                            return answer('observed', 0, [String(matched)]);
                        }
                        const keyed = kind === 4 && typeof keyElement === 'string';
                        const found = keyed ? tables : targets;
                        if (found.length === 0) return answer('target-missing');
                        if (found.length !== 1) return answer('target-duplicate');
                        const element = found[0];
                        if (keyed && (!element.isConnected || targets.some(key => !element.contains(key)))) return answer('snapshot-unstable');
                        if (kind === 1) return answer('observed', 0, [text(element)]);
                        if (kind === 2) {
                            if (!['INPUT','SELECT','TEXTAREA'].includes(element.tagName)) return answer('control-unsupported');
                            const value = element.value;
                            return typeof value === 'string' ? answer('observed', 0, [value]) : answer('query-unreadable');
                        }
                        if (kind === 3) return answer('observed', 0, [shown(element) ? 'true' : 'false']);
                        if (kind === 5) {
                            const attribute = element.getAttribute(attributeName);
                            if (attribute === null) return answer('attribute-absent', 0);
                            return typeof attribute === 'string' ? answer('observed', 0, [attribute]) : answer('query-unreadable');
                        }
                        if (kind === 6) {
                            const children = element.children.length;
                            if (!Number.isInteger(children) || children < 0) return answer('query-unreadable');
                            return answer('observed', 0, [String(children)]);
                        }
                        if (kind === 10) {
                            const up = node => node.parentElement || (node.parentNode && node.parentNode.nodeType === 11 ? node.parentNode.host || null : null);
                            let disabled = element.matches(':disabled');
                            for (let node = element; !disabled && node; node = up(node)) {
                                const stated = node.getAttribute('aria-disabled');
                                const token = stated === null ? null : stated.replace(/[A-Z]/g, letter => letter.toLowerCase());
                                if (token === 'true') disabled = true;
                                if (token === 'true' || token === 'false') break;
                            }
                            return answer('observed', 0, [disabled ? 'true' : 'false']);
                        }
                        if (kind === 7 || kind === 8) {
                            const upper = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ', lower = 'abcdefghijklmnopqrstuvwxyz';
                            const apostrophe = String.fromCharCode(39), quoted = String.fromCharCode(34, 39, 34);
                            const literal = given => {
                                const parts = given.split(apostrophe);
                                let built = 'concat(';
                                for (let at = 0; at < parts.length; at++) {
                                    if (at > 0) built = built + ',' + quoted + ',';
                                    built = built + apostrophe + parts[at] + apostrophe;
                                }
                                return built + ',' + apostrophe + apostrophe + ')';
                            };
                            const fold = given => 'translate(' + given + ',' + apostrophe + upper + apostrophe + ',' + apostrophe + lower + apostrophe + ')';
                            const side = (axis, given) => kind === 7
                                ? fold('normalize-space(' + axis + ')') + '=' + fold(literal(given))
                                : 'contains(' + fold('normalize-space(' + axis + ')') + ',' + fold(literal(given)) + ')';
                            const expression = 'boolean(descendant-or-self::*[' + side('@value', probeValue) + ' or ' + side('.', probeText) + '])';
                            const owner = element.ownerDocument;
                            if (!owner || typeof owner.evaluate !== 'function') return answer('query-unreadable');
                            const booleanType = 3;
                            const held = owner.evaluate(expression, element, null, booleanType, null).booleanValue;
                            if (typeof held !== 'boolean') return answer('query-unreadable');
                            return answer('observed', 0, [held ? 'true' : 'false']);
                        }
                        if (kind !== 4 || !(element.tagName === 'TABLE' || element.getAttribute('role') === 'table')) return answer('table-unsupported');
                        const tableSelector = 'table,[role=table]', rowSelector = 'tr,[role=row]', cellSelector = 'th,td,[role=columnheader],[role=cell]';
                        const rows = Array.from(element.querySelectorAll(rowSelector)).filter(row => row.closest(tableSelector) === element);
                        const cells = row => Array.from(row.querySelectorAll(cellSelector)).filter(cell => cell.closest(rowSelector) === row && cell.closest(tableSelector) === element);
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
                        const holders = keyed ? targets.filter(key => key.closest(tableSelector) === element && shown(key))
                            .map(key => key.closest(cellSelector)) : [];
                        let matched = null, ordinal = -1, at = 0;
                        for (const row of rows) {
                            if (row === headerRow) continue;
                            const own = cells(row);
                            if (own.length !== headers.length) return answer('row-shape-unsupported');
                            const held = keyed ? holders.filter(holder => holder === own[keyIndex]).length : text(own[keyIndex]) === rowKey ? 1 : 0;
                            if (held > 1) return answer('key-duplicate');
                            if (held === 1) {
                                if (matched !== null) return answer('row-duplicate');
                                matched = own; ordinal = at;
                            }
                            at++;
                        }
                        if (matched === null) return answer('row-missing');
                        return answer('observed', ordinal, indices.map(index => text(matched[index])));
                    } catch (_) { return answer('query-unreadable'); }
                }";
                //◆ Invariant:    A row keyed by element takes three SDK operations. The first resolves the authored
                //◆               table matches as handles. The second queries the key elements under the authored
                //◆               target and evaluates them against those handles: a detached table, a key the table
                //◆               does not contain or a key in a shadow tree under it answers snapshot-unstable. The
                //◆               third asks whether the held table is still the one authored target; any other answer
                //◆               is snapshot-unstable. A query and its evaluation are separate page steps, so a key
                //◆               that appears or stops matching in between is not seen, and neither is a target that
                //◆               changes and returns between the first and third operations. Every exit releases the
                //◆               handles.
                //◆ Invariant:    Only a visible key whose closest table is the held table and whose closest cell is a
                //◆               data row's key-column cell keys that row. Two such keys in one cell refuse, as do two
                //◆               keyed rows.
                bool keyed = selection.Kind == BrowserReadKind.TableRow && selection.KeyElement != null;
                Task<IReadOnlyList<IElementHandle>> found = null;
                if (keyed)
                {
                    found = _owner.Run(() => Target(authoredTarget).ElementHandlesAsync());
                    Ended located = _owner.Await(found, cut, cancellation);
                    if (located != Ended.Completed)
                    {
                        Unsettled(found);
                        Release(found, null);
                        return Observation(located == Ended.Expired ? ProviderOperationStatus.Expired : ProviderOperationStatus.CompletionUnknown, ImmutableArray<CommandDetail>.Empty);
                    }
                    if (found.Status != TaskStatus.RanToCompletion) return Observation(Classify(found.Exception, cut), ImmutableArray<CommandDetail>.Empty, "read:query-unreadable");
                    ProviderOperationStatus held = Admitted(cut, cancellation);
                    if (held == ProviderOperationStatus.Completed) held = Lost();
                    if (held != ProviderOperationStatus.Completed)
                    {
                        Release(found, null);
                        return Observation(held, ImmutableArray<CommandDetail>.Empty);
                    }
                }
                //◆ Invariant:    Playwright passes one argument object; authored values are data, including the
                //◆               attribute name and key element.
                var inputs = new Dictionary<string, object>
                {
                    { "kind", (int)selection.Kind },
                    { "keyColumn", selection.KeyColumn },
                    { "rowKey", selection.RowKey },
                    { "columns", selection.Columns.ToArray() },
                    { "attributeName", selection.AttributeName },
                    { "probeValue", selection.ProbeValue },
                    { "probeText", selection.ProbeText },
                    { "keyElement", selection.KeyElement },
                    { "tables", keyed ? found.Result : null }
                };
                //◆ Invariant:    Read through the same locator grammar as acts. The driver queries the matches in one
                //◆               page call and evaluates the script over those nodes in a second, so the script sees
                //◆               each node as it is then, attached or not. The script establishes absent, ambiguous
                //◆               or unreadable separately.
                Task<JsonElement> read = _owner.Run(() => (keyed ? Target(authoredTarget).Locator(selection.KeyElement, null)
                    : Target(authoredTarget)).EvaluateAllAsync<JsonElement>(script, inputs));
                Ended ended = _owner.Await(read, cut, cancellation);
                //◆ Invariant:    Only a completed keyed evaluation over one held table that answered neither
                //◆               snapshot-unstable nor query-unreadable, the keyed script's only unknown answers,
                //◆               takes the third operation. It is admitted under the original cut and token first, and
                //◆               a refusal answers that status. It is awaited, left unsettled on a lapse and classified
                //◆               as the read is; the handles are released after it.
                Task<bool> same = null;
                JsonElement given;
                if (keyed && ended == Ended.Completed && read.Status == TaskStatus.RanToCompletion && found.Result.Count == 1
                    && read.Result.ValueKind == JsonValueKind.Object && read.Result.TryGetProperty("Code", out given)
                    && given.ValueKind == JsonValueKind.String && given.GetString() != "snapshot-unstable"
                    && given.GetString() != "query-unreadable")
                {
                    ProviderOperationStatus readmitted = Admitted(cut, cancellation);
                    if (readmitted == ProviderOperationStatus.Completed) readmitted = Lost();
                    if (readmitted != ProviderOperationStatus.Completed)
                    {
                        Release(found, read);
                        return Observation(readmitted, ImmutableArray<CommandDetail>.Empty);
                    }
                    same = _owner.Run(() => Target(authoredTarget).EvaluateAllAsync<bool>(
                        "(matches, held) => matches.length === 1 && matches[0] === held", found.Result[0]));
                    ended = _owner.Await(same, cut, cancellation);
                }
                Task last = same ?? (Task)read;
                if (keyed) Release(found, last);
                if (ended != Ended.Completed) Unsettled(last);
                if (ended == Ended.Expired) return Observation(ProviderOperationStatus.Expired, ImmutableArray<CommandDetail>.Empty);
                if (ended == Ended.Cancelled) return Observation(ProviderOperationStatus.CompletionUnknown, ImmutableArray<CommandDetail>.Empty);
                if (last.Status != TaskStatus.RanToCompletion)
                {
                    ProviderOperationStatus status = Classify(last.Exception, cut);
                    return Observation(status == ProviderOperationStatus.Failed ? ProviderOperationStatus.CompletionUnknown : status, ImmutableArray<CommandDetail>.Empty, "read:query-unreadable");
                }
                JsonElement result = read.Result;
                JsonElement codeValue;
                JsonElement rowValue;
                JsonElement values;
                if (result.ValueKind != JsonValueKind.Object || !result.TryGetProperty("Code", out codeValue) || codeValue.ValueKind != JsonValueKind.String || !result.TryGetProperty("Row", out rowValue) || rowValue.ValueKind != JsonValueKind.Number || !result.TryGetProperty("Values", out values) || values.ValueKind != JsonValueKind.Array || !rowValue.TryGetInt32(out int row)) return Observation(ProviderOperationStatus.CompletionUnknown, ImmutableArray<CommandDetail>.Empty, "read:unreadable-response");
                string code = same != null && !same.Result ? "snapshot-unstable" : codeValue.GetString();
                bool observed = code == "observed";
                bool attributeAbsent = code == "attribute-absent";
                bool missing = code == "target-missing" || code == "header-missing" || code == "key-column-missing" || code == "column-missing" || code == "row-missing";
                bool refused = code == "target-duplicate" || code == "control-unsupported" || code == "table-unsupported" || code == "table-span-unsupported" || code == "header-duplicate" || code == "header-unsupported" || code == "row-shape-unsupported" || code == "row-duplicate" || code == "key-duplicate";
                int count = selection.Kind == BrowserReadKind.TableRow ? selection.Columns.Length : 1;
                if (attributeAbsent && selection.Kind != BrowserReadKind.Attribute) return Observation(ProviderOperationStatus.CompletionUnknown, ImmutableArray<CommandDetail>.Empty, "read:unreadable-response");
                if ((observed || attributeAbsent) && (row < 0 || values.GetArrayLength() != (observed ? count : 0))) return Observation(ProviderOperationStatus.CompletionUnknown, ImmutableArray<CommandDetail>.Empty, "read:unreadable-response");
                ClockReading reading = _owner._observation.ReadClock();
                var compared = new ComparisonCell[observed ? count : attributeAbsent ? 1 : 0];
                for (int at = 0; at < compared.Length; at++)
                {
                    if (observed && values[at].ValueKind != JsonValueKind.String) return Observation(ProviderOperationStatus.CompletionUnknown, ImmutableArray<CommandDetail>.Empty, "read:unreadable-response");
                    string column = selection.Kind == BrowserReadKind.TableRow ? selection.Columns[at] : selection.Kind == BrowserReadKind.Visibility ? "visibility" : selection.Kind == BrowserReadKind.ControlValue ? "value" : selection.Kind == BrowserReadKind.Attribute ? selection.AttributeName : selection.Kind == BrowserReadKind.ChildElementCount ? "childElementCount" : selection.Kind == BrowserReadKind.TextProbeFull ? "selfOrChildValueOrTextFull" : selection.Kind == BrowserReadKind.TextProbePartial ? "selfOrChildValueOrTextPartial" : selection.Kind == BrowserReadKind.SelectorMatchCount ? "selectorMatchCount" : selection.Kind == BrowserReadKind.DisabledState ? "disabledState" : "text";
                    compared[at] = new ComparisonCell(row, column, null, observed ? Disposition.Observed : Disposition.Absent, observed ? values[at].GetString() : null, null, false);
                }
                var detail = new CommandDetail(selection.Kind == BrowserReadKind.TableRow ? selection.RowKey ?? selection.KeyElement : authoredTarget, selection.Kind == BrowserReadKind.TableRow ? authoredTarget : null, code, observed ? Disposition.Observed : missing || attributeAbsent ? Disposition.Absent : Disposition.Unavailable, reading == null ? null : reading.Observed, ImmutableArray.Create(compared));
                return Observation(observed || missing || attributeAbsent ? ProviderOperationStatus.Completed : refused ? ProviderOperationStatus.Failed : ProviderOperationStatus.CompletionUnknown, ImmutableArray.Create(detail), "read:" + code);
            }

            public ScreencastOutcome Subscribe(FrameBounds bounds, SessionRef session, MonotonicCut cut, CancellationToken cancellation)
            {
                if (bounds == null || session == null) return new ScreencastOutcome(ProviderStatus.Failed, "subscribe:invalid");
                bool attached;
                bool retired;
                bool refused;
                lock (_owner._gate)
                {
                    attached = _reserved || _subscribing;
                    retired = _owner._retired;
                    refused = attached || _closing || retired;
                    if (!refused) _subscribing = true;
                }
                if (refused)
                {
                    var denied = new ScreencastOutcome(ProviderStatus.Failed, "subscribe:not-admitted");
                    return attached || retired ? denied : Unconfirmed(session, denied);
                }
                try
                {
                    Ended admitted = _owner.Admitted(cut, cancellation);
                    if (admitted != Ended.Completed) return Unconfirmed(session, new ScreencastOutcome(admitted == Ended.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown, "subscribe-not-admitted:" + admitted.ToString()));
                    if (!_owner._ingress.BeginSubscription()) return Unconfirmed(session, new ScreencastOutcome(ProviderStatus.Failed, "ingress:closed"));
                    bool closing;
                    lock (_owner._gate)
                    {
                        _reserved = true;
                        _session = session;
                        closing = _closing || _castClosed || _owner._retired;
                        if (closing) _castClosed = true;
                    }
                    if (closing) return Unconfirmed(session, new ScreencastOutcome(ProviderStatus.Unknown, "cast:closed-during-setup"));
                    return Unconfirmed(session, Subscribing(bounds, cut, cancellation));
                }
                finally
                {
                    lock (_owner._gate) _subscribing = false;
                }
            }

            //◆ Invariant:    Mark subscribing before reserving, so retirement cannot count setup as quiet. Before
            //◆               publication a stop attaches nothing. After publication a stop withholds unsubmitted start;
            //◆               during submission send stop afterward. Recheck admission for each later submission.
            private ScreencastOutcome Subscribing(FrameBounds bounds, MonotonicCut cut, CancellationToken cancellation)
            {
                Task<ICDPSession> create = _owner.Run(() => _context.NewCDPSessionAsync(_page));
                Ended ended = _owner.Await(create, cut, cancellation);
                if (ended != Ended.Completed) return new ScreencastOutcome(ended == Ended.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown, "cast-session:" + ended.ToString());
                if (create.Status != TaskStatus.RanToCompletion || create.Result == null) return new ScreencastOutcome(_owner.Disconnected() ? ProviderStatus.Closed : ProviderStatus.Failed, "cast-session:" + Describe(create.Exception));
                ICDPSession cast = create.Result;
                ended = _owner.Admitted(cut, cancellation);
                bool closing;
                bool retiring;
                lock (_owner._gate)
                {
                    retiring = _owner._retired;
                    closing = _closing || _castClosed || retiring;
                    if (ended == Ended.Completed && !closing)
                    {
                        _cast = cast;
                        _starting = true;
                    }
                }
                if (ended != Ended.Completed || closing)
                {
                    if (!retiring) _owner.Run(() => cast.DetachAsync());
                    if (ended != Ended.Completed)
                        return new ScreencastOutcome(ended == Ended.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown, "cast-start-not-admitted:" + ended.ToString());
                    return new ScreencastOutcome(ProviderStatus.Unknown, "cast:closed-during-setup");
                }
                cast.Event(ScreencastFrameEvent).OnEvent += OnCastFrame;
                bool stopped;
                lock (_owner._gate) stopped = _castClosed;
                Task started = null;
                if (!stopped)
                {
                    var start = new Dictionary<string, object> { { "format", "jpeg" }, { "quality", bounds.JpegQuality }, { "maxWidth", bounds.MaxWidth }, { "maxHeight", bounds.MaxHeight }, { "everyNthFrame", 1 } };
                    started = _owner.Run(() => cast.SendAsync("Page.startScreencast", start));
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

            //◆ BoundInference:
            //◆   From:       Opening diagnostics
            //◆   Warrants:   Read the attached establishment prefix without sealing it.
            //◆   LeavesOpen: Whether later SDK work joins.
            internal ProviderDiagnostics OpeningDiagnostics()
            {
                DiagnosticsCollection collection;
                ImmutableArray<DiagnosticEntry> entries = TakeEntries(out collection);
                return new ProviderDiagnostics(entries, collection);
            }

            public ProviderDiagnostics EndOperationSpan()
            {
                ObservationTime observed = HttpTime();
                lock (_owner._gate)
                {
                    SealDiagnosticWindow(observed, "returned-snapshot");
                    DiagnosticsCollection collection = !_operationEverAttached ? DiagnosticsCollection.NotCollected
                        : !_operationAttached || DiagnosticsInterruptedSince(_operationLosses) ? DiagnosticsCollection.Interrupted : DiagnosticsCollection.Observed;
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
                Ended ended = JoinOwnClose(cut, cancellation);
                Ended cast = AwaitCast(cut, cancellation);
                int running = CastActing();
                Task close;
                bool closedContext;
                lock (_owner._gate)
                {
                    close = _close;
                    closedContext = _contextClosed;
                    SettleDiagnosticClose(final: false);
                }
                bool done = ended == Ended.Completed && cast == Ended.Completed && running == 0 && close != null && (close.Status == TaskStatus.RanToCompletion || closedContext);
                if (done) return new ProviderCloseOutcome(ProviderStatus.Done, 0);
                if (ended == Ended.Completed && cast == Ended.Completed && close != null && close.Status != TaskStatus.RanToCompletion) return new ProviderCloseOutcome(_owner.Disconnected() ? ProviderStatus.Closed : ProviderStatus.Failed, running);
                return new ProviderCloseOutcome(ended == Ended.Cancelled || cast == Ended.Cancelled ? ProviderStatus.Unknown : ProviderStatus.Expired, running);
            }

            internal void SettleDiagnosticClose(bool final)
            {
                if (_closeCoverageSettled || _close == null || !_close.IsCompleted) return;
                bool joined = JoinedOwnContextCloseLocked();
                if (!joined && !final && _close.Status == TaskStatus.RanToCompletion) return;
                _closeCoverageSettled = true;
                if (joined && _closureDuringOwnClose) _closure = new ProviderPageClosure(false, null);
                if (!joined && !_crashed && !_owner._disconnect.Disconnected && (_attached || _closureDuringOwnClose))
                    _owner._losses++;
                _closureDuringOwnClose = false;
            }

            internal bool JoinedOwnContextCloseLocked()
            {
                return _close != null && _close.Status == TaskStatus.RanToCompletion && _contextClosed
                    && !_crashed && !_owner._disconnect.Disconnected;
            }

            public ProviderPageClosure ReadPageClosed()
            {
                lock (_owner._gate) return _closure;
            }

            internal bool RequestClose()
            {
                RequestUnsubscribe();
                lock (_owner._gate)
                {
                    if (_closing) return false;
                    _closing = true;
                }
                Task close = _owner.Run(() => _context.CloseAsync());
                lock (_owner._gate) _close = close;
                return true;
            }

            //◆ Invariant:    One bounded join for this page's own close, used by an ordinary close and by retirement
            //◆               alike. A claim whose task is not published yet is still this page's acting close, so the
            //◆               join waits for that publication on the existing poll instead of reading no task and
            //◆               calling the close absent. It joins within the caller's own cut and token only, and
            //◆               requests nothing itself.
            //◆ BoundInference:
            //◆   From:       Completed
            //◆   Warrants:   Either no close was ever claimed, or the published task has settled. The settlement's own
            //◆               outcome and the context closure stay separate questions.
            internal Ended JoinOwnClose(MonotonicCut cut, CancellationToken cancellation)
            {
                while (true)
                {
                    Task close;
                    bool claimed;
                    lock (_owner._gate) { close = _close; claimed = _closing; }
                    if (close != null) return _owner.Await(close, cut, cancellation);
                    if (!claimed) return Ended.Completed;
                    Ended admitted = _owner.Admitted(cut, cancellation);
                    if (admitted != Ended.Completed) return admitted;
                    _owner.Pause(EndpointPoll, cut, cancellation);
                }
            }

            //◆ BoundInference:
            //◆   From:       Page retirement snapshot
            //◆   Warrants:   Actual cast, callback, reservation, context and unsettled-task standing under the owner’s
            //◆               gate. A flag or task standing alone establishes neither operation outcome nor join.
            internal string RetirementStandingLocked()
            {
                return "cast=" + _castCallbacks.ToString(CultureInfo.InvariantCulture)
                    + " stop=" + Standing(_castStop)
                    + " detach=" + Standing(_castDetach)
                    + " reserved=" + (_reserved ? "true" : "false")
                    + " ended=" + (_ended ? "true" : "false")
                    + " subscribing=" + (_subscribing ? "true" : "false")
                    + " castClosed=" + (_castClosed ? "true" : "false")
                    + " endPending=" + (_castEndPending ? "true" : "false")
                    + " endsWithContext=" + (_castEndsWithContext ? "true" : "false")
                    + " contextClosed=" + (_contextClosed ? "true" : "false")
                    + " close=" + Standing(_close)
                    + " unsettled=" + Standing(_unsettled);
            }

            internal int ActingLocked()
            {
                int acting = _castCallbacks;
                if (_closing && _close == null) acting++;
                if (_castStop != null && !_castStop.IsCompleted) acting++;
                if (_castDetach != null && !_castDetach.IsCompleted) acting++;
                if (_reserved && !_ended) acting++;
                if (_subscribing) acting++;
                return acting;
            }

            private void RequestUnsubscribe()
            {
                ICDPSession cast;
                lock (_owner._gate)
                {
                    if (_castClosed) return;
                    _castClosed = true;
                    cast = _cast;
                    if (cast == null) return;
                    _castEndsWithContext = _owner._retired;
                    _castEndPending = true;
                    if (_starting) return;
                }
                EndCast(cast);
            }

            private void EndCast(ICDPSession cast)
            {
                cast.Event(ScreencastFrameEvent).OnEvent -= OnCastFrame;
                Task stop = null;
                Task detach = null;
                if (!_castEndsWithContext)
                {
                    stop = _owner.Run(() => cast.SendAsync("Page.stopScreencast", null));
                    detach = _owner.Run(() => cast.DetachAsync());
                }
                lock (_owner._gate)
                {
                    _castStop = stop;
                    _castDetach = detach;
                    _castEndPending = false;
                }
            }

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

            //◆ Invariant:    End the reservation once after actual quiet, and keep it owed until EndSubscription
            //◆               returns. Exact driver exit may replace missing context closure, but no quiet check.
            //◆ Invariant:    Detach and close cast admission before ending the reservation. Previously captured
            //◆               handlers stay counted but cannot enqueue. Done requires actual SDK/task and callback join.
            internal bool TryEndCast()
            {
                lock (_owner._gate)
                {
                    if (!_reserved || _ended) return true;
                    bool castEnded = _castEndsWithContext
                        ? _contextClosed || (_close != null && _close.Status == TaskStatus.RanToCompletion) || _owner._driverExitObserved
                        : (_castStop == null || _castStop.IsCompleted) && (_castDetach == null || _castDetach.IsCompleted);
                    bool quiet = _castClosed && !_subscribing && !_castEndPending && _castCallbacks == 0 && castEnded;
                    if (!quiet) return false;
                    _castEndPending = true;
                }
                _owner._ingress.EndSubscription();
                lock (_owner._gate)
                {
                    _ended = true;
                    _castEndPending = false;
                }
                return true;
            }

            private void Unsettled(Task call)
            {
                lock (_owner._gate) _unsettled = call;
            }

            //◆ Duty:
            //◆   Actor:      Provider
            //◆   Do:         Once the handle call and any later read have ended, release every handle it returned
            //◆               through owned SDK calls, including a first answer that arrives late. Read the fault of
            //◆               the joined calls and of each release, so no fault is left unobserved.
            private void Release(Task<IReadOnlyList<IElementHandle>> found, Task read)
            {
                _owner.Own(Task.WhenAll(found, read ?? found).ContinueWith(ended =>
                {
                    ReadFault(ended);
                    if (found.Status != TaskStatus.RanToCompletion) return;
                    foreach (IElementHandle handle in found.Result) ReadFault(_owner.Run(() => handle.DisposeAsync().AsTask()));
                }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default));
            }

            private static void ReadFault(Task task)
            {
                task.ContinueWith(ended => ended.Exception, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            }

            //◆ Invariant:    Every count, act and read uses the SDK locator over unchanged authored text.
            private ILocator Target(string authoredTarget)
            {
                return _page.Locator(authoredTarget, null);
            }

            //◆ Duty:
            //◆   Actor:      Provider
            //◆   Do:         Count the strict locator under the original cut. Poll zero within that cut; two or more
            //◆               gives the settled target-duplicate refusal; one permits one strict dispatch. Check elapsed
            //◆               before interpreting a count. Withdrawal or a count failure leaves completion unknown;
            //◆               timeout proves neither absence nor that no effect was sent. Recheck admission before each
            //◆               count, including the first.
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Dispatch once without resolving again.
            //◇   Because:    The count cannot pin a changing DOM, and SDK exception text cannot establish a negative.
            private ProviderOperationStatus Resolved(string authoredTarget, MonotonicCut cut, CancellationToken cancellation, out string code)
            {
                code = "target-unresolved";
                while (true)
                {
                    ProviderOperationStatus admitted = Admitted(cut, cancellation);
                    if (admitted != ProviderOperationStatus.Completed) return admitted;
                    Task<int> count = _owner.Run(() => Target(authoredTarget).CountAsync());
                    Ended ended = _owner.Await(count, cut, cancellation);
                    if (ended != Ended.Completed)
                    {
                        Unsettled(count);
                        return ended == Ended.Expired ? ProviderOperationStatus.Expired : ProviderOperationStatus.CompletionUnknown;
                    }
                    if (count.Status != TaskStatus.RanToCompletion) return Classify(count.Exception, cut) == ProviderOperationStatus.Expired ? ProviderOperationStatus.Expired : ProviderOperationStatus.CompletionUnknown;
                    CutEnd end = cut.End(_owner._time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                    if (end == CutEnd.Withdrawn) return ProviderOperationStatus.CompletionUnknown;
                    if (end == CutEnd.Expired)
                    {
                        if (count.Result == 0) code = "target-missing-at-lapse";
                        return ProviderOperationStatus.Expired;
                    }
                    if (count.Result > 1)
                    {
                        code = "target-duplicate";
                        return ProviderOperationStatus.Failed;
                    }
                    if (count.Result == 1)
                    {
                        code = "target-present";
                        return ProviderOperationStatus.Completed;
                    }
                    _owner.Pause(EndpointPoll, cut, cancellation);
                }
            }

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

            //◆ Duty:
            //◆   Actor:      Cast callback
            //◆   Do:         Attempt one frame-unprocessed report with known count one and unknown source/receipt if it
            //◆               cannot make a sample or submit ack. A throwing enqueue instead warrants enqueue-failed
            //◆               with unknown count, since admission may already have happened. Never reread the clock for
            //◆               a loss report or throw into the SDK.
            //◆ BoundInference:
            //◆   From:       Late frame after admission closed
            //◆   Warrants:   Trailing, without loss. A refused report cannot be delivered; absent sessionId can prevent
            //◆               ack and further frames.
            //◇ CiteReliedOnFact:
            //◇   Source:     Playwright CDP events
            //◇   Fact:       Subscription already selects the event name. Ack has no fire-and-forget overload and
            //◇               remains in the ledger.
            //◆ Invariant:    The callback still pays SDK message handling, text extraction/copy and ack. Decode refusal
            //◆               belongs to the later ingress selection.
            private void OnCastFrame(object sender, JsonElement? message)
            {
                if (message == null) return;
                if (!_owner.EnterEvidenceCallback()) return;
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
                    JsonElement data = message.Value;
                    int frameSession;
                    JsonElement id;
                    if (data.TryGetProperty("sessionId", out id) && id.TryGetInt32(out frameSession) && cast != null)
                    {
                        var ack = new Dictionary<string, object> { { "sessionId", frameSession } };
                        _owner.Run(() => cast.SendAsync("Page.screencastFrameAck", ack));
                    }
                    ClockReading reading = _owner._observation.ReadClock();
                    JsonElement encoded;
                    string image = data.TryGetProperty("data", out encoded) && encoded.ValueKind == JsonValueKind.String ? encoded.GetString() : null;
                    FrameEvent produced = reading == null ? Unstamped(session) : Frame(session, image, data, reading);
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

            //◆ Invariant:    Copy base64 from the SDK message. Local receipt is the represented sample point; browser
            //◆               timestamp is image production UTC only. Only delivery decodes and reads dimensions.
            private static FrameEvent Frame(SessionRef session, string image, JsonElement data, ClockReading reading)
            {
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
                return new FrameEvent(FrameEventKind.Frame, session.ExecutionId, session, image, source, null, null);
            }

            private ScreencastOutcome Unconfirmed(SessionRef session, ScreencastOutcome outcome)
            {
                if (outcome.Status == ProviderStatus.Done || session == null) return outcome;
                try
                {
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Carry StartUnconfirmed as a typed reason.
                    //◇   Because:    Loss summaries keep omitted byte counts rather than provider stage text; count and
                    //◇               extent remain unknown.
                    var loss = new FrameLoss(FrameLossStage.Provider, FrameLossGroup.Ordinary, FrameLossReason.Provider | FrameLossReason.StartUnconfirmed, 0, false, 1, 1, 0, false, null, null, null, null, 0);
                    _owner._ingress.Enqueue(new FrameEvent(FrameEventKind.Degradation, session.ExecutionId, session, null, null, "subscribe-unconfirmed", loss));
                }
                catch (Exception)
                {
                }
                return outcome;
            }

            private void ReportUnprocessedFrame(SessionRef session, bool handedToIngress)
            {
                if (session == null) return;
                try
                {
                    FrameLoss loss = handedToIngress
                        ? new FrameLoss(FrameLossStage.Provider, FrameLossGroup.Ordinary, FrameLossReason.Provider, 0, false, 1, 1, 0, false, null, null, null, null, 0)
                        : new FrameLoss(FrameLossStage.Provider, FrameLossGroup.Ordinary, FrameLossReason.Provider, 1, true, 1, 0, 0, false, null, null, null, null, 0);
                    _owner._ingress.Enqueue(new FrameEvent(FrameEventKind.Degradation, session.ExecutionId, session, null, null, handedToIngress ? "enqueue-failed" : "frame-unprocessed", loss));
                }
                catch (Exception)
                {
                }
            }

            private static FrameEvent Unstamped(SessionRef session)
            {
                var loss = new FrameLoss(FrameLossStage.Provider, FrameLossGroup.Ordinary, FrameLossReason.Provider, 1, true, 1, 0, 0, false, null, null, null, null, 0);
                return new FrameEvent(FrameEventKind.Degradation, session.ExecutionId, session, null, null, "receipt-unread", loss);
            }

            //◆ Invariant:    A response callback crossing a snapshot belongs to the next HTTP window; the prior window
            //◆               discloses it. The SDK exposes no stable request id, so the diagnostic entry keeps an
            //◆               explicit null requestId. An open request window takes a status only from the response
            //◆               whose Request is its first match's own request object, never by URL.
            private void OnResponse(object sender, IResponse args)
            {
                lock (_owner._gate) { if (!_diagnosticsAttached || !_owner.EnterEvidenceCallback()) return; _httpCallbacks++; }
                bool accounted = false;
                try
                {
                    IResponse response = args;
                    string url = response == null ? null : response.Url;
                    int status = response == null ? 0 : response.Status;
                    IRequest request = response == null ? null : response.Request;
                    string method = request == null ? null : Convert.ToString(request.Method, CultureInfo.InvariantCulture);
                    string resource = request == null ? null : Convert.ToString(request.ResourceType, CultureInfo.InvariantCulture);
                    string requestId = null;
                    Uri address;
                    bool parsed = url != null && Uri.TryCreate(url, UriKind.Absolute, out address);
                    address = parsed ? new Uri(url, UriKind.Absolute) : null;
                    bool http = address != null && (address.Scheme == "http" || address.Scheme == "https");
                    string endpoint = http && status >= 500 && status <= 599 ? address.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped) : null;
                    ObservationTime observed = HttpTime();
                    lock (_owner._gate)
                    {
                        if (_watching && request != null && ReferenceEquals(request, _watchedRequest) && !PastClose())
                            _requestWindow.AdmitResponse(_watchedTicket, status);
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

            //◆ Invariant:    The owner gate guards the HTTP window and its cursors. Polling does not renew its quotas.
            //◆               Reserve begin and end marker space before admitting responses.
            private void StartDiagnosticWindow(string association, ObservationTime observed)
            {
                if (_windowOrdinal == long.MaxValue) _identityExact = false;
                else _windowOrdinal++;
                _association = association;
                _windowAttachedAtStart = _diagnosticsAttached && _attached && !_owner._disconnect.Disconnected;
                _diagnosticWindow.Reset();
                _entries.Add(new DiagnosticEntry(HttpCollectionKind, CollectionMessage(false, "attached", observed), 0, observed));
            }

            //◆ Scope:        Seal only the HTTP window. Console omission remains with session diagnostics.
            private void SealDiagnosticWindow(ObservationTime observed, string reason)
            {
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
                            writer.WriteBoolean("interrupted", !_windowAttachedAtStart || DiagnosticsInterruptedSince(_operationLosses) || _httpCallbacks != 0);
                            writer.WriteBoolean("timeKnown", observed != null); writer.WriteString("closeReason", reason);
                        }
                        writer.WriteEndObject(); writer.Flush();
                    }
                    if (bytes.Length > DiagnosticCharacters) throw new InvalidOperationException("HTTP marker exceeds reserved payload");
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

            //◇ CiteReliedOnFact:
            //◇   Source:     Playwright console API
            //◇   Fact:       Kind arrives as text; keep the established lowercase category mapping.
            private void OnConsole(object sender, IConsoleMessage args)
            {
                if (args == null || args.Type == null) return;
                Record("console." + args.Type.ToLowerInvariant(), args.Text);
            }

            private void OnPageError(object sender, string args)
            {
                if (args == null) return;
                Record("pageerror", args);
            }

            //◆ Invariant:    A retained console or page-error callback keeps its exact page session and one sequence
            //◆               under the provider gate. Operation entries do not carry it.
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Charge the provider’s console window.
            //◇   Because:    Renewing that budget at a page’s operation boundary could discard unacknowledged events.
            private void Record(string kind, string text)
            {
                lock (_owner._gate)
                {
                    if (!_diagnosticsAttached || !_owner.EnterEvidenceCallback()) return;
                    _consoleCallbacks++;
                    _owner._consoleActing++;
                }
                bool accounted = false;
                try
                {
                    int omitted;
                    string kept = Bounded(text, out omitted);
                    ClockReading reading = _owner._observation.ReadClock();
                    int bytes = 2 * (kind.Length + (kept == null ? 0 : kept.Length));
                    lock (_owner._gate)
                    {
                        bool keep = _owner._consoleWindow.AdmitConsole(bytes);
                        accounted = true;
                        if (keep)
                            _owner._sessionDiagnostics.Add(new SessionDiagnosticEvent(++_owner._diagnosticSequence,
                                _diagnosticSession, kind, kept, omitted, reading == null ? null : reading.Observed));
                    }
                }
                catch (Exception)
                {
                    lock (_owner._gate)
                    {
                        if (accounted) _owner._consoleWindow.MarkUncertain();
                        else _owner._consoleWindow.ConsoleUnprocessed();
                    }
                }
                finally
                {
                    lock (_owner._gate) { _consoleCallbacks--; _owner._consoleActing--; _owner.ExitCallback(); }
                }
            }

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Wait for the owned context’s actual closure event.
            //◇   Because:    A page can close or crash while its context remains open, and the SDK has no context
            //◇               closed-state poll.
            private void OnContextClosed(object sender, IBrowserContext args)
            {
                if (!_owner.EnterEvidenceCallback()) return;
                try
                {
                    lock (_owner._gate) _contextClosed = true;
                }
                finally
                {
                    _owner.ExitCallback();
                }
            }

            private void OnClose(object sender, IPage args)
            {
                Closed(false);
            }

            private void OnCrash(object sender, IPage args)
            {
                Closed(true);
            }

            //◆ Invariant: A crash takes precedence. An ordinary close during owned close waits for context join.
            private void Closed(bool crash)
            {
                bool duringOwnClose;
                lock (_owner._gate)
                {
                    if (!_owner.EnterEvidenceCallback()) return;
                    duringOwnClose = _closing && !crash;
                }
                try
                {
                    ClockReading reading = _owner._observation.ReadClock();
                    lock (_owner._gate)
                    {
                        _attached = false;
                        if (crash) _crashed = true;
                        if (!duringOwnClose) _owner._losses++;
                        if (_closure.Closed || duringOwnClose && JoinedOwnContextCloseLocked()) return;
                        _closure = new ProviderPageClosure(true, reading == null ? null : reading.Observed);
                        _closureDuringOwnClose = duringOwnClose && !_closeCoverageSettled;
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

            //◆ BoundInference:
            //◆   From:       SDK failure
            //◆   Warrants:   Report observed loss or closure first, then expiry only from the original cut, otherwise
            //◆               CompletionUnknown. SDK failure or timeout cannot establish a settled negative. Acting
            //◆               Failed requires pre-dispatch resolution; exception text supplies no facts.
            private ProviderOperationStatus Classify(Exception failure, MonotonicCut cut)
            {
                ProviderOperationStatus lost = Lost();
                if (lost != ProviderOperationStatus.Completed) return lost;
                if (cut.Lapsed(_owner._time.GetElapsedTime(cut.EntryTimestamp))) return ProviderOperationStatus.Expired;
                return ProviderOperationStatus.CompletionUnknown;
            }

            private ProviderOperationStatus Admitted(MonotonicCut cut, CancellationToken cancellation)
            {
                Ended admitted = _owner.Admitted(cut, cancellation);
                if (admitted == Ended.Completed) return ProviderOperationStatus.Completed;
                return admitted == Ended.Expired ? ProviderOperationStatus.Expired : ProviderOperationStatus.CompletionUnknown;
            }

            private ProviderOperationOutcome Outcome(ProviderOperationStatus status, bool delivered, string code,
                RequestObservationFacts requests = null, HttpStatusCheckFacts checkedStatus = null)
            {
                DiagnosticsCollection collection;
                return new ProviderOperationOutcome(status, delivered, code, TakeEntries(out collection), collection,
                    requests, checkedStatus);
            }

            private ProviderObservation Observation(ProviderOperationStatus status, ImmutableArray<CommandDetail> details, string code = null)
            {
                DiagnosticsCollection collection;
                ImmutableArray<DiagnosticEntry> entries = TakeEntries(out collection);
                return new ProviderObservation(status, details, entries, collection, code);
            }

            private ImmutableArray<DiagnosticEntry> TakeEntries(out DiagnosticsCollection collection)
            {
                lock (_owner._gate)
                {
                    var taken = new DiagnosticEntry[_entries.Count - _cursor];
                    for (int at = 0; at < taken.Length; at++) taken[at] = _entries[_cursor + at];
                    _cursor = _entries.Count;
                    collection = DiagnosticsInterruptedSince(_spanLosses) ? DiagnosticsCollection.Interrupted : DiagnosticsCollection.Observed;
                    _spanLosses = _owner._losses;
                    return ImmutableArray.Create(taken);
                }
            }

            private bool DiagnosticsInterruptedSince(int losses)
            {
                return _owner._losses != losses || _owner._disconnect.Disconnected || _crashed
                    || (!_attached && !_closureDuringOwnClose && !(_closeCoverageSettled && !_closure.Closed));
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
