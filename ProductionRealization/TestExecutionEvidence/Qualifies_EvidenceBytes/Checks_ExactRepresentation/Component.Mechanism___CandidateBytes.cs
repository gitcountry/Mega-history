// ◆ Scoped bounded local-file or inline read; decides nothing. Each call owns the file handle and buffer it opens and
//   closes them itself; a read still acting when the cut lapses keeps them inside this Mechanism until it returns, then
//   closes them. No handle crosses the port.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal sealed class CandidateBytes : ICandidateBytes
    {
        internal CandidateBytes(string allowedRoot, TimeProvider time) { throw new NotImplementedException(); }
        public CandidateRead Read(CandidateSource source, long byteCeiling, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
