// ◆ The only permission to remove an encoding-owned input; the store Adapter performs the delete.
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
        RetentionDecision Decide(RetentionView view, JobRef job, EvidenceReference verifiedOutput, ImmutableArray<EvidenceReference> inputs);

        // [Constraint] Precondition: InventoryCommitter supplies only the store Adapter's own definitive absence
        //   observation, either initial AlreadyAbsent or Committed after delete and re-read under DeletePayload's
        //   constraint. Only Absent confirms removal; an unknown or failed probe never does. Real-platform proof
        //   belongs to that Adapter.
        RetentionDecision ConfirmDeletion(RetentionView view, RemovalObservation observed);
    }
}
