//◆ Scope: Issue an exact admitted browser effect immediately before its native dispatch.
//◆ Best-known arts: capability segregation; idempotent intent recording; no replay after uncertainty.
//◇ Minimal sufficiency: Browser receives issuance only, without record reads, general writes or writer-grant objects.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public interface IEffectAuthorization
    {
        //◆ Precondition: Match the actual execution binding and operation to this course's accepted admission.
        //◆ BoundInference:
        //◆   From:       FreshIssued after a proved flush.
        //◆   Warrants:   The caller may dispatch this effect under the original cut.
        //◆ BoundInference:
        //◆   From:       Existing or Uncertain.
        //◆   Warrants:   The original issuance or result is preserved where established. No second effect is
        //◆               authorized.
        IssueAnswer Issue(CommandReference command, OperationBinding operation, string attemptId,
            EffectReason reason, string justification,
            MonotonicCut cut, CancellationToken cancellation);
    }
}
