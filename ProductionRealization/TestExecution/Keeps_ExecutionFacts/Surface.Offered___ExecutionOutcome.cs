//◆ Propose automation outcome from accepted command and lifecycle facts without I/O.
//◆ Best-known arts: functional core; one policy owner for live and recovered outcome.
//◇ Minimal sufficiency: one pure live/recovery policy; Record only latches its first terminal.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public interface IExecutionOutcomeRules
    {
        //◆ One accepted command transition changes the constant summary; exact Existing/Uncertain is not applied twice.
        //◆ Previous/accepted name the same exact command; recovery folds each confirmed revision once, not once per
        //◆ lookup.
        CommandOutcomeSummary ObserveAccepted(CommandOutcomeSummary prior, OutcomeCommand previous,
            OutcomeCommand accepted);
        //◆ Evidence degradation cannot elect automation failure. Recovery proposes only at verified live-ownership end.
        //◆ Freeze the first pending decision; a storage retry resubmits it without calling Propose again.
        //◆ Apply NextCommands once on that exact confirmed append, including a counted late result after terminal.
        //◆ PriorCommand and SessionEndCommand are exact compact probes, never a sequence-only or inferred session
        //◆ match. For a pending command, PriorCommand is that same exact command's own previous accepted
        //◆ state, or null for its first accepted state; it is never the preceding different authored command.
        //◆ For ending, PriorCommand stays the exact selected final/attributed probe and SessionEndCommand
        //◆ stays the exact remembered successful end probe.
        ExecutionDecision Propose(OutcomeFacts facts, OutcomeCommand pendingCommand, LifecycleFact pendingLifecycle);
        bool HasSupportedFailure(OutcomeFacts facts);
        //◆ One accepted Commands fact as this policy's own view of that exact command's accepted state, so a live
        //◆ owner and a later writer fold the same projection instead of each deriving one.
        //◆ Stage, classification and intent come from the accepted fact itself, and its original uncertainty,
        //◆ session and observation time are preserved. Nothing is inferred from a missing issuance, result or
        //◆ observation, and no default is substituted for one.
        //◆ Null when the fact carries no accepted admission reference or authored meaning to project: there is
        //◆ then no accepted state, and the caller folds nothing for it.
        OutcomeCommand ProjectAccepted(CommandFact fact);
    }
}
