// ◆ Construction surface of unit Derives_ReviewFoundation (box Publishes_SealedReviewBundles): inert wiring of its own
//   components and Adapters.
using System;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation
{
    // [Constraint] used only by Publishes_SealedReviewBundles's box composition, its own unit test and the unit test of
    //   Copies_SealedSource through Create, whose every offer that unit's factory receives (boundary guard MEGA003);
    //   each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the projection rules.
        public static IProjectionRules Create()
        {
            return new ProjectionRules();
        }
    }
}
