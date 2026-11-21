//◆ Scope: Authenticates exact peers and carries bounded byte frames.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    internal interface ITransport
    {
        //◆ Duty:
        //◆   Actor:      Transport.
        //◆   Do:         Make one connection by Accept or Connect under the caller's cut and token. On each side
        //◆               establish the expected PID and start time before credential bytes move. Keep unfinished setup
        //◆               owned until Close.
        //◆ BoundInference:
        //◆   From:       Done from Accept or Connect.
        //◆   Warrants:   The exact peer identity and credential digest matched. An observed identity or credential
        //◆               mismatch of the connected peer yields Refused. Unproven identity or credential cannot
        //◆               yield Done.
        TransportOutcome Accept(string endpoint, ProcessRef expectedPeer, string authenticationDigest, MonotonicCut cut, CancellationToken cancellation);
        TransportOutcome Connect(string endpoint, ProcessRef expectedPeer, string credential, MonotonicCut cut, CancellationToken cancellation);
        //◆ Precondition: A Done connection and at most one caller per direction.
        //◆ Duty:
        //◆   Actor:      Transport.
        //◆   Do:         Answer reads and writes within their cuts and tokens while keeping any unfinished native work
        //◆               and its eventual release. Cancellation registration only notifies and does not run native
        //◆               completion, disposal, waiting or caller work.
        //◆ Invariant:    Resume a held partial read before another frame, and finish a held write before starting a
        //◆               later one. Expired leaves the held frame intact and does not establish non-delivery: a write
        //◆               may already have fully completed. A read beyond maxFrameBytes reports OverBound. A default
        //◆               write frame is refused before native submission.
        //◆ BoundInference:
        //◆   From:       A cancelled operation, peer end or failed native operation.
        //◆   Warrants:   Disconnected closes admission. An elapsed cut takes precedence as Expired.
        TransportOutcome Write(ImmutableArray<byte> frame, MonotonicCut cut, CancellationToken cancellation);
        TransportRead Read(int maxFrameBytes, MonotonicCut cut, CancellationToken cancellation);

        //◆ Duty:
        //◆   Actor:      Transport.
        //◆   Do:         Close admission and ask held native work to end. Release the handle once nothing acts. Each
        //◆               Close observes under its own cut and token and later read or write answers Disconnected.
        //◆ BoundInference:
        //◆   From:       Closed.
        //◆   Warrants:   The handle is released or none was acquired, and native work, setup, callbacks and cleanup
        //◆               have joined.
        //◆ BoundInference:
        //◆   From:       Acting.
        //◆   Warrants:   The actual join is still owed, including when a platform operation never completes.
        TransportCloseStatus Close(MonotonicCut cut, CancellationToken cancellation);

        //◆ BoundInference:
        //◆   From:       TryReadPeerExit.
        //◆   Warrants:   True means the exact peer's handle signaled exit. False supplies no exit evidence.
        //◆   LeavesOpen: The exit time when the platform supplies none.
        bool TryReadPeerExit(out DateTimeOffset? exitTime, uint waitMilliseconds = 0);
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
