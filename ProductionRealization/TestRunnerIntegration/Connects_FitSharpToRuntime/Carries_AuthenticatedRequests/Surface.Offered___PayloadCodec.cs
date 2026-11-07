//◆ Maps typed request and reply fields to the channel's opaque payload bytes.
//◆ Best-known arts: explicit wire schema; bounded decoding.
//◇ Minimal sufficiency: one versioned channel schema; no general object serializer.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_LiveExecution;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    //◆ Wire version 6, fixed as written here (a later reordering or extension of a Value's constructor
    //◆  changes nothing on this wire; a new wire needs a new version). A payload is the version byte 6, one tag byte,
    //◆  then exactly that tag's fields below, nothing after them. "?" marks a presence byte (0 absent, 1 present)
    //◆  before a nested value, and "[cond]" a field the grammar itself states the presence of.
    //◆  1 Activate: InvocationId, ExternalReferences?(Run, Test, Attempt), DurationOverridden, Duration,
    //◆    SoftMaximumOverridden, SoftMaximum, Runner?(Process), Predecessor?(Standing, InvocationId,
    //◆    Execution?(Binding), ReportedTerminalIdentity, ActivationAcknowledged, Host?(Process)).
    //◆  2 Execute: Binding?(Binding), Line?(AuthoredId, Row, Command, Intent, WaitIntent, OperationTimeout?(TimeSpan),
    //◆    Target, ProtectedValue, ExpectedValues, Group, Page, OriginalFields, CollectionRowKey,
    //◆    ReadSelection?(Kind, KeyColumn, RowKey, Columns, AttributeName, [Kind is a text probe] ProbeValue,
    //◆    ProbeText), SingleObservationRequested, Match, Negated, ExpectedPatternFlags?(one flag per
    //◆    ExpectedValues entry, no serialized count)). Prior channel versions are refused, never
    //◆    reinterpreted, and a probe text following a non-probe kind is trailing bytes. Intent reaches
    //◆    ReplaceText, which adds no field of its own.
    //◆  3 End: Binding?(Binding). 4 AwaitRelease: Binding?(Binding), TerminalIdentity.
    //◆  129 ActivationAnswer: Status, Binding?(Binding), Policy?(FrozenPolicyKind), Refusal.
    //◆  130 LineAnswer: Status, Message, Continuation, Terminal?(Terminal), Persistence, ObservedValue.
    //◆  131 EndAnswer: Status, Terminal?(Terminal), ReleaseOwed, Blockers, LastFault?(LifecycleFault).
    //◆  132 ReleaseAnswer: Status, Blockers, LastFault?(LifecycleFault).
    //◆  LifecycleFault: Category, Phase?(LifecycleFaultPhase), Step?(LifecycleFaultStep), Observed?(Time).
    //◆  Unknown phase, step or observation remains absent; every present enum must be declared. No exception text.
    //◆  144 TimeoutNotice: Lapsed?(Time), Stop, Persistence, Terminal?(Terminal).
    //◆  Process: Pid, StartTime, Scope?(ScopeId, Kind). Binding: Root?(Identity), ExecutionId, ActivationId.
    //◆  Terminal: Identity, Outcome, AdmittedThroughSequence, Revision, Observed?(Time), Basis?(Kind, FactId).
    //◆  Time: ClockDomain, SourceKnown, SourceTick, ReceiptTick, UtcDisposition, UtcBefore, UtcAfter, Shape, Precision.
    //◆  Field encodings: a string an int32 little-endian count of UTF-16 code units (-1 for null) and those units; a
    //◆  string or enum list an int32 count (-1 for missing, distinct from empty) and its items; a bool one byte, 0 or
    //◆  1; an enum an int32 within its declared members; Row, SoftMaximum and Pid int32 and the ticks and sequence
    //◆  values int64, little-endian; a TimeSpan its int64 ticks; a DateTimeOffset its int64 ticks and int64 offset
    //◆  ticks (whole minutes within +-14 h). Observe and Retire frames have no payload in version 6. Persisted,
    //◆  domain-tagged ObservationTime is carried as data; a receiver never derives an operation cut from it.
    //◆ Bound: the codec's byte ceiling is the connection's configured maxFrameBytes, received at
    //◆  construction. Encoding answers default(ImmutableArray<byte>), meaning no encoded payload (never a valid empty
    //◆  payload), when its value is null, holds an enum value outside its declared members, or would exceed the
    //◆  ceiling; it checks each field's size and each enum's range before writing it. Decoding answers null
    //◆  (malformed: never dispatched, never decoded with a default) for a payload over the ceiling, another version,
    //◆  another tag, a missing or truncated field, an invalid bool, presence, enum, count or offset, or trailing
    //◆  bytes; every string and list count is checked against the remaining bytes before anything is allocated for it.
    //◆  No process-local MonotonicCut, TimeProvider timestamp, token, callback or capability is ever encoded: a
    //◆  request's cut and request id are not on the wire (the request id is the frame's own; the receiving server
    //◆  supplies the cut it stamped at that frame's receipt).
    public interface IPayloadCodec
    {
        //◆ every RunActivationRequest field except Cut, Predecessor's ActivationAcknowledged an explicit
        //◆  bool; decoding takes the receiver's own cut.
        ImmutableArray<byte> EncodeActivate(RunActivationRequest request);
        RunActivationRequest DecodeActivate(ImmutableArray<byte> payload, MonotonicCut cut);

        //◆ Binding and the whole AuthoredLine (Intent, WaitIntent and OperationTimeout present or null
        //◆  included); RequestId is the frame's.
        ImmutableArray<byte> EncodeExecute(ExecuteRequest request);
        ExecuteRequest DecodeExecute(ImmutableArray<byte> payload, string requestId);

        //◆ Binding only; RequestId is the frame's and Cut the receiver's.
        ImmutableArray<byte> EncodeEnd(EndRequest request);
        EndRequest DecodeEnd(ImmutableArray<byte> payload, string requestId, MonotonicCut cut);

        //◆ Binding and TerminalIdentity; Cut is the receiver's.
        ImmutableArray<byte> EncodeAwaitRelease(AwaitReleaseRequest request);
        AwaitReleaseRequest DecodeAwaitRelease(ImmutableArray<byte> payload, MonotonicCut cut);

        //◆ The reply discriminator, a header classifier only: from the version byte and tag alone, Result
        //◆  for a reply tag 129-132 and Timeout for tag 144; null for any other version or tag. It reads no field, has
        //◆  no request input and certifies neither a well-formed body nor the expected answer type: the recipient must
        //◆  still decode the whole payload with the strict decoder of its outstanding request's answer type (or
        //◆  DecodeTimeout), reject a malformed or wrong-tag body, and never dispatch or return a result on this
        //◆  classification alone.
        ReplyPayloadKind? ReplyKindOf(ImmutableArray<byte> payload);

        ImmutableArray<byte> EncodeActivationAnswer(RunActivationAnswer answer);
        RunActivationAnswer DecodeActivationAnswer(ImmutableArray<byte> payload);

        //◆ LineStatus by its exact declared value, Unestablished included; Terminal present or null.
        ImmutableArray<byte> EncodeLineAnswer(LineAnswer answer);
        LineAnswer DecodeLineAnswer(ImmutableArray<byte> payload);

        ImmutableArray<byte> EncodeEndAnswer(EndAnswer answer);
        EndAnswer DecodeEndAnswer(ImmutableArray<byte> payload);

        ImmutableArray<byte> EncodeReleaseAnswer(ReleaseAnswer answer);
        ReleaseAnswer DecodeReleaseAnswer(ImmutableArray<byte> payload);

        //◆ the timeout notice that answers whichever request is open, carried as its own Timeout reply.
        ImmutableArray<byte> EncodeTimeout(TimeoutNotice notice);
        TimeoutNotice DecodeTimeout(ImmutableArray<byte> payload);
    }
}
