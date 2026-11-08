//◆ Owns an isolated evidence-candidate directory and reports refused teardown deletion.
//◆ Best-known arts: per-case filesystem isolation; fail-visible cleanup.
//◇ Minimal sufficiency: one case root; no machine-wide cleanup.
using System;
using System.IO;
using Mega.Tests.TestFacilities.Controls_OwnedRoots;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes
{
    //◇ Anything left under the isolated output also fails the acceptance run, which hashes every file
    //◇  under out-x\bin before and after; this setup reports it first, against the case that owned the root.
    internal sealed class OwnedEvidenceRoot : IDisposable
    {
        private readonly OwnedRoot _root;

        internal OwnedEvidenceRoot()
        {
            _root = new OwnedRoot("evidence-", "evidence");
        }

        internal string Path { get { return _root.Path; } }

        internal string Write(string name, byte[] bytes)
        {
            string file = System.IO.Path.Combine(Path, name);
            File.WriteAllBytes(file, bytes);
            return file;
        }

        public void Dispose()
        {
            _root.Dispose();
        }
    }
}
