// ◆ Handoff of the closed bounded scope, then the one seal.
using System.Threading;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory
{
    public interface IEvidenceFinalization
    {
        // [Constraint] BindHandoff [REQ-017, REQ-009, REQ-007]: With every producer retired, freeze the job set and
        //   bind the terminal with the remaining work derived from the inventory, always including finalization owed,
        //   and a TemporaryFrames cleanup duty unless the request establishes their removal.
        HandoffAnswer BindHandoff(HandoffRequest request, CancellationToken cancellation);

        // [Constraint] SealEvidenceSource [REQ-009, REQ-047, REQ-039, REQ-008]: Seal one authoritative immutable source
        //   after all jobs are terminal: re-read each unretired accepted payload against its recorded length and
        //   digest; a transient read failure answers NotReady(PayloadUnverified) and seals nothing; a definitive
        //   absence or mismatch seals that entry Unavailable with a named ExpectedRecordMissing gap (Incomplete when
        //   its use is Required), never PayloadUnverified forever; freeze the entries, uses, jobs, gaps, completeness,
        //   series and the verified execution summary/exact source pin into the manifest. The seal binds every source
        //   row; bounded retrieval never substitutes a later history prefix or a partial source for that complete seal.
        SealAnswer SealEvidenceSource(SealRequest request, CancellationToken cancellation);

        // [Constraint] RecordCleanup [REQ-007]: Close an auxiliary cleanup duty on the remover's established Removed or
        //   AlreadyAbsent observation, or keep it owed on Remaining; also after seal and publication; never touches an
        //   accepted payload or the sealed manifest; an equal retry answers Existing.
        // [Constraint] an EncoderScratch duty closes only once its job is terminal (Completed or Irrecoverable): while
        //   the job is Pending or Processing, Removed or AlreadyAbsent answers Refused(Conflict) and the duty stays
        //   open, since a later Processing reuses that one duty and may create scratch again.
        CleanupAnswer RecordCleanup(CleanupRequest request, CancellationToken cancellation);
    }
}
