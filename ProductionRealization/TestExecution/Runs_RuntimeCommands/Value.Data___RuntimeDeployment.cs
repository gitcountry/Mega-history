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

        internal const string ExecutionMaxScansSetting = "MEGA_ER_MAX_SCANS";
        internal const string ExecutionRetainedBytesPerScanSetting = "MEGA_ER_RETAINED_BYTES_PER_SCAN";
        internal const string ExecutionRetainedBytesTotalSetting = "MEGA_ER_RETAINED_BYTES_TOTAL";
        internal const string ExecutionEncodedRevisionBytesSetting = "MEGA_ER_ENCODED_REVISION_BYTES";
        internal const string ExecutionDecodedRevisionBytesSetting = "MEGA_ER_DECODED_REVISION_BYTES";
        internal const string ExecutionScanLifetimeSetting = "MEGA_ER_SCAN_LIFETIME_MS";
        internal const string ExecutionPageItemsSetting = "MEGA_ER_PAGE_ITEMS";
        internal const string ExecutionPageBytesSetting = "MEGA_ER_PAGE_BYTES";
        internal const string ExecutionWorkBytesSetting = "MEGA_ER_WORK_BYTES";
        internal const string ExecutionWorkRevisionsSetting = "MEGA_ER_WORK_REVISIONS";
        internal const string InventoryMaxReadsSetting = "MEGA_EI_MAX_READS";
        internal const string InventoryStateBytesPerReadSetting = "MEGA_EI_STATE_BYTES_PER_READ";
        internal const string InventoryStateBytesTotalSetting = "MEGA_EI_STATE_BYTES_TOTAL";
        internal const string InventoryDecodedRowBytesSetting = "MEGA_EI_DECODED_ROW_BYTES";
        internal const string InventoryReadLifetimeSetting = "MEGA_EI_READ_LIFETIME_MS";
        internal const string InventoryPageItemsSetting = "MEGA_EI_PAGE_ITEMS";
        internal const string InventoryPageBytesSetting = "MEGA_EI_PAGE_BYTES";
        internal const string InventoryWorkBytesSetting = "MEGA_EI_WORK_BYTES";
        internal const string PublicationMaxReadsSetting = "MEGA_SRB_MAX_READS";
        internal const string PublicationStateBytesPerReadSetting = "MEGA_SRB_STATE_BYTES_PER_READ";
        internal const string PublicationStateBytesTotalSetting = "MEGA_SRB_STATE_BYTES_TOTAL";
        internal const string PublicationDecodedRowBytesSetting = "MEGA_SRB_DECODED_ROW_BYTES";
        internal const string PublicationReadLifetimeSetting = "MEGA_SRB_READ_LIFETIME_MS";
        internal const string PublicationWorkBytesSetting = "MEGA_SRB_WORK_BYTES";
        internal const string EncoderChargedBytesTotalSetting = "MEGA_ENCODER_CHARGED_BYTES_TOTAL";
        internal const string EncoderNativeReserveBytesSetting = "MEGA_ENCODER_NATIVE_RESERVE_BYTES";
        internal const string CommandCapacitySetting = "MEGA_ER_COMPACT_COMMAND_CAPACITY";
        internal const string MaxUnsettledBindingsSetting = "MEGA_ER_MAX_UNSETTLED_BINDINGS";
        internal const string MaxUnsettledBytesSetting = "MEGA_ER_MAX_UNSETTLED_BYTES";
        internal const string ReadScratchBytesSetting = "MEGA_ER_READ_SCRATCH_BYTES";
        internal const string WriterScratchBytesSetting = "MEGA_ER_WRITER_SCRATCH_BYTES";
        internal const string CatalogWindowItemsSetting = "MEGA_ER_CATALOG_WINDOW_ITEMS";
        internal const string MaxActivePublicationsSetting = "MEGA_SRB_MAX_ACTIVE_PUBLICATIONS";
        internal const string MaxPublicationResidentBytesSetting = "MEGA_SRB_PUBLICATION_RESIDENT_BYTES";
        internal const string MaxTotalPublicationResidentBytesSetting = "MEGA_SRB_TOTAL_PUBLICATION_RESIDENT_BYTES";
        internal const string MaxTimelineRunRowsSetting = "MEGA_SRB_MAX_TIMELINE_RUN_ROWS";
        internal const string DispatchWindowItemsSetting = "MEGA_DISPATCH_WINDOW_ITEMS";
        internal const string ActiveBindingCapacitySetting = "MEGA_DISPATCH_ACTIVE_BINDING_CAPACITY";
        internal const string ReviewMaxPageItemsSetting = "MEGA_REVIEW_PAGE_ITEMS";
        internal const string ReviewMaxPagePayloadBytesSetting = "MEGA_REVIEW_PAGE_BYTES";
        internal const string ReviewSourceQuantumBytesSetting = "MEGA_REVIEW_SOURCE_QUANTUM_BYTES";
        internal const string ReviewSourceQuantumRevisionsSetting = "MEGA_REVIEW_SOURCE_QUANTUM_REVISIONS";
        internal const string ReviewMaxConcurrentPerUnitSetting = "MEGA_REVIEW_MAX_CONCURRENT_PER_UNIT";
        internal const string ReviewReadinessBytesSetting = "MEGA_REVIEW_READINESS_BYTES";
        internal const string ReviewLocateBytesSetting = "MEGA_REVIEW_LOCATE_BYTES";
        internal const string ReviewSliceBytesSetting = "MEGA_REVIEW_SLICE_BYTES";
        internal const string ReviewFinalWaitBytesSetting = "MEGA_REVIEW_FINAL_WAIT_BYTES";
        internal const string OutputSegmentCharactersSetting = "MEGA_REVIEW_OUTPUT_SEGMENT_CHARACTERS";
        internal const string OutputCopyBufferBytesSetting = "MEGA_REVIEW_OUTPUT_COPY_BUFFER_BYTES";
        internal const string OutputTransientBytesSetting = "MEGA_REVIEW_OUTPUT_TRANSIENT_BYTES";

        internal RuntimeDeployment(string dataRoot, string publicationRoot, string runtimeExecutable,
            string browserExecutable, int viewportWidth, int viewportHeight, string evidenceSettings,
            int maxFrameBytes, TimeSpan exchangeBudget, TimeSpan workerLaunchBudget,
            TimeSpan reconciliationBudget, TimeSpan workerWaiterBudget, TimeSpan retirementBudget,
            TimeSpan readBudget, TimeSpan outputBudget, RuntimeResourceProfile resources)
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
            Resources = resources;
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
        internal RuntimeResourceProfile Resources { get; }
    }

    internal sealed class WorkerLingerSelection
    {
        internal const long OperationalDefaultMilliseconds = 60000;
        internal WorkerLingerSelection(TimeSpan bound, WorkerLingerOrigin origin, string reason, int unconfirmedReleases)
        { Bound = bound; Origin = origin; Reason = reason; UnconfirmedReleases = unconfirmedReleases; }
        internal TimeSpan Bound { get; }
        internal WorkerLingerOrigin Origin { get; }
        internal string Reason { get; }
        internal int UnconfirmedReleases { get; }
    }
}
