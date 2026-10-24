// ◆ Owed setup arrangement for Resolves_EvidenceSettings: nothing is built yet; nameof subjects are compile-bound
//   intent, not coverage.

namespace Mega.Tests.TestExecutionEvidence.Resolves_EvidenceSettings
{
    // [Constraint] Composes this box through its public factory (owed).
    internal static class ResolvesEvidenceSettingsSetup
    {
        internal static void Compose()
        {
            _ = nameof(global::Mega.TestExecutionEvidence.Resolves_EvidenceSettings.EvidenceSettingsBox);
            throw new global::System.NotImplementedException("owed");
        }
    }
}
