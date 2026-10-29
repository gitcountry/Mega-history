// ◆ The capture case's initially valid grant; a known loss can make subsequent observations stale.
using System;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    internal sealed class ValidAuthority : IAuthorityRead
    {
        internal bool IsStale { get; set; }
        public ReadAuthorityResult ReadAuthority(ReadAuthorityRequest request, CancellationToken cancellation)
        {
            return new ReadAuthorityResult(AuthorityReadStatus.Found, IsStale ? AuthorityStanding.Stale : AuthorityStanding.Valid, 3, AuthorityRefusal.None);
        }

        public TenureAnswer ReadTenure(ReadTenureRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("capture reads no tenure");
        }
    }
}
