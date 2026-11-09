//◆ Scope:        Observe actual qualification-reader and native-decoder retirement.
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

        //◆ Meaning:
        //◆   From:       Retired.
        //◆   Warrants:   Any held decode has returned and its native context was torn down on its own thread.
        //◆   Excludes:   Treating an earlier Owed answer as completion without an observed join.

        //◆ Meaning:
        //◆   From:       Owed.
        //◆   Warrants:   A decode still acts after the caller's bounded observation.

        //◆ Meaning:
        //◆   From:       Expired.
        //◆   Warrants:   The cut lapsed before Owed or Retired could be established.

        //◆ Meaning:
        //◆   From:       Failed.
        //◆   Warrants:   The decode owner joined and an unsuccessful release left native custody held.

        //◆ Duty:
        //◆   When:       A caller repeats retirement after Failed.
        //◆   Actor:      The qualification owner.
        //◆   Do:         Check the fresh cut and token before reporting Failed again.

        //◆ Duty:
        //◆   When:       A caller repeats retirement after Owed.
        //◆   Actor:      The qualification owner.
        //◆   Do:         Report Retired once the held decode returns and teardown completes.

        //◆ Meaning:
        //◆   From:       Observed retirement outcomes.
        //◆   Warrants:   They describe custody at the bounded observation.
        //◆   Excludes:   Whether a real platform decode can remain stuck permanently.
        QualificationRetirement Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
