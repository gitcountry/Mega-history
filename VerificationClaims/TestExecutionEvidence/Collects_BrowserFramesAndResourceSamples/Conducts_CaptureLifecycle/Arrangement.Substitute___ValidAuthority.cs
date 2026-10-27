// ◆ The single-writer authority as capture's lifecycle cases need it: the case's grant reads Valid.
using System;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    internal sealed class ValidAuthority : IAuthorityRead
    {
        public ReadAuthorityResult ReadAuthority(ReadAuthorityRequest request, CancellationToken cancellation)
        {
            return new ReadAuthorityResult(AuthorityReadStatus.Found, AuthorityStanding.Valid, 3, AuthorityRefusal.None);
        }

        public TenureAnswer ReadTenure(ReadTenureRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("capture reads no tenure");
        }
    }
}
