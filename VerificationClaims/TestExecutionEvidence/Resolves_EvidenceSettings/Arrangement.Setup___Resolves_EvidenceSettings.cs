// ◆ Composes this box through its public factory over a settings location the case owns.
using System;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Resolves_EvidenceSettings
{
    // [Constraint] every case gets a fresh box over its own owned location; nothing is shared between cases.
    internal static class ResolvesEvidenceSettingsSetup
    {
        internal static IPolicyResolutionRead Compose(string settingsLocation)
        {
            return EvidenceSettingsBox.Create(new EvidenceSettingsOptions(settingsLocation, TimeProvider.System));
        }
    }
}
