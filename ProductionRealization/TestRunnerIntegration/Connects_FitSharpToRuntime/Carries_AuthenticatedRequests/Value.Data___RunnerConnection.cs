// ◆ The runner connection's start, loss and stop answers, and the outstanding-request admission facts.
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    internal enum ConnectionStart { Started, AlreadyStarted, Stopped, Failed }

    internal enum ConnectionLossKind { RetireFrame, TransportLost, WriteFailed, PeerOverrun }

    // [Constraint] one definitive end of the peer's channel, with the receipt timestamp of the frame or failed
    //   operation that showed it.
    internal sealed class ConnectionLoss
    {
        internal ConnectionLoss(ConnectionLossKind kind, long receiptTimestamp) { Kind = kind; ReceiptTimestamp = receiptTimestamp; }
        internal ConnectionLossKind Kind { get; }
        internal long ReceiptTimestamp { get; }
    }

    // [Constraint] Setup is pending Start/resource publication; Cancellation is in-flight source/control/disposal work.
    //   These name actual joined work, not synthetic reader/transport counts. None only when the whole connection
    //   joined.
    internal enum ConnectionActivity { None, Reader, Dispatch, Writer, Transport, Setup, Cancellation }

    internal sealed class ConnectionStop
    {
        internal ConnectionStop(bool joined, ConnectionActivity acting) { Joined = joined; Acting = acting; }
        internal bool Joined { get; }
        internal ConnectionActivity Acting { get; }
    }

    // [Constraint] Admitted: this id is now the one open request. Busy: another request is open (answered OverBound,
    //   never dispatched). Closed: admission is closed after a loss or retirement. Full: the fixed send queue cannot
    //   take even the refusal (a peer overrun).
    internal enum RequestAdmission { Admitted, Busy, Closed, Full }

    // [Constraint] First: this answer won and is queued with its own cut. AlreadyAnswered: another answer for the id
    //   won first. NoOutstanding: no request with that id is open. ChannelGone: admission closed after the peer's
    //   channel ended.
    internal enum AnswerAdmission { First, AlreadyAnswered, NoOutstanding, ChannelGone }

    // [Constraint] one queued answer and the cut its write must meet (the request's cut, or the timeout answer's own).
    internal sealed class QueuedReply
    {
        internal QueuedReply(ChannelReply reply, MonotonicCut cut) { Reply = reply; Cut = cut; }
        internal ChannelReply Reply { get; }
        internal MonotonicCut Cut { get; }
    }
}
