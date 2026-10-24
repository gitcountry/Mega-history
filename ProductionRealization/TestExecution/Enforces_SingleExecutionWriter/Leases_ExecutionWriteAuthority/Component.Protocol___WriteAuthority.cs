// ◆ Grants, release and native-work admission over the ledger and the process-held lock file.
using System;
using System.Threading;

namespace Mega.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority
{
    internal sealed class WriteAuthority : IExecutionAuthority, IAuthorityRead, IExecutionWriteTail
    {
        internal WriteAuthority(IAuthorityStore store, TimeProvider time) { throw new NotImplementedException(); }
        public AcquireResult Acquire(AcquireRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public ReleaseResult Release(ReleaseRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public TenureAnswer ReadTenure(ReadTenureRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public ReadAuthorityResult ReadAuthority(ReadAuthorityRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public BeginTailStatus BeginTail(BeginTailRequest request, out IWriteTail tail) { throw new NotImplementedException(); }
    }
}
