// ◆ Start and stop of the steady resource sampling.
using System;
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
        //   Answers the actual admission outcome: Started only after the exact Thread.Start succeeded (also on an
        //   idempotent later call); Closed only with no admitted activity and definitive closure; Owed while another
        //   start is still admitting. A throwing start before admission leaves the instance retryable while open.
        SeriesStartAnswer Start(TimeSpan cadence, string storageRoot, OwnedScope scope, MonotonicCut executionCut);
        // [Constraint] a nonblocking request and status. Stop, like the execution cut's lapse, first closes tick
        //   admission, at once, also while a tick or its sample read or hand-off is still acting; it then returns
        //   current standing and never waits, and no cut or token can skip or cancel the stop. The loop's own lifetime
        //   lets the acting tick finish (its late sample kept) and hands its queued samples to
        //   Submits_CapturedEvidence. Stopped once the loop is joined and that hand-off is done, or when no series
        //   ever started (nothing to join, nothing owed); Faulted once it is joined after its activity faulted (ticking
        //   ended at the fault and the loop handed over the missed interval to the close itself, SeriesStopAnswer;
        //   never a process crash); otherwise Owed, including timer cleanup whose Dispose threw or a sampling Thread
        //   whose physical exit is not yet observed. Every Stop also signals one coalesced cleanup retry to that same
        //   activity; neither disposal nor joining waits on the caller. Closing admission never counts as that join.
        SeriesStopAnswer Stop();
    }

}
