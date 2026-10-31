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
        internal const string RuntimeExecutableSetting = "MEGA_RUNTIME_EXECUTABLE";
        internal const string BrowserExecutableSetting = "MEGA_BROWSER_EXECUTABLE";
        internal const string EvidenceSettingsSetting = "MEGA_EVIDENCE_SETTINGS";
        internal const string ViewportWidthSetting = "MEGA_BROWSER_VIEWPORT_WIDTH";
        internal const string ViewportHeightSetting = "MEGA_BROWSER_VIEWPORT_HEIGHT";
        internal const string MaximumFrameBytesSetting = "MEGA_CHANNEL_MAX_FRAME_BYTES";
        internal const string ExchangeBudgetSetting = "MEGA_EXCHANGE_TIMEOUT_MS";
        internal const string WorkerLaunchBudgetSetting = "MEGA_WORKER_LAUNCH_TIMEOUT_MS";
        internal const string ReconciliationBudgetSetting = "MEGA_RECONCILIATION_TIMEOUT_MS";
        internal const string WorkerWaiterBudgetSetting = "MEGA_WORKER_WAITER_TIMEOUT_MS";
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

        public RuntimeDeployment(
            StorageRoot dataRoot,
            string publicationRoot,
            string runtimeExecutable,
            string browserExecutable,
            string evidenceSettings,
            int viewportWidth,
            int viewportHeight,
            int maximumFrameBytes,
            TimeSpan exchangeBudget,
            TimeSpan workerLaunchBudget,
            TimeSpan reconciliationBudget,
            TimeSpan workerWaiterBudget,
            TimeSpan retirementBudget,
            TimeSpan readBudget,
            TimeSpan outputBudget,
            RuntimeResourceProfile resources)
        {
            DataRoot = dataRoot;
            PublicationRoot = publicationRoot;
            RuntimeExecutable = runtimeExecutable;
            BrowserExecutable = browserExecutable;
            EvidenceSettings = evidenceSettings;
            ViewportWidth = viewportWidth;
            ViewportHeight = viewportHeight;
            MaximumFrameBytes = maximumFrameBytes;
            ExchangeBudget = exchangeBudget;
            WorkerLaunchBudget = workerLaunchBudget;
            ReconciliationBudget = reconciliationBudget;
            WorkerWaiterBudget = workerWaiterBudget;
            RetirementBudget = retirementBudget;
            ReadBudget = readBudget;
            OutputBudget = outputBudget;
            Resources = resources;
        }
        public StorageRoot DataRoot { get; }
        public string PublicationRoot { get; }
        public string RuntimeExecutable { get; }
        public string BrowserExecutable { get; }
        public string EvidenceSettings { get; }
        public int ViewportWidth { get; }
        public int ViewportHeight { get; }
        public int MaximumFrameBytes { get; }
        public TimeSpan ExchangeBudget { get; }
        public TimeSpan WorkerLaunchBudget { get; }
        public TimeSpan ReconciliationBudget { get; }
        public TimeSpan WorkerWaiterBudget { get; }
        public TimeSpan RetirementBudget { get; }
        public TimeSpan ReadBudget { get; }
        public TimeSpan OutputBudget { get; }
        public RuntimeResourceProfile Resources { get; }
    }
}
