// ◆ IEffectAuthorization for the contained-browser scenarios, where the execution record is not a contributing owner:
//   every request is recorded and answered FreshIssued; never evidence about the record or its authorization gate.
using System.Collections.Generic;
using System.Threading;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.Tests.CooperationGuarantees
{
    // [Constraint] FreshIssued with the attempt's EffectIssuance (its revision is the request's ordinal) for every
    //   request; the requests stay readable in order.
    internal sealed class IssuingAuthorization : IEffectAuthorization
    {
        private readonly object _gate = new object();
        private readonly List<IssueRequest> _requests = new List<IssueRequest>();

        internal IssueRequest[] Requests()
        {
            lock (_gate) return _requests.ToArray();
        }

        public IssueResult AuthorizeEffect(IssueRequest request, CancellationToken cancellation)
        {
            int revision;
            lock (_gate)
            {
                _requests.Add(request);
                revision = _requests.Count;
            }
            return new IssueResult(IssueStatus.FreshIssued, new EffectIssuance(request.AttemptId, request.Reason, request.Justification, revision), null, RefusalExplanation.None);
        }
    }
}
