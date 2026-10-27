// ◆ C23's transparent inventory-intake journal; producer fences and their exact final gaps remain real.
using System.Threading;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.Tests.CooperationGuarantees
{
    internal sealed class PendingInventoryObservation : IEvidenceIntake
    {
        private readonly IEvidenceIntake _inner;
        private readonly PendingJobAttributionCase _owner;
        internal PendingInventoryObservation(IEvidenceIntake inner, PendingJobAttributionCase owner) { _inner = inner; _owner = owner; }
        public ProducerAnswer RegisterProducer(RegisterProducerRequest request, CancellationToken cancellation) { return _inner.RegisterProducer(request, cancellation); }
        public AcceptAnswer AcceptCandidate(CandidateRequest request, CancellationToken cancellation) { _owner.NoteCandidate(); return _inner.AcceptCandidate(request, cancellation); }
        public GapAnswer RecordGap(GapRequest request, CancellationToken cancellation) { return _inner.RecordGap(request, cancellation); }
        public SamplesAnswer RecordSamples(SamplesRequest request, CancellationToken cancellation) { return _inner.RecordSamples(request, cancellation); }
        public ProducerAnswer RetireProducer(RetireProducerRequest request, CancellationToken cancellation)
        {
            _owner.BeforeProducerFence(request);
            ProducerAnswer answer = _inner.RetireProducer(request, cancellation);
            _owner.AfterProducerFence(request, answer);
            return answer;
        }
    }
}
