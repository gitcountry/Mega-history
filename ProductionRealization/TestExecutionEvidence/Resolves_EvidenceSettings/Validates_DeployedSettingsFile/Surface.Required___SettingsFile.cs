//◆ Read one bounded settings file under the original caller cut.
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

    //◆ Read: the whole file's bytes, exactly, at most SettingsFile.CeilingBytes. Absent: no file at the
    //◆  location, positively observed in a reachable parent directory. TornReplacement: the bytes read did not
    //◆  match the length found at open, an established failure to obtain one stable whole snapshot. Unavailable: any
    //◆  other failed, denied or indeterminate query (a missing parent, a sharing conflict, a file over the ceiling),
    //◆  or the caller withdrew. Expired: the caller's cut lapsed first. Only Read carries bytes.
    internal enum SettingsReadStatus { Read, Absent, TornReplacement, Unavailable, Expired }

    internal sealed class SettingsSnapshot
    {
        internal SettingsSnapshot(SettingsReadStatus status, byte[] bytes) { Status = status; Bytes = bytes; }
        internal SettingsReadStatus Status { get; }
        internal byte[] Bytes { get; }
    }
}
