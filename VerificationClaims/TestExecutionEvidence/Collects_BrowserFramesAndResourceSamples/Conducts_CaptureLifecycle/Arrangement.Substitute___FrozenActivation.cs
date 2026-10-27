// ◆ The execution record as capture's lifecycle cases need it: it answers the one frozen activation.
using System;
using System.Threading;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    internal sealed class FrozenActivation : IInvocationRead
    {
        private readonly ActivationSnapshot _activation;

        internal FrozenActivation(ActivationSnapshot activation) { _activation = activation; }

        public ReadActivationResult ReadActivation(ReadActivationRequest request, CancellationToken cancellation)
        {
            return new ReadActivationResult(ReadActivationStatus.Found, _activation, RefusalExplanation.None);
        }

        public EnumerateResult EnumerateExecutions(EnumerateRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("capture enumerates no executions");
        }
    }
}
