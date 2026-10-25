// ◆ Own-unit recorder around the actual IProcessHost: forwards every call to the real host, records Create,
//   Terminate, ObserveExit (with its cut) and Release in order, and can run one test step right after a real Create
//   returns. It decides nothing.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    // [Constraint] The step after Create stands for time passing or the caller withdrawing while the real creation
    //   returned; it moves a test clock or cancels a test token and touches no handle.
    internal sealed class RecordingProcessHost : IProcessHost
    {
        private readonly IProcessHost _inner;
        private readonly Action _afterCreate;
        private readonly List<NativeLaunchOutcome> _created = new List<NativeLaunchOutcome>();
        private readonly List<PinnedProcess> _released = new List<PinnedProcess>();
        private readonly List<MonotonicCut> _observedCuts = new List<MonotonicCut>();
        private readonly List<string> _order = new List<string>();
        private int _terminations;

        internal RecordingProcessHost(IProcessHost inner, Action afterCreate)
        {
            _inner = inner;
            _afterCreate = afterCreate;
        }

        internal IReadOnlyList<NativeLaunchOutcome> Created { get { return _created; } }
        internal IReadOnlyList<PinnedProcess> Released { get { return _released; } }
        internal int Terminations { get { return _terminations; } }
        internal IReadOnlyList<MonotonicCut> ObservedCuts { get { return _observedCuts; } }

        // [Constraint] The names of the native-effect calls in the order they were made: Create, Terminate,
        //   ObserveExit and Release (Pin and ObserveSelf are not listed).
        internal IReadOnlyList<string> Order { get { return _order; } }

        public NativeLaunchOutcome Create(NativeLaunchSpec spec, MonotonicCut cut, CancellationToken cancellation)
        {
            _order.Add("Create");
            NativeLaunchOutcome outcome = _inner.Create(spec, cut, cancellation);
            _created.Add(outcome);
            if (_afterCreate != null) _afterCreate();
            return outcome;
        }

        public PinnedProcess Pin(int pid, MonotonicCut cut, CancellationToken cancellation)
        {
            return _inner.Pin(pid, cut, cancellation);
        }

        public NativeExitOutcome Terminate(PinnedProcess process, InterventionKind kind, MonotonicCut cut, CancellationToken cancellation)
        {
            _terminations++;
            _order.Add("Terminate");
            return _inner.Terminate(process, kind, cut, cancellation);
        }

        public NativeExitOutcome ObserveExit(PinnedProcess process, MonotonicCut cut, CancellationToken cancellation)
        {
            _observedCuts.Add(cut);
            _order.Add("ObserveExit");
            return _inner.ObserveExit(process, cut, cancellation);
        }

        public void Release(PinnedProcess process)
        {
            _released.Add(process);
            _order.Add("Release");
            _inner.Release(process);
        }

        public NativeSelf ObserveSelf()
        {
            return _inner.ObserveSelf();
        }
    }
}
