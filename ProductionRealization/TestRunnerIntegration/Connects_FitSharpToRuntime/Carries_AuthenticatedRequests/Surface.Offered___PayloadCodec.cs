//◆ Scope: Maps typed request and reply fields to the channel's opaque payload bytes.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_LiveExecution;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    //◆ Invariant:    A payload starts with version byte 11 and one tag byte, then exactly the fields listed here for
    //◆               that tag. A changed wire format needs a new version. Value constructor order has no effect. A
    //◆               question mark denotes a presence byte (0 absent, 1 present). A bracketed condition states when a
    //◆               field is carried.
    //◆               1 Activate: InvocationId, ExternalReferences?(Run, Test, Attempt), DurationOverridden, Duration,
    //◆               SoftMaximumOverridden, SoftMaximum, Runner?(Process), Predecessor?(Standing, InvocationId,
    //◆               Execution?(Binding), ReportedTerminalIdentity, ActivationAcknowledged, Host?(Process)).
    //◆               2 Execute: Binding?(Binding), Line?(AuthoredId, Row, Command, Intent, WaitIntent,
    //◆               OperationTimeout?(TimeSpan), Target, ProtectedValue, ExpectedValues, Group, Page, OriginalFields,
    //◆               CollectionRowKey, ReadSelection?(Kind, KeyColumn, RowKey, Columns, AttributeName, [Kind is a table
    //◆               row or selected-option count] KeyElement, [Kind is a text probe] ProbeValue, ProbeText),
    //◆               SingleObservationRequested, Match,
    //◆               Negated, ExpectedPatternFlags?(one flag per ExpectedValues entry, no serialized count), [Intent is
    //◆               ActivateTarget] ExpectedRequest?(Method, Origin, Path, Status, CloseAfter, BodyFields), [Intent is
    //◆               SendRequest] ServerMethod). SendRequest carries its private body in ProtectedValue. Its
    //◆               method cannot be None. An activation carries one expected JSON value per body path in
    //◆               ExpectedValues, never in OriginalFields.
    //◆               3 End: Binding?(Binding), SupportedCompletionFailed.
    //◆               4 AwaitRelease: Binding?(Binding), TerminalIdentity.
    //◆               129 ActivationAnswer: Status, Binding?(Binding), Policy?(FrozenPolicyKind), Refusal.
    //◆               130 LineAnswer: Status, Message, Continuation, Terminal?(Terminal), Persistence, ObservedValue.
    //◆               131 EndAnswer: Status, Terminal?(Terminal), ReleaseOwed, Blockers, LastFault?(LifecycleFault).
    //◆               132 ReleaseAnswer: Status, Blockers, LastFault?(LifecycleFault), Terminal?(Terminal).
    //◆               144 TimeoutNotice: Lapsed?(Time), Stop, Persistence, Terminal?(Terminal).
    //◆               LifecycleFault: Category, Phase?(LifecycleFaultPhase), Step?(LifecycleFaultStep), Observed?(Time).
    //◆               Unknown phase, step or observation stays absent. Exception text is excluded.
    //◆               Process: Pid, StartTime, Scope?(ScopeId, Kind). Binding: Root?(Identity), ExecutionId,
    //◆               ActivationId.
    //◆               Terminal: Identity, Outcome, AdmittedThroughSequence, Revision, Observed?(Time), Basis?(Kind,
    //◆               FactId).
    //◆               Time: ClockDomain, SourceKnown, SourceTick, ReceiptTick, UtcDisposition, UtcBefore, UtcAfter,
    //◆               Shape, Precision.
    //◆               Strings carry an int32 UTF-16 code-unit count (-1 for null), followed by the units in
    //◆               little-endian order. A string or enum list carries an int32 count (-1 for missing, distinct from
    //◆               empty) then its items. A bool is one byte, 0 or 1. Enums, Row, SoftMaximum and Pid are int32.
    //◆               Ticks and sequences are int64. Numeric fields are little-endian. Enums must be declared. TimeSpan
    //◆               uses int64 ticks, and DateTimeOffset uses int64 ticks and int64 offset ticks (whole minutes within
    //◆               +-14 h). Observe and Retire carry no payload.
    //◆ Duty:
    //◆   Actor:      Payload codec.
    //◆   Do:         Bound fields by the configured channel ceiling and enum ranges before writing. Answer
    //◆               default(ImmutableArray<byte>) for null or unencodable values. Reject a mismatched version or tag,
    //◆               invalid or missing field, over-bound payload or trailing bytes. Check string and list counts
    //◆               against remaining bytes before allocation.
    //◆ Scope:
    //◆   Covers:     Typed payloads, including persisted domain-tagged observation time as data.
    //◆   Excludes:   Process-local cut, timestamp, token, callback and capability. The frame owns its request ID. The
    //◆               receiving server stamps control cuts from receipt.
    public interface IPayloadCodec
    {
        ImmutableArray<byte> EncodeActivate(RunActivationRequest request);
        RunActivationRequest DecodeActivate(ImmutableArray<byte> payload, MonotonicCut cut);

        ImmutableArray<byte> EncodeExecute(ExecuteRequest request);
        ExecuteRequest DecodeExecute(ImmutableArray<byte> payload, string requestId);

        ImmutableArray<byte> EncodeEnd(EndRequest request);
        EndRequest DecodeEnd(ImmutableArray<byte> payload, string requestId, MonotonicCut cut);

        ImmutableArray<byte> EncodeAwaitRelease(AwaitReleaseRequest request);
        AwaitReleaseRequest DecodeAwaitRelease(ImmutableArray<byte> payload, MonotonicCut cut);

        //◆ BoundInference:
        //◆   From:       ReplyKindOf returning Result for tags 129–132, or Timeout for tag 144, under version 11.
        //◆   Warrants:   The header carries that reply kind. Other versions or tags return null.
        //◆   LeavesOpen: Whether the body is valid and matches the outstanding request.
        //◆ Duty:
        //◆   When:       Using a classified reply.
        //◆   Actor:      Recipient.
        //◆   Do:         Decode the whole payload with the strict decoder for the outstanding request's answer or
        //◆               DecodeTimeout. Refuse malformed or wrong-tag bodies before reporting a result.
        ReplyPayloadKind? ReplyKindOf(ImmutableArray<byte> payload);

        ImmutableArray<byte> EncodeActivationAnswer(RunActivationAnswer answer);
        RunActivationAnswer DecodeActivationAnswer(ImmutableArray<byte> payload);

        ImmutableArray<byte> EncodeLineAnswer(LineAnswer answer);
        LineAnswer DecodeLineAnswer(ImmutableArray<byte> payload);

        ImmutableArray<byte> EncodeEndAnswer(EndAnswer answer);
        EndAnswer DecodeEndAnswer(ImmutableArray<byte> payload);

        ImmutableArray<byte> EncodeReleaseAnswer(ReleaseAnswer answer);
        ReleaseAnswer DecodeReleaseAnswer(ImmutableArray<byte> payload);

        ImmutableArray<byte> EncodeTimeout(TimeoutNotice notice);
        TimeoutNotice DecodeTimeout(ImmutableArray<byte> payload);
    }
}
