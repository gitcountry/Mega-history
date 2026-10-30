//◆ Inert wiring of the pure review-foundation projection rules.
using System;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation
{
    //◆ used only by Publishes_SealedReviewBundles's box composition or this unit's own unit test
    //◆  (boundary guard MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        public static IProjectionRules Create()
        {
            return new ProjectionRules();
        }
    }
}
