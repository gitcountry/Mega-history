// ◆ Acquires the exact qualified inputs for the pure readiness rule under one call's cut.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness
{
    public interface IReadinessObservation
    {
        // [Constraint] Complete source qualification precedes summaries and pending details. Every internal call
        //   keeps Cut/cancellation; Scanning must advance and all held cursors are released on every exit. Pending
        //   details are complete at the inventory summary's exact pin, never current replacements. Capacity/fit,
        //   missing knowledge and failed reads cannot establish an empty pending set or successful readiness.
        ReadinessObservation Observe(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation);
    }
}
