//◆ Adapts owned Chrome pages to Playwright CDP operations over a connection this file does not own.
//◆ Best-known arts: adapter pattern; explicit native resource custody.
//◇ Minimal sufficiency: one provider adapter; SDK objects remain private.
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
    //◆ One provider, one browser, one control connection, one SDK driver. The first Open launches the image
    //◆  through the received IOwnedProcessControl only (inheritance disabled, a fresh nondefault profile under
    //◆  ProfileRoot, loopback port 0, about:blank, headless) and reads the endpoint only from that profile's
    //◆  DevToolsActivePort; then ConnectOverCDPAsync to that exact loopback endpoint. Each Open gets its own browser
    //◆  context and page. Never LaunchAsync, BrowserFetcher, BrowserURL discovery, reflection or a second CDP engine.
    //◆ Driver custody: Playwright.CreateAsync starts one node driver subprocess per provider. The SDK's
    //◆  whole public entry is that parameterless call, so the driver is not launched through B1 and is therefore
    //◆  outside both the scope's OwnedJob and ReadBrowserLaunchContainment, which answers over launches only. Its
    //◆  custody is this provider's own: it is identified by the authenticated startup witness, adopted by B1 as an
    //◆  exact owned process, and Retire answers Done only once that exact registered identity's exit was observed.
    //◆  An unidentified or unjoined driver leaves Retire not Done, never green.
    //◆ That custody opens before CreateAsync is submitted and ends only on an authenticated exit or on a named
    //◆  Owed, so a start whose managed task faulted, lapsed or published no object is still answered for: a node
    //◆  subprocess may exist either way. When the handshake authenticated an identity that B1 then did not adopt,
    //◆  this provider keeps that start's own wait-and-query pin and Retire answers Done only on that exact process
    //◆  object's own signal. A start that got no further than staging its channel keeps that channel, and
    //◆  retirement looks at it again — announce, pin, one challenge, verify — once per admitted pass and without
    //◆  waiting, inside the one lease its first admitted cut opened, and always before the disposal that would end
    //◆  the subject. A start that staged no channel at all can only be honestly Owed, and says so.
    //◇ The old no-Node restriction was this file's own SDK-specific rule, not a product guarantee; Root's
    //◇  Playwright choice supersedes it, and the driver is named here instead of being dropped.
    //◆ One launch attempt per provider: once a launch was submitted, whatever its outcome (refused, failed,
    //◆  expired, unknown, or a browser later lost), no later Open launches again; those Opens answer Failed
    //◆  (browser-not-connected) or Closed (browser-lost). A new browser needs a new provider.
    //◆ Lifetime: every SDK task this provider starts (driver start, connect, sends, page calls, closes,
    //◆  acks) is held in one ledger until it actually completes, however late; a result arriving after its call
    //◆  answered is never published. The transport is the SDK's own and is not this file's to own or dispose: the
    //◆  connection ends through the browser's CloseAsync and the driver through IPlaywright.Dispose, each on a held
    //◆  task of this file's own, never on a caller's thread. Every SDK callback enters and leaves a counted section;
    //◆  Retire answers Done only when the ledger is empty, no callback runs, the cut attempt did not throw and every
    //◆  subscription ended. CloseAsync returning, or Dispose returning, is never taken as that join.
    //◇ This pinned SDK's StdIOTransport.Close shuts the driver's stdin and then waits for its exit with no
    //◇  bound, and its IsClosed can be set before another close's wait finishes, so neither return is a join.
    //◆ Owed (not proved): that no SDK event reaches a handler after the connection ended. A late callback
    //◆  only records into retired state: the cast handler is detached and its closed flag stops any enqueue. Proving
    //◆  that join is left to the Pair.
    //◆ Owed by phase for the driver's own exit: a start that staged no channel, one whose channel never
    //◆  carried an announce, and one whose issued challenge was never answered all leave this provider without an
    //◆  identity it may speak for. Each stays Owed and is named by its phase; none is ever reported as closed.
    //◆ Containment course (a): the root is launched into the scope's own B1 OwnedJob (no breakaway, a
    //◆  member before it runs, never uncontained), so B1's Retire of the scope is the whole browser tree's end under
    //◆  the supported launch profile (limit at the Protocol's coverage specification), and the whole-browser promise
    //◆  is never weakened to the known root. The SDK driver is outside that Job and is answered for separately, by
    //◆  Retire's registered-exit requirement. Open's members are only the B1-launched root. The browser's children are
    //◆  pinned only by B1, through ObserveContainedMembers on a held task started after each Open and each completed
    //◆  Navigate, as the scope's exact members for its samplers and retirement; they are never this provider's
    //◆  session members, so a child's routine exit (a renderer swap, a page close) is not a boundary loss here.
    //◆  Proof limit: the real-child unit tests launch through a test-owned Job launcher, not B1; the B1 launch route
    //◆  is owed to the Pair.
    //◆ Every wait reads the received clock: elapsed first, then cancellation; a lapse answers Expired and
    //◆  a withdrawal leaves the call unsettled (Unknown/CompletionUnknown), its task still held.
    //◆ Admission: every SDK or launch submission, the first of a call and each one after an internal
    //◆  wait, is preceded by Admitted on the call's own cut and token (elapsed first). Once either has ended nothing
    //◆  further is submitted: the call answers Expired or Unknown/CompletionUnknown. Owned cleanup (closing a context
    //◆  or session this call created, ending the connection) still runs after the cut.
    internal sealed class ChromeProvider : IChromeProvider
    {
        private const int DiagnosticCharacters = 2048;
        private const int ProcessQueryLimitedInformation = 0x1000;
        //◆ the two rights a driver pin asks for and the only two it ever needs: wait on that process object
        //◆  for its exit, and read its creation time to confirm the identity. No terminate, memory or token right is
        //◆  requested, so a pin this file holds can never stop anything.
        private const int Synchronize = 0x00100000;
        //◆ the only two wait answers that mean anything here: the process object signalled, which happens on
        //◆  termination and never before it, and the zero wait lapsing, which means it is still running. Any other
        //◆  answer is a failed query and is never read as either.
        private const uint ObjectSignalled = 0;
        private const uint ObjectUnsignalled = 0x00000102;
        private const string NodeOptionsVariable = "NODE_OPTIONS";
        private const string WitnessVariable = "MEGA_PW_WITNESS";
        //◇ the derived margin of the one watch bound pair: the subject's watcher must outlast this
        //◇  provider's identification budget, never be an independently configured timer.
        //◇ It is not a cleanup allowance and is not widened into one. A retirement's own identification pass
        //◇  reads what the subject already wrote, whose files outlive the watch; where that pass issues the first
        //◇  challenge instead, an answer needs the subject's watch to still be armed, which past this margin it
        //◇  usually is not, and that case stays honestly owed rather than being bought a longer watch.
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
        //◆ TEMPORARY instrumentation, to be removed with the repair it is diagnosing: each entry carries the
        //◆  task and the name of the member that submitted it. The ledger's own rules are unchanged - one entry
        //◆  per Own call, duplicates kept, and each settlement removing exactly one matching entry.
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
        //◆ diagnostic only, and deliberately not first-only: the last answer this provider's own pin
        //◆  release actually gave, and the last read-only standing of the exact registered identity. The adoption
        //◆  category above stays first-only because it names how the identity was established; these two must not
        //◆  be masked by it, because the cause of a refused retirement arrives after adoption succeeded.
        private string _driverRelease;
        private string _driverStanding;
        private bool _driverExitObserved;
        //◆ the retained start custody of the one driver this provider started and did not adopt: that start's
        //◆  own staged channel, and then whatever of the handshake it got as far as — the pin for the announced
        //◆  identifier, the one challenge it issued, its authentication. It exists so a started driver still has an
        //◆  owner once the starting call's cut has ended, and for nothing else: it adopts nothing, registers
        //◆  nothing, and holds no right that could stop anything.
        private DriverCustody _custody;
        //◆ one retirement pass uses that custody at a time, so its pin is never queried by one pass while
        //◆  another releases it. A pass that finds it in use answers owed and names that; it never waits for it.
        private bool _custodyBusy;
        //◆ diagnostic only: what a retirement's last look at that custody reached, or why it was postponed,
        //◆  or null when no retirement has asked. It decides nothing.
        private string _driverResume;
        private readonly CutAttempts _cut = new CutAttempts();
        //◆ diagnostic only: the step of its own disconnection the admitted attempt entered last, or null when
        //◆  none has run. A label is never a completion and decides nothing (see CutPhase).
        private string _cutPhase;
        private IBrowser _cutBrowser;
        private IBrowser _cutLate;
        private IPlaywright _cutDriver;
        private ProviderDisconnect _disconnect = new ProviderDisconnect(false, null);
        private int _callbacks;
        //◆ one way: evidence-callback admission closes on the final eligible Done decision and never reopens.
        //◆  It gates the five evidence callbacks only; the first-disconnect loss observation stays ungated.
        private bool _evidenceCallbacksClosed;
        private int _losses;
        //◆ the console and page-error callbacks of every page of this provider, in one first-observed order
        //◆  stamped under the one gate below, retained until a reader acknowledges them by cursor and never cleared
        //◆  by an operation boundary or by retirement. The budget is a second BrowserDiagnosticWindow used for its
        //◆  console side only: that type already accounts exactly these entries, bytes, drops and exactness, so no
        //◆  further counter is introduced, and its HTTP side is deliberately unused here because the per-page window
        //◆  keeps owning HTTP. It is renewed only when acknowledgement has released every retained event, never by
        //◆  a new command.
        private readonly List<SessionDiagnosticEvent> _sessionDiagnostics = new List<SessionDiagnosticEvent>();
        private readonly BrowserDiagnosticWindow _consoleWindow = new BrowserDiagnosticWindow();
        private long _diagnosticSequence;
        private int _consoleActing;
        private bool _consoleEverAttached;
        //◆ the accounting of every console window this provider has already renewed, folded in before the
        //◆  renewal. Without it a reader that drained and acknowledged everything would see a renewed window's
        //◆  zeros and read a past overflow as though it had never happened, which would turn a disclosed omission
        //◆  back into silence.
        private long _consoleReceivedFolded;
        private long _consoleDroppedFolded;
        private long _consoleDroppedBytesFolded;
        private bool _consoleCountsExactFolded = true;
        private ProcessRef _root;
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

        //◆ requests every page's stop first (screencast stop, context close). Only the first Retire, and
        //◆  only within its own cut, lets those requested closes complete before the connection is cut; a zero or
        //◆  lapsed cut cuts it at once. It never asks the browser to close itself (Browser.close): the process exit is
        //◆  B1's.
        //◇ A browser-side close would end the connection in a way this file cannot tell from a crash.
        //◆ retiredScope and retired are the caller's relayed owned-process answer, or null — see this
        //◆  interface's own Retire for the two evidence routes and their refused substitutes. They change
        //◆  nothing below: every SDK stop, disconnect, quiet join and callback count is reached exactly as it
        //◆  is without them.
        public ProviderCloseOutcome Retire(OwnedScope retiredScope, RetireOwnedResult retired, MonotonicCut cut, CancellationToken cancellation)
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
            //◆ before the disposal below ends the driver that would answer: the one bounded identification
            //◆  pass over what this provider's own start left behind. It is what can turn a started but
            //◆  unidentified driver into one whose exit this provider may observe at all, so its place in this
            //◆  order is load-bearing: after the disposal there is nothing left to answer a challenge.
            ResumeDriverHandshake(cut, cancellation);
            DisconnectOwned();
            //◆ before the wait this fact can end, not after it: a relayed exit already supplied by the
            //◆  caller is read here, so a reservation whose only other witness is unobtainable does not spend a
            //◆  whole cut discovering evidence that arrived with the request. It changes no other prerequisite.
            LatchAndRecordRelayedDriverExit(retiredScope, retired);
            Ended ended = AwaitQuiet(cut, cancellation);
            int running = Acting();
            //◆ the exact registered driver's own exit is part of this join: a provider that started a
            //◆  driver it could not identify, or whose registered identity has not been observed exited by either
            //◆  of its two evidence routes, never answers Done however quiet its own ledger is.
            ProviderStatus drained = DriverEnded(retiredScope, retired, cut, cancellation);
            //◆ the eligible Done answer and the closing of evidence admission are one act: the reading is
            //◆  retaken under the gate, and work that appeared since the reading above refuses this pass
            //◆  instead of being reported as none. Nothing is dropped, exempted or shortened by it.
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

        public ProviderDisconnect ReadDisconnect()
        {
            lock (_gate) return _disconnect;
        }

        //◆ over this provider's browser launches only: None until one is submitted, then Contained,
        //◆  because every launch it submits asks B1 for the scope's own OwnedJob. The SDK driver is a caused process
        //◆  and not a launch, so it is deliberately absent from this answer; its exit is required by Retire instead.
        public BrowserLaunchContainment ReadBrowserLaunchContainment()
        {
            lock (_gate) return _launched ? BrowserLaunchContainment.Contained : BrowserLaunchContainment.None;
        }

        //◆ asks B1 to pin what the scope's OwnedJob holds now, so the browser's children become the scope's
        //◆  exact members for its samplers and retirement. It runs on a held task of its own, started once the calling
        //◆  Open or Navigate was classified, so its time never moves that call's answer or spends its budget; its own
        //◆  cut is ObservationBudget, never past the calling cut's remainder, admitted elapsed first, and it carries no
        //◆  operation token. One observation acts at a time: a request while one acts, or after Retire began, starts
        //◆  none (the next Open or Navigate observes again). Its answer decides nothing here: B1 keeps the pins, and a
        //◆  lapsed, refused or unknown observation stops nothing.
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

        //◆ the first Open's launch, endpoint and connection under one cut, the root requested into the
        //◆  scope's OwnedJob. A root created but not published by B1, or an unidentified creation, is never a member,
        //◆  but it is inside that Job or was never created, so membership is still Contained. A root that exits before
        //◆  the connection is a Closed Open with its disconnect kept.
        //◆ A successful exclusive leaf creation is retained before launch, including later failed or
        //◆  withdrawn setup. A refused existing candidate is never owned. Removal is separate from SDK retirement
        //◆  and requires the complete B1 scope/provider/page-use/operation conjunction supplied by the Lifetime.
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
            lock (_gate) _root = result.Process;
            members = ImmutableArray.Create(result.Process);
            string endpoint;
            ProviderStatus found = ReadEndpoint(profile, result.Process, cut, cancellation, out endpoint, out providerCode);
            if (found != ProviderStatus.Done) return found;
            return Connect(endpoint, asset, cut, cancellation, out browser, out providerCode);
        }

        //◆ The retained console and page-error observations after afterSequence, in this provider's own
        //◆  first-observed order over all of its pages, with the standing that qualifies them. Presenting a cursor
        //◆  acknowledges everything at or below it and is the only thing that releases retention: a read alone
        //◆  releases nothing, so an event read but not yet made durable is handed out again rather than lost.
        //◆ The console budget is renewed only once acknowledgement has released every retained event, never
        //◆  at an operation boundary. A partly drained retention keeps its budget charged, which can refuse a new
        //◆  callback that a per-entry release would have admitted; refusing is counted as a disclosed drop, and
        //◆  the conservative direction is the honest one because the existing window type offers one renewal and
        //◆  no per-entry release, and inventing one would be a new mechanism for no evidence gained.
        //◆ Retirement clears nothing here, so a reading after it is still a reading, marked Retired.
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
                //◆ Interrupted on an observed loss or disconnect; NotCollected only when no console callback
                //◆  was ever taken. A drop is an omission inside a collected span, not a failure to collect.
                DiagnosticsCollection collection = !_consoleEverAttached ? DiagnosticsCollection.NotCollected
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

        //◆ Folds the window's accounting into this provider's totals before renewing it, so no past
        //◆  omission is forgotten by the renewal. Called under the gate.
        private void RenewConsoleWindow()
        {
            ConsoleWindowCounts counts = _consoleWindow.ReadConsole();
            _consoleReceivedFolded = Total(_consoleReceivedFolded, counts.Received);
            _consoleDroppedFolded = Total(_consoleDroppedFolded, counts.Dropped);
            _consoleDroppedBytesFolded = Total(_consoleDroppedBytesFolded, counts.DroppedBoundedBytes);
            if (!counts.Exact) _consoleCountsExactFolded = false;
            _consoleWindow.Reset();
        }

        //◆ a saturating sum: a count that cannot be represented stops being exact rather than wrapping.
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

        //◆ Ordinary protected local storage, as TemporaryFrames: observed reparse points are refused;
        //◆  a swap between the check and native call is a disclosed platform limit. Only the recorded direct child
        //◆  is deleted. Neither the shared parent nor discovered/refused/old leaves are cleanup targets.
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

        //◆ Each setup query has the same original cut/token. A prior admitted call may finish late;
        //◆  that return never authorizes a subsequent query or mutation. Cleanup uses its own separate course.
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

        //◆ The caller first established the parent reachable. Only an actual not-found response is
        //◆  absence; denied/unavailable/failed queries throw and become Retained, never Directory.Exists false.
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

        //◆ the provisional process handle and its creation time: the same operating-system reads the
        //◆  owned-process box uses for its own pins, taken here to hold the announced identifier against reuse while
        //◆  this provider authenticates it. It is released on every path except the one phase that keeps it as this
        //◆  start's retained custody, and that phase releases it itself.
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(int desiredAccess, bool inheritHandle, int processId);

        [DllImport("kernel32.dll", EntryPoint = "GetProcessTimes", SetLastError = true)]
        private static extern bool GetProcessTimes(IntPtr process, out long creation, out long exit, out long kernel, out long user);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);

        //◆ one instant poll of a held process object's signalled state, never a wait: the same read the
        //◆  owned-process box uses to settle its own pins. A process object signals when that process terminates
        //◆  and at no other time, so a signalled handle is the exit itself rather than evidence about it.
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

        //◆ DevToolsActivePort of the owned profile: its port line and browser path line, loopback only.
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

        //◆ a connection that completes after its Open answered is never published: Retire disconnects it.
        //◆  A connection already lost when its handler attaches is recorded as a loss, never missed.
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

        //◆ the one SDK driver of this provider, started before the first connection and held for the
        //◆  provider's life. The flag is raised before the submission, so a driver whose start failed, lapsed or
        //◆  never published still makes Retire require an observed exit: a node subprocess may exist either way and
        //◆  this file cannot establish that none does. A driver that completes after its Open answered is never
        //◆  published and is disposed by the cut.
        //◆ The driver is identified while its own start is still pending, not after it: a start that
        //◆  wedges or never returns would otherwise strand a running driver this provider could not name. A start
        //◆  that could not finish identifying it hands its channel to the retained custody, and a retirement's own
        //◆  looks under that custody's one lease are the only identification that ever happens later. The
        //◆  admission values are restored on every path, including every failure, and immediately: the child has
        //◆  already inherited them by then, because Run submits its call synchronously. The staged directory is
        //◆  removed on every path too, except the one phase that still owns it as a channel a challenged child may
        //◆  yet answer into; that custody removes it itself and no later start ever adopts it.
        //◇ Start is already the provider's one serialized create phase (_startingBrowser), so no second gate
        //◇  is introduced for it.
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
            string priorOptions = null;
            string priorAdmission = null;
            bool admissionSet = false;
            bool optionsSet = false;
            try
            {
                staged = StageWitnessDirectory();
                if (staged == null)
                {
                    providerCode = "witness-stage-refused";
                    return ProviderStatus.Failed;
                }
                else
                {
                    //◆ the channel becomes this start's retained custody before the submission that will use
                    //◆  it, because the submission itself can spend the whole cut: CreateAsync's own synchronous
                    //◆  part runs on this thread, so identification below may find the cut already ended without
                    //◆  having read anything. An owner that only recorded a channel it then deleted would leave a
                    //◆  started driver with no channel and no identity at all, which is the state nothing can
                    //◆  resolve later. From here the channel's owner is that custody, on every path.
                    priorOptions = Environment.GetEnvironmentVariable(NodeOptionsVariable);
                    priorAdmission = Environment.GetEnvironmentVariable(WitnessVariable);
                    Environment.SetEnvironmentVariable(WitnessVariable, Admission(staged, asset, priorOptions, cut));
                    admissionSet = true;
                    Environment.SetEnvironmentVariable(NodeOptionsVariable, Required(priorOptions, asset));
                    optionsSet = true;
                    Retain(new DriverCustody(staged));
                    lock (_gate) _driverCreated = true;
                    starting = Run(() => Playwright.CreateAsync());
                    lock (_gate) _startingDriver = starting;
                    Identify(scope, cut, cancellation);
                }
            }
            finally
            {
                try
                {
                    if (optionsSet) Environment.SetEnvironmentVariable(NodeOptionsVariable, priorOptions);
                }
                finally
                {
                    try
                    {
                        if (admissionSet) Environment.SetEnvironmentVariable(WitnessVariable, priorAdmission);
                    }
                    finally { ReleaseStagedWitness(staged); }
                }
            }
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

        //◆ the one driver this provider's own CreateAsync started, authenticated and then adopted by B1 as
        //◆  an exact owned process of the scope. Nothing here adopts by pid, image, parentage or nearby time: the
        //◆  announced pid is a candidate only, and only an answer no other holder could produce admits it.
        //◆ Every exit is fail closed. A missing hook, a failed purpose check, a lost announce, a second
        //◆  announcer, an unverified answer or a lapse before the answer leaves the driver unidentified: no
        //◆  registration, no kill of any pid, and retirement cannot answer Done for it. Nothing foreign is ever
        //◆  stopped, and a candidate that was never registered is never acted on.
        //◆ What it leaves behind on each of those exits is this start's retained custody, at whatever phase
        //◆  it reached, so the driver it started still has an owner after this call's cut. A registration that
        //◆  succeeded is the one exit that keeps nothing: B1 then holds that identity's own pin.
        private void Identify(OwnedScope scope, MonotonicCut cut, CancellationToken cancellation)
        {
            if (scope == null) { RecordDriverIdentity("scope-unknown"); return; }
            DriverCustody custody;
            lock (_gate)
            {
                custody = _custody;
                if (custody == null || custody.Witness == null) { RecordDriverIdentity("channel-unavailable"); return; }
                //◆ the same one holder rule the resumed pass obeys, asserted from this side too: the
                //◆  handshake has exactly one owner at a time, and this start is it until it returns.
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
                //◆ B1 took its own separate pin on this exact identity, so this start's provisional pin and
                //◆  its channel have no purpose left and are released here. Nothing of this provider's own is kept
                //◆  for an adopted driver, and the pin was never a kill target on any path.
                ReleaseCustody(custody);
            }
            finally
            {
                lock (_gate) _custodyBusy = false;
            }
        }

        //◆ the start's own identification, within the call cut it was always bounded by: it may wait for the
        //◆  announce and for the answer, because that caller asked for a browser and is holding its own budget.
        //◆ Pending means a later look could still get further; Refused means the one answer was spent or the
        //◆  custody is unresolvable, and nothing can establish this identity any more.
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

        //◆ one look, with no wait of any kind, at whichever step this custody is waiting on: it takes no cut
        //◆  because a retirement pass must leave its siblings the rest of the one they share. Each step is skipped
        //◆  when the custody already holds its result, so no look re-announces or re-pins.
        //◆ Issuing the challenge is a write, not a look, so it shares the pin's pass and its answer is the
        //◆  next pass's look.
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

        //◆ this custody's own pin on the exact announced identifier, with its creation time, taken before
        //◆  any challenge is issued so the identifier cannot be recycled under it.
        //◆ A late pin may find that identifier already held by something else; it then holds a stranger and
        //◆  learns nothing, because only the one-time secret answers. An unproved pin is never authority.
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
                //◆ the same creation FILETIME in UTC, exact to 100 ns, that the owned-process box reads for
                //◆  its own pins; never a local-kind or clock-derived start time.
                custody.Birth = new DateTimeOffset(DateTime.FromFileTimeUtc(creation), TimeSpan.Zero);
            }
            return Reached.Established;
        }

        //◆ the one challenge this custody will ever carry, written once and then kept exactly as issued. A
        //◆  custody that already has one is already issued: this answers established without writing anything, so
        //◆  no path can re-challenge a subject whose single answer is already owed to the first one.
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

        //◆ the verified answer over this exact identifier and this post-pin challenge, from the one
        //◆  announcer, is the authentication. It completes before any admission gate or adoption, so a refusal
        //◆  after this point is a failure to adopt an identity this provider has already proved.
        //◆ The channel's whole purpose is spent with it: nothing further is ever asked of the subject, so
        //◆  the directory is released here rather than waiting for the pin's own end.
        private Reached Confirmed(DriverCustody custody)
        {
            int announcers = Announcers(custody.Witness);
            if (announcers == Unreadable) { RecordDriverIdentity("announcers-unreadable"); return Reached.Refused; }
            if (announcers != 1) { RecordDriverIdentity("announcer-collision"); return Reached.Refused; }
            lock (_gate) custody.Authenticated = true;
            ReleaseWitness(custody);
            return Reached.Established;
        }

        //◆ how far one identification step got: it established its own result, a later look could still
        //◆  reach it, or it is refused for good.
        private enum Reached { Established, Pending, Refused }

        //◆ polls for the one exclusive announcement within this call's own cut. A collision record means
        //◆  two participants announced, which is unresolved custody and never resolved by choosing one.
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

        //◆ the announcement is a candidate, not an identity: its parent must be this process and its
        //◆  interpreter must be the driver image staged beside this assembly. Both are necessary conditions on an
        //◆  authenticated answer, never adoption authority by themselves.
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

        //◆ the answer only the announced holder of its own one-time secret can produce, over its exact
        //◆  pid, this request's nonce and this fresh post-pin challenge.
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

        //◆ the answer written into the channel, or null when none is readable yet. An unreadable channel is
        //◆  not an absent answer and is never read as one: it answers null and leaves the question open.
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

        //◆ length-independent comparison of two equal-length hexadecimal digests.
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

        //◆ how many participants announced: one is the expected driver, more than one is unresolved
        //◆  custody. A lost exclusive create leaves a collision record, so a second announcer is visible rather
        //◆  than silently discarded. A directory it cannot read answers Unreadable, never a count, because an
        //◆  invented zero or one would admit or dismiss a participant on no evidence.
        //◆ It never throws: this runs inside the identification of a driver that may already exist, and an
        //◆  escaping failure would leave Open answering through an exception instead of a status, stranding a
        //◆  driver this provider had not yet published.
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

        //◆ the admission this provider hands its own expected driver: where to answer, which parent and
        //◆  interpreter entry prove the role, the prior options to restore for its own descendants, and the one
        //◆  watch bound derived from this call's identification budget.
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

        //◆ one pair derived from one calculation: the subject's watch outlasts the budget this provider
        //◆  will spend identifying it, so a slow but healthy driver start lapses as unidentified on this call's own
        //◆  cut instead of being degraded by a watcher that closed first. There is no separate setting or clock.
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

        //◆ the pinned witness asset staged beside this assembly, or null when it is absent. The SDK
        //◆  resolves its own driver from the same directory, so an arrangement that moved one moved both and the
        //◆  absence is reported rather than guessed around.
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

        //◆ a fresh exclusive directory for one identification, under this process's own temporary root,
        //◆  removed by its owner. Only a directory this call created is used; an existing one is never adopted.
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

        //◆ the one started driver's retained start custody, phase by phase: the channel that start staged,
        //◆  then the pin it opened for the exact announced identifier, then the one-shot handshake values it
        //◆  issued for it, then its authentication. It begins as the channel alone, because that is all a start
        //◆  whose cut ended inside CreateAsync ever has, and that channel is exactly what a later pass needs.
        //◆ Each value is written once, by the one pass holding this custody, and never rewritten: the
        //◆  subject answers one challenge and then releases its own watch, so a second nonce or challenge would
        //◆  void the only answer it will ever give.
        //◆ Authenticated says the verified answer and the single announcer were already established, so the
        //◆  pin is this provider's own driver's. Until then the pin names an announcer and nothing more, and no
        //◆  answer about that process may be read as this driver's.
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
            //◆ the one cleanup lease: the first admitted retirement pass's own cut, copied exactly and never
            //◆  re-stamped, extended or replaced, as the whole window in which this custody may still be
            //◆  identified. When it ends the custody is released and the driver's disposal proceeds.
            internal MonotonicCut Lease;
            internal bool Leased;
        }

        //◆ Publishes that custody once, as the one serialized handoff from the start that owns the handshake
        //◆  to the cleanup that may finish it. Only one start of a provider ever runs, so a second record cannot
        //◆  arrive; if one somehow did, the newcomer is released here rather than silently replacing a holder
        //◆  whose channel and pin nobody would then release.
        private void Retain(DriverCustody custody)
        {
            bool taken;
            lock (_gate) { taken = _custody == null; if (taken) _custody = custody; }
            if (taken) return;
            RemoveStagedWitness(custody.Witness);
            if (custody.Pin != IntPtr.Zero) CloseHandle(custody.Pin);
        }

        //◆ Removes the staged channel unless the retained custody still owns that exact directory, which it
        //◆  does on every path where this start kept one: the subject may still announce into it or answer into it,
        //◆  and one later pass is what it is kept for. The custody removes it itself. This is the other side of
        //◆  that one ownership, for a directory no custody took or one whose custody already ended.
        private void ReleaseStagedWitness(string staged)
        {
            if (staged == null) return;
            lock (_gate)
            {
                if (_custody != null && string.Equals(_custody.Witness, staged, StringComparison.Ordinal)) return;
            }
            RemoveStagedWitness(staged);
        }

        //◆ Ends the channel's own life: the answer can no longer arrive or has already been read. The
        //◆  directory is taken out of the record under the gate and removed by the taker, so it is removed once.
        private void ReleaseWitness(DriverCustody custody)
        {
            string witness;
            lock (_gate) { witness = custody.Witness; custody.Witness = null; }
            RemoveStagedWitness(witness);
        }

        //◆ Ends the whole retained custody: the channel, then the pin. Each is taken out of the record
        //◆  under the gate before it is released, so neither is released twice and neither is left held. The record
        //◆  itself stays, with no pin, because it is the phase this retirement reports.
        private void ReleaseCustody(DriverCustody custody)
        {
            IntPtr pin;
            lock (_gate) { pin = custody.Pin; custody.Pin = IntPtr.Zero; }
            ReleaseWitness(custody);
            if (pin != IntPtr.Zero) CloseHandle(pin);
        }

        //◆ cleanup identification of a driver that already exists: no SDK call, no process, no registration
        //◆  and no scope touch, so a closed B1 admission is not in its way. It runs before the disposal that would
        //◆  end the subject, and the look itself only while the caller's own setup is quiescent and no other pass
        //◆  holds this custody, so it never races that start.
        //◆ Two bounds, both required: this pass's own cut admits the look, and one lease — the first
        //◆  admitted pass's cut, copied as it stands — is the whole window. An unadmitted pass never looked, so it
        //◆  neither opens nor spends the lease; no number of later passes extends it.
        //◆ The bound is opened by that first admitted cut whether or not the look can follow it, because
        //◆  everything that waits for this custody waits on the lease: a precondition that postponed the bound
        //◆  as well would leave the driver's deferred disposal with nothing to end it.
        //◆ Each look is one step from the phase reached, never a restart and never a second challenge: the
        //◆  subject answers once, so a fresh nonce would void the only answer it will ever give.
        //◆ Established keeps the pin, Refused and an ended lease release the custody whole so the driver's
        //◆  disposal stops waiting on it, and Pending is kept as it stands and stays honestly owed.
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
                //◆ the bound opens here, on this first admitted cut itself, above the look's own
                //◆  preconditions: each of those postpones a look only, and must never postpone the bound, or a
                //◆  setup that never quiesces would leave this driver's disposal deferred by nothing at all.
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

        //◆ diagnostic only: how far the last look reached, or what postponed it. It decides nothing and no
        //◆  caller may read it as an identity or an exit.
        private void RecordDriverResume(string outcome)
        {
            lock (_gate) _driverResume = outcome;
        }

        //◆ The relayed route's whole decision, in one place and used at both points it is needed: when this
        //◆  provider registered a driver whose exit is not yet observed and the relayed answer is that exact
        //◆  scope's own Retired with nothing still owned, the exit is latched and the release labelled, because
        //◆  that label is this provider's disclosure of which route established the exit.
        //◆ Guard, match, latch and label are one hold of the gate, so no reader can see the exit latched
        //◆  without its label. Everything under it is pure: the same static comparison, a flag and a string. No
        //◆  native query, no new state and nothing scheduled, so this is never held across native work.
        //◆ Nothing is forged: a provider that created no driver, one whose driver is not known yet, and one
        //◆  whose exit is already observed all leave here having done nothing, so a course that relays nothing
        //◆  still reaches the pin route in DriverEnded after its joins.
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

        //◆ Done only when this provider started no driver, or the exact registered driver's exit was
        //◆  observed, by either of ScopeRetiredTheDriver's two routes, or — for a driver this provider
        //◆  authenticated and B1 did not adopt — by its own retained pin below. The observation is latched, so a
        //◆  later retry does not turn an established exit back into an unknown one.
        //◆ The relayed fact is read before this provider's own pin release because the two are the same
        //◆  observation reported by two owners, and only one of them still holds a handle by then: once the scope's
        //◆  own retirement has released that pin, this provider's release can only answer NoPin, which establishes
        //◆  nothing. When no fact is relayed the pin route is unchanged and is the only route.
        //◆ That relayed decision lives in one operation, which this retirement also asked before its quiet
        //◆  wait; asking it here again is what accepts a driver identified only during those joins.
        private ProviderStatus DriverEnded(OwnedScope retiredScope, RetireOwnedResult retired, MonotonicCut cut, CancellationToken cancellation)
        {
            //◆ the same one relayed decision as before the quiet wait, asked again here because a driver this
            //◆  provider only identified during those joins is known by now and its relayed exit is still that
            //◆  scope's own fact. Asking twice costs one pure comparison and keeps one decision, not two.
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

        //◆ the only evidence for a driver this provider started and no owner adopted: the pin that start
        //◆  opened for the announced identifier before issuing its challenge, so that identifier cannot have been
        //◆  recycled under it, and the verified answer is what makes the handle this driver's, not an announcer's.
        //◆ Exit is that process object's own signal, read instantly and never waited on, because a process
        //◆  object signals on termination and at no other time. One read per admitted pass: this call shares its
        //◆  cut with the retirement's other steps and its owner re-asks, so a later signal is a later pass's
        //◆  answer, and a spent cut reads nothing rather than answering from a stale look. Unsignalled is a live
        //◆  driver, anything else a failed query; those, an unauthenticated or absent pin and a custody another
        //◆  pass holds all stay owed and named. Nothing here terminates, re-opens, adopts or registers.
        //◆ An unauthenticated custody whose lease has ended is released first, whichever cut this pass
        //◆  carries, because owned cleanup outlives a cut: that is what lets the deferred disposal proceed, and
        //◆  the driver stays unknown. The SDK disposal's own return is still never read as the exit.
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

        //◆ Whether a relayed owned-process retirement establishes this exact registered driver's exit. Every
        //◆  one of these must hold: this provider successfully registered a driver (so it holds that exact adopted
        //◆  reference and the scope its owner admitted it into); the relayed scope is that same scope, matched on
        //◆  kind and on exact identity the way that box matches its own, never on a diagnostic string; the relayed
        //◆  status is Retired; and StillOwned is an established empty list.
        //◆ Only all four together are the fact, because that box answers Retired for a scope only when no
        //◆  entry of it remains, and an admitted entry leaves a scope only after that exact process was observed
        //◆  exited and its pin released. So Retired with nothing still owned says this driver exited and was
        //◆  released, by the owner that still held its handle. It is the same observation this provider's own pin
        //◆  release would have reported, not a weaker one.
        //◆ Each refusal below is load-bearing. Another scope says nothing about this driver. Owed never
        //◆  settles a scope whatever its list, and an empty list with Owed least of all. A default StillOwned is an
        //◆  unestablished list, not an empty one, and Retired is this enumeration's zero value, so a default or
        //◆  unset result would otherwise read as the strongest possible fact.
        private static bool ScopeRetiredTheDriver(ProcessRef driver, OwnedScope retiredScope, RetireOwnedResult retired)
        {
            if (driver == null || driver.Scope == null || retiredScope == null || retired == null) return false;
            if (driver.Scope.Kind != retiredScope.Kind) return false;
            if (!string.Equals(driver.Scope.ScopeId, retiredScope.ScopeId, StringComparison.Ordinal)) return false;
            if (retired.Status != RetireOwnedStatus.Retired) return false;
            return !retired.StillOwned.IsDefault && retired.StillOwned.Length == 0;
        }

        //◆ a scope's kind and identity for the diagnostic line only; it decides nothing.
        private static string Named(OwnedScope scope)
        {
            return scope == null ? "none" : scope.Kind.ToString() + "/" + scope.ScopeId;
        }

        //◆ diagnostic only: the answer this provider's own pin release actually gave, or the relayed
        //◆  owned-scope fact that established the exit instead, recorded on every pass. It decides nothing and no
        //◆  caller may read it as an exit.
        private void RecordDriverRelease(string outcome)
        {
            lock (_gate) _driverRelease = outcome;
        }

        //◆ diagnostic only: one read-only observation of the exact registered driver identity, taken when
        //◆  its own pin no longer answers Released, so a receipt can say whether that identity then reads Exited,
        //◆  NotPresent, Alive or Unknown instead of leaving the cause to be guessed.
        //◆ It is never read as the exit itself and decides no status here. Its own contract forbids that
        //◆  for NotPresent in terms: "it is never an exit, a death or a cause, and a caller that needs an observed
        //◆  exit may not read it as one." The call is the read-only host observation this provider already
        //◆  receives; it grants no process authority and stops nothing.
        //◇ It answers under this call's own original cut and token, elapsed first, so it extends no wait; any
        //◇  failure of the observation itself stays a recorded category and never changes the outcome.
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

        //◆ this provider's whole retirement standing, for the retirement activity's disclosure, never a
        //◆  cleanup claim and never an exit: the driver identity it established, its exact adopted pid and birth,
        //◆  the fixed categories of its last pin release and last read-only standing, the phase its retained
        //◆  start custody is in, and — for a retirement that has not reached Done — the ledger, callback, setup
        //◆  and cut-attempt facts plus each page's own cast, reservation and context-closure standing, each
        //◆  documented on the helper that composes it. Every part is a snapshot and none of them is a join.
        //◆ The custody phase is what makes a refused retirement readable: none is a start that staged no
        //◆  channel at all, channel is one that never read an announce, pinned is an issued challenge still
        //◆  unanswered, authenticated is this provider's own proved identity awaiting its exit, and released is a
        //◆  custody whose channel and pin are both gone, whether after an observed exit or after a refusal.
        //◆ The adoption secret is deliberately absent. It authenticates one handshake and nothing is
        //◆  served by disclosing it; the birth is the part that identifies the process.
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

        //◆ one task's own reported status, or none when no such task was ever submitted. It is a snapshot of
        //◆  what the framework says now and never a join: a status is not an outcome anyone here has read.
        private static string Standing(Task task)
        {
            return task == null ? "none" : task.Status.ToString();
        }

        //◆ Called under the gate. The ledger's own count with its entries grouped by their ACTUAL reported
        //◆  TaskStatus, so a receipt can say whether this provider's submitted SDK work is waiting to run,
        //◆  running or already settled while the ledger still holds it.
        //◆ Each entry is grouped as its submitting member's name with that status, TEMPORARILY, so a
        //◆  surviving entry can be named instead of guessed. The name is the compiler's own caller name at the
        //◆  point the work was submitted to this ledger, and that is ALL it says: it names which member asked,
        //◆  never when the SDK admitted the request, never any ordering against another thread's state, and
        //◆  never an outcome. Two members of this file may share a simple name; the name is read as written.
        //◆  The admission fact above (cutAdmitted) remains separate and is not evidence about any entry.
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

        //◆ Called under the gate: every page this provider still holds, each with its own retirement
        //◆  standing, so the cast, the reservation and the context closure are separate facts rather than one
        //◆  "provider" verdict.
        private string PagesLocked()
        {
            if (_pages.Count == 0) return "0";
            string described = _pages.Count.ToString(CultureInfo.InvariantCulture) + "[";
            foreach (SdkPage page in _pages) described += page.RetirementStandingLocked() + "|";
            return described + "]";
        }

        //◆ the call's own remaining budget as whole milliseconds, at least one: every SDK operation is
        //◆  bounded by this cut and never by the SDK's own default timeout.
        private int Milliseconds(MonotonicCut cut)
        {
            double remaining = cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp)).TotalMilliseconds;
            if (remaining < 1) return 1;
            return remaining > int.MaxValue ? int.MaxValue : (int)remaining;
        }

        //◆ an Open that does not answer Done leaves nothing open behind it: a context it created is closed
        //◆  (at once, or when its late creation completes), and a page it already holds is listed and closed through
        //◆  its own close request, so Retire joins it.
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
            diagnostics = opened.OpeningDiagnostics();
            page = opened;
            providerCode = "opened";
            return ProviderStatus.Done;
        }

        //◆ owned cleanup of a context created for an Open that did not answer Done; the wait for its
        //◆  creation and the close request are both held in the ledger.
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

        //◆ elapsed first, then the token: Completed only while the cut is open and the caller still waits.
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

        //◆ the connection ends through the browser's own CloseAsync and the driver through the SDK's
        //◆  Dispose; the transport is the SDK's and is never disposed by this file. Those requests are MADE on
        //◆  this thread, before this call returns, so the owner that stops a peer next cannot get ahead of them;
        //◆  everything that waits for them, and the blocking disposal itself, runs on the one held task below,
        //◆  never on the caller's thread. Retire stays bounded by its cut and counts that task as acting.
        //◇ This pinned SDK's transport close waits for the driver's exit without bound, so no wait on it may
        //◇  run on a caller's thread.
        //◆ One cut attempt runs at a time (CutAttempts); a later call starts another for an object the last
        //◆  one did not cover, or again after an attempt that threw. A browser stop (B1's kill) that closes the
        //◆  connection before this cut does is not this file's own close and is recorded as a loss.
        //◆ The driver argument alone waits while an unauthenticated custody still holds its channel, because
        //◆  that subprocess is the only thing that can answer it and the stop fan-out's zero cut runs before any
        //◆  pass could look. Connections are still asked to close on that same pass, and the wait ends by itself:
        //◆  authentication, refusal, an ended lease or a released custody all let the next call dispose.
        //◆ An object a previous attempt already submitted a close for is not asked again unless that attempt
        //◆  threw, so a second close cannot fault the later attempt the deferred driver needs.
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
                //◆ With no acquired SDK object there is no disposal task to schedule; synchronous setup
                //◆  remains a separate quiet predicate, never a fabricated callback count. A driver whose disposal
                //◆  waits is the same case: nothing is scheduled now and the next call schedules it.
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
            //◆ outside the gate, and the one task this ledger owns for the whole teardown: its own first
            //◆  steps run on this thread, so the close requests are made before this call returns.
            Own(TeardownAsync(closeBrowser, closeLate, disposeDriver));
        }

        //◆ Whether the disposal still waits for the answer only that subprocess can give. Called under the
        //◆  gate. True only while an unauthenticated custody holds its channel, and the lease answers for itself
        //◆  here, so no pass has to return for the wait to end. Unleased means no admitted retirement cut has
        //◆  arrived yet — the stop fan-out's own zero-cut window — and the first one that does opens the bound
        //◆  even when its look is postponed. No deferral can make Retire answer Done: that needs the exact exit.
        private bool DeferringDriverLocked()
        {
            DriverCustody custody = _custody;
            if (custody == null || custody.Authenticated || custody.Witness == null) return false;
            if (!custody.Leased) return true;
            return custody.Lease.End(_time.GetElapsedTime(custody.Lease.EntryTimestamp), false) == CutEnd.None;
        }

        //◆ one held cut attempt; its outcome reaches CutAttempts before the task completes, so the ledger
        //◆  never empties ahead of a recorded throw.
        //◆ One admitted attempt's whole teardown, ordered by what the SDK's own lifetime requires: both
        //◆  connections are ASKED to close first, on the caller's thread, before this operation's first await,
        //◆  so an owner that stops a peer next cannot get ahead of those requests. Both are then awaited,
        //◆  whatever the other did — and only after that is the driver disposed, because the transport that
        //◆  disposal ends is the very thing those requests are travelling on. A disposal that lands under an
        //◆  outstanding request can strand it, so the transport outlives its own async users here.
        //◆ The FIRST failure is the one kept, the attempt ledger ends on every path before this task
        //◆  completes, and a start that throws becomes its own faulted task so the step after it still starts.
        //◆  The disposal's return is never read as the driver's exit, and nothing started here is left
        //◆  unawaited.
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

        //◆ asks one connection to close and answers that request's own task, unawaited. The handler is
        //◆  detached first, so the disconnect this close raises reaches nobody and is not a loss, while every
        //◆  disconnect before the detach was already recorded. A synchronous throw becomes this task's own
        //◆  fault, so a later step still starts; the task is not put in the ledger, because this teardown awaits
        //◆  it and one aggregate attempt is what the ledger owns.
        //◆ The two labels are different facts: one says the call is about to be made, the other that it
        //◆  returned its task. Only the second says this API was actually invoked.
        //◇ Playwright has no Disconnect: CloseAsync is the only public end of a connection, and the measured D3
        //◇  course showed it raises Disconnected while the separately owned Chrome root stays Alive, so it is this
        //◇  file's own cut and not a browser stop.
        //◆ Residual: a genuine loss falling between the detach and the close cannot be told from this own
        //◆  close by any means this file has, so it is not recorded.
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

        //◆ awaits one started step whatever the other steps did and answers its failure, or null when it
        //◆  succeeded or was never started. It never skips a started step and never rethrows.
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

        //◆ diagnostic only: which step of its own disconnection the admitted attempt entered last, so a
        //◆  receipt can say where a disconnection that never returned is standing instead of leaving it to be
        //◆  guessed. One label, written under the gate before each step, read only by this owner's own
        //◆  disclosure. It decides nothing, waits for nothing and is never a completion: a label says a step was
        //◆  ENTERED, never that it returned, and the attempt's own admission and faults remain separate facts.
        private void CutPhase(string phase)
        {
            lock (_gate) _cutPhase = phase;
        }

        //◆ quiet: the ledger is empty, no callback runs, no cut attempt is admitted and the last one did not
        //◆  throw, and neither a connection nor a driver still being acquired is in flight. The SDK's transport
        //◆  is not this file's to observe, so no socket or receive-task term appears here; the driver's own exit
        //◆  stays owed.
        //◆ The admission is read in THIS critical section, beside the ledger's own snapshot, because an
        //◆  attempt is admitted under this gate and its task is owned after the gate is released: a reading taken
        //◆  before entering could see neither, and answer quiet over a teardown that had already begun. Counting
        //◆  admission and the owned task together covers that whole interval, and overlapping is deliberate -
        //◆  this answer may never be short.
        //◇ Lock order is the one this method already used: this gate, then the attempt ledger's own. Every
        //◇  CutAttempts member takes only that gate and calls nothing out, so no inverse order exists.
        private int Acting()
        {
            lock (_gate) return ActingLocked();
        }

        //◆ the same reading, called under the gate: every term and its reason are the mark above, unchanged.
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

        //◆ The final eligible Done decision's own critical section, and the only place admission closes: the
        //◆  quiet reading is taken AGAIN here with this owner's setup count beside it, because the earlier
        //◆  readings were separate ones, and evidence admission closes only if both are zero. Answering Done is
        //◆  then the same act as closing that admission, so nothing can be admitted between them.
        //◆ `_opens` is this owner's own field and cannot rise after retirement began (Open refuses first), so
        //◆  this conjunct makes the precondition self-contained rather than resting on AwaitQuiet's own reads.
        //◆ It closes admission for the five EVIDENCE callbacks only. A callback already admitted is
        //◆  untouched and still counted to its own finally, and the first-disconnect loss observation stays
        //◆  admissible afterwards (see OnDisconnected), so this is never "no callback ever runs after Done".
        //◇ Disclosed consequence: TryEndCast's context arm accepts the observed driver exit as a third
        //◇ witness, so a reservation can be ended with contextClosed false and its close faulted. Closing here
        //◇ then withholds a later context-closure or page-closure observation; it never fabricates one, and no
        //◇ duty that gates this answer is stranded, because every page was already quiet.
        private bool CloseEvidenceAdmission(out int acting)
        {
            lock (_gate)
            {
                acting = ActingLocked();
                if (acting != 0 || _opens != 0) return false;
                _evidenceCallbacksClosed = true;
                return true;
            }
        }

        private int SetupsActing()
        {
            lock (_gate) return _opens;
        }

        //◆ Retire drives every page's subscription end itself (no Unsubscribe or Close need come first):
        //◆  each pass ends a reservation that became quiet before counting what still acts.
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

        //◆ starts an SDK call and holds its task in the ledger until it completes; a synchronous throw
        //◆  becomes that task's fault.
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

        //◆ origin is the compiler-supplied name of the member that asked for this work, carried only so a
        //◆  surviving entry can be named. It is TEMPORARY instrumentation: nothing reads it to decide anything.
        private void Own(Task task, [CallerMemberName] string origin = null)
        {
            lock (_gate)
            {
                if (task.IsCompleted) return;
                _pending.Add(new KeyValuePair<Task, string>(task, origin));
            }
            task.ContinueWith(Settled, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }

        //◆ removes exactly ONE entry holding this task, the first, which is what this ledger did when it
        //◆  held tasks alone: a task owned twice therefore still settles twice, once per entry.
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

        //◆ waits for the task, the cut's lapse on the received clock or the caller's withdrawal; elapsed
        //◆  is read first after every wake.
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

        //◆ Every disconnect that reaches this handler is a loss, whenever it arrives, Retire included: a
        //◆  crash, a kill, a lost driver or one whose cause cannot be told; never "no loss" because Retire was
        //◆  acting. This provider's own close detaches the handler before closing, so its own cut never arrives
        //◆  here, and no thread or time window decides the attribution.
        //◆ That is also why this entry is NOT gated by the evidence admission Done closes: an arrival after
        //◆  that detach is from a delegate captured before it and may be genuine, so admitting it late can only
        //◆  add truth. The observation is monotone and loss-only — the first disconnect with this box's receipt
        //◆  reading, launching no evidence, effect, resource or task — and it is still counted, so a retirement
        //◆  in flight joins it.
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

        //◆ the first control-connection loss only, with this box's receipt reading (null when unread).
        private void RecordDisconnect()
        {
            ClockReading reading = _observation.ReadClock();
            lock (_gate)
            {
                _losses++;
                if (!_disconnect.Disconnected) _disconnect = new ProviderDisconnect(true, reading == null ? null : reading.Observed);
            }
        }

        //◆ The one admission the five evidence callbacks take, and the one place a late entrant is refused:
        //◆  the check and the count are the SAME critical section, so a delegate obtained before closure and
        //◆  preempted on its way here is refused when it arrives. A refusal counts nothing and publishes
        //◆  nothing, so it cannot be mistaken for an observation; it is also not recorded as a loss, because
        //◆  this entry is never the loss observation's own route.
        private bool EnterEvidenceCallback()
        {
            lock (_gate)
            {
                if (_evidenceCallbacksClosed) return false;
                _callbacks++;
                return true;
            }
        }

        //◆ the loss observation's own entry: counted exactly like an evidence callback and never refused.
        private void EnterLossObservation()
        {
            lock (_gate) _callbacks++;
        }

        private void ExitCallback()
        {
            lock (_gate) _callbacks--;
        }

        private int Losses()
        {
            lock (_gate) return _losses;
        }

        //◆ a fixed category for a provider code, never free text from the SDK or the page.
        //◇ Verified of this pinned SDK: PlaywrightException is public, TargetClosedException is internal, no
        //◇  Microsoft.Playwright.TimeoutException exists, and an elapsed operation budget arrives as the framework
        //◇  System.TimeoutException. These are the resolved types this file categorizes by; it never reads the
        //◇  SDK's message text, and no category here decides an outcome.
        private static string Describe(Exception failure)
        {
            Exception inner = Unwrap(failure);
            if (inner == null) return "unknown";
            if (inner is OperationCanceledException) return "cancelled";
            if (inner is ObjectDisposedException) return "disposed";
            //◇ The SDK reports an elapsed operation budget as the framework TimeoutException; this names that
            //◇  resolved type as a diagnostic category only and decides no status.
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

        //◆ Bounded scratch and surrogate-safe block boundaries preserve the existing Encoding.UTF8 count without
        //◆  copying the tail.
        //◇ Framework 4.7.2 exposes a char-array slice, not a string slice.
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

        //◆ the bounded text a diagnostic keeps and the UTF-8 bytes it omits.
        private static string Bounded(string text, out int omittedBytes)
        {
            omittedBytes = 0;
            if (text == null) return null;
            if (text.Length <= DiagnosticCharacters) return text;
            omittedBytes = CountOmittedUtf8(text, DiagnosticCharacters);
            return text.Substring(0, DiagnosticCharacters);
        }

        private enum Ended { Completed, Expired, Cancelled }

        //◆ Holds the SDK context and page objects for one session. Its callbacks only record (console and
        //◆  page-error and actual server-error response entries, the page's closure, each with its receipt reading) or
        //◆  enqueue into ingress; the screencast callback also submits that frame's ack, held in the ledger. None calls
        //◆  back into the Protocol.
        //◆ a call that returned unsettled (Expired or withdrawn) keeps its SDK task held; the next Execute
        //◆  or Observe on this page waits for it within its own cut and dispatches nothing while it acts (answering
        //◆  Expired or CompletionUnknown), then is re-admitted on its own cut and token before it dispatches. Close
        //◆  never waits for it: closing the context is how it is stopped. No call registers on an operation token
        //◆  beyond its own return.
        //◆ diagnostics: finite independent console/page-error and server-error windows. Console byte
        //◆  quota is stored UTF16 Kind+Message bytes; each entry's OmittedBytes remains UTF8. Polls renew neither
        //◆  quota. Idle console text is discarded; only marked HTTP windows carry into the next line. No final
        //◆  undrained idle/crash tail is claimed durable. Each call returns entries since its previous cursor.
        //◆ console and page-error entries since the operation's BeginOperationSpan, each call
        //◆  returning those received since the previous call; Collection is Observed when the page and connection
        //◆  stayed attached through the call's span, Interrupted when a loss or closure fell inside it, NotCollected
        //◆  when nothing was attached.
        //◆ closure: the page's first Close or crash (Error) event is kept with its receipt reading. It is
        //◆  left out only when it is a Close event that arrived while Mega's own Close acted and that Close then
        //◆  answered Done (the completion of Mega's own close). A crash is never left out, whenever it arrives.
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
            private const string ScreencastFrameEvent = "Page.screencastFrame";
            private const string HttpResponseKind = "mega.http.response.v1";
            private const string HttpCollectionKind = "mega.http.collection.v1";
            private bool _attached = true;
            private bool _contextClosed;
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
                StartDiagnosticWindow("establish", HttpTime());
                page.Response += OnResponse;
                page.Console += OnConsole;
                page.PageError += OnPageError;
                page.Close += OnClose;
                page.Crash += OnCrash;
                context.Close += OnContextClosed;
                _httpAttached = true;
                _operationEverAttached = true;
                _spanLosses = owner.Losses();
                _operationLosses = _spanLosses;
                //◆ page attachment occurs after establishment began.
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
                int timeout = _owner.Milliseconds(cut);
                Task call;
                switch (intent)
                {
                    case CommandIntent.Navigate:
                        call = _owner.Run(() => _page.GotoAsync(authoredTarget, new PageGotoOptions { Timeout = timeout, WaitUntil = WaitUntilState.Load }));
                        break;
                    case CommandIntent.ActivateTarget:
                    case CommandIntent.EnterText:
                    case CommandIntent.SelectOption:
                    case CommandIntent.ReplaceText:
                        //◆ The resolution is a read that costs a round trip, so this call is re-admitted on
                        //◆  its own original cut and token afterwards and its remaining budget is read again before
                        //◆  anything is dispatched. A lapse or withdrawal in that round trip dispatches nothing and is
                        //◆  never reported as the page's settled negative, and a target that is not there yet is
                        //◆  waited for inside that same cut instead of being answered as absent.
                        string resolution;
                        ProviderOperationStatus resolved = Resolved(authoredTarget, cut, cancellation, out resolution);
                        if (resolved != ProviderOperationStatus.Completed) return Outcome(resolved, false, resolution);
                        ProviderOperationStatus readmitted = Admitted(cut, cancellation);
                        if (readmitted != ProviderOperationStatus.Completed) return Outcome(readmitted, false, "not-admitted-after-resolve");
                        ProviderOperationStatus stillHeld = Lost();
                        if (stillHeld != ProviderOperationStatus.Completed) return Outcome(stillHeld, false, "lost-after-resolve");
                        timeout = _owner.Milliseconds(cut);
                        //◆ A replacement is its own bounded course of several dispatches, so it answers from
                        //◆  there rather than through the single-call settlement below.
                        if (intent == CommandIntent.ReplaceText) return Replaced(authoredTarget, value, cut, cancellation);
                        //◆ one strict dispatch through the same locator the resolution counted, so the
                        //◆  authored text means exactly one thing in this call and the act cannot quietly take a
                        //◆  first match of several.
                        if (intent == CommandIntent.ActivateTarget) call = _owner.Run(() => Target(authoredTarget).ClickAsync(new LocatorClickOptions { Timeout = timeout }));
                        else if (intent == CommandIntent.EnterText) call = _owner.Run(() => Target(authoredTarget).PressSequentiallyAsync(value ?? "", new LocatorPressSequentiallyOptions { Timeout = timeout }));
                        else call = _owner.Run(() => Target(authoredTarget).SelectOptionAsync(new[] { value ?? "" }, new LocatorSelectOptionOptions { Timeout = timeout }));
                        break;
                    case CommandIntent.ConfigureViewport:
                        int width;
                        int height;
                        if (!Viewport(value, out width, out height)) return Outcome(ProviderOperationStatus.Failed, false, "viewport:invalid");
                        call = _owner.Run(() => _page.SetViewportSizeAsync(width, height));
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

            //◆ One bounded replacement over the one locator the resolution already counted: focus it with a
            //◆  strict click, select its whole contents, delete that selection, then type the authored text as
            //◆  key events. Four dispatches, in that order, each once.
            //◆ Before every step after the first, this browser's liveness and the caller's ORIGINAL cut and token
            //◆  are read again and the remaining budget is recomputed from that same cut, so a loss, a lapse or a
            //◆  withdrawal between steps dispatches nothing further. The first step that does not complete ends
            //◆  the course as itself: nothing is retried, nothing is replayed, no later step is attempted, and no
            //◆  pause is inserted anywhere.
            //◆ Delivery is this course's own observation, not an inference from having dispatched: it is observed
            //◆  once ANY step of the course positively completed, which is exactly what a completed
            //◆  ActivateTarget already reports for the same strict click. A course whose very first step lapsed
            //◆  or was withdrawn observed nothing, and that is reported as not observed BESIDE its unsettled
            //◆  status -- never as an affirmative no-effect, which this provider is in no position to state.
            //◇ Each step is dispatched through Target(...) afresh for the same reason the single acts are: the
            //◇ locator is the pinned grammar over the authored text, and resolving once more would be a second
            //◇ count this course does not make and must not be read as pinning the DOM.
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
                    //◆ Any step of this course that positively completed is an observed delivery, which is the
                    //◆  same meaning a completed ActivateTarget already has for the identical strict click on the
                    //◆  identical locator. The click and the selection are real interactions the page can react
                    //◆  to -- a click, focus or Control+a handler may change the field itself -- so a course that
                    //◆  completed one of them and then could not go on has delivered something, and saying
                    //◆  otherwise would record an affirmative no-effect this provider never observed.
                    delivered = true;
                }
                return Outcome(ProviderOperationStatus.Completed, true, "completed");
            }

            //◆ A read observes exactly one target. Text is raw textContent; value is only the native
            //◆  INPUT/SELECT/TEXTAREA value; an attribute read is the named DOM attribute of that one element,
            //◆  distinguishing a set attribute from one that is not set there; a child-element-count read is the
            //◆  number of that element's own immediate element children as invariant decimal text, counting no text
            //◆  node and no deeper descendant. Neither null nor an unreadable getter
            //◆  becomes an empty string. A table
            //◆  is HTML TABLE or role=table, with exactly one all-header row, scoped rows/cells belonging to that
            //◆  closest table/row, equal widths and span attributes absent or exactly literal 1. Header names and
            //◆  keys are ordinal raw text. Data-row ordinals are zero-based in scoped DOM row order, header excluded.
            //◆  Only key cells are scanned across data rows; only the unique selected row's requested cells are read.
            //◆  No expected value reaches this mechanism, and an evaluation/getter failure is unknown, not absence.
            public ProviderObservation Observe(BrowserReadSelection selection, string authoredTarget, MonotonicCut cut, CancellationToken cancellation)
            {
                ProviderOperationStatus lost = Lost();
                if (lost != ProviderOperationStatus.Completed) return Observation(lost, ImmutableArray<CommandDetail>.Empty);
                bool probe = selection != null && (selection.Kind == BrowserReadKind.TextProbeFull
                    || selection.Kind == BrowserReadKind.TextProbePartial);
                if (selection == null || selection.Kind == BrowserReadKind.None || selection.Columns.IsDefault
                    || selection.Kind == BrowserReadKind.Attribute && string.IsNullOrEmpty(selection.AttributeName)
                    //◆ A probe with either side missing names no predicate, so this provider refuses it here
                    //◆  rather than evaluating an expression built from an absent operand.
                    || probe && (selection.ProbeValue == null || selection.ProbeText == null)) return Observation(ProviderOperationStatus.Failed, ImmutableArray<CommandDetail>.Empty, "read:unsupported-selection");
                ProviderOperationStatus previous = AwaitPrevious(cut, cancellation);
                if (previous != ProviderOperationStatus.Completed) return Observation(previous, ImmutableArray<CommandDetail>.Empty);
                ProviderOperationStatus admitted = Admitted(cut, cancellation);
                if (admitted != ProviderOperationStatus.Completed) return Observation(admitted, ImmutableArray<CommandDetail>.Empty);
                //◆ The two probe kinds ask the browser's own XPath 1.0 engine one fixed predicate, built here from
                //◆  a fixed template: normalize-space of @value or of the node's text, both sides folded by one
                //◆  translate over A-Z only, compared by equality (Full) or containment (Partial) over
                //◆  descendant-or-self. The engine performs the whitespace and case rules, so this box authors no
                //◆  trim, no \s class and no toLowerCase of its own, and the predicate is the same one the source
                //◆  scripts already rely on.
                //◆ Each probe side arrives as an argument VALUE and becomes an XPath string literal through one
                //◆  bounded quoting step: it is split on the apostrophe and rejoined through concat, so an
                //◆  apostrophe is quoted data and never breaks the expression. The empty tail argument keeps
                //◆  concat at its required two arguments for a side with no apostrophe at all. No authored text is
                //◆  concatenated into the evaluated JavaScript source.
                //◆ A probe therefore answers one boolean cell and only after a completed evaluation: an engine
                //◆  that is absent, refuses the expression or answers a non-boolean is unreadable, never false.
                //◆ A selector-count read is answered FIRST, from the same one evaluation's own matched set, so it
                //◆  is the only read that reaches an answer without a single element: zero matches is an observed
                //◆  "0" rather than a missing target, and several matches is that number rather than a refused
                //◆  ambiguity. It counts whatever the authored target matched, hidden elements included, and asks
                //◆  the page nothing else. A length that is not a nonnegative integer is unreadable, never zero.
                //◇ booleanType is XPathResult.BOOLEAN_TYPE, asked for by its value so the predicate is evaluated
                //◇ as a boolean rather than materialising any node set.
                const string script = @"(targets, {kind, keyColumn, rowKey, columns, attributeName, probeValue, probeText}) => {
                    const answer = (Code, Row = -1, Values = []) => ({Code, Row, Values});
                    const text = cell => { const value = cell.textContent; if (typeof value !== 'string') throw new Error('unreadable'); return value; };
                    try {
                        if (kind === 9) {
                            const matched = targets.length;
                            if (!Number.isInteger(matched) || matched < 0) return answer('query-unreadable');
                            return answer('observed', 0, [String(matched)]);
                        }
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
                //◆ Playwright passes one argument, so the selection's inputs travel as one object the script
                //◆  destructures; the read's own contract, its outcome codes and its scoping are unchanged.
                var inputs = new Dictionary<string, object>
                {
                    { "kind", (int)selection.Kind },
                    { "keyColumn", selection.KeyColumn },
                    { "rowKey", selection.RowKey },
                    { "columns", selection.Columns.ToArray() },
                    //◆ The attribute name travels as one argument value the script reads, so no authored text is
                    //◆  ever concatenated into the evaluated source.
                    { "attributeName", selection.AttributeName },
                    { "probeValue", selection.ProbeValue },
                    { "probeText", selection.ProbeText }
                };
                //◆ one atomic evaluation of this read's own locator: the same pinned grammar the acts use
                //◆  resolves the authored target, in the one round trip that then decides everything below, and
                //◆  the matched nodes arrive as the script's first argument. A target of any supported grammar is
                //◆  therefore a real target here, and absence or ambiguity stays this read's own answer rather
                //◆  than an unreadable query.
                Task<JsonElement> read = _owner.Run(() => Target(authoredTarget).EvaluateAllAsync<JsonElement>(script, inputs));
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
                //◆ An attribute this element does not set is a settled observation of that element, so it carries
                //◆  its own cell with no text: the one answer that distinguishes a not-set attribute from an
                //◆  element that is not there, which carries no cell at all.
                bool attributeAbsent = code == "attribute-absent";
                bool missing = code == "target-missing" || code == "header-missing" || code == "key-column-missing" || code == "column-missing" || code == "row-missing";
                bool refused = code == "target-duplicate" || code == "control-unsupported" || code == "table-unsupported" || code == "table-span-unsupported" || code == "header-duplicate" || code == "header-unsupported" || code == "row-shape-unsupported" || code == "row-duplicate";
                int count = selection.Kind == BrowserReadKind.TableRow ? selection.Columns.Length : 1;
                if (attributeAbsent && selection.Kind != BrowserReadKind.Attribute) return Observation(ProviderOperationStatus.CompletionUnknown, ImmutableArray<CommandDetail>.Empty, "read:unreadable-response");
                if ((observed || attributeAbsent) && (row < 0 || values.GetArrayLength() != (observed ? count : 0))) return Observation(ProviderOperationStatus.CompletionUnknown, ImmutableArray<CommandDetail>.Empty, "read:unreadable-response");
                ClockReading reading = _owner._observation.ReadClock();
                var compared = new ComparisonCell[observed ? count : attributeAbsent ? 1 : 0];
                for (int at = 0; at < compared.Length; at++)
                {
                    if (observed && values[at].ValueKind != JsonValueKind.String) return Observation(ProviderOperationStatus.CompletionUnknown, ImmutableArray<CommandDetail>.Empty, "read:unreadable-response");
                    //◆ Each probe kind names itself, and names the actual predicate: the value OR the text, not
                    //◆  the text alone, so a recorded cell cannot be read as a plain text observation.
                    string column = selection.Kind == BrowserReadKind.TableRow ? selection.Columns[at] : selection.Kind == BrowserReadKind.Visibility ? "visibility" : selection.Kind == BrowserReadKind.ControlValue ? "value" : selection.Kind == BrowserReadKind.Attribute ? selection.AttributeName : selection.Kind == BrowserReadKind.ChildElementCount ? "childElementCount" : selection.Kind == BrowserReadKind.TextProbeFull ? "selfOrChildValueOrTextFull" : selection.Kind == BrowserReadKind.TextProbePartial ? "selfOrChildValueOrTextPartial" : selection.Kind == BrowserReadKind.SelectorMatchCount ? "selectorMatchCount" : "text";
                    compared[at] = new ComparisonCell(row, column, null, observed ? Disposition.Observed : Disposition.Absent, observed ? values[at].GetString() : null, null, false);
                }
                var detail = new CommandDetail(selection.Kind == BrowserReadKind.TableRow ? selection.RowKey : authoredTarget, selection.Kind == BrowserReadKind.TableRow ? authoredTarget : null, code, observed ? Disposition.Observed : missing || attributeAbsent ? Disposition.Absent : Disposition.Unavailable, reading == null ? null : reading.Observed, ImmutableArray.Create(compared));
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
                //◆ the two refusals that are not this session's capture failing: another ask already holds or is
                //◆  taking the reservation, so nothing was lost; and a retired provider, whose stream is already
                //◆  sealed, so its own retirement answer is the terminal evidence and a later report would be a
                //◆  late enqueue. Every other unconfirmed ask attempts one report, reservation taken or not.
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
                        _bounds = bounds;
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

            //◆ the reserved subscription's registration; the subscribing flag is raised under the gate
            //◆  before the ingress reservation, so Retire never counts this page quiet while it is being reserved. A
            //◆  stop before publication attaches nothing and detaches unless retirement owns context closure.
            //◆  A stop after publication but before start submission withholds the start; a stop
            //◆  requested while the start is being submitted is sent after it (by this call), so no start follows a
            //◆  stop. Each later submission is re-admitted on the call's cut and token.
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

            //◆ Open began before this page existed. Return the actual received prefix without sealing
            //◆  its establishment window; late attachment is partial, never a certificate about later SDK work.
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
                bool closedContext;
                lock (_owner._gate) closedContext = _contextClosed;
                bool done = ended == Ended.Completed && cast == Ended.Completed && running == 0 && close != null && (close.Status == TaskStatus.RanToCompletion || closedContext);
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

            //◆ closes cast admission and requests context closure once, without waiting.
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

            //◆ the context close this page requested, or null when none was requested.
            internal Task Closing()
            {
                lock (_owner._gate) return _close;
            }

            //◆ Called under the owner's gate: this page's own retirement standing as separate facts — the
            //◆  cast's held-callback count, the stop and detach calls' actual task status, the reservation's two
            //◆  bits, whether cast admission is closed, whether an end is in flight, which ending course this
            //◆  page took, whether the context's own closure was observed, this page's requested close task, and
            //◆  any earlier unsettled call of this page.
            //◆ Diagnostic only: every one of these is a snapshot, none is a join, and no caller may read a
            //◆  task status or a flag here as an outcome. It decides nothing and changes nothing.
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

            //◆ under the owner's gate: this page's screencast work still acting (a held callback, an
            //◆  unfinished stop or detach, or a reservation not yet ended).
            internal int ActingLocked()
            {
                int acting = _castCallbacks;
                if (_castStop != null && !_castStop.IsCompleted) acting++;
                if (_castDetach != null && !_castDetach.IsCompleted) acting++;
                if (_reserved && !_ended) acting++;
                if (_subscribing) acting++;
                return acting;
            }

            //◆ requests the screencast's end once: while Subscribing is submitting the start, that call
            //◆  sends the stop after it; otherwise this call does.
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

            //◆ ends the reservation after callbacks join and either stop/detach settle, context closure is
            //◆  observed in provider retirement, or that retirement latched the exact registered driver's own
            //◆  exit — which retires a witness that exit made unobtainable, never a join. The reservation stays
            //◆  owed until ingress accepts the end.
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

            //◆ non-blocking: ends the reservation once quiet (exactly once); true when none is open.
            //◆ The context branch takes a third terminal evidence: this provider's own latched exit of the
            //◆  exact registered driver. Its role is NOT to assert quiet — the four conjuncts below are the
            //◆  whole safety argument and none of them moves. It retires an unobtainable requirement: once that
            //◆  driver is gone, the context closure this branch demands can only be reported over its own dead
            //◆  connection and the requested close can only fault, so the gate is unsatisfiable rather than
            //◆  slow, and a reservation would stay owed forever with nothing left that could ever end it.
            //◆ No claim is made that no callback can arrive after that exit: a captured handler may still
            //◆  enter this process. It cannot enqueue, because EndCast detaches synchronously, OnCastFrame reads
            //◆  the closed admission under this gate before any delivery, and every entrant is counted here
            //◆  until its own finally. Done still needs Acting() == 0, which counts this ledger and these
            //◆  callbacks independently of any relayed answer, so a relayed fact can end a reservation but can
            //◆  never stand in for a join.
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

            //◆ one pinned grammar for every top-level target: the SDK's own locator over the authored text,
            //◆  unchanged. The resolution, all three acts and the read use this one route, so a target cannot
            //◆  mean one thing to a count and another to the effect or the read it decides.
            private ILocator Target(string authoredTarget)
            {
                return _page.Locator(authoredTarget, null);
            }

            //◆ the one resolution before one act, for an acting intent only. It counts this call's own
            //◆  locator and looks again while that count is zero, inside the caller's own cut: a node that is not
            //◆  there yet is not a negative about the page. Two or more nodes, observed while that cut is still
            //◆  open, are the one settled negative this resolution establishes itself (Failed, target-duplicate):
            //◆  the act is ambiguous, so nothing is dispatched and no first match is taken. Exactly one allows
            //◆  the single strict act that follows.
            //◆ Cut precedence is absolute and is read before any count is interpreted: once this call's own
            //◆  cut has ended, the answer is Expired (a withdrawal, CompletionUnknown) with nothing dispatched,
            //◆  however many zeroes were observed inside it. A lapsed budget is never laundered into the page's
            //◆  settled negative; the code then names only what was last observed. Any failure of the count
            //◆  itself stays unknown, and SDK message text is never inspected, so a generic provider exception
            //◆  never becomes a claim about the selector.
            //◇ A thrown failure cannot carry a negative: an elapsed budget arrives as the framework's
            //◇  TimeoutException, and that an act timed out proves neither that no element matched nor that
            //◇  nothing was dispatched. This count is therefore the only truthful source of Failed for an acting
            //◇  intent, and it pins nothing: the DOM may change between it and the act, which is exactly why the
            //◇  act is strict and is dispatched once, never re-resolved or replayed.
            private ProviderOperationStatus Resolved(string authoredTarget, MonotonicCut cut, CancellationToken cancellation, out string code)
            {
                code = "target-unresolved";
                while (true)
                {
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

            //◆ Completed when no earlier unsettled call of this page still acts; otherwise this call's own
            //◆  lapse (Expired) or withdrawal (CompletionUnknown), with nothing dispatched.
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

            //◆ a screencast frame message is never dropped without a trace. A message this callback cannot
            //◆  turn into an event (an unreadable message, a clock reading that throws, an ack that cannot
            //◆  be submitted) is reported through ingress as a provider Degradation of one known lost frame with
            //◆  unknown source and receipt (stage "frame-unprocessed"). If the ingress call itself throws, the frame's
            //◆  fate there is unknown (it may have been admitted), so the report carries no count (stage
            //◆  "enqueue-failed", KnownCount 0, CountComplete false, one unknown-count report). Neither report reads
            //◆  the clock again, because the clock may be what failed. A message arriving after the cast closed is
            //◆  trailing, not a loss. Residuals: a report that ingress itself throws on cannot be delivered by any
            //◆  course this callback has; and a message too malformed to carry its sessionId cannot be acknowledged, so
            //◆  Chrome sends no further frames for it. The callback never throws into the SDK's receive loop.
            //◆ The per-message cost that remains here is the SDK's own message handling, this one property
            //◆  read, the base64 text copy and the acknowledgement; a sample whose text cannot be decoded is not a
            //◆  provider report but ingress's own refused sample, because only selection decodes.
            //◇ Playwright subscribes per CDP event name, so the event's own name replaces the message
            //◇  filter, and the acknowledgement has no fire-and-forget overload: its task is held in the ledger.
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

            //◆ a frame's represented point is its local receipt reading; the browser's own timestamp is
            //◆  the image's production UTC only, never a tick in this clock domain.
            //◆ The event carries the message's own base64 text, copied out of the message here: nothing of
            //◆  the provider message outlives this callback, and this callback neither decodes that text nor reads the
            //◆  image's pixel size, which the delivery activity does for the frame its cadence selects.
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

            //◆ an ask this call did not confirm, whether or not it reached the reservation: the cast never
            //◆  started, so capture for this session is unestablished and this one attempted report is the only
            //◆  trace of it. Count, extent and receipt stay unknown - a failed start proves no lost frame and no
            //◆  missing interval - and the caller's answer is returned unchanged.
            //◆ One attempt, best effort, never throwing: the ingress decides admission by its own order and
            //◆  this answer is deliberately not read, so a sealed or never-bound queue leaves the inability
            //◆  undisclosed rather than retried or written elsewhere. A Done answer attempts nothing.
            private ScreencastOutcome Unconfirmed(SessionRef session, ScreencastOutcome outcome)
            {
                if (outcome.Status == ProviderStatus.Done || session == null) return outcome;
                try
                {
                    //◆ the typed reason carries what the stage text cannot: a summary omits provider stage
                    //◆  text and counts only its bytes, so StartUnconfirmed beside Provider is the only way a
                    //◆  reader of that summary can still tell an unestablished attachment from a counted
                    //◆  provider loss. Count, extent and receipt stay unknown either way.
                    var loss = new FrameLoss(FrameLossStage.Provider, FrameLossGroup.Ordinary, FrameLossReason.Provider | FrameLossReason.StartUnconfirmed, 0, false, 1, 1, 0, false, null, null, null, null, 0);
                    _owner._ingress.Enqueue(new FrameEvent(FrameEventKind.Degradation, session.ExecutionId, session, null, null, "subscribe-unconfirmed", loss));
                }
                catch (Exception)
                {
                }
                return outcome;
            }

            //◆ best effort, never throwing: reports a frame message that could not be completed as a
            //◆  provider Degradation (see OnCastMessage). With no session there is nothing to name, so nothing is
            //◆  reported.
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

            //◆ a frame received when no clock reading could be taken: a provider loss of one known frame
            //◆  with unknown source and receipt, never a frame with an invented time.
            private static FrameEvent Unstamped(SessionRef session)
            {
                var loss = new FrameLoss(FrameLossStage.Provider, FrameLossGroup.Ordinary, FrameLossReason.Provider, 1, true, 1, 0, 0, false, null, null, null, null, 0);
                return new FrameEvent(FrameEventKind.Degradation, session.ExecutionId, session, null, null, "receipt-unread", loss);
            }

            //◆ actual SDK response metadata only; no body, headers or asynchronous callback work.
            //◆  A callback crossing a snapshot is admitted to the subsequent window; the earlier cut discloses it.
            //◆ requestId stays in the persisted shape and is written as an explicit null: Playwright
            //◆  publishes no request identity, and no correlation key is invented in its place. The field, its
            //◆  omitted-byte companion and the message version are unchanged for the readers of that form.
            private void OnResponse(object sender, IResponse args)
            {
                lock (_owner._gate) { if (!_owner.EnterEvidenceCallback()) return; _httpCallbacks++; }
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

            //◆ the owner gate serializes admission/cursors. Both finite quotas last for this whole
            //◆  logical window, including every poll; begin/end marker space is reserved before any response.
            private void StartDiagnosticWindow(string association, ObservationTime observed)
            {
                if (_windowOrdinal == long.MaxValue) _identityExact = false;
                else _windowOrdinal++;
                _association = association;
                _windowAttachedAtStart = _httpAttached && _attached && !_owner._disconnect.Disconnected;
                _diagnosticWindow.Reset();
                _entries.Add(new DiagnosticEntry(HttpCollectionKind, CollectionMessage(false, "attached", observed), 0, observed));
            }

            //◆ The HTTP window's own seal only. Console omission is no longer reported here: console and
            //◆  page-error observations and their drop accounting left this page's operation entries for the
            //◆  provider's session-scoped retention, and ReadSessionDiagnostics discloses them once, there. Writing
            //◆  them in both places would duplicate one omission into two routes with two different owners.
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
                            writer.WriteBoolean("interrupted", !_windowAttachedAtStart || !_attached || _owner._disconnect.Disconnected || _owner._losses != _operationLosses || _httpCallbacks != 0);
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

            //◇ Playwright reports the console kind as text rather than an enum, so the existing lowercase
            //◇  invariant Kind spelling is preserved by lowering that text instead of an enum name.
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

            //◆ An asynchronous observation of the browser, kept in the provider's own session-scoped
            //◆  retention and never in this page's operation entries: it may arrive while no operation acts, across
            //◆  two of them, or after the last, so no operation answer can own it truthfully. The sequence and the
            //◆  admission are taken under the provider's one gate, so two pages cannot share a number, and the
            //◆  session recorded is this page's own established session.
            //◇ Its budget is the provider's console window rather than this page's, because this page's window
            //◇  is renewed at every operation boundary and renewing an unacknowledged event's budget would drop it.
            private void Record(string kind, string text)
            {
                lock (_owner._gate) { if (!_owner.EnterEvidenceCallback()) return; _consoleCallbacks++; _owner._consoleActing++; _owner._consoleEverAttached = true; }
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

            //◆ the closure of the exact browser context this page owns, recorded only. A page closing is
            //◆  not this fact: Playwright closes a page on its own crash while its context stays open, so Close
            //◆  answers Done from this observation and never from the page's own closed state.
            //◇ IBrowserContext publishes no closed state to poll, so its one closure event is the observation,
            //◇  and it is counted like every other SDK callback so retirement joins it.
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

            //◆ a crash marks the closure as never Mega's own, even when a Close event came first.
            private void Closed(bool crash)
            {
                if (!_owner.EnterEvidenceCallback()) return;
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

            //◆ Never Failed from a thrown SDK failure: Playwright publishes one exception type only, so a
            //◆  settled negative cannot be told from a call whose input may already have been dispatched. A loss or
            //◆  closure answers first, a lapsed cut answers Expired, and every remaining failure is
            //◆  CompletionUnknown. The settled negative an acting intent can still report comes from Resolved,
            //◆  which is this provider's own observation before anything is dispatched.
            //◆ Expired comes from the received clock against this call's own original cut, never from a
            //◆  thrown timeout. A framework System.TimeoutException proves only that the SDK's own timer elapsed:
            //◆  it establishes neither that the effect never started nor that the target was absent, so while this
            //◆  cut is still open it stays CompletionUnknown. No exception text is ever read.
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

            //◆ the entries received since the previous call of this span, and the collection fact over it;
            //◆  the next call's span starts here.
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
