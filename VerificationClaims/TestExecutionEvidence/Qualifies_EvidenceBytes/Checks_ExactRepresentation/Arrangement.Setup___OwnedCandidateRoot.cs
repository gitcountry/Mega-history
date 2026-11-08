//◆ Owns an isolated candidate directory and reports refused teardown deletion.
//◆ Best-known arts: per-case filesystem isolation; fail-visible cleanup.
//◇ Minimal sufficiency: removes only its own root, never a shared deployment tree.
using System;
using System.IO;
using Mega.Tests.TestFacilities.Controls_OwnedRoots;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    //◇ As OwnedEvidenceRoot: anything left here also fails the acceptance run's before/after hash of out-x\bin.
    internal sealed class OwnedCandidateRoot : IDisposable
    {
        private readonly OwnedRoot _root;

        internal OwnedCandidateRoot()
        {
            _root = new OwnedRoot("candidates-", "candidate");
        }

        internal string Path { get { return _root.Path; } }

        //◆ the beside-the-root sibling whose name extends the root's, for the prefix-containment case;
        //◆  created under the same isolated output and removed with this root.
        internal string Sibling { get { return Path + "x"; } }

        internal string Write(string name, byte[] bytes)
        {
            string file = System.IO.Path.Combine(Path, name);
            File.WriteAllBytes(file, bytes);
            return file;
        }

        //◆ A successful exclusive open establishes that no earlier file handle remains.
        internal void RequireExclusiveOpen(string file)
        {
            using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
        }

        //◆ a sparse file whose declared length is `length` with no allocated data, so a case can offer a
        //◆  multi-gigabyte candidate without writing it.
        internal string WriteSparse(string name, long length)
        {
            return _root.WriteSparse(name, length);
        }

        internal string WriteSibling(string name, byte[] bytes)
        {
            Directory.CreateDirectory(Sibling);
            string file = System.IO.Path.Combine(Sibling, name);
            File.WriteAllBytes(file, bytes);
            return file;
        }

        public void Dispose()
        {
            _root.Remove(Sibling);
            _root.Dispose();
        }
    }
}
