// ◆ One bounded whole-file read at the configured location.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile
{
    internal interface ISettingsFile
    {
        SettingsSnapshot Read(MonotonicCut cut, CancellationToken cancellation);
    }

    internal enum SettingsReadStatus { Read, Absent, TornReplacement, Unavailable, Expired }

    internal sealed class SettingsSnapshot
    {
        internal SettingsSnapshot(SettingsReadStatus status, byte[] bytes) { Status = status; Bytes = bytes; }
        internal SettingsReadStatus Status { get; }
        internal byte[] Bytes { get; }
    }
}
