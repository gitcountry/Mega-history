// ◆ Closed internal selections and the header/one selected value established by a complete pinned history scan.
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    internal enum HistorySelectionKind { Header, CommandSequence, FactIdentity }

    // [Constraint] CommandSequence uses the record's replacement key, not an authored ID or an entire reference.
    //   FactIdentity is exact, case-sensitive text (including a stored null); the last matching appended fact wins.
    internal sealed class HistorySelection
    {
        internal HistorySelection(HistorySelectionKind kind, long sequence, string identity) { Kind = kind; Sequence = sequence; Identity = identity; }
        internal HistorySelectionKind Kind { get; }
        internal long Sequence { get; }
        internal string Identity { get; }
    }

    // [Constraint] Valid establishes the entire captured head. SelectionEstablished also requires the selected
    //   key space to be readable: a keyless command leaves exact-sequence lookup unestablished, not absent/corrupt.
    //   When established, null Command/Fact means no exact match or an unselected kind. No count is inferred.
    //   This stores no full record, history lists, input bytes, cache or continuation; unselected revisions still
    //   decode transiently. Whole revision/page buffers, writer/cache/public/seal migration and restart progress
    //   remain owed; this internal computation alone is not a bounded-byte production read.
    internal sealed class HistorySelected
    {
        internal HistorySelected(HistoryFrameStatus status, HistoryHead head, ExecutionBinding binding, ActivationSnapshot activation,
            long highWater, TerminalSnapshot terminal, CommandRecordingClosure closure, CommandFact command, LifecycleFact fact, bool selectionEstablished)
        { Status = status; Head = head; Binding = binding; Activation = activation; CommandHighWater = highWater; Terminal = terminal; RecordingClosure = closure; Command = command; Fact = fact; SelectionEstablished = selectionEstablished; }
        internal HistoryFrameStatus Status { get; }
        internal HistoryHead Head { get; }
        internal ExecutionBinding Binding { get; }
        internal ActivationSnapshot Activation { get; }
        internal long CommandHighWater { get; }
        internal TerminalSnapshot Terminal { get; }
        internal CommandRecordingClosure RecordingClosure { get; }
        internal CommandFact Command { get; }
        internal LifecycleFact Fact { get; }
        internal bool SelectionEstablished { get; }
    }
}
