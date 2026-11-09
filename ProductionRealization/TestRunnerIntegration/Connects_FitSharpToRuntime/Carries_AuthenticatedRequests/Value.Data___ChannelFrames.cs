//◆ Scope:        A correlated channel request frame and the reply observation that answers it.
using System.Collections.Immutable;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    public enum ChannelFrameKind { Activate, Execute, Observe, End, AwaitRelease, Retire }

    //◆ Scope:
    //◆   Owns:       A correlated envelope with the typed payload defined by IPayloadCodec.
    //◆   Excludes:   A separate frame, header or side channel for typed request fields.
    public sealed class ChannelFrame
    {
        public ChannelFrame(ChannelFrameKind kind, string requestId, ImmutableArray<byte> payload) { Kind = kind; RequestId = requestId; Payload = payload; }
        public ChannelFrameKind Kind { get; }
        public string RequestId { get; }
        public ImmutableArray<byte> Payload { get; }
    }

    //◆ Invariant:    A host emits Answered, OverBound or Undelivered. Disconnected, Expired and Cancelled are local
    //◆               client observations. Append wire status values without renumbering existing ones.

    //◆ Meaning:
    //◆   From:       Answered.
    //◆   Warrants:   The host supplied the payload as its reply.

    //◆ Meaning:
    //◆   From:       OverBound.
    //◆   Warrants:   The request was refused before dispatch. Either its frame exceeded the local bound before writing
    //◆               or the host answered Busy while another request was open.
    //◆   Excludes:   An unreadable reply after the request was written.

    //◆ Meaning:
    //◆   From:       Undelivered with absent payload.
    //◆   Warrants:   The host could not supply the ordinary reply.
    //◆   Excludes:   Whether the request ran or took effect, any outcome, or permission to replay. A payload on
    //◆               Undelivered is malformed.
    public enum ChannelReplyStatus { Answered, Disconnected, OverBound, Expired, Cancelled, Undelivered }

    public sealed class ChannelReply
    {
        public ChannelReply(ChannelReplyStatus status, string requestId, ImmutableArray<byte> payload) { Status = status; RequestId = requestId; Payload = payload; }
        public ChannelReplyStatus Status { get; }
        public string RequestId { get; }
        public ImmutableArray<byte> Payload { get; }
    }
}
