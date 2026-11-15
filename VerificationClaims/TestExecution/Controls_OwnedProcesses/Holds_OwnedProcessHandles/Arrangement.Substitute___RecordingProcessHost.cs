//◆ Scope: Forwards real host calls unchanged and records effects, pins and post-return stimuli.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    //◆ Invariant:    The step after Create stands for time passing or the caller withdrawing while the real creation
    //◆               returned, and the step after Release for the same while a delivered pin was released; each moves a
    //◆               test clock or cancels a test token and touches no handle. Calls arrive from the slot's activity
    //◆               and from callers, so the records are kept under one lock and read as snapshots.
    internal sealed class RecordingProcessHost : IProcessHost
    {
        private readonly object _gate = new object();
        private readonly IProcessHost _inner;
        private readonly Action _afterCreate;
        private readonly Action _afterRelease;
        private readonly List<NativeLaunchOutcome> _created = new List<NativeLaunchOutcome>();
        private readonly List<NativePin> _pins = new List<NativePin>();
        private readonly List<PinnedProcess> _released = new List<PinnedProcess>();
        private readonly List<MonotonicCut> _observedCuts = new List<MonotonicCut>();
        private readonly List<string> _order = new List<string>();
        private int _terminations;

        internal RecordingProcessHost(IProcessHost inner, Action afterCreate) : this(inner, afterCreate, null) { }

        internal RecordingProcessHost(IProcessHost inner, Action afterCreate, Action afterRelease)
        {
            _inner = inner;
            _afterCreate = afterCreate;
            _afterRelease = afterRelease;
        }

        internal IReadOnlyList<NativeLaunchOutcome> Created { get { lock (_gate) return _created.ToArray(); } }
        internal IReadOnlyList<NativePin> Pins { get { lock (_gate) return _pins.ToArray(); } }
        internal IReadOnlyList<PinnedProcess> Released { get { lock (_gate) return _released.ToArray(); } }
        internal int Terminations { get { lock (_gate) return _terminations; } }
        internal IReadOnlyList<MonotonicCut> ObservedCuts { get { lock (_gate) return _observedCuts.ToArray(); } }

        //◆ Scope:        The names of the native-effect calls in the order they were made: Create, Terminate,
        //◆               ObserveExit, RequestKill, AwaitExit, Release, CreateContained, RequestContainmentStop,
        //◆               TerminateContainment and ReleaseContainment (Pin, ObserveMembers, SettleUnissued and
        //◆               ObserveSelf are forwarded but not listed).
        internal IReadOnlyList<string> Order { get { lock (_gate) return _order.ToArray(); } }

        public NativeLaunchOutcome Create(NativeLaunchSpec spec, MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate) _order.Add("Create");
            NativeLaunchOutcome outcome = _inner.Create(spec, cut, cancellation);
            lock (_gate) _created.Add(outcome);
            if (_afterCreate != null) _afterCreate();
            return outcome;
        }

        public NativePin Pin(int pid, MonotonicCut cut, CancellationToken cancellation)
        {
            NativePin answer = _inner.Pin(pid, cut, cancellation);
            lock (_gate) _pins.Add(answer);
            return answer;
        }

        public NativeExitOutcome Terminate(PinnedProcess process, InterventionKind kind, MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate)
            {
                _terminations++;
                _order.Add("Terminate");
            }
            return _inner.Terminate(process, kind, cut, cancellation);
        }

        public NativeExitOutcome ObserveExit(PinnedProcess process, MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate)
            {
                _observedCuts.Add(cut);
                _order.Add("ObserveExit");
            }
            return _inner.ObserveExit(process, cut, cancellation);
        }

        public NativeExitOutcome RequestKill(PinnedProcess process, MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate) _order.Add("RequestKill");
            return _inner.RequestKill(process, cut, cancellation);
        }

        public NativeExitOutcome AwaitExit(PinnedProcess process, MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate) _order.Add("AwaitExit");
            return _inner.AwaitExit(process, cut, cancellation);
        }

        public void Release(PinnedProcess process)
        {
            lock (_gate)
            {
                _released.Add(process);
                _order.Add("Release");
            }
            _inner.Release(process);
            if (_afterRelease != null) _afterRelease();
        }

        public NativeSelf ObserveSelf()
        {
            return _inner.ObserveSelf();
        }

        public NativeContainedLaunch CreateContained(NativeLaunchSpec spec, MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate) _order.Add("CreateContained");
            return _inner.CreateContained(spec, cut, cancellation);
        }

        public NativeMembership ObserveMembers(ContainmentJob containment, ImmutableArray<PinnedProcess> held, MonotonicCut cut, CancellationToken cancellation)
        {
            return _inner.ObserveMembers(containment, held, cut, cancellation);
        }

        //◆ Invariant:    When a case sets it, run before the real Job-emptiness answer is asked for. It holds only
        //◆               Mega's own observation and touches no handle.
        internal Action BeforeContainmentEnd { get; set; }

        public NativeContainmentEnd TerminateContainment(ContainmentJob containment, MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate) _order.Add("TerminateContainment");
            Action hold = BeforeContainmentEnd;
            if (hold != null) hold();
            return _inner.TerminateContainment(containment, cut, cancellation);
        }

        public bool RequestContainmentStop(ContainmentJob containment, MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate) _order.Add("RequestContainmentStop");
            return _inner.RequestContainmentStop(containment, cut, cancellation);
        }

        public UnissuedSettlement SettleUnissued(UnissuedCourse course, MonotonicCut cut, CancellationToken cancellation)
        {
            return _inner.SettleUnissued(course, cut, cancellation);
        }

        public void ReleaseContainment(ContainmentJob containment)
        {
            lock (_gate) _order.Add("ReleaseContainment");
            _inner.ReleaseContainment(containment);
        }
    }
}
