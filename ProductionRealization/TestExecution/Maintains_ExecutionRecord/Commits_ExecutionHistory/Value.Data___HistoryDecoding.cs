// ◆ What reading one history frame established: its validity, the revision it carries and, when decoded, the record.
namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] Corrupt: not a whole frame of this format (torn, truncated, digest mismatch or malformed payload).
    //   Incompatible: a whole frame of another format version. Foreign: a valid frame of another binding.
    internal enum HistoryFrameStatus { Valid, Corrupt, Incompatible, Foreign, Oversize }

    internal sealed class HistoryDecoding
    {
        internal HistoryDecoding(HistoryFrameStatus status, long revision, HistoryRecord record) { Status = status; Revision = revision; Record = record; }
        internal HistoryFrameStatus Status { get; }
        // [Constraint] meaningful only for Valid.
        internal long Revision { get; }
        // [Constraint] present only for a Valid full decode; an inspection leaves it null.
        internal HistoryRecord Record { get; }
    }
}
