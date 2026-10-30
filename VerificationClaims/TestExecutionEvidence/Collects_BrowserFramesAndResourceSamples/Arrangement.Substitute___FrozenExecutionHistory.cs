// ◆ The execution record's history read for the inventory in the capture Pair: one current snapshot of the case's
//   frozen activation and terms, with no command, fact, terminal or closure.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    // [Constraint] not Maintains_ExecutionRecord: the Pair proves capture's edge to the inventory, and the inventory
    //   reads its frozen terms through this disclosed neighbour stand-in; it never interprets the request's pins.
    internal sealed class FrozenExecutionHistory : IExecutionRead
    {
        private readonly ExecutionBinding _binding;
        private readonly PolicyTerms _terms;

        internal FrozenExecutionHistory(ExecutionBinding binding, PolicyTerms terms) { _binding = binding; _terms = terms; }

        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
        {
            var snapshot = new ExecutionSnapshot(CaptureValues.Activation(_terms, _binding), 1, ImmutableArray<CommandFact>.Empty, ImmutableArray<LifecycleFact>.Empty, null, null);
            return new ReadExecutionResult(ReadExecutionStatus.Found, snapshot, ReadUnavailableReason.None, RefusalExplanation.None);
        }
    }
}
