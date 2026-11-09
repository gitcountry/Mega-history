//◆ Scope:        Own the existing Run and Waiter exclusions.
//◆ Best-known arts: explicit native resource ownership.
//◇ Minimal sufficiency: no general lock service is introduced.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    internal interface IWorkerExclusion
    {
        //◆ Invariant:
        //◆   Holds:      the two handles are themselves the reservation state: no queue, registry or membership
        //◆               snapshot exists, so a holder is exactly an owner whose handle is open.
        //◆ Meaning:
        //◆   From:       Held
        //◆   Warrants:   this owner's own already open handle, answered without a second native open, so a
        //◆               holder keeps its place across its paced calls until it closes it or its retirement
        //◆               does.
        //◆ Meaning:
        //◆   From:       Busy
        //◆   Warrants:   an actual sharing refusal by a live foreign holder.
        //◆   Excludes:   every other open failure, which is Unavailable.
        //◆ Meaning:
        //◆   From:       Expired, Cancelled, Unavailable
        //◆   Warrants:   an acquisition whose cut ended, or that a closed admission no longer permits,
        //◆               establishes no place: it closes what it opened as its own cleanup. A close that did
        //◆               not end leaves the handle retained and owed instead, never silently discarded.
        WorkerExclusionStanding AcquireRun(MonotonicCut cut, CancellationToken cancellation);
        WorkerExclusionStanding AcquireWaiter(MonotonicCut cut, CancellationToken cancellation);
        ReaderCloseAnswer CloseRun(MonotonicCut cut, CancellationToken cancellation);
        //◆ Meaning:
        //◆   From:       closing a place this owner does not hold
        //◆   Warrants:   Retired, and nothing is touched, so a caller may release its queued place
        //◆               unconditionally once it holds Run.
        ReaderCloseAnswer CloseWaiter(MonotonicCut cut, CancellationToken cancellation);
    }
}
