//◆ Scope: Propose automation outcome from accepted command and lifecycle facts without I/O.
//◆ Best-known arts: functional core; one policy owner for live and recovered outcome.
//◇ Minimal sufficiency: one pure live/recovery policy; Record only latches its first terminal.

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public interface IExecutionOutcomeRules
    {
        //◆ Invariant:    Apply each confirmed command transition once to the constant summary. An exact Existing or
        //◆               Uncertain answer cannot apply it again.
        //◆ Precondition: Previous and accepted name the same exact command.
        CommandOutcomeSummary ObserveAccepted(CommandOutcomeSummary prior, OutcomeCommand previous,
            OutcomeCommand accepted);
        //◆ Invariant:    Evidence degradation cannot elect automation failure.
        //◆ Duty:
        //◆   Actor:      The later writer.
        //◆   Do:         Propose a recovered outcome only after verified live ownership ends.
        //◆ Duty:
        //◆   Actor:      The caller.
        //◆   Do:         Freeze the first pending decision, resubmit it unchanged on storage retry, and apply
        //◆               NextCommands once after the exact append is confirmed.
        //◆ BoundInference:
        //◆   From:       PriorCommand and SessionEndCommand.
        //◆   Warrants:   They are exact compact probes, never a sequence-only or inferred session match.
        //◆               During a pending command, PriorCommand is that command’s own prior accepted state or
        //◆               null. During ending it is the selected final or attributed probe, and SessionEndCommand
        //◆               is the remembered successful end probe.
        ExecutionDecision Propose(OutcomeFacts facts, OutcomeCommand pendingCommand, LifecycleFact pendingLifecycle);
        //◆ BoundInference:
        //◆   From:       One accepted Commands fact.
        //◆   Warrants:   The shared policy projection preserves its stage, classification, intent, original
        //◆               uncertainty, session and observation, and infers no issuance, result, session or
        //◆               observation. A missing admission reference or authored meaning yields null and
        //◆               contributes no accepted state.
        OutcomeCommand ProjectAccepted(CommandFact fact);
    }
}
