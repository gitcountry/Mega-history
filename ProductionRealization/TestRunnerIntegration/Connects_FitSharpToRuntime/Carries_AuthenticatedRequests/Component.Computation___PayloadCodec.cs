//◆ Scope: Encodes and decodes typed runtime channel requests and replies.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Text;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    //◆ Invariant:    Write and read IPayloadCodec's version-11 order. Refuse other versions at the header and validate
    //◆               each enum against the same declared range in both directions.
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     An explicit read and write for each field.
    //◇   Because:    Reordering a value's constructor cannot change the wire, and a malformed or older peer cannot be
    //◇               silently read under this schema.
    internal sealed class PayloadCodec : IPayloadCodec
    {
        private const byte Version = 11;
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

        private readonly int _ceiling;

        internal PayloadCodec(int ceiling)
        {
            _ceiling = ceiling;
        }

        public ImmutableArray<byte> EncodeActivate(RunActivationRequest request)
        {
            if (request == null) return default(ImmutableArray<byte>);
            try
            {
                using (var s = new MemoryStream())
                using (var w = new BinaryWriter(s, new UTF8Encoding(false, true), true))
                {
                    Head(s, w, ActivateTag);
                    WriteText(s, w, request.InvocationId);
                    WriteReferences(s, w, request.ExternalReferences);
                    WriteFlag(s, w, request.DurationOverridden);
                    WriteLong(s, w, request.Duration.Ticks);
                    WriteFlag(s, w, request.SoftMaximumOverridden);
                    WriteInt(s, w, request.SoftMaximum);
                    WriteProcess(s, w, request.Runner);
                    WritePredecessor(s, w, request.Predecessor);
                    return ImmutableArray.Create(s.ToArray());
                }
            }
            catch (ArgumentException) { return default(ImmutableArray<byte>); }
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
            if (request == null) return default(ImmutableArray<byte>);
            try
            {
                using (var s = new MemoryStream())
                using (var w = new BinaryWriter(s, new UTF8Encoding(false, true), true))
                {
                    Head(s, w, ExecuteTag);
                    WriteBinding(s, w, request.Binding);
                    AuthoredLine line = request.Line;
                    WriteFlag(s, w, line != null);
                    if (line != null)
                    {
                        WriteText(s, w, line.AuthoredId);
                        WriteInt(s, w, line.Row);
                        WriteText(s, w, line.Command);
                        WriteEnum(s, w, (int)line.Intent, (int)CommandIntent.PressKey);
                        WriteEnum(s, w, (int)line.WaitIntent, (int)WaitIntent.Verification);
                        WriteFlag(s, w, line.OperationTimeout.HasValue);
                        if (line.OperationTimeout.HasValue) WriteLong(s, w, line.OperationTimeout.Value.Ticks);
                        WriteText(s, w, line.Target);
                        WriteText(s, w, line.ProtectedValue);
                        WriteTexts(s, w, line.ExpectedValues);
                        WriteText(s, w, line.Group);
                        WriteText(s, w, line.Page);
                        WriteTexts(s, w, line.OriginalFields);
                        WriteText(s, w, line.CollectionRowKey);
                        WriteReadSelection(s, w, line.ReadSelection);
                        WriteFlag(s, w, line.SingleObservationRequested);
                        WriteEnum(s, w, (int)line.Match, (int)MatchRule.EqualsAsciiIgnoreCase);
                        WriteFlag(s, w, line.Negated);
                        WritePatternFlags(s, w, line.ExpectedValues, line.ExpectedPatternFlags);
                        WriteDeclaredRequest(s, w, line.Intent, line.ExpectedRequest);
                        if (line.Intent == CommandIntent.SendRequest)
                        {
                            if (line.ServerMethod == ServerRequestMethod.None) return default(ImmutableArray<byte>);
                            WriteEnum(s, w, (int)line.ServerMethod, (int)ServerRequestMethod.Delete);
                        }
                        else if (line.ServerMethod != ServerRequestMethod.None) return default(ImmutableArray<byte>);
                        if (line.Intent == CommandIntent.WaitUntil)
                        {
                            if (line.WaitUntil == null || line.WaitUntil.RefreshInterval?.Ticks == 0L)
                                return default(ImmutableArray<byte>);
                            WriteLong(s, w, line.WaitUntil.Limit.Ticks);
                            WriteText(s, w, line.WaitUntil.FailureTarget);
                            WriteLong(s, w, line.WaitUntil.RefreshInterval?.Ticks ?? 0L);
                        }
                        else if (line.WaitUntil != null) return default(ImmutableArray<byte>);
                    }
                    return ImmutableArray.Create(s.ToArray());
                }
            }
            catch (ArgumentException) { return default(ImmutableArray<byte>); }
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
                        var intent = (CommandIntent)ReadEnum(r, (int)CommandIntent.PressKey);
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
                        BrowserReadSelection selection = ReadReadSelection(s, r);
                        bool singleObservationRequested = ReadFlag(r);
                        var match = (MatchRule)ReadEnum(r, (int)MatchRule.EqualsAsciiIgnoreCase);
                        bool negated = ReadFlag(r);
                        ImmutableArray<bool> patternFlags = ReadPatternFlags(r, expected);
                        ExpectedRequest declared = ReadDeclaredRequest(s, r, intent);
                        ServerRequestMethod method = ServerRequestMethod.None;
                        if (intent == CommandIntent.SendRequest)
                        {
                            method = (ServerRequestMethod)ReadEnum(r, (int)ServerRequestMethod.Delete);
                            if (method == ServerRequestMethod.None) return null;
                        }
                        WaitUntilOptions waitUntil = null;
                        if (intent == CommandIntent.WaitUntil)
                        {
                            TimeSpan limit = new TimeSpan(r.ReadInt64());
                            string failure = ReadText(s, r);
                            long refresh = r.ReadInt64();
                            waitUntil = new WaitUntilOptions(limit, failure, refresh == 0L ? (TimeSpan?)null : new TimeSpan(refresh));
                        }
                        line = new AuthoredLine(authoredId, row, command, intent, waitIntent, timeout, target,
                            protectedValue, expected, group, page, original, rowKey, selection, singleObservationRequested,
                            match, negated, patternFlags, declared, method, waitUntil);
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
            if (request == null) return default(ImmutableArray<byte>);
            try
            {
                using (var s = new MemoryStream())
                using (var w = new BinaryWriter(s, new UTF8Encoding(false, true), true))
                {
                    Head(s, w, EndTag);
                    WriteBinding(s, w, request.Binding);
                    WriteFlag(s, w, request.SupportedCompletionFailed);
                    return ImmutableArray.Create(s.ToArray());
                }
            }
            catch (ArgumentException) { return default(ImmutableArray<byte>); }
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
                    //◆ Duty:
                    //◆   Actor:      End decoder.
                    //◆   Do:         Require the canonical supported-completion flag and exact payload length. A
                    //◆               missing flag must never default to no observed failure.
                    bool supportedCompletionFailed = ReadFlag(r);
                    if (s.Position != s.Length) return null;
                    return new EndRequest(binding, requestId, cut, supportedCompletionFailed);
                }
            }
            catch (EndOfStreamException) { return null; }
            catch (ArgumentException) { return null; }
        }

        public ImmutableArray<byte> EncodeAwaitRelease(AwaitReleaseRequest request)
        {
            if (request == null) return default(ImmutableArray<byte>);
            try
            {
                using (var s = new MemoryStream())
                using (var w = new BinaryWriter(s, new UTF8Encoding(false, true), true))
                {
                    Head(s, w, AwaitReleaseTag);
                    WriteBinding(s, w, request.Binding);
                    WriteText(s, w, request.TerminalIdentity);
                    return ImmutableArray.Create(s.ToArray());
                }
            }
            catch (ArgumentException) { return default(ImmutableArray<byte>); }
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
            if (answer == null) return default(ImmutableArray<byte>);
            try
            {
                using (var s = new MemoryStream())
                using (var w = new BinaryWriter(s, new UTF8Encoding(false, true), true))
                {
                    Head(s, w, ActivationAnswerTag);
                    WriteEnum(s, w, (int)answer.Status, (int)RunActivationStatus.PredecessorWriterBusy);
                    WriteBinding(s, w, answer.Binding);
                    WriteFlag(s, w, answer.Policy.HasValue);
                    if (answer.Policy.HasValue) WriteEnum(s, w, (int)answer.Policy.Value, (int)FrozenPolicyKind.Unavailable);
                    WriteEnum(s, w, (int)answer.Refusal, (int)RefusalExplanation.CommandLimitReached);
                    return ImmutableArray.Create(s.ToArray());
                }
            }
            catch (ArgumentException) { return default(ImmutableArray<byte>); }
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
                    var status = (RunActivationStatus)ReadEnum(r, (int)RunActivationStatus.PredecessorWriterBusy);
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
            if (answer == null) return default(ImmutableArray<byte>);
            try
            {
                using (var s = new MemoryStream())
                using (var w = new BinaryWriter(s, new UTF8Encoding(false, true), true))
                {
                    Head(s, w, LineAnswerTag);
                    WriteEnum(s, w, (int)answer.Status, (int)LineStatus.Unestablished);
                    WriteText(s, w, answer.Message);
                    WriteEnum(s, w, (int)answer.Continuation, (int)ContinuationKind.Stop);
                    WriteTerminal(s, w, answer.Terminal);
                    WriteEnum(s, w, (int)answer.Persistence, (int)TerminalPersistence.Durable);
                    WriteText(s, w, answer.ObservedValue);
                    return ImmutableArray.Create(s.ToArray());
                }
            }
            catch (ArgumentException) { return default(ImmutableArray<byte>); }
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
                    string observedValue = ReadText(s, r);
                    if (s.Position != s.Length) return null;
                    return new LineAnswer(status, message, continuation, terminal, persistence, observedValue);
                }
            }
            catch (EndOfStreamException) { return null; }
            catch (ArgumentException) { return null; }
        }

        public ImmutableArray<byte> EncodeEndAnswer(EndAnswer answer)
        {
            if (answer == null) return default(ImmutableArray<byte>);
            try
            {
                using (var s = new MemoryStream())
                using (var w = new BinaryWriter(s, new UTF8Encoding(false, true), true))
                {
                    Head(s, w, EndAnswerTag);
                    WriteEnum(s, w, (int)answer.Status, (int)EndStatus.Cancelled);
                    WriteTerminal(s, w, answer.Terminal);
                    WriteFlag(s, w, answer.ReleaseOwed);
                    WriteBlockers(s, w, answer.Blockers);
                    WriteFault(s, w, answer.LastFault);
                    return ImmutableArray.Create(s.ToArray());
                }
            }
            catch (ArgumentException) { return default(ImmutableArray<byte>); }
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
                    LifecycleFaultObservation fault = ReadFault(s, r);
                    if (s.Position != s.Length) return null;
                    return new EndAnswer(status, terminal, releaseOwed, blockers, fault);
                }
            }
            catch (EndOfStreamException) { return null; }
            catch (ArgumentException) { return null; }
        }

        public ImmutableArray<byte> EncodeReleaseAnswer(ReleaseAnswer answer)
        {
            if (answer == null) return default(ImmutableArray<byte>);
            try
            {
                using (var s = new MemoryStream())
                using (var w = new BinaryWriter(s, new UTF8Encoding(false, true), true))
                {
                    Head(s, w, ReleaseAnswerTag);
                    WriteEnum(s, w, (int)answer.Status, (int)ReleaseStatus.Cancelled);
                    WriteBlockers(s, w, answer.Blockers);
                    WriteFault(s, w, answer.LastFault);
                    WriteTerminal(s, w, answer.Terminal);
                    return ImmutableArray.Create(s.ToArray());
                }
            }
            catch (ArgumentException) { return default(ImmutableArray<byte>); }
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
                    LifecycleFaultObservation fault = ReadFault(s, r);
                    TerminalSnapshot terminal = ReadTerminal(s, r);
                    if (s.Position != s.Length) return null;
                    return new ReleaseAnswer(status, blockers, fault, terminal);
                }
            }
            catch (EndOfStreamException) { return null; }
            catch (ArgumentException) { return null; }
        }

        public ImmutableArray<byte> EncodeTimeout(TimeoutNotice notice)
        {
            if (notice == null) return default(ImmutableArray<byte>);
            try
            {
                using (var s = new MemoryStream())
                using (var w = new BinaryWriter(s, new UTF8Encoding(false, true), true))
                {
                    Head(s, w, TimeoutTag);
                    WriteTime(s, w, notice.Lapsed);
                    WriteEnum(s, w, (int)notice.Stop, (int)StopStanding.Unknown);
                    WriteEnum(s, w, (int)notice.Persistence, (int)TerminalPersistence.Durable);
                    WriteTerminal(s, w, notice.Terminal);
                    return ImmutableArray.Create(s.ToArray());
                }
            }
            catch (ArgumentException) { return default(ImmutableArray<byte>); }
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

        //◆ BoundInference:
        //◆   From:       The bounded payload copy.
        //◆   Warrants:   Null means the payload was missing or over the ceiling.
        private byte[] Bytes(ImmutableArray<byte> payload)
        {
            if (payload.IsDefault || payload.Length > _ceiling) return null;
            byte[] bytes = new byte[payload.Length];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = payload[i];
            return bytes;
        }

        //◆ Invariant:    A write exceeding the ceiling throws ArgumentException before writing the field. The encoder
        //◆               catches it.
        private void Need(MemoryStream s, long bytes)
        {
            if (s.Length + bytes > _ceiling) throw new ArgumentException("payload");
        }

        private void Head(MemoryStream s, BinaryWriter w, byte tag)
        {
            Need(s, 2);
            w.Write(Version);
            w.Write(tag);
        }

        private static bool Head(BinaryReader r, byte tag)
        {
            return r.ReadByte() == Version && r.ReadByte() == tag;
        }

        private void WriteFlag(MemoryStream s, BinaryWriter w, bool value)
        {
            Need(s, 1);
            w.Write(value ? (byte)1 : (byte)0);
        }

        //◆ Invariant:    Probe kinds write two present texts after the attribute name. The encoder refuses a probe
        //◆               missing either side.
        //◆ Invariant:    A table row and a selected-option count write the key element after the attribute name.
        //◆               A selected-option count requires it. All other kinds leave it absent.
        private void WriteReadSelection(MemoryStream s, BinaryWriter w, BrowserReadSelection value)
        {
            WriteFlag(s, w, value != null);
            if (value == null) return;
            WriteEnum(s, w, (int)value.Kind, (int)BrowserReadKind.SelectedOptionMatchCount);
            WriteText(s, w, value.KeyColumn);
            WriteText(s, w, value.RowKey);
            WriteTexts(s, w, value.Columns);
            WriteText(s, w, value.AttributeName);
            if (value.Kind == BrowserReadKind.SelectedOptionMatchCount && string.IsNullOrEmpty(value.KeyElement))
                throw new ArgumentException("key element");
            if (HasKeyElement(value.Kind)) WriteText(s, w, value.KeyElement);
            else if (value.KeyElement != null) throw new ArgumentException("key element");
            if (!Probe(value.Kind)) return;
            if (value.ProbeValue == null || value.ProbeText == null) throw new ArgumentException("probe");
            WriteText(s, w, value.ProbeValue);
            WriteText(s, w, value.ProbeText);
        }

        private static BrowserReadSelection ReadReadSelection(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            var kind = (BrowserReadKind)ReadEnum(r, (int)BrowserReadKind.SelectedOptionMatchCount);
            string keyColumn = ReadText(s, r);
            string rowKey = ReadText(s, r);
            ImmutableArray<string> columns = ReadTexts(s, r);
            string attributeName = ReadText(s, r);
            string keyElement = HasKeyElement(kind) ? ReadText(s, r) : null;
            if (kind == BrowserReadKind.SelectedOptionMatchCount && string.IsNullOrEmpty(keyElement))
                throw new ArgumentException("key element");
            if (!Probe(kind))
                return new BrowserReadSelection(kind, keyColumn, rowKey, columns, attributeName, keyElement: keyElement);
            string probeValue = ReadText(s, r);
            if (probeValue == null) throw new ArgumentException("probe");
            string probeText = ReadText(s, r);
            if (probeText == null) throw new ArgumentException("probe");
            return new BrowserReadSelection(kind, keyColumn, rowKey, columns, attributeName, probeValue, probeText);
        }

        private static bool Probe(BrowserReadKind kind)
        {
            return kind == BrowserReadKind.TextProbeFull || kind == BrowserReadKind.TextProbePartial;
        }

        private static bool HasKeyElement(BrowserReadKind kind)
        {
            return kind == BrowserReadKind.TableRow || kind == BrowserReadKind.SelectedOptionMatchCount;
        }

        //◆ Invariant:    Write one presence flag and, when present, exactly one flag per expected value. Use the
        //◆               expected-values count, with no second count. Refuse a present vector with zero expected values
        //◆               or a mismatched length.
        private void WritePatternFlags(MemoryStream s, BinaryWriter w, ImmutableArray<string> expected,
            ImmutableArray<bool> flags)
        {
            if (flags.IsDefault) { WriteFlag(s, w, false); return; }
            int count = expected.IsDefault ? 0 : expected.Length;
            if (count == 0 || flags.Length != count) throw new ArgumentException("pattern flags");
            WriteFlag(s, w, true);
            for (int at = 0; at < flags.Length; at++) WriteFlag(s, w, flags[at]);
        }

        //◆ Invariant:    Read the absent flag or exactly the canonical flags demanded by the expected-values count.
        //◆               Refuse a truncated vector or presence with zero expected values.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Reject an empty but present flags vector in both directions.
        //◇   Because:    It marks no expected-value position and the record cannot frame it.
        private static ImmutableArray<bool> ReadPatternFlags(BinaryReader r, ImmutableArray<string> expected)
        {
            if (!ReadFlag(r)) return default(ImmutableArray<bool>);
            int count = expected.IsDefault ? 0 : expected.Length;
            if (count == 0) throw new ArgumentException("pattern flags");
            bool[] flags = new bool[count];
            for (int at = 0; at < count; at++) flags[at] = ReadFlag(r);
            return ImmutableArray.Create(flags);
        }

        //◆ Invariant:    Only an activation writes the declared-request presence flag, then, when present, method,
        //◆               origin, path, status, close ticks and the counted body paths. A declaration on any other
        //◆               intent is unencodable.
        private void WriteDeclaredRequest(MemoryStream s, BinaryWriter w, CommandIntent intent, ExpectedRequest value)
        {
            if (intent != CommandIntent.ActivateTarget)
            {
                if (value != null) throw new ArgumentException("expected request");
                return;
            }
            WriteFlag(s, w, value != null);
            if (value == null) return;
            WriteText(s, w, value.Method);
            WriteText(s, w, value.Origin);
            WriteText(s, w, value.Path);
            WriteInt(s, w, value.Status);
            WriteLong(s, w, value.CloseAfter.Ticks);
            WriteTexts(s, w, value.BodyFields);
        }

        //◆ Invariant:    Read the presence flag only after an activation. Field validity stays with the rules owner.
        private static ExpectedRequest ReadDeclaredRequest(MemoryStream s, BinaryReader r, CommandIntent intent)
        {
            if (intent != CommandIntent.ActivateTarget || !ReadFlag(r)) return null;
            string method = ReadText(s, r);
            string origin = ReadText(s, r);
            string path = ReadText(s, r);
            int status = r.ReadInt32();
            TimeSpan closeAfter = new TimeSpan(r.ReadInt64());
            //◆ Invariant:    Body paths are always counted; the absent-list count is damage, not an empty list.
            ImmutableArray<string> bodyFields = ReadTexts(s, r);
            if (bodyFields.IsDefault) throw new ArgumentException("body fields");
            return new ExpectedRequest(method, origin, path, status, closeAfter, bodyFields);
        }

        private void WriteInt(MemoryStream s, BinaryWriter w, int value)
        {
            Need(s, 4);
            w.Write(value);
        }

        private void WriteLong(MemoryStream s, BinaryWriter w, long value)
        {
            Need(s, 8);
            w.Write(value);
        }

        //◆ Invariant:    The encoder rejects enum values outside the same 0..last range the decoder admits.
        private void WriteEnum(MemoryStream s, BinaryWriter w, int value, int last)
        {
            if (value < 0 || value > last) throw new ArgumentException("enum");
            WriteInt(s, w, value);
        }

        private static bool ReadFlag(BinaryReader r)
        {
            byte value = r.ReadByte();
            if (value > 1) throw new ArgumentException("flag");
            return value == 1;
        }

        //◆ Precondition: The admitted enum values are contiguous from 0 to the declared last value.
        private static int ReadEnum(BinaryReader r, int last)
        {
            int value = r.ReadInt32();
            if (value < 0 || value > last) throw new ArgumentException("enum");
            return value;
        }

        private void WriteText(MemoryStream s, BinaryWriter w, string value)
        {
            if (value == null)
            {
                WriteInt(s, w, -1);
                return;
            }
            Need(s, 4 + 2L * value.Length);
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

        private void WriteTexts(MemoryStream s, BinaryWriter w, ImmutableArray<string> values)
        {
            if (values.IsDefault)
            {
                WriteInt(s, w, -1);
                return;
            }
            WriteInt(s, w, values.Length);
            foreach (string value in values) WriteText(s, w, value);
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

        private void WriteBlockers(MemoryStream s, BinaryWriter w, ImmutableArray<ReleaseBlocker> values)
        {
            if (values.IsDefault)
            {
                WriteInt(s, w, -1);
                return;
            }
            WriteInt(s, w, values.Length);
            foreach (ReleaseBlocker value in values) WriteEnum(s, w, (int)value, (int)ReleaseBlocker.LifecycleFault);
        }

        private static ImmutableArray<ReleaseBlocker> ReadBlockers(MemoryStream s, BinaryReader r)
        {
            int count = r.ReadInt32();
            if (count == -1) return default(ImmutableArray<ReleaseBlocker>);
            if (count < 0 || (long)count * 4 > s.Length - s.Position) throw new ArgumentException("blockers");
            ReleaseBlocker[] items = new ReleaseBlocker[count];
            for (int i = 0; i < count; i++) items[i] = (ReleaseBlocker)ReadEnum(r, (int)ReleaseBlocker.LifecycleFault);
            return ImmutableArray.Create(items);
        }

        private void WriteFault(MemoryStream s, BinaryWriter w, LifecycleFaultObservation value)
        {
            WriteFlag(s, w, value != null);
            if (value == null) return;
            WriteEnum(s, w, (int)value.Category, (int)LifecycleFaultCategory.Unexpected);
            WriteFlag(s, w, value.Phase.HasValue);
            if (value.Phase.HasValue) WriteEnum(s, w, (int)value.Phase.Value, (int)LifecycleFaultPhase.Released);
            WriteFlag(s, w, value.Step.HasValue);
            if (value.Step.HasValue) WriteEnum(s, w, (int)value.Step.Value, (int)LifecycleFaultStep.CaptureBoundary);
            WriteTime(s, w, value.Observed);
        }

        private static LifecycleFaultObservation ReadFault(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            var category = (LifecycleFaultCategory)ReadEnum(r, (int)LifecycleFaultCategory.Unexpected);
            LifecycleFaultPhase? phase = ReadFlag(r) ? (LifecycleFaultPhase?)ReadEnum(r, (int)LifecycleFaultPhase.Released) : null;
            LifecycleFaultStep? step = ReadFlag(r) ? (LifecycleFaultStep?)ReadEnum(r, (int)LifecycleFaultStep.CaptureBoundary) : null;
            return new LifecycleFaultObservation(category, phase, step, ReadTime(s, r));
        }

        private void WriteMoment(MemoryStream s, BinaryWriter w, DateTimeOffset value)
        {
            WriteLong(s, w, value.Ticks);
            WriteLong(s, w, value.Offset.Ticks);
        }

        private static DateTimeOffset ReadMoment(BinaryReader r)
        {
            long ticks = r.ReadInt64();
            long offset = r.ReadInt64();
            if (offset % TimeSpan.TicksPerMinute != 0 || offset > MaximumOffsetTicks || offset < -MaximumOffsetTicks) throw new ArgumentException("offset");
            return new DateTimeOffset(ticks, new TimeSpan(offset));
        }

        private void WriteReferences(MemoryStream s, BinaryWriter w, ExternalReferences value)
        {
            WriteFlag(s, w, value != null);
            if (value == null) return;
            WriteText(s, w, value.Run);
            WriteText(s, w, value.Test);
            WriteText(s, w, value.Attempt);
        }

        private static ExternalReferences ReadReferences(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string run = ReadText(s, r);
            string test = ReadText(s, r);
            string attempt = ReadText(s, r);
            return new ExternalReferences(run, test, attempt);
        }

        private void WriteProcess(MemoryStream s, BinaryWriter w, ProcessRef value)
        {
            WriteFlag(s, w, value != null);
            if (value == null) return;
            WriteInt(s, w, value.Pid);
            WriteMoment(s, w, value.StartTime);
            WriteFlag(s, w, value.Scope != null);
            if (value.Scope == null) return;
            WriteText(s, w, value.Scope.ScopeId);
            WriteEnum(s, w, (int)value.Scope.Kind, (int)OwnedScopeKind.SharedWorker);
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

        private void WriteBinding(MemoryStream s, BinaryWriter w, ExecutionBinding value)
        {
            WriteFlag(s, w, value != null);
            if (value == null) return;
            WriteFlag(s, w, value.Root != null);
            if (value.Root != null) WriteText(s, w, value.Root.Identity);
            WriteText(s, w, value.ExecutionId);
            WriteText(s, w, value.ActivationId);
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

        private void WritePredecessor(MemoryStream s, BinaryWriter w, RunnerPredecessor value)
        {
            WriteFlag(s, w, value != null);
            if (value == null) return;
            WriteEnum(s, w, (int)value.Standing, (int)PredecessorStanding.Unreleased);
            WriteText(s, w, value.InvocationId);
            WriteBinding(s, w, value.Execution);
            WriteText(s, w, value.ReportedTerminalIdentity);
            WriteFlag(s, w, value.ActivationAcknowledged);
            WriteProcess(s, w, value.Host);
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

        private void WriteTime(MemoryStream s, BinaryWriter w, ObservationTime value)
        {
            WriteFlag(s, w, value != null);
            if (value == null) return;
            WriteText(s, w, value.ClockDomain);
            WriteFlag(s, w, value.SourceKnown);
            WriteLong(s, w, value.SourceTick);
            WriteLong(s, w, value.ReceiptTick);
            WriteEnum(s, w, (int)value.UtcDisposition, (int)Disposition.Unavailable);
            WriteMoment(s, w, value.UtcBefore);
            WriteMoment(s, w, value.UtcAfter);
            WriteEnum(s, w, (int)value.Shape, (int)TimeShape.Interval);
            WriteLong(s, w, value.Precision.Ticks);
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

        private void WriteTerminal(MemoryStream s, BinaryWriter w, TerminalSnapshot value)
        {
            WriteFlag(s, w, value != null);
            if (value == null) return;
            WriteText(s, w, value.Identity);
            WriteEnum(s, w, (int)value.Outcome, (int)TerminalOutcome.Interrupted);
            WriteLong(s, w, value.AdmittedThroughSequence);
            WriteLong(s, w, value.Revision);
            WriteTime(s, w, value.Observed);
            WriteFlag(s, w, value.Basis != null);
            if (value.Basis == null) return;
            WriteEnum(s, w, (int)value.Basis.Kind, (int)BasisKind.Lifecycle);
            WriteText(s, w, value.Basis.FactId);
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
