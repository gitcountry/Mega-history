//◆ The execution record's history read for the inventory in the capture Pair: one current summary of the case's
//◆  frozen activation and terms, with no command, fact, terminal or closure.
using System;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    //◆ not Maintains_ExecutionRecord: the Pair proves capture's edge to the inventory, and the inventory
    //◆  reads its frozen terms through this disclosed neighbour stand-in; it never interprets the request's pins.
    internal sealed class FrozenExecutionHistory : IExecutionRead
    {
        private readonly ExecutionBinding _binding;
        private readonly PolicyTerms _terms;

        internal FrozenExecutionHistory(ExecutionBinding binding, PolicyTerms terms) { _binding = binding; _terms = terms; }

        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
        {
            if (request.Selection.Kind != ExecutionReadKind.Summary) throw new InvalidOperationException("the capture Pair's inventory needs only Summary");
            return new ReadExecutionResult(new ExecutionReadPage(new ExecutionHistoryPin(_binding, 1, 128, new string('a', 64)), request.Selection,
                new ExecutionSummary(CaptureValues.Activation(_terms, _binding), null, null, 0, 0, 0, null, false)));
        }

        //◆ this substitute admits no cursor or retained read state.
        public void ReleaseRead(ExecutionReadCursor cursor) { }
    }
}
