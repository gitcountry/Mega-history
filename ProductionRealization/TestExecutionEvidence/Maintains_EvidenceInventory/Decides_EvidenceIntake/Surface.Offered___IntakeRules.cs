// ◆ Pure admission of producers, candidates, gaps and samples under frozen terms.
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_EvidenceIntake
{
    public interface IIntakeRules
    {
        IntakeDecision Register(IntakeView view, ProducerRef producer);
        // [Constraint] decides retirement from the view alone: Refused(Conflict) if any final gap's GapId is recorded
        //   with different content; if the producer is already Retired, Existing when every final gap is recorded with
        //   equal content, otherwise Refused(Conflict); if Registered, Proposed with the retirement and only the final
        //   gaps not yet recorded; if the producer was never registered, Proposed with its retirement and the final
        //   gaps, so a registration still arriving later is refused ProducerRetired (a registration whose answer was
        //   lost is fenced either way). The first proposal carries view.RequesterPurpose as RetiredBy; an Existing
        //   retry preserves the recorded origin, never upgrades a lost/unfinalized producer to Live merely because a
        //   different caller retries.
        RetirementDecision Retire(ProducerRetirementView view, ImmutableArray<EvidenceGap> finalGaps);
        // [Constraint] Precondition: `qualified` was obtained before the gate, in this same operation, for exactly
        //   InventoryCommitter's snapshot of the request bytes; the rule accepts only when its binding equals the
        //   request's and current producer and bound facts allow.
        // [Constraint] identity is (producer, Occurrence.OccurrenceId), never the digest. No recorded occurrence:
        //   Proposed with a new item (NewPayload) carrying this one use, bytes and frame bounds charged once. A
        //   recorded occurrence with equal binding and capture time: an equal use already recorded is NoChange
        //   (Existing, same item); a new use is Proposed as that use appended to the same item, writing and charging
        //   nothing (an admitted still that is also a window frame, or one frame in two overlapping windows); a use
        //   count beyond the frozen window and still bounds is Refused(OverBound). A recorded occurrence with another
        //   binding or capture time is Refused(Conflict). A new use for an occurrence already marked for retirement or
        //   deleted is Refused(InputRetired): a use is never attached to bytes that may be gone. The answered
        //   requirement is the owner's frozen one for the use, not the request's: for a VideoInput use, the
        //   FailureVideo requirement of its TriggerClass in `terms` (no such obligation: Refused(Invalid)); for an
        //   AdmittedStill, the VerificationStills obligation of its TriggerClass (null: the per-run one; none:
        //   Refused(Invalid)).
        IntakeDecision Accept(IntakeView view, PolicyTerms terms, CandidateRequest request, QualifiedRepresentation qualified);
        // [Constraint] NoChange (answered Existing) when the gap's GapId is recorded with equal content;
        //   Refused(Conflict) when it is recorded with different content; Refused(ProducerRetired) after the producer
        //   is retired.
        IntakeDecision Gap(IntakeView view, EvidenceGap gap);
        IntakeDecision Samples(IntakeView view, PolicyTerms terms, int count);
    }
}
