//◆ Scope: Constructs each runtime mode's reachable capabilities and retirement owners.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
using Mega.BrowserAutomation.Operates_BrowserSessions;
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal sealed class LiveRoot
    {
        public LiveRoot(
            IRunControl run,
            IScriptServer server,
            IProcessExit exit)
        {
            Run = run;
            Server = server;
            Exit = exit;
        }
        public IRunControl Run { get; }
        public IScriptServer Server { get; }
        public IProcessExit Exit { get; }
    }
    internal sealed class WorkerRoot
    {
        public WorkerRoot(
            IWorkerCourse course,
            IProcessExit exit)
        {
            Course = course;
            Exit = exit;
        }
        //◆ Invariant:    One WorkerCourse is the only paced caller of this process's dispatcher.
        public IWorkerCourse Course { get; }
        public IProcessExit Exit { get; }
    }
    internal sealed class RecoveryRoot
    {
        public RecoveryRoot(
            IWorkKick kick,
            IProcessExit exit)
        {
            Kick = kick;
            Exit = exit;
        }
        public IWorkKick Kick { get; }
        public IProcessExit Exit { get; }
    }
    internal sealed class ReviewRoot
    {
        public ReviewRoot(
            IRecordRead record,
            ILocateExecutions locate,
            IReviewRead read,
            IFinalWait wait,
            IReviewOutput output,
            IOperatorOutputFile outputFile,
            IProcessExit exit,
            ITestCatalogueRead catalogue = null)
        {
            Record = record;
            Locate = locate;
            Read = read;
            Wait = wait;
            Output = output;
            OutputFile = outputFile;
            Exit = exit;
            Catalogue = catalogue;
        }
        public IRecordRead Record { get; }
        public ILocateExecutions Locate { get; }
        public IReviewRead Read { get; }
        public IFinalWait Wait { get; }
        public IReviewOutput Output { get; }
        public IOperatorOutputFile OutputFile { get; }
        public ITestCatalogueRead Catalogue { get; }
        public IProcessExit Exit { get; }
    }
    internal static class RuntimeHostComposition
    {
        public static IClockContextSource CreateClockContextSource()
        {
            return HostMachineBox.CreateClockContextSource();
        }
        public static IStartupPaths CreateStartupPaths(TimeProvider time)
        {
            return new StartupPaths(time);
        }
        //◆ Invariant:    Each producing root shares one clock context, Record offer, owned-process ledger and host
        //◆               observation among its owners.
        //◆ Invariant:    WorkerCourse receives the frozen idle bound directly. The dispatch and recovery owners do not
        //◆               read it from WorkerOptions.
        private static WorkerOptions WorkerTerms(RuntimeDeployment deployment, TimeProvider time)
        {
            return new WorkerOptions(deployment.DataRoot, deployment.WorkerExclusionDirectory,
                deployment.Resources.DispatchWindowItems, deployment.PublicationRoot, time);
        }

        //◆ Invariant:    The authenticated server owns run-control retirement. ProcessExit observes that server first.
        //◆               Bootstrap supplies its endpoint, and the browser owns only profile children minted under
        //◆               admitted TEMP.
        public static LiveRoot CreateLive(RuntimeDeployment deployment, string endpoint, TimeProvider time,
            Guid clockContext, bool usePreciseUtc)
        {
            IHostObservation observation = HostMachineBox.Create(new HostMachineOptions(time, clockContext, usePreciseUtc));
            ExecutionFactsOffer facts = ExecutionFactsBox.Create(time, deployment.Resources.MaximumRowBytes);
            OwnedProcessesOffer own = OwnedProcessesBox.Create(new OwnedProcessesOptions(time,
                deployment.RuntimeExecutable));
            IPolicyResolutionRead policy = EvidenceSettingsBox.Create(new EvidenceSettingsOptions(
                deployment.EvidenceSettings, time));
            BrowserSessionsOffer browser = BrowserSessionsBox.Create(new BrowserSessionsOptions(
                new BrowserLaunchTerms(deployment.BrowserExecutable, deployment.OperatorStageRoot,
                    deployment.ViewportWidth, deployment.ViewportHeight, deployment.ResponseProfilesDirectory), time), own.Control, observation,
                facts.Commands);
            CaptureOffer capture = CaptureBox.Create(new CaptureOptions(deployment.DataRoot, time), facts.Capture,
                browser.Frames, observation, own.Read, EvidenceBytesBox.CreateJpegRules());
            LiveObligationsOffer obligations = ExecutionObligationsBox.CreateLive(deployment.WorkerLaunchBudget,
                time, facts.Read, observation, own.Independent);
            //◆ Invariant:    Lifecycle and Capture share one Record course with the release observer. Its next writer
            //◆               acquisition drains the observer's retained probe close.
            IRunControl run = LiveExecutionBox.Create(deployment.DataRoot, time, facts.Control, facts.Commands,
                facts.Capture, facts.Read, facts.Outcome, policy, browser.Sessions, browser.Effects,
                capture.Control, obligations.Handoff, obligations.Kick, own.Control, own.Read, observation);
            IScriptServer server = FitSharpToRuntimeBox.CreateServer(new ServerOptions(endpoint,
                deployment.MaximumFrameBytes, deployment.ExchangeBudget, time), run, observation);
            IProcessExit exit = new ProcessExit(server, run, facts.Control, browser.Retirement, null, null,
                obligations.KickRetirement, null, null, own.Retirement, null, null, null, null, null,
                CreateStartupPaths(time), time, deployment.RetirementBudget);
            return new LiveRoot(run, server, exit);
        }

        //◆ Scope:
        //◆   Covers:     Worker recovery, dispatch, encoding and qualification over one Record, process ledger and host
        //◆               observation.
        //◆   Excludes:   Live server, browser, capture lifecycle, policy or kick.
        //◆ Invariant:    Workers coordinate under canonical DataRoot. Encoder exclusion uses the separate machine
        //◆               CommonApplicationData namespace. Qualification confines candidate bytes to canonical DataRoot.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use CaptureBox and ReviewReadsBox's narrow factories.
        //◇   Because:    They provide window union, selective frame cleanup and completeness without a live capture or
        //◇               review-read capability.
        public static WorkerRoot CreateWorker(RuntimeDeployment deployment, ExecutionBinding kicked,
            TimeSpan idleBound, TimeProvider time, Guid clockContext, bool usePreciseUtc)
        {
            IHostObservation observation = HostMachineBox.Create(new HostMachineOptions(time, clockContext, usePreciseUtc));
            ExecutionFactsOffer facts = ExecutionFactsBox.Create(time, deployment.Resources.MaximumRowBytes);
            OwnedProcessesOffer own = OwnedProcessesBox.Create(new OwnedProcessesOptions(time,
                deployment.RuntimeExecutable));
            IJpegFramingRules jpeg = EvidenceBytesBox.CreateJpegRules();
            EvidenceBytesOffer bytes = EvidenceBytesBox.Create(new EvidenceBytesOptions(
                deployment.DataRootPath, time), jpeg);
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Supply the execution's DataRoot namespace as attempt scratch.
            //◇   Because:    WorkFiles names the contained same-volume path for verified no-replace publication.
            //◇               Composition creates and reserves nothing.
            EvidenceVideosOffer videos = EvidenceVideosBox.Create(new EvidenceVideosOptions(deployment.DataRoot,
                deployment.DataRootPath, deployment.EncoderExclusionDirectory, time), observation, jpeg);
            WorkerObligationsOffer obligations = ExecutionObligationsBox.CreateWorker(
                WorkerTerms(deployment, time), facts.Courses, facts.Read, facts.Outcome,
                CaptureBox.CreateWindowUnion(), CaptureBox.CreateCleanup(new CaptureOptions(deployment.DataRoot,
                    time)), videos.Processing, videos.Retirement, bytes.Qualification, bytes.Retirement,
                ReviewReadsBox.CreateCompleteness(), own.Read, observation);
            //◆ Invariant:    ProcessExit observes video and qualification retirement under separate fresh attempts.
            //◆               Recovery observes those same owners before unpromised-frame cleanup. These retirement
            //◆               observations are idempotent.
            IProcessExit exit = new ProcessExit(null, null, facts.Control, null, videos.Retirement,
                bytes.Retirement, null, obligations.DispatchRetirement, obligations.Recovery, own.Retirement,
                null, null, null, null, null, CreateStartupPaths(time), time, deployment.RetirementBudget);
            IWorkerCourse course = new WorkerCourse(obligations.Dispatch, kicked, deployment.ReconciliationBudget,
                idleBound, time);
            return new WorkerRoot(course, exit);
        }

        //◆ Scope:
        //◆   Covers:     One recovery kick plus retirement of its launch tail, record course and owned-process ledger.
        //◆   Excludes:   Dispatch, reconciliation, encoder or browser ownership.
        public static RecoveryRoot CreateRecovery(RuntimeDeployment deployment, TimeProvider time, Guid clockContext, bool usePreciseUtc)
        {
            IHostObservation observation = HostMachineBox.Create(new HostMachineOptions(time, clockContext, usePreciseUtc));
            ExecutionFactsOffer facts = ExecutionFactsBox.Create(time, deployment.Resources.MaximumRowBytes);
            OwnedProcessesOffer own = OwnedProcessesBox.Create(new OwnedProcessesOptions(time,
                deployment.RuntimeExecutable));
            LiveObligationsOffer obligations = ExecutionObligationsBox.CreateLive(deployment.WorkerLaunchBudget,
                time, facts.Read, observation, own.Independent);
            IProcessExit exit = new ProcessExit(null, null, facts.Control, null, null, null,
                obligations.KickRetirement, null, null, own.Retirement, null, null, null, null, null,
                CreateStartupPaths(time), time, deployment.RetirementBudget);
            return new RecoveryRoot(obligations.Kick, exit);
        }
        //◆ Scope:
        //◆   Covers:     Review reads and output, with Record probe custody retired by ProcessExit.
        //◆   Excludes:   Record control on the invocation path. ProcessExit receives it for Close.
        public static ReviewRoot CreateReview(RuntimeDeployment deployment, TimeProvider time)
        {
            ExecutionFactsOffer facts = ExecutionFactsBox.Create(time, deployment.Resources.MaximumRowBytes);
            ReviewReadsOffer reads = ReviewReadsBox.Create(deployment.DataRoot, facts.Read,
                deployment.Resources.Review, time);
            IOperatorOutputFile outputFile = new FileSystemOperatorOutput(time);
            IReviewOutput output = new ReviewOutput(deployment.OperatorStageRoot, deployment.Resources.OutputBufferBytes,
                deployment.Resources.MaximumOutputBytes, time, outputFile);
            IProcessExit exit = new ProcessExit(null, null, facts.Control, null, null, null, null, null, null, null,
                reads.Retirements[0], reads.Retirements[1], reads.Retirements[2],
                output, outputFile, CreateStartupPaths(time), time, deployment.RetirementBudget);
            return new ReviewRoot(facts.Read, reads.Locate, reads.Review, reads.Wait, output, outputFile, exit);
        }

        public static ReviewRoot CreateCatalogue(RuntimeDeployment deployment, TimeProvider time)
        {
            ExecutionFactsOffer facts = deployment.DataRoot == null ? null
                : ExecutionFactsBox.Create(time, deployment.Resources.MaximumRowBytes);
            ITestCatalogueRead catalogue;
            ImmutableArray<IReviewRetirement> retirements;
            ReviewReadsBox.CreateCatalogue(deployment.DataRoot, facts == null ? null : facts.Read,
                deployment.Resources.Review, time, out catalogue, out retirements);
            IOperatorOutputFile outputFile = new FileSystemOperatorOutput(time);
            IReviewOutput output = new ReviewOutput(deployment.OperatorStageRoot, deployment.Resources.OutputBufferBytes,
                deployment.Resources.MaximumOutputBytes, time, outputFile);
            IProcessExit exit = new ProcessExit(null, null, facts == null ? null : facts.Control, null, null, null,
                null, null, null, null, facts == null ? null : retirements[0], facts == null ? null : retirements[1],
                facts == null ? null : retirements[2], output, outputFile, CreateStartupPaths(time), time,
                deployment.RetirementBudget, facts == null ? retirements[0] : retirements[3]);
            return new ReviewRoot(facts == null ? null : facts.Read, null, null, null, output, outputFile, exit, catalogue);
        }
    }
}
