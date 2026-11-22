//◆ Scope: Own browser retirement through profile cleanup and actual join.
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
    //◆ Invariant:    Retain setup context before effects. The first request closes admission and starts one independent
    //◆               bounded activity. Root retirement covers every admitted duty. Hold no memory gate across
    //◆               collaborators. Profile cleanup stays on the activity, and a stuck call keeps it and the host owed.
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
        private readonly IResponseProfiles _responseFiles;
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
        //◆ Invariant:    Latched once under the gate by a pass that saw every release prerequisite; never cleared.
        private bool _releaseEligible;
        private bool _ownedStopHanded;
        private int _outstanding;
        private long _attemptsStarted;
        private long _attemptsFinished;
        private long _wakes;

        internal BrowserRetirement(IOwnedProcessControl processes, IChromeProvider chrome, IOutstandingOperations operations,
            PageTable pages, BoundaryLosses losses, IHostObservation observation, TimeProvider time,
            IResponseProfiles responseFiles = null)
        {
            _processes = processes; _chrome = chrome; _operations = operations; _pages = pages;
            _losses = losses; _observation = observation; _time = time;
            _responseFiles = responseFiles;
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
            //◆ Invariant:    A failed activity start cannot omit the original-cut B1 request.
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
            return Await(ticket, cut, cancellation, false);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Check an actual join before lapse, and both before the latch.
        //◇   Because:    An already joined retirement is Retired even for a lapsed caller, and a late or withdrawn
        //◇               ending caller gains nothing from the latch.
        public BrowserRetireAnswer Await(long ticket, MonotonicCut cut, CancellationToken cancellation, bool releaseEligibilityEndsWait)
        {
            OwnedScope scope;
            bool latched;
            lock (_gate) { scope = _scope; latched = _releaseEligible; }
            if (!releaseEligibilityEndsWait || !latched)
            {
                //◆ Invariant:    Activity cuts cannot replace the public caller’s exact B1 cut or token.
                JoinOwnPagesBeforeOwnedProcesses(cut, cancellation);
                try
                {
                    RetireOwnedResult owned = RequestOwnedRetirement(new RetireOwnedRequest(scope, cut, releaseEligibilityEndsWait), cancellation);
                    if (owned != null) { lock (_gate) if (_terminal == null) _owned = owned.StillOwned; }
                }
                catch (Exception fault) { ObserveFault(BrowserRetirementFaultStep.OwnedProcessRetirement, fault, true); }
                try { Start(); }
                catch (Exception) { }
            }
            while (true)
            {
                Thread activity;
                bool finished, starting, eligible;
                long attempts;
                lock (_gate) { activity = _activity; finished = _terminal != null; starting = _starting; attempts = _attemptsFinished; eligible = _releaseEligible; }
                if (finished && !starting && (activity == null || activity.Join(TimeSpan.Zero)))
                    return Answer(BrowserRetireStatus.Retired);
                CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                if (end != CutEnd.None) return Answer(end == CutEnd.Expired ? BrowserRetireStatus.Expired : BrowserRetireStatus.Cancelled);
                if (releaseEligibilityEndsWait && eligible) return Answer(BrowserRetireStatus.Owed);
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
                    new BrowserRetirementObservation(status == BrowserRetireStatus.Retired ? BrowserRetirementPrerequisite.None : BrowserRetirementPrerequisite.ActivityJoin), _lastFault,
                    status == BrowserRetireStatus.Owed && _releaseEligible);
            }
            ImmutableArray<BrowserProfileCleanup> profiles = _chrome.ReadProfiles();
            int uses = _pages.UsesActing();
            lock (_gate) return new BrowserRetireAnswer(status, _owned, uses, _outstanding, profiles, _currentPrerequisite, _lastFault,
                status == BrowserRetireStatus.Owed && _releaseEligible);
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
                //◆ Invariant:    Join a prior faulted activity before replacing it.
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
                            //◆ Invariant:    Publish the established terminal tuple once; stale caller snapshots cannot
                            //◆               replace it.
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
            bool latched;
            lock (_gate) { binding = _binding; scope = _scope; _currentPrerequisite = null; latched = _releaseEligible; }
            RequestStops(binding);
            var cut = new MonotonicCut(_time.GetTimestamp(), AttemptBudget);
            RetireOwnedResult owned = null;
            ProviderCloseOutcome provider = null;
            BrowserRetireStatus operations = BrowserRetireStatus.Owed;
            int outstanding = 1;
            JoinOwnPagesBeforeOwnedProcesses(cut, CancellationToken.None);
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Let B1 end this pass's wait at an accepted stop only until release eligibility latches.
            //◇   Because:    The latch needs the provider's driver witness without Chrome's exit. After it, the
            //◇               full arm waits as before.
            try { owned = RequestOwnedRetirement(new RetireOwnedRequest(scope, cut, !latched), CancellationToken.None); }
            catch (Exception fault) { ObserveFault(BrowserRetirementFaultStep.OwnedProcessRetirement, fault, true); }
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Relay exact B1 retirement before the provider checks driver exit.
            //◇   Because:    B1 may already hold the only pin. Provider retirement still owns its MEGA joins and the
            //◇               SDK postmortem boundary.
            try { provider = _chrome.Retire(scope, owned, cut, CancellationToken.None); }
            catch (Exception fault) { ObserveFault(BrowserRetirementFaultStep.ProviderRetirement, fault, true); }
            try { operations = _operations.Retire(binding, cut, CancellationToken.None, out outstanding); }
            catch (Exception fault) { ObserveFault(BrowserRetirementFaultStep.OperationsRetirement, fault, true); }
            BrowserLaunchContainment containment;
            try { containment = _chrome.ReadBrowserLaunchContainment(); }
            catch (Exception fault)
            {
                ObserveFault(BrowserRetirementFaultStep.MembershipRead, fault, true);
                return false;
            }
            int uses = _pages.UsesActing();
            bool responseFilesQuiet = _responseFiles == null || _responseFiles.Retire(cut, CancellationToken.None);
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
            //◆ Invariant:    Require all retirement prerequisites together. Provider retirement covers the exact SDK
            //◆               driver and its own duties. Browser launch containment separately covers the Chrome tree.
            BrowserRetirementPrerequisite first = provider == null || provider.Status != ProviderStatus.Done || provider.CallbacksStillRunning != 0 || !responseFilesQuiet ? BrowserRetirementPrerequisite.Provider
                : owned == null || owned.Status != RetireOwnedStatus.Retired || owned.StillOwned.IsDefault || owned.StillOwned.Length != 0 ? BrowserRetirementPrerequisite.OwnedProcesses
                : operations != BrowserRetireStatus.Retired ? BrowserRetirementPrerequisite.OutstandingOperations
                : uses != 0 ? BrowserRetirementPrerequisite.PageUses
                : !clockQuiet ? BrowserRetirementPrerequisite.RetirementClock
                : containment != BrowserLaunchContainment.None && containment != BrowserLaunchContainment.Contained ? BrowserRetirementPrerequisite.Membership
                : BrowserRetirementPrerequisite.Profiles;
            //◆ Invariant:    Latch release eligibility only when this one pass saw the provider done and quiet with the
            //◆               exact driver exit, an accepted stop of the scope's exact Job holding every remaining owned
            //◆               resource, operations retired, no page use, a quiet clock and a contained launch.
            bool eligible = provider != null && provider.Status == ProviderStatus.Done && provider.CallbacksStillRunning == 0
                && owned != null && owned.Status == RetireOwnedStatus.Owed && owned.StopAccepted
                && operations == BrowserRetireStatus.Retired && uses == 0 && clockQuiet && responseFilesQuiet
                && containment == BrowserLaunchContainment.Contained;
            lock (_gate)
            {
                _currentPrerequisite = new BrowserRetirementObservation(first);
                if (eligible) _releaseEligible = true;
            }
            return first == BrowserRetirementPrerequisite.Profiles;
        }

        private void RequestStops(ExecutionBinding binding)
        {
            try { _operations.RequestStop(binding); }
            catch (Exception fault) { ObserveFault(BrowserRetirementFaultStep.StopOperations, fault, true); }
            var request = new MonotonicCut(_time.GetTimestamp(), TimeSpan.Zero);
            try { if (_responseFiles != null) _responseFiles.Retire(request, CancellationToken.None); }
            catch (Exception fault) { ObserveFault(BrowserRetirementFaultStep.ProviderRetirement, fault, true); }
            //◆ Invariant:    The zero-cut provider request starts every owned context's closure before any B1
            //◆               retirement fact, and starts no connection teardown that could race a closure still
            //◆               pending here. The first pre-stop join and that teardown use their caller's own cut below.
            try { _chrome.CloseOwnPages(request, CancellationToken.None); }
            catch (Exception fault) { ObserveFault(BrowserRetirementFaultStep.ProviderRetirement, fault, true); }
        }

        //◆ Duty:
        //◆   When:       Before the first owned-process request is handed over, on this caller's own cut
        //◆   Actor:      Retirement caller
        //◆   Do:         Ask the provider for its joined stage with that exact cut and token, while the connection can
        //◆               still carry the closes, and leave the order of the join and the teardown start to it.
        //◆ Invariant:    Before that handover this step may not skip or replace the owned-process request. After it,
        //◆               repeating the join could consume every fresh cut before exact exit is observed. A refused,
        //◆               expired, withdrawn, failed or faulted join never changes the following stop obligation.
        private void JoinOwnPagesBeforeOwnedProcesses(MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate) if (_ownedStopHanded) return;
            try { _chrome.JoinOwnPagesThenDetach(cut, cancellation); }
            catch (Exception fault) { ObserveFault(BrowserRetirementFaultStep.ProviderRetirement, fault, true); }
        }

        //◆ BoundInference:
        //◆   From:       A non-Unavailable answer to the valid owned-process request
        //◆   Warrants:   The process owner received the irrevocable stop request, even at expiry or withdrawal.
        //◆   LeavesOpen: Stop acceptance, exact exit, quiet and release eligibility. A throw establishes no handover.
        private RetireOwnedResult RequestOwnedRetirement(RetireOwnedRequest request, CancellationToken cancellation)
        {
            RetireOwnedResult answer = _processes.Retire(request, cancellation);
            if (answer != null && answer.Status != RetireOwnedStatus.Unavailable)
            {
                lock (_gate) _ownedStopHanded = true;
            }
            return answer;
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

        //◆ BoundInference:
        //◆   From:       Last fault
        //◆   Warrants:   One catch and its own outside-gate reading, unknown if unreadable. A new complete pass decides
        //◆               current readiness and release.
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
