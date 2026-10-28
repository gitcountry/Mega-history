// ◆ One logical revision's change to the history record: what a single commit adds or replaces.
namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] each part is null when unchanged. Activation only at revision 1; Command replaces the committed fact
    //   of its sequence or appends it; Event is appended; Terminal and Closure take effect only where none is
    //   committed; HighWater never lowers the committed high water. Every part is already stamped with its revision.
    internal sealed class HistoryDelta
    {
        internal HistoryDelta(ActivationSnapshot activation, CommandFact command, long highWater, LifecycleFact appended, TerminalSnapshot terminal, CommandRecordingClosure closure)
        { Activation = activation; Command = command; HighWater = highWater; Appended = appended; Terminal = terminal; Closure = closure; }
        internal ActivationSnapshot Activation { get; }
        internal CommandFact Command { get; }
        internal long HighWater { get; }
        internal LifecycleFact Appended { get; }
        internal TerminalSnapshot Terminal { get; }
        internal CommandRecordingClosure Closure { get; }
    }
}
