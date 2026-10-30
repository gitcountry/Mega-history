// ◆ One selected root's closed resource inputs, resolved explicitly before root construction; no capabilities or
//   defaults.
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    // [Constraint] Construction stores values only. Required inputs are read once from the environment by Entry;
    //   the selected root forwards these exact admission/budget/profile objects. Encoder/dispatch inputs are absent
    //   in read modes; review inputs are absent outside Review/FinalWait; output buffers are Review-only.
    //   ReviewReadsBoxOptions is Composition-kind and is constructed there, never retained in this closed Data.
    //   These are explicit capacities, not qualified shipping values or an aggregate process/physical-memory cap.
    internal sealed class RuntimeResourceProfile
    {
        internal RuntimeResourceProfile(
            ExecutionReadAdmissionLimits execution,
            ExecutionReadPageBudget executionPages,
            ExecutionReadWorkBudget executionWork,
            SourceReadAdmissionLimits inventory,
            SourceReadPageBudget inventoryPages,
            SourceReadWorkBudget inventoryWork,
            PublicationReadAdmissionLimits publication,
            PublicationReadWorkBudget publicationWork,
            EncoderMemoryProfile encoder,
            long historyTransferBytes,
            long inventoryTransferBytes,
            long publicationTransferBytes,
            int commandCapacity,
            int maxUnsettledBindings,
            long maxUnsettledBytes,
            long readScratchBytes,
            long writerScratchBytes,
            int catalogWindowItems,
            int maxActivePublications,
            long maxPublicationResidentBytes,
            long maxTotalPublicationResidentBytes,
            int maxTimelineRunRows,
            int dispatchWindowItems,
            int activeBindingCapacity,
            int reviewMaxPageItems,
            long reviewMaxPagePayloadBytes,
            long reviewSourceQuantumBytes,
            int reviewSourceQuantumRevisions,
            int reviewMaxConcurrentPerUnit,
            long reviewReadinessBytes,
            long reviewLocateBytes,
            long reviewSliceBytes,
            long reviewFinalWaitBytes,
            int outputSegmentCharacters,
            int outputCopyBufferBytes,
            long outputTransientBytes)
        {
            Execution = execution;
            ExecutionPages = executionPages;
            ExecutionWork = executionWork;
            Inventory = inventory;
            InventoryPages = inventoryPages;
            InventoryWork = inventoryWork;
            Publication = publication;
            PublicationWork = publicationWork;
            Encoder = encoder;
            HistoryTransferBytes = historyTransferBytes;
            InventoryTransferBytes = inventoryTransferBytes;
            PublicationTransferBytes = publicationTransferBytes;
            CommandCapacity = commandCapacity;
            MaxUnsettledBindings = maxUnsettledBindings;
            MaxUnsettledBytes = maxUnsettledBytes;
            ReadScratchBytes = readScratchBytes;
            WriterScratchBytes = writerScratchBytes;
            CatalogWindowItems = catalogWindowItems;
            MaxActivePublications = maxActivePublications;
            MaxPublicationResidentBytes = maxPublicationResidentBytes;
            MaxTotalPublicationResidentBytes = maxTotalPublicationResidentBytes;
            MaxTimelineRunRows = maxTimelineRunRows;
            DispatchWindowItems = dispatchWindowItems;
            ActiveBindingCapacity = activeBindingCapacity;
            ReviewMaxPageItems = reviewMaxPageItems;
            ReviewMaxPagePayloadBytes = reviewMaxPagePayloadBytes;
            ReviewSourceQuantumBytes = reviewSourceQuantumBytes;
            ReviewSourceQuantumRevisions = reviewSourceQuantumRevisions;
            ReviewMaxConcurrentPerUnit = reviewMaxConcurrentPerUnit;
            ReviewReadinessBytes = reviewReadinessBytes;
            ReviewLocateBytes = reviewLocateBytes;
            ReviewSliceBytes = reviewSliceBytes;
            ReviewFinalWaitBytes = reviewFinalWaitBytes;
            OutputSegmentCharacters = outputSegmentCharacters;
            OutputCopyBufferBytes = outputCopyBufferBytes;
            OutputTransientBytes = outputTransientBytes;
        }
        internal ExecutionReadAdmissionLimits Execution { get; }
        internal ExecutionReadPageBudget ExecutionPages { get; }
        internal ExecutionReadWorkBudget ExecutionWork { get; }
        internal SourceReadAdmissionLimits Inventory { get; }
        internal SourceReadPageBudget InventoryPages { get; }
        internal SourceReadWorkBudget InventoryWork { get; }
        internal PublicationReadAdmissionLimits Publication { get; }
        internal PublicationReadWorkBudget PublicationWork { get; }
        internal EncoderMemoryProfile Encoder { get; }
        // [Constraint] Derived once in Entry from the actual constructed reader limits; no independent settings.
        //   Wiring reads these primitives rather than invoking cross-assembly Value getters in Composition.
        internal long HistoryTransferBytes { get; }
        internal long InventoryTransferBytes { get; }
        internal long PublicationTransferBytes { get; }
        internal int CommandCapacity { get; }
        internal int MaxUnsettledBindings { get; }
        internal long MaxUnsettledBytes { get; }
        internal long ReadScratchBytes { get; }
        internal long WriterScratchBytes { get; }
        internal int CatalogWindowItems { get; }
        internal int MaxActivePublications { get; }
        internal long MaxPublicationResidentBytes { get; }
        internal long MaxTotalPublicationResidentBytes { get; }
        internal int MaxTimelineRunRows { get; }
        internal int DispatchWindowItems { get; }
        internal int ActiveBindingCapacity { get; }
        internal int ReviewMaxPageItems { get; }
        internal long ReviewMaxPagePayloadBytes { get; }
        internal long ReviewSourceQuantumBytes { get; }
        internal int ReviewSourceQuantumRevisions { get; }
        internal int ReviewMaxConcurrentPerUnit { get; }
        internal long ReviewReadinessBytes { get; }
        internal long ReviewLocateBytes { get; }
        internal long ReviewSliceBytes { get; }
        internal long ReviewFinalWaitBytes { get; }
        internal int OutputSegmentCharacters { get; }
        internal int OutputCopyBufferBytes { get; }
        internal long OutputTransientBytes { get; }
    }
}
