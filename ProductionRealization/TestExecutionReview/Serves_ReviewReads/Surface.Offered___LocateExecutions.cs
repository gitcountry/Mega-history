// ◆ Bounded location by Mega id or external references.
using System.Threading;

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public interface ILocateExecutions
    {
        // [Constraint] LocateExecutions [REQ-013, REQ-008]: Page executions by Mega id or external references with each
        //   one's readiness; disclose Partial with each damaged catalog key (DamagedKeys); Unknown only when a complete
        //   clean traversal (TraversalComplete) observed no match. An execution activated during the traversal may be
        //   absent from it; a filtered page never claims the whole case.
        LocateAnswer LocateExecutions(LocateRequest request, CancellationToken cancellation);
    }
}
