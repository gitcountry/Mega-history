// ◆ Mode-specific primitive deployment values; producing clocks, credentials and launch identities are not settings.
using System;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal enum RuntimeMode { Live, SharedWorker, Recovery, Review, FinalWait }
    internal enum ProcessExitKind { Live, SharedWorker, Recovery, OperatorOutput }
    internal enum WorkerLingerOrigin { KickedFrozenPolicy, OperationalDefault }

    // [Constraint] A field the selected mode does not read is null, 0 or TimeSpan.Zero: not configured, never a value
    //   to act on. Review reads OutputBudget and RetirementBudget only when present; its evidence view refuses
    //   while either is TimeSpan.Zero.
    internal sealed class RuntimeDeployment
    {
        internal const string DataRootSetting = "MEGA_DATA_ROOT";
        internal const string PublicationRootSetting = "MEGA_PUBLICATION_ROOT";
        // [Constraint] The longest PublicationRoot, in characters, whose worst-case sealed-source staging path stays
        //   within a Windows file path: 259 less the 213 characters the publication store adds at the 96-character id
        //   limit. Its derivation is the store's layout Constraint; this unit cannot reference that unit, so this is
        //   the one entry-side copy and StartupPaths refuses a longer root.
        internal const int PublicationRootBudget = 46;
        internal const string RuntimeExecutableSetting = "MEGA_RUNTIME_EXECUTABLE";
        internal const string BrowserExecutableSetting = "MEGA_BROWSER_EXECUTABLE";
        internal const string ViewportWidthSetting = "MEGA_BROWSER_VIEWPORT_WIDTH";
        internal const string ViewportHeightSetting = "MEGA_BROWSER_VIEWPORT_HEIGHT";
        internal const string EvidenceSettingsSetting = "MEGA_EVIDENCE_SETTINGS";
        internal const string MaxFrameBytesSetting = "MEGA_CHANNEL_MAX_FRAME_BYTES";
        internal const string ExchangeBudgetSetting = "MEGA_EXCHANGE_TIMEOUT_MS";
        internal const string WorkerLaunchBudgetSetting = "MEGA_WORKER_LAUNCH_TIMEOUT_MS";
        internal const string ReconciliationBudgetSetting = "MEGA_RECONCILIATION_TIMEOUT_MS";
        internal const string WorkerWaiterBudgetSetting = "MEGA_WORKER_WAITER_TIMEOUT_MS";
        internal const string RetirementBudgetSetting = "MEGA_RETIRE_ATTEMPT_TIMEOUT_MS";
        internal const string ReadBudgetSetting = "MEGA_OPERATOR_READ_TIMEOUT_MS";
        internal const string OutputBudgetSetting = "MEGA_REPORT_WRITE_TIMEOUT_MS";

        internal RuntimeDeployment(string dataRoot, string publicationRoot, string runtimeExecutable,
            string browserExecutable, int viewportWidth, int viewportHeight, string evidenceSettings,
            int maxFrameBytes, TimeSpan exchangeBudget, TimeSpan workerLaunchBudget,
            TimeSpan reconciliationBudget, TimeSpan workerWaiterBudget, TimeSpan retirementBudget,
            TimeSpan readBudget, TimeSpan outputBudget)
        {
            DataRoot = dataRoot;
            PublicationRoot = publicationRoot;
            RuntimeExecutable = runtimeExecutable;
            BrowserExecutable = browserExecutable;
            ViewportWidth = viewportWidth;
            ViewportHeight = viewportHeight;
            EvidenceSettings = evidenceSettings;
            MaxFrameBytes = maxFrameBytes;
            ExchangeBudget = exchangeBudget;
            WorkerLaunchBudget = workerLaunchBudget;
            ReconciliationBudget = reconciliationBudget;
            WorkerWaiterBudget = workerWaiterBudget;
            RetirementBudget = retirementBudget;
            ReadBudget = readBudget;
            OutputBudget = outputBudget;
        }

        internal string DataRoot { get; }
        internal string PublicationRoot { get; }
        internal string RuntimeExecutable { get; }
        internal string BrowserExecutable { get; }
        internal int ViewportWidth { get; }
        internal int ViewportHeight { get; }
        internal string EvidenceSettings { get; }
        internal int MaxFrameBytes { get; }
        internal TimeSpan ExchangeBudget { get; }
        internal TimeSpan WorkerLaunchBudget { get; }
        internal TimeSpan ReconciliationBudget { get; }
        internal TimeSpan WorkerWaiterBudget { get; }
        internal TimeSpan RetirementBudget { get; }
        internal TimeSpan ReadBudget { get; }
        internal TimeSpan OutputBudget { get; }
    }

    internal sealed class WorkerLingerSelection
    {
        internal const long OperationalDefaultMilliseconds = 60000;
        internal WorkerLingerSelection(TimeSpan bound, WorkerLingerOrigin origin, string reason)
        { Bound = bound; Origin = origin; Reason = reason; }
        internal TimeSpan Bound { get; }
        internal WorkerLingerOrigin Origin { get; }
        internal string Reason { get; }
    }
}
