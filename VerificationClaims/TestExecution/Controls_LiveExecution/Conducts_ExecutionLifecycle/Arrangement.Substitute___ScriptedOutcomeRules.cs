//◆ Scope: Scripts literal outcome proposals and records the exact facts submitted.
//◆ Best-known arts: scripted collaborator protocol; independent expected values.
//◇ Minimal sufficiency: it proves the commit protocol's inputs and reuse only, never the real decision rule.
using System;
using System.Collections.Generic;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    //◆ Scope:
    //◆   Covers:     Literal Propose answers and a passive accepted-state projection.
    //◆   Excludes:   Policy folding. Folding members throw if reached.
    internal sealed class ScriptedOutcomeRules : IExecutionOutcomeRules
    {
        private readonly Queue<ExecutionDecision> _decisions = new Queue<ExecutionDecision>();

        internal List<ProposalCall> Proposals { get; } = new List<ProposalCall>();
        internal List<CommandFact> Projections { get; } = new List<CommandFact>();
        internal ExecutionDecision StandingDecision { get; set; }

        internal void Script(params ExecutionDecision[] decisions)
        {
            for (int index = 0; index < decisions.Length; index++) _decisions.Enqueue(decisions[index]);
        }

        internal int ScriptRemaining { get { return _decisions.Count; } }

        public CommandOutcomeSummary ObserveAccepted(CommandOutcomeSummary prior, OutcomeCommand previous,
            OutcomeCommand accepted)
        { throw new NotSupportedException("The lifecycle folds no summary itself; Propose is its only entry."); }

        public ExecutionDecision Propose(OutcomeFacts facts, OutcomeCommand pendingCommand,
            LifecycleFact pendingLifecycle)
        {
            Proposals.Add(new ProposalCall(facts, pendingCommand, pendingLifecycle));
            return _decisions.Count > 0 ? _decisions.Dequeue() : StandingDecision;
        }

        //◆ BoundInference:
        //◆   From:       ProjectAccepted on this fake.
        //◆   Warrants:   Accepted fields are mapped without choosing a classification, stage or result. An absent
        //◆               observation uses the admission's own start. Absent admission reference or meaning yields null.
        //◆   LeavesOpen: Real policy or cooperation evidence. Those belong to the separate policy and public
        //◆               cooperation cases.
        public OutcomeCommand ProjectAccepted(CommandFact fact)
        {
            Projections.Add(fact);
            if (fact == null || fact.Admission == null || fact.Admission.Reference == null) return null;
            if (fact.Admission.Meaning == null) return null;
            CommandObservations observations = fact.Result != null ? fact.Result.Observations : fact.Observations;
            return new OutcomeCommand(
                fact.Admission.Reference,
                fact.Admission.Meaning.Intent,
                fact.Admission.Classification,
                fact.Stage,
                fact.Result != null ? fact.Result.Kind : (ObjectiveResultKind?)null,
                fact.Uncertainty,
                observations != null ? observations.Session : null,
                observations != null ? observations.Observed : fact.Admission.Started);
        }
    }

    internal sealed class ProposalCall
    {
        internal ProposalCall(OutcomeFacts facts, OutcomeCommand pendingCommand, LifecycleFact pendingLifecycle)
        { Facts = facts; PendingCommand = pendingCommand; PendingLifecycle = pendingLifecycle; }
        internal OutcomeFacts Facts { get; }
        internal OutcomeCommand PendingCommand { get; }
        internal LifecycleFact PendingLifecycle { get; }
    }
}
