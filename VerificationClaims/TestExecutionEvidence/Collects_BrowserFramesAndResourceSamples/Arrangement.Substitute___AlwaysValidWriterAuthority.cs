//◆ The single-writer authority as capture sees it in these cases: the case's grant is Valid and every temporary file
//◆  operation is admitted with a tail it can dispose.
using System;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    internal sealed class AlwaysValidWriterAuthority : IAuthorityRead, IExecutionWriteTail
    {
        public ReadAuthorityResult ReadAuthority(ReadAuthorityRequest request, CancellationToken cancellation)
        {
            return new ReadAuthorityResult(AuthorityReadStatus.Found, AuthorityStanding.Valid, CaptureValues.Epoch, AuthorityRefusal.None);
        }

        public TenureAnswer ReadTenure(ReadTenureRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("capture reads no tenure");
        }

        public BeginTailStatus BeginTail(BeginTailRequest request, out IWriteTail tail)
        {
            tail = new Tail();
            return BeginTailStatus.Admitted;
        }

        private sealed class Tail : IWriteTail
        {
            public void Dispose() { }
        }
    }
}
