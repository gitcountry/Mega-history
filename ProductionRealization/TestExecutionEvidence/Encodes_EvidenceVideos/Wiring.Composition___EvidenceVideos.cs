// ◆ Box Encodes_EvidenceVideos. Owns encoding an accepted job's frames into an evidence video: admission and exclusion,
//   bounded native slices, decode-back binding and its own scratch. Hides Media Foundation. Changes for codec, platform
//   or admission thresholds. Does not accept, record or retain the output. Construction is inert.
using System;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos
{
    public sealed class EvidenceVideosOptions
    {
        public EvidenceVideosOptions(string scratchRoot, string exclusionDirectory, TimeProvider time, ExecutionReadPageBudget readPageBudget, ExecutionReadWorkBudget readWorkBudget, SourceReadPageBudget inventoryPageBudget, SourceReadWorkBudget inventoryWorkBudget, ExecutionReadAdmissionLimits historyReadLimits, SourceReadAdmissionLimits inventoryReadLimits, EncoderMemoryProfile memoryProfile)
        { ScratchRoot = scratchRoot; ExclusionDirectory = exclusionDirectory; Time = time; ReadPageBudget = readPageBudget; ReadWorkBudget = readWorkBudget; InventoryPageBudget = inventoryPageBudget; InventoryWorkBudget = inventoryWorkBudget; HistoryReadLimits = historyReadLimits; InventoryReadLimits = inventoryReadLimits; MemoryProfile = memoryProfile; }
        public string ScratchRoot { get; }
        public string ExclusionDirectory { get; }
        public TimeProvider Time { get; }
        public ExecutionReadPageBudget ReadPageBudget { get; }
        public ExecutionReadWorkBudget ReadWorkBudget { get; }
        public SourceReadPageBudget InventoryPageBudget { get; }
        public SourceReadWorkBudget InventoryWorkBudget { get; }
        public ExecutionReadAdmissionLimits HistoryReadLimits { get; }
        public SourceReadAdmissionLimits InventoryReadLimits { get; }
        public EncoderMemoryProfile MemoryProfile { get; }
    }

    // [Constraint] video processing for the obligations owner, and the retirement of its native tail for the process
    //   root that composed the box only.
    public sealed class EvidenceVideosOffer
    {
        public EvidenceVideosOffer(IVideoProcessing processing, IVideoRetirement retirement) { Processing = processing; Retirement = retirement; }
        public IVideoProcessing Processing { get; }
        public IVideoRetirement Retirement { get; }
    }

    public static class EvidenceVideosBox
    {
        // [Constraint] history: the execution's activation, where the admission terms are frozen (REQ-035);
        //   observation: the machine samples an encoding attempt takes between slices; evidence: the job, its frames
        //   and its frozen specification.
        public static EvidenceVideosOffer Create(EvidenceVideosOptions options, IVideoJobs jobs, IEvidenceRead evidence, IExecutionRead history, IHostObservation observation, IOwnedProcessRead owned)
        {
            TimeProvider time = options.Time;
            Admits_EncodingByHostCapacity.IEncodingAdmission admission = Admits_EncodingByHostCapacity.UnitFactory.Create(options.ExclusionDirectory, time);
            IVideoProcessing processing;
            IVideoRetirement retirement;
            Encodes_AcceptedJobFrames.UnitFactory.Create(admission, jobs, evidence, history, observation, owned, options.ScratchRoot, time, options.ReadPageBudget, options.ReadWorkBudget, options.InventoryPageBudget, options.InventoryWorkBudget, options.HistoryReadLimits, options.InventoryReadLimits, options.MemoryProfile, out processing, out retirement);
            return new EvidenceVideosOffer(processing, retirement);
        }
    }
}
