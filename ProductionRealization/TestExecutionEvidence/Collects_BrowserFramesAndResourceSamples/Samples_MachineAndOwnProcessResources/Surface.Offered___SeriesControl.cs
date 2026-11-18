//◆ Scope: Own resource-only cadence, one frozen uncertain sample and its disclosed gap through actual join.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    public interface ISampleAdmission
    {
        //◆ Admit [REQ-016]
        //◆ Duty:
        //◆   Actor:      The capture protocol.
        //◆   Do:         Make the priority decision under the State lock and release it before appending to Record.
        //◆ BoundInference:
        //◆   From:       The sample admission answer.
        //◆   Warrants:   Written establishes append of this exact sample. Refused means it will never be taken. Owed
        //◆               carrying no write answer establishes no port answer at all, so that sample's custody stays
        //◆               unknown and no later answer makes its interval a known miss.
        //◆ Duty:
        //◆   When:       A write is Uncertain, the answer is Owed with no write, the call throws, or no answer
        //◆               arrives.
        //◆   Actor:      The series.
        //◆   Do:         Offer the same frozen sample under its original cut.
        SampleAdmissionAnswer Admit(ResourceSample sample, MonotonicCut originalCut, CancellationToken cancellation);
    }
    //◆ BoundInference:
    //◆   From:       A closure gap snapshot, including from owed retirement.
    //◆   Warrants:   The series reports current bounded missingness without creating a new gap revision.
    //◆               Capture alone decides and submits the append under the one stable identity.
    //◆ Duty:
    //◆   Actor:      The capture owner.
    //◆   Do:         Append at most one gap under the stable series identity, using the last snapshot held at its
    //◆               own closure. Keep unknown custody when a join was never observed.
    public interface ISeriesControl
    {
        //◆ Start [REQ-016]
        //◆ Duty:
        //◆   Actor:      The resource series.
        //◆   Do:         Sample every execution independently of frame or video policy. Use the frozen cadence, or the
        //◆               owner baseline only when resolution establishes no configured coverage. Run on the series
        //◆               activity under executionCut.
        //◆ BoundInference:
        //◆   From:       The start answer.
        //◆   Warrants:   Started establishes the activity. Unknown cadence is Degraded with an unavailable gap for the
        //◆               whole series. Missing inputs or closed admission are Refused. Expired takes precedence over
        //◆               Cancelled.
        CaptureAnswer Start(ActivationSnapshot activation, ISampleAdmission admission, MonotonicCut executionCut,
            CancellationToken cancellation);
        //◆ Stop [REQ-016, REQ-047]
        //◆ Duty:
        //◆   Actor:      The resource series.
        //◆   Do:         Request closure at sourceCutoff and immediately answer StopRequested without waiting for
        //◆               admission, cancellation, the cut or a join. Retain the pending sample and acting wake until
        //◆               Retire observes their end.
        //◆ Invariant:    The cutoff bounds the gap only within its own matching clock domain. Existing observations
        //◆               keep their coordinates.
        SeriesStopAnswer Stop(ObservationTime sourceCutoff);
        //◆ Retire [REQ-016]
        //◆ Duty:
        //◆   Actor:      The resource series.
        //◆   Do:         Dispose its timer once and join admitted wakes. A returning late admission settles inside the
        //◆               join. Repeat from actual join state without counting an interval twice.
        //◆ BoundInference:
        //◆   From:       The retirement answer.
        //◆   Warrants:   Retired establishes the join. Otherwise answer Expired, Cancelled or Owed in that order and
        //◆               keep remaining duty.
        SeriesStopAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
