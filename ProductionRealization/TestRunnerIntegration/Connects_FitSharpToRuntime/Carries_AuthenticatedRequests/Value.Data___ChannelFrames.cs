// ◆ Bounded correlated frames; the first answer for a request id wins.
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    public enum ChannelFrameKind { Activate, Execute, Observe, End, AwaitRelease, Retire }

    // [Constraint] Payload carries the request's typed fields in the existing frame; no field is added by a separate
    //   frame, header or side channel. Request fields exclude every process-local MonotonicCut, token, raw
    //   timestamp, callback or service capability: the server stamps each request's cut once from its own receipt
    //   timestamp and exchange budget, so no sender cut replaces it. An Activate payload carries every other
    //   RunActivationRequest field, the predecessor's ActivationAcknowledged included as an explicit required value,
    //   true or false, in every Activate frame. A payload that lacks a required field, or is truncated before it, is
    //   malformed and is never decoded with a default: a missing acknowledgement never becomes false, because false is
    //   the legitimate unknown value. An Execute payload carries the typed AuthoredLine the same way: its Intent,
    //   WaitIntent and OperationTimeout (present or null) are required values, never defaulted when missing.
    public sealed class ChannelFrame
    {
        public ChannelFrame(ChannelFrameKind kind, string requestId, ImmutableArray<byte> payload) { Kind = kind; RequestId = requestId; Payload = payload; }
        public ChannelFrameKind Kind { get; }
        public string RequestId { get; }
        public ImmutableArray<byte> Payload { get; }
    }

    // [Constraint] Answered and OverBound (Busy refusal) are what a host writes; Disconnected, Expired and Cancelled
    //   are only the client's own local wait or transport outcomes, never received from a host.
    public enum ChannelReplyStatus { Answered, Disconnected, OverBound, Expired, Cancelled }

    // [Constraint] Closed: the transport answered Closed (released, no native operation acting, or no connection made).
    //   Owed: the transport answered Acting within the caller's cut; the transport still releases by itself, and a
    //   later Close observes it.
    public enum ChannelCloseAnswer { Closed, Owed }

    public sealed class ChannelReply
    {
        internal ChannelReply(ChannelReplyStatus status, string requestId, ImmutableArray<byte> payload) { Status = status; RequestId = requestId; Payload = payload; }
        public ChannelReplyStatus Status { get; }
        public string RequestId { get; }
        public ImmutableArray<byte> Payload { get; }
    }
}
