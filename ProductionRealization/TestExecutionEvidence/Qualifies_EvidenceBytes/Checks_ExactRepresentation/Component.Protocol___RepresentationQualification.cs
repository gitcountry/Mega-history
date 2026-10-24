// ◆ Obtains one snapshot of the candidate, sequences decoder facts and grammars, forms the exact result.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal sealed class RepresentationQualification : IRepresentationQualification, IQualificationRetirement
    {
        internal RepresentationQualification(ICandidateBytes candidates, IDecodedImage images, TimeProvider time) { throw new NotImplementedException(); }
        public QualificationResult QualifyRepresentation(QualificationRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }

        // [Constraint] Protocol: mark retiring (a later QualifyRepresentation answers Unavailable without decoding),
        //   then ask the decoder it received: Retired gives Retired, Owed gives Owed, Expired gives Expired. The
        //   physical tail stays on DecodedImage's own thread; nothing here waits beyond the cut.
        public QualificationRetirement Retire(MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
