// ◆ Controlled authority read for the live-handoff unit: answers ReadTenure per named epoch (any other epoch has the
//   default standing) and records each request and the token it carried; ReadAuthority is never reached.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Binds_LiveHandoff
{
    internal sealed class ScriptedAuthorityRead : IAuthorityRead
    {
        private readonly Dictionary<long, TenureStanding> _byEpoch = new Dictionary<long, TenureStanding>();
        private readonly List<ReadTenureRequest> _requests = new List<ReadTenureRequest>();
        private readonly List<CancellationToken> _tokens = new List<CancellationToken>();

        internal ScriptedAuthorityRead(TenureStanding otherwise) { Otherwise = otherwise; }

        internal TenureStanding Otherwise { get; set; }
        internal long CurrentEpoch { get; set; }
        internal IReadOnlyList<ReadTenureRequest> Requests { get { return _requests; } }
        internal IReadOnlyList<CancellationToken> Tokens { get { return _tokens; } }

        internal void Answer(long epoch, TenureStanding standing) { _byEpoch[epoch] = standing; }

        public TenureAnswer ReadTenure(ReadTenureRequest request, CancellationToken cancellation)
        {
            _requests.Add(request);
            _tokens.Add(cancellation);
            TenureStanding standing;
            if (!_byEpoch.TryGetValue(request.Epoch, out standing)) standing = Otherwise;
            return new TenureAnswer(standing, CurrentEpoch);
        }

        public ReadAuthorityResult ReadAuthority(ReadAuthorityRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("ReadAuthority is not part of the live-handoff unit's protocol");
        }
    }
}
