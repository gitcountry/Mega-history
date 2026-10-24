// ◆ Bounded correlated frames; the first answer for a request id wins.
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    public enum ChannelFrameKind { Activate, Execute, Observe, End, AwaitRelease, Retire }

    public sealed class ChannelFrame
    {
        public ChannelFrame(ChannelFrameKind kind, string requestId, ImmutableArray<byte> payload) { Kind = kind; RequestId = requestId; Payload = payload; }
        public ChannelFrameKind Kind { get; }
        public string RequestId { get; }
        public ImmutableArray<byte> Payload { get; }
    }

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
