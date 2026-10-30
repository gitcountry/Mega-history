//◆ Inert wiring of the pure readiness rules and their separate acquisition course.
using System;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness
{
    //◆ used only by Serves_ReviewReads's box composition or this unit's own unit test
    //◆  (boundary guard MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        public static IReadinessRules Create()
        {
            return new ReadinessRules();
        }

        //◆ the concrete acquisition course, distinct from its pure rules, with mandatory matching source
        //◆  transfer ceilings and this unit's own finite reservation. Encoded budgets establish no decoded ceiling.
        public static IReadinessObservation CreateObserver(IExecutionRead history, IEvidenceRead evidence,
            IPublicationRead publication, TimeProvider time, ReviewReadLimits limits)
        {
            return new ReadinessReader(history, evidence, publication, new ReadinessRules(), time, limits);
        }
    }
}
