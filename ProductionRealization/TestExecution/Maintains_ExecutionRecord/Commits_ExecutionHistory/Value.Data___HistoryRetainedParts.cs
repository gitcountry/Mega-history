// ◆ Retained allocation charges of each decoded arm, derived by the sole codec, not a second data projection.
namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    internal struct HistoryRetainedParts
    {
        internal HistoryRetainedParts(long binding, long activation, long command, long fact, long terminal, long closure)
        { Binding = binding; Activation = activation; Command = command; Fact = fact; Terminal = terminal; Closure = closure; }
        internal long Binding { get; }
        internal long Activation { get; }
        internal long Command { get; }
        internal long Fact { get; }
        internal long Terminal { get; }
        internal long Closure { get; }
    }
}
