// ◆ Reads of accepted invocations: one activation, or bounded catalog pages.
using System.Threading;

namespace Mega.TestExecution.Maintains_ExecutionRecord
{
    public interface IInvocationRead
    {
        // [Constraint] ReadActivation [REQ-001, REQ-033]: Answer the frozen activation and its meaning digest from the
        //   history record (IExecutionRead), authenticating an asserted digest against it; never resolve current
        //   policy, write or repair. A Changing read is repeated within the request's cut, because the frozen
        //   activation section never changes; still Changing at the cut answers Expired.
        ReadActivationResult ReadActivation(ReadActivationRequest request, CancellationToken cancellation);

        // [Constraint] EnumerateExecutions [REQ-013, REQ-001]: Page accepted invocations in ordinal binding-key order
        //   with a continuation bound to root, selector and limits; Partial discloses each damaged key and never
        //   completes a traversal. TraversalComplete states only that this observed traversal ran from the first key to
        //   the end of its listings without a fault; an invocation activated meanwhile may be absent, and no count is
        //   evidence. Every committed activation is indexed before its freeze; an entry with no frozen activation is
        //   listed too, its absent history unresolved.
        EnumerateResult EnumerateExecutions(EnumerateRequest request, CancellationToken cancellation);
    }
}
