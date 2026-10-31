//◆ Issue an exact admitted browser effect immediately before its native dispatch.
//◆ Best-known arts: capability segregation; idempotent intent recording; no replay after uncertainty.
//◇ Minimal sufficiency: Browser receives issuance only, without record reads, general writes or writer-grant objects.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public interface IEffectAuthorization
    {
        //◆ Match actual execution binding and operation to this course's admission before flushed FreshIssued;
        //◆ a fresh acknowledgement alone permits dispatch under the original cut.
        //◆ Exact retries preserve issuance/result, and Existing or Uncertain never permits a second effect.
        IssueAnswer Issue(CommandReference command, OperationBinding operation, string attemptId,
            EffectReason reason, string justification,
            MonotonicCut cut, CancellationToken cancellation);
    }
}
