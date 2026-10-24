// ◆ Meaning: Test-data specimen (deliberately illegal reach into a unit-internal Port). Input only: it is never compiled.
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation;
namespace Specimen
{
    internal static class IllegalReach
    {
        internal static ICandidateBytes Take() { return null; }
    }
}
