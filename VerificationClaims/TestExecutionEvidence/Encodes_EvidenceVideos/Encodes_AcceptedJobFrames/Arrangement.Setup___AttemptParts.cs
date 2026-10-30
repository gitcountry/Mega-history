// ◆ EncodingAttempt over scripted collaborators: one execution's grant, its accepted jobs and frozen terms, the
//   scripted encoder, inventory, history, machine, admission and host identity, and logical time.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] Each instance owns fresh substitutes and its own ManualClock, with the scripted encoder; nothing
    //   touches the disk (the scratch root is a name only). Given a real encoder, its scratch root and the clock its
    //   cuts read, the same parts drive that encoder instead (Encoder is then null). A job's default windows are two
    //   gap-only windows with an established gap between them, so it represents three intervals and reads no frame
    //   payload.
    internal sealed class AttemptParts
    {
        internal const string ScratchRoot = "C:\\encoder-scratch-root";
        internal const string Scope = "encoder-scope";

        internal AttemptParts() : this(new ManualClock(), null, ScratchRoot)
        {
        }

        internal AttemptParts(TimeProvider clock, IEncoder encoder, string scratchRoot, VideoSpecification video = null)
            : this(clock, encoder, scratchRoot, video, EncoderMemorySetup.Custody(scratchRoot)) { }

        internal AttemptParts(TimeProvider clock, IEncoder encoder, string scratchRoot, VideoSpecification video,
            EncoderMemoryProfile profile, ExecutionReadAdmissionLimits historyLimits, SourceReadAdmissionLimits inventoryLimits)
            : this(clock, encoder, scratchRoot, video, new EncodeJobSlot(profile, historyLimits, inventoryLimits, scratchRoot)) { }

        // [Constraint] A real encoder and Protocol share the same production-shaped custody and producer limits.
        internal AttemptParts(TimeProvider clock, IEncoder encoder, string scratchRoot, VideoSpecification video, EncodeJobSlot custody)
        {
            if (custody == null) throw new ArgumentNullException(nameof(custody));
            Memory = custody;
            ExecutionReadAdmissionLimits historyLimits = custody.HistoryLimits;
            SourceReadAdmissionLimits inventoryLimits = custody.InventoryLimits;
            Clock = clock;
            Root = scratchRoot;
            Video = video ?? new VideoSpecification(320, 200, 4, 300000, 50000000, 64, 64000000, 4);
            var capture = new CaptureTerms(TimeSpan.FromMilliseconds(250), 640, 400, 55, 196608, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 404, 8, 1616, 50000000, 0, TimeSpan.FromSeconds(1), 64);
            History = new ScriptedHistory(new PolicyTerms("1", ImmutableArray<EvidenceObligation>.Empty, capture, Video, new AdmissionTerms(50, 80, Scope, TimeSpan.Zero)), historyLimits);
            Read = new ScriptedJobRead(inventoryLimits);
            Jobs = new ScriptedVideoJobs("exec-a");
            Encoder = encoder == null ? new ScriptedEncoder() : null;
            Machine = new ScriptedMachine();
            Admission = new ScriptedAdmission();
            Self = new ScriptedSelf();
            Attempt = new EncodingAttempt(Admission, Jobs, Read, History, encoder ?? Encoder, Machine, Self, scratchRoot, clock, PageBudget, WorkBudget, InventoryPageBudget, InventoryWorkBudget, historyLimits, inventoryLimits, Memory);
        }

        internal EncodeJobSlot Memory { get; }
        internal TimeProvider Clock { get; }
        internal string Root { get; }
        internal VideoSpecification Video { get; }
        internal ScriptedHistory History { get; }
        internal ScriptedJobRead Read { get; }
        internal ScriptedVideoJobs Jobs { get; }
        internal ScriptedEncoder Encoder { get; }
        internal ScriptedMachine Machine { get; }
        internal ScriptedAdmission Admission { get; }
        internal ScriptedSelf Self { get; }
        internal EncodingAttempt Attempt { get; }
        internal ExecutionReadPageBudget PageBudget { get; } = new ExecutionReadPageBudget(1, 64 * 1024);
        internal ExecutionReadWorkBudget WorkBudget { get; } = new ExecutionReadWorkBudget(1024 * 1024, 64);
        internal SourceReadPageBudget InventoryPageBudget { get; } = new SourceReadPageBudget(1, 64 * 1024);
        internal SourceReadWorkBudget InventoryWorkBudget { get; } = new SourceReadWorkBudget(1024 * 1024);

        internal static JobRef Job(string executionId, string jobId)
        {
            return new JobRef(executionId, jobId, "trigger-" + jobId, 7);
        }

        internal static WriterGrant Grant(string executionId)
        {
            return new WriterGrant(new ExecutionBinding(new StorageRoot("root"), executionId, "activation-1"), "holder", 1, "fence", GrantPurpose.Live);
        }

        // [Constraint] Registers job's summary in the inventory read: Pending(reason) unless the case gives another
        //   disposition, with the default windows and this instance's specification.
        internal JobSummary Accept(JobRef job, JobDisposition disposition = JobDisposition.Pending, PendingReason pending = PendingReason.NotStarted, EvidenceReference verified = null, JobFailure failure = null, AttemptFact latest = null, ImmutableArray<JobWindow> windows = default(ImmutableArray<JobWindow>))
        {
            if (windows.IsDefault) windows = ImmutableArray.Create(Window("w1", 0, 1000000), Window("w2", 2000000, 3000000));
            var producer = new ProducerRef(job.ExecutionId, "capture", EvidenceSourceKind.BrowserFrames, 1);
            var summary = new JobSummary(job, producer, TriggerClass.BlockingFailure, disposition, pending, verified, failure, windows, Video, new AttemptSummary(latest == null ? 0 : 1, 0, 0, latest, null));
            Read.Set(summary);
            return summary;
        }

        internal ProcessVideoRequest Request(JobRef job)
        {
            return new ProcessVideoRequest(Grant(job.ExecutionId), job, Cut(TimeSpan.FromMinutes(5)));
        }

        internal MonotonicCut Cut(TimeSpan bound)
        {
            return new MonotonicCut(Clock.GetTimestamp(), bound);
        }

        internal string Locator(JobRef job)
        {
            return AttemptNames.ScratchLocator(Root, job);
        }

        private static JobWindow Window(string id, long from, long to)
        {
            return new JobWindow(id, Point(from), Point(to), false, ImmutableArray<JobFrame>.Empty, ImmutableArray<EvidenceGap>.Empty);
        }

        private static ObservationTime Point(long tick)
        {
            return new ObservationTime("mega-clock-jobs", true, tick, tick, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
        }
    }
}
