//◆ Inert wiring of the inventory record's committer and its store.
using System;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_EvidenceIntake;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_InputRetention;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_VideoJobTransitions;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    //◆ used only by Maintains_EvidenceInventory's box composition or this unit's own unit test
    //◆  (boundary guard MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        public static void Create(IExecutionRead history, IRepresentationQualification qualification, IIntakeRules intakeRules, IJobRules jobRules, IRetentionRules retentionRules, IObligationRules obligationRules, StorageRoot root, IExecutionWriteTail writeTail, TimeProvider time, SourceReadAdmissionLimits readLimits, out IEvidenceIntake intake, out IVideoJobs jobs, out IEvidenceFinalization finalization, out IEvidenceRead read)
        {
            InventoryCommitter inventory = new InventoryCommitter(history, qualification, intakeRules, jobRules, retentionRules, obligationRules, new InventoryStore(root, writeTail, time), time, readLimits);
            intake = inventory;
            jobs = inventory;
            finalization = inventory;
            read = inventory;
        }
    }
}
