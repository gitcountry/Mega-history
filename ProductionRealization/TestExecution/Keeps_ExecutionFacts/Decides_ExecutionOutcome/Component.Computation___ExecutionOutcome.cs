//◆ Decide the same automation outcome for live ending and verified recovery from accepted passive facts.
//◆ Best-known arts: functional core; explicit causality; one policy owner.
//◇ Minimal sufficiency: one pure rule replaces duplicate live and recovery terminal classification.
namespace Mega.TestExecution.Keeps_ExecutionFacts.Decides_ExecutionOutcome
{
    internal sealed class ExecutionOutcome : IExecutionOutcomeRules
    {
        public CommandOutcomeSummary ObserveAccepted(CommandOutcomeSummary prior, OutcomeCommand previous,
            OutcomeCommand accepted)
        { throw new System.NotImplementedException(); }
        public ExecutionDecision Propose(OutcomeFacts facts,
            OutcomeCommand pendingCommand,
            LifecycleFact pendingLifecycle)
        { throw new System.NotImplementedException(); }

        public bool HasSupportedFailure(OutcomeFacts facts)
        { throw new System.NotImplementedException(); }
    }
}
