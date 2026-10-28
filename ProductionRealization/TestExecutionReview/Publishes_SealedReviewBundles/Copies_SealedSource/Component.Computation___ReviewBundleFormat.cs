// ◆ The review bundle's own durable format: the foundation, resource series and failure record files, their paths
//   and digests. Bundles outlive this code, so any change to an encoding needs a new Version.
using System;
using System.Collections.Immutable;
using System.Globalization;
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
    // [Constraint] Version's members: each encoded enum's member count below, its values 0 to count - 1. An enum that
    //   gains, loses or renumbers a member no longer matches its count, and the encoding needs a new Version.
    internal static class ReviewBundleFormat
    {
        // [Constraint] Version 3 appends each sealed job's bounded AttemptSummary after its windows; a Version 1 or 2
        //   bundle's jobs read it null, meaning not available rather than no attempts. Version 2 retains requested
        //   ReadSelection in meaning. Version 1 is still read with that
        //   descriptor unestablished; old bytes and their digests are verified without re-encoding.
        // [Constraint] Version 4 admits the three neutral process observations (values 6 to 8), with the same fields.
        //   Versions 1 to 3 retain their six-member observation domain and their original bytes/digests.
        internal const int Version = 4;
        internal const string FoundationPath = "foundation";
        internal const string SeriesPath = "series";
        private const string PayloadDirectory = "payloads/";
        // [Constraint] the longest relative path a bundle stages: PayloadPath, "payloads/" and a 64-digit digest.
        internal const int LongestPath = 9 + 64;
        private const byte FoundationKind = 1;
        private const byte SeriesKind = 2;
        private const byte FailureKind = 3;

        internal const int PublicationFailureReasonMembers = 4;
        internal const int ContentKindMembers = 2;
        internal const int CompletenessMembers = 3;
        internal const int TerminalOutcomeMembers = 3;
        internal const int BasisKindMembers = 2;
        internal const int FrozenPolicyKindMembers = 5;
        internal const int InvalidSettingsReasonMembers = 3;
        internal const int EvidenceSourceKindMembers = 6;
        internal const int EvidenceRequirementMembers = 2;
        internal const int TriggerClassMembers = 6;
        internal const int TimelineEntryKindMembers = 2;
        internal const int EffectiveClassificationMembers = 3;
        internal const int CommandStageMembers = 4;
        internal const int EffectReasonMembers = 3;
        internal const int ObjectiveResultKindMembers = 4;
        internal const int UncertaintyKindMembers = 4;
        internal const int ContinuationKindMembers = 2;
        internal const int CommandIntentMembers = 12;
        internal const int WaitIntentMembers = 3;
        internal const int BrowserReadKindMembers = 5;
        internal const int DiagnosticsCollectionMembers = 4;
        internal const int DispositionMembers = 3;
        internal const int LifecycleFactKindMembers = 7;
        internal const int BoundaryKindMembers = 6;
        internal const int BoundaryObservationKindMembers = 9;
        internal const int ObservedEffectMembers = 4;
        internal const int TerminalDeliveryStandingMembers = 3;
        internal const int OwnClosureScopeMembers = 3;
        internal const int ItemRoleMembers = 5;
        internal const int SealedPayloadMembers = 3;
        internal const int JobDispositionMembers = 4;
        internal const int AttemptStateMembers = 5;
        internal const int TriggerSourceKindMembers = 4;
        internal const int GapKindMembers = 8;
        internal const int OwnedScopeKindMembers = 2;
        internal const int TimeShapeMembers = 2;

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
                    int version = Header(s, r, FoundationKind);
                    ReviewFoundation value = Foundation(s, r, version);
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
                    Enum(w, (int)value.Reason, PublicationFailureReasonMembers);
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
                        var reason = (PublicationFailureReason)Enum(r, PublicationFailureReasonMembers);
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

        // [Constraint] one sealed payload's file: its identity's ValueDigest (item id, inventory revision as invariant
        //   decimal, generation, sealed SHA-256), so the same sealed item always has the same path and no item id
        //   reaches the file system. The execution is the namespace's own, so it is not part of the path.
        internal static string PayloadPath(EvidenceReference item)
        {
            return PayloadDirectory + ValueDigest.Of(ImmutableArray.Create(item.ItemId, item.InventoryRevision.ToString(CultureInfo.InvariantCulture), item.Generation, item.Sha256));
        }

        internal static string Sha256(byte[] bytes)
        {
            using (var sha = new SHA256Managed())
            {
                return Hex(sha.ComputeHash(bytes));
            }
        }

        // [Constraint] the same digest over an immutable array. A Computation hashes only a whole byte array, so the
        //   bytes are copied by index into one transient buffer: the array is held twice only while it is hashed.
        internal static string Sha256(ImmutableArray<byte> bytes)
        {
            if (bytes.IsDefault) throw new ArgumentException("A default array has no digest.");
            var copy = new byte[bytes.Length];
            for (int i = 0; i < copy.Length; i++) copy[i] = bytes[i];
            return Sha256(copy);
        }

        private static string Hex(byte[] hash)
        {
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

        private static int Header(MemoryStream s, BinaryReader r, byte kind)
        {
            if (r.ReadByte() != 'M' || r.ReadByte() != 'B' || r.ReadByte() != 'N' || r.ReadByte() != 'D') throw new ArgumentException("Not a review bundle file.");
            if (r.ReadByte() != kind) throw new ArgumentException("Another bundle file kind.");
            int version = r.ReadInt32();
            if (version < 1 || version > Version) throw new ArgumentException("An unknown bundle format version.");
            return version;
        }

        private static void End(MemoryStream s)
        {
            if (s.Position != s.Length) throw new ArgumentException("Trailing bytes after the value.");
        }

        private static void Foundation(BinaryWriter w, ReviewFoundation f)
        {
            if (!Present(w, f != null)) return;
            Enum(w, (int)f.Content, ContentKindMembers);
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

        private static ReviewFoundation Foundation(MemoryStream s, BinaryReader r, int version)
        {
            if (!Present(r)) return null;
            var content = (ContentKind)Enum(r, ContentKindMembers);
            ExecutionSpine spine = Spine(s, r);
            int count = Array(s, r);
            bool timelineMissing = count < 0;
            TimelineEntry[] timeline = new TimelineEntry[Math.Max(count, 0)];
            for (int i = 0; i < count; i++) timeline[i] = Timeline(s, r, version);
            count = Array(s, r);
            bool indexMissing = count < 0;
            IndexEntry[] index = new IndexEntry[Math.Max(count, 0)];
            for (int i = 0; i < count; i++) index[i] = Index(s, r);
            count = Array(s, r);
            bool jobsMissing = count < 0;
            SealedJob[] jobs = new SealedJob[Math.Max(count, 0)];
            for (int i = 0; i < count; i++) jobs[i] = Job(s, r, version);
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
            Enum(w, (int)v.Completeness, CompletenessMembers);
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
            var completeness = (Completeness)Enum(r, CompletenessMembers);
            return new ExecutionSpine(executionId, references, terminal, series, policy, completeness, Texts(s, r));
        }

        private static void Terminal(BinaryWriter w, TerminalSnapshot v)
        {
            if (!Present(w, v != null)) return;
            Text(w, v.Identity);
            Enum(w, (int)v.Outcome, TerminalOutcomeMembers);
            w.Write(v.AdmittedThroughSequence);
            w.Write(v.Revision);
            Time(w, v.Observed);
            if (Present(w, v.Basis != null))
            {
                Enum(w, (int)v.Basis.Kind, BasisKindMembers);
                Text(w, v.Basis.FactId);
            }
        }

        private static TerminalSnapshot Terminal(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            string identity = Text(s, r);
            var outcome = (TerminalOutcome)Enum(r, TerminalOutcomeMembers);
            long through = r.ReadInt64();
            long revision = r.ReadInt64();
            ObservationTime observed = Time(s, r);
            TerminalBasis basis = null;
            if (Present(r))
            {
                var kind = (BasisKind)Enum(r, BasisKindMembers);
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
            Enum(w, (int)v.Kind, FrozenPolicyKindMembers);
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
            Enum(w, (int)v.InvalidReason, InvalidSettingsReasonMembers);
        }

        private static FrozenPolicyResolution Policy(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            var kind = (FrozenPolicyKind)Enum(r, FrozenPolicyKindMembers);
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
            return new FrozenPolicyResolution(kind, digest, terms, (InvalidSettingsReason)Enum(r, InvalidSettingsReasonMembers));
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
            Enum(w, (int)v.Source, EvidenceSourceKindMembers);
            Enum(w, (int)v.Requirement, EvidenceRequirementMembers);
            if (Present(w, v.TriggerClass.HasValue)) Enum(w, (int)v.TriggerClass.Value, TriggerClassMembers);
        }

        private static EvidenceObligation Obligation(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            var source = (EvidenceSourceKind)Enum(r, EvidenceSourceKindMembers);
            var requirement = (EvidenceRequirement)Enum(r, EvidenceRequirementMembers);
            TriggerClass? triggerClass = null;
            if (Present(r)) triggerClass = (TriggerClass)Enum(r, TriggerClassMembers);
            return new EvidenceObligation(source, requirement, triggerClass);
        }

        private static void Timeline(BinaryWriter w, TimelineEntry v)
        {
            if (!Present(w, v != null)) return;
            Enum(w, (int)v.Kind, TimelineEntryKindMembers);
            Command(w, v.Command);
            Lifecycle(w, v.Lifecycle);
        }

        private static TimelineEntry Timeline(MemoryStream s, BinaryReader r, int version)
        {
            if (!Present(r)) return null;
            var kind = (TimelineEntryKind)Enum(r, TimelineEntryKindMembers);
            CommandFact command = Command(s, r, version);
            return new TimelineEntry(kind, command, Lifecycle(s, r, version));
        }

        private static void Command(BinaryWriter w, CommandFact v)
        {
            if (!Present(w, v != null)) return;
            CommandAdmission a = v.Admission;
            if (Present(w, a != null))
            {
                CommandRef(w, a.Reference);
                Meaning(w, a.Meaning);
                Enum(w, (int)a.Classification, EffectiveClassificationMembers);
                Time(w, a.Started);
                w.Write(a.Revision);
            }
            Enum(w, (int)v.Stage, CommandStageMembers);
            EffectIssuance issuance = v.Issuance;
            if (Present(w, issuance != null))
            {
                Text(w, issuance.AttemptId);
                Enum(w, (int)issuance.Reason, EffectReasonMembers);
                Text(w, issuance.Justification);
                w.Write(issuance.IssuedRevision);
            }
            if (Present(w, v.Result != null))
            {
                Enum(w, (int)v.Result.Kind, ObjectiveResultKindMembers);
                Observations(w, v.Result.Observations);
            }
            Enum(w, (int)v.Uncertainty, UncertaintyKindMembers);
            Observations(w, v.Observations);
            Enum(w, (int)v.Continuation, ContinuationKindMembers);
            w.Write(v.SoftFailureCount);
            w.Write(v.Revision);
        }

        private static CommandFact Command(MemoryStream s, BinaryReader r, int version)
        {
            if (!Present(r)) return null;
            CommandAdmission admission = null;
            if (Present(r))
            {
                CommandReference reference = CommandRef(s, r);
                ProtectedCommandMeaning meaning = Meaning(s, r, version);
                var classification = (EffectiveClassification)Enum(r, EffectiveClassificationMembers);
                ObservationTime started = Time(s, r);
                admission = new CommandAdmission(reference, meaning, classification, started, r.ReadInt64());
            }
            var stage = (CommandStage)Enum(r, CommandStageMembers);
            EffectIssuance issuance = null;
            if (Present(r))
            {
                string attemptId = Text(s, r);
                var reason = (EffectReason)Enum(r, EffectReasonMembers);
                string justification = Text(s, r);
                issuance = new EffectIssuance(attemptId, reason, justification, r.ReadInt64());
            }
            ObjectiveResult result = null;
            if (Present(r))
            {
                var kind = (ObjectiveResultKind)Enum(r, ObjectiveResultKindMembers);
                result = new ObjectiveResult(kind, Observations(s, r));
            }
            var uncertainty = (UncertaintyKind)Enum(r, UncertaintyKindMembers);
            CommandObservations observations = Observations(s, r);
            var continuation = (ContinuationKind)Enum(r, ContinuationKindMembers);
            int softFailures = r.ReadInt32();
            return new CommandFact(admission, stage, issuance, result, uncertainty, observations, continuation, softFailures, r.ReadInt64());
        }

        private static void Meaning(BinaryWriter w, ProtectedCommandMeaning v)
        {
            if (!Present(w, v != null)) return;
            Text(w, v.AuthoredId);
            w.Write(v.Row);
            Enum(w, (int)v.Intent, CommandIntentMembers);
            Text(w, v.OriginalCommand);
            Text(w, v.OriginalTarget);
            Text(w, v.Group);
            Text(w, v.SessionId);
            Text(w, v.ProtectedInputDigest);
            Enum(w, (int)v.WaitIntent, WaitIntentMembers);
            Text(w, v.Page);
            Texts(w, v.OriginalFields);
            Text(w, v.CollectionRowKey);
            w.Write(v.EffectiveTimeout.Ticks);
            Text(w, v.TimeoutSource);
            Selection(w, v.ReadSelection);
        }

        private static ProtectedCommandMeaning Meaning(MemoryStream s, BinaryReader r, int version)
        {
            if (!Present(r)) return null;
            string authoredId = Text(s, r);
            int row = r.ReadInt32();
            var intent = (CommandIntent)Enum(r, CommandIntentMembers);
            string originalCommand = Text(s, r);
            string originalTarget = Text(s, r);
            string group = Text(s, r);
            string sessionId = Text(s, r);
            string digest = Text(s, r);
            var waitIntent = (WaitIntent)Enum(r, WaitIntentMembers);
            string page = Text(s, r);
            ImmutableArray<string> fields = Texts(s, r);
            string rowKey = Text(s, r);
            TimeSpan timeout = new TimeSpan(r.ReadInt64());
            string timeoutSource = Text(s, r);
            BrowserReadSelection selection = version >= 2 ? Selection(s, r) : null;
            return new ProtectedCommandMeaning(authoredId, row, intent, originalCommand, originalTarget, group, sessionId, digest, waitIntent, page, fields, rowKey, timeout, timeoutSource, selection);
        }

        private static void Selection(BinaryWriter w, BrowserReadSelection value)
        {
            if (!Present(w, value != null)) return;
            Enum(w, (int)value.Kind, BrowserReadKindMembers);
            Text(w, value.KeyColumn);
            Text(w, value.RowKey);
            Texts(w, value.Columns);
        }

        private static BrowserReadSelection Selection(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            var kind = (BrowserReadKind)Enum(r, BrowserReadKindMembers);
            string keyColumn = Text(s, r);
            string rowKey = Text(s, r);
            return new BrowserReadSelection(kind, keyColumn, rowKey, Texts(s, r));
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
            Enum(w, (int)v.DiagnosticsCollection, DiagnosticsCollectionMembers);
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
            var collection = (DiagnosticsCollection)Enum(r, DiagnosticsCollectionMembers);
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
            Enum(w, (int)v.Observation, DispositionMembers);
            Time(w, v.Observed);
            Array(w, v.Cells.IsDefault, v.Cells.IsDefault ? 0 : v.Cells.Length);
            if (v.Cells.IsDefault) return;
            foreach (ComparisonCell c in v.Cells)
            {
                if (!Present(w, c != null)) continue;
                w.Write(c.Row);
                Text(w, c.Column);
                Text(w, c.ProtectedExpected);
                Enum(w, (int)c.Observation, DispositionMembers);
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
            var observation = (Disposition)Enum(r, DispositionMembers);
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
                var cellObservation = (Disposition)Enum(r, DispositionMembers);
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
            Enum(w, (int)v.Kind, LifecycleFactKindMembers);
            Enum(w, (int)v.Boundary, BoundaryKindMembers);
            Enum(w, (int)v.Observation, ObservationMembers(Version));
            Enum(w, (int)v.Effect, ObservedEffectMembers);
            Enum(w, (int)v.Delivery, TerminalDeliveryStandingMembers);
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
            Enum(w, (int)v.ClosureScope, OwnClosureScopeMembers);
            Session(w, v.ClosureTarget);
            Session(w, v.Session);
            if (Present(w, v.AuthorityEnd != null))
            {
                w.Write(v.AuthorityEnd.OriginalEpoch);
                w.Write(v.AuthorityEnd.SupersedingEpoch);
            }
            w.Write(v.Revision);
        }

        private static LifecycleFact Lifecycle(MemoryStream s, BinaryReader r, int version)
        {
            if (!Present(r)) return null;
            string identity = Text(s, r);
            var kind = (LifecycleFactKind)Enum(r, LifecycleFactKindMembers);
            var boundary = (BoundaryKind)Enum(r, BoundaryKindMembers);
            var observation = (BoundaryObservationKind)Enum(r, ObservationMembers(version));
            var effect = (ObservedEffect)Enum(r, ObservedEffectMembers);
            var delivery = (TerminalDeliveryStanding)Enum(r, TerminalDeliveryStandingMembers);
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
            var scope = (OwnClosureScope)Enum(r, OwnClosureScopeMembers);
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
                    Enum(w, (int)u.Role, ItemRoleMembers);
                    Enum(w, (int)u.Requirement, EvidenceRequirementMembers);
                    CommandRef(w, u.Command);
                    Text(w, u.WindowId);
                    if (Present(w, u.TriggerClass.HasValue)) Enum(w, (int)u.TriggerClass.Value, TriggerClassMembers);
                }
            }
            Enum(w, (int)v.Payload, SealedPayloadMembers);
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
                var role = (ItemRole)Enum(r, ItemRoleMembers);
                var requirement = (EvidenceRequirement)Enum(r, EvidenceRequirementMembers);
                CommandReference command = CommandRef(s, r);
                string windowId = Text(s, r);
                TriggerClass? triggerClass = null;
                if (Present(r)) triggerClass = (TriggerClass)Enum(r, TriggerClassMembers);
                uses[i] = new ItemUse(role, requirement, command, windowId, triggerClass);
            }
            var payload = (SealedPayload)Enum(r, SealedPayloadMembers);
            return new IndexEntry(item, producer, occurrence, Of(uses, usesMissing), payload, Bool(r));
        }

        private static void Job(BinaryWriter w, SealedJob v)
        {
            if (!Present(w, v != null)) return;
            JobReference(w, v.Job);
            Producer(w, v.Producer);
            Enum(w, (int)v.TriggerClass, TriggerClassMembers);
            Enum(w, (int)v.Disposition, JobDispositionMembers);
            Reference(w, v.VerifiedOutput);
            if (Present(w, v.Failure != null))
            {
                Text(w, v.Failure.Reason);
                w.Write(v.Failure.OmittedBytes);
                Time(w, v.Failure.Observed);
            }
            Array(w, v.Windows.IsDefault, v.Windows.IsDefault ? 0 : v.Windows.Length);
            // [Constraint] a missing (not set) or empty window array writes its count and no window, and every later
            //   field of the job is still written: this guards the loop and never returns, so the reader's own
            //   unconditional later reads stay aligned with the writer.
            if (!v.Windows.IsDefault)
            {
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
            Attempts(w, v.Attempts);
        }

        // [Constraint] the bounded summary as the seal carried it: counts, then the latest attempt and the last
        //   found-unclosed one, each absent on its own flag. A found-open attempt's FoundAt is the finding time, never
        //   a death or stop time.
        private static void Attempts(BinaryWriter w, AttemptSummary v)
        {
            if (!Present(w, v != null)) return;
            w.Write(v.AttemptsOpened);
            w.Write(v.FoundUnclosedCount);
            w.Write(v.DeferralsBeforeFirstAttempt);
            Attempt(w, v.Latest);
            Attempt(w, v.LastFoundUnclosed);
        }

        private static void Attempt(BinaryWriter w, AttemptFact v)
        {
            if (!Present(w, v != null)) return;
            w.Write(v.Number);
            Text(w, v.AttemptId);
            w.Write(v.ProcessId);
            Moment(w, v.ProcessStart);
            Time(w, v.Opened);
            Enum(w, (int)v.State, AttemptStateMembers);
            Time(w, v.FoundAt);
        }

        private static AttemptSummary Attempts(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            int opened = r.ReadInt32();
            int foundUnclosed = r.ReadInt32();
            int deferrals = r.ReadInt32();
            AttemptFact latest = Attempt(s, r);
            return new AttemptSummary(opened, foundUnclosed, deferrals, latest, Attempt(s, r));
        }

        private static AttemptFact Attempt(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            int number = r.ReadInt32();
            string id = Text(s, r);
            int pid = r.ReadInt32();
            DateTimeOffset start = Moment(r);
            ObservationTime opened = Time(s, r);
            var state = (AttemptState)Enum(r, AttemptStateMembers);
            return new AttemptFact(number, id, pid, start, opened, state, Time(s, r));
        }

        // [Constraint] a bundle written before Version 3 holds no attempt summary: its jobs read null, which says the
        //   summary is not available and never that no attempt opened.
        private static SealedJob Job(MemoryStream s, BinaryReader r, int version)
        {
            if (!Present(r)) return null;
            JobRef job = JobReference(s, r);
            ProducerRef producer = Producer(s, r);
            var triggerClass = (TriggerClass)Enum(r, TriggerClassMembers);
            var disposition = (JobDisposition)Enum(r, JobDispositionMembers);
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
            return new SealedJob(job, producer, triggerClass, disposition, output, failure, Of(windows, windowsMissing), version >= 3 ? Attempts(s, r) : null);
        }

        private static void Trigger(BinaryWriter w, TriggerFact v)
        {
            if (!Present(w, v != null)) return;
            Text(w, v.TriggerId);
            Enum(w, (int)v.TriggerClass, TriggerClassMembers);
            if (Present(w, v.Source != null))
            {
                Enum(w, (int)v.Source.Kind, TriggerSourceKindMembers);
                Text(w, v.Source.SourceId);
            }
            CommandRef(w, v.Command);
            Time(w, v.Observed);
            if (Present(w, v.Continuation.HasValue)) Enum(w, (int)v.Continuation.Value, ContinuationKindMembers);
            Bool(w, v.Terminal);
            if (Present(w, v.Requirement.HasValue)) Enum(w, (int)v.Requirement.Value, EvidenceRequirementMembers);
            Array(w, v.Jobs.IsDefault, v.Jobs.IsDefault ? 0 : v.Jobs.Length);
            if (!v.Jobs.IsDefault) foreach (JobRef job in v.Jobs) JobReference(w, job);
            Text(w, v.FootageGapId);
            Text(w, v.CoverageGapId);
        }

        private static TriggerFact Trigger(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            string triggerId = Text(s, r);
            var triggerClass = (TriggerClass)Enum(r, TriggerClassMembers);
            TriggerSource source = null;
            if (Present(r))
            {
                var kind = (TriggerSourceKind)Enum(r, TriggerSourceKindMembers);
                source = new TriggerSource(kind, Text(s, r));
            }
            CommandReference command = CommandRef(s, r);
            ObservationTime observed = Time(s, r);
            ContinuationKind? continuation = null;
            if (Present(r)) continuation = (ContinuationKind)Enum(r, ContinuationKindMembers);
            bool terminal = Bool(r);
            EvidenceRequirement? requirement = null;
            if (Present(r)) requirement = (EvidenceRequirement)Enum(r, EvidenceRequirementMembers);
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
                Enum(w, (int)g.Requirement, EvidenceRequirementMembers);
                Enum(w, (int)g.Kind, GapKindMembers);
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
                var requirement = (EvidenceRequirement)Enum(r, EvidenceRequirementMembers);
                var kind = (GapKind)Enum(r, GapKindMembers);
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
            Enum(w, (int)v.Source, EvidenceSourceKindMembers);
            w.Write(v.Generation);
        }

        private static ProducerRef Producer(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            string executionId = Text(s, r);
            string producerId = Text(s, r);
            var source = (EvidenceSourceKind)Enum(r, EvidenceSourceKindMembers);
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
                            Enum(w, (int)own.Process.Scope.Kind, OwnedScopeKindMembers);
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
                        scope = new OwnedScope(scopeId, (OwnedScopeKind)Enum(r, OwnedScopeKindMembers));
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
            Enum(w, (int)v.Disposition, DispositionMembers);
            w.Write(v.Value);
        }

        private static Measured<double> Ratio(BinaryReader r)
        {
            var disposition = (Disposition)Enum(r, DispositionMembers);
            return new Measured<double>(disposition, r.ReadDouble());
        }

        private static void Span(BinaryWriter w, Measured<TimeSpan> v)
        {
            Enum(w, (int)v.Disposition, DispositionMembers);
            w.Write(v.Value.Ticks);
        }

        private static Measured<TimeSpan> Span(BinaryReader r)
        {
            var disposition = (Disposition)Enum(r, DispositionMembers);
            return new Measured<TimeSpan>(disposition, new TimeSpan(r.ReadInt64()));
        }

        private static void Count(BinaryWriter w, Measured<long> v)
        {
            Enum(w, (int)v.Disposition, DispositionMembers);
            w.Write(v.Value);
        }

        private static Measured<long> Count(BinaryReader r)
        {
            var disposition = (Disposition)Enum(r, DispositionMembers);
            return new Measured<long>(disposition, r.ReadInt64());
        }

        private static void Time(BinaryWriter w, ObservationTime v)
        {
            if (!Present(w, v != null)) return;
            Text(w, v.ClockDomain);
            Bool(w, v.SourceKnown);
            w.Write(v.SourceTick);
            w.Write(v.ReceiptTick);
            Enum(w, (int)v.UtcDisposition, DispositionMembers);
            Moment(w, v.UtcBefore);
            Moment(w, v.UtcAfter);
            Enum(w, (int)v.Shape, TimeShapeMembers);
            w.Write(v.Precision.Ticks);
        }

        private static ObservationTime Time(MemoryStream s, BinaryReader r)
        {
            if (!Present(r)) return null;
            string domain = Text(s, r);
            bool sourceKnown = Bool(r);
            long sourceTick = r.ReadInt64();
            long receiptTick = r.ReadInt64();
            var utc = (Disposition)Enum(r, DispositionMembers);
            DateTimeOffset before = Moment(r);
            DateTimeOffset after = Moment(r);
            var shape = (TimeShape)Enum(r, TimeShapeMembers);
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

        private static int ObservationMembers(int version)
        {
            return version >= 4 ? BoundaryObservationKindMembers : 6;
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
