//◆ Scope:        Record issuance, script standing and compare actual binding with admitted meaning.
//◆ Best-known arts: recording test double; semantic argument checking.
//◇ Minimal sufficiency: One scripted authorization port avoids durable issuance setup.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Invariant:    The scripted Unit port refuses a mismatched binding. Only FreshIssued and ExistingIssuance return
    //◆               the candidate effect identity.
    internal sealed class ScriptedEffectAuthorization : IEffectAuthorization
    {
        private readonly object _gate = new object();
        private readonly List<RecordedEffectIssue> _requests = new List<RecordedEffectIssue>();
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
            return meaning.Binding == null || actual.Binding == null
                || !string.Equals(meaning.Binding.Root.Identity, actual.Binding.Root.Identity, StringComparison.Ordinal)
                || !string.Equals(meaning.Binding.ExecutionId, actual.Binding.ExecutionId, StringComparison.Ordinal)
                || !string.Equals(meaning.Binding.ActivationId, actual.Binding.ActivationId, StringComparison.Ordinal)
                || !string.Equals(meaning.SessionId, actual.SessionId, StringComparison.Ordinal)
                || !string.Equals(meaning.AuthoredTarget, actual.AuthoredTarget, StringComparison.Ordinal)
                || !string.Equals(meaning.ProtectedInputDigest, actual.ProtectedInputDigest, StringComparison.Ordinal);
        }

        internal RecordedEffectIssue[] Requests()
        {
            lock (_gate) return _requests.ToArray();
        }

        public IssueAnswer Issue(CommandReference command, OperationBinding operation, string attemptId,
            EffectReason reason, string justification,
            MonotonicCut cut, CancellationToken cancellation)
        {
            int revision;
            lock (_gate)
            {
                _requests.Add(new RecordedEffectIssue(command, operation, attemptId, reason, justification, cut));
                revision = _requests.Count;
            }
            if (Mismatched(operation))
                return new IssueAnswer(IssueStatus.Refused, null, null,
                    new FactWriteAnswer(FactWriteStatus.Refused, RecordFault.Invalid, null));
            IssueStatus answer = Answer;
            EffectIssuance issued = answer == IssueStatus.FreshIssued || answer == IssueStatus.ExistingIssuance
                ? new EffectIssuance(attemptId, reason, justification, revision) : null;
            return new IssueAnswer(answer, issued, null, null);
        }
    }
}
