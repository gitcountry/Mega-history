//◆ Construct the final wait over the same read-only review capability.
//◆ Best-known arts: dependency inversion; construction without effects.
//◇ Minimal sufficiency: one owned pause and one observer replace a monitor service.
using System;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
namespace Mega.TestExecutionReview.Serves_ReviewReads.Waits_ForFinalReadiness
{
    public static class UnitFactory
    {
        //◆ One pause owner per unit: the wait and its retirement are the same instance, so closing the wait and
        //◆ joining that owner's pause activity cannot drift apart.
        public static void Create(IReviewRead review, TimeProvider time,
            out IFinalWait wait, out IReviewRetirement retirement)
        {
            BoundedFinalWait bounded = new BoundedFinalWait(review, new PollPause(time), time);
            wait = bounded;
            retirement = bounded;
        }
    }
}
