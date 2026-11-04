//◆ Authenticates exact peers and carries bounded byte frames.
//◆ Best-known arts: authenticated IPC; owned transport lifetime.
//◇ Minimal sufficiency: one transport connection; no broker or routing service.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    internal interface ITransport
    {
        //◆ One connection per transport, made once by Accept (host) or Connect (fixture) within its cut and
        //◆  token. Done only when the peer's exact process identity (PID and start time) equals expectedPeer and the
        //◆  fixture's credential matched the host's authenticationDigest; each side checks the other's identity before
        //◆  any credential byte moves, so a credential reaches only the expected host. A mismatch answers Refused; an
        //◆  identity or credential that could not be established is never Done. Reads and Writes need a Done
        //◆  connection; setup a cut left unfinished stays held until Close.
        TransportOutcome Accept(string endpoint, ProcessRef expectedPeer, string authenticationDigest, MonotonicCut cut, CancellationToken cancellation);
        TransportOutcome Connect(string endpoint, ProcessRef expectedPeer, string credential, MonotonicCut cut, CancellationToken cancellation);
        //◆ Write and Read answer within their own cut and token. A native operation that has not returned
        //◆  by then stays this Mechanism's own held work on the connection: the Mechanism completes or abandons it and
        //◆  releases what it holds when it returns, without any later call. No caller owns a thread or handle for it.
        //◆  Supplied-token cancellation only requests completion: its registration performs short nonblocking
        //◆  notification, never waits, invokes user work or runs native completion/disposal on the cancelling thread.
        //◆  Registration/setup and their cleanup remain owned by this Mechanism; a failed notification is not completed
        //◆  native work, and Close still establishes the actual join.
        //◆ Frames keep their boundaries across held work: a later Write starts only after an earlier held
        //◆  write has completed, and a later Read resumes a held read's partial frame, so an Expired operation loses
        //◆  or interleaves no byte. A frame longer than Read's maxFrameBytes answers OverBound; an operation the
        //◆  caller's token ended, a peer end or any failed native operation answers Disconnected. Either ends the
        //◆  connection's admission (later Reads and Writes answer Disconnected); a lapsed cut answers Expired first.
        //◆  A missing (default) frame is refused (Refused) before anything is submitted.
        //◆ Precondition: one caller at a time per direction.
        TransportOutcome Write(ImmutableArray<byte> frame, MonotonicCut cut, CancellationToken cancellation);
        TransportRead Read(int maxFrameBytes, MonotonicCut cut, CancellationToken cancellation);

        //◆ the exit of the connection Accept or Connect issued, on this same port. The first call stops
        //◆  admission (a later Read or Write answers Disconnected) and asks any held native operation to complete as
        //◆  Disconnected; the Mechanism releases the handle by itself as soon as no native operation acts. Each call,
        //◆  idempotent, then observes within the caller's own cut and token: Closed once the handle is released and no
        //◆  native operation, pending setup, callback or cleanup acts (also when no connection was made), otherwise
        //◆  Acting. It never answers Closed while a native operation may still act; a native operation the platform
        //◆  never completes stays Acting and visible, with no stall exception.
        TransportCloseStatus Close(MonotonicCut cut, CancellationToken cancellation);

        //◆ False means exit is unproven. A signaled authenticated peer can have unknown exit time.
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
