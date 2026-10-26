// ◆ The typed payload codec's version-1 encodings of channel requests and replies (IPayloadCodec states the wire).
using System;
using System.Collections.Immutable;
using System.IO;
using System.Text;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    internal sealed class PayloadCodec : IPayloadCodec
    {
        private const byte Version = 1;
        private const byte ActivateTag = 1;
        private const byte ExecuteTag = 2;
        private const byte EndTag = 3;
        private const byte AwaitReleaseTag = 4;
        private const byte ActivationAnswerTag = 129;
        private const byte LineAnswerTag = 130;
        private const byte EndAnswerTag = 131;
        private const byte ReleaseAnswerTag = 132;
        private const byte TimeoutTag = 144;
        private const long MaximumOffsetTicks = 14 * TimeSpan.TicksPerHour;

        public ImmutableArray<byte> EncodeActivate(RunActivationRequest request)
        {
            using (var stream = new MemoryStream())
            using (var w = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                Head(w, ActivateTag);
                WriteText(w, request.InvocationId);
                WriteReferences(w, request.ExternalReferences);
                WriteFlag(w, request.DurationOverridden);
                w.Write(request.Duration.Ticks);
                WriteFlag(w, request.SoftMaximumOverridden);
                w.Write(request.SoftMaximum);
                WriteProcess(w, request.Runner);
                WritePredecessor(w, request.Predecessor);
                w.Flush();
                return ImmutableArray.Create(stream.ToArray());
            }
        }

        public RunActivationRequest DecodeActivate(ImmutableArray<byte> payload, MonotonicCut cut)
        {
            byte[] bytes = Bytes(payload);
            if (bytes == null) return null;
            try
            {
                using (var s = new MemoryStream(bytes, false))
                using (var r = new BinaryReader(s, new UTF8Encoding(false, true), true))
                {
                    if (!Head(r, ActivateTag)) return null;
                    string invocationId = ReadText(s, r);
                    ExternalReferences references = ReadReferences(s, r);
                    bool durationOverridden = ReadFlag(r);
                    TimeSpan duration = new TimeSpan(r.ReadInt64());
                    bool softMaximumOverridden = ReadFlag(r);
                    int softMaximum = r.ReadInt32();
                    ProcessRef runner = ReadProcess(s, r);
                    RunnerPredecessor predecessor = ReadPredecessor(s, r);
                    if (s.Position != s.Length) return null;
                    return new RunActivationRequest(invocationId, references, durationOverridden, duration, softMaximumOverridden, softMaximum, runner, predecessor, cut);
                }
            }
            catch (EndOfStreamException) { return null; }
            catch (ArgumentException) { return null; }
        }

        public ImmutableArray<byte> EncodeExecute(ExecuteRequest request)
        {
            using (var stream = new MemoryStream())
            using (var w = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                Head(w, ExecuteTag);
                WriteBinding(w, request.Binding);
                AuthoredLine line = request.Line;
                WriteFlag(w, line != null);
                if (line != null)
                {
                    WriteText(w, line.AuthoredId);
                    w.Write(line.Row);
                    WriteText(w, line.Command);
                    w.Write((int)line.Intent);
                    w.Write((int)line.WaitIntent);
                    WriteFlag(w, line.OperationTimeout.HasValue);
                    if (line.OperationTimeout.HasValue) w.Write(line.OperationTimeout.Value.Ticks);
                    WriteText(w, line.Target);
                    WriteText(w, line.ProtectedValue);
                    WriteTexts(w, line.ExpectedValues);
                    WriteText(w, line.Group);
                    WriteText(w, line.Page);
                    WriteTexts(w, line.OriginalFields);
                    WriteText(w, line.CollectionRowKey);
                }
                w.Flush();
                return ImmutableArray.Create(stream.ToArray());
            }
        }

        public ExecuteRequest DecodeExecute(ImmutableArray<byte> payload, string requestId)
        {
            byte[] bytes = Bytes(payload);
            if (bytes == null) return null;
            try
            {
                using (var s = new MemoryStream(bytes, false))
                using (var r = new BinaryReader(s, new UTF8Encoding(false, true), true))
                {
                    if (!Head(r, ExecuteTag)) return null;
                    ExecutionBinding binding = ReadBinding(s, r);
                    AuthoredLine line = null;
                    if (ReadFlag(r))
                    {
                        string authoredId = ReadText(s, r);
                        int row = r.ReadInt32();
                        string command = ReadText(s, r);
                        var intent = (CommandIntent)ReadEnum(r, (int)CommandIntent.WaitCondition);
                        var waitIntent = (WaitIntent)ReadEnum(r, (int)WaitIntent.Verification);
                        TimeSpan? timeout = null;
                        if (ReadFlag(r)) timeout = new TimeSpan(r.ReadInt64());
                        string target = ReadText(s, r);
                        string protectedValue = ReadText(s, r);
                        ImmutableArray<string> expected = ReadTexts(s, r);
                        string group = ReadText(s, r);
                        string page = ReadText(s, r);
                        ImmutableArray<string> original = ReadTexts(s, r);
                        string rowKey = ReadText(s, r);
                        line = new AuthoredLine(authoredId, row, command, intent, waitIntent, timeout, target, protectedValue, expected, group, page, original, rowKey);
                    }
                    if (s.Position != s.Length) return null;
                    return new ExecuteRequest(binding, requestId, line);
                }
            }
            catch (EndOfStreamException) { return null; }
            catch (ArgumentException) { return null; }
        }

        public ImmutableArray<byte> EncodeEnd(EndRequest request)
        {
            using (var stream = new MemoryStream())
            using (var w = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                Head(w, EndTag);
                WriteBinding(w, request.Binding);
                w.Flush();
                return ImmutableArray.Create(stream.ToArray());
            }
        }

        public EndRequest DecodeEnd(ImmutableArray<byte> payload, string requestId, MonotonicCut cut)
        {
            byte[] bytes = Bytes(payload);
            if (bytes == null) return null;
            try
            {
                using (var s = new MemoryStream(bytes, false))
                using (var r = new BinaryReader(s, new UTF8Encoding(false, true), true))
                {
                    if (!Head(r, EndTag)) return null;
                    ExecutionBinding binding = ReadBinding(s, r);
                    if (s.Position != s.Length) return null;
                    return new EndRequest(binding, requestId, cut);
                }
            }
            catch (EndOfStreamException) { return null; }
            catch (ArgumentException) { return null; }
        }

        public ImmutableArray<byte> EncodeAwaitRelease(AwaitReleaseRequest request)
        {
            using (var stream = new MemoryStream())
            using (var w = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                Head(w, AwaitReleaseTag);
                WriteBinding(w, request.Binding);
                WriteText(w, request.TerminalIdentity);
                w.Flush();
                return ImmutableArray.Create(stream.ToArray());
            }
        }

        public AwaitReleaseRequest DecodeAwaitRelease(ImmutableArray<byte> payload, MonotonicCut cut)
        {
            byte[] bytes = Bytes(payload);
            if (bytes == null) return null;
            try
            {
                using (var s = new MemoryStream(bytes, false))
                using (var r = new BinaryReader(s, new UTF8Encoding(false, true), true))
                {
                    if (!Head(r, AwaitReleaseTag)) return null;
                    ExecutionBinding binding = ReadBinding(s, r);
                    string terminalIdentity = ReadText(s, r);
                    if (s.Position != s.Length) return null;
                    return new AwaitReleaseRequest(binding, terminalIdentity, cut);
                }
            }
            catch (EndOfStreamException) { return null; }
            catch (ArgumentException) { return null; }
        }

        public ReplyPayloadKind? ReplyKindOf(ImmutableArray<byte> payload)
        {
            if (payload.IsDefault || payload.Length < 2 || payload[0] != Version) return null;
            byte tag = payload[1];
            if (tag == ActivationAnswerTag || tag == LineAnswerTag || tag == EndAnswerTag || tag == ReleaseAnswerTag) return ReplyPayloadKind.Result;
            if (tag == TimeoutTag) return ReplyPayloadKind.Timeout;
            return null;
        }

        public ImmutableArray<byte> EncodeActivationAnswer(RunActivationAnswer answer)
        {
            using (var stream = new MemoryStream())
            using (var w = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                Head(w, ActivationAnswerTag);
                w.Write((int)answer.Status);
                WriteBinding(w, answer.Binding);
                WriteFlag(w, answer.Policy.HasValue);
                if (answer.Policy.HasValue) w.Write((int)answer.Policy.Value);
                w.Write((int)answer.Refusal);
                w.Flush();
                return ImmutableArray.Create(stream.ToArray());
            }
        }

        public RunActivationAnswer DecodeActivationAnswer(ImmutableArray<byte> payload)
        {
            byte[] bytes = Bytes(payload);
            if (bytes == null) return null;
            try
            {
                using (var s = new MemoryStream(bytes, false))
                using (var r = new BinaryReader(s, new UTF8Encoding(false, true), true))
                {
                    if (!Head(r, ActivationAnswerTag)) return null;
                    var status = (RunActivationStatus)ReadEnum(r, (int)RunActivationStatus.Cancelled);
                    ExecutionBinding binding = ReadBinding(s, r);
                    FrozenPolicyKind? policy = null;
                    if (ReadFlag(r)) policy = (FrozenPolicyKind)ReadEnum(r, (int)FrozenPolicyKind.Unavailable);
                    var refusal = (RefusalExplanation)ReadEnum(r, (int)RefusalExplanation.CommandLimitReached);
                    if (s.Position != s.Length) return null;
                    return new RunActivationAnswer(status, binding, policy, refusal);
                }
            }
            catch (EndOfStreamException) { return null; }
            catch (ArgumentException) { return null; }
        }

        public ImmutableArray<byte> EncodeLineAnswer(LineAnswer answer)
        {
            using (var stream = new MemoryStream())
            using (var w = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                Head(w, LineAnswerTag);
                w.Write((int)answer.Status);
                WriteText(w, answer.Message);
                w.Write((int)answer.Continuation);
                WriteTerminal(w, answer.Terminal);
                w.Write((int)answer.Persistence);
                w.Flush();
                return ImmutableArray.Create(stream.ToArray());
            }
        }

        public LineAnswer DecodeLineAnswer(ImmutableArray<byte> payload)
        {
            byte[] bytes = Bytes(payload);
            if (bytes == null) return null;
            try
            {
                using (var s = new MemoryStream(bytes, false))
                using (var r = new BinaryReader(s, new UTF8Encoding(false, true), true))
                {
                    if (!Head(r, LineAnswerTag)) return null;
                    var status = (LineStatus)ReadEnum(r, (int)LineStatus.Unestablished);
                    string message = ReadText(s, r);
                    var continuation = (ContinuationKind)ReadEnum(r, (int)ContinuationKind.Stop);
                    TerminalSnapshot terminal = ReadTerminal(s, r);
                    var persistence = (TerminalPersistence)ReadEnum(r, (int)TerminalPersistence.Durable);
                    if (s.Position != s.Length) return null;
                    return new LineAnswer(status, message, continuation, terminal, persistence);
                }
            }
            catch (EndOfStreamException) { return null; }
            catch (ArgumentException) { return null; }
        }

        public ImmutableArray<byte> EncodeEndAnswer(EndAnswer answer)
        {
            using (var stream = new MemoryStream())
            using (var w = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                Head(w, EndAnswerTag);
                w.Write((int)answer.Status);
                WriteTerminal(w, answer.Terminal);
                WriteFlag(w, answer.ReleaseOwed);
                WriteBlockers(w, answer.Blockers);
                w.Flush();
                return ImmutableArray.Create(stream.ToArray());
            }
        }

        public EndAnswer DecodeEndAnswer(ImmutableArray<byte> payload)
        {
            byte[] bytes = Bytes(payload);
            if (bytes == null) return null;
            try
            {
                using (var s = new MemoryStream(bytes, false))
                using (var r = new BinaryReader(s, new UTF8Encoding(false, true), true))
                {
                    if (!Head(r, EndAnswerTag)) return null;
                    var status = (EndStatus)ReadEnum(r, (int)EndStatus.Cancelled);
                    TerminalSnapshot terminal = ReadTerminal(s, r);
                    bool releaseOwed = ReadFlag(r);
                    ImmutableArray<ReleaseBlocker> blockers = ReadBlockers(s, r);
                    if (s.Position != s.Length) return null;
                    return new EndAnswer(status, terminal, releaseOwed, blockers);
                }
            }
            catch (EndOfStreamException) { return null; }
            catch (ArgumentException) { return null; }
        }

        public ImmutableArray<byte> EncodeReleaseAnswer(ReleaseAnswer answer)
        {
            using (var stream = new MemoryStream())
            using (var w = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                Head(w, ReleaseAnswerTag);
                w.Write((int)answer.Status);
                WriteBlockers(w, answer.Blockers);
                w.Flush();
                return ImmutableArray.Create(stream.ToArray());
            }
        }

        public ReleaseAnswer DecodeReleaseAnswer(ImmutableArray<byte> payload)
        {
            byte[] bytes = Bytes(payload);
            if (bytes == null) return null;
            try
            {
                using (var s = new MemoryStream(bytes, false))
                using (var r = new BinaryReader(s, new UTF8Encoding(false, true), true))
                {
                    if (!Head(r, ReleaseAnswerTag)) return null;
                    var status = (ReleaseStatus)ReadEnum(r, (int)ReleaseStatus.Cancelled);
                    ImmutableArray<ReleaseBlocker> blockers = ReadBlockers(s, r);
                    if (s.Position != s.Length) return null;
                    return new ReleaseAnswer(status, blockers);
                }
            }
            catch (EndOfStreamException) { return null; }
            catch (ArgumentException) { return null; }
        }

        public ImmutableArray<byte> EncodeTimeout(TimeoutNotice notice)
        {
            using (var stream = new MemoryStream())
            using (var w = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                Head(w, TimeoutTag);
                WriteTime(w, notice.Lapsed);
                w.Write((int)notice.Stop);
                w.Write((int)notice.Persistence);
                WriteTerminal(w, notice.Terminal);
                w.Flush();
                return ImmutableArray.Create(stream.ToArray());
            }
        }

        public TimeoutNotice DecodeTimeout(ImmutableArray<byte> payload)
        {
            byte[] bytes = Bytes(payload);
            if (bytes == null) return null;
            try
            {
                using (var s = new MemoryStream(bytes, false))
                using (var r = new BinaryReader(s, new UTF8Encoding(false, true), true))
                {
                    if (!Head(r, TimeoutTag)) return null;
                    ObservationTime lapsed = ReadTime(s, r);
                    var stop = (StopStanding)ReadEnum(r, (int)StopStanding.Unknown);
                    var persistence = (TerminalPersistence)ReadEnum(r, (int)TerminalPersistence.Durable);
                    TerminalSnapshot terminal = ReadTerminal(s, r);
                    if (s.Position != s.Length) return null;
                    return new TimeoutNotice(lapsed, stop, persistence, terminal);
                }
            }
            catch (EndOfStreamException) { return null; }
            catch (ArgumentException) { return null; }
        }

        private static byte[] Bytes(ImmutableArray<byte> payload)
        {
            if (payload.IsDefault) return null;
            byte[] bytes = new byte[payload.Length];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = payload[i];
            return bytes;
        }

        private static void Head(BinaryWriter w, byte tag)
        {
            w.Write(Version);
            w.Write(tag);
        }

        private static bool Head(BinaryReader r, byte tag)
        {
            return r.ReadByte() == Version && r.ReadByte() == tag;
        }

        private static void WriteFlag(BinaryWriter w, bool value) { w.Write(value ? (byte)1 : (byte)0); }

        private static bool ReadFlag(BinaryReader r)
        {
            byte value = r.ReadByte();
            if (value > 1) throw new ArgumentException("flag");
            return value == 1;
        }

        // [Constraint] an enum's int32 within 0..last declared member; every enum read here is contiguous from 0.
        private static int ReadEnum(BinaryReader r, int last)
        {
            int value = r.ReadInt32();
            if (value < 0 || value > last) throw new ArgumentException("enum");
            return value;
        }

        private static void WriteText(BinaryWriter w, string value)
        {
            if (value == null)
            {
                w.Write(-1);
                return;
            }
            w.Write(value.Length);
            for (int i = 0; i < value.Length; i++) w.Write((ushort)value[i]);
        }

        private static string ReadText(MemoryStream s, BinaryReader r)
        {
            int count = r.ReadInt32();
            if (count == -1) return null;
            if (count < 0 || (long)count * 2 > s.Length - s.Position) throw new ArgumentException("text");
            char[] text = new char[count];
            for (int i = 0; i < count; i++) text[i] = (char)r.ReadUInt16();
            return new string(text);
        }

        private static void WriteTexts(BinaryWriter w, ImmutableArray<string> values)
        {
            if (values.IsDefault)
            {
                w.Write(-1);
                return;
            }
            w.Write(values.Length);
            foreach (string value in values) WriteText(w, value);
        }

        private static ImmutableArray<string> ReadTexts(MemoryStream s, BinaryReader r)
        {
            int count = r.ReadInt32();
            if (count == -1) return default(ImmutableArray<string>);
            if (count < 0 || (long)count * 4 > s.Length - s.Position) throw new ArgumentException("texts");
            string[] items = new string[count];
            for (int i = 0; i < count; i++) items[i] = ReadText(s, r);
            return ImmutableArray.Create(items);
        }

        private static void WriteBlockers(BinaryWriter w, ImmutableArray<ReleaseBlocker> values)
        {
            if (values.IsDefault)
            {
                w.Write(-1);
                return;
            }
            w.Write(values.Length);
            foreach (ReleaseBlocker value in values) w.Write((int)value);
        }

        private static ImmutableArray<ReleaseBlocker> ReadBlockers(MemoryStream s, BinaryReader r)
        {
            int count = r.ReadInt32();
            if (count == -1) return default(ImmutableArray<ReleaseBlocker>);
            if (count < 0 || (long)count * 4 > s.Length - s.Position) throw new ArgumentException("blockers");
            ReleaseBlocker[] items = new ReleaseBlocker[count];
            for (int i = 0; i < count; i++) items[i] = (ReleaseBlocker)ReadEnum(r, (int)ReleaseBlocker.LineFactRefused);
            return ImmutableArray.Create(items);
        }

        private static void WriteMoment(BinaryWriter w, DateTimeOffset value)
        {
            w.Write(value.Ticks);
            w.Write(value.Offset.Ticks);
        }

        private static DateTimeOffset ReadMoment(BinaryReader r)
        {
            long ticks = r.ReadInt64();
            long offset = r.ReadInt64();
            if (offset % TimeSpan.TicksPerMinute != 0 || offset > MaximumOffsetTicks || offset < -MaximumOffsetTicks) throw new ArgumentException("offset");
            return new DateTimeOffset(ticks, new TimeSpan(offset));
        }

        private static void WriteReferences(BinaryWriter w, ExternalReferences value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            WriteText(w, value.Run);
            WriteText(w, value.Test);
            WriteText(w, value.Attempt);
        }

        private static ExternalReferences ReadReferences(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string run = ReadText(s, r);
            string test = ReadText(s, r);
            string attempt = ReadText(s, r);
            return new ExternalReferences(run, test, attempt);
        }

        private static void WriteProcess(BinaryWriter w, ProcessRef value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            w.Write(value.Pid);
            WriteMoment(w, value.StartTime);
            WriteFlag(w, value.Scope != null);
            if (value.Scope == null) return;
            WriteText(w, value.Scope.ScopeId);
            w.Write((int)value.Scope.Kind);
        }

        private static ProcessRef ReadProcess(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            int pid = r.ReadInt32();
            DateTimeOffset start = ReadMoment(r);
            OwnedScope scope = null;
            if (ReadFlag(r))
            {
                string scopeId = ReadText(s, r);
                var kind = (OwnedScopeKind)ReadEnum(r, (int)OwnedScopeKind.SharedWorker);
                scope = new OwnedScope(scopeId, kind);
            }
            return new ProcessRef(pid, start, scope);
        }

        private static void WriteBinding(BinaryWriter w, ExecutionBinding value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            WriteFlag(w, value.Root != null);
            if (value.Root != null) WriteText(w, value.Root.Identity);
            WriteText(w, value.ExecutionId);
            WriteText(w, value.ActivationId);
        }

        private static ExecutionBinding ReadBinding(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            StorageRoot root = null;
            if (ReadFlag(r)) root = new StorageRoot(ReadText(s, r));
            string executionId = ReadText(s, r);
            string activationId = ReadText(s, r);
            return new ExecutionBinding(root, executionId, activationId);
        }

        private static void WritePredecessor(BinaryWriter w, RunnerPredecessor value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            w.Write((int)value.Standing);
            WriteText(w, value.InvocationId);
            WriteBinding(w, value.Execution);
            WriteText(w, value.ReportedTerminalIdentity);
            WriteFlag(w, value.ActivationAcknowledged);
            WriteProcess(w, value.Host);
        }

        private static RunnerPredecessor ReadPredecessor(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            var standing = (PredecessorStanding)ReadEnum(r, (int)PredecessorStanding.Unreleased);
            string invocationId = ReadText(s, r);
            ExecutionBinding execution = ReadBinding(s, r);
            string reported = ReadText(s, r);
            bool acknowledged = ReadFlag(r);
            ProcessRef host = ReadProcess(s, r);
            return new RunnerPredecessor(standing, invocationId, execution, reported, acknowledged, host);
        }

        private static void WriteTime(BinaryWriter w, ObservationTime value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            WriteText(w, value.ClockDomain);
            WriteFlag(w, value.SourceKnown);
            w.Write(value.SourceTick);
            w.Write(value.ReceiptTick);
            w.Write((int)value.UtcDisposition);
            WriteMoment(w, value.UtcBefore);
            WriteMoment(w, value.UtcAfter);
            w.Write((int)value.Shape);
            w.Write(value.Precision.Ticks);
        }

        private static ObservationTime ReadTime(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string domain = ReadText(s, r);
            bool sourceKnown = ReadFlag(r);
            long sourceTick = r.ReadInt64();
            long receiptTick = r.ReadInt64();
            var utc = (Disposition)ReadEnum(r, (int)Disposition.Unavailable);
            DateTimeOffset before = ReadMoment(r);
            DateTimeOffset after = ReadMoment(r);
            var shape = (TimeShape)ReadEnum(r, (int)TimeShape.Interval);
            TimeSpan precision = new TimeSpan(r.ReadInt64());
            return new ObservationTime(domain, sourceKnown, sourceTick, receiptTick, utc, before, after, shape, precision);
        }

        private static void WriteTerminal(BinaryWriter w, TerminalSnapshot value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            WriteText(w, value.Identity);
            w.Write((int)value.Outcome);
            w.Write(value.AdmittedThroughSequence);
            w.Write(value.Revision);
            WriteTime(w, value.Observed);
            WriteFlag(w, value.Basis != null);
            if (value.Basis == null) return;
            w.Write((int)value.Basis.Kind);
            WriteText(w, value.Basis.FactId);
        }

        private static TerminalSnapshot ReadTerminal(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string identity = ReadText(s, r);
            var outcome = (TerminalOutcome)ReadEnum(r, (int)TerminalOutcome.Interrupted);
            long admitted = r.ReadInt64();
            long revision = r.ReadInt64();
            ObservationTime observed = ReadTime(s, r);
            TerminalBasis basis = null;
            if (ReadFlag(r))
            {
                var kind = (BasisKind)ReadEnum(r, (int)BasisKind.Lifecycle);
                basis = new TerminalBasis(kind, ReadText(s, r));
            }
            return new TerminalSnapshot(identity, outcome, admitted, revision, observed, basis);
        }
    }
}
