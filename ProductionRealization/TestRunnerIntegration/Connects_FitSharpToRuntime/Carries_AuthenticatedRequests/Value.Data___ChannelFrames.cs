// ◆ A correlated channel request frame and the reply observation that answers it.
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

    // [Constraint] Answered, OverBound and Undelivered are what a host writes; Disconnected, Expired and Cancelled are
    //   only the client's own local wait or transport outcomes, never received from a host. Answered: the request's
    //   ordinary answer is the payload. OverBound: refused before any dispatch, either locally before the request was
    //   written (its frame exceeds the frame bound) or by the host as Busy (another request was open; never
    //   dispatched); a reply the client could not read after writing is never OverBound. Undelivered: the host cannot
    //   supply the ordinary answer; the request may already have been dispatched and taken effect. It establishes
    //   neither dispatch nor non-dispatch, no success or failure outcome, and no permission to replay the request. It
    //   carries no payload (the host writes none; a received Undelivered with a payload is malformed). Values are
    //   appended only; no existing value is renumbered.
    public enum ChannelReplyStatus { Answered, Disconnected, OverBound, Expired, Cancelled, Undelivered }

    public sealed class ChannelReply
    {
        public ChannelReply(ChannelReplyStatus status, string requestId, ImmutableArray<byte> payload) { Status = status; RequestId = requestId; Payload = payload; }
        public ChannelReplyStatus Status { get; }
        public string RequestId { get; }
        public ImmutableArray<byte> Payload { get; }
    }
}
