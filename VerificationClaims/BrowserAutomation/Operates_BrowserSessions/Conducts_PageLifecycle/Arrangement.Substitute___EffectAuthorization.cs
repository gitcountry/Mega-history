// ◆ Scripted IEffectAuthorization for this unit's Protocol cases: records every issuance request and answers the
//   case's scripted status, or compares the actual binding with a scripted admitted meaning.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    // [Constraint] FreshIssued and UncertainIssued carry the attempt's EffectIssuance; every other status carries none.
    //   When an admitted meaning is set for an intent, a request of that intent whose actual binding differs from it
    //   in session id, authored target or digest (ordinal, exact) answers Refused with OperationMismatch, as the
    //   record does; a Unit stand-in, never the real authorization gate.
    internal sealed class ScriptedEffectAuthorization : IEffectAuthorization
    {
        private readonly object _gate = new object();
        private readonly List<IssueRequest> _requests = new List<IssueRequest>();
        private readonly Dictionary<CommandIntent, OperationBinding> _admitted = new Dictionary<CommandIntent, OperationBinding>();

        internal ScriptedEffectAuthorization()
        {
            Answer = IssueStatus.FreshIssued;
        }

        internal IssueStatus Answer { get; set; }

        internal void Admit(OperationBinding meaning)
        {
            lock (_gate) _admitted[meaning.Intent] = meaning;
        }

        private bool Mismatched(OperationBinding actual)
        {
            OperationBinding meaning;
            lock (_gate)
            {
                if (actual == null || !_admitted.TryGetValue(actual.Intent, out meaning)) return false;
            }
            return !string.Equals(meaning.SessionId, actual.SessionId, StringComparison.Ordinal) || !string.Equals(meaning.AuthoredTarget, actual.AuthoredTarget, StringComparison.Ordinal) || !string.Equals(meaning.ProtectedInputDigest, actual.ProtectedInputDigest, StringComparison.Ordinal);
        }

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
            if (Mismatched(request.Actual)) return new IssueResult(IssueStatus.Refused, null, null, RefusalExplanation.OperationMismatch);
            IssueStatus answer = Answer;
            EffectIssuance issued = answer == IssueStatus.FreshIssued || answer == IssueStatus.UncertainIssued ? new EffectIssuance(request.AttemptId, request.Reason, request.Justification, revision) : null;
            return new IssueResult(answer, issued, null, RefusalExplanation.None);
        }
    }
}
