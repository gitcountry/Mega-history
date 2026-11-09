//◆ Scope: Own the existing Run and Waiter exclusions.
//◆ Best-known arts: explicit native resource ownership.
//◇ Minimal sufficiency: no general lock service is introduced.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    internal interface IWorkerExclusion
    {
        //◆ Invariant:    the two handles are themselves the reservation state: no queue, registry or membership
        //◆               snapshot exists, so a holder is exactly an owner whose handle is open.
        //◆ BoundInference:
        //◆   From:       Held
        //◆   Warrants:   this owner's own already open handle, answered without a second native open, so a
        //◆               holder keeps its place across its paced calls until it closes it or its retirement
        //◆               does.
        //◆ BoundInference:
        //◆   From:       Busy
        //◆   Warrants:   A foreign holder caused an actual sharing refusal. Any other open failure is Unavailable.
        //◆ BoundInference:
        //◆   From:       Expired, Cancelled, Unavailable
        //◆   Warrants:   No place was issued. If the acquisition opened a handle, its owner must close it.
        //◆               An unobserved close leaves the handle retained and owed.
        WorkerExclusionStanding AcquireRun(MonotonicCut cut, CancellationToken cancellation);
        WorkerExclusionStanding AcquireWaiter(MonotonicCut cut, CancellationToken cancellation);
        ReaderCloseAnswer CloseRun(MonotonicCut cut, CancellationToken cancellation);
        //◆ BoundInference:
        //◆   From:       closing a place this owner does not hold
        //◆   Warrants:   Retired, and nothing is touched, so a caller may release its queued place
        //◆               unconditionally once it holds Run.
        ReaderCloseAnswer CloseWaiter(MonotonicCut cut, CancellationToken cancellation);
    }
}
