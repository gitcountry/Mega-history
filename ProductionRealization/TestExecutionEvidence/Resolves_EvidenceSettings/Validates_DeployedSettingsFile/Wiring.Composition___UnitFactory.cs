//◆ Scope: Construct policy resolution with its native file reader.
using System;

namespace Mega.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile
{
    public static class UnitFactory
    {
        public static IPolicyResolutionRead Create(string settingsLocation, TimeProvider time)
        {
            return new SettingsResolution(new SettingsFile(settingsLocation, time), time);
        }
    }
}
