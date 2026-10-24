// ◆ Real Windows exclusion and epoch-file mechanics only; authority decisions belong to WriteAuthority.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority
{
    // [Constraint] The exclusion belongs to the execution across activations. Epoch/fence changes are a separate
    //   persisted operation. Take/Release/Probe answers are owned by IAuthorityStore.
    // [Constraint] A lock path is a full path without a trailing separator, except a volume root, which keeps its
    //   separator: on .NET Framework "D:" is drive-relative, so Path.Combine("D:", ...) would resolve under the
    //   process's current directory on that drive.
    internal sealed class AuthorityStore : IAuthorityStore
    {
        internal AuthorityStore(StorageRoot root,TimeProvider time) { throw new NotImplementedException(); }
        public ExclusionOutcome TakeExclusion(ExecutionBinding binding,MonotonicCut cut,CancellationToken cancellation) { throw new NotImplementedException(); }
        public ExclusionOutcome ReleaseExclusion(ExecutionBinding binding,MonotonicCut cut,CancellationToken cancellation) { throw new NotImplementedException(); }
        public ExclusionOutcome ProbeExclusion(ExecutionBinding binding,MonotonicCut cut,CancellationToken cancellation) { throw new NotImplementedException(); }
        public EpochRead ReadEpoch(ExecutionBinding binding,MonotonicCut cut,CancellationToken cancellation) { throw new NotImplementedException(); }
        public EpochWrite WriteEpoch(ExecutionBinding binding,long epoch,string fence,long expectedEpoch,MonotonicCut cut,CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
