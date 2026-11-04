//◆ Construct exactly the capabilities and retirement owners each process mode can reach.
//◆ Best-known arts: composition root; least authority; explicit resource ownership.
//◇ Minimal sufficiency: read roots receive no writer, encoder, qualification or process-control capability.
using System;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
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
        //◆ The dispatcher is reached only through this course, which is the paced caller it requires; no other
        //◆  owner of this root may ask it for a pass, so one worker process makes exactly one sequence of them.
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
            IProcessExit exit)
        {
            Record = record;
            Locate = locate;
            Read = read;
            Wait = wait;
            Output = output;
            OutputFile = outputFile;
            Exit = exit;
        }
        public IRecordRead Record { get; }
        public ILocateExecutions Locate { get; }
        public IReviewRead Read { get; }
        public IFinalWait Wait { get; }
        public IReviewOutput Output { get; }
        public IOperatorOutputFile OutputFile { get; }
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
        //◆ One producing clock context, one Record offer, one owned-process ledger and one host observation per
        //◆  root: every owner below receives those same instances, so no second clock domain, process ledger or
        //◆  record course can exist in this process.
        //◆ A kick-only root's terms: ExecutionObligationsBox.CreateLive reads exactly LaunchBudget and Time, so
        //◆  the other fields carry this root's own truthful values where it has one and no duration at all for
        //◆  the idle bound, which belongs to the shared worker's dispatch loop and has no meaning here. It is
        //◆  deliberately not borrowed from another budget, which would claim an idle policy this root lacks.
        private static WorkerOptions KickTerms(RuntimeDeployment deployment, TimeProvider time)
        {
            return new WorkerOptions(deployment.DataRoot, deployment.WorkerExclusionDirectory,
                deployment.WorkerLaunchBudget, deployment.Resources.DispatchWindowItems, TimeSpan.Zero,
                deployment.PublicationRoot, time);
        }

        //◆ The shared worker's own terms. Two fields carry no duration on purpose, each because this course
        //◆  configures none: LaunchBudget belongs to the kick, which CreateWorker never constructs and
        //◆  SharedWorker never configures; and IdleBound is this process's own frozen kick value, passed in from
        //◆  the command line rather than taken from a setting (COMMAND-LINE.md IDLE_MS). Neither is borrowed from
        //◆  another budget, which would claim a policy this root does not have.
        //◇ IdleBound reaches no owner below either: Dispatches_OwedWork.UnitFactory.CreateDispatch states that
        //◇ the dispatcher never waits, so the idle timing is the runtime caller's. It is carried truthfully
        //◇ because it is this root's real bound, and RunWorker is the one owner that acts on it.
        private static WorkerOptions WorkerTerms(RuntimeDeployment deployment, TimeSpan idleBound, TimeProvider time)
        {
            return new WorkerOptions(deployment.DataRoot, deployment.WorkerExclusionDirectory, TimeSpan.Zero,
                deployment.Resources.DispatchWindowItems, idleBound, deployment.PublicationRoot, time);
        }

        //◆ The live host: a run control over the one record course, the browser and capture it drives, and the
        //◆  authenticated server the runner speaks to. The server receives the run control because it retires
        //◆  that control itself once its own admission closes; ProcessExit therefore observes the server first.
        //◆ The browser's profile parent is the admitted standard TEMP: the provider mints its own per-session
        //◆  child under it and this root never owns or deletes that parent (RULING31).
        //◇ The endpoint is this launch's own bootstrap argument, not deployment configuration, so it is passed
        //◇ in rather than read from a setting: no CLI value may override a configured path, and no configured
        //◇ value may stand in for the runner's actual endpoint.
        public static LiveRoot CreateLive(RuntimeDeployment deployment, string endpoint, TimeProvider time,
            Guid clockContext)
        {
            IHostObservation observation = HostMachineBox.Create(new HostMachineOptions(time, clockContext));
            ExecutionFactsOffer facts = ExecutionFactsBox.Create(time, deployment.Resources.MaximumRowBytes);
            OwnedProcessesOffer own = OwnedProcessesBox.Create(new OwnedProcessesOptions(time,
                deployment.RuntimeExecutable));
            IPolicyResolutionRead policy = EvidenceSettingsBox.Create(new EvidenceSettingsOptions(
                deployment.EvidenceSettings, time));
            BrowserSessionsOffer browser = BrowserSessionsBox.Create(new BrowserSessionsOptions(
                new BrowserLaunchTerms(deployment.BrowserExecutable, deployment.OperatorStageRoot,
                    deployment.ViewportWidth, deployment.ViewportHeight), time), own.Control, observation,
                facts.Commands);
            CaptureOffer capture = CaptureBox.Create(new CaptureOptions(deployment.DataRoot, time), facts.Capture,
                browser.Frames, observation, own.Read, EvidenceBytesBox.CreateJpegRules());
            LiveObligationsOffer obligations = ExecutionObligationsBox.CreateLive(KickTerms(deployment, time),
                facts.Read, observation, own.Independent);
            //◆ The lifecycle's Evidence append port is facts.Capture: the very same IRecordCapture this root
            //◆  already gave CaptureBox, from this one Record offer. Taking it from anywhere else would make a
            //◆  second, undeclared writer to the same record course (Lifecycle09's declared reason for the
            //◆  parameter), and constructing a second Record offer would make a second course outright.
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

        //◆ The background worker: the later-writer recovery and the bounded dispatcher over one Record offer,
        //◆  one owned-process ledger and one host observation, plus the encoder and qualifier that recovery
        //◆  needs to finish accepted media. No server, browser, capture lifecycle, policy or kick is
        //◆  constructed, so nothing here can start, resume or observe a live execution.
        //◆ Three native namespaces stay distinct by construction (RULING31): the dispatcher's worker exclusion
        //◆  under the canonical DataRoot, so every process of one DataRoot meets the same place; the encoder's
        //◆  under the standard machine CommonApplicationData, so one configured scope is one machine-wide lock;
        //◆  and the encoder's scratch under this process's own TEMP, which it mints a child of and no owner
        //◆  here owns or deletes. None is created or repaired by this wiring.
        //◆ The pure window union and the later writer's selective frame cleanup come from CaptureBox's own
        //◆  narrow factories, which construct no sink, pool, series or capture lifecycle, so this root receives
        //◆  them without acquiring any capture capability. The evidence assessment likewise comes from
        //◆  ReviewReadsBox.CreateCompleteness, which constructs no review read or pause owner.
        //◇ The candidate-byte root is the canonical DataRoot: every frame a qualification reads is a file
        //◇ beneath it, and that lexical containment is the qualifier's own refusal of anything else.
        public static WorkerRoot CreateWorker(RuntimeDeployment deployment, ExecutionBinding kicked,
            TimeSpan idleBound, TimeProvider time, Guid clockContext)
        {
            IHostObservation observation = HostMachineBox.Create(new HostMachineOptions(time, clockContext));
            ExecutionFactsOffer facts = ExecutionFactsBox.Create(time, deployment.Resources.MaximumRowBytes);
            OwnedProcessesOffer own = OwnedProcessesBox.Create(new OwnedProcessesOptions(time,
                deployment.RuntimeExecutable));
            IJpegFramingRules jpeg = EvidenceBytesBox.CreateJpegRules();
            EvidenceBytesOffer bytes = EvidenceBytesBox.Create(new EvidenceBytesOptions(
                deployment.DataRootPath, time), jpeg);
            //◆ Encoder attempt scratch is the execution's own DataRoot namespace, which is what lets WorkFiles
            //◆  publish a verified attempt by its contained same-volume no-replace move. WorkFiles names the
            //◆  attempt path; this composition supplies only the root, and creates and reserves nothing.
            EvidenceVideosOffer videos = EvidenceVideosBox.Create(new EvidenceVideosOptions(deployment.DataRoot,
                deployment.DataRootPath, deployment.EncoderExclusionDirectory, time), observation, jpeg);
            WorkerObligationsOffer obligations = ExecutionObligationsBox.CreateWorker(
                WorkerTerms(deployment, idleBound, time), facts.Courses, facts.Read, facts.Outcome,
                CaptureBox.CreateWindowUnion(), CaptureBox.CreateCleanup(new CaptureOptions(deployment.DataRoot,
                    time)), videos.Processing, videos.Retirement, bytes.Qualification, bytes.Retirement,
                ReviewReadsBox.CreateCompleteness(), own.Control, own.Read, observation);
            //◆ The global video and qualification retirements are handed to the process exit as its own owners,
            //◆  each observed under its own fresh attempt so a slow one cannot spend the other's bound. They are
            //◆  not this root's only observer: Recovery's own retirement observes the same two before its
            //◆  unpromised-frame cleanup, which is its ordering to own. A native owner ends once and these
            //◆  observations are idempotent, so repeating one is a reading, never a second shutdown.
            IProcessExit exit = new ProcessExit(null, null, facts.Control, null, videos.Retirement,
                bytes.Retirement, null, obligations.DispatchRetirement, obligations.Recovery, own.Retirement,
                null, null, null, null, null, CreateStartupPaths(time), time, deployment.RetirementBudget);
            //◆ One bounded pass is given the configured reconciliation budget, and the inactivity clock is this
            //◆  launch's own frozen idle bound. No duration is configured for holding the queued place: a
            //◆  successor keeps it until it actually takes Run.
            IWorkerCourse course = new WorkerCourse(obligations.Dispatch, kicked, deployment.ReconciliationBudget,
                idleBound, time);
            return new WorkerRoot(course, exit);
        }

        //◆ Recovery reaches exactly one kick and nothing else: no dispatch, reconciliation, encoder or browser
        //◆  owner is constructed, so an admitted kick never becomes an in-process encode. It still joins the
        //◆  record course and owned-process ledger it constructed, plus the kick's own launch tail.
        public static RecoveryRoot CreateRecovery(RuntimeDeployment deployment, TimeProvider time, Guid clockContext)
        {
            IHostObservation observation = HostMachineBox.Create(new HostMachineOptions(time, clockContext));
            ExecutionFactsOffer facts = ExecutionFactsBox.Create(time, deployment.Resources.MaximumRowBytes);
            OwnedProcessesOffer own = OwnedProcessesBox.Create(new OwnedProcessesOptions(time,
                deployment.RuntimeExecutable));
            LiveObligationsOffer obligations = ExecutionObligationsBox.CreateLive(KickTerms(deployment, time),
                facts.Read, observation, own.Independent);
            IProcessExit exit = new ProcessExit(null, null, facts.Control, null, null, null,
                obligations.KickRetirement, null, null, own.Retirement, null, null, null, null, null,
                CreateStartupPaths(time), time, deployment.RetirementBudget);
            return new RecoveryRoot(obligations.Kick, exit);
        }
        //◆ Read-only root: no writer, encoder, qualification, kick, recovery or owned-process capability is
        //◆  constructed; the three ReviewReads unit retirements are the capability list ProcessExit joins.
        public static ReviewRoot CreateReview(RuntimeDeployment deployment, TimeProvider time)
        {
            ExecutionFactsOffer facts = ExecutionFactsBox.Create(time, deployment.Resources.MaximumRowBytes);
            ReviewReadsOffer reads = ReviewReadsBox.Create(deployment.DataRoot, facts.Read,
                deployment.Resources.Review, time);
            IOperatorOutputFile outputFile = new FileSystemOperatorOutput(time);
            IReviewOutput output = new ReviewOutput(deployment.OperatorStageRoot, deployment.Resources.OutputBufferBytes,
                deployment.Resources.MaximumOutputBytes, time, outputFile);
            IProcessExit exit = new ProcessExit(null, null, null, null, null, null, null, null, null, null,
                reads.Retirements[0], reads.Retirements[1], reads.Retirements[2],
                output, outputFile, CreateStartupPaths(time), time, deployment.RetirementBudget);
            return new ReviewRoot(facts.Read, reads.Locate, reads.Review, reads.Wait, output, outputFile, exit);
        }
    }
}
