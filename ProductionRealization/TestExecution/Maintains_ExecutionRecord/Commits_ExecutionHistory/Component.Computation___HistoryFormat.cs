// ◆ Codec, digests and bounds of the history record; decides no outcome.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] lifecycle closure scope, exact neutral session target and original source/receipt/closure times
    //   survive encode/decode unchanged with the fact. No scope or temporal order is inferred during decoding.
    // [Constraint] lossless: every field of the record is kept exactly, null distinct from empty text and a missing
    //   (default) array distinct from an empty one; text is raw UTF-16 code units, so unpaired surrogates survive. The
    //   frame is private to this unit: only this codec reads or writes its layout.
    internal static class HistoryFormat
    {
        // [Constraint] the whole frame bound; PRODUCT's 10,000 commands and 10,000 facts must fit with their bounded
        //   details, and a larger frame is refused as Oversize, never truncated.
        internal const int MaxRecordBytes = 64 * 1024 * 1024;
        internal const int Version = 1;
        private const long Magic = 0x5453494841474547;
        private const int DigestBytes = 32;
        private const int HeaderBytes = 8 + 4 + 4 + DigestBytes;

        internal static byte[] Encode(HistoryRecord record)
        {
            byte[] payload;
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                WriteBinding(writer, record.Binding);
                writer.Write(record.Revision);
                WriteActivation(writer, record.Activation);
                WriteCommands(writer, record.Commands);
                writer.Write(record.CommandHighWater);
                WriteEvents(writer, record.Events);
                WriteTerminal(writer, record.Terminal);
                WriteClosure(writer, record.RecordingClosure);
                writer.Flush();
                payload = stream.ToArray();
            }
            byte[] digest;
            using (var sha = new SHA256Managed()) { digest = sha.ComputeHash(payload); }
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                writer.Write(Magic);
                writer.Write(Version);
                writer.Write(payload.Length);
                writer.Write(digest);
                writer.Write(payload);
                writer.Flush();
                return stream.ToArray();
            }
        }

        // [Constraint] validates the whole frame (bound, format, digest) and reads only its binding and revision.
        internal static HistoryDecoding Inspect(byte[] bytes, ExecutionBinding binding) { return Read(bytes, binding, false); }

        internal static HistoryDecoding Decode(byte[] bytes, ExecutionBinding binding) { return Read(bytes, binding, true); }

        // [Constraint] SHA-256 of the exact bytes, lowercase hex: identifies one submitted frame on read-back.
        internal static string Digest(byte[] bytes)
        {
            byte[] hash;
            using (var sha = new SHA256Managed()) { hash = sha.ComputeHash(bytes); }
            const string hex = "0123456789abcdef";
            char[] text = new char[hash.Length * 2];
            for (int i = 0; i < hash.Length; i++)
            {
                text[2 * i] = hex[hash[i] >> 4];
                text[2 * i + 1] = hex[hash[i] & 15];
            }
            return new string(text);
        }

        private static HistoryDecoding Read(byte[] bytes, ExecutionBinding binding, bool full)
        {
            if (bytes == null || bytes.Length < HeaderBytes) return new HistoryDecoding(HistoryFrameStatus.Corrupt, 0, null);
            if (bytes.Length > MaxRecordBytes) return new HistoryDecoding(HistoryFrameStatus.Oversize, 0, null);
            try
            {
                using (var stream = new MemoryStream(bytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    if (reader.ReadInt64() != Magic) return new HistoryDecoding(HistoryFrameStatus.Corrupt, 0, null);
                    if (reader.ReadInt32() != Version) return new HistoryDecoding(HistoryFrameStatus.Incompatible, 0, null);
                    int length = reader.ReadInt32();
                    if (length != bytes.Length - HeaderBytes) return new HistoryDecoding(HistoryFrameStatus.Corrupt, 0, null);
                    byte[] hash;
                    using (var sha = new SHA256Managed()) { hash = sha.ComputeHash(bytes, HeaderBytes, length); }
                    for (int i = 0; i < DigestBytes; i++)
                        if (hash[i] != bytes[16 + i]) return new HistoryDecoding(HistoryFrameStatus.Corrupt, 0, null);
                    for (int i = 0; i < DigestBytes / 8; i++) reader.ReadInt64();
                    ExecutionBinding stored = ReadBinding(stream, reader);
                    long revision = reader.ReadInt64();
                    if (!SameBinding(stored, binding)) return new HistoryDecoding(HistoryFrameStatus.Foreign, revision, null);
                    if (!full) return new HistoryDecoding(HistoryFrameStatus.Valid, revision, null);
                    ActivationSnapshot activation = ReadActivation(stream, reader);
                    ImmutableArray<CommandFact> commands = ReadCommands(stream, reader);
                    long highWater = reader.ReadInt64();
                    ImmutableArray<LifecycleFact> events = ReadEvents(stream, reader);
                    TerminalSnapshot terminal = ReadTerminal(stream, reader);
                    CommandRecordingClosure closure = ReadClosure(stream, reader);
                    if (stream.Position != stream.Length) return new HistoryDecoding(HistoryFrameStatus.Corrupt, 0, null);
                    return new HistoryDecoding(HistoryFrameStatus.Valid, revision, new HistoryRecord(stored, revision, activation, commands, highWater, events, terminal, closure));
                }
            }
            // [Constraint] a short payload or malformed field of a digest-valid frame is still Corrupt, never a partial
            //   record.
            catch (EndOfStreamException) { return new HistoryDecoding(HistoryFrameStatus.Corrupt, 0, null); }
            catch (ArgumentException) { return new HistoryDecoding(HistoryFrameStatus.Corrupt, 0, null); }
        }

        private static bool SameBinding(ExecutionBinding stored, ExecutionBinding expected)
        {
            if (stored == null || expected == null || stored.Root == null || expected.Root == null) return false;
            return string.Equals(stored.Root.Identity, expected.Root.Identity) && string.Equals(stored.ExecutionId, expected.ExecutionId) && string.Equals(stored.ActivationId, expected.ActivationId);
        }

        // ---- primitives

        private static void WriteText(BinaryWriter w, string value)
        {
            if (value == null) { w.Write((byte)0); return; }
            w.Write((byte)1);
            w.Write(value.Length);
            for (int i = 0; i < value.Length; i++) w.Write((ushort)value[i]);
        }

        private static string ReadText(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            int length = r.ReadInt32();
            if (length < 0 || (long)length * 2 > s.Length - s.Position) throw new ArgumentException("text length");
            char[] text = new char[length];
            for (int i = 0; i < length; i++) text[i] = (char)r.ReadUInt16();
            return new string(text);
        }

        private static void WriteFlag(BinaryWriter w, bool value) { w.Write(value ? (byte)1 : (byte)0); }

        private static bool ReadFlag(BinaryReader r)
        {
            byte value = r.ReadByte();
            if (value > 1) throw new ArgumentException("flag");
            return value == 1;
        }

        private static void WriteSpan(BinaryWriter w, TimeSpan value) { w.Write(value.Ticks); }
        private static TimeSpan ReadSpan(BinaryReader r) { return new TimeSpan(r.ReadInt64()); }

        private static void WriteMoment(BinaryWriter w, DateTimeOffset value) { w.Write(value.Ticks); w.Write(value.Offset.Ticks); }

        private static DateTimeOffset ReadMoment(BinaryReader r)
        {
            long ticks = r.ReadInt64();
            long offset = r.ReadInt64();
            return new DateTimeOffset(ticks, new TimeSpan(offset));
        }

        private static int ReadCount(MemoryStream s, BinaryReader r)
        {
            int count = r.ReadInt32();
            if (count < 0 || count > s.Length - s.Position) throw new ArgumentException("count");
            return count;
        }

        private static void WriteTexts(BinaryWriter w, ImmutableArray<string> values)
        {
            WriteFlag(w, !values.IsDefault);
            if (values.IsDefault) return;
            w.Write(values.Length);
            foreach (string value in values) WriteText(w, value);
        }

        private static ImmutableArray<string> ReadTexts(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return default(ImmutableArray<string>);
            string[] items = new string[ReadCount(s, r)];
            for (int i = 0; i < items.Length; i++) items[i] = ReadText(s, r);
            return ImmutableArray.Create(items);
        }

        // ---- identity and time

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
            StorageRoot root = ReadFlag(r) ? new StorageRoot(ReadText(s, r)) : null;
            string executionId = ReadText(s, r);
            string activationId = ReadText(s, r);
            return new ExecutionBinding(root, executionId, activationId);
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
            WriteSpan(w, value.Precision);
        }

        private static ObservationTime ReadTime(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string domain = ReadText(s, r);
            bool sourceKnown = ReadFlag(r);
            long sourceTick = r.ReadInt64();
            long receiptTick = r.ReadInt64();
            Disposition utc = (Disposition)r.ReadInt32();
            DateTimeOffset before = ReadMoment(r);
            DateTimeOffset after = ReadMoment(r);
            TimeShape shape = (TimeShape)r.ReadInt32();
            TimeSpan precision = ReadSpan(r);
            return new ObservationTime(domain, sourceKnown, sourceTick, receiptTick, utc, before, after, shape, precision);
        }

        // ---- activation

        private static void WriteActivation(BinaryWriter w, ActivationSnapshot value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            WriteBinding(w, value.Binding);
            WriteText(w, value.InvocationId);
            WriteReferences(w, value.ExternalReferences);
            WriteFlag(w, value.Settings != null);
            if (value.Settings != null)
            {
                WriteSpan(w, value.Settings.ExecutionDuration);
                WriteFlag(w, value.Settings.DurationOverridden);
                w.Write(value.Settings.SoftFailureMaximum);
                WriteFlag(w, value.Settings.SoftFailureOverridden);
            }
            WritePolicy(w, value.Policy);
            WriteFlag(w, value.Deadline != null);
            if (value.Deadline != null)
            {
                w.Write(value.Deadline.ArmedMonotonicTick);
                WriteText(w, value.Deadline.BootDomain);
                WriteSpan(w, value.Deadline.Duration);
            }
            WriteTime(w, value.Activated);
            w.Write(value.Revision);
            WriteText(w, value.MeaningDigest);
            w.Write(value.LiveEpoch);
        }

        private static ActivationSnapshot ReadActivation(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            ExecutionBinding binding = ReadBinding(s, r);
            string invocationId = ReadText(s, r);
            ExternalReferences references = ReadReferences(s, r);
            LifecycleSettings settings = null;
            if (ReadFlag(r))
            {
                TimeSpan duration = ReadSpan(r);
                bool durationOverridden = ReadFlag(r);
                int softMaximum = r.ReadInt32();
                bool softOverridden = ReadFlag(r);
                settings = new LifecycleSettings(duration, durationOverridden, softMaximum, softOverridden);
            }
            FrozenPolicyResolution policy = ReadPolicy(s, r);
            DeadlineCoordinates deadline = null;
            if (ReadFlag(r))
            {
                long tick = r.ReadInt64();
                string domain = ReadText(s, r);
                deadline = new DeadlineCoordinates(tick, domain, ReadSpan(r));
            }
            ObservationTime activated = ReadTime(s, r);
            long revision = r.ReadInt64();
            string meaningDigest = ReadText(s, r);
            long liveEpoch = r.ReadInt64();
            return new ActivationSnapshot(binding, invocationId, references, settings, policy, deadline, activated, revision, meaningDigest, liveEpoch);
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
            return new ExternalReferences(run, test, ReadText(s, r));
        }

        private static void WritePolicy(BinaryWriter w, FrozenPolicyResolution value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            w.Write((int)value.Kind);
            WriteText(w, value.Digest);
            WriteTerms(w, value.Terms);
            w.Write((int)value.InvalidReason);
        }

        private static FrozenPolicyResolution ReadPolicy(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            FrozenPolicyKind kind = (FrozenPolicyKind)r.ReadInt32();
            string digest = ReadText(s, r);
            PolicyTerms terms = ReadTerms(s, r);
            return new FrozenPolicyResolution(kind, digest, terms, (InvalidSettingsReason)r.ReadInt32());
        }

        private static void WriteTerms(BinaryWriter w, PolicyTerms value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            WriteText(w, value.SchemaVersion);
            WriteFlag(w, !value.Obligations.IsDefault);
            if (!value.Obligations.IsDefault)
            {
                w.Write(value.Obligations.Length);
                foreach (EvidenceObligation obligation in value.Obligations)
                {
                    WriteFlag(w, obligation != null);
                    if (obligation == null) continue;
                    w.Write((int)obligation.Source);
                    w.Write((int)obligation.Requirement);
                    WriteFlag(w, obligation.TriggerClass.HasValue);
                    if (obligation.TriggerClass.HasValue) w.Write((int)obligation.TriggerClass.Value);
                }
            }
            CaptureTerms capture = value.Capture;
            WriteFlag(w, capture != null);
            if (capture != null)
            {
                WriteSpan(w, capture.FrameCadence);
                w.Write(capture.FrameWidth);
                w.Write(capture.FrameHeight);
                w.Write(capture.JpegQuality);
                w.Write(capture.MaxJpegBytes);
                WriteSpan(w, capture.LeadIn);
                WriteSpan(w, capture.ActiveProtectionMaximum);
                w.Write(capture.MaxFramesPerWindow);
                w.Write(capture.MaxWindows);
                w.Write(capture.MaxExecutionFrames);
                w.Write(capture.EvidenceByteBound);
                w.Write(capture.RequiredReserveBytes);
                WriteSpan(w, capture.SampleCadence);
                w.Write(capture.MaxOwedRecords);
            }
            VideoSpecification video = value.Video;
            WriteFlag(w, video != null);
            if (video != null)
            {
                w.Write(video.Width);
                w.Write(video.Height);
                w.Write(video.FramesPerSecond);
                w.Write(video.TargetBitsPerSecond);
                w.Write(video.MaxVideoBytes);
                w.Write(video.QueueFrames);
                w.Write(video.QueueBytes);
                w.Write(video.MaxVideoJobs);
            }
            AdmissionTerms admission = value.Admission;
            WriteFlag(w, admission != null);
            if (admission != null)
            {
                w.Write(admission.StartBelowCpuPercent);
                w.Write(admission.PauseAtCpuPercent);
                WriteText(w, admission.ExclusionScope);
                WriteSpan(w, admission.WorkerIdleBound);
            }
        }

        private static PolicyTerms ReadTerms(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string schema = ReadText(s, r);
            ImmutableArray<EvidenceObligation> obligations = default(ImmutableArray<EvidenceObligation>);
            if (ReadFlag(r))
            {
                EvidenceObligation[] items = new EvidenceObligation[ReadCount(s, r)];
                for (int i = 0; i < items.Length; i++)
                {
                    if (!ReadFlag(r)) continue;
                    EvidenceSourceKind source = (EvidenceSourceKind)r.ReadInt32();
                    EvidenceRequirement requirement = (EvidenceRequirement)r.ReadInt32();
                    TriggerClass? trigger = ReadFlag(r) ? (TriggerClass)r.ReadInt32() : (TriggerClass?)null;
                    items[i] = new EvidenceObligation(source, requirement, trigger);
                }
                obligations = ImmutableArray.Create(items);
            }
            CaptureTerms capture = null;
            if (ReadFlag(r))
            {
                TimeSpan cadence = ReadSpan(r);
                int width = r.ReadInt32();
                int height = r.ReadInt32();
                int quality = r.ReadInt32();
                long maxJpeg = r.ReadInt64();
                TimeSpan leadIn = ReadSpan(r);
                TimeSpan protection = ReadSpan(r);
                int perWindow = r.ReadInt32();
                int windows = r.ReadInt32();
                int frames = r.ReadInt32();
                long byteBound = r.ReadInt64();
                long reserve = r.ReadInt64();
                TimeSpan sample = ReadSpan(r);
                int owed = r.ReadInt32();
                capture = new CaptureTerms(cadence, width, height, quality, maxJpeg, leadIn, protection, perWindow, windows, frames, byteBound, reserve, sample, owed);
            }
            VideoSpecification video = null;
            if (ReadFlag(r))
            {
                int width = r.ReadInt32();
                int height = r.ReadInt32();
                int fps = r.ReadInt32();
                int bits = r.ReadInt32();
                long maxBytes = r.ReadInt64();
                int queueFrames = r.ReadInt32();
                long queueBytes = r.ReadInt64();
                video = new VideoSpecification(width, height, fps, bits, maxBytes, queueFrames, queueBytes, r.ReadInt32());
            }
            AdmissionTerms admission = null;
            if (ReadFlag(r))
            {
                int start = r.ReadInt32();
                int pause = r.ReadInt32();
                string scope = ReadText(s, r);
                admission = new AdmissionTerms(start, pause, scope, ReadSpan(r));
            }
            return new PolicyTerms(schema, obligations, capture, video, admission);
        }

        // ---- commands

        private static void WriteCommands(BinaryWriter w, ImmutableArray<CommandFact> values)
        {
            WriteFlag(w, !values.IsDefault);
            if (values.IsDefault) return;
            w.Write(values.Length);
            foreach (CommandFact value in values) WriteCommand(w, value);
        }

        private static ImmutableArray<CommandFact> ReadCommands(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return default(ImmutableArray<CommandFact>);
            CommandFact[] items = new CommandFact[ReadCount(s, r)];
            for (int i = 0; i < items.Length; i++) items[i] = ReadCommand(s, r);
            return ImmutableArray.Create(items);
        }

        private static void WriteCommand(BinaryWriter w, CommandFact value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            WriteAdmission(w, value.Admission);
            w.Write((int)value.Stage);
            EffectIssuance issuance = value.Issuance;
            WriteFlag(w, issuance != null);
            if (issuance != null)
            {
                WriteText(w, issuance.AttemptId);
                w.Write((int)issuance.Reason);
                WriteText(w, issuance.Justification);
                w.Write(issuance.IssuedRevision);
            }
            WriteResult(w, value.Result);
            w.Write((int)value.Uncertainty);
            w.Write((int)value.Continuation);
            w.Write(value.SoftFailureCount);
            w.Write(value.Revision);
        }

        private static CommandFact ReadCommand(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            CommandAdmission admission = ReadAdmission(s, r);
            CommandStage stage = (CommandStage)r.ReadInt32();
            EffectIssuance issuance = null;
            if (ReadFlag(r))
            {
                string attempt = ReadText(s, r);
                EffectReason reason = (EffectReason)r.ReadInt32();
                string justification = ReadText(s, r);
                issuance = new EffectIssuance(attempt, reason, justification, r.ReadInt64());
            }
            ObjectiveResult result = ReadResult(s, r);
            UncertaintyKind uncertainty = (UncertaintyKind)r.ReadInt32();
            ContinuationKind continuation = (ContinuationKind)r.ReadInt32();
            int softFailures = r.ReadInt32();
            return new CommandFact(admission, stage, issuance, result, uncertainty, continuation, softFailures, r.ReadInt64());
        }

        private static void WriteReference(BinaryWriter w, CommandReference value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            WriteText(w, value.ExecutionId);
            WriteText(w, value.AdmissionId);
            w.Write(value.Sequence);
        }

        private static CommandReference ReadReference(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string execution = ReadText(s, r);
            string admission = ReadText(s, r);
            return new CommandReference(execution, admission, r.ReadInt64());
        }

        private static void WriteAdmission(BinaryWriter w, CommandAdmission value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            WriteReference(w, value.Reference);
            ProtectedCommandMeaning meaning = value.Meaning;
            WriteFlag(w, meaning != null);
            if (meaning != null)
            {
                WriteText(w, meaning.AuthoredId);
                w.Write(meaning.Row);
                w.Write((int)meaning.Intent);
                WriteText(w, meaning.OriginalCommand);
                WriteText(w, meaning.OriginalTarget);
                WriteText(w, meaning.Group);
                WriteText(w, meaning.SessionId);
                WriteText(w, meaning.ProtectedInputDigest);
                w.Write((int)meaning.WaitIntent);
                WriteText(w, meaning.Page);
                WriteTexts(w, meaning.OriginalFields);
                WriteText(w, meaning.CollectionRowKey);
                WriteSpan(w, meaning.EffectiveTimeout);
                WriteText(w, meaning.TimeoutSource);
            }
            w.Write((int)value.Classification);
            WriteTime(w, value.Started);
            w.Write(value.Revision);
        }

        private static CommandAdmission ReadAdmission(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            CommandReference reference = ReadReference(s, r);
            ProtectedCommandMeaning meaning = null;
            if (ReadFlag(r))
            {
                string authoredId = ReadText(s, r);
                int row = r.ReadInt32();
                CommandIntent intent = (CommandIntent)r.ReadInt32();
                string command = ReadText(s, r);
                string target = ReadText(s, r);
                string group = ReadText(s, r);
                string session = ReadText(s, r);
                string inputDigest = ReadText(s, r);
                WaitIntent wait = (WaitIntent)r.ReadInt32();
                string page = ReadText(s, r);
                ImmutableArray<string> fields = ReadTexts(s, r);
                string rowKey = ReadText(s, r);
                TimeSpan timeout = ReadSpan(r);
                string timeoutSource = ReadText(s, r);
                meaning = new ProtectedCommandMeaning(authoredId, row, intent, command, target, group, session, inputDigest, wait, page, fields, rowKey, timeout, timeoutSource);
            }
            EffectiveClassification classification = (EffectiveClassification)r.ReadInt32();
            ObservationTime started = ReadTime(s, r);
            return new CommandAdmission(reference, meaning, classification, started, r.ReadInt64());
        }

        private static void WriteSession(BinaryWriter w, ObservedSession value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            WriteText(w, value.SessionId);
            w.Write(value.Occurrence);
        }

        private static ObservedSession ReadSession(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string id = ReadText(s, r);
            return new ObservedSession(id, r.ReadInt32());
        }

        private static void WriteResult(BinaryWriter w, ObjectiveResult value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            w.Write((int)value.Kind);
            WriteFlag(w, value.EffectObserved);
            WriteFlag(w, value.CompletionObserved);
            WriteText(w, value.ProviderCode);
            WriteFlag(w, !value.Details.IsDefault);
            if (!value.Details.IsDefault)
            {
                w.Write(value.Details.Length);
                foreach (CommandDetail detail in value.Details) WriteDetail(w, detail);
            }
            WriteFlag(w, !value.Diagnostics.IsDefault);
            if (!value.Diagnostics.IsDefault)
            {
                w.Write(value.Diagnostics.Length);
                foreach (ResultDiagnostic diagnostic in value.Diagnostics)
                {
                    WriteFlag(w, diagnostic != null);
                    if (diagnostic == null) continue;
                    WriteText(w, diagnostic.Kind);
                    WriteText(w, diagnostic.Message);
                    w.Write(diagnostic.OmittedBytes);
                    WriteTime(w, diagnostic.Observed);
                }
            }
            w.Write((int)value.DiagnosticsCollection);
            WriteFlag(w, !value.Polls.IsDefault);
            if (!value.Polls.IsDefault)
            {
                w.Write(value.Polls.Length);
                foreach (ResultPoll poll in value.Polls)
                {
                    WriteFlag(w, poll != null);
                    if (poll == null) continue;
                    w.Write(poll.Index);
                    WriteFlag(w, poll.Satisfied);
                    WriteTime(w, poll.Observed);
                }
            }
            WriteSession(w, value.Session);
            WriteTime(w, value.EffectStarted);
            WriteSpan(w, value.Elapsed);
            WriteTime(w, value.Observed);
        }

        private static ObjectiveResult ReadResult(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            ObjectiveResultKind kind = (ObjectiveResultKind)r.ReadInt32();
            bool effectObserved = ReadFlag(r);
            bool completionObserved = ReadFlag(r);
            string providerCode = ReadText(s, r);
            ImmutableArray<CommandDetail> details = default(ImmutableArray<CommandDetail>);
            if (ReadFlag(r))
            {
                CommandDetail[] items = new CommandDetail[ReadCount(s, r)];
                for (int i = 0; i < items.Length; i++) items[i] = ReadDetail(s, r);
                details = ImmutableArray.Create(items);
            }
            ImmutableArray<ResultDiagnostic> diagnostics = default(ImmutableArray<ResultDiagnostic>);
            if (ReadFlag(r))
            {
                ResultDiagnostic[] items = new ResultDiagnostic[ReadCount(s, r)];
                for (int i = 0; i < items.Length; i++)
                {
                    if (!ReadFlag(r)) continue;
                    string diagnosticKind = ReadText(s, r);
                    string message = ReadText(s, r);
                    int omitted = r.ReadInt32();
                    items[i] = new ResultDiagnostic(diagnosticKind, message, omitted, ReadTime(s, r));
                }
                diagnostics = ImmutableArray.Create(items);
            }
            DiagnosticsCollection collection = (DiagnosticsCollection)r.ReadInt32();
            ImmutableArray<ResultPoll> polls = default(ImmutableArray<ResultPoll>);
            if (ReadFlag(r))
            {
                ResultPoll[] items = new ResultPoll[ReadCount(s, r)];
                for (int i = 0; i < items.Length; i++)
                {
                    if (!ReadFlag(r)) continue;
                    int index = r.ReadInt32();
                    bool satisfied = ReadFlag(r);
                    items[i] = new ResultPoll(index, satisfied, ReadTime(s, r));
                }
                polls = ImmutableArray.Create(items);
            }
            ObservedSession session = ReadSession(s, r);
            ObservationTime effectStarted = ReadTime(s, r);
            TimeSpan elapsed = ReadSpan(r);
            ObservationTime observed = ReadTime(s, r);
            return new ObjectiveResult(kind, effectObserved, completionObserved, providerCode, details, diagnostics, collection, polls, session, effectStarted, elapsed, observed);
        }

        private static void WriteDetail(BinaryWriter w, CommandDetail value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            WriteText(w, value.Identity);
            WriteText(w, value.ParentIdentity);
            WriteText(w, value.Stage);
            w.Write((int)value.Observation);
            WriteTime(w, value.Observed);
            WriteFlag(w, !value.Cells.IsDefault);
            if (value.Cells.IsDefault) return;
            w.Write(value.Cells.Length);
            foreach (ComparisonCell cell in value.Cells)
            {
                WriteFlag(w, cell != null);
                if (cell == null) continue;
                w.Write(cell.Row);
                WriteText(w, cell.Column);
                WriteText(w, cell.ProtectedExpected);
                w.Write((int)cell.Observation);
                WriteText(w, cell.ProtectedObserved);
                WriteText(w, cell.Matcher);
                WriteFlag(w, cell.Matched);
            }
        }

        private static CommandDetail ReadDetail(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string identity = ReadText(s, r);
            string parent = ReadText(s, r);
            string stage = ReadText(s, r);
            Disposition observation = (Disposition)r.ReadInt32();
            ObservationTime observed = ReadTime(s, r);
            ImmutableArray<ComparisonCell> cells = default(ImmutableArray<ComparisonCell>);
            if (ReadFlag(r))
            {
                ComparisonCell[] items = new ComparisonCell[ReadCount(s, r)];
                for (int i = 0; i < items.Length; i++)
                {
                    if (!ReadFlag(r)) continue;
                    int row = r.ReadInt32();
                    string column = ReadText(s, r);
                    string expected = ReadText(s, r);
                    Disposition cellObservation = (Disposition)r.ReadInt32();
                    string observedText = ReadText(s, r);
                    string matcher = ReadText(s, r);
                    items[i] = new ComparisonCell(row, column, expected, cellObservation, observedText, matcher, ReadFlag(r));
                }
                cells = ImmutableArray.Create(items);
            }
            return new CommandDetail(identity, parent, stage, observation, observed, cells);
        }

        // ---- lifecycle, terminal and closure

        private static void WriteEvents(BinaryWriter w, ImmutableArray<LifecycleFact> values)
        {
            WriteFlag(w, !values.IsDefault);
            if (values.IsDefault) return;
            w.Write(values.Length);
            foreach (LifecycleFact value in values) WriteEvent(w, value);
        }

        private static ImmutableArray<LifecycleFact> ReadEvents(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return default(ImmutableArray<LifecycleFact>);
            LifecycleFact[] items = new LifecycleFact[ReadCount(s, r)];
            for (int i = 0; i < items.Length; i++) items[i] = ReadEvent(s, r);
            return ImmutableArray.Create(items);
        }

        private static void WriteEvent(BinaryWriter w, LifecycleFact value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            WriteText(w, value.Identity);
            w.Write((int)value.Kind);
            w.Write((int)value.Boundary);
            w.Write((int)value.Observation);
            w.Write((int)value.Effect);
            w.Write((int)value.Delivery);
            WriteText(w, value.ParticipantId);
            ParticipantIdentity participant = value.Participant;
            WriteFlag(w, participant != null);
            if (participant != null)
            {
                w.Write(participant.Pid);
                WriteMoment(w, participant.StartTime);
                WriteText(w, participant.Role);
            }
            WriteReference(w, value.Command);
            WriteTime(w, value.Observed);
            WriteTime(w, value.Source);
            WriteTime(w, value.OwnClosureBegan);
            w.Write((int)value.ClosureScope);
            WriteSession(w, value.ClosureTarget);
            WriteFlag(w, value.AuthorityEnd != null);
            if (value.AuthorityEnd != null)
            {
                w.Write(value.AuthorityEnd.OriginalEpoch);
                w.Write(value.AuthorityEnd.SupersedingEpoch);
            }
            w.Write(value.Revision);
        }

        private static LifecycleFact ReadEvent(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            string identity = ReadText(s, r);
            LifecycleFactKind kind = (LifecycleFactKind)r.ReadInt32();
            BoundaryKind boundary = (BoundaryKind)r.ReadInt32();
            BoundaryObservationKind observation = (BoundaryObservationKind)r.ReadInt32();
            ObservedEffect effect = (ObservedEffect)r.ReadInt32();
            TerminalDeliveryStanding delivery = (TerminalDeliveryStanding)r.ReadInt32();
            string participantId = ReadText(s, r);
            ParticipantIdentity participant = null;
            if (ReadFlag(r))
            {
                int pid = r.ReadInt32();
                DateTimeOffset start = ReadMoment(r);
                participant = new ParticipantIdentity(pid, start, ReadText(s, r));
            }
            CommandReference command = ReadReference(s, r);
            ObservationTime observed = ReadTime(s, r);
            ObservationTime source = ReadTime(s, r);
            ObservationTime closureBegan = ReadTime(s, r);
            OwnClosureScope scope = (OwnClosureScope)r.ReadInt32();
            ObservedSession target = ReadSession(s, r);
            LiveAuthorityEnd authorityEnd = null;
            if (ReadFlag(r))
            {
                long original = r.ReadInt64();
                authorityEnd = new LiveAuthorityEnd(original, r.ReadInt64());
            }
            long revision = r.ReadInt64();
            return new LifecycleFact(identity, kind, boundary, observation, effect, delivery, participantId, participant, command, observed, source, closureBegan, scope, target, authorityEnd, revision);
        }

        private static void WriteTerminal(BinaryWriter w, TerminalSnapshot value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            WriteText(w, value.Identity);
            w.Write((int)value.Outcome);
            w.Write(value.CommandCut);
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
            TerminalOutcome outcome = (TerminalOutcome)r.ReadInt32();
            long commandCut = r.ReadInt64();
            long revision = r.ReadInt64();
            ObservationTime observed = ReadTime(s, r);
            TerminalBasis basis = null;
            if (ReadFlag(r))
            {
                BasisKind kind = (BasisKind)r.ReadInt32();
                basis = new TerminalBasis(kind, ReadText(s, r));
            }
            return new TerminalSnapshot(identity, outcome, commandCut, revision, observed, basis);
        }

        private static void WriteClosure(BinaryWriter w, CommandRecordingClosure value)
        {
            WriteFlag(w, value != null);
            if (value == null) return;
            w.Write(value.Revision);
            WriteTime(w, value.Observed);
        }

        private static CommandRecordingClosure ReadClosure(MemoryStream s, BinaryReader r)
        {
            if (!ReadFlag(r)) return null;
            long revision = r.ReadInt64();
            return new CommandRecordingClosure(revision, ReadTime(s, r));
        }
    }
}
