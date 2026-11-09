//◆ Scope:        Construct the final wait over the same read-only review capability.
//◆ Best-known arts: dependency inversion; construction without effects.
//◇ Minimal sufficiency: one owned pause and one observer replace a monitor service.
using System;
namespace Mega.TestExecutionReview.Serves_ReviewReads.Waits_ForFinalReadiness
{
    public static class UnitFactory
    {
        public static void Create(IReviewRead review, TimeProvider time,
            out IFinalWait wait, out IReviewRetirement retirement)
        {
            BoundedFinalWait bounded = new BoundedFinalWait(review, new PollPause(time), time);
            wait = bounded;
            retirement = bounded;
        }
    }
}
