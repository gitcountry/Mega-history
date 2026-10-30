// ◆ Inert wiring of deployed-settings resolution with its settings-file reader.
using System;

namespace Mega.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile
{
    // [Constraint] used only by Resolves_EvidenceSettings's box composition (boundary guard MEGA003); each call builds
    //   new instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the settings resolution with its settings-file Mechanism and the one clock.
        public static IPolicyResolutionRead Create(string settingsLocation, TimeProvider time)
        {
            return new SettingsResolution(new SettingsFile(settingsLocation, time), time);
        }
    }
}
