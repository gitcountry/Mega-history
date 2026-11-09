//◆ Scope:        Read one bounded candidate within its allowed physical scope.
//◆ Best-known arts: least authority; exact content binding.
//◇ Minimal sufficiency: no stream escapes and a filename never establishes qualified content.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal interface ICandidateBytes
    {
        CandidateRead Read(string locator, long byteCeiling, MonotonicCut cut, CancellationToken cancellation);
    }

    internal enum CandidateReadStatus { Read, OverBound, Changed, Unavailable, Expired }

    internal sealed class CandidateRead
    {
        internal CandidateRead(CandidateReadStatus status, byte[] bytes, long length) { Status = status; Bytes = bytes; Length = length; }
        internal CandidateReadStatus Status { get; }
        internal byte[] Bytes { get; }
        internal long Length { get; }
    }
}
