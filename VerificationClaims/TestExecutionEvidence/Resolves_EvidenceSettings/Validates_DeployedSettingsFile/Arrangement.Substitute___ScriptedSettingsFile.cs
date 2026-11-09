//◆ Scope:        Returns one settings snapshot, records its cut/token and stimulates after the read returns.
//◆ Best-known arts: coherent file-port substitute; post-return fault injection.
//◇ Minimal sufficiency: no file I/O or deployment simulation.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile;

namespace Mega.Tests.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile
{
    //◆ Invariant:    The stimulus advances time or cancels after the selected read result without changing that result.
    internal sealed class ScriptedSettingsFile : ISettingsFile
    {
        private readonly SettingsSnapshot _snapshot;

        internal ScriptedSettingsFile(SettingsSnapshot snapshot) { _snapshot = snapshot; }

        internal Action AfterRead { get; set; }
        internal int Reads { get; private set; }
        internal MonotonicCut LastCut { get; private set; }
        internal CancellationToken LastToken { get; private set; }

        public SettingsSnapshot Read(MonotonicCut cut, CancellationToken cancellation)
        {
            Reads++;
            LastCut = cut;
            LastToken = cancellation;
            if (AfterRead != null) AfterRead();
            return _snapshot;
        }
    }
}
