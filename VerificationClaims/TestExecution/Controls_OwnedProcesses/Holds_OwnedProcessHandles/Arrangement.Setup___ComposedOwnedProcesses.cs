//◆ Scope: Owns case-local process compositions, their scopes and observed root retirement.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    //◆ Invariant:    Construction is inert: no port call, timer or thread before a case acts. Processes measures
    //◆               returned calls on their actual caller. Unbounded lets the case own an explicit watched caller.
    //◆               Quiesce uses a 10 s product cut plus real-time cancellation; a stuck activity stays Owed and
    //◆               fails. The acceptance run's owned watchdog contains a call that stays stalled.
    internal sealed class ComposedOwnedProcesses : IDisposable
    {
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan RetirementWatchdog = TimeSpan.FromSeconds(45);
        private readonly List<OwnedScope> _scopes = new List<OwnedScope>();

        internal ComposedOwnedProcesses(IProcessHost host, TimeProvider time) : this(host, time, null) { }

        internal ComposedOwnedProcesses(IProcessHost host, TimeProvider time, string independentImage)
        {
            Time = time;
            Registry = new OwnedProcessRegistry();
            Cleanup = new ScopeCleanup(host, Registry, time);
            Slot = new AcquisitionSlot(host, Registry, time, Cleanup);
            Unbounded = new OwnedProcesses(host, Slot, Cleanup, Registry, time, independentImage);
            Processes = new BoundedOwnedProcesses(Unbounded, RememberScope);
        }

        internal TimeProvider Time { get; }
        internal OwnedProcessRegistry Registry { get; }
        internal ScopeCleanup Cleanup { get; }
        internal AcquisitionSlot Slot { get; }
        internal OwnedProcesses Unbounded { get; }
        internal BoundedOwnedProcesses Processes { get; }

        internal void RememberScope(OwnedScope scope)
        {
            if (scope == null) return;
            lock (_scopes)
            {
                foreach (OwnedScope held in _scopes)
                    if (held.Kind == scope.Kind && held.ScopeId == scope.ScopeId) return;
                _scopes.Add(scope);
            }
        }

        internal AcquisitionRetirementStatus RetireAcquisitions(MonotonicCut cut, CancellationToken cancellation)
        {
            return BoundedCall.Within(() => Slot.Retire(cut, cancellation), "acquisition retirement", RetirementWatchdog);
        }

        internal AcquisitionRetirementStatus Quiesce()
        {
            using (var watchdog = new CancellationTokenSource(Watchdog))
            {
                return RetireAcquisitions(new MonotonicCut(Time.GetTimestamp(), Watchdog), watchdog.Token);
            }
        }

        public void Dispose()
        {
            var failures = new List<Exception>();
            OwnedScope[] scopes;
            lock (_scopes) scopes = _scopes.ToArray();
            foreach (OwnedScope scope in scopes)
            {
                try
                {
                    using (var watchdog = new CancellationTokenSource(Watchdog))
                    {
                        RetireOwnedResult answer = Processes.Retire(new RetireOwnedRequest(scope,
                            new MonotonicCut(Time.GetTimestamp(), Watchdog)), watchdog.Token);
                        if (answer.Status != RetireOwnedStatus.Retired)
                            failures.Add(new InvalidOperationException(scope.ScopeId + " retired " + answer.Status));
                    }
                }
                catch (Exception failure) { failures.Add(failure); }
            }
            try
            {
                AcquisitionRetirementStatus answer = Quiesce();
                if (answer != AcquisitionRetirementStatus.Retired)
                    failures.Add(new InvalidOperationException("the case's acquisition activity retired " + answer));
            }
            catch (Exception failure) { failures.Add(failure); }
            if (failures.Count > 0) throw new AggregateException("process composition cleanup failed", failures);
        }
    }

    //◆ Duty:
    //◆   Actor:      The test case.
    //◆   Do:         Register each composition before acting. xUnit invokes disposal separately from the body,
    //◆               so a body failure and cleanup failure are both reported.
    internal sealed class OwnedProcessCase : IDisposable
    {
        private readonly List<IDisposable> _compositions = new List<IDisposable>();

        internal ControlledOwnedProcesses Controlled(string independentImage = null)
        {
            var owned = new ControlledOwnedProcesses(independentImage);
            _compositions.Add(owned);
            return owned;
        }

        internal ComposedOwnedProcesses Compose(IProcessHost host, TimeProvider time,
            string independentImage = null)
        {
            var owned = new ComposedOwnedProcesses(host, time, independentImage);
            _compositions.Add(owned);
            return owned;
        }

        internal InertTemporaryPinDebt OwnInertTemporaryPinDebt()
        {
            var owned = new InertTemporaryPinDebt();
            _compositions.Add(owned);
            return owned;
        }

        public void Dispose() { EndCase(null); }

        internal void EndCase(Action releaseChildren)
        {
            var failures = new List<Exception>();
            if (releaseChildren != null) CleanupStep(failures, releaseChildren);
            for (int at = _compositions.Count - 1; at >= 0; at--)
                CleanupStep(failures, _compositions[at].Dispose);
            if (failures.Count > 0) throw new AggregateException("process case cleanup failed", failures);
        }

        //◆ Duty:
        //◆   Actor:      The case cleanup.
        //◆   Do:         Attempt each independently owned step and retain its original exception beside later failures.
        internal static void CleanupStep(List<Exception> failures, Action step)
        {
            try { step(); }
            catch (Exception failure) { failures.Add(failure); }
        }
    }

    //◆ Scope:
    //◆   Covers:     The two independent-launch release-throw courses over zero, non-owning substitute handles.
    //◆               Their real acquisition and scope-cleanup activities join; retained pin metadata stays Owed.
    //◆   Excludes:   Native handles, a real release failure and a claim that the logical root retired.
    internal sealed class InertTemporaryPinDebt : IDisposable
    {
        private readonly ControlledOwnedProcesses[] _owned =
        {
            new ControlledOwnedProcesses(ControlledOwnedProcesses.Image),
            new ControlledOwnedProcesses(ControlledOwnedProcesses.Image)
        };
        private readonly List<PinnedProcess>[] _pins = { new List<PinnedProcess>(), new List<PinnedProcess>() };
        private readonly int[] _retirementCallers = new int[2];
        private readonly int[] _joined = new int[2];

        internal InertTemporaryPinDebt()
        {
            for (int at = 0; at < _owned.Length; at++)
            {
                int member = at;
                _owned[at].Host.OnRelease = pin =>
                {
                    lock (_pins[member]) _pins[member].Add(pin);
                    throw new InvalidOperationException("the inert temporary pin's release is refused");
                };
                _owned[at].Host.OnSettleUnissued = (course, cut, token) =>
                {
                    //◆ Invariant:    Continue on the declared retirement caller follows the slot's actual Join.
                    //◆               Continue on the acquisition activity's retry path supplies no join witness.
                    if (course == UnissuedCourse.Continue
                        && Environment.CurrentManagedThreadId == Volatile.Read(ref _retirementCallers[member]))
                        Interlocked.Exchange(ref _joined[member], 1);
                    return new UnissuedSettlement(UnissuedStatus.Settled, 0);
                };
            }
        }

        internal ControlledOwnedProcesses Late { get { return _owned[0]; } }
        internal ControlledOwnedProcesses Delivered { get { return _owned[1]; } }
        internal bool LateJoined { get { return Volatile.Read(ref _joined[0]) != 0; } }
        internal bool DeliveredJoined { get { return Volatile.Read(ref _joined[1]) != 0; } }
        internal AcquisitionRetirementStatus QuiesceLate() { return Quiesce(0); }
        internal AcquisitionRetirementStatus QuiesceDelivered() { return Quiesce(1); }

        private AcquisitionRetirementStatus Quiesce(int member)
        {
            using (var watchdog = new CancellationTokenSource(TimeSpan.FromSeconds(10)))
            {
                Volatile.Write(ref _retirementCallers[member], Environment.CurrentManagedThreadId);
                try { return _owned[member].Slot.Retire(_owned[member].Cut(), watchdog.Token); }
                finally { Volatile.Write(ref _retirementCallers[member], 0); }
            }
        }

        //◆ Duty:
        //◆   Actor:      This one inert-debt fixture.
        //◆   Do:         Attempt both owners on body failure too. Require scope retirement, a real root join witness
        //◆               for retained debt, and zero invalid handles from the non-owning substitute factory. Preserve
        //◆               Owed; never substitute Retired for the slot's permanent metadata debt.
        public void Dispose()
        {
            var failures = new List<Exception>();
            for (int at = 0; at < _owned.Length; at++)
            {
                ControlledOwnedProcesses owned = _owned[at];
                try
                {
                    using (var watchdog = new CancellationTokenSource(TimeSpan.FromSeconds(10)))
                    {
                        RetireOwnedResult scope = owned.Processes.Retire(new RetireOwnedRequest(owned.Scope,
                            owned.Cut()), watchdog.Token);
                        if (scope.Status != RetireOwnedStatus.Retired)
                            throw new InvalidOperationException("the inert course's scope cleanup did not retire");
                    }
                }
                catch (Exception failure) { failures.Add(failure); }
                try
                {
                    AcquisitionRetirementStatus root = Quiesce(at);
                    PinnedProcess[] pins;
                    lock (_pins[at]) pins = _pins[at].ToArray();
                    if (pins.Length == 0)
                    {
                        if (root != AcquisitionRetirementStatus.Retired)
                            throw new InvalidOperationException("an inert course without retained debt stayed owed");
                    }
                    else
                    {
                        if (root != AcquisitionRetirementStatus.Owed || Volatile.Read(ref _joined[at]) == 0)
                            throw new InvalidOperationException("retained inert debt has no confirmed activity join");
                        foreach (PinnedProcess pin in pins)
                            if (!pin.Handle.IsInvalid || pin.Handle.DangerousGetHandle() != IntPtr.Zero)
                                throw new InvalidOperationException("a retained pin was not the zero inert handle");
                    }
                }
                catch (Exception failure) { failures.Add(failure); }
            }
            if (failures.Count != 0) throw new AggregateException("inert temporary pin debt cleanup failed", failures);
        }
    }
}
