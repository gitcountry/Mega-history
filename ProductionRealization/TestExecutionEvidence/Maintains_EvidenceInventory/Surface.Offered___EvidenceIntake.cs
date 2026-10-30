// ◆ Producers and their accepted evidence, gaps and samples.
using System.Threading;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory
{
    public interface IEvidenceIntake
    {
        // [Constraint] RegisterProducer [REQ-047, REQ-029]: Register one producer generation for the execution; an
        //   exact retry is Existing; after that producer's retirement, Refused(ProducerRetired).
        ProducerAnswer RegisterProducer(RegisterProducerRequest request, CancellationToken cancellation);

        // [Constraint] RetireProducer [REQ-017, REQ-034, REQ-047]: Under the inventory gate, which no store operation
        //   holds once its native work has returned, settle own uncertain commits by re-reading, then commit the
        //   producer's retirement and every final gap not already recorded in one commit; a retry when the producer is
        //   already retired and every final gap is recorded with equal content answers Existing and writes nothing; a
        //   recorded GapId with different content, or a new gap after retirement, is Refused(Conflict); an intake that
        //   qualified earlier but reaches the gate after retirement is refused ProducerRetired; never removes or
        //   relabels accepted evidence.
        ProducerAnswer RetireProducer(RetireProducerRequest request, CancellationToken cancellation);

        // [Constraint] AcceptCandidate [REQ-011, REQ-029, REQ-045, REQ-005]: Qualify the exact bytes once against the
        //   producer binding, store them and commit the item with its immutable role and frozen requirement before
        //   acknowledging; never trust a supplied qualification.
        AcceptAnswer AcceptCandidate(CandidateRequest request, CancellationToken cancellation);

        // [Constraint] RecordGap [REQ-047, REQ-008]: Record an explicit required or optional gap with its stage and
        //   interval; a GapId already recorded with equal content answers Existing; the same GapId with different
        //   content is Refused(Conflict); never upgrade it.
        GapAnswer RecordGap(GapRequest request, CancellationToken cancellation);

        // [Constraint] RecordSamples [REQ-016]: Keep a bounded resource series; a missing sample stays a gap and blocks
        //   nothing. The bound is the producer's schedule: one sample per admitted tick, ticks admitted only within the
        //   execution's original cut at the frozen cadence (the capture producer's schedule); no tail count or cap is
        //   added here. A batch is identified by (whole ProducerRef, BatchSequence): an identical earlier batch answers
        //   Existing with its recorded count, appending nothing, also after retirement, handoff or a writer change; the
        //   same identity with other samples is Refused(Conflict); an empty batch or a negative sequence is Invalid.
        SamplesAnswer RecordSamples(SamplesRequest request, CancellationToken cancellation);
    }
}
