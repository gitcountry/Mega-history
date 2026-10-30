// ◆ One valid unconfigured local policy; no settings file or evidence coverage is asserted.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    internal sealed class PreAcquirePolicy : IPolicyResolutionRead
    {
        internal int Calls;
        public PolicyResolutionResult ResolvePolicy(PolicyResolutionRequest request, CancellationToken cancellation)
        {
            CutEnd end = PreAcquireCase.End(request.Cut, cancellation);
            if (end != CutEnd.None) return new PolicyResolutionResult(end == CutEnd.Expired ? PolicyResolutionStatus.Expired : PolicyResolutionStatus.Cancelled, null, null, InvalidSettingsReason.None);
            PreAcquireCase.Require(request.RequiredSchema == EvidenceSettingsSchema.Current, "wrong policy schema");
            Interlocked.Increment(ref Calls);
            return new PolicyResolutionResult(PolicyResolutionStatus.NoConfiguredCoverage, null, null, InvalidSettingsReason.None);
        }
    }
}
