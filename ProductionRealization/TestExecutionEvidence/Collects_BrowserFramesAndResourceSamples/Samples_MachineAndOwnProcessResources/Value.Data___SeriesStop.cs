// ◆ The resource series stop answer.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    // [Constraint] Stopped: nothing of the series acts: either its loop is joined and its final hand-off was made, or
    //   no loop ever started (Stop before Start, or a Start whose execution cut had already lapsed: no due time came
    //   while admission was open, so nothing was sampled or is owed). Owed: an acting tick, read or hand-off has not
    //   returned. Faulted: the loop is joined after its activity faulted. When a hand-off to
    //   Submits_CapturedEvidence threw, ticking ended at that tick (counted as not handled; its sample may have been
    //   admitted) and, once admission closed, the loop itself handed over one MissedScheduledInterval from the first
    //   due time it had not finished handling to the close (QueueSamplingGap, no intake call); only if that final
    //   hand-off, or the timer itself, faulted was no such gap handed over. Samples and gaps handed over before stand.
    public enum SeriesStopAnswer { Stopped, Owed, Faulted }
}
