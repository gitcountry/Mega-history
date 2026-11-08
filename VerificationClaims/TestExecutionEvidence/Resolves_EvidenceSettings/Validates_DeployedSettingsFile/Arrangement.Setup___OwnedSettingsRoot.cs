//◆ Owns an isolated settings directory and reports refused teardown deletion.
//◆ Best-known arts: per-case filesystem isolation; fail-visible cleanup.
//◇ Minimal sufficiency: deletes only the case's unique root.
using System;
using System.IO;
using Mega.Tests.TestFacilities.Controls_OwnedRoots;

namespace Mega.Tests.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile
{
    //◆ Each case owns its own root, so parallel cases never share a file.
    //◇ As OwnedEvidenceRoot: anything left here also fails the acceptance run's before/after hash of out-x\bin.
    internal sealed class OwnedSettingsRoot : IDisposable
    {
        private readonly OwnedRoot _root;

        internal OwnedSettingsRoot()
        {
            _root = new OwnedRoot("settings-", "settings");
        }

        internal string Path { get { return _root.Path; } }

        internal string File(string name) { return System.IO.Path.Combine(Path, name); }

        internal string Write(string name, byte[] bytes)
        {
            string file = File(name);
            System.IO.File.WriteAllBytes(file, bytes);
            return file;
        }

        //◆ A successful exclusive open establishes that no earlier file handle remains.
        internal void RequireExclusiveOpen(string file)
        {
            using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
        }

        //◆ a sparse file whose declared length is `length` with no allocated data.
        internal string WriteSparse(string name, long length)
        {
            return _root.WriteSparse(name, length);
        }

        public void Dispose()
        {
            _root.Dispose();
        }
    }
}
