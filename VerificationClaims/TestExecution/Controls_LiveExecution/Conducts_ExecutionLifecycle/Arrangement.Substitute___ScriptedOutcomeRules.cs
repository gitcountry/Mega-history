//◆ Scripts independent literal outcome proposals and retains the exact facts each proposal received.
//◆ Best-known arts: scripted collaborator protocol; independent expected values.
//◇ Minimal sufficiency: it proves the commit protocol's inputs and reuse only, never the real decision rule.
using System;
using System.Collections.Generic;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    //◆ The real rule lives in Keeps_ExecutionFacts/Decides_ExecutionOutcome and has its own unit facts. Nothing
    //◆ here restates its DECISION, and the lifecycle must reach that only through Propose: the two folding
    //◆ members refuse, so a lifecycle that recomputed a summary or a supported failure itself would fail rather
    //◆ than pass. ProjectAccepted is the one member this double maps instead of refusing, because this owner
    //◆ now genuinely asks the port for it; see that member for why mapping is a substitute, not a second policy.
    internal sealed class ScriptedOutcomeRules : IExecutionOutcomeRules
    {
        private readonly Queue<ExecutionDecision> _decisions = new Queue<ExecutionDecision>();

        internal List<ProposalCall> Proposals { get; } = new List<ProposalCall>();
        //◆ Every fact this unit asked to have projected, in call order, so a case can show the owner asked the
        //◆ policy port rather than computing an accepted state itself.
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

        public bool HasSupportedFailure(OutcomeFacts facts)
        { throw new NotSupportedException("The lifecycle never classifies a supported failure itself."); }

        //◆ A faithful passive mapping of the accepted fact's OWN fields, so these cases can observe what this
        //◆ unit does with a projection without this double inventing one. It reads only what the fact already
        //◆ carries: no classification is decided, no stage or result is chosen, no session or observation time
        //◆ is substituted, and an absent observation falls back to the admission's own Started instant rather
        //◆ than to a manufactured zero. Null when the fact names no accepted admission reference or authored
        //◆ meaning, which is the only case in which there is no accepted state to project.
        //◇ Deliberately a mechanical substitute, not the shared policy: this own-unit home cannot reach the real
        //◇ rule at all (MEGA002 forbids referencing a sibling box's unit or its Composition, MEGA003 forbids
        //◇ ExecutionFactsBox outside an entry, box or cooperation test), so no case below may be read as proving
        //◇ the real shared-policy join. That join is the policy owner's own unit facts plus a public
        //◇ Cooperation claim, both separate from here. Every assertion in these cases states its expected
        //◇ stage, result and observation independently instead of asking this mapping what to expect.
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
