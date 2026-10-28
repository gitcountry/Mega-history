// ◆ Complete header and aggregate facts of one validated history prefix, without its payload lists.
namespace Mega.TestExecution.Maintains_ExecutionRecord
{
    public sealed class ExecutionSummary
    {
        public ExecutionSummary(ActivationSnapshot activation, TerminalSnapshot terminal,
            CommandRecordingClosure recordingClosure, long? distinctCommandCount, long commandHighWater,
            long lifecycleCount, ObservedEffect? latestCleanupEffect, bool terminalDeliverySettled)
        {
            Activation = activation; Terminal = terminal; RecordingClosure = recordingClosure;
            DistinctCommandCount = distinctCommandCount; CommandHighWater = commandHighWater;
            LifecycleCount = lifecycleCount; LatestCleanupEffect = latestCleanupEffect;
            TerminalDeliverySettled = terminalDeliverySettled;
        }
        // [Constraint] original frozen activation/policy and terminal/basis/closure, including absent/unknown values.
        //   A missing activation with other committed facts is inconsistent, never definitive execution absence.
        public ActivationSnapshot Activation { get; }
        public TerminalSnapshot Terminal { get; }
        public CommandRecordingClosure RecordingClosure { get; }
        // [Constraint] exact number of distinct committed command sequences, not versions, rows or high water.
        //   Null when semantic-unknown/keyless source prevents establishing it; zero is a verified empty set.
        public long? DistinctCommandCount { get; }
        // [Constraint] stored admitted high water, independent of cardinality; gaps establish no missing-command fact.
        public long CommandHighWater { get; }
        // [Constraint] number of appended lifecycle facts in this prefix, not distinct identities or command versions.
        public long LifecycleCount { get; }
        // [Constraint] effect of the Cleanup fact with greatest Revision; null if none. Observed means the latest
        //   cleanup was observed, not that some earlier cleanup was observed. None/Failed/Unknown stay distinct.
        public ObservedEffect? LatestCleanupEffect { get; }
        // [Constraint] true iff any committed TerminalDelivery is Delivered or Undeliverable in the complete prefix.
        public bool TerminalDeliverySettled { get; }
    }
}
