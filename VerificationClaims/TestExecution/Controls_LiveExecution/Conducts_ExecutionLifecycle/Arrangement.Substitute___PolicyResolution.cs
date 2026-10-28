// ◆ A scripted evidence-settings read (IPolicyResolutionRead): one answer per call as the case queues it.
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    // [Constraint] queued answers first, then NoConfiguredCoverage with no digest or terms; Hold parks the call.
    internal sealed class ScriptedPolicy : IPolicyResolutionRead
    {
        private readonly object _gate = new object();
        private readonly CallJournal _journal;
        private readonly Queue<PolicyResolutionResult> _answers = new Queue<PolicyResolutionResult>();
        private readonly List<PolicyResolutionRequest> _requests = new List<PolicyResolutionRequest>();

        internal ScriptedPolicy(CallJournal journal) { _journal = journal; }

        internal Hold Hold { get; set; }
        internal PolicyResolutionRequest[] Requests { get { lock (_gate) return _requests.ToArray(); } }

        internal void Queue(params PolicyResolutionResult[] answers)
        {
            lock (_gate) foreach (PolicyResolutionResult answer in answers) _answers.Enqueue(answer);
        }

        internal static PolicyResolutionResult Resolved()
        {
            var terms = new PolicyTerms(EvidenceSettingsSchema.Current, ImmutableArray<EvidenceObligation>.Empty, null, null, null);
            return new PolicyResolutionResult(PolicyResolutionStatus.Resolved, "sha256-terms", terms, InvalidSettingsReason.None);
        }

        public PolicyResolutionResult ResolvePolicy(PolicyResolutionRequest request, CancellationToken cancellation)
        {
            _journal.Add("ResolvePolicy");
            lock (_gate) _requests.Add(request);
            Hold hold = Hold;
            if (hold != null) hold.Pass();
            lock (_gate)
            {
                if (_answers.Count > 0) return _answers.Dequeue();
            }
            return new PolicyResolutionResult(PolicyResolutionStatus.NoConfiguredCoverage, null, null, InvalidSettingsReason.None);
        }
    }
}
