//◆ Composes the public settings box over a deployment location owned by the case.
//◆ Best-known arts: composition-root testing; explicit input ownership.
//◇ Minimal sufficiency: no global deployed-settings mutation.
using System;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Resolves_EvidenceSettings
{
    //◆ every case gets a fresh box over its own owned location; nothing is shared between cases.
    internal static class ResolvesEvidenceSettingsSetup
    {
        internal static IPolicyResolutionRead Compose(string settingsLocation)
        {
            return EvidenceSettingsBox.Create(new EvidenceSettingsOptions(settingsLocation, TimeProvider.System));
        }
    }
}
