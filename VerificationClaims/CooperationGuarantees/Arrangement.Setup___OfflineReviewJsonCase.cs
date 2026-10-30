// ◆ Public record/inventory/publication producers and a bounded shipping offline-review process over owned storage.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.CooperationGuarantees
{
    // [Constraint] Every instance owns fresh roots, exact acquisition contexts and child Jobs. A failed assertion or
    //   setup retains its inputs/output, while cleanup still reconciles and releases every attempted writer tenure.
    //   The Entry is a sibling runtime asset from the same two-root verified build, never a compile dependency.
    internal sealed class OfflineReviewJsonCase
    {
        private readonly TimeProvider _time = TimeProvider.System;
        private readonly string _parent;
        private readonly List<Acquisition> _acquisitions = new List<Acquisition>();
        // [Constraint] Finite TEST corpus limits, shared by every actual producer in this fixture. Eleven live
        //   bindings are not eleven uncertain store commits. The longest command's four text copies fit M64KiB.
        private readonly ExecutionReadAdmissionLimits _historyReadLimits;
        private readonly SourceReadAdmissionLimits _inventoryReadLimits;
        private readonly PublicationReadAdmissionLimits _publicationReadLimits;
        private readonly Dictionary<string, string> _profile = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly string _profileName;
        private readonly string _profileHash;
        private readonly long _outputFixedBytes;
        private readonly Action<string> _trace;
        private int _runs;
        private int _commands;
        internal const long BaseTick = 9007199254740993;

        private OfflineReviewJsonCase(Action<string> trace)
        {
            _trace = trace;
            // [Constraint] One source-held launch DATA asset, declared by this whole test project. Runtime still
            //   receives its existing explicit environment; it never reads/parses this test/launch profile file.
            byte[] profile = File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "managed-review-small-v1.json"));
            _profileHash = Hash(profile);
            using (JsonDocument document = JsonDocument.Parse(profile))
            {
                _profileName = document.RootElement.GetProperty("name").GetString();
                foreach (JsonProperty setting in document.RootElement.GetProperty("environment").EnumerateObject())
                    _profile.Add(setting.Name, setting.Value.GetString());
                _outputFixedBytes = document.RootElement.GetProperty("boundaries").GetProperty("fixed_output_bytes").GetInt64();
            }
            _historyReadLimits = new ExecutionReadAdmissionLimits(ProfileCount("MEGA_ER_MAX_SCANS"),
                ProfileBytes("MEGA_ER_RETAINED_BYTES_PER_SCAN"), ProfileBytes("MEGA_ER_RETAINED_BYTES_TOTAL"),
                ProfileBytes("MEGA_ER_ENCODED_REVISION_BYTES"), ProfileBytes("MEGA_ER_DECODED_REVISION_BYTES"), ProfileLifetime("MEGA_ER_SCAN_LIFETIME_MS"));
            _inventoryReadLimits = new SourceReadAdmissionLimits(ProfileCount("MEGA_EI_MAX_READS"),
                ProfileBytes("MEGA_EI_STATE_BYTES_PER_READ"), ProfileBytes("MEGA_EI_STATE_BYTES_TOTAL"),
                ProfileBytes("MEGA_EI_DECODED_ROW_BYTES"), ProfileLifetime("MEGA_EI_READ_LIFETIME_MS"));
            _publicationReadLimits = new PublicationReadAdmissionLimits(ProfileCount("MEGA_SRB_MAX_READS"),
                ProfileBytes("MEGA_SRB_STATE_BYTES_PER_READ"), ProfileBytes("MEGA_SRB_STATE_BYTES_TOTAL"),
                ProfileBytes("MEGA_SRB_DECODED_ROW_BYTES"), ProfileLifetime("MEGA_SRB_READ_LIFETIME_MS"));
            _parent = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar);
            string key = Guid.NewGuid().ToString("N").Substring(0, 10);
            Root = Path.Combine(_parent, "xjc-" + key);
            DataRoot = Path.Combine(_parent, "xjd-" + key);
            PublicationRoot = Path.Combine(_parent, "xjp-" + key);
            string bin = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".."));
            Image = Path.Combine(bin, "Runs_RuntimeCommands.Entry", "Mega.TestExecution.Runs_RuntimeCommands.Entry.exe");
            Storage = new StorageRoot(DataRoot);
            Writer = SingleExecutionWriterBox.Create(new SingleExecutionWriterOptions(Storage, _time));
            Record = ExecutionRecordBox.Create(new ExecutionRecordOptions(Storage, _time, _historyReadLimits,
                ProfileCount("MEGA_ER_COMPACT_COMMAND_CAPACITY"), ProfileCount("MEGA_ER_MAX_UNSETTLED_BINDINGS"),
                ProfileBytes("MEGA_ER_MAX_UNSETTLED_BYTES"), ProfileBytes("MEGA_ER_READ_SCRATCH_BYTES"), ProfileBytes("MEGA_ER_WRITER_SCRATCH_BYTES"),
                new ExecutionReadPageBudget(ProfileCount("MEGA_ER_PAGE_ITEMS"), ProfileBytes("MEGA_ER_PAGE_BYTES")),
                new ExecutionReadWorkBudget(ProfileBytes("MEGA_ER_WORK_BYTES"), ProfileCount("MEGA_ER_WORK_REVISIONS")), ProfileCount("MEGA_ER_CATALOG_WINDOW_ITEMS")), Writer.WriteTail);
            Qualification = EvidenceBytesBox.Create(new EvidenceBytesOptions(Path.Combine(Root, "scratch"), _time));
            Inventory = EvidenceInventoryBox.Create(new EvidenceInventoryOptions(Storage, _time, _inventoryReadLimits), Record.Read, Writer.WriteTail, Qualification.Qualification);
            Publication = SealedReviewBundlesBox.Create(new SealedReviewBundlesOptions(PublicationRoot, _time,
                _publicationReadLimits, new SourceReadPageBudget(ProfileCount("MEGA_EI_PAGE_ITEMS"), ProfileBytes("MEGA_EI_PAGE_BYTES")),
                new SourceReadWorkBudget(ProfileBytes("MEGA_EI_WORK_BYTES")), _inventoryReadLimits.MaxStateBytesPerRead,
                ProfileCount("MEGA_SRB_MAX_ACTIVE_PUBLICATIONS"), ProfileBytes("MEGA_SRB_PUBLICATION_RESIDENT_BYTES"),
                ProfileBytes("MEGA_SRB_TOTAL_PUBLICATION_RESIDENT_BYTES"), ProfileCount("MEGA_SRB_MAX_TIMELINE_RUN_ROWS")), Inventory.Read, Writer.WriteTail);
        }

        internal string Root { get; }
        internal string DataRoot { get; }
        internal string PublicationRoot { get; }
        internal string Image { get; }
        internal StorageRoot Storage { get; }
        internal SingleExecutionWriterOffer Writer { get; }
        internal ExecutionRecordOffer Record { get; }
        internal EvidenceBytesOffer Qualification { get; }
        internal EvidenceInventoryOffer Inventory { get; }
        internal SealedReviewBundlesOffer Publication { get; }
        internal FrozenPolicyResolution Policy { get; private set; }
        internal ProcessRef RecordedProcess { get; private set; }

        internal static void WithCase(Action<OfflineReviewJsonCase> body, Action<string> trace)
        {
            var owner = new OfflineReviewJsonCase(trace);
            Exception failure = null;
            try { owner.Prepare(); body(owner); }
            catch (Exception primary) { failure = primary; }
            finally
            {
                try { owner.ReleaseWriters(); }
                catch (Exception cleanup)
                {
                    failure = failure == null ? cleanup : new AggregateException("export assertion/setup and cleanup failed", failure, cleanup);
                }
                if (failure == null) owner.RemoveRoots();
                else failure.Data["OfflineReviewRetainedRoots"] = owner.Root + ";" + owner.DataRoot + ";" + owner.PublicationRoot;
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private void Prepare()
        {
            if (PublicationRoot.Length > 46) throw new InvalidOperationException("owned TEMP exceeds publication root budget");
            foreach (string path in new[] { Root, DataRoot, PublicationRoot })
            {
                if (Directory.Exists(path)) throw new InvalidOperationException("fresh export root already exists");
                Directory.CreateDirectory(path);
            }
            Directory.CreateDirectory(Path.Combine(DataRoot, ".frames"));
            Directory.CreateDirectory(Path.Combine(Root, "scratch"));
            if (!File.Exists(Image)) throw new InvalidOperationException("the two-root build's exact shipping image is missing");
            string settings = Path.Combine(Root, "terms.txt");
            File.WriteAllText(settings, "MEGA-EVIDENCE-SETTINGS-V1\nschema=mega-evidence-terms/v1\n" +
                "frame-cadence-ms=250\nframe-width=16\nframe-height=12\njpeg-quality=71\nmax-jpeg-bytes=1048576\n" +
                "lead-in-ms=10000\nactive-protection-maximum-ms=90000\nmax-frames-per-window=404\nmax-windows=8\n" +
                "max-execution-frames=4096\nevidence-byte-bound=805306368\nrequired-reserve-bytes=2097152\n" +
                "sample-cadence-ms=750\nmax-owed-records=256\nvideo-width=16\nvideo-height=12\nvideo-fps=4\n" +
                "video-target-bits-per-second=700000\nmax-video-bytes=100663296\nvideo-queue-frames=60\n" +
                "video-queue-bytes=11796480\nmax-video-jobs=4\nadmission-start-below-cpu-percent=61\n" +
                "admission-pause-at-cpu-percent=86\nadmission-exclusion-scope=json-corpus\nadmission-worker-idle-bound-ms=30000\n" +
                "obligation=ResourceSeries,Required,run\nobligation=BrowserDiagnostics,Optional,run\n" +
                "obligation=LifecycleObservations,Optional,run\nobligation=VerificationStills,Optional,run\n" +
                "obligation=FailureVideo,Optional,ContinuedFailure\nend\n", new UTF8Encoding(false, true));
            var resolver = EvidenceSettingsBox.Create(new EvidenceSettingsOptions(settings, _time));
            PolicyResolutionResult resolution = resolver.ResolvePolicy(new PolicyResolutionRequest(EvidenceSettingsSchema.Current, Cut()), CancellationToken.None);
            if (resolution.Status != PolicyResolutionStatus.Resolved) throw new InvalidOperationException("public settings resolution failed: " + resolution.Status);
            Policy = new FrozenPolicyResolution(FrozenPolicyKind.Resolved, resolution.Digest, resolution.Terms, resolution.InvalidReason);
        }

        internal MonotonicCut Cut()
        {
            return new MonotonicCut(_time.GetTimestamp(), TimeSpan.FromSeconds(30));
        }

        internal static ObservationTime At(long tick)
        {
            var utc = new DateTimeOffset(2026, 10, 28, 11, 12, 13, TimeSpan.FromHours(2)).AddTicks(17);
            return new ObservationTime("export-corpus-clock", false, long.MinValue + 31, tick,
                Disposition.Unavailable, utc, utc.AddTicks(9), TimeShape.Interval, TimeSpan.FromTicks(7));
        }

        internal WriterGrant Seed(string invocation, ExternalReferences references, bool resolvedPolicy = false)
        {
            ExecutionBinding binding = Record.Activation.BindInvocation(invocation);
            var acquisition = new Acquisition(binding, "export-owner-" + _acquisitions.Count.ToString(CultureInfo.InvariantCulture));
            _acquisitions.Add(acquisition);
            AcquireResult acquired = Writer.Authority.Acquire(new AcquireRequest(binding, acquisition.Holder, GrantPurpose.Live, Cut()), CancellationToken.None);
            acquisition.Grant = acquired.Grant;
            if (acquired.Status != AcquireStatus.Acquired || acquired.Grant == null)
                throw new InvalidOperationException("public writer acquisition failed: " + acquired.Status);
            var duration = TimeSpan.FromMinutes(20);
            ActivateResult activated = Record.Activation.Activate(new ActivateRequest(acquired.Grant, invocation, references,
                new LifecycleSettings(duration, true, 3, true),
                resolvedPolicy ? Policy : new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage, null, null, InvalidSettingsReason.None),
                new DeadlineCoordinates(BaseTick, "export-corpus-clock", duration), At(BaseTick), Cut()), CancellationToken.None);
            if (activated.Status != ActivateStatus.Accepted) throw new InvalidOperationException("public activation failed: " + activated.Status);
            // [Constraint] A live review needs an actual inventory record as well as activated history. This public
            //   zero-observation producer is already retired; absent inventory is never relabelled empty success.
            ProducerRef empty = Producer(acquired.Grant, "zero-lifecycle", EvidenceSourceKind.LifecycleObservations);
            ProducerAnswer retired = Inventory.Intake.RetireProducer(new RetireProducerRequest(acquired.Grant, empty,
                ImmutableArray<EvidenceGap>.Empty, Cut()), CancellationToken.None);
            if (retired.Status != ProducerStatus.Retired) throw new InvalidOperationException("public empty producer retirement failed: " + retired.Status);
            EvidenceReadPage summary = null;
            EvidenceAnswer inventory = BoundedCooperationReads.Evidence(Inventory.Read,
                new ReadEvidenceRequest(binding, null, EvidenceReadSelection.ForSummary(), 0,
                    new SourceReadPageBudget(1, 1024 * 1024), new SourceReadWorkBudget(1024 * 1024), null, Cut()), page => summary = page);
            if (inventory.Status != EvidenceReadStatus.Ready || summary == null || summary.Summary == null)
                throw new InvalidOperationException("public inventory setup did not establish a readable record: " + inventory.Status);
            return acquired.Grant;
        }

        // [Constraint] These are explicit public producer input vectors. They establish record/read/format fidelity,
        //   not a claim that a browser or encoder performed the supplied observations.
        internal CommandReceipt Command(WriterGrant grant, string text, bool failed = false, bool missing = false, bool uncertain = false, bool notCollected = false)
        {
            var fields = missing ? ImmutableArray<string>.Empty : ImmutableArray.Create("", text, (string)null);
            var meaning = new ProtectedCommandMeaning("corpus-command-" + (++_commands).ToString(CultureInfo.InvariantCulture), 17,
                missing ? CommandIntent.SetOperationTimeout : CommandIntent.VerifyProperty, "corpus command", "#target",
                "", "session-1", ValueDigest.Of(ImmutableArray.Create<string>((string)null)), WaitIntent.NotAWait, "page", fields, null,
                TimeSpan.FromSeconds(13), "explicit", missing ? BrowserReadSelection.None :
                new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty));
            AdmitResult admitted = Record.History.AdmitCommand(new AdmitRequest(grant, meaning, At(BaseTick + 1), Cut()), CancellationToken.None);
            if (admitted.Status != AdmitStatus.Accepted) throw new InvalidOperationException("public command admission failed: " + admitted.Status);
            var cells = ImmutableArray.Create(new ComparisonCell(2, "", text, Disposition.Unavailable, text, null, false), (ComparisonCell)null);
            var details = missing ? default(ImmutableArray<CommandDetail>) : notCollected ? ImmutableArray<CommandDetail>.Empty :
                ImmutableArray.Create(new CommandDetail("detail", null, "", Disposition.Unavailable, At(BaseTick + 2), cells), (CommandDetail)null);
            var diagnostics = missing ? default(ImmutableArray<ResultDiagnostic>) : notCollected ? ImmutableArray<ResultDiagnostic>.Empty : ImmutableArray.Create(
                new ResultDiagnostic("console", text, 19, At(BaseTick + 3)), (ResultDiagnostic)null);
            var observations = new CommandObservations("", details, diagnostics,
                missing ? DiagnosticsCollection.NotApplicable : notCollected ? DiagnosticsCollection.NotCollected : DiagnosticsCollection.Interrupted,
                missing ? default(ImmutableArray<ResultPoll>) : notCollected ? ImmutableArray<ResultPoll>.Empty :
                ImmutableArray.Create(new ResultPoll(2, false, At(BaseTick + 4)), (ResultPoll)null),
                new ObservedSession("session-1", 3), null, false, true, missing ? (TimeSpan?)null : TimeSpan.Zero, At(BaseTick + 9));
            if (uncertain)
            {
                UncertaintyAnswer answer = Record.History.RecordCommandUncertainty(new UncertaintyRequest(grant, admitted.Admission.Reference, null,
                    UncertaintyKind.CompletionUnobserved, observations, Cut()), CancellationToken.None);
                if (answer.Status != ResultStatus.Accepted) throw new InvalidOperationException("public uncertainty failed: " + answer.Status);
                return null;
            }
            ResultAnswer result = Record.History.RecordCommandResult(new ResultRequest(grant, admitted.Admission.Reference, null,
                new ObjectiveResult(failed ? ObjectiveResultKind.Failed : ObjectiveResultKind.Succeeded, observations), Cut()), CancellationToken.None);
            if (result.Status != ResultStatus.Accepted) throw new InvalidOperationException("public command result failed: " + result.Status);
            return result.Receipt;
        }

        internal ProducerRef Producer(WriterGrant grant, string id, EvidenceSourceKind source)
        {
            var producer = new ProducerRef(grant.Binding.ExecutionId, id, source, 7);
            ProducerAnswer answer = Inventory.Intake.RegisterProducer(new RegisterProducerRequest(grant, producer, Cut()), CancellationToken.None);
            if (answer.Status != ProducerStatus.Registered) throw new InvalidOperationException("public producer registration failed: " + answer.Status);
            return producer;
        }

        internal void Samples(WriterGrant grant)
        {
            ProducerRef producer = Producer(grant, "resources", EvidenceSourceKind.ResourceSeries);
            ProcessRef self;
            using (Process process = Process.GetCurrentProcess())
                self = new ProcessRef(process.Id, new DateTimeOffset(process.StartTime), new OwnedScope(grant.Binding.ExecutionId, OwnedScopeKind.Execution));
            RecordedProcess = self;
            var own = new OwnProcessSample(self,
                new Measured<double>(Disposition.Absent, double.PositiveInfinity),
                new Measured<TimeSpan>(Disposition.Unavailable, TimeSpan.FromTicks(long.MinValue + 27)),
                new Measured<long>(Disposition.Absent, 9007199254740997),
                new Measured<long>(Disposition.Unavailable, long.MaxValue - 1),
                new Measured<long>(Disposition.Observed, 0));
            var samples = ImmutableArray.Create(
                new MachineSample(new Measured<double>(Disposition.Unavailable, double.NaN),
                    new Measured<TimeSpan>(Disposition.Absent, TimeSpan.FromTicks(long.MinValue + 11)),
                    new Measured<TimeSpan>(Disposition.Unavailable, TimeSpan.FromTicks(long.MaxValue - 13)),
                    new Measured<long>(Disposition.Unavailable, 9007199254740995),
                    new Measured<long>(Disposition.Absent, 37), new Measured<long>(Disposition.Observed, 0),
                    default(ImmutableArray<OwnProcessSample>), At(BaseTick + 7500000)),
                new MachineSample(new Measured<double>(Disposition.Observed, BitConverter.Int64BitsToDouble(long.MinValue)),
                    new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromTicks(123456789)),
                    new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromTicks(987654321)),
                    new Measured<long>(Disposition.Observed, 73), new Measured<long>(Disposition.Observed, 79),
                    new Measured<long>(Disposition.Observed, 83), ImmutableArray<OwnProcessSample>.Empty, At(BaseTick + 15000000)),
                new MachineSample(new Measured<double>(Disposition.Observed, 12.345678901234567),
                    new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromTicks(111)),
                    new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromTicks(222)),
                    new Measured<long>(Disposition.Observed, 89), new Measured<long>(Disposition.Observed, 97),
                    new Measured<long>(Disposition.Observed, 101), ImmutableArray.Create(own, (OwnProcessSample)null), At(BaseTick + 22500000)));
            SamplesAnswer answer = Inventory.Intake.RecordSamples(new SamplesRequest(grant, producer, 9, samples, Cut()), CancellationToken.None);
            if (answer.Status != AcceptStatus.Accepted) throw new InvalidOperationException("public resource samples failed: " + answer.Status);
        }

        internal EvidenceReference Still(WriterGrant grant, out byte[] bytes)
        {
            ProducerRef producer = Producer(grant, "stills", EvidenceSourceKind.BrowserFrames);
            bytes = JpegBytes();
            var occurrence = new SourceOccurrence("still-1", new ObservedSession("session-1", 3), At(BaseTick + 40), false,
                new ContentBinding(bytes.Length, Hash(bytes)));
            AcceptAnswer accepted = Inventory.Intake.AcceptCandidate(new CandidateRequest(grant, producer, ImmutableArray.Create(bytes),
                CandidateKind.Jpeg, occurrence, new ItemUse(ItemRole.AdmittedStill, EvidenceRequirement.Optional, null, "", null), Cut()), CancellationToken.None);
            if (accepted.Status != AcceptStatus.Accepted) throw new InvalidOperationException("public still candidate failed: " + accepted.Status + "/" + accepted.Refusal);
            return accepted.Item;
        }

        private static byte[] JpegBytes()
        {
            using (var stream = new MemoryStream())
            using (var image = new Bitmap(16, 12))
            {
                image.SetPixel(3, 4, Color.CornflowerBlue);
                image.Save(stream, ImageFormat.Jpeg);
                return stream.ToArray();
            }
        }

        internal void Gap(WriterGrant grant)
        {
            ProducerRef producer = Producer(grant, "lifecycle-gap", EvidenceSourceKind.LifecycleObservations);
            var gap = new EvidenceGap("gap-1", new EvidenceObligation(EvidenceSourceKind.LifecycleObservations, EvidenceRequirement.Optional, null),
                EvidenceRequirement.Optional, GapKind.Degraded, "source-stage", At(BaseTick + 42), At(BaseTick + 43), "gap details");
            GapAnswer answer = Inventory.Intake.RecordGap(new GapRequest(grant, producer, gap, Cut()), CancellationToken.None);
            if (answer.Status != AcceptStatus.Accepted) throw new InvalidOperationException("public gap failed: " + answer.Status);
        }

        internal JobRef FailedPreSubmitJob(WriterGrant grant, CommandReference command)
        {
            ProducerRef producer = Producer(grant, "window-frames", EvidenceSourceKind.BrowserFrames);
            byte[] bytes = JpegBytes();
            var occurrence = new SourceOccurrence("frame-1", new ObservedSession("session-1", 3), At(BaseTick + 5000000), true,
                new ContentBinding(bytes.Length, Hash(bytes)));
            AcceptAnswer frame = Inventory.Intake.AcceptCandidate(new CandidateRequest(grant, producer, ImmutableArray.Create(bytes), CandidateKind.Jpeg,
                occurrence, new ItemUse(ItemRole.VideoInput, EvidenceRequirement.Optional, command, "window-1", TriggerClass.ContinuedFailure), Cut()), CancellationToken.None);
            if (frame.Status != AcceptStatus.Accepted) throw new InvalidOperationException("public frame candidate failed: " + frame.Status + "/" + frame.Refusal);
            string gapId = ValueDigest.Of(ImmutableArray.Create(grant.Binding.ExecutionId, "window-missing", "window-1", "1"));
            var missing = new EvidenceGap(gapId, new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional, TriggerClass.ContinuedFailure),
                EvidenceRequirement.Optional, GapKind.CaptureMissing, "known-pre-submit-control", At(BaseTick + 4000000), At(BaseTick + 4100000), "intentional corpus gap");
            var window = new JobWindow("window-1", At(BaseTick), At(BaseTick + 7000000), true,
                ImmutableArray.Create(new JobFrame(frame.Item, occurrence)), ImmutableArray.Create(missing));
            JobAnswer accepted = Inventory.Jobs.AcceptVideoWork(new JobRequest(grant, producer, "job-1", "trigger-1", TriggerClass.ContinuedFailure,
                ImmutableArray.Create(window), Policy.Terms.Video, Cut()), CancellationToken.None);
            if (accepted.Status != AcceptStatus.Accepted) throw new InvalidOperationException("public video work acceptance failed: " + accepted.Status + "/" + accepted.Refusal);
            ProgressAnswer deferred = Inventory.Jobs.RecordWorkProgress(new ProgressRequest(grant, accepted.Job, ProgressKind.Pending,
                PendingReason.CpuBusy, null, null, null, null, Cut()), CancellationToken.None);
            if (deferred.Status != AcceptStatus.Accepted) throw new InvalidOperationException("public pre-attempt deferral failed: " + deferred.Status);
            // [Constraint] The corpus deliberately ends its owned work before any encoder submit; it reports that
            //   control as irrecoverable. It never invents an attempt opening, worker identity, stop time or output.
            ProgressAnswer failed = Inventory.Jobs.RecordWorkProgress(new ProgressRequest(grant, accepted.Job, ProgressKind.Irrecoverable,
                PendingReason.None, new JobFailure("deliberate corpus pre-submit failure", 23, At(BaseTick + 7100000)),
                null, null, null, Cut()), CancellationToken.None);
            if (failed.Status != AcceptStatus.Accepted) throw new InvalidOperationException("public pre-submit failure failed: " + failed.Status);
            return accepted.Job;
        }

        internal SourceManifest Publish(WriterGrant grant)
        {
            LifecycleAnswer ended = Record.History.RecordLifecycle(new LifecycleRequest(grant,
                new LifecycleFact("normal-end", LifecycleFactKind.NormalEnd, BoundaryKind.None, BoundaryObservationKind.None,
                    ObservedEffect.None, TerminalDeliveryStanding.None, null, null, null, At(BaseTick + 40000000), null, null,
                    OwnClosureScope.None, null, null, null, 0), Cut()), CancellationToken.None);
            if ((ended.Status != LifecycleStatus.Accepted && ended.Status != LifecycleStatus.AppendedAfterTerminal) || ended.Terminal == null)
                throw new InvalidOperationException("public normal end did not retain terminal");
            CloseRecordingAnswer closed = Record.History.CloseCommandRecording(new CloseRecordingRequest(grant, At(BaseTick + 40000001), Cut()), CancellationToken.None);
            if (closed.Status != CloseRecordingStatus.Closed) throw new InvalidOperationException("public command closure failed: " + closed.Status);
            // [Constraint] Collect only the at-most-five actual producer references at one pin, then release the
            //   read course before retiring anything. Missing/incomplete producers never become an empty ledger.
            var producers = new List<ProducerRef>();
            EvidenceAnswer producerRead = BoundedCooperationReads.Evidence(Inventory.Read,
                new ReadEvidenceRequest(grant.Binding, null, EvidenceReadSelection.ForProducers(), 0,
                    new SourceReadPageBudget(1, 1024 * 1024), new SourceReadWorkBudget(1024 * 1024), null, Cut()), page =>
                {
                    if (page.Producers.IsDefault) throw new InvalidOperationException("public producer ledger is unestablished");
                    foreach (ProducerSummary producer in page.Producers)
                    {
                        if (producer == null || producer.Producer == null) throw new InvalidOperationException("public producer row is missing");
                        if (producer.Standing == ProducerStanding.Retired) continue;
                        if (producers.Count == 5) throw new InvalidOperationException("closed corpus acquired extra producers");
                        producers.Add(producer.Producer);
                    }
                });
            if (producerRead.Status != EvidenceReadStatus.Ready) throw new InvalidOperationException("public producer traversal failed: " + producerRead.Status);
            foreach (ProducerRef producer in producers)
            {
                ProducerAnswer retired = Inventory.Intake.RetireProducer(new RetireProducerRequest(grant, producer, ImmutableArray<EvidenceGap>.Empty, Cut()), CancellationToken.None);
                if (retired.Status != ProducerStatus.Retired) throw new InvalidOperationException("public producer retirement failed: " + retired.Status);
            }
            // [Constraint] No capture-removal owner ran in this public producer fixture. Keep the auxiliary duty;
            //   never claim Finish/RemoveExecutionFrames established removal merely because no capture was started.
            HandoffAnswer handoff = Inventory.Finalization.BindHandoff(new HandoffRequest(grant, ended.Terminal.Identity, false, Cut()), CancellationToken.None);
            if (handoff.Status != HandoffStatus.Bound) throw new InvalidOperationException("public handoff failed: " + handoff.Status);
            SealAnswer sealedSource = Inventory.Finalization.SealEvidenceSource(new SealRequest(grant, Cut()), CancellationToken.None);
            if (sealedSource.Status != SealStatus.Sealed) throw new InvalidOperationException("public seal failed: " + sealedSource.Status);
            PublicationResult publication = Publication.Publish.PublishReview(new PublishRequest(grant, sealedSource.Manifest.Reference.ManifestDigest, Cut()), CancellationToken.None);
            if (publication.Status != PublicationStatus.Completed) throw new InvalidOperationException("public publication failed: " + publication.Status);
            return sealedSource.Manifest;
        }

        internal static string Hash(byte[] bytes)
        {
            using (var sha = new SHA256Managed()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        internal long ProfileBytes(string name) { return long.Parse(_profile[name], NumberStyles.None, CultureInfo.InvariantCulture); }
        private int ProfileCount(string name) { return checked((int)ProfileBytes(name)); }
        private TimeSpan ProfileLifetime(string name) { return new TimeSpan(checked(ProfileBytes(name) * TimeSpan.TicksPerMillisecond)); }

        // [Constraint] Independent boundary oracle for this controlled N1024/B4096 fixture and its selected Windows
        //   temp directory. Fixed bytes are versioned profile DATA; prospective caller ceilings follow the declared
        //   route. The known path-copy law includes the child GetTempPath trailing separator, not guessed native bytes.
        internal long MinimumOutputBytes(string view)
        {
            long directory = Root.Length + 1;
            long path = TextCharge(directory) + TextCharge(32) + TextCharge(49) + TextCharge(directory + 50) + 32 + 3 * 8;
            return checked(CallerOutputFloor(view) + path);
        }
        internal long CallerOutputFloor(string view)
        {
            long slices = ProfileBytes("MEGA_REVIEW_SLICE_BYTES");
            long caller = view == "locate" ? checked(ProfileBytes("MEGA_REVIEW_LOCATE_BYTES") + 3 * slices)
                : view == "overview" ? checked(4 * slices) : view == "rows" ? checked(3 * slices)
                : view == "evidence" ? checked(2 * slices) : slices;
            return checked(_outputFixedBytes + caller);
        }
        private static long TextCharge(long characters) { return 32 + (2 * characters + 7) / 8 * 8; }

        internal ReviewCommand Read(params string[] arguments)
        {
            return ReadWithTemporaryRoot(Root, arguments);
        }

        internal ReviewCommand ReadWithTemporaryRoot(string temporaryRoot, params string[] arguments)
        { return ReadWithSettings(temporaryRoot, null, arguments); }

        internal ReviewCommand ReadWithSettings(Dictionary<string, string> overrides, params string[] arguments)
        { return ReadWithSettings(Root, overrides, arguments); }

        private ReviewCommand ReadWithSettings(string temporaryRoot, Dictionary<string, string> overrides, params string[] arguments)
        {
            string stem = Path.Combine(Root, "read-" + (++_runs).ToString("D3", CultureInfo.InvariantCulture));
            var command = new StringBuilder(Quote(Image)).Append(" --mega-review");
            foreach (string argument in arguments) command.Append(' ').Append(Quote(argument));
            var environment = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "SystemRoot", Environment.GetEnvironmentVariable("SystemRoot") },
                { "TEMP", temporaryRoot }, { "TMP", temporaryRoot },
                { "MEGA_DATA_ROOT", DataRoot }, { "MEGA_PUBLICATION_ROOT", PublicationRoot },
            };
            foreach (KeyValuePair<string, string> setting in _profile) environment.Add(setting.Key, setting.Value);
            var changes = new StringBuilder();
            if (overrides != null) foreach (KeyValuePair<string, string> setting in overrides)
            {
                if (setting.Value == null) environment.Remove(setting.Key); else environment[setting.Key] = setting.Value;
                changes.Append(setting.Key).Append('=').Append(setting.Value ?? "<absent>").Append(';');
            }
            string profileDescription = _profileName + " sha256=" + _profileHash +
                (overrides == null ? " (unchanged)" : " overrides=" + changes);
            // [Constraint] Standard per-test output, not global console capture. Record the actual selected environment
            //   and explicit overrides before launch; this exact DATA profile/hash is common to the whole course.
            var keys = new List<string>(environment.Keys); keys.Sort(StringComparer.Ordinal);
            var resolved = new StringBuilder(profileDescription);
            foreach (string key in keys) resolved.Append('\n').Append(key).Append('=').Append(environment[key]);
            _trace(resolved.ToString());
            JobLaunchResult launch = JobLaunch.RunWithEnvironment(command.ToString(), Root, environment,
                stem + ".stdout.txt", stem + ".stderr.txt", 30000);
            return new ReviewCommand(launch, File.ReadAllText(stem + ".stdout.txt"), File.ReadAllText(stem + ".stderr.txt"),
                File.ReadAllBytes(stem + ".stdout.txt"), profileDescription);
        }

        private void ReleaseWriters()
        {
            Exception failure = null;
            try
            {
                if (Qualification.Retirement.Retire(Cut(), CancellationToken.None) != QualificationRetirement.Retired)
                    throw new InvalidOperationException("qualification cleanup remains owed");
            }
            catch (Exception cleanup) { failure = cleanup; }
            foreach (Acquisition acquisition in _acquisitions)
            {
                try
                {
                if (acquisition.Grant == null)
                {
                    AcquireResult reconciled = Writer.Authority.Acquire(
                        new AcquireRequest(acquisition.Binding, acquisition.Holder, GrantPurpose.Live, Cut()), CancellationToken.None);
                    acquisition.Grant = reconciled.Grant;
                    if (acquisition.Grant == null) throw new InvalidOperationException("attempted writer acquisition was not reconciled");
                }
                ReleaseResult released = Writer.Authority.Release(new ReleaseRequest(acquisition.Grant, Cut()), CancellationToken.None);
                if (released.Status != AuthorityReleaseStatus.Released || released.Acting != 0)
                    throw new InvalidOperationException("writer cleanup remains: " + released.Status);
                }
                catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException(failure, cleanup); }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private void RemoveRoots()
        {
            foreach (string path in new[] { Root, DataRoot, PublicationRoot })
            {
                string absolute = Path.GetFullPath(path);
                if (!absolute.StartsWith(_parent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("cleanup target escaped owned TEMP");
                if (Directory.Exists(absolute)) Directory.Delete(absolute, true);
            }
        }

        private static string Quote(string value)
        {
            var text = new StringBuilder("\"");
            int slashes = 0;
            foreach (char character in value)
            {
                if (character == '\\') { slashes++; continue; }
                text.Append('\\', character == '"' ? slashes * 2 + 1 : slashes);
                text.Append(character);
                slashes = 0;
            }
            return text.Append('\\', slashes * 2).Append('"').ToString();
        }

        private sealed class Acquisition
        {
            internal Acquisition(ExecutionBinding binding, string holder) { Binding = binding; Holder = holder; }
            internal ExecutionBinding Binding { get; }
            internal string Holder { get; }
            internal WriterGrant Grant { get; set; }
        }
    }

    internal sealed class ReviewCommand
    {
        internal ReviewCommand(JobLaunchResult launch, string output, string error, byte[] rawOutput, string profile)
        { Launch = launch; Output = output; Error = error; RawOutput = rawOutput; Profile = profile; }
        internal JobLaunchResult Launch { get; }
        internal string Output { get; }
        internal string Error { get; }
        internal byte[] RawOutput { get; }
        internal string Profile { get; }
        internal string Describe() { return Launch.Describe() + Environment.NewLine + Profile + Environment.NewLine + Output + Environment.NewLine + Error; }
    }
}
