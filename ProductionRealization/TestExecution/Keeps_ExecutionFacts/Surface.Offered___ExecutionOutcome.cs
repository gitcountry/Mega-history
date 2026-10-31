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
        //◆ match.
        ExecutionDecision Propose(OutcomeFacts facts, OutcomeCommand pendingCommand, LifecycleFact pendingLifecycle);
        bool HasSupportedFailure(OutcomeFacts facts);
    }
}
