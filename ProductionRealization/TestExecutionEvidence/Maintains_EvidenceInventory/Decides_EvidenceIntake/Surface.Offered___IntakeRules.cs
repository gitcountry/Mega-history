// ◆ Pure admission of producers, candidates, gaps and samples under frozen terms.
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_EvidenceIntake
{
    // [Constraint] a producer is its whole ProducerRef (ExecutionId, ProducerId, Source, Generation); a ref naming
    //   another execution is Foreign, and a registered producer with any other field is a different producer.
    //   Producers and gaps carry no per-execution count cap: no producer declares a total, so their growth is a held
    //   resource claim, not a bound.
    public interface IIntakeRules
    {
        // [Constraint] an equal registered producer is NoChange (Existing); a retired one, including one retired
        //   without ever registering, is Refused(ProducerRetired); a new producer once the handoff is bound is
        //   Refused(HandoffBound); otherwise Proposed as Registered.
        IntakeDecision Register(IntakeView view, ProducerRef producer);
        // [Constraint] decides retirement of `producer` from the view alone (view.Producer is its recorded summary,
        //   null when never registered): Refused(Conflict) if any final gap's GapId is recorded with different content;
        //   if the producer is already Retired, Existing when every final gap is recorded with equal content, otherwise
        //   Refused(Conflict); if Registered, Proposed with the retirement and only the final gaps not yet recorded; if
        //   the producer was never registered, Proposed with its retirement and the final gaps, so a registration still
        //   arriving later is refused ProducerRetired (a registration whose answer was lost is fenced either way). The
        //   first proposal carries view.RequesterPurpose as RetiredBy; an Existing retry preserves the recorded origin,
        //   never upgrades a lost/unfinalized producer to Live merely because a different caller retries. Missing
        //   (default) final gaps, or one GapId twice with different content, is Refused(Invalid).
        RetirementDecision Retire(ProducerRetirementView view, ProducerRef producer, ImmutableArray<EvidenceGap> finalGaps);
        // [Constraint] the durable exact retry, decided without terms or qualification: the request's (producer,
        //   Occurrence.OccurrenceId) is recorded with an equal occurrence (binding, capture time, session, held flag)
        //   and an equal use (role, command, window with null read as empty, class; the request's Requirement is
        //   ignored) is already recorded, so a still naming a window is never an exact retry:
        //   NoChange with that item and the recorded use's requirement, whatever the producer's standing (as Accept
        //   answers it). Anything else is null, not a recorded retry: a new occurrence, another occurrence content, a
        //   new use or an invalid request takes the full Accept path. It reports an accepted fact and authorizes
        //   nothing.
        IntakeDecision Recorded(IntakeView view, CandidateRequest request);
        // [Constraint] Precondition: `qualified` was obtained before the gate, in this same operation, for exactly
        //   InventoryCommitter's snapshot of the request bytes; the rule accepts only when its binding equals the
        //   request's and current producer and bound facts allow. Absent or different (kind, length, digest):
        //   Refused(QualificationRefused).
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
        // [Constraint] Bound: only Jpeg VideoInput and AdmittedStill uses are admitted here; a Diagnostic, Lifecycle or
        //   VideoOutput use or another kind is Refused(Invalid) (no frozen text bound or requirement rule exists; a
        //   VideoOutput arrives only through RecordWorkProgress). A new payload is OverBound when it exceeds
        //   Capture.MaxJpegBytes, would take AcceptedFrames past Capture.MaxExecutionFrames or AcceptedBytes past
        //   Capture.EvidenceByteBound, or, for an Optional use, into the last Capture.RequiredReserveBytes of it
        //   (REQ-045 priority). VideoInput uses of one item are at most Capture.MaxWindows (only window uses count),
        //   one per WindowId (the same WindowId with other use content is Refused(Conflict)); a VideoInput use
        //   without a TriggerClass or WindowId is Refused(Invalid). An AdmittedStill serves no window: a non-empty
        //   WindowId is Refused(Invalid) and its use is recorded with an empty one, so its identity is
        //   (Command, TriggerClass) and window strings never multiply it. Still uses carry no numeric cap beyond that
        //   identity (the terms freeze no still count), which is not a proven memory bound (a held resource claim). A
        //   use naming a command of another execution is Refused(Foreign). The requirement always comes from the frozen
        //   obligation.
        // [Constraint] after the earlier request, qualification, producer and local payload/window checks, a new
        //   payload with either accepted-byte or accepted-frame total unestablished is Unavailable, with no proposal
        //   or refusal and the frozen obligation's requirement. Any established negative total remains Invalid before
        //   this missing-knowledge decision. Exact retries, recorded items' new uses and nonpayload operations do not
        //   require these unrelated totals.
        // [Constraint] an equal retry is NoChange even after the producer retired or the item was marked or deleted; a
        //   new item or use after retirement is Refused(ProducerRetired) (binding the handoff requires every producer
        //   retired, so no other handoff check is needed), an unregistered producer Refused(Invalid). NoChange and
        //   Proposed carry the item.
        // [Constraint] a new item's ItemId is "item-" and the next ordinal of the record's items (items are never
        //   removed, only marked), its InventoryRevision the committing revision (view.Revision + 1), and its
        //   Generation, ItemId + "-r" + that revision, names its payload write, so a write attempt at another revision
        //   never reuses an earlier attempt's payload name.
        IntakeDecision Accept(IntakeView view, PolicyTerms terms, CandidateRequest request, QualifiedRepresentation qualified);
        // [Constraint] NoChange (answered Existing) when the gap's GapId is recorded with equal content;
        //   Refused(Conflict) when it is recorded with different content; Refused(ProducerRetired) after the producer
        //   is retired; an unregistered producer is Refused(Invalid).
        IntakeDecision Gap(IntakeView view, ProducerRef producer, EvidenceGap gap);
        // [Constraint] one batch of `count` samples from a registered ResourceSeries producer is Proposed with that
        //   count, Required (the O75 baseline is Required whatever the policy's kind). A producer of another source, a
        //   count below 1 or an unregistered producer is Refused(Invalid), another execution's Refused(Foreign), a
        //   retired producer Refused(ProducerRetired). No count cap: the bound is the producer's schedule (ticks within
        //   the execution's original cut at the frozen cadence). `terms` is not consulted (no term bounds a batch) and
        //   may be null.
        IntakeDecision Samples(IntakeView view, ProducerRef producer, PolicyTerms terms, int count);
    }
}
