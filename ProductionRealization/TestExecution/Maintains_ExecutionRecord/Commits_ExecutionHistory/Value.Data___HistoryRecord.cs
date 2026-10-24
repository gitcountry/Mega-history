// ◆ HistoryCommitter's private durable representation; rule views are built from it, never exposed.
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    internal sealed class HistoryRecord
    {
        internal HistoryRecord(ExecutionBinding binding, long revision, ActivationSnapshot activation, ImmutableArray<CommandFact> commands, long commandHighWater, ImmutableArray<LifecycleFact> events, TerminalSnapshot terminal, CommandRecordingClosure recordingClosure)
        { Binding = binding; Revision = revision; Activation = activation; Commands = commands; CommandHighWater = commandHighWater; Events = events; Terminal = terminal; RecordingClosure = recordingClosure; }
        internal ExecutionBinding Binding { get; }
        internal long Revision { get; }
        internal ActivationSnapshot Activation { get; }
        internal ImmutableArray<CommandFact> Commands { get; }
        internal long CommandHighWater { get; }
        internal ImmutableArray<LifecycleFact> Events { get; }
        internal TerminalSnapshot Terminal { get; }
        internal CommandRecordingClosure RecordingClosure { get; }
    }
}
