// ◆ Construction surface of unit Encodes_AcceptedJobFrames (box Encodes_EvidenceVideos): inert wiring of its own
//   components and Mechanisms.
using System;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] used only by Encodes_EvidenceVideos's box composition (boundary guard MEGA003); each call builds new
    //   instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the encoding attempt with its Media Foundation encoder Mechanism, offered as the box's video
        //   processing and, to the box composition only, as the retirement of the encoder's native tail.
        public static void Create(IEncodingAdmission admission, IVideoJobs jobs, IEvidenceRead evidence, IExecutionRead history, IHostObservation observation, IOwnedProcessRead owned, string scratchRoot, TimeProvider time, ExecutionReadPageBudget readPageBudget, ExecutionReadWorkBudget readWorkBudget, SourceReadPageBudget inventoryPageBudget, SourceReadWorkBudget inventoryWorkBudget, ExecutionReadAdmissionLimits historyReadLimits, SourceReadAdmissionLimits inventoryReadLimits, EncoderMemoryProfile memoryProfile, out IVideoProcessing processing, out IVideoRetirement retirement)
        {
            var custody = new EncodeJobSlot(memoryProfile, historyReadLimits, inventoryReadLimits, scratchRoot);
            EncodingAttempt unit = new EncodingAttempt(admission, jobs, evidence, history, new MediaFoundationEncoder(scratchRoot, evidence, time, memoryProfile, custody), observation, owned, scratchRoot, time, readPageBudget, readWorkBudget, inventoryPageBudget, inventoryWorkBudget, historyReadLimits, inventoryReadLimits, custody);
            processing = unit;
            retirement = unit;
        }
    }
}
