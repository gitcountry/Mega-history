//◆ Scope: The runner connection's start, loss and stop answers, and the outstanding-request admission facts.
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    internal enum ConnectionStart { Started, AlreadyStarted, Stopped, Failed }

    internal enum ConnectionLossKind { RetireFrame, TransportLost, WriteFailed, PeerOverrun }

    //◆ BoundInference:
    //◆   From:       A connection loss.
    //◆   Warrants:   One definitive peer-channel end at the receipt timestamp of the revealing frame or failed
    //◆               operation.
    internal sealed class ConnectionLoss
    {
        internal ConnectionLoss(ConnectionLossKind kind, long receiptTimestamp) { Kind = kind; ReceiptTimestamp = receiptTimestamp; }
        internal ConnectionLossKind Kind { get; }
        internal long ReceiptTimestamp { get; }
    }

    //◆ BoundInference:
    //◆   From:       The stop answer's named work.
    //◆   Warrants:   Setup identifies pending Start or resource publication. Cancellation identifies source, control or
    //◆               disposal work still acting. None means the whole connection joined.
    internal enum ConnectionActivity { None, Reader, Dispatch, Writer, Transport, Setup, Cancellation }

    internal sealed class ConnectionStop
    {
        internal ConnectionStop(bool joined, ConnectionActivity acting) { Joined = joined; Acting = acting; }
        internal bool Joined { get; }
        internal ConnectionActivity Acting { get; }
    }

    //◆ BoundInference:
    //◆   From:       An admission result.
    //◆   Warrants:   Admitted opens this ID. Busy reports another open request and is refused before dispatch as
    //◆               OverBound. Closed reports closure after loss or retirement. Full means the fixed queue could not
    //◆               take even the refusal.
    internal enum RequestAdmission { Admitted, Busy, Closed, Full }

    //◆ BoundInference:
    //◆   From:       A first-answer admission result.
    //◆   Warrants:   First queued this winner with its own cut. AlreadyAnswered means another answer won for the ID.
    //◆               NoOutstanding means no request with the ID is open. ChannelGone means admission closed after
    //◆               peer-channel loss.
    internal enum AnswerAdmission { First, AlreadyAnswered, NoOutstanding, ChannelGone }

    //◆ Invariant:    The stored cut governs this queued answer's write.
    internal sealed class QueuedReply
    {
        internal QueuedReply(ChannelReply reply, MonotonicCut cut) { Reply = reply; Cut = cut; }
        internal ChannelReply Reply { get; }
        internal MonotonicCut Cut { get; }
    }
}
