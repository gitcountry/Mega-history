// ◆ Codec, digests and bounds of the history record; decides no outcome.
using System;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] lifecycle closure scope, exact neutral session target and original source/receipt/closure times
    //   survive encode/decode unchanged with the fact. No scope or temporal order is inferred during decoding.
    internal static class HistoryFormat
    {
        internal static byte[] Encode(HistoryRecord record) { throw new NotImplementedException(); }
        internal static HistoryRecord Decode(byte[] bytes, ExecutionBinding binding) { throw new NotImplementedException(); }
        internal static string Digest(byte[] bytes) { throw new NotImplementedException(); }
    }
}
