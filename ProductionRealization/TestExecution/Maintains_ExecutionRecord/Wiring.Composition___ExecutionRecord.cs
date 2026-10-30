// ◆ Box Maintains_ExecutionRecord. Owns the authoritative record of one accepted execution: its frozen activation and
//   catalog entry, command and lifecycle history, the closing of command recording, the one terminal, and fresh effect
//   issuance for the component about to act.
using System;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord
{
    // [Constraint] Hides record layout and commit, command-transition and outcome rules, catalog order. Changes for
    //   each of those, per unit. Does not own write authority (it asks Enforces_SingleExecutionWriter for every native
    //   write, as any store does), browser effects, evidence or release sequencing. Construction is inert.
    public sealed class ExecutionRecordOptions
    {
        public ExecutionRecordOptions(StorageRoot root, TimeProvider time, ExecutionReadAdmissionLimits readLimits,
            int compactCommandCapacity, int maxUnsettledBindings, long maxUnsettledBytes, long readScratchBytes, long writerScratchBytes,
            ExecutionReadPageBudget catalogPageBudget, ExecutionReadWorkBudget catalogWorkBudget, int catalogWindowItems)
        {
            Root = root; Time = time; ReadLimits = readLimits; CompactCommandCapacity = compactCommandCapacity;
            MaxUnsettledBindings = maxUnsettledBindings; MaxUnsettledBytes = maxUnsettledBytes;
            ReadScratchBytes = readScratchBytes; WriterScratchBytes = writerScratchBytes;
            CatalogPageBudget = catalogPageBudget; CatalogWorkBudget = catalogWorkBudget; CatalogWindowItems = catalogWindowItems;
        }
        public StorageRoot Root { get; }
        public TimeProvider Time { get; }
        public ExecutionReadAdmissionLimits ReadLimits { get; }
        public int CompactCommandCapacity { get; }
        public int MaxUnsettledBindings { get; }
        public long MaxUnsettledBytes { get; }
        public long ReadScratchBytes { get; }
        public long WriterScratchBytes { get; }
        public ExecutionReadPageBudget CatalogPageBudget { get; }
        public ExecutionReadWorkBudget CatalogWorkBudget { get; }
        public int CatalogWindowItems { get; }
    }

    public sealed class ExecutionRecordOffer
    {
        public ExecutionRecordOffer(IExecutionActivation activation, IInvocationRead invocations, IExecutionHistoryRecord history, IEffectAuthorization effects, IExecutionRecoveryRecord recovery, IExecutionRead read)
        { Activation = activation; Invocations = invocations; History = history; Effects = effects; Recovery = recovery; Read = read; }
        public IExecutionActivation Activation { get; }
        public IInvocationRead Invocations { get; }
        public IExecutionHistoryRecord History { get; }
        // [Constraint] given only to Operates_BrowserSessions, the component that performs effects.
        public IEffectAuthorization Effects { get; }
        public IExecutionRecoveryRecord Recovery { get; }
        public IExecutionRead Read { get; }
    }

    public static class ExecutionRecordBox
    {
        public static ExecutionRecordOffer Create(ExecutionRecordOptions options, IExecutionWriteTail writeTail)
        {
            StorageRoot root = options.Root;
            TimeProvider time = options.Time;
            Decides_ContinuationAndExecutionOutcome.UnitFactory.Create(out Decides_ContinuationAndExecutionOutcome.IClassification classification, out Decides_ContinuationAndExecutionOutcome.IOutcomeRules outcomes);
            Commits_ExecutionHistory.UnitFactory.Create(Decides_CommandTransitions.UnitFactory.Create(), classification, outcomes, root, writeTail, time,
                options.ReadLimits, options.CompactCommandCapacity, options.MaxUnsettledBindings, options.MaxUnsettledBytes, options.ReadScratchBytes, options.WriterScratchBytes,
                out Commits_ExecutionHistory.IActivationCommit commit, out IExecutionHistoryRecord history, out IEffectAuthorization effects, out IExecutionRecoveryRecord recovery, out IExecutionRead read);
            ActivatesAndIndexes_Executions.UnitFactory.Create(root, commit, read, writeTail, time, options.CatalogPageBudget, options.CatalogWorkBudget, options.CatalogWindowItems, options.ReadLimits,
                out IExecutionActivation activation, out IInvocationRead invocations);
            return new ExecutionRecordOffer(activation, invocations, history, effects, recovery, read);
        }
    }
}
