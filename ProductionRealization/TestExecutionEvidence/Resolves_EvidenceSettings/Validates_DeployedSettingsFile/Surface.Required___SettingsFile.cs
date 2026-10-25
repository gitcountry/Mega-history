// ◆ One bounded whole-file read at the configured location.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile
{
    internal interface ISettingsFile
    {
        SettingsSnapshot Read(MonotonicCut cut, CancellationToken cancellation);
    }

    // [Constraint] Read: the whole file's bytes, exactly. Absent: no file at the location, positively observed in a
    //   reachable parent directory. TornReplacement: another holder had the file open in a way that excludes a
    //   stable whole read (a replacement written in place), or the bytes did not match the length found at open.
    //   OverBound: the file is longer than SettingsFile.CeilingBytes; nothing was read. Unavailable: any other
    //   failed, denied or indeterminate query (a missing parent included), or the caller withdrew. Expired: the
    //   caller's cut lapsed first. Only Read carries bytes.
    internal enum SettingsReadStatus { Read, Absent, TornReplacement, OverBound, Unavailable, Expired }

    internal sealed class SettingsSnapshot
    {
        internal SettingsSnapshot(SettingsReadStatus status, byte[] bytes) { Status = status; Bytes = bytes; }
        internal SettingsReadStatus Status { get; }
        internal byte[] Bytes { get; }
    }
}
