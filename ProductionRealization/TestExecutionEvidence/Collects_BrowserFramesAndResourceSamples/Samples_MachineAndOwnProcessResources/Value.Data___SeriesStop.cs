// ◆ The resource series stop answer.
namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    // [Constraint] Joined means the retained sampling Thread's physical end was observed. Its timer was disposed;
    //   admitted Wake critical-section work finished under the gate and later deliveries are inert, not a claim of
    //   OS callback-thread exit.
    //   - Stopped: nothing of the series acts: either its loop is joined and its final hand-off was made, or no loop
    //     ever started (Stop before Start, or a Start whose execution cut had already lapsed: no due time came while
    //     admission was open, so nothing was sampled or is owed; or a Start that threw before its loop ran and was
    //     not retried, whose step its caller keeps owed).
    //   - Owed: an acting tick, read or hand-off has not returned, timer disposal is still unestablished after a
    //     throw, or the sampling Thread has not physically ended.
    //   - Faulted: the loop is joined after its activity faulted: a hand-off to Submits_CapturedEvidence threw, or its
    //     timer could not be created or armed. Ticking ended there (a faulted tick counts as not handled; its sample
    //     may have been admitted, earlier samples may have landed) and, once admission closed, the loop itself handed
    //     over one MissedScheduledInterval from the first due time it had not finished handling to the close
    //     (QueueSamplingGap: local admission, no intake call); only when that final hand-off itself threw was no such
    //     gap handed over. Samples and gaps handed over before stand.
    public enum SeriesStopAnswer { Stopped, Owed, Faulted }
}
