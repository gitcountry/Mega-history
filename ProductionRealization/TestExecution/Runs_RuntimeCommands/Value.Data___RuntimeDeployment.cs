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
        //◆ The standard process TEMP, not a Mega setting: the operator report stage for the read modes and the
        //◆ browser profile parent for Live, required by all of them. Each owner mints its own child; no owner
        //◆ owns or deletes this parent. The encoder's attempt scratch is deliberately NOT taken from here: it
        //◆ must share the execution's own DataRoot volume so a verified attempt publishes by an ordinary
        //◆ same-volume no-replace move, which is what WorkFiles already requires of it. Operator report
        //◆ staging and encoder scratch are different purposes (ROOT-MEDIA-SPINE-RULING34, correcting the TEMP
        //◆ convention of ROOT-PRODUCING-ROOTS-RULING31). PublicationRoot stays optional for the read modes and
        //◆ is never written under.
        internal const string OperatorStageRootSetting = "TEMP";
        //◆ Worker exclusions must meet at the same path for every process of one DataRoot, so they derive from
        //◆ the canonical DataRoot rather than a per-process TEMP: this one fixed child, dot-prefixed so it is
        //◆ not one of the discoverable execution folders beside it. The encoder's own machine-wide exclusion
        //◆ namespace stays distinct and is not derived here (RULING31).
        internal const string WorkerExclusionFolderName = ".worker-exclusion";
        //◆ The encoder's exclusion keeps PRODUCT665's machine-wide default scope, so it derives from the
        //◆ standard machine CommonApplicationData and never from a DataRoot or user TEMP subscope: equal
        //◆ configured scope names must meet the same actual lock path across every DataRoot on one machine.
        //◆ Distinct from WorkerExclusionFolderName by construction (RULING31).
        internal const string EncoderExclusionFolderName = "Mega\\encoder-exclusion";
        internal const string RuntimeExecutableSetting = "MEGA_RUNTIME_EXECUTABLE";
        internal const string BrowserExecutableSetting = "MEGA_BROWSER_EXECUTABLE";
        internal const string EvidenceSettingsSetting = "MEGA_EVIDENCE_SETTINGS";
        internal const string ViewportWidthSetting = "MEGA_BROWSER_VIEWPORT_WIDTH";
        internal const string ViewportHeightSetting = "MEGA_BROWSER_VIEWPORT_HEIGHT";
        internal const string MaximumFrameBytesSetting = "MEGA_CHANNEL_MAX_FRAME_BYTES";
        internal const string ExchangeBudgetSetting = "MEGA_EXCHANGE_TIMEOUT_MS";
        internal const string WorkerLaunchBudgetSetting = "MEGA_WORKER_LAUNCH_TIMEOUT_MS";
        internal const string ReconciliationBudgetSetting = "MEGA_RECONCILIATION_TIMEOUT_MS";
        //◆ MEGA_WORKER_WAITER_TIMEOUT_MS is retired and named in no constant here on purpose. It had no reader,
        //◆ and the queued-successor lifetime it was read as would have stranded work accepted after the Run
        //◆ holder's last sweep. A queued worker now keeps its one place until it actually takes Run, so no
        //◆ duration belongs to that role. The name is simply not read: if an external environment still sets
        //◆ it, it is ignored, and nothing is repurposed, aliased or translated (COMMAND-LINE.md).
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
        //◆ The product's own operational idle default in seconds (PRODUCT.md Background video admission, "Idle
        //◆ shutdown": the background worker exits after 60 seconds of inactivity by default). It is selected
        //◆ only when the shared-worker command line omits IDLE_MS, which COMMAND-LINE.md defines as the frozen
        //◆ kick value; it is not a setting, not a knob and not a pending-job expiry.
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
