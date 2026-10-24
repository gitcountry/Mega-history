// ◆ Named-pipe transport with exact peer process identity; decides nothing.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    internal sealed class NamedPipeTransport : ITransport
    {
        internal NamedPipeTransport(TimeProvider time) { throw new NotImplementedException(); }
        public TransportOutcome Accept(string endpoint, ProcessRef expectedPeer, string authenticationDigest, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public TransportOutcome Connect(string endpoint, ProcessRef expectedPeer, string credential, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public TransportOutcome Write(ImmutableArray<byte> frame, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public TransportRead Read(int maxFrameBytes, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public TransportCloseStatus Close(MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
