//◆ Owns an isolated deployment directory and reports refused teardown deletion.
//◆ Best-known arts: per-case filesystem isolation; fail-visible cleanup.
//◇ Minimal sufficiency: one local deployment root; no shared installation.
using System;
using System.IO;
using Mega.Tests.TestFacilities.Controls_OwnedRoots;

namespace Mega.Tests.TestExecutionEvidence.Resolves_EvidenceSettings
{
    //◇ As OwnedEvidenceRoot: anything left here also fails the acceptance run's before/after hash of out-x\bin.
    internal sealed class OwnedDeploymentRoot : IDisposable
    {
        private readonly OwnedRoot _root;

        internal OwnedDeploymentRoot()
        {
            _root = new OwnedRoot("deployment-", "deployment");
        }

        internal string Path { get { return _root.Path; } }

        //◆ the settings location every case resolves: a file name inside the owned root.
        internal string Settings { get { return System.IO.Path.Combine(Path, "evidence.settings"); } }

        internal void Deploy(byte[] bytes)
        {
            File.WriteAllBytes(Settings, bytes);
        }

        public void Dispose()
        {
            _root.Dispose();
        }
    }
}
