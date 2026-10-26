// ◆ The channel's one typed payload codec: each request's and reply's semantic fields to and from the opaque payload
//   bytes a ChannelFrame or ChannelReply carries.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_LiveExecution;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    // [Constraint] Wire version 1. A payload is the version byte, one payload tag byte, then that tag's fields in their
    //   declared order, nothing after them. Request tags: 1 Activate, 2 Execute, 3 End, 4 AwaitRelease. Reply tags: 129
    //   ActivationAnswer, 130 LineAnswer, 131 EndAnswer, 132 ReleaseAnswer (Result replies) and 144 TimeoutNotice (the
    //   one Timeout reply). Field encodings: a string is an int32 little-endian count of UTF-16 code units (-1 for null)
    //   and those units; a string list an int32 count (-1 for missing, distinct from empty) and its strings; a
    //   nullable value one presence byte (0 absent, 1 present) and then the value; a bool one byte, 0 or 1; an enum an
    //   int32 within its declared members; an int32 or int64 little-endian; a TimeSpan its int64 ticks; a
    //   DateTimeOffset its int64 ticks and int64 offset ticks (whole minutes within +-14 h). Fields follow each Value's
    //   constructor parameter order (Cut and RequestId excepted), and a nested Value of class type is a nullable value.
    //   Observe and Retire frames have no payload in version 1.
    // [Constraint] Decoding answers null (malformed: never dispatched, never decoded with a default) for another
    //   version, another tag, a missing or truncated field, an invalid bool, enum, count or offset, or trailing bytes.
    //   No process-local MonotonicCut, TimeProvider timestamp, token, callback or capability is ever encoded: a
    //   request's cut and request id are not on the wire (the request id is the frame's own; the receiving server
    //   supplies the cut it stamped at that frame's receipt).
    public interface IPayloadCodec
    {
        // [Constraint] every RunActivationRequest field except Cut, Predecessor's ActivationAcknowledged an explicit
        //   bool; decoding takes the receiver's own cut.
        ImmutableArray<byte> EncodeActivate(RunActivationRequest request);
        RunActivationRequest DecodeActivate(ImmutableArray<byte> payload, MonotonicCut cut);

        // [Constraint] Binding and the whole AuthoredLine (Intent, WaitIntent and OperationTimeout present or null
        //   included); RequestId is the frame's.
        ImmutableArray<byte> EncodeExecute(ExecuteRequest request);
        ExecuteRequest DecodeExecute(ImmutableArray<byte> payload, string requestId);

        // [Constraint] Binding only; RequestId is the frame's and Cut the receiver's.
        ImmutableArray<byte> EncodeEnd(EndRequest request);
        EndRequest DecodeEnd(ImmutableArray<byte> payload, string requestId, MonotonicCut cut);

        // [Constraint] Binding and TerminalIdentity; Cut is the receiver's.
        ImmutableArray<byte> EncodeAwaitRelease(AwaitReleaseRequest request);
        AwaitReleaseRequest DecodeAwaitRelease(ImmutableArray<byte> payload, MonotonicCut cut);

        // [Constraint] The reply discriminator: Result for a ChannelReply payload that answers its request with that
        //   request's own answer type, Timeout for the timeout notice that answered it first; null when the payload is
        //   not a well-formed reply of this version.
        ReplyPayloadKind? ReplyKindOf(ImmutableArray<byte> payload);

        ImmutableArray<byte> EncodeActivationAnswer(RunActivationAnswer answer);
        RunActivationAnswer DecodeActivationAnswer(ImmutableArray<byte> payload);

        // [Constraint] LineStatus by its exact declared value, Unestablished included; Terminal present or null.
        ImmutableArray<byte> EncodeLineAnswer(LineAnswer answer);
        LineAnswer DecodeLineAnswer(ImmutableArray<byte> payload);

        ImmutableArray<byte> EncodeEndAnswer(EndAnswer answer);
        EndAnswer DecodeEndAnswer(ImmutableArray<byte> payload);

        ImmutableArray<byte> EncodeReleaseAnswer(ReleaseAnswer answer);
        ReleaseAnswer DecodeReleaseAnswer(ImmutableArray<byte> payload);

        // [Constraint] the timeout notice that answers whichever request is open, carried as its own Timeout reply.
        ImmutableArray<byte> EncodeTimeout(TimeoutNotice notice);
        TimeoutNotice DecodeTimeout(ImmutableArray<byte> payload);
    }
}
