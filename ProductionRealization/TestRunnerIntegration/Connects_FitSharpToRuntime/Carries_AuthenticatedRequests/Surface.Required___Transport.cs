// ◆ An authenticated bounded byte transport; the current choice is named pipes.
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    internal interface ITransport
    {
        TransportOutcome Accept(string endpoint, ProcessRef expectedPeer, string authenticationDigest, MonotonicCut cut, CancellationToken cancellation);
        TransportOutcome Connect(string endpoint, ProcessRef expectedPeer, string credential, MonotonicCut cut, CancellationToken cancellation);
        // [Constraint] Write and Read answer within their own cut and token. A native operation that has not returned
        //   by then stays this Mechanism's own held work on the connection: the Mechanism completes or abandons it and
        //   releases what it holds when it returns, without any later call. No caller owns a thread or handle for it.
        //   Supplied-token cancellation only requests completion: its registration performs short nonblocking
        //   notification, never waits, invokes user work or runs native completion/disposal on the cancelling thread.
        //   Registration/setup and their cleanup remain owned by this Mechanism; a failed notification is not completed
        //   native work, and Close still establishes the actual join.
        TransportOutcome Write(ImmutableArray<byte> frame, MonotonicCut cut, CancellationToken cancellation);
        TransportRead Read(int maxFrameBytes, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] the exit of the connection Accept or Connect issued, on this same port. The first call stops
        //   admission (a later Read or Write answers Disconnected) and asks any held native operation to complete as
        //   Disconnected; the Mechanism releases the handle by itself as soon as no native operation acts. Each call,
        //   idempotent, then observes within the caller's own cut and token: Closed once the handle is released and no
        //   native operation, pending setup, callback or cleanup acts (also when no connection was made), otherwise
        //   Acting. It never answers Closed while a native operation may still act; a native operation the platform
        //   never completes stays Acting and visible, with no stall exception.
        TransportCloseStatus Close(MonotonicCut cut, CancellationToken cancellation);
    }

    internal enum TransportCloseStatus { Closed, Acting }

    internal enum TransportStatus { Done, Disconnected, Refused, OverBound, Expired }

    internal sealed class TransportOutcome
    {
        internal TransportOutcome(TransportStatus status, int peerPid) { Status = status; PeerPid = peerPid; }
        internal TransportStatus Status { get; }
        internal int PeerPid { get; }
    }

    internal sealed class TransportRead
    {
        internal TransportRead(TransportStatus status, byte[] frame) { Status = status; Frame = frame; }
        internal TransportStatus Status { get; }
        internal byte[] Frame { get; }
    }
}
