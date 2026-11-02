//◆ Qualifies one candidate snapshot using exact binding, grammar and decoder facts.
//◆ Best-known arts: policy-mechanism separation; fail-closed validation.
//◇ Minimal sufficiency: one snapshot per request; no cached qualification.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    //◆ Protocol: QualifyRepresentation, in order:
    //◆  1 once retiring, Unavailable without reading or decoding;
    //◆  2 RequestShape for the request's own kind: its refusal is answered before anything is read or allocated;
    //◆  3 no Source: Unavailable, never an empty candidate;
    //◆  4 one read of at most Bounds.MaxBytes under the request's original cut (the Mechanism admits each step);
    //◆  5 that one snapshot goes to Mp4Structure or, for Jpeg, shared framing and JpegFacts.BeforeDecode
    //◆    first, then, only when it refuses nothing and the cut and cancellation still allow, one decode of exactly
    //◆    those bytes, and JpegFacts.Decide over the facts;
    //◆  6 the answer is decided elapsed first after the last step returned: a lapsed cut is Expired, else a withdrawn
    //◆    caller is Cancelled, else the rule's answer. A completed read or decode never turns Expired or Cancelled
    //◆    into a qualification or a defect.
    internal sealed class RepresentationQualification : IRepresentationQualification, IQualificationRetirement
    {
        private readonly ICandidateBytes _candidates;
        private readonly IDecodedImage _images;
        private readonly IJpegFramingRules _jpeg;
        private readonly TimeProvider _time;
        private volatile bool _retiring;

        internal RepresentationQualification(ICandidateBytes candidates, IDecodedImage images, IJpegFramingRules jpeg, TimeProvider time)
        {
            _candidates = candidates;
            _images = images;
            _jpeg = jpeg;
            _time = time;
        }

        public QualificationResult QualifyRepresentation(QualificationRequest request, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (_retiring) return QualificationAnswer.Unestablished(QualificationStatus.Unavailable, QualificationRefusal.None);
            QualificationResult refused = RequestShape.Check(request, request.Kind);
            if (refused != null) return refused;
            MonotonicCut cut = request.Cut;
            if (request.Source == null) return Final(cut, cancellation, QualificationAnswer.Unestablished(QualificationStatus.Unavailable, QualificationRefusal.None));
            CandidateRead read = _candidates.Read(request.Source, request.Bounds.MaxBytes, cut, cancellation);
            QualificationResult answer;
            switch (request.Kind)
            {
                case RepresentationKind.Mp4:
                    answer = Mp4Structure.Decide(read, request);
                    break;
                default:
                    answer = Jpeg(read, request, cancellation);
                    break;
            }
            return Final(cut, cancellation, answer);
        }

        //◆ Protocol: mark retiring (a later QualifyRepresentation answers Unavailable without decoding),
        //◆  then ask the decoder it received: Retired gives Retired, Owed gives Owed, Expired gives Expired. The
        //◆  physical tail stays on DecodedImage's own thread; nothing here waits beyond the cut.
        public QualificationRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            _retiring = true;
            DecodeRetirement retirement = _images.Retire(cut, cancellation);
            if (retirement == DecodeRetirement.Retired) return QualificationRetirement.Retired;
            if (retirement == DecodeRetirement.Owed) return QualificationRetirement.Owed;
            return QualificationRetirement.Expired;
        }

        private QualificationResult Jpeg(CandidateRead read, QualificationRequest request, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }

        private QualificationResult Final(MonotonicCut cut, CancellationToken cancellation, QualificationResult answer)
        {
            CutEnd end = Ended(cut, cancellation);
            if (end == CutEnd.Expired) return QualificationAnswer.Unestablished(QualificationStatus.Expired, QualificationRefusal.None);
            if (end == CutEnd.Withdrawn) return QualificationAnswer.Unestablished(QualificationStatus.Cancelled, QualificationRefusal.None);
            return answer;
        }

        private CutEnd Ended(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }
    }
}
