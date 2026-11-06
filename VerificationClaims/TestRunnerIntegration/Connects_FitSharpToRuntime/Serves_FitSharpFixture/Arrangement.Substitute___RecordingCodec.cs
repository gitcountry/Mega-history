//◆ Records encoded values as opaque tokens and returns the requested recorded value or null.
//◆ Best-known arts: consumer-local recording codec.
//◇ Minimal sufficiency: not production wire bytes; actual encoding belongs to codec-unit tests.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    //◆ A token is four bytes naming one recorded value; a decode of another kind's token, an unknown token
    //◆  or a malformed payload answers null, as the real codec's strict decode does. Encoding null answers no payload,
    //◆  and so does encoding an Activate or Execute request while its own ExceedsTheFrameBound flag is set, as the
    //◆  real codec does for a payload beyond its frame bound: an authored value long enough to pass the ceiling is
    //◆  refused before anything is written, so the caller receives no payload at all.
    internal sealed class RecordingCodec : IPayloadCodec
    {
        private readonly List<object> _values = new List<object>();

        internal bool ActivateExceedsTheFrameBound;
        internal bool ExecuteExceedsTheFrameBound;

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
        public TimeoutNotice DecodeTimeout(ImmutableArray<byte> payload) { return Read<TimeoutNotice>(payload); }
    }
}
