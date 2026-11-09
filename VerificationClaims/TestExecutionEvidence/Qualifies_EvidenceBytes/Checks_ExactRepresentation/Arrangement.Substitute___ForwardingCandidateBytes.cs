//◆ Scope: Forwards real candidate reads or supplies a selected answer, then stimulates after return.
//◆ Best-known arts: observational decorator; explicit fault injection.
//◇ Minimal sufficiency: records calls without changing real returned bytes.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Invoke the stimulus after the read outcome is fixed.
    //◇   Because:    The case can change logical time or cancel between the read and the next protocol step.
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

        public CandidateRead Read(string locator, long byteCeiling, MonotonicCut cut, CancellationToken cancellation)
        {
            Calls++;
            LastCeiling = byteCeiling;
            LastCut = cut;
            CandidateRead read = _real != null ? _real.Read(locator, byteCeiling, cut, cancellation) : _scripted;
            if (AfterRead != null) AfterRead();
            return read;
        }
    }
}
