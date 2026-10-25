// ◆ The sampling loop's hand-off of one missing resource-series observation to submission.
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence
{
    // [Constraint] what the sampling loop established as missing: due times at which no tick ran
    //   (MissedScheduledInterval), a tick whose sample read was not established (SampleReadUnestablished), or a sample
    //   taken without this host's own process because its identity was unreadable at that read (SelfUnestablished).
    //   A counter Unavailable inside a taken sample, the first sample's CPU included, is none of these.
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
