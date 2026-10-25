// ◆ Composes this box through its public factory over a candidate root and a clock the case owns.
using System;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes
{
    // [Constraint] every case gets a fresh box: nothing is shared between cases, and each case retires its own box
    //   through the offered retirement before it ends.
    internal static class QualifiesEvidenceBytesSetup
    {
        internal static EvidenceBytesOffer Compose(string allowedCandidateRoot, TimeProvider time)
        {
            return EvidenceBytesBox.Create(new EvidenceBytesOptions(allowedCandidateRoot, time));
        }
    }
}
