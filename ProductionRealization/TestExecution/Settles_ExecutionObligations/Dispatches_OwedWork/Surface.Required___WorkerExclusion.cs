//◆ Own the existing Run and Waiter exclusions.
//◆ Best-known arts: explicit native resource ownership.
//◇ Minimal sufficiency: no general lock service is introduced.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    internal interface IWorkerExclusion
    {
        //◆ The two handles are themselves the reservation state: no queue, registry or membership snapshot
        //◆  exists, so a holder is exactly an owner whose handle is open.
        //◆ Held is answered for this owner's own already open handle without a second native open, so a holder
        //◆  keeps its place across its paced calls until it closes it or its retirement does. Busy is only an
        //◆  actual sharing refusal by a live foreign holder; every other open failure is Unavailable.
        //◆ An acquisition whose cut ended, or that a closed admission no longer permits, establishes no place:
        //◆  it closes what it opened as its own cleanup and answers Expired, Cancelled or Unavailable. A close
        //◆  that did not end leaves the handle retained and owed instead, never silently discarded.
        WorkerExclusionStanding AcquireRun(MonotonicCut cut, CancellationToken cancellation);
        WorkerExclusionStanding AcquireWaiter(MonotonicCut cut, CancellationToken cancellation);
        ReaderCloseAnswer CloseRun(MonotonicCut cut, CancellationToken cancellation);
        //◆ Closing a place this owner does not hold is Retired and touches nothing, so a caller may release its
        //◆  queued place unconditionally once it holds Run.
        ReaderCloseAnswer CloseWaiter(MonotonicCut cut, CancellationToken cancellation);
    }
}
