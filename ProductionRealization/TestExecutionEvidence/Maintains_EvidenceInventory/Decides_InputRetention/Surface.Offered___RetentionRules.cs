// ◆ The only permission to remove an encoding-owned input; the store performs the delete.
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_InputRetention
{
    public interface IRetentionRules
    {
        // [Constraint] Precondition: `verifiedOutput` is the VerifiedOutput this record itself issued for `job`, read
        //   under the InventoryCommitter gate. Marks only inputs pinned by `job` whose every use is a VideoInput use
        //   (an AdmittedStill, Diagnostic, Lifecycle or VideoOutput use always keeps it), that carry no non-terminal
        //   pin and whose producer is Retired. A VideoInput use's Required or Optional class sets its priority
        //   (REQ-045) and completeness while its job is pending; once a pinning job is Completed with a verified output
        //   containing it, a Required video's source frames are transient inputs and retirable. Another terminal job
        //   pinning the same input does not hold it (a verified job containing it permits it even when another job
        //   ended Irrecoverable), but an Irrecoverable job alone never permits removing any input, its own or shared.
        //   This same predicate, evaluated at the seal, defines ManifestEntry.ReviewCopy (false exactly when eligible),
        //   so nothing the sealed review copies is ever retired.
        // [Constraint] Decide's proposal: Marked holds the eligible requested inputs whose deletion is not
        //   established (already marked or to be marked now), Established the requested inputs whose deletion is
        //   already established; every other requested input is Kept with its reason. Refused: Invalid for a malformed
        //   request, an unknown job or input, or one input twice; Conflict for a JobRef or input reference that
        //   differs from the recorded one; OutputMismatch unless `job` is Completed with exactly `verifiedOutput`. Kept
        //   reasons, first that applies: an AdmittedStill use (AdmittedStill), any other use than VideoInput or no use
        //   (NotEncodingOwned), not pinned by `job` (NoMatchingVerifiedOutput), a pin of a Pending or Processing job
        //   (PinnedByNonTerminalJob), its producer not recorded Retired (ProducerNotRetired). Required is never a keep
        //   reason once the containing job verified.
        RetentionDecision Decide(RetentionView view, JobRef job, EvidenceReference verifiedOutput, ImmutableArray<EvidenceReference> inputs);

        // [Constraint] Precondition: InventoryCommitter supplies only the store's own definitive absence
        //   observation, either initial AlreadyAbsent or Committed after delete and re-read under DeletePayload's
        //   constraint. Only Absent confirms removal; an unknown or failed probe never does. Real-platform proof
        //   belongs to that store.
        // [Constraint] Established exactly for Absent (or a deletion already established); StillPresent and
        //   Unknown keep the input in Marked, its deletion owed. An unmarked input is Refused(Conflict): no removal of
        //   an input this record never marked is confirmed. An ObservedRevision other than the view's (an observation
        //   made under another record than the one judged) is Refused(Invalid).
        RetentionDecision ConfirmDeletion(RetentionView view, RemovalObservation observed);
    }
}
