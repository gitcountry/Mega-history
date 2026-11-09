//◆ Scope:        Composes the public settings box over a deployment location owned by the case.
//◆ Best-known arts: composition-root testing; explicit input ownership.
//◇ Minimal sufficiency: no global deployed-settings mutation.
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
