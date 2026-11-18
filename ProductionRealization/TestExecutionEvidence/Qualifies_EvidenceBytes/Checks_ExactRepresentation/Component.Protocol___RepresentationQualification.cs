//◆ Scope: Qualifies one candidate snapshot using exact binding, grammar and decoder facts.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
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

        //◆ Invariant:    Every answer carries the receipt its caller presents next: the one the decoder returned,
        //◆               else the one presented. A spent cut therefore never loses a decode this caller submitted.
        public QualificationResult QualifyRepresentation(QualificationRequest request, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            QualificationResult answer = Answered(request, cancellation);
            return answer.Receipt != null ? answer : Carried(answer, request.Receipt);
        }

        private QualificationResult Answered(QualificationRequest request, CancellationToken cancellation)
        {
            if (_retiring) return QualificationAnswer.Unestablished(QualificationStatus.Unavailable, QualificationRefusal.None);
            QualificationResult refused = RequestShape.Check(request);
            if (refused != null) return refused;
            MonotonicCut cut = request.Cut;
            if (request.Locator == null) return Final(cut, cancellation, QualificationAnswer.Unestablished(QualificationStatus.Unavailable, QualificationRefusal.None));
            CandidateRead read = _candidates.Read(request.Locator, request.Bounds.MaxBytes, cut, cancellation);
            return Final(cut, cancellation, Jpeg(read, request, cancellation));
        }

        public QualificationRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            _retiring = true;
            DecodeRetirement retirement = _images.Retire(cut, cancellation);
            if (retirement == DecodeRetirement.Retired) return QualificationRetirement.Retired;
            if (retirement == DecodeRetirement.Owed) return QualificationRetirement.Owed;
            if (retirement == DecodeRetirement.Failed) return QualificationRetirement.Failed;
            return QualificationRetirement.Expired;
        }

        //◆ Duty:
        //◆   When:       The request shape and exact binding admit the read.
        //◆   Actor:      RepresentationQualification.
        //◆   Do:         Submit the bounded byte array to framing. If framing accepts and the original cut and
        //◆               cancellation permit, submit that same array once to native decode.
        //◆ Invariant:    This is the one pre-decode validation boundary of an immutable candidate: the request shape
        //◆               was judged before the read, and the read's exact binding and the framing answer are each
        //◆               judged once here before any decode is submitted.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Share the one byte array with both ports.
        //◇   Because:    Framing only borrows it, and the decoder takes its own copy of the bytes it keeps while
        //◇               native work still acts.
        private QualificationResult Jpeg(CandidateRead read, QualificationRequest request, CancellationToken cancellation)
        {
            QualificationResult unbound = ExactBinding.Check(read, request);
            if (unbound != null) return unbound;
            JpegFrameCheck framing = _jpeg.Inspect(read.Bytes, request.Bounds);
            if (framing.Refusal != QualificationRefusal.None) return QualificationAnswer.Refused(framing.Refusal);
            if (Ended(request.Cut, cancellation) != CutEnd.None)
                return QualificationAnswer.Unestablished(QualificationStatus.Unavailable, QualificationRefusal.None);
            ImageDecodeFacts decoded = _images.Decode(read.Bytes, request.Binding, request.Receipt, request.Cut,
                cancellation);
            return Carried(JpegFacts.Decide(decoded, request), decoded == null ? null : decoded.Receipt);
        }

        //◆ Duty:
        //◆   When:       Classifying a provisional answer after the last admitted step.
        //◆   Actor:      RepresentationQualification.
        //◆   Do:         Check the original cut first, then withdrawal. Return Expired or Cancelled before delivering
        //◆               any qualification or defect the completed step might otherwise establish.
        private QualificationResult Final(MonotonicCut cut, CancellationToken cancellation, QualificationResult answer)
        {
            CutEnd end = Ended(cut, cancellation);
            if (end == CutEnd.Expired) return Carried(QualificationAnswer.Unestablished(QualificationStatus.Expired, QualificationRefusal.None), answer.Receipt);
            if (end == CutEnd.Withdrawn) return Carried(QualificationAnswer.Unestablished(QualificationStatus.Cancelled, QualificationRefusal.None), answer.Receipt);
            return answer;
        }

        private static QualificationResult Carried(QualificationResult answer, QualificationReceipt receipt)
        {
            return new QualificationResult(answer.Status, answer.Refusal, receipt);
        }

        private CutEnd Ended(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }
    }
}
