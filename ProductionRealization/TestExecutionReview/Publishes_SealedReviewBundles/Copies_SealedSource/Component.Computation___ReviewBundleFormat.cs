// ◆ The review bundle's own durable format: the foundation, resource series and failure record files, their paths
//   and digests. Bundles outlive this code, so any change to an encoding needs a new Version.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    // [Constraint] Every file starts with the ASCII magic "MBND", one kind byte (1 foundation, 2 series, 3 failure)
    //   and Version as int32; then its value, fields in declaration order. Integers, doubles (IEEE bits), TimeSpan
    //   and DateTimeOffset ticks (then its offset ticks) are little-endian; a bool is one byte 0 or 1; an enum is its
    //   int32 value; a reference or Nullable is a presence byte (0 null, 1 present) before its value; a string is a
    //   presence byte, an int32 count and that many UTF-16 code units, so unpaired surrogates survive; an
    //   ImmutableArray is a byte 0 (missing) or 1 (present) and then an int32 count and its elements.
    // [Constraint] Decoding refuses, answering null (default for an array), any other magic, kind or version, a
    //   truncated file, trailing bytes, a presence or bool byte other than 0 or 1, an enum value outside the version's
    //   members, a negative or oversized count and an invalid DateTimeOffset; nothing is partially decoded. Encoding
    //   throws ArgumentException for an enum value outside the version's members.
    internal static class ReviewBundleFormat
    {
        internal const int Version = 1;
        internal const string FoundationPath = "foundation";
        internal const string SeriesPath = "series";
        private const string PayloadDirectory = "payloads/";
        private const byte FoundationKind = 1;
        private const byte SeriesKind = 2;
        private const byte FailureKind = 3;

        internal static byte[] EncodeFoundation(ReviewFoundation value)
        {
            using (var stream = new MemoryStream())
            using (var w = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                Header(w, FoundationKind);
                Foundation(w, value);
                w.Flush();
                return stream.ToArray();
            }
        }

        internal static ReviewFoundation DecodeFoundation(byte[] bytes)
        {
            if (bytes == null) return null;
            try
            {
                using (var s = new MemoryStream(bytes, false))
                using (var r = new BinaryReader(s, new UTF8Encoding(false, true), true))
                {
                    Header(s, r, FoundationKind);
                    ReviewFoundation value = Foundation(s, r);
                    End(s);
                    return value;
                }
            }
            catch (EndOfStreamException) { return null; }
            catch (ArgumentException) { return null; }
        }

        internal static byte[] EncodeSeries(ImmutableArray<MachineSample> samples)
        {
            using (var stream = new MemoryStream())
            using (var w = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                Header(w, SeriesKind);
                Array(w, samples.IsDefault, samples.IsDefault ? 0 : samples.Length);
                if (!samples.IsDefault) foreach (MachineSample sample in samples) Sample(w, sample);
                w.Flush();
                return stream.ToArray();
            }
        }

        internal static ImmutableArray<MachineSample> DecodeSeries(byte[] bytes)
        {
            if (bytes == null) return default(ImmutableArray<MachineSample>);
            try
            {
                using (var s = new MemoryStream(bytes, false))
                using (var r = new BinaryReader(s, new UTF8Encoding(false, true), true))
                {
                    Header(s, r, SeriesKind);
                    int count = Array(s, r);
                    if (count < 0) throw new ArgumentException("A published series is present.");
                    var samples = new MachineSample[count];
                    for (int i = 0; i < count; i++) samples[i] = Sample(s, r);
                    End(s);
                    return ImmutableArray.Create(samples);
                }
            }
            catch (EndOfStreamException) { return default(ImmutableArray<MachineSample>); }
            catch (ArgumentException) { return default(ImmutableArray<MachineSample>); }
        }

        internal static byte[] EncodeFailure(PublicationFailure value)
        {
            using (var stream = new MemoryStream())
            using (var w = new BinaryWriter(stream, new UTF8Encoding(false, true), true))
            {
                Header(w, FailureKind);
                if (Present(w, value != null))
                {
                    Enum(w, (int)value.Reason, 3);
                    Array(w, value.Items.IsDefault, value.Items.IsDefault ? 0 : value.Items.Length);
                    if (!value.Items.IsDefault) foreach (EvidenceReference item in value.Items) Reference(w, item);
                    Text(w, value.ManifestDigest);
                }
                w.Flush();
                return stream.ToArray();
            }
        }

        internal static PublicationFailure DecodeFailure(byte[] bytes)
        {
            if (bytes == null) return null;
            try
            {
                using (var s = new MemoryStream(bytes, false))
                using (var r = new BinaryReader(s, new UTF8Encoding(false, true), true))
                {
                    Header(s, r, FailureKind);
                    PublicationFailure value = null;
                    if (Present(r))
                    {
                        var reason = (PublicationFailureReason)Enum(r, 3);
                        int count = Array(s, r);
                        bool itemsMissing = count < 0;
                        EvidenceReference[] items = new EvidenceReference[Math.Max(count, 0)];
                        for (int i = 0; i < count; i++) items[i] = Reference(s, r);
                        value = new PublicationFailure(reason, Of(items, itemsMissing), Text(s, r));
                    }
                    End(s);
                    return value;
                }
            }
            catch (EndOfStreamException) { return null; }
            catch (ArgumentException) { return null; }
        }

        // [Constraint] one sealed payload's file: its identity's ValueDigest (item id, generation, sealed SHA-256),
        //   so the same sealed item always has the same path and no item id reaches the file system.
        internal static string PayloadPath(EvidenceReference item)
        {
            return PayloadDirectory + ValueDigest.Of(ImmutableArray.Create(item.ItemId, item.Generation, item.Sha256));
        }

        internal static string Sha256(byte[] bytes)
        {
            byte[] hash;
            using (var sha = new SHA256Managed())
            {
                hash = sha.ComputeHash(bytes);
            }
            const string Digits = "0123456789abcdef";
            char[] hex = new char[hash.Length * 2];
            for (int i = 0; i < hash.Length; i++)
            {
                hex[2 * i] = Digits[hash[i] >> 4];
                hex[2 * i + 1] = Digits[hash[i] & 0xF];
            }
            return new string(hex);
        }

        private static void Header(BinaryWriter w, byte kind)
        {
            w.Write((byte)'M');
            w.Write((byte)'B');
            w.Write((byte)'N');
            w.Write((byte)'D');
            w.Write(kind);
            w.Write(Version);
        }

        private static void Header(MemoryStream s, BinaryReader r, byte kind)
        {
            if (r.ReadByte() != 'M' || r.ReadByte() != 'B' || r.ReadByte() != 'N' || r.ReadByte() != 'D') throw new ArgumentException("Not a review bundle file.");
            if (r.ReadByte() != kind) throw new ArgumentException("Another bundle file kind.");
            if (r.ReadInt32() != Version) throw new ArgumentException("An unknown bundle format version.");
        }

        private static void End(MemoryStream s)
        {
            if (s.Position != s.Length) throw new ArgumentException("Trailing bytes after the value.");
        }

        private static void Foundation(BinaryWriter w, ReviewFoundation f)
        {
            if (!Present(w, f != null)) return;
            Enum(w, (int)f.Content, 2);
            Spine(w, f.Spine);
            Array(w, f.Timeline.IsDefault, f.Timeline.IsDefault ? 0 : f.Timeline.Length);
            if (!f.Timeline.IsDefault) foreach (TimelineEntry e in f.Timeline) Timeline(w, e);
            Array(w, f.Index.IsDefault, f.Index.IsDefault ? 0 : f.Index.Length);
            if (!f.Index.IsDefault) foreach (IndexEntry e in f.Index) Index(w, e);
            Array(w, f.Jobs.IsDefault, f.Jobs.IsDefault ? 0 : f.Jobs.Length);
            if (!f.Jobs.IsDefault) foreach (SealedJob e in f.Jobs) Job(w, e);
            Array(w, f.Triggers.IsDefault, f.Triggers.IsDefault ? 0 : f.Triggers.Length);
            if (!f.Triggers.IsDefault) foreach (TriggerFact e in f.Triggers) Trigger(w, e);
            Gaps(w, f.Gaps);
            Text(w, f.SourceManifestDigest);
        }

        private static ReviewFoundation Foundation(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            var content = (ContentKind)Enum(r, 2);
            ExecutionSpine spine = Spine(s, r);
            int count = Array(s, r);
            bool timelineMissing = count < 0;
            TimelineEntry[] timeline = new TimelineEntry[Math.Max(count, 0)];
            for (int i = 0; i < count; i++) timeline[i] = Timeline(s, r);
            count = Array(s, r);
            bool indexMissing = count < 0;
            IndexEntry[] index = new IndexEntry[Math.Max(count, 0)];
            for (int i = 0; i < count; i++) index[i] = Index(s, r);
            count = Array(s, r);
            bool jobsMissing = count < 0;
            SealedJob[] jobs = new SealedJob[Math.Max(count, 0)];
            for (int i = 0; i < count; i++) jobs[i] = Job(s, r);
            count = Array(s, r);
            bool triggersMissing = count < 0;
            TriggerFact[] triggers = new TriggerFact[Math.Max(count, 0)];
            for (int i = 0; i < count; i++) triggers[i] = Trigger(s, r);
            ImmutableArray<EvidenceGap> gaps = Gaps(s, r);
            return new ReviewFoundation(content, spine, Of(timeline, timelineMissing), Of(index, indexMissing), Of(jobs, jobsMissing), Of(triggers, triggersMissing), gaps, Text(s, r));
        }

        private static void Spine(BinaryWriter w, ExecutionSpine v)
        {
            if (!Present(w, v != null)) return;
            Text(w, v.ExecutionId);
            if (Present(w, v.ExternalReferences != null))
            {
                Text(w, v.ExternalReferences.Run);
                Text(w, v.ExternalReferences.Test);
                Text(w, v.ExternalReferences.Attempt);
            }
            Terminal(w, v.Terminal);
            Series(w, v.Series);
            Policy(w, v.Policy);
            Enum(w, (int)v.Completeness, 3);
            Texts(w, v.CoverageLimits);
        }

        private static ExecutionSpine Spine(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            string executionId = Text(s, r);
            ExternalReferences references = Present(r) ? new ExternalReferences(Text(s, r), Text(s, r), Text(s, r)) : null;
            TerminalSnapshot terminal = Terminal(s, r);
            SampleSeriesReference series = Series(s, r);
            FrozenPolicyResolution policy = Policy(s, r);
            var completeness = (Completeness)Enum(r, 3);
            return new ExecutionSpine(executionId, references, terminal, series, policy, completeness, Texts(s, r));
        }

        private static void Terminal(BinaryWriter w, TerminalSnapshot v)
        {
            if (!Present(w, v != null)) return;
            Text(w, v.Identity);
            Enum(w, (int)v.Outcome, 3);
            w.Write(v.AdmittedThroughSequence);
            w.Write(v.Revision);
            Time(w, v.Observed);
            if (Present(w, v.Basis != null))
            {
                Enum(w, (int)v.Basis.Kind, 2);
                Text(w, v.Basis.FactId);
            }
        }

        private static TerminalSnapshot Terminal(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            string identity = Text(s, r);
            var outcome = (TerminalOutcome)Enum(r, 3);
            long through = r.ReadInt64();
            long revision = r.ReadInt64();
            ObservationTime observed = Time(s, r);
            TerminalBasis basis = null;
            if (Present(r))
            {
                var kind = (BasisKind)Enum(r, 2);
                basis = new TerminalBasis(kind, Text(s, r));
            }
            return new TerminalSnapshot(identity, outcome, through, revision, observed, basis);
        }

        private static void Series(BinaryWriter w, SampleSeriesReference v)
        {
            if (!Present(w, v != null)) return;
            w.Write(v.Count);
            Text(w, v.Sha256);
            w.Write(v.Revision);
        }

        private static SampleSeriesReference Series(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            long count = r.ReadInt64();
            string sha = Text(s, r);
            return new SampleSeriesReference(count, sha, r.ReadInt64());
        }

        private static void Policy(BinaryWriter w, FrozenPolicyResolution v)
        {
            if (!Present(w, v != null)) return;
            Enum(w, (int)v.Kind, 5);
            Text(w, v.Digest);
            PolicyTerms t = v.Terms;
            if (Present(w, t != null))
            {
                Text(w, t.SchemaVersion);
                Array(w, t.Obligations.IsDefault, t.Obligations.IsDefault ? 0 : t.Obligations.Length);
                if (!t.Obligations.IsDefault) foreach (EvidenceObligation o in t.Obligations) Obligation(w, o);
                CaptureTerms c = t.Capture;
                if (Present(w, c != null))
                {
                    w.Write(c.FrameCadence.Ticks);
                    w.Write(c.FrameWidth);
                    w.Write(c.FrameHeight);
                    w.Write(c.JpegQuality);
                    w.Write(c.MaxJpegBytes);
                    w.Write(c.LeadIn.Ticks);
                    w.Write(c.ActiveProtectionMaximum.Ticks);
                    w.Write(c.MaxFramesPerWindow);
                    w.Write(c.MaxWindows);
                    w.Write(c.MaxExecutionFrames);
                    w.Write(c.EvidenceByteBound);
                    w.Write(c.RequiredReserveBytes);
                    w.Write(c.SampleCadence.Ticks);
                    w.Write(c.MaxOwedRecords);
                }
                VideoSpecification video = t.Video;
                if (Present(w, video != null)) Video(w, video);
                AdmissionTerms a = t.Admission;
                if (Present(w, a != null))
                {
                    w.Write(a.StartBelowCpuPercent);
                    w.Write(a.PauseAtCpuPercent);
                    Text(w, a.ExclusionScope);
                    w.Write(a.WorkerIdleBound.Ticks);
                }
            }
            Enum(w, (int)v.InvalidReason, 3);
        }

        private static FrozenPolicyResolution Policy(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            var kind = (FrozenPolicyKind)Enum(r, 5);
            string digest = Text(s, r);
            PolicyTerms terms = null;
            if (Present(r))
            {
                string schema = Text(s, r);
                int count = Array(s, r);
                bool obligationsMissing = count < 0;
                EvidenceObligation[] obligations = new EvidenceObligation[Math.Max(count, 0)];
                for (int i = 0; i < count; i++) obligations[i] = Obligation(s, r);
                CaptureTerms capture = null;
                if (Present(r))
                {
                    TimeSpan frameCadence = new TimeSpan(r.ReadInt64());
                    int frameWidth = r.ReadInt32();
                    int frameHeight = r.ReadInt32();
                    int jpegQuality = r.ReadInt32();
                    long maxJpegBytes = r.ReadInt64();
                    TimeSpan leadIn = new TimeSpan(r.ReadInt64());
                    TimeSpan activeProtectionMaximum = new TimeSpan(r.ReadInt64());
                    int maxFramesPerWindow = r.ReadInt32();
                    int maxWindows = r.ReadInt32();
                    int maxExecutionFrames = r.ReadInt32();
                    long evidenceByteBound = r.ReadInt64();
                    long requiredReserveBytes = r.ReadInt64();
                    TimeSpan sampleCadence = new TimeSpan(r.ReadInt64());
                    int maxOwedRecords = r.ReadInt32();
                    capture = new CaptureTerms(frameCadence, frameWidth, frameHeight, jpegQuality, maxJpegBytes, leadIn, activeProtectionMaximum, maxFramesPerWindow, maxWindows, maxExecutionFrames, evidenceByteBound, requiredReserveBytes, sampleCadence, maxOwedRecords);
                }
                VideoSpecification video = Present(r) ? Video(s, r) : null;
                AdmissionTerms admission = null;
                if (Present(r))
                {
                    int startBelow = r.ReadInt32();
                    int pauseAt = r.ReadInt32();
                    string scope = Text(s, r);
                    admission = new AdmissionTerms(startBelow, pauseAt, scope, new TimeSpan(r.ReadInt64()));
                }
                terms = new PolicyTerms(schema, Of(obligations, obligationsMissing), capture, video, admission);
            }
            return new FrozenPolicyResolution(kind, digest, terms, (InvalidSettingsReason)Enum(r, 3));
        }

        private static void Video(BinaryWriter w, VideoSpecification v)
        {
            w.Write(v.Width);
            w.Write(v.Height);
            w.Write(v.FramesPerSecond);
            w.Write(v.TargetBitsPerSecond);
            w.Write(v.MaxVideoBytes);
            w.Write(v.QueueFrames);
            w.Write(v.QueueBytes);
            w.Write(v.MaxVideoJobs);
        }

        private static VideoSpecification Video(MemoryStream s, BinaryReader r)
        {
            int width = r.ReadInt32();
            int height = r.ReadInt32();
            int fps = r.ReadInt32();
            int bits = r.ReadInt32();
            long maxBytes = r.ReadInt64();
            int queueFrames = r.ReadInt32();
            long queueBytes = r.ReadInt64();
            return new VideoSpecification(width, height, fps, bits, maxBytes, queueFrames, queueBytes, r.ReadInt32());
        }

        private static void Obligation(BinaryWriter w, EvidenceObligation v)
        {
            if (!Present(w, v != null)) return;
            Enum(w, (int)v.Source, 6);
            Enum(w, (int)v.Requirement, 2);
            if (Present(w, v.TriggerClass.HasValue)) Enum(w, (int)v.TriggerClass.Value, 6);
        }

        private static EvidenceObligation Obligation(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            var source = (EvidenceSourceKind)Enum(r, 6);
            var requirement = (EvidenceRequirement)Enum(r, 2);
            TriggerClass? triggerClass = null;
            if (Present(r)) triggerClass = (TriggerClass)Enum(r, 6);
            return new EvidenceObligation(source, requirement, triggerClass);
        }

        private static void Timeline(BinaryWriter w, TimelineEntry v)
        {
            if (!Present(w, v != null)) return;
            Enum(w, (int)v.Kind, 2);
            Command(w, v.Command);
            Lifecycle(w, v.Lifecycle);
        }

        private static TimelineEntry Timeline(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            var kind = (TimelineEntryKind)Enum(r, 2);
            CommandFact command = Command(s, r);
            return new TimelineEntry(kind, command, Lifecycle(s, r));
        }

        private static void Command(BinaryWriter w, CommandFact v)
        {
            if (!Present(w, v != null)) return;
            CommandAdmission a = v.Admission;
            if (Present(w, a != null))
            {
                CommandRef(w, a.Reference);
                Meaning(w, a.Meaning);
                Enum(w, (int)a.Classification, 3);
                Time(w, a.Started);
                w.Write(a.Revision);
            }
            Enum(w, (int)v.Stage, 4);
            EffectIssuance issuance = v.Issuance;
            if (Present(w, issuance != null))
            {
                Text(w, issuance.AttemptId);
                Enum(w, (int)issuance.Reason, 3);
                Text(w, issuance.Justification);
                w.Write(issuance.IssuedRevision);
            }
            if (Present(w, v.Result != null))
            {
                Enum(w, (int)v.Result.Kind, 4);
                Observations(w, v.Result.Observations);
            }
            Enum(w, (int)v.Uncertainty, 4);
            Observations(w, v.Observations);
            Enum(w, (int)v.Continuation, 2);
            w.Write(v.SoftFailureCount);
            w.Write(v.Revision);
        }

        private static CommandFact Command(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            CommandAdmission admission = null;
            if (Present(r))
            {
                CommandReference reference = CommandRef(s, r);
                ProtectedCommandMeaning meaning = Meaning(s, r);
                var classification = (EffectiveClassification)Enum(r, 3);
                ObservationTime started = Time(s, r);
                admission = new CommandAdmission(reference, meaning, classification, started, r.ReadInt64());
            }
            var stage = (CommandStage)Enum(r, 4);
            EffectIssuance issuance = null;
            if (Present(r))
            {
                string attemptId = Text(s, r);
                var reason = (EffectReason)Enum(r, 3);
                string justification = Text(s, r);
                issuance = new EffectIssuance(attemptId, reason, justification, r.ReadInt64());
            }
            ObjectiveResult result = null;
            if (Present(r))
            {
                var kind = (ObjectiveResultKind)Enum(r, 4);
                result = new ObjectiveResult(kind, Observations(s, r));
            }
            var uncertainty = (UncertaintyKind)Enum(r, 4);
            CommandObservations observations = Observations(s, r);
            var continuation = (ContinuationKind)Enum(r, 2);
            int softFailures = r.ReadInt32();
            return new CommandFact(admission, stage, issuance, result, uncertainty, observations, continuation, softFailures, r.ReadInt64());
        }

        private static void Meaning(BinaryWriter w, ProtectedCommandMeaning v)
        {
            if (!Present(w, v != null)) return;
            Text(w, v.AuthoredId);
            w.Write(v.Row);
            Enum(w, (int)v.Intent, 12);
            Text(w, v.OriginalCommand);
            Text(w, v.OriginalTarget);
            Text(w, v.Group);
            Text(w, v.SessionId);
            Text(w, v.ProtectedInputDigest);
            Enum(w, (int)v.WaitIntent, 3);
            Text(w, v.Page);
            Texts(w, v.OriginalFields);
            Text(w, v.CollectionRowKey);
            w.Write(v.EffectiveTimeout.Ticks);
            Text(w, v.TimeoutSource);
        }

        private static ProtectedCommandMeaning Meaning(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            string authoredId = Text(s, r);
            int row = r.ReadInt32();
            var intent = (CommandIntent)Enum(r, 12);
            string originalCommand = Text(s, r);
            string originalTarget = Text(s, r);
            string group = Text(s, r);
            string sessionId = Text(s, r);
            string digest = Text(s, r);
            var waitIntent = (WaitIntent)Enum(r, 3);
            string page = Text(s, r);
            ImmutableArray<string> fields = Texts(s, r);
            string rowKey = Text(s, r);
            TimeSpan timeout = new TimeSpan(r.ReadInt64());
            return new ProtectedCommandMeaning(authoredId, row, intent, originalCommand, originalTarget, group, sessionId, digest, waitIntent, page, fields, rowKey, timeout, Text(s, r));
        }

        private static void Observations(BinaryWriter w, CommandObservations v)
        {
            if (!Present(w, v != null)) return;
            Text(w, v.ProviderCode);
            Array(w, v.Details.IsDefault, v.Details.IsDefault ? 0 : v.Details.Length);
            if (!v.Details.IsDefault) foreach (CommandDetail d in v.Details) Detail(w, d);
            Array(w, v.Diagnostics.IsDefault, v.Diagnostics.IsDefault ? 0 : v.Diagnostics.Length);
            if (!v.Diagnostics.IsDefault)
            {
                foreach (ResultDiagnostic d in v.Diagnostics)
                {
                    if (!Present(w, d != null)) continue;
                    Text(w, d.Kind);
                    Text(w, d.Message);
                    w.Write(d.OmittedBytes);
                    Time(w, d.Observed);
                }
            }
            Enum(w, (int)v.DiagnosticsCollection, 4);
            Array(w, v.Polls.IsDefault, v.Polls.IsDefault ? 0 : v.Polls.Length);
            if (!v.Polls.IsDefault)
            {
                foreach (ResultPoll p in v.Polls)
                {
                    if (!Present(w, p != null)) continue;
                    w.Write(p.Index);
                    Bool(w, p.Satisfied);
                    Time(w, p.Observed);
                }
            }
            Session(w, v.Session);
            Time(w, v.EffectStarted);
            Bool(w, v.EffectObserved);
            Bool(w, v.CompletionObserved);
            if (Present(w, v.Elapsed.HasValue)) w.Write(v.Elapsed.Value.Ticks);
            Time(w, v.Observed);
        }

        private static CommandObservations Observations(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            string providerCode = Text(s, r);
            int count = Array(s, r);
            bool detailsMissing = count < 0;
            CommandDetail[] details = new CommandDetail[Math.Max(count, 0)];
            for (int i = 0; i < count; i++) details[i] = Detail(s, r);
            count = Array(s, r);
            bool diagnosticsMissing = count < 0;
            ResultDiagnostic[] diagnostics = new ResultDiagnostic[Math.Max(count, 0)];
            for (int i = 0; i < count; i++)
            {
                if (!Present(r)) continue;
                string kind = Text(s, r);
                string message = Text(s, r);
                int omitted = r.ReadInt32();
                diagnostics[i] = new ResultDiagnostic(kind, message, omitted, Time(s, r));
            }
            var collection = (DiagnosticsCollection)Enum(r, 4);
            count = Array(s, r);
            bool pollsMissing = count < 0;
            ResultPoll[] polls = new ResultPoll[Math.Max(count, 0)];
            for (int i = 0; i < count; i++)
            {
                if (!Present(r)) continue;
                int index = r.ReadInt32();
                bool satisfied = Bool(r);
                polls[i] = new ResultPoll(index, satisfied, Time(s, r));
            }
            ObservedSession session = Session(s, r);
            ObservationTime effectStarted = Time(s, r);
            bool effectObserved = Bool(r);
            bool completionObserved = Bool(r);
            TimeSpan? elapsed = null;
            if (Present(r)) elapsed = new TimeSpan(r.ReadInt64());
            return new CommandObservations(providerCode, Of(details, detailsMissing), Of(diagnostics, diagnosticsMissing), collection, Of(polls, pollsMissing), session, effectStarted, effectObserved, completionObserved, elapsed, Time(s, r));
        }

        private static void Detail(BinaryWriter w, CommandDetail v)
        {
            if (!Present(w, v != null)) return;
            Text(w, v.Identity);
            Text(w, v.ParentIdentity);
            Text(w, v.Stage);
            Enum(w, (int)v.Observation, 3);
            Time(w, v.Observed);
            Array(w, v.Cells.IsDefault, v.Cells.IsDefault ? 0 : v.Cells.Length);
            if (v.Cells.IsDefault) return;
            foreach (ComparisonCell c in v.Cells)
            {
                if (!Present(w, c != null)) continue;
                w.Write(c.Row);
                Text(w, c.Column);
                Text(w, c.ProtectedExpected);
                Enum(w, (int)c.Observation, 3);
                Text(w, c.ProtectedObserved);
                Text(w, c.Matcher);
                Bool(w, c.Matched);
            }
        }

        private static CommandDetail Detail(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            string identity = Text(s, r);
            string parent = Text(s, r);
            string stage = Text(s, r);
            var observation = (Disposition)Enum(r, 3);
            ObservationTime observed = Time(s, r);
            int count = Array(s, r);
            bool cellsMissing = count < 0;
            ComparisonCell[] cells = new ComparisonCell[Math.Max(count, 0)];
            for (int i = 0; i < count; i++)
            {
                if (!Present(r)) continue;
                int row = r.ReadInt32();
                string column = Text(s, r);
                string expected = Text(s, r);
                var cellObservation = (Disposition)Enum(r, 3);
                string observedText = Text(s, r);
                string matcher = Text(s, r);
                cells[i] = new ComparisonCell(row, column, expected, cellObservation, observedText, matcher, Bool(r));
            }
            return new CommandDetail(identity, parent, stage, observation, observed, Of(cells, cellsMissing));
        }

        private static void Lifecycle(BinaryWriter w, LifecycleFact v)
        {
            if (!Present(w, v != null)) return;
            Text(w, v.Identity);
            Enum(w, (int)v.Kind, 7);
            Enum(w, (int)v.Boundary, 6);
            Enum(w, (int)v.Observation, 6);
            Enum(w, (int)v.Effect, 4);
            Enum(w, (int)v.Delivery, 3);
            Text(w, v.ParticipantId);
            if (Present(w, v.Participant != null))
            {
                w.Write(v.Participant.Pid);
                Moment(w, v.Participant.StartTime);
                Text(w, v.Participant.Role);
            }
            CommandRef(w, v.Command);
            Time(w, v.Observed);
            Time(w, v.Source);
            Time(w, v.OwnClosureBegan);
            Enum(w, (int)v.ClosureScope, 3);
            Session(w, v.ClosureTarget);
            Session(w, v.Session);
            if (Present(w, v.AuthorityEnd != null))
            {
                w.Write(v.AuthorityEnd.OriginalEpoch);
                w.Write(v.AuthorityEnd.SupersedingEpoch);
            }
            w.Write(v.Revision);
        }

        private static LifecycleFact Lifecycle(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            string identity = Text(s, r);
            var kind = (LifecycleFactKind)Enum(r, 7);
            var boundary = (BoundaryKind)Enum(r, 6);
            var observation = (BoundaryObservationKind)Enum(r, 6);
            var effect = (ObservedEffect)Enum(r, 4);
            var delivery = (TerminalDeliveryStanding)Enum(r, 3);
            string participantId = Text(s, r);
            ParticipantIdentity participant = null;
            if (Present(r))
            {
                int pid = r.ReadInt32();
                DateTimeOffset start = Moment(r);
                participant = new ParticipantIdentity(pid, start, Text(s, r));
            }
            CommandReference command = CommandRef(s, r);
            ObservationTime observed = Time(s, r);
            ObservationTime source = Time(s, r);
            ObservationTime closureBegan = Time(s, r);
            var scope = (OwnClosureScope)Enum(r, 3);
            ObservedSession target = Session(s, r);
            ObservedSession session = Session(s, r);
            LiveAuthorityEnd authorityEnd = null;
            if (Present(r))
            {
                long original = r.ReadInt64();
                authorityEnd = new LiveAuthorityEnd(original, r.ReadInt64());
            }
            return new LifecycleFact(identity, kind, boundary, observation, effect, delivery, participantId, participant, command, observed, source, closureBegan, scope, target, session, authorityEnd, r.ReadInt64());
        }

        private static void Index(BinaryWriter w, IndexEntry v)
        {
            if (!Present(w, v != null)) return;
            Reference(w, v.Item);
            Producer(w, v.Producer);
            Occurrence(w, v.Occurrence);
            Array(w, v.Uses.IsDefault, v.Uses.IsDefault ? 0 : v.Uses.Length);
            if (!v.Uses.IsDefault)
            {
                foreach (ItemUse u in v.Uses)
                {
                    if (!Present(w, u != null)) continue;
                    Enum(w, (int)u.Role, 5);
                    Enum(w, (int)u.Requirement, 2);
                    CommandRef(w, u.Command);
                    Text(w, u.WindowId);
                    if (Present(w, u.TriggerClass.HasValue)) Enum(w, (int)u.TriggerClass.Value, 6);
                }
            }
            Enum(w, (int)v.Payload, 3);
            Bool(w, v.ReviewCopy);
        }

        private static IndexEntry Index(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            EvidenceReference item = Reference(s, r);
            ProducerRef producer = Producer(s, r);
            SourceOccurrence occurrence = Occurrence(s, r);
            int count = Array(s, r);
            bool usesMissing = count < 0;
            ItemUse[] uses = new ItemUse[Math.Max(count, 0)];
            for (int i = 0; i < count; i++)
            {
                if (!Present(r)) continue;
                var role = (ItemRole)Enum(r, 5);
                var requirement = (EvidenceRequirement)Enum(r, 2);
                CommandReference command = CommandRef(s, r);
                string windowId = Text(s, r);
                TriggerClass? triggerClass = null;
                if (Present(r)) triggerClass = (TriggerClass)Enum(r, 6);
                uses[i] = new ItemUse(role, requirement, command, windowId, triggerClass);
            }
            var payload = (SealedPayload)Enum(r, 3);
            return new IndexEntry(item, producer, occurrence, Of(uses, usesMissing), payload, Bool(r));
        }

        private static void Job(BinaryWriter w, SealedJob v)
        {
            if (!Present(w, v != null)) return;
            JobReference(w, v.Job);
            Producer(w, v.Producer);
            Enum(w, (int)v.TriggerClass, 6);
            Enum(w, (int)v.Disposition, 4);
            Reference(w, v.VerifiedOutput);
            if (Present(w, v.Failure != null))
            {
                Text(w, v.Failure.Reason);
                w.Write(v.Failure.OmittedBytes);
                Time(w, v.Failure.Observed);
            }
            Array(w, v.Windows.IsDefault, v.Windows.IsDefault ? 0 : v.Windows.Length);
            if (v.Windows.IsDefault) return;
            foreach (JobWindow window in v.Windows)
            {
                if (!Present(w, window != null)) continue;
                Text(w, window.WindowId);
                Time(w, window.From);
                Time(w, window.To);
                Bool(w, window.Clamped);
                Array(w, window.Frames.IsDefault, window.Frames.IsDefault ? 0 : window.Frames.Length);
                if (!window.Frames.IsDefault)
                {
                    foreach (JobFrame frame in window.Frames)
                    {
                        if (!Present(w, frame != null)) continue;
                        Reference(w, frame.Item);
                        Occurrence(w, frame.Occurrence);
                    }
                }
                Gaps(w, window.Missing);
            }
        }

        private static SealedJob Job(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            JobRef job = JobReference(s, r);
            ProducerRef producer = Producer(s, r);
            var triggerClass = (TriggerClass)Enum(r, 6);
            var disposition = (JobDisposition)Enum(r, 4);
            EvidenceReference output = Reference(s, r);
            JobFailure failure = null;
            if (Present(r))
            {
                string reason = Text(s, r);
                int omitted = r.ReadInt32();
                failure = new JobFailure(reason, omitted, Time(s, r));
            }
            int count = Array(s, r);
            bool windowsMissing = count < 0;
            JobWindow[] windows = new JobWindow[Math.Max(count, 0)];
            for (int i = 0; i < count; i++)
            {
                if (!Present(r)) continue;
                string windowId = Text(s, r);
                ObservationTime from = Time(s, r);
                ObservationTime to = Time(s, r);
                bool clamped = Bool(r);
                int frameCount = Array(s, r);
                bool framesMissing = frameCount < 0;
                JobFrame[] frames = new JobFrame[Math.Max(frameCount, 0)];
                for (int f = 0; f < frameCount; f++)
                {
                    if (!Present(r)) continue;
                    EvidenceReference item = Reference(s, r);
                    frames[f] = new JobFrame(item, Occurrence(s, r));
                }
                windows[i] = new JobWindow(windowId, from, to, clamped, Of(frames, framesMissing), Gaps(s, r));
            }
            return new SealedJob(job, producer, triggerClass, disposition, output, failure, Of(windows, windowsMissing));
        }

        private static void Trigger(BinaryWriter w, TriggerFact v)
        {
            if (!Present(w, v != null)) return;
            Text(w, v.TriggerId);
            Enum(w, (int)v.TriggerClass, 6);
            if (Present(w, v.Source != null))
            {
                Enum(w, (int)v.Source.Kind, 4);
                Text(w, v.Source.SourceId);
            }
            CommandRef(w, v.Command);
            Time(w, v.Observed);
            if (Present(w, v.Continuation.HasValue)) Enum(w, (int)v.Continuation.Value, 2);
            Bool(w, v.Terminal);
            if (Present(w, v.Requirement.HasValue)) Enum(w, (int)v.Requirement.Value, 2);
            Array(w, v.Jobs.IsDefault, v.Jobs.IsDefault ? 0 : v.Jobs.Length);
            if (!v.Jobs.IsDefault) foreach (JobRef job in v.Jobs) JobReference(w, job);
            Text(w, v.FootageGapId);
            Text(w, v.CoverageGapId);
        }

        private static TriggerFact Trigger(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            string triggerId = Text(s, r);
            var triggerClass = (TriggerClass)Enum(r, 6);
            TriggerSource source = null;
            if (Present(r))
            {
                var kind = (TriggerSourceKind)Enum(r, 4);
                source = new TriggerSource(kind, Text(s, r));
            }
            CommandReference command = CommandRef(s, r);
            ObservationTime observed = Time(s, r);
            ContinuationKind? continuation = null;
            if (Present(r)) continuation = (ContinuationKind)Enum(r, 2);
            bool terminal = Bool(r);
            EvidenceRequirement? requirement = null;
            if (Present(r)) requirement = (EvidenceRequirement)Enum(r, 2);
            int count = Array(s, r);
            bool jobsMissing = count < 0;
            JobRef[] jobs = new JobRef[Math.Max(count, 0)];
            for (int i = 0; i < count; i++) jobs[i] = JobReference(s, r);
            string footage = Text(s, r);
            return new TriggerFact(triggerId, triggerClass, source, command, observed, continuation, terminal, requirement, Of(jobs, jobsMissing), footage, Text(s, r));
        }

        private static void Gaps(BinaryWriter w, ImmutableArray<EvidenceGap> gaps)
        {
            Array(w, gaps.IsDefault, gaps.IsDefault ? 0 : gaps.Length);
            if (gaps.IsDefault) return;
            foreach (EvidenceGap g in gaps)
            {
                if (!Present(w, g != null)) continue;
                Text(w, g.GapId);
                Obligation(w, g.Obligation);
                Enum(w, (int)g.Requirement, 2);
                Enum(w, (int)g.Kind, 8);
                Text(w, g.Stage);
                Time(w, g.From);
                Time(w, g.To);
                Text(w, g.Diagnostics);
            }
        }

        private static ImmutableArray<EvidenceGap> Gaps(MemoryStream s, BinaryReader r)
        {
            int count = Array(s, r);
            if (count < 0) return default(ImmutableArray<EvidenceGap>);
            var gaps = new EvidenceGap[count];
            for (int i = 0; i < count; i++)
            {
                if (!Present(r)) continue;
                string gapId = Text(s, r);
                EvidenceObligation obligation = Obligation(s, r);
                var requirement = (EvidenceRequirement)Enum(r, 2);
                var kind = (GapKind)Enum(r, 8);
                string stage = Text(s, r);
                ObservationTime from = Time(s, r);
                ObservationTime to = Time(s, r);
                gaps[i] = new EvidenceGap(gapId, obligation, requirement, kind, stage, from, to, Text(s, r));
            }
            return ImmutableArray.Create(gaps);
        }

        private static void Reference(BinaryWriter w, EvidenceReference v)
        {
            if (!Present(w, v != null)) return;
            Text(w, v.ExecutionId);
            Text(w, v.ItemId);
            w.Write(v.InventoryRevision);
            Text(w, v.Generation);
            w.Write(v.Length);
            Text(w, v.Sha256);
        }

        private static EvidenceReference Reference(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            string executionId = Text(s, r);
            string itemId = Text(s, r);
            long revision = r.ReadInt64();
            string generation = Text(s, r);
            long length = r.ReadInt64();
            return new EvidenceReference(executionId, itemId, revision, generation, length, Text(s, r));
        }

        private static void Producer(BinaryWriter w, ProducerRef v)
        {
            if (!Present(w, v != null)) return;
            Text(w, v.ExecutionId);
            Text(w, v.ProducerId);
            Enum(w, (int)v.Source, 6);
            w.Write(v.Generation);
        }

        private static ProducerRef Producer(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            string executionId = Text(s, r);
            string producerId = Text(s, r);
            var source = (EvidenceSourceKind)Enum(r, 6);
            return new ProducerRef(executionId, producerId, source, r.ReadInt64());
        }

        private static void JobReference(BinaryWriter w, JobRef v)
        {
            if (!Present(w, v != null)) return;
            Text(w, v.ExecutionId);
            Text(w, v.JobId);
            Text(w, v.TriggerId);
            w.Write(v.AcceptedRevision);
        }

        private static JobRef JobReference(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            string executionId = Text(s, r);
            string jobId = Text(s, r);
            string triggerId = Text(s, r);
            return new JobRef(executionId, jobId, triggerId, r.ReadInt64());
        }

        private static void Occurrence(BinaryWriter w, SourceOccurrence v)
        {
            if (!Present(w, v != null)) return;
            Text(w, v.OccurrenceId);
            Session(w, v.Session);
            Time(w, v.Captured);
            Bool(w, v.Held);
            if (Present(w, v.Binding != null))
            {
                w.Write(v.Binding.Length);
                Text(w, v.Binding.Sha256);
            }
        }

        private static SourceOccurrence Occurrence(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            string occurrenceId = Text(s, r);
            ObservedSession session = Session(s, r);
            ObservationTime captured = Time(s, r);
            bool held = Bool(r);
            ContentBinding binding = null;
            if (Present(r))
            {
                long length = r.ReadInt64();
                binding = new ContentBinding(length, Text(s, r));
            }
            return new SourceOccurrence(occurrenceId, session, captured, held, binding);
        }

        private static void CommandRef(BinaryWriter w, CommandReference v)
        {
            if (!Present(w, v != null)) return;
            Text(w, v.ExecutionId);
            Text(w, v.AdmissionId);
            w.Write(v.Sequence);
        }

        private static CommandReference CommandRef(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            string executionId = Text(s, r);
            string admissionId = Text(s, r);
            return new CommandReference(executionId, admissionId, r.ReadInt64());
        }

        private static void Session(BinaryWriter w, ObservedSession v)
        {
            if (!Present(w, v != null)) return;
            Text(w, v.SessionId);
            w.Write(v.Occurrence);
        }

        private static ObservedSession Session(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            string sessionId = Text(s, r);
            return new ObservedSession(sessionId, r.ReadInt32());
        }

        private static void Sample(BinaryWriter w, MachineSample v)
        {
            if (!Present(w, v != null)) return;
            Ratio(w, v.CpuPercent);
            Span(w, v.CpuBusyTime);
            Span(w, v.CpuCapacityTime);
            Count(w, v.MemoryInUseBytes);
            Count(w, v.MemoryAvailableBytes);
            Count(w, v.FreeDiskBytes);
            Array(w, v.Own.IsDefault, v.Own.IsDefault ? 0 : v.Own.Length);
            if (!v.Own.IsDefault)
            {
                foreach (OwnProcessSample own in v.Own)
                {
                    if (!Present(w, own != null)) continue;
                    if (Present(w, own.Process != null))
                    {
                        w.Write(own.Process.Pid);
                        Moment(w, own.Process.StartTime);
                        if (Present(w, own.Process.Scope != null))
                        {
                            Text(w, own.Process.Scope.ScopeId);
                            Enum(w, (int)own.Process.Scope.Kind, 2);
                        }
                    }
                    Ratio(w, own.CpuPercentOfMachine);
                    Span(w, own.ProcessorTime);
                    Count(w, own.PrivateBytes);
                    Count(w, own.IoReadBytes);
                    Count(w, own.IoWriteBytes);
                }
            }
            Time(w, v.Observed);
        }

        private static MachineSample Sample(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            Measured<double> cpu = Ratio(r);
            Measured<TimeSpan> busy = Span(r);
            Measured<TimeSpan> capacity = Span(r);
            Measured<long> inUse = Count(r);
            Measured<long> available = Count(r);
            Measured<long> freeDisk = Count(r);
            int count = Array(s, r);
            bool ownMissing = count < 0;
            OwnProcessSample[] own = new OwnProcessSample[Math.Max(count, 0)];
            for (int i = 0; i < count; i++)
            {
                if (!Present(r)) continue;
                ProcessRef process = null;
                if (Present(r))
                {
                    int pid = r.ReadInt32();
                    DateTimeOffset start = Moment(r);
                    OwnedScope scope = null;
                    if (Present(r))
                    {
                        string scopeId = Text(s, r);
                        scope = new OwnedScope(scopeId, (OwnedScopeKind)Enum(r, 2));
                    }
                    process = new ProcessRef(pid, start, scope);
                }
                Measured<double> share = Ratio(r);
                Measured<TimeSpan> processorTime = Span(r);
                Measured<long> privateBytes = Count(r);
                Measured<long> ioRead = Count(r);
                own[i] = new OwnProcessSample(process, share, processorTime, privateBytes, ioRead, Count(r));
            }
            return new MachineSample(cpu, busy, capacity, inUse, available, freeDisk, Of(own, ownMissing), Time(s, r));
        }

        private static void Ratio(BinaryWriter w, Measured<double> v)
        {
            Enum(w, (int)v.Disposition, 3);
            w.Write(v.Value);
        }

        private static Measured<double> Ratio(BinaryReader r)
        {
            var disposition = (Disposition)Enum(r, 3);
            return new Measured<double>(disposition, r.ReadDouble());
        }

        private static void Span(BinaryWriter w, Measured<TimeSpan> v)
        {
            Enum(w, (int)v.Disposition, 3);
            w.Write(v.Value.Ticks);
        }

        private static Measured<TimeSpan> Span(BinaryReader r)
        {
            var disposition = (Disposition)Enum(r, 3);
            return new Measured<TimeSpan>(disposition, new TimeSpan(r.ReadInt64()));
        }

        private static void Count(BinaryWriter w, Measured<long> v)
        {
            Enum(w, (int)v.Disposition, 3);
            w.Write(v.Value);
        }

        private static Measured<long> Count(BinaryReader r)
        {
            var disposition = (Disposition)Enum(r, 3);
            return new Measured<long>(disposition, r.ReadInt64());
        }

        private static void Time(BinaryWriter w, ObservationTime v)
        {
            if (!Present(w, v != null)) return;
            Text(w, v.ClockDomain);
            Bool(w, v.SourceKnown);
            w.Write(v.SourceTick);
            w.Write(v.ReceiptTick);
            Enum(w, (int)v.UtcDisposition, 3);
            Moment(w, v.UtcBefore);
            Moment(w, v.UtcAfter);
            Enum(w, (int)v.Shape, 2);
            w.Write(v.Precision.Ticks);
        }

        private static ObservationTime Time(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            string domain = Text(s, r);
            bool sourceKnown = Bool(r);
            long sourceTick = r.ReadInt64();
            long receiptTick = r.ReadInt64();
            var utc = (Disposition)Enum(r, 3);
            DateTimeOffset before = Moment(r);
            DateTimeOffset after = Moment(r);
            var shape = (TimeShape)Enum(r, 2);
            return new ObservationTime(domain, sourceKnown, sourceTick, receiptTick, utc, before, after, shape, new TimeSpan(r.ReadInt64()));
        }

        private static void Moment(BinaryWriter w, DateTimeOffset v)
        {
            w.Write(v.Ticks);
            w.Write(v.Offset.Ticks);
        }

        // [Constraint] the DateTimeOffset constructor refuses ticks or an offset it cannot represent (not whole
        //   minutes, beyond 14 hours, or a UTC instant out of range) with ArgumentException.
        private static DateTimeOffset Moment(BinaryReader r)
        {
            long ticks = r.ReadInt64();
            long offset = r.ReadInt64();
            return new DateTimeOffset(ticks, new TimeSpan(offset));
        }

        private static void Texts(BinaryWriter w, ImmutableArray<string> values)
        {
            Array(w, values.IsDefault, values.IsDefault ? 0 : values.Length);
            if (!values.IsDefault) foreach (string value in values) Text(w, value);
        }

        private static ImmutableArray<string> Texts(MemoryStream s, BinaryReader r)
        {
            int count = Array(s, r);
            if (count < 0) return default(ImmutableArray<string>);
            var values = new string[count];
            for (int i = 0; i < count; i++) values[i] = Text(s, r);
            return ImmutableArray.Create(values);
        }

        private static void Text(BinaryWriter w, string value)
        {
            if (!Present(w, value != null)) return;
            w.Write(value.Length);
            for (int i = 0; i < value.Length; i++) w.Write((ushort)value[i]);
        }

        private static string Text(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            int length = r.ReadInt32();
            if (length < 0 || length > (s.Length - s.Position) / 2) throw new ArgumentException("A text length beyond the file.");
            var units = new char[length];
            for (int i = 0; i < length; i++) units[i] = (char)r.ReadUInt16();
            return new string(units);
        }

        // [Constraint] writes the missing-or-present byte and, when present, the count.
        private static void Array(BinaryWriter w, bool missing, int count)
        {
            if (!Present(w, !missing)) return;
            w.Write(count);
        }

        // [Constraint] -1 for a missing array; a present count is at most the bytes left, every element taking at
        //   least one.
        private static int Array(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return -1;
            int count = r.ReadInt32();
            if (count < 0 || count > s.Length - s.Position) throw new ArgumentException("An element count beyond the file.");
            return count;
        }

        private static ImmutableArray<T> Of<T>(T[] values, bool missing)
        {
            return missing ? default(ImmutableArray<T>) : ImmutableArray.Create(values);
        }

        private static void Enum(BinaryWriter w, int value, int members)
        {
            if (value < 0 || value >= members) throw new ArgumentException("An enum value this format version does not define.");
            w.Write(value);
        }

        private static int Enum(BinaryReader r, int members)
        {
            int value = r.ReadInt32();
            if (value < 0 || value >= members) throw new ArgumentException("An enum value this format version does not define.");
            return value;
        }

        private static bool Present(BinaryWriter w, bool present)
        {
            w.Write(present ? (byte)1 : (byte)0);
            return present;
        }

        private static bool Present(BinaryReader r)
        {
            return Bool(r);
        }

        private static void Bool(BinaryWriter w, bool value)
        {
            w.Write(value ? (byte)1 : (byte)0);
        }

        private static bool Bool(BinaryReader r)
        {
            byte value = r.ReadByte();
            if (value > 1) throw new ArgumentException("A presence or bool byte other than 0 or 1.");
            return value == 1;
        }
    }
}
