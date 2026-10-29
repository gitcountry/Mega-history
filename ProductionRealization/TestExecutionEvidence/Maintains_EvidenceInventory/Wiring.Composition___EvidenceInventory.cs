// ◆ Box Maintains_EvidenceInventory. Owns the execution's evidence inventory: producers, accepted items and payloads,
//   gaps, samples, jobs, retention, handoff and seal. Hides inventory layout and commit and the intake, job, retention
//   and completeness rules. Changes for each separately.
using System;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory
{
    // [Constraint] Does not own capture timing, encoding or qualification algorithms. Construction is inert.
    public sealed class EvidenceInventoryOptions
    {
        public EvidenceInventoryOptions(StorageRoot root, TimeProvider time, SourceReadAdmissionLimits readLimits)
        { Root = root; Time = time; ReadLimits = readLimits; }
        public StorageRoot Root { get; }
        public TimeProvider Time { get; }
        public SourceReadAdmissionLimits ReadLimits { get; }
    }

    public sealed class EvidenceInventoryOffer
    {
        public EvidenceInventoryOffer(IEvidenceIntake intake, IVideoJobs jobs, IEvidenceFinalization finalization, IEvidenceRead read) { Intake = intake; Jobs = jobs; Finalization = finalization; Read = read; }
        public IEvidenceIntake Intake { get; }
        public IVideoJobs Jobs { get; }
        public IEvidenceFinalization Finalization { get; }
        public IEvidenceRead Read { get; }
    }

    public static class EvidenceInventoryBox
    {
        public static EvidenceInventoryOffer Create(EvidenceInventoryOptions options, IExecutionRead history, IExecutionWriteTail writeTail, IRepresentationQualification qualification)
        {
            Commits_InventoryRecord.UnitFactory.Create(
                history, qualification,
                Decides_EvidenceIntake.UnitFactory.Create(), Decides_VideoJobTransitions.UnitFactory.Create(), Decides_InputRetention.UnitFactory.Create(), Assesses_EvidenceCompleteness.UnitFactory.Create(),
                options.Root, writeTail, options.Time, options.ReadLimits, out IEvidenceIntake intake, out IVideoJobs jobs, out IEvidenceFinalization finalization, out IEvidenceRead read);
            return new EvidenceInventoryOffer(intake, jobs, finalization, read);
        }
    }
}
