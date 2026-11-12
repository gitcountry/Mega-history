//◆ Scope: Records encoded values as opaque tokens and returns the requested recorded value or null.
//◆ Best-known arts: consumer-local recording codec.
//◇ Minimal sufficiency: not production wire bytes; actual encoding belongs to codec-unit tests.
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    //◆ Invariant:    Four-byte tokens name recorded values. Wrong-kind, unknown and malformed tokens decode to null.
    //◆               Null input or the configured Activate/Execute frame bound yields no encoded payload. A declared
    //◆               undecodable timeout body keeps its Timeout kind and decodes to null.
    //◆ Scope:
    //◆   Covers:     The fixture's observable codec refusal in these cases.
    //◆   Excludes:   Production bytes or frame arithmetic.
    internal sealed class RecordingCodec : IPayloadCodec
    {
        private readonly List<object> _values = new List<object>();

        internal bool ActivateExceedsTheFrameBound;
        internal bool ExecuteExceedsTheFrameBound;
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Let a case declare a recorded timeout's body undecodable while its kind stays Timeout.
        //◇   Because:    Kind here follows the recorded value's type, so no recorded value can otherwise present a
        //◇               Timeout header whose body refuses to decode. The real codec does present that shape: a
        //◇               header-only or truncated notice keeps the tag and fails the strict read.
        internal bool TimeoutBodyUndecodable;

        internal ImmutableArray<byte> Malformed { get { return ImmutableArray.Create<byte>(0xEE); } }

        private ImmutableArray<byte> Record(object value)
        {
            if (value == null) return default(ImmutableArray<byte>);
            _values.Add(value);
            int at = _values.Count - 1;
            return ImmutableArray.Create((byte)at, (byte)(at >> 8), (byte)(at >> 16), (byte)(at >> 24));
        }

        private T Read<T>(ImmutableArray<byte> payload) where T : class
        {
            if (payload.IsDefault || payload.Length != 4) return null;
            int at = payload[0] | (payload[1] << 8) | (payload[2] << 16) | (payload[3] << 24);
            return at >= 0 && at < _values.Count ? _values[at] as T : null;
        }

        public ImmutableArray<byte> EncodeActivate(RunActivationRequest request) { return ActivateExceedsTheFrameBound ? default(ImmutableArray<byte>) : Record(request); }
        public RunActivationRequest DecodeActivate(ImmutableArray<byte> payload, MonotonicCut cut) { return Read<RunActivationRequest>(payload); }
        public ImmutableArray<byte> EncodeExecute(ExecuteRequest request) { return ExecuteExceedsTheFrameBound ? default(ImmutableArray<byte>) : Record(request); }
        public ExecuteRequest DecodeExecute(ImmutableArray<byte> payload, string requestId) { return Read<ExecuteRequest>(payload); }
        public ImmutableArray<byte> EncodeEnd(EndRequest request) { return Record(request); }
        public EndRequest DecodeEnd(ImmutableArray<byte> payload, string requestId, MonotonicCut cut) { return Read<EndRequest>(payload); }
        public ImmutableArray<byte> EncodeAwaitRelease(AwaitReleaseRequest request) { return Record(request); }
        public AwaitReleaseRequest DecodeAwaitRelease(ImmutableArray<byte> payload, MonotonicCut cut) { return Read<AwaitReleaseRequest>(payload); }

        public ReplyPayloadKind? ReplyKindOf(ImmutableArray<byte> payload)
        {
            object value = Read<object>(payload);
            if (value is TimeoutNotice) return ReplyPayloadKind.Timeout;
            if (value is RunActivationAnswer || value is LineAnswer || value is EndAnswer || value is ReleaseAnswer) return ReplyPayloadKind.Result;
            return null;
        }

        public ImmutableArray<byte> EncodeActivationAnswer(RunActivationAnswer answer) { return Record(answer); }
        public RunActivationAnswer DecodeActivationAnswer(ImmutableArray<byte> payload) { return Read<RunActivationAnswer>(payload); }
        public ImmutableArray<byte> EncodeLineAnswer(LineAnswer answer) { return Record(answer); }
        public LineAnswer DecodeLineAnswer(ImmutableArray<byte> payload) { return Read<LineAnswer>(payload); }
        public ImmutableArray<byte> EncodeEndAnswer(EndAnswer answer) { return Record(answer); }
        public EndAnswer DecodeEndAnswer(ImmutableArray<byte> payload) { return Read<EndAnswer>(payload); }
        public ImmutableArray<byte> EncodeReleaseAnswer(ReleaseAnswer answer) { return Record(answer); }
        public ReleaseAnswer DecodeReleaseAnswer(ImmutableArray<byte> payload) { return Read<ReleaseAnswer>(payload); }
        public ImmutableArray<byte> EncodeTimeout(TimeoutNotice notice) { return Record(notice); }
        public TimeoutNotice DecodeTimeout(ImmutableArray<byte> payload) { return TimeoutBodyUndecodable ? null : Read<TimeoutNotice>(payload); }
    }
}
