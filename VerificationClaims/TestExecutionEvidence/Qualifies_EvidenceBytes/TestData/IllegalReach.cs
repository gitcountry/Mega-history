//◆ Scope: Deliberate unit-internal Port reach. The guard reads this comment, and no test compiles the specimen.
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation;
namespace Specimen
{
    internal static class IllegalReach
    {
        internal static ICandidateBytes Take() { return null; }
    }
}
