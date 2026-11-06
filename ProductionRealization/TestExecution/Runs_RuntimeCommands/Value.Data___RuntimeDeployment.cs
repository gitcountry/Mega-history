//◆ Explicit mode-specific deployment inputs; producing clocks and credentials are not configuration.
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
    internal enum RuntimeMode { Live, SharedWorker, Recovery, Review, FinalWait }
    internal enum ReviewView { Locate, Overview, Rows, Series, Evidence, Failures }
    internal enum OutputFormat { Text, Json }

    internal sealed class RuntimeDeployment
    {
        internal const string DataRootSetting = "MEGA_DATA_ROOT";
        internal const string PublicationRootSetting = "MEGA_PUBLICATION_ROOT";
        //◆ Standard TEMP parents operator-report stages and Live browser profiles; owners delete only their children.
        //◆ Encoder scratch stays on DataRoot's volume for verified no-replace publication, never in TEMP.
        //◆ PublicationRoot remains optional and read-only for read modes.
        internal const string OperatorStageRootSetting = "TEMP";
        //◆ All processes of one canonical DataRoot share this worker-exclusion child; encoder scope is separate.
        //◇ The dot prefix excludes it from execution discovery; per-process TEMP would not coordinate writers.
        internal const string WorkerExclusionFolderName = ".worker-exclusion";
        //◆ PRODUCT665's machine-wide default uses CommonApplicationData, separate from worker locks.
        //◆ Equal configured scopes meet the same lock path across DataRoots, never a per-user TEMP namespace.
        internal const string EncoderExclusionFolderName = "Mega\\encoder-exclusion";
        //◆ Not a deployment input: a worker runs this same program, so the image is this program's own file
        //◆ in its own deployment directory. An operator value could only name a different build.
        internal const string RuntimeImageName = "Mega.TestExecution.Runs_RuntimeCommands.Entry.exe";
        internal const string BrowserExecutableSetting = "MEGA_BROWSER_EXECUTABLE";
        internal const string EvidenceSettingsSetting = "MEGA_EVIDENCE_SETTINGS";
        internal const string ViewportWidthSetting = "MEGA_BROWSER_VIEWPORT_WIDTH";
        internal const string ViewportHeightSetting = "MEGA_BROWSER_VIEWPORT_HEIGHT";
        internal const string MaximumFrameBytesSetting = "MEGA_CHANNEL_MAX_FRAME_BYTES";
        internal const string ExchangeBudgetSetting = "MEGA_EXCHANGE_TIMEOUT_MS";
        internal const string WorkerLaunchBudgetSetting = "MEGA_WORKER_LAUNCH_TIMEOUT_MS";
        internal const string ReconciliationBudgetSetting = "MEGA_RECONCILIATION_TIMEOUT_MS";
        //◆ Queued workers retain their place until Run acquisition, with no queue expiry. The retired
        //◆ MEGA_WORKER_WAITER_TIMEOUT_MS is ignored, never aliased or repurposed (COMMAND-LINE.md).
        internal const string RetirementBudgetSetting = "MEGA_RETIRE_ATTEMPT_TIMEOUT_MS";
        internal const string ReadBudgetSetting = "MEGA_OPERATOR_READ_TIMEOUT_MS";
        internal const string OutputBudgetSetting = "MEGA_REPORT_WRITE_TIMEOUT_MS";
        internal const string MaximumRowBytesSetting = "MEGA_RECORD_MAX_ROW_BYTES";
        internal const string ReviewMaximumConcurrentReadsSetting = "MEGA_REVIEW_MAX_CONCURRENT_READS";
        internal const string ReviewMaximumFoldEntriesSetting = "MEGA_REVIEW_MAX_FOLD_ENTRIES";
        internal const string ReviewPageItemsSetting = "MEGA_REVIEW_PAGE_ITEMS";
        internal const string ReviewPageBytesSetting = "MEGA_REVIEW_PAGE_BYTES";
        internal const string ReviewSourcePageFactsSetting = "MEGA_REVIEW_SOURCE_PAGE_FACTS";
        internal const string ReviewSourcePageBytesSetting = "MEGA_REVIEW_SOURCE_PAGE_BYTES";
        internal const string DispatchWindowItemsSetting = "MEGA_DISPATCH_WINDOW_ITEMS";
        internal const string OutputBufferBytesSetting = "MEGA_REVIEW_OUTPUT_BUFFER_BYTES";
        internal const string MaximumOutputBytesSetting = "MEGA_REVIEW_MAX_OUTPUT_BYTES";
        internal const int InitialReviewMaximumFoldEntries = 65536;
        //◆ PRODUCT idle shutdown: omitted IDLE_MS selects 60s inactivity, never a pending-job expiry.
        internal const int InitialWorkerIdleSeconds = 60;

        public RuntimeDeployment(
            StorageRoot dataRoot,
            //◆ The same admitted canonical text DataRoot carries, as plain text. It is carried rather than read
            //◆ back out because Wiring.Composition may not read StorageRoot.Identity (MEGA012) and an owner
            //◆ that confines reads to a root needs it as a path; it is never a second or different root.
            string dataRootPath,
            string publicationRoot,
            string operatorStageRoot,
            string workerExclusionDirectory,
            string encoderExclusionDirectory,
            string runtimeExecutable,
            string browserExecutable,
            string evidenceSettings,
            int viewportWidth,
            int viewportHeight,
            int maximumFrameBytes,
            TimeSpan exchangeBudget,
            TimeSpan workerLaunchBudget,
            TimeSpan reconciliationBudget,
            TimeSpan retirementBudget,
            TimeSpan readBudget,
            TimeSpan outputBudget,
            RuntimeResourceProfile resources)
        {
            DataRoot = dataRoot;
            DataRootPath = dataRootPath;
            PublicationRoot = publicationRoot;
            OperatorStageRoot = operatorStageRoot;
            WorkerExclusionDirectory = workerExclusionDirectory;
            EncoderExclusionDirectory = encoderExclusionDirectory;
            RuntimeExecutable = runtimeExecutable;
            BrowserExecutable = browserExecutable;
            EvidenceSettings = evidenceSettings;
            ViewportWidth = viewportWidth;
            ViewportHeight = viewportHeight;
            MaximumFrameBytes = maximumFrameBytes;
            ExchangeBudget = exchangeBudget;
            WorkerLaunchBudget = workerLaunchBudget;
            ReconciliationBudget = reconciliationBudget;
            RetirementBudget = retirementBudget;
            ReadBudget = readBudget;
            OutputBudget = outputBudget;
            Resources = resources;
        }
        public StorageRoot DataRoot { get; }
        public string DataRootPath { get; }
        public string PublicationRoot { get; }
        public string OperatorStageRoot { get; }
        public string WorkerExclusionDirectory { get; }
        public string EncoderExclusionDirectory { get; }
        public string RuntimeExecutable { get; }
        public string BrowserExecutable { get; }
        public string EvidenceSettings { get; }
        public int ViewportWidth { get; }
        public int ViewportHeight { get; }
        public int MaximumFrameBytes { get; }
        public TimeSpan ExchangeBudget { get; }
        public TimeSpan WorkerLaunchBudget { get; }
        public TimeSpan ReconciliationBudget { get; }
        public TimeSpan RetirementBudget { get; }
        public TimeSpan ReadBudget { get; }
        public TimeSpan OutputBudget { get; }
        public RuntimeResourceProfile Resources { get; }
    }
}
