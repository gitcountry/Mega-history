// ◆ One bounded, scoped read of candidate bytes; no stream escapes.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal interface ICandidateBytes
    {
        CandidateRead Read(CandidateSource source, long byteCeiling, MonotonicCut cut, CancellationToken cancellation);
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
