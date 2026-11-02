//◆ Forwards real candidate reads or supplies a selected answer, then stimulates after return.
//◆ Best-known arts: observational decorator; explicit fault injection.
//◇ Minimal sufficiency: records calls without changing real returned bytes.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    //◆ the stimulus only moves logical time or cancels after the read returned; it never chooses the
    //◆  read's answer, so a case places a lapse or a withdrawal exactly between the read and the next step.
    internal sealed class ForwardingCandidateBytes : ICandidateBytes
    {
        private readonly ICandidateBytes _real;
        private readonly CandidateRead _scripted;

        internal ForwardingCandidateBytes(ICandidateBytes real) { _real = real; }

        internal ForwardingCandidateBytes(CandidateRead scripted) { _scripted = scripted; }

        internal Action AfterRead { get; set; }
        internal int Calls { get; private set; }
        internal long LastCeiling { get; private set; }
        internal MonotonicCut LastCut { get; private set; }

        public CandidateRead Read(CandidateSource source, long byteCeiling, MonotonicCut cut, CancellationToken cancellation)
        {
            Calls++;
            LastCeiling = byteCeiling;
            LastCut = cut;
            CandidateRead read = _real != null ? _real.Read(source, byteCeiling, cut, cancellation) : _scripted;
            if (AfterRead != null) AfterRead();
            return read;
        }
    }
}
