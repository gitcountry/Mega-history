// ◆ Box Resolves_EvidenceSettings. Owns resolving the one reviewed evidence-settings file into complete terms or a
//   typed failure. Hides its location, layout and validation. Changes for the settings grammar. Does not freeze or
//   apply terms. Construction is inert.
using System;

namespace Mega.TestExecutionEvidence.Resolves_EvidenceSettings
{
    public sealed class EvidenceSettingsOptions
    {
        public EvidenceSettingsOptions(string settingsLocation, TimeProvider time) { SettingsLocation = settingsLocation; Time = time; }
        public string SettingsLocation { get; }
        public TimeProvider Time { get; }
    }

    public static class EvidenceSettingsBox
    {
        public static IPolicyResolutionRead Create(EvidenceSettingsOptions options)
        {
            return Validates_DeployedSettingsFile.UnitFactory.Create(options.SettingsLocation, options.Time);
        }
    }
}
