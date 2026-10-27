// ◆ Real inventory intake with one fault stimulus: after the first established resource registration, arm the next
//   clock read, which Capture's next start step performs in the sampler. Every request and answer otherwise passes
//   unchanged to the real inventory; no record, sample, gap or retirement is fabricated here.
using System.Threading;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    internal sealed class SeriesRegistrationIntake : IEvidenceIntake
    {
        private readonly IEvidenceIntake _actual;
        private readonly SeriesStartClock _clock;
        private int _armed;

        internal SeriesRegistrationIntake(IEvidenceIntake actual, SeriesStartClock clock) { _actual = actual; _clock = clock; }

        public ProducerAnswer RegisterProducer(RegisterProducerRequest request, CancellationToken cancellation)
        {
            ProducerAnswer answer = _actual.RegisterProducer(request, cancellation);
            if (request.Producer.Source == EvidenceSourceKind.ResourceSeries && answer != null
                && (answer.Status == ProducerStatus.Registered || answer.Status == ProducerStatus.Existing)
                && Interlocked.Exchange(ref _armed, 1) == 0) _clock.FailNextTimestamp();
            return answer;
        }
        public ProducerAnswer RetireProducer(RetireProducerRequest request, CancellationToken cancellation) { return _actual.RetireProducer(request, cancellation); }
        public AcceptAnswer AcceptCandidate(CandidateRequest request, CancellationToken cancellation) { return _actual.AcceptCandidate(request, cancellation); }
        public GapAnswer RecordGap(GapRequest request, CancellationToken cancellation) { return _actual.RecordGap(request, cancellation); }
        public SamplesAnswer RecordSamples(SamplesRequest request, CancellationToken cancellation) { return _actual.RecordSamples(request, cancellation); }
    }
}
