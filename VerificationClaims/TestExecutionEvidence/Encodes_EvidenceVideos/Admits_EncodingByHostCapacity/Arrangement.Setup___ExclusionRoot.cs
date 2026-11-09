//◆ Scope:        Owns fresh exclusion and child-control directories, removed when the case ends.
//◆ Best-known arts: per-case filesystem isolation; owner-driven cleanup.
//◇ Minimal sufficiency: two narrowly owned roots; no global directory cleanup.
using System;
using System.IO;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity
{
    //◆ Invariant:    The case owns its GUID-named directory under process TEMP. Only that directory is deleted.

    //◆ Duty:
    //◆   Actor:      The case arrangement.
    //◆   Do:         Dispose after each case hold releases or its owning process exits.
    internal sealed class ExclusionRootSetup : IDisposable
    {
        internal ExclusionRootSetup()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mega-encoder-exclusion-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        internal string Path { get; }

        internal string Sub(string name)
        {
            string sub = System.IO.Path.Combine(Path, name);
            Directory.CreateDirectory(sub);
            return sub;
        }

        public void Dispose()
        {
            if (Directory.Exists(Path)) Directory.Delete(Path, true);
        }
    }
}
