//◆ Construct policy resolution with its native file reader.
//◆ Best-known arts: explicit composition; separation of parsing and I/O.
//◇ Minimal sufficiency: one grammar and one file port need no schema framework.
using System;

namespace Mega.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile
{
    //◆ Each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        public static IPolicyResolutionRead Create(string settingsLocation, TimeProvider time)
        {
            return new SettingsResolution(new SettingsFile(settingsLocation, time), time);
        }
    }
}
