//◆ Scope: Read one bounded settings file under the original caller cut.
//◆ Best-known arts: bounded I/O; resource ownership.
//◇ Minimal sufficiency: the port reads bytes rather than inventing valid policy or fallback.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile
{
    internal interface ISettingsFile
    {
        SettingsSnapshot Read(MonotonicCut cut, CancellationToken cancellation);
    }

    //◆ Duty:
    //◆   Actor:      Settings-file provider.
    //◆   Do:         Read one whole version of at most SettingsFile.CeilingBytes under the original cut and token.
    //◆ BoundInference:
    //◆   From:       Absent.
    //◆   Warrants:   No file at the location in a reachable parent.
    //◆ BoundInference:
    //◆   From:       TornReplacement.
    //◆   Warrants:   The held version’s read disagreed with its length at open.
    //◆ BoundInference:
    //◆   From:       Unavailable.
    //◆   Warrants:   Other refused or indeterminate I/O, over-ceiling, or withdrawal.
    //◆ Invariant:    Expiry takes precedence. Only Read carries bytes.
    internal enum SettingsReadStatus { Read, Absent, TornReplacement, Unavailable, Expired }

    internal sealed class SettingsSnapshot
    {
        internal SettingsSnapshot(SettingsReadStatus status, byte[] bytes) { Status = status; Bytes = bytes; }
        internal SettingsReadStatus Status { get; }
        internal byte[] Bytes { get; }
    }
}
