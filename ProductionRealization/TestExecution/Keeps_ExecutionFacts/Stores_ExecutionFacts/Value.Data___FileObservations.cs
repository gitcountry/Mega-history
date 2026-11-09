//◆ Scope:        Actual file-operation completion, byte extents and native-custody knownness.
using System.Collections.Immutable;

namespace Mega.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts
{
    internal enum FileIoStanding { Completed, Acting, Failed, Expired, Cancelled }

    internal sealed class FileOpenAnswer
    {
        internal FileOpenAnswer(FileIoStanding standing, RecordFault fault, long length)
        { Standing = standing; Fault = fault; Length = length; }
        internal FileIoStanding Standing { get; }
        internal RecordFault Fault { get; }
        internal long Length { get; }
    }

    internal sealed class FileReadAnswer
    {
        internal FileReadAnswer(FileIoStanding standing, RecordFault fault, long observedLength,
            ImmutableArray<byte> bytes)
        { Standing = standing; Fault = fault; ObservedLength = observedLength; Bytes = bytes; }
        internal FileIoStanding Standing { get; }
        internal RecordFault Fault { get; }
        internal long ObservedLength { get; }
        internal ImmutableArray<byte> Bytes { get; }
    }

    internal sealed class FileWriteAnswer
    {
        internal FileWriteAnswer(FileIoStanding standing, RecordFault fault, long observedEnd, bool flushed)
        { Standing = standing; Fault = fault; ObservedEnd = observedEnd; Flushed = flushed; }
        internal FileIoStanding Standing { get; }
        internal RecordFault Fault { get; }
        internal long ObservedEnd { get; }
        internal bool Flushed { get; }
    }
}
