// ◆ Validated scalar history state and closed derivation probes; no complete command/event record.
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    internal sealed class HistoryHeader
    {
        internal HistoryHeader(ExecutionBinding binding, long revision, ActivationSnapshot activation, long highWater,
            TerminalSnapshot terminal, CommandRecordingClosure closure)
        { Binding = binding; Revision = revision; Activation = activation; CommandHighWater = highWater; Terminal = terminal; RecordingClosure = closure; }
        internal ExecutionBinding Binding { get; }
        internal long Revision { get; }
        internal ActivationSnapshot Activation { get; }
        internal long CommandHighWater { get; }
        internal TerminalSnapshot Terminal { get; }
        internal CommandRecordingClosure RecordingClosure { get; }
    }

    internal sealed class HistoryDecisionProbe
    {
        internal HistoryDecisionProbe(ExecutionReadSelection command, string admissionId, bool lifecycleIdentityRequested, string factIdentity,
            ParticipantIdentity participant, ObservedSession session, long? excludedSequence)
        { Command = command; AdmissionId = admissionId; LifecycleIdentityRequested = lifecycleIdentityRequested; FactIdentity = factIdentity; Participant = participant; Session = session; ExcludedSequence = excludedSequence; }
        internal ExecutionReadSelection Command { get; }
        internal string AdmissionId { get; }
        internal bool LifecycleIdentityRequested { get; }
        internal string FactIdentity { get; }
        internal ParticipantIdentity Participant { get; }
        internal ObservedSession Session { get; }
        internal long? ExcludedSequence { get; }
    }

    // [Constraint] a latest command revision's authenticated location, derived during whole-prefix validation;
    //   not a command/reference reconstruction. The decoder rechecks the actual predecessor, chain and row bytes.
    internal sealed class HistoryCommandLocation
    {
        internal HistoryCommandLocation(long sequence, long firstOffset, long revision, long startOffset, long endOffset, string previousDigest,
            string tailDigest, bool hadTerminal, bool hadClosure)
        { Sequence = sequence; FirstOffset = firstOffset; Revision = revision; StartOffset = startOffset; EndOffset = endOffset; PreviousDigest = previousDigest; TailDigest = tailDigest; HadTerminal = hadTerminal; HadClosure = hadClosure; }
        internal long Sequence { get; }
        internal long FirstOffset { get; }
        internal long Revision { get; }
        internal long StartOffset { get; }
        internal long EndOffset { get; }
        internal string PreviousDigest { get; }
        internal string TailDigest { get; }
        internal bool HadTerminal { get; }
        internal bool HadClosure { get; }
    }
}
