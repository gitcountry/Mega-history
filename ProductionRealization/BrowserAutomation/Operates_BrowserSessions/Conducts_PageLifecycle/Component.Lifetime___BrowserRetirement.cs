//◆ Owns browser retirement through the final profile attempt and actual join.
//◆ Best-known arts: single resource owner; cooperative shutdown.
//◇ Minimal sufficiency: one retirement course; no external browser supervisor.
using System;
using System.Collections.Immutable;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Construction is inert. Setup context is retained before effects; the first request closes
    //◆  admission and starts one activity, independently of caller cuts/tokens. Root retirement covers admitted
    //◆  duties even when no public request succeeded. No memory gate spans a collaborator call. The activity's
    //◆  own finite attempts keep driving all five physical joins; then profile removal executes on that activity.
    //◆  A stuck call keeps the activity owed and the host alive. A finished refusal is passive disclosed residue.
    //◆  Retired requires actual activity Join, not a completion flag. Disk work never enters SDK callback counts.
    internal sealed class BrowserRetirement : IBrowserCleanup, IBrowserRetirement
    {
        private static readonly TimeSpan AttemptBudget = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(100);
        private static readonly TimeSpan JoinWake = TimeSpan.FromMilliseconds(20);
        private readonly IOwnedProcessControl _processes;
        private readonly IChromeProvider _chrome;
        private readonly IOutstandingOperations _operations;
        private readonly PageTable _pages;
        private readonly BoundaryLosses _losses;
        private readonly IHostObservation _observation;
        private readonly TimeProvider _time;
        private readonly object _gate = new object();
        private ExecutionBinding _binding;
        private OwnedScope _scope;
        private bool _closed;
        private bool _requested;
        private bool _starting;
        private bool _clockAttempted;
        private bool _clockReading;
        private BrowserRetireAnswer _terminal;
        private BrowserRetirementObservation _currentPrerequisite;
        private BrowserRetirementFaultObservation _lastFault;
        private Thread _activity;
        private CancellationTokenSource _pause;
        private ImmutableArray<ProcessRef> _owned;
        private int _outstanding;
        private long _attemptsStarted;
        private long _attemptsFinished;
        private long _wakes;

        internal BrowserRetirement(IOwnedProcessControl processes, IChromeProvider chrome, IOutstandingOperations operations,
            PageTable pages, BoundaryLosses losses, IHostObservation observation, TimeProvider time)
        {
            _processes = processes; _chrome = chrome; _operations = operations; _pages = pages;
            _losses = losses; _observation = observation; _time = time;
        }

        public bool Admit(ExecutionBinding binding, OwnedScope scope)
        {
            lock (_gate)
            {
                if (_closed || !Matches(binding, scope)) return false;
                if (_binding == null) { _binding = binding; _scope = scope; }
                return true;
            }
        }

        public long Request(ExecutionBinding binding, OwnedScope scope)
        {
            long ticket;
            bool readClock;
            lock (_gate)
            {
                if (!Matches(binding, scope)) throw new ArgumentException("retirement context differs from admitted setup");
                if (_binding == null) { _binding = binding; _scope = scope; }
                _closed = true;
                _requested = true;
                readClock = !_clockAttempted;
                if (readClock) { _clockAttempted = true; _clockReading = true; }
                _wakes++;
                ticket = _terminal != null ? _attemptsFinished : Math.Max(_attemptsStarted, _attemptsFinished + 1);
            }
            _losses.BeginRetirement();
            _pages.CloseAdmission();
            if (readClock)
            {
                try
                {
                    ClockReading began = null;
                    try { began = _observation.ReadClock(); }
                    catch (Exception fault) { ObserveFault(BrowserRetirementFaultStep.ClockRead, fault, false); }
                    _losses.ObserveRetirementBeforeStops(began == null ? null : began.Observed);
                }
                finally { lock (_gate) _clockReading = false; }
            }
            _losses.BeginRetirementStops();
            RequestStops(binding);
            int outstanding;
            try
            {
                _operations.Retire(binding, new MonotonicCut(_time.GetTimestamp(), TimeSpan.Zero), CancellationToken.None, out outstanding);
                lock (_gate) if (_terminal == null) _outstanding = outstanding;
            }
            catch (Exception fault) { ObserveFault(BrowserRetirementFaultStep.OperationsRetirement, fault, true); }
            //◆ A failed activity start cannot omit the subsequent original-cut B1 request.
            try { Start(); }
            catch (Exception) { }
            WakePause();
            return ticket;
        }

        public BrowserRetireAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            ExecutionBinding binding;
            OwnedScope scope;
            lock (_gate)
            {
                _closed = true;
                binding = _binding;
                scope = _scope;
                if (binding == null)
                    return new BrowserRetireAnswer(BrowserRetireStatus.Retired, ImmutableArray<ProcessRef>.Empty, 0, 0, ImmutableArray<BrowserProfileCleanup>.Empty,
                        new BrowserRetirementObservation(BrowserRetirementPrerequisite.None), _lastFault);
            }
            long ticket = Request(binding, scope);
            return Await(ticket, cut, cancellation);
        }

        public BrowserRetireAnswer Await(long ticket, MonotonicCut cut, CancellationToken cancellation)
        {
            OwnedScope scope;
            lock (_gate) scope = _scope;
            //◆ Preserve the public caller's original B1 request exactly. Independent activity attempts
            //◆  use their own cuts; they never rewrite this call or treat its Expired/Cancelled as retirement proof.
            try
            {
                RetireOwnedResult owned = _processes.Retire(new RetireOwnedRequest(scope, cut), cancellation);
                if (owned != null) { lock (_gate) if (_terminal == null) _owned = owned.StillOwned; }
            }
            catch (Exception fault) { ObserveFault(BrowserRetirementFaultStep.OwnedProcessRetirement, fault, true); }
            try { Start(); }
            catch (Exception) { }
            while (true)
            {
                Thread activity;
                bool finished, starting;
                long attempts;
                lock (_gate) { activity = _activity; finished = _terminal != null; starting = _starting; attempts = _attemptsFinished; }
                if (finished && !starting && (activity == null || activity.Join(TimeSpan.Zero)))
                    return Answer(BrowserRetireStatus.Retired);
                CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                if (end != CutEnd.None) return Answer(end == CutEnd.Expired ? BrowserRetireStatus.Expired : BrowserRetireStatus.Cancelled);
                if (!finished && attempts >= ticket) return Answer(BrowserRetireStatus.Owed);
                if (activity == null || starting) return Answer(BrowserRetireStatus.Owed);
                TimeSpan remaining = cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp));
                activity.Join(remaining < JoinWake ? remaining : JoinWake);
            }
        }

        private BrowserRetireAnswer Answer(BrowserRetireStatus status)
        {
            BrowserRetireAnswer terminal;
            lock (_gate) terminal = _terminal;
            if (terminal != null)
            {
                lock (_gate) return new BrowserRetireAnswer(status, terminal.StillOwned, 0, 0, terminal.Profiles,
                    new BrowserRetirementObservation(status == BrowserRetireStatus.Retired ? BrowserRetirementPrerequisite.None : BrowserRetirementPrerequisite.ActivityJoin), _lastFault);
            }
            ImmutableArray<BrowserProfileCleanup> profiles = _chrome.ReadProfiles();
            int uses = _pages.UsesActing();
            lock (_gate) return new BrowserRetireAnswer(status, _owned, uses, _outstanding, profiles, _currentPrerequisite, _lastFault);
        }

        private void Start()
        {
            Thread previous;
            lock (_gate)
            {
                if (!_requested || _terminal != null || _starting || (_activity != null && _activity.IsAlive)) return;
                _starting = true;
                previous = _activity;
            }
            BrowserRetirementFaultStep step = BrowserRetirementFaultStep.PreviousActivityJoin;
            try
            {
                //◆ An exceptional prior activity stays retained through Join before replacement.
                if (previous != null) previous.Join();
                step = BrowserRetirementFaultStep.ActivityStart;
                var activity = new Thread(Run) { IsBackground = true, Name = "Mega browser retirement" };
                lock (_gate) _activity = activity;
                activity.Start();
            }
            catch (Exception fault)
            {
                lock (_gate) { _activity = previous; _starting = false; }
                ObserveFault(step, fault, true);
                throw;
            }
            lock (_gate) _starting = false;
        }

        private void Run()
        {
            while (true)
            {
                long seen;
                lock (_gate) { _attemptsStarted++; seen = _wakes; }
                bool ready = false;
                try { ready = Pass(); }
                catch (Exception fault) { ObserveFault(BrowserRetirementFaultStep.ActivityPass, fault, true); }
                if (ready)
                {
                    ImmutableArray<BrowserProfileCleanup> profiles;
                    try { profiles = _chrome.RemoveOwnedProfiles(); }
                    catch (Exception fault)
                    {
                        ObserveFault(BrowserRetirementFaultStep.ProfileRemoval, fault, true);
                        profiles = default(ImmutableArray<BrowserProfileCleanup>);
                    }
                    bool settled = !profiles.IsDefault;
                    if (settled)
                        foreach (BrowserProfileCleanup profile in profiles)
                            if (profile == null || profile.Status == BrowserProfileCleanupStatus.Pending) settled = false;
                    if (settled)
                    {
                        lock (_gate)
                        {
                            //◆ Pass established present-empty ownership and zero uses/operations.
                            //◆  Publish that terminal tuple once; an earlier caller snapshot cannot replace it.
                            _terminal = new BrowserRetireAnswer(BrowserRetireStatus.Retired,
                                ImmutableArray<ProcessRef>.Empty, 0, 0, profiles,
                                new BrowserRetirementObservation(BrowserRetirementPrerequisite.None), _lastFault);
                            _currentPrerequisite = new BrowserRetirementObservation(BrowserRetirementPrerequisite.ActivityJoin);
                            _attemptsFinished++;
                        }
                        return;
                    }
                }
                lock (_gate) _attemptsFinished++;
                Pause(seen);
            }
        }

        private bool Pass()
        {
            ExecutionBinding binding;
            OwnedScope scope;
            lock (_gate) { binding = _binding; scope = _scope; _currentPrerequisite = null; }
            RequestStops(binding);
            var cut = new MonotonicCut(_time.GetTimestamp(), AttemptBudget);
            RetireOwnedResult owned = null;
            ProviderCloseOutcome provider = null;
            BrowserRetireStatus operations = BrowserRetireStatus.Owed;
            int outstanding = 1;
            try { owned = _processes.Retire(new RetireOwnedRequest(scope, cut), CancellationToken.None); }
            catch (Exception fault) { ObserveFault(BrowserRetirementFaultStep.OwnedProcessRetirement, fault, true); }
            //◆ relays the owned-process answer and its exact scope into the provider's retirement (see
            //◆  DriverEnded for why this order matters). The provider decides for itself whether it bears on its
            //◆  driver; the Provider prerequisite below is unchanged and still requires its whole SDK join.
            //◇ Retiring this scope after the provider instead would leave the scope's owned cleanup waiting on
            //◇  a provider pass that is still pending, which is the obstruction the relay avoids.
            try { provider = _chrome.Retire(scope, owned, cut, CancellationToken.None); }
            catch (Exception fault) { ObserveFault(BrowserRetirementFaultStep.ProviderRetirement, fault, true); }
            try { operations = _operations.Retire(binding, cut, CancellationToken.None, out outstanding); }
            catch (Exception fault) { ObserveFault(BrowserRetirementFaultStep.OperationsRetirement, fault, true); }
            ClosePages(cut);
            BrowserLaunchContainment containment;
            try { containment = _chrome.ReadBrowserLaunchContainment(); }
            catch (Exception fault)
            {
                ObserveFault(BrowserRetirementFaultStep.MembershipRead, fault, true);
                return false;
            }
            int uses = _pages.UsesActing();
            bool clockQuiet;
            lock (_gate)
            {
                clockQuiet = !_clockReading;
                if (_terminal == null)
                {
                    _owned = owned == null ? default(ImmutableArray<ProcessRef>) : owned.StillOwned;
                    _outstanding = outstanding;
                }
            }
            //◆ Every prerequisite is required together; none of them alone is the whole browser's end.
            //◆  The Provider prerequisite carries the whole SDK-driver duty: ProviderCloseOutcome.Done requires that
            //◆  provider's setup, SDK operations, callbacks, disposal and the exact registered driver's observed exit
            //◆  by either of IChromeProvider.Retire's two evidence routes, neither of which excuses any other part of
            //◆  this prerequisite — so a missing, unauthenticated or unjoined driver stops here and is never green.
            //◆  The browser-launch containment prerequisite carries the launched Chrome tree only, and for the
            //◆  current provider it answers None or Contained, so a reader must look at Provider, not at it, for the
            //◆  driver.
            BrowserRetirementPrerequisite first = provider == null || provider.Status != ProviderStatus.Done || provider.CallbacksStillRunning != 0 ? BrowserRetirementPrerequisite.Provider
                : owned == null || owned.Status != RetireOwnedStatus.Retired || owned.StillOwned.IsDefault || owned.StillOwned.Length != 0 ? BrowserRetirementPrerequisite.OwnedProcesses
                : operations != BrowserRetireStatus.Retired ? BrowserRetirementPrerequisite.OutstandingOperations
                : uses != 0 ? BrowserRetirementPrerequisite.PageUses
                : !clockQuiet ? BrowserRetirementPrerequisite.RetirementClock
                : containment != BrowserLaunchContainment.None && containment != BrowserLaunchContainment.Contained ? BrowserRetirementPrerequisite.Membership
                : BrowserRetirementPrerequisite.Profiles;
            lock (_gate) _currentPrerequisite = new BrowserRetirementObservation(first);
            return first == BrowserRetirementPrerequisite.Profiles;
        }

        private void RequestStops(ExecutionBinding binding)
        {
            try { _operations.RequestStop(binding); }
            catch (Exception fault) { ObserveFault(BrowserRetirementFaultStep.StopOperations, fault, true); }
            var request = new MonotonicCut(_time.GetTimestamp(), TimeSpan.Zero);
            ClosePages(request);
            //◆ the stop fan-out runs before any scope retirement, so there is no owned-process answer to
            //◆  relay and none is invented: this pass asks for stops only, on a zero cut, and the driver's exit
            //◆  stays unestablished here.
            try { _chrome.Retire(null, null, request, CancellationToken.None); }
            catch (Exception fault) { ObserveFault(BrowserRetirementFaultStep.ProviderRetirement, fault, true); }
        }

        private void ClosePages(MonotonicCut cut)
        {
            int pass = _pages.BeginClosePass();
            SessionRef session;
            IProviderPage page;
            while (_pages.TryTakePageToClose(pass, out session, out page))
            {
                bool joined = false;
                try { page.Unsubscribe(cut, CancellationToken.None); }
                catch (Exception fault) { ObserveFault(BrowserRetirementFaultStep.PageUnsubscribe, fault, true); }
                try
                {
                    ProviderCloseOutcome closed = page.Close(cut, CancellationToken.None);
                    joined = closed != null && closed.Status == ProviderStatus.Done && closed.CallbacksStillRunning == 0;
                }
                catch (Exception fault) { ObserveFault(BrowserRetirementFaultStep.PageClose, fault, true); }
                finally { _pages.PageCloseReturned(session, joined); }
            }
        }

        private void Pause(long seen)
        {
            using (var pause = new CancellationTokenSource())
            {
                lock (_gate)
                {
                    if (_wakes != seen) return;
                    _pause = pause;
                }
                try { _time.Delay(Poll, pause.Token).Wait(); }
                catch (AggregateException fault)
                {
                    if (!pause.IsCancellationRequested) ObserveFault(BrowserRetirementFaultStep.ActivityPause, fault, true);
                }
                finally { lock (_gate) _pause = null; }
            }
        }

        private void WakePause()
        {
            CancellationTokenSource pause;
            lock (_gate) pause = _pause;
            if (pause == null) return;
            try { pause.Cancel(); }
            catch (ObjectDisposedException) { }
        }

        //◆ one last recorded catch, separate from the current pass. No release decision follows from
        //◆  it. Observe once outside the memory gate; a failed read leaves time unknown and the original kind intact.
        private void ObserveFault(BrowserRetirementFaultStep step, Exception fault, bool readClock)
        {
            BrowserRetirementFaultCategory category = fault is ArgumentException ? BrowserRetirementFaultCategory.Argument
                : fault is InvalidOperationException ? BrowserRetirementFaultCategory.InvalidOperation
                : fault is OperationCanceledException ? BrowserRetirementFaultCategory.Cancellation : BrowserRetirementFaultCategory.Unexpected;
            ObservationTime observed = null;
            if (readClock)
            {
                try
                {
                    ClockReading reading = _observation.ReadClock();
                    if (reading != null) observed = reading.Observed;
                }
                catch (Exception) { }
            }
            var observation = new BrowserRetirementFaultObservation(step, category, observed);
            lock (_gate) _lastFault = observation;
        }

        private bool Matches(ExecutionBinding binding, OwnedScope scope)
        {
            return _binding == null || (binding != null && scope != null &&
                string.Equals(_binding.Root.Identity, binding.Root.Identity, StringComparison.Ordinal) &&
                string.Equals(_binding.ExecutionId, binding.ExecutionId, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(_binding.ActivationId, binding.ActivationId, StringComparison.Ordinal) &&
                string.Equals(_scope.ScopeId, scope.ScopeId, StringComparison.Ordinal) && _scope.Kind == scope.Kind);
        }
    }
}
