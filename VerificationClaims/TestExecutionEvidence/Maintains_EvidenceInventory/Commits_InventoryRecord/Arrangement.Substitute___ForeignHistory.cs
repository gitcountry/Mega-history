// ◆ Declared ER neighbor whose record belongs to another execution: each summary read answers Refused(Foreign), as
//   the real ER answers a head or frame of another binding, and issues no continuation.
using System;
using System.Threading;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed class ForeignHistory : IExecutionRead
    {
        internal int Calls { get; private set; }

        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
        {
            Calls++;
            if (request == null || request.Selection == null || request.Selection.Kind != ExecutionReadKind.Summary || request.Continuation != null)
                throw new InvalidOperationException("EI did not begin one summary read");
            return new ReadExecutionResult(ReadExecutionStatus.Refused, ReadUnavailableReason.None, RefusalExplanation.Foreign);
        }

        public void ReleaseRead(ExecutionReadCursor cursor) { throw new InvalidOperationException("no cursor was issued"); }
    }
}
