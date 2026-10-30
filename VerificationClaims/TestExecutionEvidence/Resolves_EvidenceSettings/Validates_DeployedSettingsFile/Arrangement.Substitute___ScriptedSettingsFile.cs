// ◆ The settings-file port for protocol cases: answers one scripted snapshot, then runs a stimulus after the read
//   returned; records the cut and token it was given.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile;

namespace Mega.Tests.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile
{
    // [Constraint] the stimulus only moves logical time or cancels after the read returned; it never chooses the
    //   read's answer, so a case places a lapse or a withdrawal exactly between the read and the classification.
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
