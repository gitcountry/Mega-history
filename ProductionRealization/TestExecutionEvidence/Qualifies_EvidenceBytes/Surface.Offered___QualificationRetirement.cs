//◆ Scope: Observe actual qualification-reader and native-decoder retirement.
//◆ Best-known arts: resource ownership; explicit shutdown.
//◇ Minimal sufficiency: one retirement prevents timed-out native work becoming false cleanup.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes
{
    public interface IQualificationRetirement
    {
        //◆ Duty:
        //◆   Actor:      The qualification owner.
        //◆   Do:         Prevent every new decode from starting from the first retirement call. Later qualification
        //◆               calls answer Unavailable.
        //◆ BoundInference:
        //◆   From:       Retired.
        //◆   Warrants:   Any held decode has returned and its native context was torn down on its own thread.
        //◆ BoundInference:
        //◆   From:       Owed.
        //◆   Warrants:   This bounded observation delivered neither Retired nor Failed.
        //◆   LeavesOpen: Whether the owner still acts or has already joined.
        //◆ BoundInference:
        //◆   From:       Expired.
        //◆   Warrants:   The elapsed cut controls delivery. This call reports neither Retired nor Failed.
        //◆   LeavesOpen: Whether the owner has physically retired.
        //◆ BoundInference:
        //◆   From:       Failed.
        //◆   Warrants:   The decode owner joined and an unsuccessful release left native custody held.
        //◆ Duty:
        //◆   When:       A caller repeats retirement after Failed.
        //◆   Actor:      The qualification owner.
        //◆   Do:         Check the fresh cut and token before reporting Failed again.
        //◆ Duty:
        //◆   When:       A caller repeats retirement after Owed.
        //◆   Actor:      The qualification owner.
        //◆   Do:         With an admitted observation, report Retired once the owner joins after clean teardown.
        //◆ BoundInference:
        //◆   From:       Observed retirement outcomes.
        //◆   Warrants:   They describe custody at the bounded observation.
        //◆   LeavesOpen: Whether a real platform decode can remain stuck permanently.
        QualificationRetirement Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
