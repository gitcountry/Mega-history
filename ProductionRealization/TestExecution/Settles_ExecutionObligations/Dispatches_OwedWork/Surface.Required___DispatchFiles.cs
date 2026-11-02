//◆ Read ordinary execution folders and own the existing Run and Waiter exclusions.
//◆ Best-known arts: bounded enumeration; explicit native resource ownership; partial observation disclosure.
//◇ Minimal sufficiency: no catalog, mutable membership snapshot or general lock service is introduced.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    internal interface IExecutionFolders
    {
        //◆ One bounded ordinal page of the root's own execution folders, strictly after the cursor. A child
        //◆  whose name begins with a dot is in the reserved private namespace that no execution identity may
        //◆  occupy, so it is omitted here rather than observed and then refused downstream; nothing else is
        //◆  filtered, so a malformed folder stays visible as the disclosed read it is. The page states its own
        //◆  completeness and discloses any read it could not trust, and never invents an empty listing.
        ExecutionFolderPage Read(StorageRoot root, string after, int maximumItems, MonotonicCut cut,
            CancellationToken cancellation);
    }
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
