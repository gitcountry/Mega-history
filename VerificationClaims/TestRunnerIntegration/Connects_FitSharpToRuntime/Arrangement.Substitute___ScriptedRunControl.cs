// ◆ A scripted run control behind the box's server composition: records every request it receives and answers from
//   the case's settings; it runs no execution. The host observation beside it reads no clock.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    // [Constraint] Execute answers the queued line answers in order (Unestablished when none is queued); every other
    //   operation answers its single setting. Recording happens under one lock, because the server dispatches on its
    //   connection's own thread.
    internal sealed class ScriptedRunControl : IRunControl
    {
        internal static readonly ExecutionBinding Binding = new ExecutionBinding(new StorageRoot("box-root"), "box-e1", "box-a1");
        internal static readonly ExecutionBinding DerivedBinding = new ExecutionBinding(new StorageRoot("box-root"), "box-e2", "box-a2");
        private readonly object _gate = new object();
        private readonly Queue<LineAnswer> _lines = new Queue<LineAnswer>();
        internal RunActivationAnswer ActivateAnswer = new RunActivationAnswer(RunActivationStatus.Activated, Binding, FrozenPolicyKind.Unavailable, RefusalExplanation.None);
        internal EndAnswer EndAnswer = new EndAnswer(EndStatus.TerminalReported, new TerminalSnapshot("box-t1", TerminalOutcome.Succeeded, 1, 1, null, new TerminalBasis(BasisKind.Lifecycle, "box-f1")), true, ImmutableArray<ReleaseBlocker>.Empty, null);
        internal ReleaseAnswer ReleaseAnswer = new ReleaseAnswer(ReleaseStatus.Released, ImmutableArray<ReleaseBlocker>.Empty, null);
        internal readonly List<RunActivationRequest> Activations = new List<RunActivationRequest>();
        internal readonly List<ExecuteRequest> Lines = new List<ExecuteRequest>();
        internal readonly List<EndRequest> Ends = new List<EndRequest>();
        internal readonly List<AwaitReleaseRequest> Releases = new List<AwaitReleaseRequest>();
        internal readonly List<BoundaryObservationRequest> Boundaries = new List<BoundaryObservationRequest>();
        internal readonly ManualResetEventSlim BoundaryReported = new ManualResetEventSlim(false);

        internal void QueueLine(LineAnswer answer)
        {
            lock (_gate) _lines.Enqueue(answer);
        }

        public RunActivationAnswer Activate(RunActivationRequest request, IScriptStop stop, CancellationToken cancellation)
        {
            lock (_gate)
            {
                Activations.Add(request);
                return ActivateAnswer;
            }
        }

        public LineAnswer Execute(ExecuteRequest request, CancellationToken cancellation)
        {
            lock (_gate)
            {
                Lines.Add(request);
                return _lines.Count > 0 ? _lines.Dequeue() : new LineAnswer(LineStatus.Unestablished, "no scripted line", ContinuationKind.Stop, null, TerminalPersistence.NotApplicable);
            }
        }

        public ObservationAnswer ObserveBoundary(BoundaryObservationRequest request, CancellationToken cancellation)
        {
            lock (_gate) Boundaries.Add(request);
            BoundaryReported.Set();
            return ObservationAnswer.Recorded;
        }

        public EndAnswer End(EndRequest request, CancellationToken cancellation)
        {
            lock (_gate)
            {
                Ends.Add(request);
                return EndAnswer;
            }
        }

        public ReleaseAnswer AwaitRelease(AwaitReleaseRequest request, CancellationToken cancellation)
        {
            lock (_gate)
            {
                Releases.Add(request);
                return ReleaseAnswer;
            }
        }

        public RunRetireAnswer Retire(RunRetireRequest request, CancellationToken cancellation)
        {
            return new RunRetireAnswer(RunRetireStatus.Retired);
        }
    }

    internal sealed class ScriptedObservation : IHostObservation
    {
        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("the server observes no process");
        }

        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("the server samples no machine");
        }

        public ClockReading ReadClock()
        {
            return null;
        }
    }
}
