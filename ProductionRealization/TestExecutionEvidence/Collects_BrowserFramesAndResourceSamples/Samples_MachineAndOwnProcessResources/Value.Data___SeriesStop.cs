// ◆ The resource series stop answer.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    // [Constraint] Stopped: the loop is joined and its final hand-off was made. Owed: an acting tick, read or hand-off
    //   has not returned. Faulted: the loop is joined, but a hand-off to Submits_CapturedEvidence threw, so the series
    //   ended there: no later due time was sampled and no gap for them, or for the exit, was handed over; the samples
    //   and gaps handed over before the fault stand.
    public enum SeriesStopAnswer { Stopped, Owed, Faulted }
}
