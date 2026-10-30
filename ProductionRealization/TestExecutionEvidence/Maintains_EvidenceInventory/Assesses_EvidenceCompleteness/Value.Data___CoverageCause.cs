//◆ One reason a verified job's coverage is not adequate, as ObligationRules ranks and labels it.
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness
{
    //◆ declared in ranking order: an unestablished cause precedes a reported loss, which precedes a
    //◆  recorded missing extent.
    internal enum CoverageState { Unestablished, ReportedLoss, RecordedMissing }

    //◆ WindowId is null when the job has no usable window. CauseId is stable: a gap's GapId, or a fixed token for a
    //◆  producer, window or Missing that is not established. From/To are null when no bound is established.
    internal sealed class CoverageCause
    {
        internal CoverageCause(CoverageState state, string jobId, string windowId, string causeId, ObservationTime from, ObservationTime to)
        { State = state; JobId = jobId; WindowId = windowId; CauseId = causeId; From = from; To = to; }
        internal CoverageState State { get; }
        internal string JobId { get; }
        internal string WindowId { get; }
        internal string CauseId { get; }
        internal ObservationTime From { get; }
        internal ObservationTime To { get; }
    }
}
