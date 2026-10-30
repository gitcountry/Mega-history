// ◆ Root-only wiring for RuntimeCommandEntry: inert routines that assemble the box
//   offers each entry needs and return only the contracts that entry may call. No product behaviour; no Worker starts
//   here.
using System;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    // [Constraint] The record owners every entry reads or writes, and the write authority they all write under. The
    //   entry adapter builds each box's typed options from one configured data root; environment and command-line reads
    //   belong to that adapter, not here.
    public sealed class RecordOptions
    {
        public RecordOptions(SingleExecutionWriterOptions writer, ExecutionRecordOptions execution, EvidenceBytesOptions qualification, EvidenceInventoryOptions evidence, SealedReviewBundlesOptions publication)
        { Writer = writer; Execution = execution; Qualification = qualification; Evidence = evidence; Publication = publication; }
        public SingleExecutionWriterOptions Writer { get; }
        public ExecutionRecordOptions Execution { get; }
        public EvidenceBytesOptions Qualification { get; }
        public EvidenceInventoryOptions Evidence { get; }
        public SealedReviewBundlesOptions Publication { get; }
    }

    public sealed class LiveHostOptions
    {
        public LiveHostOptions(OwnedProcessesOptions processes, HostMachineOptions host, EvidenceSettingsOptions policy, RecordOptions records, BrowserSessionsOptions browser, BrowserFramesAndResourceSamplesOptions capture, EvidenceVideosOptions video, ExecutionObligationsOptions obligations, LiveExecutionOptions run, ServerOptions server)
        { Processes = processes; Host = host; Policy = policy; Records = records; Browser = browser; Capture = capture; Video = video; Obligations = obligations; Run = run; Server = server; }
        public OwnedProcessesOptions Processes { get; }
        public HostMachineOptions Host { get; }
        public EvidenceSettingsOptions Policy { get; }
        public RecordOptions Records { get; }
        public BrowserSessionsOptions Browser { get; }
        public BrowserFramesAndResourceSamplesOptions Capture { get; }
        public EvidenceVideosOptions Video { get; }
        public ExecutionObligationsOptions Obligations { get; }
        public LiveExecutionOptions Run { get; }
        public ServerOptions Server { get; }
    }

    // [Constraint] Recovery and the shared worker: records, evidence videos and obligations; no browser, collection or
    //   live control.
    public sealed class ObligationsEntryOptions
    {
        // [Constraint] The capture options carry the same temporary root the live host used, for removing an ended
        //   execution's frames only.
        public ObligationsEntryOptions(OwnedProcessesOptions processes, HostMachineOptions host, RecordOptions records, EvidenceVideosOptions video, ExecutionObligationsOptions obligations, BrowserFramesAndResourceSamplesOptions capture)
        { Processes = processes; Host = host; Records = records; Video = video; Obligations = obligations; Capture = capture; }
        public OwnedProcessesOptions Processes { get; }
        public HostMachineOptions Host { get; }
        public RecordOptions Records { get; }
        public EvidenceVideosOptions Video { get; }
        public ExecutionObligationsOptions Obligations { get; }
        public BrowserFramesAndResourceSamplesOptions Capture { get; }
    }

    // [Constraint] Offline review and final wait: read contracts only; no process, intervention, encoding or recovery
    //   capability.
    public sealed class ReadEntryOptions
    {
        public ReadEntryOptions(RecordOptions records, TimeProvider time, ReviewReadsBoxOptions review) { Records = records; Time = time; Review = review; }
        public RecordOptions Records { get; }
        public TimeProvider Time { get; }
        public ReviewReadsBoxOptions Review { get; }
    }

    // [Constraint] what each entry may call, and the native-tail retirements of the boxes its root constructed. Only
    //   the entry that called the root holds them; no box or participant receives another's retirement.
    public sealed class LiveHostOffer
    {
        public LiveHostOffer(IScriptServer server, IBrowserRetirement browser, IKickRetirement kick, IOwnedProcessesRetirement processes, IVideoRetirement video, IQualificationRetirement qualification) { Server = server; Browser = browser; Kick = kick; Processes = processes; Video = video; Qualification = qualification; }
        public IScriptServer Server { get; }
        public IBrowserRetirement Browser { get; }
        public IKickRetirement Kick { get; }
        public IOwnedProcessesRetirement Processes { get; }
        public IVideoRetirement Video { get; }
        public IQualificationRetirement Qualification { get; }
    }


    // [Constraint] the operator's exact recovery: the kick, its own launch tail and that launch's acquisition tail in
    //   the owned-process box, nothing else.
    public sealed class RecoveryOffer
    {
        public RecoveryOffer(IWorkKick kick, IKickRetirement kickRetirement, IOwnedProcessesRetirement processes) { Kick = kick; KickRetirement = kickRetirement; Processes = processes; }
        public IWorkKick Kick { get; }
        public IKickRetirement KickRetirement { get; }
        public IOwnedProcessesRetirement Processes { get; }
    }

    public sealed class SharedWorkerOffer
    {
        public SharedWorkerOffer(IWorkDispatch dispatch, IOwnedProcessesRetirement processes, IVideoRetirement video, IQualificationRetirement qualification, IExecutionRead executionRead) { Dispatch = dispatch; Processes = processes; Video = video; Qualification = qualification; ExecutionRead = executionRead; }
        public IWorkDispatch Dispatch { get; }
        public IOwnedProcessesRetirement Processes { get; }
        public IVideoRetirement Video { get; }
        public IQualificationRetirement Qualification { get; }
        // [Constraint] The already-constructed record reader, for the entry's one exact-kick frozen-linger selection;
        //   construction performs no read and this capability is never passed into another product box.
        public IExecutionRead ExecutionRead { get; }
    }

    // [Constraint] the read entries' offer. It holds no native owner: reads verify returned bytes by digest and never
    //   requalify (REQ-011 O74), so nothing on this path reaches IRepresentationQualification and no decode starts.
    public sealed class OfflineReviewOffer
    {
        public OfflineReviewOffer(ILocateExecutions locate, IReviewRead review, ReviewReadLimits readLimits) { Locate = locate; Review = review; ReadLimits = readLimits; }
        public ILocateExecutions Locate { get; }
        public IReviewRead Review { get; }
        public ReviewReadLimits ReadLimits { get; }
    }

    // [Constraint] Protocol: Process exit, for the roots that hold native tails (live host, shared worker, recovery).
    //   Construction is inert: no native context or acquisition activity exists until a decode, encode, launch or
    //   adoption runs. The entry first retires the work its root offered (the live host: Server.Retire until Retired,
    //   then Browser.Retire, joining all admitted setup/provider/profile duties even if no prior browser request
    //   succeeded, then Kick.Retire, which waits only for its own launch attempt; the shared worker: its dispatch
    //   has returned),
    //   then Processes.Retire, then Video.Retire and then Qualification.Retire, each again while it answers Owed
    //   within the entry's bounded retirement budget; Owed turns into Retired once the held call returned and its
    //   context was torn down or its activity joined. Processes.Retire closes the owned-process box's acquisitions and
    //   joins the tail a bounded launch, adoption or independent launch answer left there (a held Create or Pin, the
    //   settlement of its late result); it never waits for a launched or adopted process. It lets the process exit
    //   only when every retirement it holds answered Retired. Settled retained browser leaf/reason is reported once
    //   before exit; this operational report is not durable per-leaf history. At the budget an Owed answer is
    //   reported (with Video's
    //   acting job) and the process stays alive: a held native call keeps the host, and in the live host that codec
    //   answers Busy to the next test's work, so that acceptance stays Pending or Uncertain. The caller's Unfinished
    //   or Busy, the native tail (Owed), the actual Retired and the scratch cleanup duty remain separate facts; no
    //   finite native completion is promised. The read roots (offline review, final wait) and the operator recovery
    //   root reach no qualifying or encoding operation: their QB and EV are constructed inertly and never create a
    //   native context. The read roots hold no native box retirement; operator-output I/O has its separate owned exit.
    //   The operator recovery entry holds only its kick's
    //   launch attempt and that launch's acquisition tail: it retires KickRetirement and then Processes within its
    //   own bound and reports Owed at that bound like any native tail. Each owner invocation is a separate attempt:
    //   Server receives the configured duration unchanged; cut-taking ports receive their own original attempt cut.
    //   There is no aggregate remaining-budget restamp or finite total physical-exit deadline.
    public static class RuntimeHostComposition
    {
        // [Constraint] Live host: the entry calls StartServing on Server, and at shutdown follows the process-exit
        //   protocol above. The owed-work Kick after release reaches the shared worker through the independent launch,
        //   offered to obligations only.
        public static LiveHostOffer CreateLiveHost(LiveHostOptions options)
        {
            RequireOneClock("LiveHostOptions", Clocks(options.Records), options.Processes.Time, options.Host.Time, options.Policy.Time, options.Browser.Time, options.Capture.Time, options.Video.Time, options.Obligations.Time, options.Run.Time, options.Server.Time);
            OwnedProcessesOffer owned = OwnedProcessesBox.Create(options.Processes);
            IOwnedProcessControl processes = owned.Control;
            IHostObservation host = HostMachineBox.Create(options.Host);
            IPolicyResolutionRead policy = EvidenceSettingsBox.Create(options.Policy);
            RecordOffers records = CreateRecords(options.Records);
            BrowserSessionsOffer browser = BrowserSessionsBox.Create(options.Browser, processes, host, records.Execution.Effects);
            ICaptureControl capture = BrowserFramesAndResourceSamplesBox.Create(options.Capture, records.Evidence.Intake, records.Evidence.Jobs, browser.Frames, host, owned.Read, records.Execution.Invocations, records.Writer.Read, records.Writer.WriteTail);
            EvidenceVideosOffer video = EvidenceVideosBox.Create(options.Video, records.Evidence.Jobs, records.Evidence.Read, records.Execution.Read, host, owned.Read);
            ExecutionObligationsOffer obligations = ExecutionObligationsBox.Create(options.Obligations, records.Execution, records.Writer, records.Evidence, video.Processing, records.Publication, BrowserFramesAndResourceSamplesBox.CreateCleanup(options.Capture, records.Writer.WriteTail), processes, owned.Independent, host);
            IRunControl run = LiveExecutionBox.Create(options.Run, records.Execution, records.Writer.Authority, policy, browser.Sessions, browser.Effects, capture, obligations.Handoff, obligations.Kick, processes, owned.Read, host);
            return new LiveHostOffer(FitSharpToRuntimeBox.CreateServer(options.Server, run, host), browser.Retirement, obligations.KickRetirement, owned.Retirement, video.Retirement, records.Qualification.Retirement);
        }

        // [Constraint] Exact recovery for an operator: the entry kicks the shared worker for the exact execution and
        //   reports the KickAnswer and, after KickRetirement, the attempt's effect and disposition (Enqueued is an
        //   admitted attempt, never settlement; Busy or Closed means not admitted; the last attempt's disposition and
        //   observed creation never say whether the execution was reconciled). The operator reads readiness and final
        //   wait and requests again while unsettled. Nothing on this path reconciles, encodes or qualifies in the
        //   operator's process: it holds only the kick's bounded independent launch, retired through KickRetirement
        //   within the entry's own bound (hard rule 7); the shared worker owns reconciliation and native work.
        public static RecoveryOffer CreateRecovery(ObligationsEntryOptions options)
        {
            ObligationsRoot root = CreateObligations(options);
            return new RecoveryOffer(root.Obligations.Kick, root.Obligations.KickRetirement, root.Processes);
        }

        // [Constraint] Shared worker: the entry calls RunDispatch, which owns the census, attempts and idle exit, then
        //   follows the process-exit protocol.
        public static SharedWorkerOffer CreateSharedWorker(ObligationsEntryOptions options)
        {
            ObligationsRoot root = CreateObligations(options);
            return new SharedWorkerOffer(root.Obligations.Dispatch, root.Processes, root.Video.Retirement, root.Qualification.Retirement, root.ExecutionRead);
        }

        // [Constraint] Only the cross-owner incoming graph relation belongs here. Positivity, total capacities,
        //   scratch/stage floors and checked arithmetic stay with their existing owners, not a second validator.
        internal static string ResourceProfileRefusal(RuntimeResourceProfile resources)
        {
            return resources.Execution.MaxRetainedBytesPerScan > resources.Inventory.MaxDecodedRowBytes
                ? RuntimeDeployment.InventoryDecodedRowBytesSetting + " must cover " + RuntimeDeployment.ExecutionRetainedBytesPerScanSetting
                : null;
        }

        internal static RecordOptions CreateRecordOptions(RuntimeDeployment deployment, StorageRoot root, TimeProvider time)
        {
            RuntimeResourceProfile resources = deployment.Resources;
            return new RecordOptions(new SingleExecutionWriterOptions(root, time),
                new ExecutionRecordOptions(root, time, resources.Execution, resources.CommandCapacity,
                    resources.MaxUnsettledBindings, resources.MaxUnsettledBytes, resources.ReadScratchBytes,
                    resources.WriterScratchBytes, resources.ExecutionPages, resources.ExecutionWork, resources.CatalogWindowItems),
                new EvidenceBytesOptions(DataRootLayout.Child(deployment.DataRoot, DataRootLayout.VideoScratchChild), time),
                new EvidenceInventoryOptions(root, time, resources.Inventory),
                new SealedReviewBundlesOptions(deployment.PublicationRoot, time, resources.Publication,
                    resources.InventoryPages, resources.InventoryWork, resources.Inventory.MaxStateBytesPerRead,
                    resources.MaxActivePublications, resources.MaxPublicationResidentBytes,
                    resources.MaxTotalPublicationResidentBytes, resources.MaxTimelineRunRows));
        }

        internal static EvidenceVideosOptions CreateVideoOptions(RuntimeDeployment deployment, RecordOptions records, TimeProvider time)
        {
            RuntimeResourceProfile resources = deployment.Resources;
            return new EvidenceVideosOptions(DataRootLayout.Child(deployment.DataRoot, DataRootLayout.VideoScratchChild),
                DataRootLayout.Child(deployment.DataRoot, DataRootLayout.VideoExclusionChild), time,
                resources.ExecutionPages, resources.ExecutionWork, resources.InventoryPages, resources.InventoryWork,
                records.Execution.ReadLimits, records.Evidence.ReadLimits, resources.Encoder);
        }

        internal static ExecutionObligationsOptions CreateSettlementOptions(RuntimeDeployment deployment, TimeProvider time)
        {
            RuntimeResourceProfile resources = deployment.Resources;
            return new ExecutionObligationsOptions(new WorkerLaunchTerms(deployment.WorkerLaunchBudget),
                DataRootLayout.Child(deployment.DataRoot, DataRootLayout.DispatchExclusionChild), time,
                resources.ExecutionPages, resources.ExecutionWork, resources.InventoryPages, resources.InventoryWork,
                resources.PublicationWork, resources.DispatchWindowItems, resources.ActiveBindingCapacity);
        }

        // [Constraint] Only Review/FinalWait call this method. Catalog's independent pool reuses ER's configured
        //   R/Nc; SRB receives the actual EI S. These are matching logical input ceilings, not physical/shipping proof.
        //   Remaining all-selector/carrier and receiving adequacy is a proof obligation, not an invented byte default.
        internal static ReadEntryOptions CreateReadOptions(RuntimeDeployment deployment, StorageRoot root, TimeProvider time)
        {
            RuntimeResourceProfile resources = deployment.Resources;
            var review = new ReviewReadsBoxOptions(resources.Execution.MaxRetainedBytesPerScan,
                resources.Inventory.MaxStateBytesPerRead, resources.Publication.MaxStateBytesPerRead,
                resources.Execution.MaxRetainedBytesPerScan, resources.ReviewMaxPageItems,
                resources.ReviewMaxPagePayloadBytes, resources.ReviewSourceQuantumBytes, resources.ReviewSourceQuantumRevisions,
                resources.ReviewMaxConcurrentPerUnit, resources.ReviewReadinessBytes, resources.ReviewLocateBytes,
                resources.ReviewSliceBytes, resources.ReviewFinalWaitBytes);
            return new ReadEntryOptions(CreateRecordOptions(deployment, root, time), time, review);
        }

        public static OfflineReviewOffer CreateOfflineReview(ReadEntryOptions options)
        {
            ReviewReadsOffer reads = CreateReads(options);
            return new OfflineReviewOffer(reads.Locate, reads.Review, options.Review.Slices);
        }

        // [Constraint] Inert construction of the selected text or JSON stage owner. The entry abandons its stage
        //   before exit, including after a rendering or output failure.
        internal static IReviewOutput CreateReviewOutput(bool json, RuntimeResourceProfile resources)
        {
            return new ReviewOutput(json, resources.OutputSegmentCharacters, resources.OutputCopyBufferBytes);
        }

        // [Constraint] The one create-new operator output instance, constructed inertly. Its native tail remains
        //   separately retired even though the read root holds no native box retirement.
        internal static IOperatorOutputFile CreateOperatorOutput(ReadEntryOptions options)
        {
            RequireOneClock("ReadEntryOptions", Clocks(options.Records), options.Time);
            return new FileSystemOperatorOutput(options.Time);
        }

        internal static IClockContextSource CreateClockContextSource()
        {
            return HostMachineBox.CreateClockContextSource();
        }

        internal static IStartupPaths CreateStartupPaths(TimeProvider time)
        {
            return new StartupPaths(time);
        }

        internal static IProcessExit CreateLiveExit(LiveHostOffer root, TimeProvider time, TimeSpan attemptBudget, Action<string> report)
        {
            return new ProcessExit(ProcessExitKind.Live, root.Server, root.Browser, root.Kick, root.Processes, root.Video,
                root.Qualification, null, time, attemptBudget, report);
        }

        internal static IProcessExit CreateSharedWorkerExit(SharedWorkerOffer root, TimeProvider time, TimeSpan attemptBudget, Action<string> report)
        {
            return new ProcessExit(ProcessExitKind.SharedWorker, null, null, null, root.Processes, root.Video,
                root.Qualification, null, time, attemptBudget, report);
        }

        internal static IProcessExit CreateRecoveryExit(RecoveryOffer root, TimeProvider time, TimeSpan attemptBudget, Action<string> report)
        {
            return new ProcessExit(ProcessExitKind.Recovery, null, null, root.KickRetirement, root.Processes, null,
                null, null, time, attemptBudget, report);
        }

        internal static IProcessExit CreateOutputExit(IOperatorOutputFile output, TimeProvider time, TimeSpan attemptBudget, Action<string> report)
        {
            return new ProcessExit(ProcessExitKind.OperatorOutput, null, null, null, null, null, null, output,
                time, attemptBudget, report);
        }

        // [Constraint] the bounded final-wait observer; it holds no native owner (see the read roots above).
        public static IFinalWait CreateFinalWait(ReadEntryOptions options)
        {
            return CreateReads(options).FinalWait;
        }

        // [Constraint] Shared inert construction of the record owners and their write authority; no entry exposes more
        //   of it than its routine returns. Qualification is kept for its retirement, which the root's offer carries to
        //   the entry.
        private static RecordOffers CreateRecords(RecordOptions options)
        {
            SingleExecutionWriterOffer writer = SingleExecutionWriterBox.Create(options.Writer);
            ExecutionRecordOffer execution = ExecutionRecordBox.Create(options.Execution, writer.WriteTail);
            EvidenceBytesOffer qualification = EvidenceBytesBox.Create(options.Qualification);
            EvidenceInventoryOffer evidence = EvidenceInventoryBox.Create(options.Evidence, execution.Read, writer.WriteTail, qualification.Qualification);
            SealedReviewBundlesOffer publication = SealedReviewBundlesBox.Create(options.Publication, evidence.Read, writer.WriteTail);
            return new RecordOffers(writer, execution, qualification, evidence, publication);
        }

        private static ObligationsRoot CreateObligations(ObligationsEntryOptions options)
        {
            RequireOneClock("ObligationsEntryOptions", Clocks(options.Records), options.Processes.Time, options.Host.Time, options.Video.Time, options.Obligations.Time, options.Capture.Time);
            OwnedProcessesOffer owned = OwnedProcessesBox.Create(options.Processes);
            IOwnedProcessControl processes = owned.Control;
            IHostObservation host = HostMachineBox.Create(options.Host);
            RecordOffers records = CreateRecords(options.Records);
            EvidenceVideosOffer video = EvidenceVideosBox.Create(options.Video, records.Evidence.Jobs, records.Evidence.Read, records.Execution.Read, host, owned.Read);
            ExecutionObligationsOffer obligations = ExecutionObligationsBox.Create(options.Obligations, records.Execution, records.Writer, records.Evidence, video.Processing, records.Publication, BrowserFramesAndResourceSamplesBox.CreateCleanup(options.Capture, records.Writer.WriteTail), processes, owned.Independent, host);
            return new ObligationsRoot(obligations, owned.Retirement, video, records.Qualification, records.Execution.Read);
        }

        // [Constraint] reads only; the qualification CreateRecords composes for the inventory is never reached from
        //   here.
        private static ReviewReadsOffer CreateReads(ReadEntryOptions options)
        {
            RequireOneClock("ReadEntryOptions", Clocks(options.Records), options.Time);
            RecordOffers records = CreateRecords(options.Records);
            return ReviewReadsBox.Create(records.Execution.Invocations, records.Execution.Read, records.Evidence.Read, records.Publication.Read, options.Time, options.Review);
        }

        private static void RequireOneClock(string options, TimeProvider[] records, params TimeProvider[] additional)
        {
            TimeProvider first = null;
            // [Constraint] Closed arrays make this construction check inert: no caller iterator or deferred Concat
            //   executes here.
            for (int group = 0; group < 2; group++)
            {
                TimeProvider[] carried = group == 0 ? records : additional;
                foreach (TimeProvider time in carried)
                {
                    if (time == null) throw new ArgumentException(options + " carries a missing TimeProvider.");
                    if (first == null) first = time;
                    else if (!ReferenceEquals(first, time)) throw new ArgumentException(options + " must carry one TimeProvider instance for every owner; two differ.");
                }
            }
        }

        private static TimeProvider[] Clocks(RecordOptions records)
        {
            return new[] { records.Writer.Time, records.Execution.Time, records.Qualification.Time, records.Evidence.Time, records.Publication.Time };
        }

        private sealed class RecordOffers
        {
            internal RecordOffers(SingleExecutionWriterOffer writer, ExecutionRecordOffer execution, EvidenceBytesOffer qualification, EvidenceInventoryOffer evidence, SealedReviewBundlesOffer publication) { Writer = writer; Execution = execution; Qualification = qualification; Evidence = evidence; Publication = publication; }
            internal SingleExecutionWriterOffer Writer { get; }
            internal ExecutionRecordOffer Execution { get; }
            internal EvidenceBytesOffer Qualification { get; }
            internal EvidenceInventoryOffer Evidence { get; }
            internal SealedReviewBundlesOffer Publication { get; }
        }

        private sealed class ObligationsRoot
        {
            internal ObligationsRoot(ExecutionObligationsOffer obligations, IOwnedProcessesRetirement processes, EvidenceVideosOffer video, EvidenceBytesOffer qualification, IExecutionRead executionRead) { Obligations = obligations; Processes = processes; Video = video; Qualification = qualification; ExecutionRead = executionRead; }
            internal ExecutionObligationsOffer Obligations { get; }
            internal IOwnedProcessesRetirement Processes { get; }
            internal EvidenceVideosOffer Video { get; }
            internal EvidenceBytesOffer Qualification { get; }
            internal IExecutionRead ExecutionRead { get; }
        }

    }
}
