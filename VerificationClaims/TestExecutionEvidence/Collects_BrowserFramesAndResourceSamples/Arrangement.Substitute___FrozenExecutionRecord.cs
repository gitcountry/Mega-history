// ◆ The execution record's invocation read for capture: answers the case's frozen activation; no catalog.
using System;
using System.Threading;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    internal sealed class FrozenExecutionRecord : IInvocationRead
    {
        internal int Reads { get; private set; }

        public ReadActivationResult ReadActivation(ReadActivationRequest request, CancellationToken cancellation)
        {
            Reads++;
            return new ReadActivationResult(ReadActivationStatus.Found, CaptureValues.Activation(), RefusalExplanation.None);
        }

        public EnumerateResult EnumerateExecutions(EnumerateRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("capture enumerates no executions");
        }
    }
}
