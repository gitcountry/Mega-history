// ◆ Reads one whole snapshot of the settings file and applies the terms policy.
using System;
using System.Threading;

namespace Mega.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile
{
    internal sealed class SettingsResolution : IPolicyResolutionRead
    {
        internal SettingsResolution(ISettingsFile file) { throw new NotImplementedException(); }
        public PolicyResolutionResult ResolvePolicy(PolicyResolutionRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
