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
        ExecutionFolderPage Read(StorageRoot root, string after, int maximumItems, MonotonicCut cut,
            CancellationToken cancellation);
    }
    internal interface IWorkerExclusion
    {
        WorkerExclusionStanding AcquireRun(MonotonicCut cut, CancellationToken cancellation);
        WorkerExclusionStanding AcquireWaiter(MonotonicCut cut, CancellationToken cancellation);
        ReaderCloseAnswer CloseRun(MonotonicCut cut, CancellationToken cancellation);
        ReaderCloseAnswer CloseWaiter(MonotonicCut cut, CancellationToken cancellation);
    }
}
