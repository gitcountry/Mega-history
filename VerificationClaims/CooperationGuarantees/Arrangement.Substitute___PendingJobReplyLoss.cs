// ◆ One C23 reply is lost only after the real job acceptance and the owner's independent durable witness.
using System.Threading;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.Tests.CooperationGuarantees
{
    internal sealed class PendingJobReplyLoss : IVideoJobs
    {
        private readonly IVideoJobs _inner;
        private readonly PendingJobAttributionCase _owner;
        internal PendingJobReplyLoss(IVideoJobs inner, PendingJobAttributionCase owner) { _inner = inner; _owner = owner; }
        public JobAnswer AcceptVideoWork(JobRequest request, CancellationToken cancellation)
        {
            _owner.BeforeJobAcceptance(request);
            JobAnswer answer = _inner.AcceptVideoWork(request, cancellation);
            if (_owner.EstablishLostReply(request, answer)) return new JobAnswer(AcceptStatus.Refused, null, EvidenceRefusal.Conflict);
            return answer;
        }
        public ProgressAnswer RecordWorkProgress(ProgressRequest request, CancellationToken cancellation) { return _inner.RecordWorkProgress(request, cancellation); }
        public RetireInputsAnswer RetireInputs(RetireInputsRequest request, CancellationToken cancellation) { return _inner.RetireInputs(request, cancellation); }
    }
}
