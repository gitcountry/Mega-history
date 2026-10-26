// ◆ The execution record's invocation read for capture: answers the case's frozen activation (its given terms); no
//   catalog.
using System;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    internal sealed class FrozenExecutionRecord : IInvocationRead
    {
        private readonly PolicyTerms _terms;
        private readonly ExecutionBinding _binding;

        internal FrozenExecutionRecord(PolicyTerms terms) : this(terms, CaptureValues.Binding) { }

        internal FrozenExecutionRecord(PolicyTerms terms, ExecutionBinding binding) { _terms = terms; _binding = binding; }

        internal int Reads { get; private set; }

        public ReadActivationResult ReadActivation(ReadActivationRequest request, CancellationToken cancellation)
        {
            Reads++;
            return new ReadActivationResult(ReadActivationStatus.Found, CaptureValues.Activation(_terms, _binding), RefusalExplanation.None);
        }

        public EnumerateResult EnumerateExecutions(EnumerateRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("capture enumerates no executions");
        }
    }
}
