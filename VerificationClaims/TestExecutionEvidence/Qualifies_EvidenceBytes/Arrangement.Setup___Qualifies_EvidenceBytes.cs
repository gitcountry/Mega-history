//◆ Scope:        Composes the public byte-qualification box over the case's root and clock.
//◆ Best-known arts: composition-root testing; explicit dependencies.
//◇ Minimal sufficiency: the case owns its input location and timing.
using System;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes
{
    //◆ Duty:
    //◆   Actor:      Each case that creates an evidence box.
    //◆   Do:         Retire its own box through the public retirement offer before it ends.
    internal static class QualifiesEvidenceBytesSetup
    {
        internal static EvidenceBytesOffer Compose(string allowedCandidateRoot, TimeProvider time)
        {
            return EvidenceBytesBox.Create(new EvidenceBytesOptions(allowedCandidateRoot, time), EvidenceBytesBox.CreateJpegRules());
        }
    }
}
