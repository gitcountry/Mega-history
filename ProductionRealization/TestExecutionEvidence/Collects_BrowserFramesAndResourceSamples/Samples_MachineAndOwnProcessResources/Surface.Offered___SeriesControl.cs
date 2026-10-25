// ◆ Start and stop of the steady resource sampling.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    public interface ISeriesControl
    {
        // [Constraint] Start: begin this execution's one series at the frozen positive cadence. executionCut is the
        //   execution's own MonotonicCut, stamped and armed by ExecutionLifecycle before startup and passed unchanged
        //   through StartCapture: never StartCapture's operation cut and never a duration stamped here. Tick admission
        //   closes at the earlier of Stop and that cut's lapse; nothing reopens it, restamps the cut or opens another
        //   series (a delayed durable terminal or a retried StartCapture or RetireCapture included).
        void Start(TimeSpan cadence, string storageRoot, OwnedScope scope, MonotonicCut executionCut);
        // [Constraint] Stopped only after the sampling loop is joined and its queued samples were handed to
        //   Submits_CapturedEvidence; otherwise Owed. Stop, like the execution cut's lapse, first closes tick
        //   admission; closing admission never counts as that join, so a tick or call still acting keeps Stop Owed.
        SeriesStopAnswer Stop(MonotonicCut cut, CancellationToken cancellation);
    }

}
