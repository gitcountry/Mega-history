// ◆ Case-owned observation immediately after the actual handoff commit; every product answer is forwarded unchanged.
using System.Threading;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.Tests.CooperationGuarantees
{
    internal sealed class PendingHandoffObservation : IEvidenceFinalization
    {
        private readonly IEvidenceFinalization _actual;
        private readonly IEvidenceRead _reader;
        private readonly PendingJobAttributionCase _case;
        internal PendingHandoffObservation(IEvidenceFinalization actual, IEvidenceRead reader, PendingJobAttributionCase owner)
        { _actual = actual; _reader = reader; _case = owner; }
        public HandoffAnswer BindHandoff(HandoffRequest request, CancellationToken cancellation)
        {
            HandoffAnswer answer = _actual.BindHandoff(request, cancellation);
            _case.ObserveHandoff(_reader, request, answer);
            return answer;
        }
        public SealAnswer SealEvidenceSource(SealRequest request, CancellationToken cancellation)
        { return _actual.SealEvidenceSource(request, cancellation); }
        public CleanupAnswer RecordCleanup(CleanupRequest request, CancellationToken cancellation)
        { return _actual.RecordCleanup(request, cancellation); }
    }
}
