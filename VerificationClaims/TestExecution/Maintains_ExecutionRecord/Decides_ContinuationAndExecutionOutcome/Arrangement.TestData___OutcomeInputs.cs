// ◆ Complete fixture histories for independently specified outcome cases; not the production decision inputs.
using System.Collections.Immutable;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome
{
    internal sealed class OutcomeCommandInputs
    {
        internal OutcomeCommandInputs(ImmutableArray<CommandOutcome> commands) { Commands = commands; }
        internal ImmutableArray<CommandOutcome> Commands { get; }
    }

    internal sealed class OutcomeEndingInputs
    {
        internal OutcomeEndingInputs(string executionId, long revision, long highWater, ImmutableArray<LifecycleFact> events, TerminalSnapshot terminal, CommandRecordingClosure closure)
        { ExecutionId = executionId; Revision = revision; HighWater = highWater; Events = events; Terminal = terminal; Closure = closure; }
        internal string ExecutionId { get; }
        internal long Revision { get; }
        internal long HighWater { get; }
        internal ImmutableArray<LifecycleFact> Events { get; }
        internal TerminalSnapshot Terminal { get; }
        internal CommandRecordingClosure Closure { get; }
    }
}
