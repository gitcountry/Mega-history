// ◆ The sampling loop's hand-off of one missing resource-series observation to submission.
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence
{
    // [Constraint] what the sampling loop established as missing; a counter Unavailable inside a taken sample, the
    //   first sample's CPU included, is none of these:
    //   - MissedScheduledInterval: due times at which no tick ran, or whose tick's hand-off faulted (its sample may
    //     have been admitted);
    //   - SampleReadUnestablished: a tick whose machine sample was not established;
    //   - SelfUnestablished: a sample taken without an established own identity or membership at that read: this
    //     host's identity was unreadable, or the members read failed or gave no list, so the sample claims no
    //     owned-process membership beyond the processes it lists, and an empty list is no proof that no owned
    //     process exists.
    public enum SamplingGapCause { MissedScheduledInterval, SampleReadUnestablished, SelfUnestablished }

    // [Constraint] one fact, handed over once through IEvidenceSubmission.QueueSamplingGap. Its due interval is the
    //   schedule's own: due times FirstDue .. FirstDue + DueCount - 1 (DueCount at least 1), due time k being the
    //   series' first tick plus k x cadence. From is the Observed of the loop's last successful sample before that
    //   interval; Finding the Observed of the sample whose tick established the fact. Each is null when no such
    //   observation exists (no earlier sample, an unestablished read, a fact found at the loop's exit), never a
    //   guessed UTC, tick or zero interval.
    public sealed class ResourceSamplingGap
    {
        public ResourceSamplingGap(SamplingGapCause cause, long firstDue, long dueCount, ObservationTime from, ObservationTime finding)
        { Cause = cause; FirstDue = firstDue; DueCount = dueCount; From = from; Finding = finding; }
        public SamplingGapCause Cause { get; }
        public long FirstDue { get; }
        public long DueCount { get; }
        public ObservationTime From { get; }
        public ObservationTime Finding { get; }
    }
}
