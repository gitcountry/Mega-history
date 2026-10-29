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
        private int _runs;
        private int _commands;
        internal const long BaseTick = 9007199254740993;

        private OfflineReviewJsonCase()
        {
            _parent = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar);
            string key = Guid.NewGuid().ToString("N").Substring(0, 10);
            Root = Path.Combine(_parent, "xjc-" + key);
            DataRoot = Path.Combine(_parent, "xjd-" + key);
            PublicationRoot = Path.Combine(_parent, "xjp-" + key);
            string bin = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".."));
            Image = Path.Combine(bin, "Runs_RuntimeCommands.Entry", "Mega.TestExecution.Runs_RuntimeCommands.Entry.exe");
            Storage = new StorageRoot(DataRoot);
            Writer = SingleExecutionWriterBox.Create(new SingleExecutionWriterOptions(Storage, _time));
            Record = ExecutionRecordBox.Create(new ExecutionRecordOptions(Storage, _time), Writer.WriteTail);
            Qualification = EvidenceBytesBox.Create(new EvidenceBytesOptions(Path.Combine(Root, "scratch"), _time));
            Inventory = EvidenceInventoryBox.Create(new EvidenceInventoryOptions(Storage, _time,
                new SourceReadAdmissionLimits(4, 16777216, 67108864, 1048576, TimeSpan.FromSeconds(30))),
                Record.Read, Writer.WriteTail, Qualification.Qualification);
            Publication = SealedReviewBundlesBox.Create(new SealedReviewBundlesOptions(PublicationRoot, _time), Inventory.Read, Writer.WriteTail);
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

        internal static void WithCase(Action<OfflineReviewJsonCase> body)
        {
            var owner = new OfflineReviewJsonCase();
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
            EvidenceReadPage inventory = InventoryPage(binding, null, EvidenceReadSelection.ForSummary(), 0, Cut());
            if (inventory.Summary == null)
                throw new InvalidOperationException("public inventory setup did not establish a readable summary");
            return acquired.Grant;
        }

        // [Constraint] These page/work budgets are requests for this finite authored test corpus, not claims about
        //   producer transfer ceilings. Every qualification keeps its original cut and releases its actual cursor.
        internal EvidenceReadPage InventoryPage(ExecutionBinding binding, InventoryReadExpectation expected,
            EvidenceReadSelection selection, long fromIndex, MonotonicCut cut)
        {
            EvidenceReadCursor cursor = null;
            Exception failure = null;
            try { return ReadInventoryPage(binding, expected, selection, fromIndex, cut, ref cursor); }
            catch (Exception primary) { failure = primary; throw; }
            finally { ReleaseInventoryCursor(cursor, failure); }
        }

        // [Constraint] OpenCleanup is filtered; its returned row count is not the next physical ordinal. Keep the
        //   owner's actual More cursor and original request start through the complete same-pin traversal.
        internal bool HasOpenTemporaryFrames(ExecutionBinding binding, InventoryReadExpectation expected, MonotonicCut cut)
        {
            EvidenceReadCursor cursor = null;
            Exception failure = null;
            bool found = false;
            long previousFrom = -1;
            try
            {
                while (true)
                {
                    EvidenceReadPage page = ReadInventoryPage(binding, expected, EvidenceReadSelection.ForOpenCleanup(), 0, cut, ref cursor);
                    if (page.Cleanup.IsDefault || page.Cleanup.Length > 1 || page.FromIndex <= previousFrom)
                        throw new InvalidOperationException("public cleanup page was missing or did not advance");
                    foreach (CleanupDuty duty in page.Cleanup)
                        found |= duty != null && duty.Kind == CleanupKind.TemporaryFrames && !duty.Done;
                    if (page.End == SourcePageEnd.Complete) return found;
                    previousFrom = page.FromIndex;
                }
            }
            catch (Exception primary) { failure = primary; throw; }
            finally { ReleaseInventoryCursor(cursor, failure); }
        }

        private EvidenceReadPage ReadInventoryPage(ExecutionBinding binding, InventoryReadExpectation expected,
            EvidenceReadSelection selection, long fromIndex, MonotonicCut cut, ref EvidenceReadCursor cursor)
        {
            long pass = -1, offset = -1;
            while (!cut.Lapsed(_time.GetElapsedTime(cut.EntryTimestamp)))
            {
                EvidenceAnswer answer = Inventory.Read.ReadEvidence(new ReadEvidenceRequest(binding, expected, selection, fromIndex,
                    new SourceReadPageBudget(1, 1048576), new SourceReadWorkBudget(8388608), cursor, cut), CancellationToken.None);
                if (answer != null && answer.Progress != null && answer.Progress.Continuation != null) cursor = answer.Progress.Continuation;
                if (answer != null && answer.Page != null && answer.Page.Continuation != null) cursor = answer.Page.Continuation;
                if (cut.Lapsed(_time.GetElapsedTime(cut.EntryTimestamp))) throw new InvalidOperationException("public inventory read outlasted its cut");
                if (answer != null && answer.Status == EvidenceReadStatus.Ready)
                {
                    EvidenceReadPage page = answer.Page;
                    InventoryReadPin pin = page == null ? null : page.Pin;
                    if (pin == null || !SameBinding(pin.Binding, binding) || page.Selection == null || page.Selection.Kind != selection.Kind ||
                        page.Selection.Job != null || page.Selection.Item != null ||
                        (selection.Kind == EvidenceReadKind.OpenCleanupPage ? page.FromIndex < fromIndex : page.FromIndex != fromIndex) ||
                        pin.Revision < 0 || pin.CommittedEndOffset < 0 || string.IsNullOrEmpty(pin.TailDigest) ||
                        page.End != SourcePageEnd.Complete && page.End != SourcePageEnd.More ||
                        page.End == SourcePageEnd.Complete && page.Continuation != null ||
                        page.End == SourcePageEnd.More && (page.Continuation == null || string.IsNullOrEmpty(page.Continuation.Token)) ||
                        selection.Kind == EvidenceReadKind.Summary && (page.Summary == null || page.End != SourcePageEnd.Complete) ||
                        expected != null && (pin.Revision < expected.MinimumRevision || expected.ExactPin != null &&
                            (!SameBinding(pin.Binding, expected.ExactPin.Binding) || pin.Revision != expected.ExactPin.Revision ||
                            pin.CommittedEndOffset != expected.ExactPin.CommittedEndOffset || pin.TailDigest != expected.ExactPin.TailDigest)))
                        throw new InvalidOperationException("public inventory read returned a foreign selection or prefix");
                    return page;
                }
                if (answer == null || answer.Status != EvidenceReadStatus.Scanning || answer.Progress == null || cursor == null ||
                    string.IsNullOrEmpty(cursor.Token) || answer.Progress.CompletedPasses < 0 || answer.Progress.NextInputOffset < 0 ||
                    answer.Progress.CompletedPasses < pass || answer.Progress.CompletedPasses == pass && answer.Progress.NextInputOffset <= offset)
                    throw new InvalidOperationException("public inventory read failed or did not advance");
                pass = answer.Progress.CompletedPasses; offset = answer.Progress.NextInputOffset;
            }
            throw new InvalidOperationException("public inventory read outlasted its cut");
        }

        private void ReleaseInventoryCursor(EvidenceReadCursor cursor, Exception primary)
        {
            try { if (cursor != null) Inventory.Read.ReleaseEvidenceRead(cursor); }
            catch (Exception cleanup)
            {
                if (primary != null) throw new AggregateException("public inventory read and cursor cleanup failed", primary, cleanup);
                throw;
            }
        }

        private static bool SameBinding(ExecutionBinding left, ExecutionBinding right)
        {
            if (left == null || right == null || left.Root == null || right.Root == null ||
                left.Root.Identity != right.Root.Identity || left.ActivationId != right.ActivationId ||
                left.ExecutionId == null || right.ExecutionId == null || left.ExecutionId.Length != right.ExecutionId.Length) return false;
            for (int i = 0; i < left.ExecutionId.Length; i++)
            {
                char a = left.ExecutionId[i], b = right.ExecutionId[i];
                if (a >= 'A' && a <= 'Z') a = (char)(a + ('a' - 'A'));
                if (b >= 'A' && b <= 'Z') b = (char)(b + ('a' - 'A'));
                if (a != b) return false;
            }
            return true;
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
            MonotonicCut readCut = Cut();
            EvidenceReadPage summary = InventoryPage(grant.Binding, null, EvidenceReadSelection.ForSummary(), 0, readCut);
            var expected = new InventoryReadExpectation(summary.Pin, 0);
            long from = 0;
            while (true)
            {
                EvidenceReadPage page = InventoryPage(grant.Binding, expected, EvidenceReadSelection.ForProducers(), from, readCut);
                if (page.Producers.IsDefault || page.Producers.Length > 1 ||
                    page.End != SourcePageEnd.Complete && page.End != SourcePageEnd.More)
                    throw new InvalidOperationException("public producer page was not qualified");
                foreach (ProducerSummary producer in page.Producers)
                {
                    if (producer == null) throw new InvalidOperationException("public producer page held an absent row");
                    if (producer.Standing == ProducerStanding.Retired) continue;
                    ProducerAnswer retired = Inventory.Intake.RetireProducer(new RetireProducerRequest(grant, producer.Producer, ImmutableArray<EvidenceGap>.Empty, Cut()), CancellationToken.None);
                    if (retired.Status != ProducerStatus.Retired) throw new InvalidOperationException("public producer retirement failed: " + retired.Status);
                }
                if (page.End == SourcePageEnd.Complete) break;
                if (page.Producers.Length == 0 || from > long.MaxValue - page.Producers.Length)
                    throw new InvalidOperationException("public producer page did not advance");
                from += page.Producers.Length;
            }
            // [Constraint] No capture-removal owner ran in this public producer fixture. Keep the auxiliary duty;
            //   never claim Finish/RemoveExecutionFrames established removal merely because no capture was started.
            HandoffAnswer handoff = Inventory.Finalization.BindHandoff(new HandoffRequest(grant, ended.Terminal.Identity, false, Cut()), CancellationToken.None);
            if (handoff.Status != HandoffStatus.Bound) throw new InvalidOperationException("public handoff failed: " + handoff.Status);
            SealAnswer sealedSource = Inventory.Finalization.SealEvidenceSource(new SealRequest(grant, Cut()), CancellationToken.None);
            if (sealedSource.Status != SealStatus.Sealed) throw new InvalidOperationException("public seal failed: " + sealedSource.Status);
            PublicationResult publication = Publication.Publish.PublishReview(new PublishRequest(grant, sealedSource.Manifest.ManifestDigest, Cut()), CancellationToken.None);
            if (publication.Status != PublicationStatus.Completed) throw new InvalidOperationException("public publication failed: " + publication.Status);
            return sealedSource.Manifest;
        }

        internal static string Hash(byte[] bytes)
        {
            using (var sha = new SHA256Managed()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        internal ReviewCommand Read(params string[] arguments)
        {
            return ReadWithTemporaryRoot(Root, arguments);
        }

        internal ReviewCommand ReadWithTemporaryRoot(string temporaryRoot, params string[] arguments)
        {
            string stem = Path.Combine(Root, "read-" + (++_runs).ToString("D3", CultureInfo.InvariantCulture));
            var command = new StringBuilder(Quote(Image)).Append(" --mega-review");
            foreach (string argument in arguments) command.Append(' ').Append(Quote(argument));
            var environment = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "SystemRoot", Environment.GetEnvironmentVariable("SystemRoot") },
                { "TEMP", temporaryRoot }, { "TMP", temporaryRoot },
                { "MEGA_DATA_ROOT", DataRoot }, { "MEGA_PUBLICATION_ROOT", PublicationRoot },
                { "MEGA_OPERATOR_READ_TIMEOUT_MS", "10000" },
                { "MEGA_REPORT_WRITE_TIMEOUT_MS", "10000" },
                { "MEGA_RETIRE_ATTEMPT_TIMEOUT_MS", "5000" },
            };
            JobLaunchResult launch = JobLaunch.RunWithEnvironment(command.ToString(), Root, environment,
                stem + ".stdout.txt", stem + ".stderr.txt", 30000);
            return new ReviewCommand(launch, File.ReadAllText(stem + ".stdout.txt"), File.ReadAllText(stem + ".stderr.txt"),
                File.ReadAllBytes(stem + ".stdout.txt"));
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
        internal ReviewCommand(JobLaunchResult launch, string output, string error, byte[] rawOutput)
        { Launch = launch; Output = output; Error = error; RawOutput = rawOutput; }
        internal JobLaunchResult Launch { get; }
        internal string Output { get; }
        internal string Error { get; }
        internal byte[] RawOutput { get; }
        internal string Describe() { return Launch.Describe() + Environment.NewLine + Output + Environment.NewLine + Error; }
    }
}
