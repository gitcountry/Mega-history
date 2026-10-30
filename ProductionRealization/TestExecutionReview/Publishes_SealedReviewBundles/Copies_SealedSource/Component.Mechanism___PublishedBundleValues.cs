// ◆ Per-call stream decoding of original bundle values with pre-allocation decoded and input-work accounting.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Text;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using static Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource.ReviewBundleFormat;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed partial class PublicationStore
    {
        private sealed class BundleReadPressure : Exception
        {
            internal BundleReadPressure(bool inputWork) { InputWork = inputWork; }
            internal bool InputWork { get; }
        }
        private sealed class BundleReadEnded : Exception
        {
            internal BundleReadEnded(CutEnd end) { End = end; }
            internal CutEnd End { get; }
        }

        // [Constraint] scalar grammar: integers/IEEE doubles and ticks are little-endian; presence/bool bytes are 0/1;
        //   strings are presence, int32 code-unit count and exact UTF16 units; nested arrays are missing or int32
        //   count and elements. Legacy encodings 1–3 admit six boundary-observation members, 4–5 nine, without
        //   retagging old data.
        // [Constraint] operation-local only: the enclosing read closes its stream before returning. No reader or
        //   native handle is put in a continuation. Charges reserve fresh arrays plus immutable copies and strings
        //   before allocation; they are a declared conservative CLR admission model, not a peak-memory witness.
        private sealed class BundleValueReader
        {
            private readonly BinaryReader _reader;
            private readonly long _length;
            private readonly TimeProvider _clock;
            private readonly MonotonicCut _cut;
            private readonly CancellationToken _cancellation;
            private long _position;
            private long _remainingDecoded;
            private long _remainingInput;

            internal BundleValueReader(BinaryReader reader, long length, long position, TimeProvider clock,
                MonotonicCut cut, CancellationToken cancellation, long decodedBytes, long inputBytes)
            {
                _reader = reader; _length = length; _position = position; _clock = clock; _cut = cut;
                _cancellation = cancellation; _remainingDecoded = decodedBytes; _remainingInput = inputBytes;
                Charge(1024);
            }
            internal long Position { get { return _position; } }
            internal long RemainingDecoded { get { return _remainingDecoded; } }
            internal long RemainingInput { get { return _remainingInput; } }
            internal void CheckCut() { RequireInput(0); }
            internal void ReserveDecoded(long bytes) { Charge(bytes); }
            internal long Long() { return ReadInt64(); }
            internal long FrameLength()
            {
                long length = ReadInt64();
                if (length < 1 || length > _length - _position)
                    throw new InvalidDataException("Frame length beyond the retained file.");
                return length;
            }
            internal void AdmitFrame(long length) { RequireInput(length); }
            internal void FrameEnd(long from, long length)
            {
                if (_position - from != length) throw new InvalidDataException("Another framed value length.");
            }
            private void Charge(long bytes)
            {
                if (bytes < 0 || bytes > _remainingDecoded) throw new BundleReadPressure(false);
                _remainingDecoded -= bytes;
            }
            private void RequireInput(long bytes)
            {
                CutEnd end = _cut.End(_clock.GetElapsedTime(_cut.EntryTimestamp), _cancellation.IsCancellationRequested);
                if (end != CutEnd.None) throw new BundleReadEnded(end);
                if (bytes > _length - _position) throw new EndOfStreamException();
                if (bytes < 0 || bytes > _remainingInput) throw new BundleReadPressure(true);
            }
            private void Input(long bytes) { RequireInput(bytes); _remainingInput -= bytes; _position += bytes; }
            private byte ReadByte() { Input(1); return _reader.ReadByte(); }
            private ushort ReadUInt16() { Input(2); return _reader.ReadUInt16(); }
            private int ReadInt32() { Input(4); return _reader.ReadInt32(); }
            private long ReadInt64() { Input(8); return _reader.ReadInt64(); }
            private double ReadDouble() { Input(8); return _reader.ReadDouble(); }

            internal int ReadHeader(byte kind)
            {
                if (ReadByte() != 'M' || ReadByte() != 'B' || ReadByte() != 'N' || ReadByte() != 'D' || ReadByte() != kind)
                    throw new InvalidDataException("Another bundle file kind or magic.");
                int version = ReadInt32();
                if (version < 1 || version > PublishedReviewEncoding.PagedBundle)
                    throw new InvalidDataException("Unknown bundle encoding.");
                return version;
            }
            internal void End()
            {
                RequireInput(0);
                if (_position != _length) throw new InvalidDataException("Trailing bundle bytes.");
            }
            internal int ArrayCount()
            {
                if (!Bool()) return -1;
                int count = ReadInt32();
                if (count < 0 || count > _length - _position) throw new InvalidDataException("Array count beyond source.");
                return count;
            }
            internal ExecutionSpine LegacySpinePrefix()
            {
                if (!Present()) return null;
                string execution = Text();
                ExternalReferences references = Present() ? new ExternalReferences(Text(), Text(), Text()) : null;
                return new ExecutionSpine(execution, references, Terminal(), Series(), Policy(), (Completeness)Enum(CompletenessMembers));
            }
            internal ExecutionSpine Spine()
            {
                if (!Present()) return null;
                return new ExecutionSpine(Text(), References(), Terminal(), Series(), Policy(),
                    (Completeness)Enum(CompletenessMembers));
            }
            internal long? NullableCount()
            {
                if (!Bool()) return null;
                long value = ReadInt64();
                if (value < 0) throw new InvalidDataException("Negative retained count.");
                return value;
            }
            internal bool? NullableBool() { return Bool() ? (bool?)Bool() : null; }
            internal PublishedReviewCounts Counts()
            {
                if (!Present()) return null;
                return new PublishedReviewCounts(NullableCount(), NullableCount(), NullableCount(), NullableCount(),
                    NullableCount(), NullableCount());
            }
            internal ExecutionBinding Binding()
            {
                if (!Present()) return null;
                StorageRoot root = Present() ? new StorageRoot(Text()) : null;
                return new ExecutionBinding(root, Text(), Text());
            }
            internal ExternalReferences References()
            {
                if (!Present()) return null;
                return new ExternalReferences(Text(), Text(), Text());
            }
            internal SourceManifest Source()
            {
                if (!Present()) return null;
                SealedSourceReference reference = null;
                if (Present())
                {
                    ExecutionBinding binding = Binding(); string digest = Text(); long revision = ReadInt64();
                    int encoding = ReadInt32();
                    if (encoding < 1 || encoding > SealedSourceEncoding.PinnedManifest)
                        throw new InvalidDataException("Unknown original source encoding.");
                    reference = new SealedSourceReference(binding, digest, revision, encoding);
                }
                SealedSourceCounts counts = Present() ? new SealedSourceCounts(NullableCount(), NullableCount(),
                    NullableCount(), NullableCount(), NullableCount(), NullableCount()) : null;
                FrozenPolicyResolution policy = Policy(); SampleSeriesReference series = Series();
                Completeness completeness = (Completeness)Enum(CompletenessMembers);
                return new SourceManifest(reference, counts, policy, series, completeness, SealedExecution());
            }
            internal SealedExecution SealedExecution()
            {
                if (!Present()) return null;
                SealedExecutionStorage storage = (SealedExecutionStorage)Enum(2);
                if (storage == SealedExecutionStorage.LegacyEmbedded)
                {
                    LegacySealedExecutionHeader legacy = null;
                    if (Present()) legacy = new LegacySealedExecutionHeader(ReadInt64(), References(), Terminal());
                    return new SealedExecution(legacy);
                }
                ExecutionHistoryPin pin = Present()
                    ? new ExecutionHistoryPin(Binding(), ReadInt64(), ReadInt64(), Text()) : null;
                ExecutionSummary summary = null;
                if (Present())
                {
                    ActivationSnapshot activation = Activation(); TerminalSnapshot terminal = Terminal();
                    CommandRecordingClosure closure = Present() ? new CommandRecordingClosure(ReadInt64(), Time()) : null;
                    long? commandCount = NullableCount(); long highWater = ReadInt64(); long lifecycleCount = ReadInt64();
                    ObservedEffect? cleanup = Present() ? (ObservedEffect?)Enum(ObservedEffectMembers) : null;
                    summary = new ExecutionSummary(activation, terminal, closure, commandCount, highWater,
                        lifecycleCount, cleanup, Bool());
                }
                return new SealedExecution(pin, summary);
            }
            private ActivationSnapshot Activation()
            {
                if (!Present()) return null;
                ExecutionBinding binding = Binding(); string invocation = Text(); ExternalReferences references = References();
                LifecycleSettings settings = null;
                if (Present()) settings = new LifecycleSettings(new TimeSpan(ReadInt64()), Bool(), ReadInt32(), Bool());
                FrozenPolicyResolution policy = Policy();
                DeadlineCoordinates deadline = Present() ? new DeadlineCoordinates(ReadInt64(), Text(), new TimeSpan(ReadInt64())) : null;
                ObservationTime activated = Time(); long revision = ReadInt64(); string meaning = Text(); long epoch = ReadInt64();
                return new ActivationSnapshot(binding, invocation, references, settings, policy, deadline, activated,
                    revision, meaning, epoch);
            }
            internal IndexEntry IndexHeader()
            {
                if (!Present()) return null;
                EvidenceReference item = Reference(); ProducerRef producer = Producer(); SourceOccurrence occurrence = Occurrence();
                ItemUseSummary summary = null;
                if (Present())
                    summary = new ItemUseSummary(Reference(), (ItemUseSetStanding)Enum(3), NullableCount(), NullableBool(), NullableBool());
                SealedPayload payload = (SealedPayload)Enum(SealedPayloadMembers);
                return new IndexEntry(item, producer, occurrence, summary, payload, Bool());
            }
            internal ItemUse ItemUse()
            {
                if (!Present()) return null;
                ItemRole role = (ItemRole)Enum(ItemRoleMembers);
                EvidenceRequirement requirement = (EvidenceRequirement)Enum(EvidenceRequirementMembers);
                CommandReference command = CommandRef();
                string window = Text();
                TriggerClass? trigger = Present() ? (TriggerClass?)Enum(TriggerClassMembers) : null;
                return new ItemUse(role, requirement, command, window, trigger);
            }
            internal EvidenceGap Gap()
            {
                if (!Present()) return null;
                string identity = Text(); EvidenceObligation obligation = Obligation();
                EvidenceRequirement requirement = (EvidenceRequirement)Enum(EvidenceRequirementMembers);
                GapKind kind = (GapKind)Enum(GapKindMembers);
                string stage = Text(); ObservationTime from = Time(); ObservationTime to = Time();
                return new EvidenceGap(identity, obligation, requirement, kind, stage, from, to, Text());
            }
            internal ImmutableArray<EvidenceGap> Gaps()
            {
                int count = Array();
                if (count < 0) return default(ImmutableArray<EvidenceGap>);
                var values = new EvidenceGap[count];
                for (int at = 0; at < count; at++) values[at] = Gap();
                return ImmutableArray.Create(values);
            }
        internal TerminalSnapshot Terminal()
        {
            if (!Present()) return null;
            string identity = Text();
            var outcome = (TerminalOutcome)Enum(TerminalOutcomeMembers);
            long through = ReadInt64();
            long revision = ReadInt64();
            ObservationTime observed = Time();
            TerminalBasis basis = null;
            if (Present())
            {
                var kind = (BasisKind)Enum(BasisKindMembers);
                basis = new TerminalBasis(kind, Text());
            }
            return new TerminalSnapshot(identity, outcome, through, revision, observed, basis);
        }

        internal SampleSeriesReference Series()
        {
            if (!Present()) return null;
            long count = ReadInt64();
            string sha = Text();
            return new SampleSeriesReference(count, sha, ReadInt64());
        }

        internal FrozenPolicyResolution Policy()
        {
            if (!Present()) return null;
            var kind = (FrozenPolicyKind)Enum(FrozenPolicyKindMembers);
            string digest = Text();
            PolicyTerms terms = null;
            if (Present())
            {
                string schema = Text();
                int count = Array();
                bool obligationsMissing = count < 0;
                EvidenceObligation[] obligations = new EvidenceObligation[Math.Max(count, 0)];
                for (int i = 0; i < count; i++) obligations[i] = Obligation();
                CaptureTerms capture = null;
                if (Present())
                {
                    TimeSpan frameCadence = new TimeSpan(ReadInt64());
                    int frameWidth = ReadInt32();
                    int frameHeight = ReadInt32();
                    int jpegQuality = ReadInt32();
                    long maxJpegBytes = ReadInt64();
                    TimeSpan leadIn = new TimeSpan(ReadInt64());
                    TimeSpan activeProtectionMaximum = new TimeSpan(ReadInt64());
                    int maxFramesPerWindow = ReadInt32();
                    int maxWindows = ReadInt32();
                    int maxExecutionFrames = ReadInt32();
                    long evidenceByteBound = ReadInt64();
                    long requiredReserveBytes = ReadInt64();
                    TimeSpan sampleCadence = new TimeSpan(ReadInt64());
                    int maxOwedRecords = ReadInt32();
                    capture = new CaptureTerms(frameCadence, frameWidth, frameHeight, jpegQuality, maxJpegBytes, leadIn, activeProtectionMaximum, maxFramesPerWindow, maxWindows, maxExecutionFrames, evidenceByteBound, requiredReserveBytes, sampleCadence, maxOwedRecords);
                }
                VideoSpecification video = Present() ? Video() : null;
                AdmissionTerms admission = null;
                if (Present())
                {
                    int startBelow = ReadInt32();
                    int pauseAt = ReadInt32();
                    string scope = Text();
                    admission = new AdmissionTerms(startBelow, pauseAt, scope, new TimeSpan(ReadInt64()));
                }
                terms = new PolicyTerms(schema, Of(obligations, obligationsMissing), capture, video, admission);
            }
            return new FrozenPolicyResolution(kind, digest, terms, (InvalidSettingsReason)Enum(InvalidSettingsReasonMembers));
        }

        internal VideoSpecification Video()
        {
            int width = ReadInt32();
            int height = ReadInt32();
            int fps = ReadInt32();
            int bits = ReadInt32();
            long maxBytes = ReadInt64();
            int queueFrames = ReadInt32();
            long queueBytes = ReadInt64();
            return new VideoSpecification(width, height, fps, bits, maxBytes, queueFrames, queueBytes, ReadInt32());
        }

        internal EvidenceObligation Obligation()
        {
            if (!Present()) return null;
            var source = (EvidenceSourceKind)Enum(EvidenceSourceKindMembers);
            var requirement = (EvidenceRequirement)Enum(EvidenceRequirementMembers);
            TriggerClass? triggerClass = null;
            if (Present()) triggerClass = (TriggerClass)Enum(TriggerClassMembers);
            return new EvidenceObligation(source, requirement, triggerClass);
        }

        internal TimelineEntry Timeline(int version)
        {
            if (!Present()) return null;
            var kind = (TimelineEntryKind)Enum(TimelineEntryKindMembers);
            CommandFact command = Command(version);
            return new TimelineEntry(kind, command, Lifecycle(version));
        }

        internal CommandFact Command(int version)
        {
            if (!Present()) return null;
            CommandAdmission admission = null;
            if (Present())
            {
                CommandReference reference = CommandRef();
                ProtectedCommandMeaning meaning = Meaning(version);
                var classification = (EffectiveClassification)Enum(EffectiveClassificationMembers);
                ObservationTime started = Time();
                admission = new CommandAdmission(reference, meaning, classification, started, ReadInt64());
            }
            var stage = (CommandStage)Enum(CommandStageMembers);
            EffectIssuance issuance = null;
            if (Present())
            {
                string attemptId = Text();
                var reason = (EffectReason)Enum(EffectReasonMembers);
                string justification = Text();
                issuance = new EffectIssuance(attemptId, reason, justification, ReadInt64());
            }
            ObjectiveResult result = null;
            if (Present())
            {
                var kind = (ObjectiveResultKind)Enum(ObjectiveResultKindMembers);
                result = new ObjectiveResult(kind, Observations());
            }
            var uncertainty = (UncertaintyKind)Enum(UncertaintyKindMembers);
            CommandObservations observations = Observations();
            var continuation = (ContinuationKind)Enum(ContinuationKindMembers);
            int softFailures = ReadInt32();
            return new CommandFact(admission, stage, issuance, result, uncertainty, observations, continuation, softFailures, ReadInt64());
        }

        internal ProtectedCommandMeaning Meaning(int version)
        {
            if (!Present()) return null;
            string authoredId = Text();
            int row = ReadInt32();
            var intent = (CommandIntent)Enum(CommandIntentMembers);
            string originalCommand = Text();
            string originalTarget = Text();
            string group = Text();
            string sessionId = Text();
            string digest = Text();
            var waitIntent = (WaitIntent)Enum(WaitIntentMembers);
            string page = Text();
            ImmutableArray<string> fields = Texts();
            string rowKey = Text();
            TimeSpan timeout = new TimeSpan(ReadInt64());
            string timeoutSource = Text();
            BrowserReadSelection selection = version >= 2 ? Selection() : null;
            return new ProtectedCommandMeaning(authoredId, row, intent, originalCommand, originalTarget, group, sessionId, digest, waitIntent, page, fields, rowKey, timeout, timeoutSource, selection);
        }

        internal BrowserReadSelection Selection()
        {
            if (!Present()) return null;
            var kind = (BrowserReadKind)Enum(BrowserReadKindMembers);
            string keyColumn = Text();
            string rowKey = Text();
            return new BrowserReadSelection(kind, keyColumn, rowKey, Texts());
        }

        internal CommandObservations Observations()
        {
            if (!Present()) return null;
            string providerCode = Text();
            int count = Array();
            bool detailsMissing = count < 0;
            CommandDetail[] details = new CommandDetail[Math.Max(count, 0)];
            for (int i = 0; i < count; i++) details[i] = Detail();
            count = Array();
            bool diagnosticsMissing = count < 0;
            ResultDiagnostic[] diagnostics = new ResultDiagnostic[Math.Max(count, 0)];
            for (int i = 0; i < count; i++)
            {
                if (!Present()) continue;
                string kind = Text();
                string message = Text();
                int omitted = ReadInt32();
                diagnostics[i] = new ResultDiagnostic(kind, message, omitted, Time());
            }
            var collection = (DiagnosticsCollection)Enum(DiagnosticsCollectionMembers);
            count = Array();
            bool pollsMissing = count < 0;
            ResultPoll[] polls = new ResultPoll[Math.Max(count, 0)];
            for (int i = 0; i < count; i++)
            {
                if (!Present()) continue;
                int index = ReadInt32();
                bool satisfied = Bool();
                polls[i] = new ResultPoll(index, satisfied, Time());
            }
            ObservedSession session = Session();
            ObservationTime effectStarted = Time();
            bool effectObserved = Bool();
            bool completionObserved = Bool();
            TimeSpan? elapsed = null;
            if (Present()) elapsed = new TimeSpan(ReadInt64());
            return new CommandObservations(providerCode, Of(details, detailsMissing), Of(diagnostics, diagnosticsMissing), collection, Of(polls, pollsMissing), session, effectStarted, effectObserved, completionObserved, elapsed, Time());
        }

        internal CommandDetail Detail()
        {
            if (!Present()) return null;
            string identity = Text();
            string parent = Text();
            string stage = Text();
            var observation = (Disposition)Enum(DispositionMembers);
            ObservationTime observed = Time();
            int count = Array();
            bool cellsMissing = count < 0;
            ComparisonCell[] cells = new ComparisonCell[Math.Max(count, 0)];
            for (int i = 0; i < count; i++)
            {
                if (!Present()) continue;
                int row = ReadInt32();
                string column = Text();
                string expected = Text();
                var cellObservation = (Disposition)Enum(DispositionMembers);
                string observedText = Text();
                string matcher = Text();
                cells[i] = new ComparisonCell(row, column, expected, cellObservation, observedText, matcher, Bool());
            }
            return new CommandDetail(identity, parent, stage, observation, observed, Of(cells, cellsMissing));
        }

        internal LifecycleFact Lifecycle(int version)
        {
            if (!Present()) return null;
            string identity = Text();
            var kind = (LifecycleFactKind)Enum(LifecycleFactKindMembers);
            var boundary = (BoundaryKind)Enum(BoundaryKindMembers);
            var observation = (BoundaryObservationKind)Enum(ObservationMembers(version));
            var effect = (ObservedEffect)Enum(ObservedEffectMembers);
            var delivery = (TerminalDeliveryStanding)Enum(TerminalDeliveryStandingMembers);
            string participantId = Text();
            ParticipantIdentity participant = null;
            if (Present())
            {
                int pid = ReadInt32();
                DateTimeOffset start = Moment();
                participant = new ParticipantIdentity(pid, start, Text());
            }
            CommandReference command = CommandRef();
            ObservationTime observed = Time();
            ObservationTime source = Time();
            ObservationTime closureBegan = Time();
            var scope = (OwnClosureScope)Enum(OwnClosureScopeMembers);
            ObservedSession target = Session();
            ObservedSession session = Session();
            LiveAuthorityEnd authorityEnd = null;
            if (Present())
            {
                long original = ReadInt64();
                authorityEnd = new LiveAuthorityEnd(original, ReadInt64());
            }
            return new LifecycleFact(identity, kind, boundary, observation, effect, delivery, participantId, participant, command, observed, source, closureBegan, scope, target, session, authorityEnd, ReadInt64());
        }

        internal AttemptSummary Attempts()
        {
            if (!Present()) return null;
            int opened = ReadInt32();
            int foundUnclosed = ReadInt32();
            int deferrals = ReadInt32();
            AttemptFact latest = Attempt();
            return new AttemptSummary(opened, foundUnclosed, deferrals, latest, Attempt());
        }

        internal AttemptFact Attempt()
        {
            if (!Present()) return null;
            int number = ReadInt32();
            string id = Text();
            int pid = ReadInt32();
            DateTimeOffset start = Moment();
            ObservationTime opened = Time();
            var state = (AttemptState)Enum(AttemptStateMembers);
            return new AttemptFact(number, id, pid, start, opened, state, Time());
        }

        internal SealedJob Job(int version)
        {
            if (!Present()) return null;
            JobRef job = JobReference();
            ProducerRef producer = Producer();
            var triggerClass = (TriggerClass)Enum(TriggerClassMembers);
            var disposition = (JobDisposition)Enum(JobDispositionMembers);
            EvidenceReference output = Reference();
            JobFailure failure = null;
            if (Present())
            {
                string reason = Text();
                int omitted = ReadInt32();
                failure = new JobFailure(reason, omitted, Time());
            }
            int count = Array();
            bool windowsMissing = count < 0;
            JobWindow[] windows = new JobWindow[Math.Max(count, 0)];
            for (int i = 0; i < count; i++)
            {
                if (!Present()) continue;
                string windowId = Text();
                ObservationTime from = Time();
                ObservationTime to = Time();
                bool clamped = Bool();
                int frameCount = Array();
                bool framesMissing = frameCount < 0;
                JobFrame[] frames = new JobFrame[Math.Max(frameCount, 0)];
                for (int f = 0; f < frameCount; f++)
                {
                    if (!Present()) continue;
                    EvidenceReference item = Reference();
                    frames[f] = new JobFrame(item, Occurrence());
                }
                windows[i] = new JobWindow(windowId, from, to, clamped, Of(frames, framesMissing), Gaps());
            }
            return new SealedJob(job, producer, triggerClass, disposition, output, failure, Of(windows, windowsMissing), version >= 3 ? Attempts() : null);
        }

        internal TriggerFact Trigger()
        {
            if (!Present()) return null;
            string triggerId = Text();
            var triggerClass = (TriggerClass)Enum(TriggerClassMembers);
            TriggerSource source = null;
            if (Present())
            {
                var kind = (TriggerSourceKind)Enum(TriggerSourceKindMembers);
                source = new TriggerSource(kind, Text());
            }
            CommandReference command = CommandRef();
            ObservationTime observed = Time();
            ContinuationKind? continuation = null;
            if (Present()) continuation = (ContinuationKind)Enum(ContinuationKindMembers);
            bool terminal = Bool();
            EvidenceRequirement? requirement = null;
            if (Present()) requirement = (EvidenceRequirement)Enum(EvidenceRequirementMembers);
            int count = Array();
            bool jobsMissing = count < 0;
            JobRef[] jobs = new JobRef[Math.Max(count, 0)];
            for (int i = 0; i < count; i++) jobs[i] = JobReference();
            string footage = Text();
            return new TriggerFact(triggerId, triggerClass, source, command, observed, continuation, terminal, requirement, Of(jobs, jobsMissing), footage, Text());
        }

        internal EvidenceReference Reference()
        {
            if (!Present()) return null;
            string executionId = Text();
            string itemId = Text();
            long revision = ReadInt64();
            string generation = Text();
            long length = ReadInt64();
            return new EvidenceReference(executionId, itemId, revision, generation, length, Text());
        }

        internal ProducerRef Producer()
        {
            if (!Present()) return null;
            string executionId = Text();
            string producerId = Text();
            var source = (EvidenceSourceKind)Enum(EvidenceSourceKindMembers);
            return new ProducerRef(executionId, producerId, source, ReadInt64());
        }

        internal JobRef JobReference()
        {
            if (!Present()) return null;
            string executionId = Text();
            string jobId = Text();
            string triggerId = Text();
            return new JobRef(executionId, jobId, triggerId, ReadInt64());
        }

        internal SourceOccurrence Occurrence()
        {
            if (!Present()) return null;
            string occurrenceId = Text();
            ObservedSession session = Session();
            ObservationTime captured = Time();
            bool held = Bool();
            ContentBinding binding = null;
            if (Present())
            {
                long length = ReadInt64();
                binding = new ContentBinding(length, Text());
            }
            return new SourceOccurrence(occurrenceId, session, captured, held, binding);
        }

        internal CommandReference CommandRef()
        {
            if (!Present()) return null;
            string executionId = Text();
            string admissionId = Text();
            return new CommandReference(executionId, admissionId, ReadInt64());
        }

        internal ObservedSession Session()
        {
            if (!Present()) return null;
            string sessionId = Text();
            return new ObservedSession(sessionId, ReadInt32());
        }

        internal MachineSample Sample()
        {
            if (!Present()) return null;
            Measured<double> cpu = Ratio();
            Measured<TimeSpan> busy = Span();
            Measured<TimeSpan> capacity = Span();
            Measured<long> inUse = Count();
            Measured<long> available = Count();
            Measured<long> freeDisk = Count();
            int count = Array();
            bool ownMissing = count < 0;
            OwnProcessSample[] own = new OwnProcessSample[Math.Max(count, 0)];
            for (int i = 0; i < count; i++)
            {
                if (!Present()) continue;
                ProcessRef process = null;
                if (Present())
                {
                    int pid = ReadInt32();
                    DateTimeOffset start = Moment();
                    OwnedScope scope = null;
                    if (Present())
                    {
                        string scopeId = Text();
                        scope = new OwnedScope(scopeId, (OwnedScopeKind)Enum(OwnedScopeKindMembers));
                    }
                    process = new ProcessRef(pid, start, scope);
                }
                Measured<double> share = Ratio();
                Measured<TimeSpan> processorTime = Span();
                Measured<long> privateBytes = Count();
                Measured<long> ioRead = Count();
                own[i] = new OwnProcessSample(process, share, processorTime, privateBytes, ioRead, Count());
            }
            return new MachineSample(cpu, busy, capacity, inUse, available, freeDisk, Of(own, ownMissing), Time());
        }

        internal Measured<double> Ratio()
        {
            var disposition = (Disposition)Enum(DispositionMembers);
            return new Measured<double>(disposition, ReadDouble());
        }

        internal Measured<TimeSpan> Span()
        {
            var disposition = (Disposition)Enum(DispositionMembers);
            return new Measured<TimeSpan>(disposition, new TimeSpan(ReadInt64()));
        }

        internal Measured<long> Count()
        {
            var disposition = (Disposition)Enum(DispositionMembers);
            return new Measured<long>(disposition, ReadInt64());
        }

        internal ObservationTime Time()
        {
            if (!Present()) return null;
            string domain = Text();
            bool sourceKnown = Bool();
            long sourceTick = ReadInt64();
            long receiptTick = ReadInt64();
            var utc = (Disposition)Enum(DispositionMembers);
            DateTimeOffset before = Moment();
            DateTimeOffset after = Moment();
            var shape = (TimeShape)Enum(TimeShapeMembers);
            return new ObservationTime(domain, sourceKnown, sourceTick, receiptTick, utc, before, after, shape, new TimeSpan(ReadInt64()));
        }

        internal DateTimeOffset Moment()
        {
            long ticks = ReadInt64();
            long offset = ReadInt64();
            return new DateTimeOffset(ticks, new TimeSpan(offset));
        }

        internal ImmutableArray<string> Texts()
        {
            int count = Array();
            if (count < 0) return default(ImmutableArray<string>);
            var values = new string[count];
            for (int i = 0; i < count; i++) values[i] = Text();
            return ImmutableArray.Create(values);
        }

        internal string Text()
        {
            if (!Bool()) return null;
            int length = ReadInt32();
            if (length < 0 || length > (_length - _position) / 2) throw new ArgumentException("A text length beyond the file.");
            RequireInput(checked((long)length * 2));
            Charge(checked((long)length * 4 + 64));
            var units = new char[length];
            for (int i = 0; i < length; i++) units[i] = (char)ReadUInt16();
            return new string(units);
        }

        internal int Array()
        {
            if (!Bool()) return -1;
            int count = ReadInt32();
            if (count < 0 || count > _length - _position) throw new ArgumentException("An element count beyond the file.");
            Charge(checked((long)count * 16 + 64));
            return count;
        }

        internal int Enum(int members)
        {
            int value = ReadInt32();
            if (value < 0 || value >= members) throw new ArgumentException("An enum value this format version does not define.");
            return value;
        }

        internal bool Present()
        {
            bool present = Bool(); if (present) Charge(512); return present;
        }

        internal bool Bool()
        {
            byte value = ReadByte();
            if (value > 1) throw new ArgumentException("A presence or bool byte other than 0 or 1.");
            return value == 1;
        }
        }
    }
}
