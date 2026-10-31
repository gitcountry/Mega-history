//◆ Supplies scripted issuance for contained-browser native cooperation, without a real Record contributor.
//◆ Best-known arts: narrow contributing-owner isolation; explicit test-double scope.
//◇ Minimal sufficiency: One monotonically numbered answer needs no grant, request ledger or durable Record fixture.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.Tests.CooperationGuarantees
{
    internal sealed class IssuingAuthorization : IEffectAuthorization
    {
        private int _revisions;

        public IssueAnswer Issue(CommandReference command, OperationBinding operation, string attemptId,
            EffectReason reason, string justification, MonotonicCut cut, CancellationToken cancellation)
        {
            return new IssueAnswer(IssueStatus.FreshIssued,
                new EffectIssuance(attemptId, reason, justification, Interlocked.Increment(ref _revisions)), null, null);
        }
    }
}