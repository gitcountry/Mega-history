//◆ Scope:        Construct evidence-settings resolution over its bounded file reader.
//◆ Best-known arts: dependency inversion; one configuration owner.
//◇ Minimal sufficiency: one file and one validated policy need no configuration service.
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
