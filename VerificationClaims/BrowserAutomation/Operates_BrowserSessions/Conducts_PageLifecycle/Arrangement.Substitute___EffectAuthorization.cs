// ◆ Scripted IEffectAuthorization for this unit's Protocol cases: records every issuance request and answers the
//   case's scripted status.
using System.Collections.Generic;
using System.Threading;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    // [Constraint] FreshIssued and UncertainIssued carry the attempt's EffectIssuance; every other status carries none.
    internal sealed class ScriptedEffectAuthorization : IEffectAuthorization
    {
        private readonly object _gate = new object();
        private readonly List<IssueRequest> _requests = new List<IssueRequest>();

        internal ScriptedEffectAuthorization()
        {
            Answer = IssueStatus.FreshIssued;
        }

        internal IssueStatus Answer { get; set; }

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
            IssueStatus answer = Answer;
            EffectIssuance issued = answer == IssueStatus.FreshIssued || answer == IssueStatus.UncertainIssued ? new EffectIssuance(request.AttemptId, request.Reason, request.Justification, revision) : null;
            return new IssueResult(answer, issued, null, RefusalExplanation.None);
        }
    }
}
