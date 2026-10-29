// ◆ Closed job values: frozen terms, a producer, recorded window frames, window Missing extents, job requests, progress
//   requests and the record view for the job-rule cases.
using System;
using System.Collections.Immutable;
using System.Globalization;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_VideoJobTransitions;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_VideoJobTransitions
{
    internal static class JobValues
    {
        internal const string ExecutionId = "exec-1";
        internal const string OutputSha = "cc33";
        internal const long OutputLength = 4096;
        internal const string Locator = @"D:\scratch\exec-1\job-1";

        // [Constraint] a known source point at `tick` (precision one unit) in the one clock domain of these cases.
        internal static ObservationTime Time(long tick)
        {
            DateTimeOffset utc = new DateTimeOffset(2026, 10, 24, 12, 0, 0, TimeSpan.Zero);
            return new ObservationTime("boot-1", true, tick, tick, Disposition.Observed, utc, utc, TimeShape.Point, TimeSpan.FromTicks(1));
        }

        // [Constraint] only the receipt is known: the source coordinate stays unestablished.
        internal static ObservationTime Unknown(long receipt)
        {
            return new ObservationTime("boot-1", false, 0, receipt, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
        }

        internal static ProducerRef Producer(long generation = 1, string id = "capture", EvidenceSourceKind source = EvidenceSourceKind.BrowserFrames, string execution = ExecutionId)
        {
            return new ProducerRef(execution, id, source, generation);
        }

        internal static VideoSpecification Video(int maxVideoJobs = 16, int width = 960)
        {
            return new VideoSpecification(width, 600, 4, 700000, 100663296, 60, 11796480, maxVideoJobs);
        }

        // [Constraint] BlockingFailure footage Required, ContinuedFailure footage Optional, a per-run Required still
        //   and no footage obligation for ExecutionTimeout.
        internal static PolicyTerms Terms(int maxWindows = 8, int maxFramesPerWindow = 404, int maxVideoJobs = 16)
        {
            ImmutableArray<EvidenceObligation> obligations = ImmutableArray.Create(
                new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure),
                new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional, TriggerClass.ContinuedFailure),
                new EvidenceObligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Required, null));
            CaptureTerms capture = new CaptureTerms(TimeSpan.FromMilliseconds(250), 960, 600, 55, 196608, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90),
                maxFramesPerWindow, maxWindows, 4096, 805306368, 2097152, TimeSpan.FromSeconds(1), 64);
            return new PolicyTerms("1", obligations, capture, Video(maxVideoJobs), new AdmissionTerms(50, 90, "machine", TimeSpan.FromMinutes(1)));
        }

        internal static EvidenceReference Reference(int ordinal, string execution = ExecutionId)
        {
            string id = "item-" + ordinal.ToString(CultureInfo.InvariantCulture);
            return new EvidenceReference(execution, id, ordinal, id + "-r" + ordinal.ToString(CultureInfo.InvariantCulture), 100, "aa" + ordinal.ToString(CultureInfo.InvariantCulture));
        }

        internal static SourceOccurrence Occurrence(int ordinal, long tick = 0)
        {
            return new SourceOccurrence("frame-" + ordinal.ToString(CultureInfo.InvariantCulture), new ObservedSession("s-1", 1), Time(tick == 0 ? 100 + ordinal : tick), false,
                new ContentBinding(100, "aa" + ordinal.ToString(CultureInfo.InvariantCulture)));
        }

        internal static ItemUse WindowUse(string windowId, TriggerClass triggerClass = TriggerClass.BlockingFailure, EvidenceRequirement requirement = EvidenceRequirement.Required)
        {
            return new ItemUse(ItemRole.VideoInput, requirement, new CommandReference(ExecutionId, "adm-3", 3), windowId, triggerClass);
        }

        internal static ItemUse StillUse()
        {
            return new ItemUse(ItemRole.AdmittedStill, EvidenceRequirement.Required, new CommandReference(ExecutionId, "adm-3", 3), "", null);
        }

        // [Constraint] a recorded frame of `producer` (the default capture producer) with the given uses.
        internal static JobItem Item(int ordinal, ProducerRef producer = null, bool marked = false, bool deleted = false, params ItemUse[] uses)
        {
            ImmutableArray<ItemUse> recorded = uses.Length == 0 ? ImmutableArray.Create(WindowUse("w-1")) : ImmutableArray.Create(uses);
            return new JobItem(Reference(ordinal), producer ?? Producer(), Occurrence(ordinal), recorded, marked, deleted);
        }

        internal static JobFrame Frame(JobItem item) { return new JobFrame(item.Item, item.Occurrence); }

        internal static string GapId(string windowId, int ordinal, string execution = ExecutionId)
        {
            return ValueDigest.Of(ImmutableArray.Create(execution, "window-missing", windowId, ordinal.ToString(CultureInfo.InvariantCulture)));
        }

        internal static EvidenceGap Missing(string windowId, int ordinal, ObservationTime from, ObservationTime to, EvidenceRequirement requirement = EvidenceRequirement.Required,
            TriggerClass triggerClass = TriggerClass.BlockingFailure, string id = null, GapKind kind = GapKind.CaptureMissing)
        {
            return new EvidenceGap(id ?? GapId(windowId, ordinal), new EvidenceObligation(EvidenceSourceKind.FailureVideo, requirement, triggerClass), requirement, kind, "Ingress", from, to, null);
        }

        // [Constraint] a decided window From..To over ticks 0..1000.
        internal static JobWindow Window(string windowId, ImmutableArray<JobFrame> frames, ImmutableArray<EvidenceGap> missing, bool clamped = false)
        {
            return new JobWindow(windowId, Time(0), Time(1000), clamped, frames, missing);
        }

        internal static JobWindow Window(string windowId, params JobItem[] items)
        {
            JobFrame[] frames = new JobFrame[items.Length];
            for (int i = 0; i < items.Length; i++) frames[i] = Frame(items[i]);
            return Window(windowId, ImmutableArray.Create(frames), ImmutableArray<EvidenceGap>.Empty);
        }

        internal static JobRequest Request(string jobId, params JobWindow[] windows) { return Request(jobId, Producer(), TriggerClass.BlockingFailure, Video(), windows); }

        internal static JobRequest Request(string jobId, ProducerRef producer, TriggerClass triggerClass, VideoSpecification specification, params JobWindow[] windows)
        {
            return new JobRequest(null, producer, jobId, "trigger-1", triggerClass, ImmutableArray.Create(windows), specification, default(Mega.SharedPrimitives.Calculates_MonotonicCuts.MonotonicCut));
        }

        internal static ProducerSummary Registered(ProducerRef producer = null) { return new ProducerSummary(producer ?? Producer(), ProducerStanding.Registered, null); }

        internal static ProducerSummary Retired(ProducerRef producer = null)
        {
            return new ProducerSummary(producer ?? Producer(), ProducerStanding.Retired, Mega.TestExecution.Enforces_SingleExecutionWriter.GrantPurpose.Live);
        }

        internal static JobCase View(ImmutableArray<JobItem> items, ImmutableArray<JobSummary> jobs = default(ImmutableArray<JobSummary>), ImmutableArray<EvidenceGap> gaps = default(ImmutableArray<EvidenceGap>),
            bool handoff = false, ImmutableArray<CleanupDuty> cleanup = default(ImmutableArray<CleanupDuty>), long revision = 7, ProducerSummary producer = null, string execution = ExecutionId)
        {
            return new JobCase(execution, revision, items, ImmutableArray.Create(producer ?? Registered()), jobs.IsDefault ? ImmutableArray<JobSummary>.Empty : jobs,
                gaps.IsDefault ? ImmutableArray<EvidenceGap>.Empty : gaps, handoff, cleanup.IsDefault ? ImmutableArray<CleanupDuty>.Empty : cleanup);
        }

        // [Constraint] a recorded job with the given disposition and attempt facts over one window "w-1" of `items`.
        internal static JobSummary Job(string jobId, JobDisposition disposition, AttemptSummary attempts = null, EvidenceReference output = null, JobFailure failure = null, params JobItem[] items)
        {
            return new JobSummary(new JobRef(ExecutionId, jobId, "trigger-1", 5), Producer(), TriggerClass.BlockingFailure, disposition,
                disposition == JobDisposition.Pending ? PendingReason.NotStarted : PendingReason.None, output, failure, ImmutableArray.Create(Window("w-1", items)), Video(),
                attempts ?? new AttemptSummary(0, 0, 0, null, null));
        }

        internal static JobRef Ref(string jobId = "job-1") { return new JobRef(ExecutionId, jobId, "trigger-1", 5); }

        internal static AttemptOpening Opening(string attemptId, string predecessor = null, long opened = 500)
        {
            return new AttemptOpening(attemptId, predecessor, 4242, new DateTimeOffset(2026, 10, 24, 11, 0, 0, TimeSpan.Zero), Time(opened));
        }

        internal static AttemptFact Attempt(int number, string attemptId, AttemptState state = AttemptState.Open, long opened = 400)
        {
            return new AttemptFact(number, attemptId, 4242, new DateTimeOffset(2026, 10, 24, 11, 0, 0, TimeSpan.Zero), Time(opened), state, null);
        }

        internal static ProgressRequest Pending(PendingReason reason, string jobId = "job-1")
        {
            return new ProgressRequest(null, Ref(jobId), ProgressKind.Pending, reason, null, null, null, null, default(Mega.SharedPrimitives.Calculates_MonotonicCuts.MonotonicCut));
        }

        internal static ProgressRequest Deferral(AttemptOpening opening, PendingReason reason = PendingReason.Paused)
        {
            return new ProgressRequest(null, Ref(), ProgressKind.Pending, reason, null, null, null, opening, default(Mega.SharedPrimitives.Calculates_MonotonicCuts.MonotonicCut));
        }

        internal static ProgressRequest Processing(AttemptOpening opening, string locator = Locator)
        {
            return new ProgressRequest(null, Ref(), ProgressKind.Processing, PendingReason.None, null, null, locator, opening, default(Mega.SharedPrimitives.Calculates_MonotonicCuts.MonotonicCut));
        }

        internal static ProgressRequest Failed(JobFailure failure)
        {
            return new ProgressRequest(null, Ref(), ProgressKind.Irrecoverable, PendingReason.None, failure, null, null, null, default(Mega.SharedPrimitives.Calculates_MonotonicCuts.MonotonicCut));
        }

        internal static JobFailure Failure(string reason = "decoder refused the frames") { return new JobFailure(reason, 0, Time(900)); }

        internal static ProgressRequest Completed(long length = OutputLength, string sha = OutputSha)
        {
            return new ProgressRequest(null, Ref(), ProgressKind.Completed, PendingReason.None, null, new VideoCandidate(Locator, new ContentBinding(length, sha)), null, null,
                default(Mega.SharedPrimitives.Calculates_MonotonicCuts.MonotonicCut));
        }

        internal static QualifiedRepresentation Mp4(long length = OutputLength, string sha = OutputSha, string ruleId = RepresentationRules.Mp4V1RuleId, RepresentationKind kind = RepresentationKind.Mp4)
        {
            return new QualifiedRepresentation(kind, length, sha, 960, 600, ruleId);
        }
    }

    internal sealed class JobItem
    {
        internal JobItem(EvidenceReference item, ProducerRef producer, SourceOccurrence occurrence,
            ImmutableArray<ItemUse> uses, bool marked, bool deleted)
        {
            Uses = uses;
            bool still = false, video = !uses.IsDefault && uses.Length > 0;
            if (!uses.IsDefault) for (int i = 0; i < uses.Length; i++)
            {
                still |= uses[i] != null && uses[i].Role == ItemRole.AdmittedStill;
                video &= uses[i] != null && uses[i].Role == ItemRole.VideoInput;
            }
            Header = new ItemSummary(item, producer, occurrence, new ItemUseSummary(item,
                uses.IsDefault ? ItemUseSetStanding.Missing : ItemUseSetStanding.Present,
                uses.IsDefault ? (long?)null : uses.Length, uses.IsDefault ? (bool?)null : still,
                uses.IsDefault ? (bool?)null : video), marked, deleted);
        }
        internal readonly ItemSummary Header;
        internal readonly ImmutableArray<ItemUse> Uses;
        internal EvidenceReference Item { get { return Header.Item; } }
        internal SourceOccurrence Occurrence { get { return Header.Occurrence; } }
    }

    internal sealed class JobCase
    {
        internal JobCase(string execution, long revision, ImmutableArray<JobItem> items, ImmutableArray<ProducerSummary> producers,
            ImmutableArray<JobSummary> jobs, ImmutableArray<EvidenceGap> gaps, bool handoff, ImmutableArray<CleanupDuty> cleanup)
        { Execution = execution; Revision = revision; Items = items; Producers = producers; Jobs = jobs; Gaps = gaps;
            Handoff = handoff; Cleanup = cleanup; }
        internal readonly string Execution;
        internal readonly long Revision;
        internal readonly ImmutableArray<JobItem> Items;
        internal readonly ImmutableArray<ProducerSummary> Producers;
        internal readonly ImmutableArray<JobSummary> Jobs;
        internal readonly ImmutableArray<EvidenceGap> Gaps;
        internal readonly bool Handoff;
        internal readonly ImmutableArray<CleanupDuty> Cleanup;

        internal JobView Input(JobRequest request, JobRef progress)
        {
            ItemSummary[] headers = new ItemSummary[Items.Length];
            bool next = false;
            string nextId = "item-" + (Items.Length + 1).ToString(CultureInfo.InvariantCulture);
            for (int i = 0; i < Items.Length; i++)
            { headers[i] = Items[i].Header; next |= Items[i].Item.ItemId == nextId; }
            ImmutableArray<JobWindow> windows = request == null ? ImmutableArray<JobWindow>.Empty : request.Windows;
            if (progress != null) for (int i = 0; i < Jobs.Length; i++)
                if (Jobs[i] != null && Jobs[i].Job.JobId == progress.JobId) { windows = Jobs[i].Windows; break; }
            var matches = new System.Collections.Generic.List<JobFrameUseFacts>();
            if (!windows.IsDefault) for (int w = 0; w < windows.Length; w++)
            {
                JobWindow window = windows[w];
                if (window == null || window.Frames.IsDefault) continue;
                for (int f = 0; f < window.Frames.Length; f++)
                {
                    JobFrame frame = window.Frames[f];
                    if (frame == null || frame.Item == null) continue;
                    ItemUse first = null;
                    for (int i = 0; i < Items.Length; i++)
                    {
                        JobItem row = Items[i];
                        if (row.Item.ItemId != frame.Item.ItemId || row.Item.InventoryRevision != frame.Item.InventoryRevision ||
                            row.Item.Generation != frame.Item.Generation || row.Item.Length != frame.Item.Length ||
                            row.Item.Sha256 != frame.Item.Sha256 || !SameExecution(row.Item.ExecutionId, frame.Item.ExecutionId)) continue;
                        for (int u = 0; u < row.Uses.Length; u++)
                        {
                            ItemUse use = row.Uses[u];
                            if (use != null && use.Role == ItemRole.VideoInput && use.WindowId == window.WindowId)
                            { first = use; break; }
                        }
                        break;
                    }
                    matches.Add(new JobFrameUseFacts(frame.Item, window.WindowId, first));
                }
            }
            return new JobView(Execution, Revision, ImmutableArray.Create(headers), Producers, Jobs, Gaps, Handoff, Cleanup,
                Jobs.Length, Items.Length, next, ImmutableArray.CreateRange(matches));
        }

        private static bool SameExecution(string a, string b)
        {
            if (a == null || b == null) return a == null && b == null;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                char left = a[i], right = b[i];
                if (left >= 'A' && left <= 'Z') left = (char)(left - 'A' + 'a');
                if (right >= 'A' && right <= 'Z') right = (char)(right - 'A' + 'a');
                if (left != right) return false;
            }
            return true;
        }
    }
}
