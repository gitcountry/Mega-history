//◆ Test-data specimen: a deliberately illegal reach into a unit-internal Port. It is never compiled and no control
//◆ runs it, so it proves nothing about that reach.
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation;
namespace Specimen
{
    internal static class IllegalReach
    {
        internal static ICandidateBytes Take() { return null; }
    }
}
