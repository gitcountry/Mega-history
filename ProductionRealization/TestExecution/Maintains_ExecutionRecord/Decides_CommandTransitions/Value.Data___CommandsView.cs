// ◆ Complete bounded inputs for one command-stage decision; building a view grants no proposal authority.

namespace Mega.TestExecution.Maintains_ExecutionRecord.Decides_CommandTransitions
{
    public sealed class CommandsView
    {
        public CommandsView(string executionId, long revision, bool established, long distinctCommandCount, long highWater,
            int bound, bool recordingClosed, int maximumSoftFailureCount, CommandFact candidate,
            string admissionIdProbe, bool admissionIdRecorded)
        {
            ExecutionId = executionId; Revision = revision; Established = established; DistinctCommandCount = distinctCommandCount;
            HighWater = highWater; Bound = bound; RecordingClosed = recordingClosed; MaximumSoftFailureCount = maximumSoftFailureCount;
            Candidate = candidate; AdmissionIdProbe = admissionIdProbe; AdmissionIdRecorded = admissionIdRecorded;
        }
        public string ExecutionId { get; }
        public long Revision { get; }
        // [Constraint] true only for a complete committed-view derivation. An owner cannot pass partial scan state
        //   as a ledger. DistinctCommandCount and MaximumSoftFailureCount cover all latest commands, not high water.
        public bool Established { get; }
        public long DistinctCommandCount { get; }
        public int MaximumSoftFailureCount { get; }
        // [Constraint] one full possible key match; the complete derivation establishes that no omitted row matches
        //   this operation's key. Rules compare the key themselves and can rule this candidate out. No row is partial.
        public CommandFact Candidate { get; }
        // [Constraint] complete admission-id membership for this exact probe, so a wrong sequence of a known
        //   admission stays Foreign. This scalar cannot stand for a different queried admission id.
        public string AdmissionIdProbe { get; }
        public bool AdmissionIdRecorded { get; }
        public long HighWater { get; }
        public int Bound { get; }
        // [Constraint] true once the record holds its CommandRecordingClosure, read from the same committed facts the
        //   history committer reads under its gate.
        public bool RecordingClosed { get; }
    }

    public sealed class CutView
    {
        public CutView(bool terminalElected) { TerminalElected = terminalElected; }
        public bool TerminalElected { get; }
    }
}
