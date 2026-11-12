//◆ Scope: Composes the public settings box over a deployment location owned by the case.
using System;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Resolves_EvidenceSettings
{
    internal static class ResolvesEvidenceSettingsSetup
    {
        internal static IPolicyResolutionRead Compose(string settingsLocation)
        {
            return EvidenceSettingsBox.Create(new EvidenceSettingsOptions(settingsLocation, TimeProvider.System));
        }
    }
}
