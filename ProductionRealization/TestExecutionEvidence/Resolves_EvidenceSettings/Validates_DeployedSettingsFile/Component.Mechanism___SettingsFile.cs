// ◆ Reads the deployed file as one whole; reports a replacement in progress.
using System;
using System.Threading;
using Mega.Support.Timing;

namespace Mega.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile
{
    internal sealed class SettingsFile : ISettingsFile
    {
        internal SettingsFile(string location, TimeProvider time) { throw new NotImplementedException(); }
        public SettingsSnapshot Read(MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
