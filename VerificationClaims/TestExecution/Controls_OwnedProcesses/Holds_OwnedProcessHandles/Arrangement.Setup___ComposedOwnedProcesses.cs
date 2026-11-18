//◆ Scope: Owns case-local process compositions, their scopes and observed root retirement.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    //◆ Invariant:    Construction is inert: no port call, timer or thread before a case acts. Processes bounds slot
    //◆               waits by watchdog. Unbounded requires the case's watched caller; RetireAcquisitions remains
    //◆               independently bounded above its cut. Quiesce uses a 10 s product cut plus real-time watchdog
    //◆               cancellation; a stuck activity stays Owed and fails.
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

        public void Dispose() { EndCase(null); }

        internal void EndCase(Action releaseChildren)
        {
            var failures = new List<Exception>();
            if (releaseChildren != null)
            {
                try { releaseChildren(); }
                catch (Exception failure) { failures.Add(failure); }
            }
            for (int at = _compositions.Count - 1; at >= 0; at--)
            {
                try { _compositions[at].Dispose(); }
                catch (Exception failure) { failures.Add(failure); }
            }
            if (failures.Count > 0) throw new AggregateException("process case cleanup failed", failures);
        }
    }
}
