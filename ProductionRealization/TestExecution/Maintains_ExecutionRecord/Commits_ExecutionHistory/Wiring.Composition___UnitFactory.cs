// ◆ Construction surface of unit Commits_ExecutionHistory (box Maintains_ExecutionRecord): inert wiring of its own
//   components and Adapters.
using System;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord.Decides_CommandTransitions;
using Mega.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] used only by Maintains_ExecutionRecord's box composition (boundary guard MEGA003); each call builds
    //   new instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the history committer with its store Adapter, offered to the catalog as the activation commit
        //   and to the box as history, effects, recovery and read.
        public static void Create(ICommandRules commands, IClassification classification, IOutcomeRules outcomes, StorageRoot root, IExecutionWriteTail writeTail, TimeProvider time,
            ExecutionReadAdmissionLimits readLimits, int compactCommandCapacity, int maxUnsettledBindings, long maxUnsettledBytes,
            long readScratchBytes, long writerScratchBytes,
            out IActivationCommit activation, out IExecutionHistoryRecord history, out IEffectAuthorization effects, out IExecutionRecoveryRecord recovery, out IExecutionRead read)
        {
            HistoryCommitter committer = new HistoryCommitter(commands, classification, outcomes, new HistoryStore(root, writeTail, time, HistoryFormat.ProvisionalCommitBytes), time, HistoryFormat.ProvisionalCommitBytes,
                new HistoryMemoryLimits(readLimits, compactCommandCapacity, maxUnsettledBindings, maxUnsettledBytes, readScratchBytes, writerScratchBytes));
            activation = committer;
            history = committer;
            effects = committer;
            recovery = committer;
            read = committer;
        }
    }
}
