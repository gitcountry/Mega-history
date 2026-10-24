// ◆ The frozen inputs this rule decides from; building a view grants no proposal authority.
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Decides_CommandTransitions
{
    public sealed class CommandsView
    {
        public CommandsView(string executionId, long revision, ImmutableArray<CommandFact> facts, long highWater, int bound, bool recordingClosed) { ExecutionId = executionId; Revision = revision; Facts = facts; HighWater = highWater; Bound = bound; RecordingClosed = recordingClosed; }
        public string ExecutionId { get; }
        public long Revision { get; }
        public ImmutableArray<CommandFact> Facts { get; }
        public long HighWater { get; }
        public int Bound { get; }
        // [Constraint] true once the record holds its CommandRecordingClosure, read from the same committed facts the
        //   history committer reads under its gate.
        public bool RecordingClosed { get; }
    }

    public sealed class CutView
    {
        public CutView(bool terminalElected, long cutSequence) { TerminalElected = terminalElected; CutSequence = cutSequence; }
        public bool TerminalElected { get; }
        public long CutSequence { get; }
    }
}
