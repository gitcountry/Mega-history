// ◆ Construction surface of unit Derives_ExecutionReadiness (box Serves_ReviewReads): inert wiring of its own
//   components and Adapters.
using System;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness
{
    // [Constraint] used only by Serves_ReviewReads's box composition (boundary guard MEGA003); each call builds new
    //   instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the readiness rules.
        public static IReadinessRules Create()
        {
            return new ReadinessRules();
        }
    }
}
