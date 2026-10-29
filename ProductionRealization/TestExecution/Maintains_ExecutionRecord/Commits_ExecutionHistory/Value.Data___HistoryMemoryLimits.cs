// ◆ Explicit private decision, proof and scratch limits alongside the reviewed public read-admission limits.
using System;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    internal sealed class HistoryMemoryLimits
    {
        internal HistoryMemoryLimits(ExecutionReadAdmissionLimits read, int commandCapacity, int unsettledBindings,
            long unsettledBytes, long readScratchBytes, long writerScratchBytes)
        { Read = read; CommandCapacity = commandCapacity; UnsettledBindings = unsettledBindings; UnsettledBytes = unsettledBytes; ReadScratchBytes = readScratchBytes; WriterScratchBytes = writerScratchBytes; }
        internal ExecutionReadAdmissionLimits Read { get; }
        internal int CommandCapacity { get; }
        internal int UnsettledBindings { get; }
        internal long UnsettledBytes { get; }
        internal long ReadScratchBytes { get; }
        internal long WriterScratchBytes { get; }
        internal long WriterDerivedBytes { get { return Read.MaxRetainedBytesPerScan - 4096; } }
        internal long WriterPoolMetadataBytes { get { return 4096L * UnsettledBindings; } }
        internal bool Valid
        {
            get { return Read != null && Read.MaxScans > 0 && Read.MaxRetainedBytesPerScan > 0 && Read.MaxRetainedBytesTotal >= Read.MaxRetainedBytesPerScan
                && Read.MaxEncodedRevisionBytes >= HistoryFormat.ChunkHeaderBytes && Read.MaxEncodedRevisionBytes <= int.MaxValue
                && Read.MaxDecodedRevisionBytes > 0 && Read.ScanLifetime > TimeSpan.Zero && CommandCapacity > 0
                && Read.MaxRetainedBytesPerScan >= 4096L + 512L * CommandCapacity + Read.MaxEncodedRevisionBytes
                && Read.MaxScans <= Read.MaxRetainedBytesTotal / 4096
                && Read.MaxDecodedRevisionBytes <= long.MaxValue - 3 * Read.MaxEncodedRevisionBytes
                    - 2L * (HistoryFormat.ChunkPayloadMax + HistoryFormat.ChunkHeaderBytes) - 16384
                && UnsettledBindings > 0 && UnsettledBytes > 4096 && ReadScratchBytes > 0
                && WriterScratchBytes > 4096L * UnsettledBindings; }
        }
        // [Constraint] conservative simultaneous decode, assembled input, body, frame/copy and local fixed overhead.
        //   Retained selected values/index and caller-owned output are charged independently, not subtracted here.
        internal long DecodeScratchBytes { get { return checked(Read.MaxDecodedRevisionBytes + 3 * Read.MaxEncodedRevisionBytes
            + 2L * (HistoryFormat.ChunkPayloadMax + HistoryFormat.ChunkHeaderBytes) + 16384); } }
    }
}
