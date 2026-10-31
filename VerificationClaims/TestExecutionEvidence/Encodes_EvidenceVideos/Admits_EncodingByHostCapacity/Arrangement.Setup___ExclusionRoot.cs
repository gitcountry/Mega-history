//◆ Owns fresh exclusion and child-control directories, removed when the case ends.
//◆ Best-known arts: per-case filesystem isolation; owner-driven cleanup.
//◇ Minimal sufficiency: two narrowly owned roots; no global directory cleanup.
using System;
using System.IO;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity
{
    //◆ Under the process TEMP directory with a fresh GUID name, so concurrent cases and runs never share a
    //◆  lock file; only this owned directory is ever deleted. Dispose runs after every hold of the case was released or
    //◆  its process ended, so the delete is not racing a live handle.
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
