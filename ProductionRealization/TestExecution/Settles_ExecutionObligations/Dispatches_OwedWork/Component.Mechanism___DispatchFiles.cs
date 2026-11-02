//◆ Observe execution folders and hold only the configured native Run and Waiter exclusions.
//◆ Best-known arts: bounded streaming enumeration; owned native handles; explicit close.
//◇ Minimal sufficiency: two concrete exclusions and ordinary directories replace a durable work tracker.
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
    internal sealed class DispatchFiles : IExecutionFolders, IWorkerExclusion
    {
        internal DispatchFiles(string exclusionDirectory, TimeProvider time)
        { throw new System.NotImplementedException(); }
        public ExecutionFolderPage Read(StorageRoot root, string after, int maximumItems, MonotonicCut cut,
            CancellationToken cancellation)
        { throw new System.NotImplementedException(); }
        public WorkerExclusionStanding AcquireRun(MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }
        public WorkerExclusionStanding AcquireWaiter(MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }
        public ReaderCloseAnswer CloseRun(MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }
        public ReaderCloseAnswer CloseWaiter(MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }
    }
}
