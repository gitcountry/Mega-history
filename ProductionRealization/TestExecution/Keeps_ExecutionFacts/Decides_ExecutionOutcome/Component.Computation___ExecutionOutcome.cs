//◆ Scope: Decide the same automation outcome for live ending and verified recovery from accepted passive facts.
//◆ Best-known arts: functional core; explicit causality; one policy owner.
//◇ Minimal sufficiency: one pure rule replaces duplicate live and recovery terminal classification.
namespace Mega.TestExecution.Keeps_ExecutionFacts.Decides_ExecutionOutcome
{
    internal sealed class ExecutionOutcome : IExecutionOutcomeRules
    {
        public CommandOutcomeSummary ObserveAccepted(CommandOutcomeSummary prior, OutcomeCommand previous,
            OutcomeCommand accepted)
        {
            if (SameTransition(previous, accepted))
                return prior;

            bool wasUnresolved = IsUnresolvedWithoutProviderLoss(previous);
            bool isUnresolved = IsUnresolvedWithoutProviderLoss(accepted);
            int unresolved = prior.UnresolvedWithoutProviderLossCount;
            if (isUnresolved && !wasUnresolved)
                unresolved++;
            else if (!isUnresolved && wasUnresolved)
                unresolved--;

            int softFailureCount = prior.SoftFailureCount;
            bool supportedFailure = prior.SupportedFailure;
            if (accepted.Stage == CommandStage.Completed && IsFailureResult(accepted))
            {
                supportedFailure = true;
                if (accepted.Classification == EffectiveClassification.ContinuationPermitted)
                    softFailureCount++;
            }

            return new CommandOutcomeSummary(softFailureCount, supportedFailure, unresolved);
        }

        public ExecutionDecision Propose(OutcomeFacts facts,
            OutcomeCommand pendingCommand,
            LifecycleFact pendingLifecycle)
        {
            //◆ Invariant:    A late result contributes once within the accepted admission frontier. A result above that
            //◆               frontier leaves the summary unchanged.
            CommandOutcomeSummary effective = pendingCommand != null && (facts.AcceptedTerminal == null
                    || pendingCommand.Command.Sequence <= facts.AcceptedTerminal.AdmittedThroughSequence)
                ? ObserveAccepted(facts.Commands, facts.PriorCommand, pendingCommand)
                : facts.Commands;

            if (facts.AcceptedTerminal != null)
                return new ExecutionDecision(ContinuationKind.Stop, effective,
                    new TerminalProposal(facts.AcceptedTerminal.Outcome, facts.AcceptedTerminal.AdmittedThroughSequence,
                        facts.AcceptedTerminal.Observed, facts.AcceptedTerminal.Basis));

            if (pendingCommand != null)
            {
                TerminalBasis commandBasis = CommandBasis(pendingCommand);
                if (pendingCommand.Classification == EffectiveClassification.Blocking
                    && IsFailureResult(pendingCommand))
                    return Terminal(TerminalOutcome.Failed, effective, commandBasis, pendingCommand.Observed, facts);

                if (effective.SoftFailureCount > facts.SoftFailureMaximum)
                    return Terminal(TerminalOutcome.Failed, effective, commandBasis, pendingCommand.Observed, facts);

                return new ExecutionDecision(ContinuationKind.Continue, effective, null);
            }

            if (pendingLifecycle == null)
                return new ExecutionDecision(ContinuationKind.Continue, effective, null);

            TerminalBasis lifecycleBasis = LifecycleBasis(pendingLifecycle);
            switch (pendingLifecycle.Kind)
            {
                case LifecycleFactKind.Deadline:
                    return Terminal(TerminalOutcome.Failed, effective, lifecycleBasis, pendingLifecycle.Observed, facts);

                case LifecycleFactKind.NormalEnd:
                    if (effective.SupportedFailure)
                        return Terminal(TerminalOutcome.Failed, effective, lifecycleBasis, pendingLifecycle.Observed, facts);
                    //◆ Invariant:    A later command's healthy state cannot clear an older unresolved delivery or
                    //◆               completion from the aggregate.
                    if (effective.UnresolvedWithoutProviderLossCount > 0
                        || HasUnresolvedDelivery(facts.PriorCommand) || HasUnresolvedDelivery(facts.SessionEndCommand))
                        return Terminal(TerminalOutcome.Failed, effective, lifecycleBasis, pendingLifecycle.Observed, facts);
                    if (HasProviderLoss(facts.PriorCommand) || HasProviderLoss(facts.SessionEndCommand))
                        return Terminal(TerminalOutcome.Interrupted, effective, lifecycleBasis, pendingLifecycle.Observed, facts);
                    return Terminal(TerminalOutcome.Succeeded, effective, lifecycleBasis, pendingLifecycle.Observed, facts);

                case LifecycleFactKind.LiveOwnershipEnded:
                case LifecycleFactKind.RunnerLost:
                    return Terminal(
                        effective.SupportedFailure ? TerminalOutcome.Failed : TerminalOutcome.Interrupted,
                        effective, lifecycleBasis, pendingLifecycle.Observed, facts);

                default:
                    return new ExecutionDecision(ContinuationKind.Continue, effective, null);
            }
        }

        //◆ Invariant:    A completed fact uses result observations, an uncertain fact uses its retained observations,
        //◆               and an admitted fact carries only its admission time.
        public OutcomeCommand ProjectAccepted(CommandFact fact)
        {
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

        private static ExecutionDecision Terminal(TerminalOutcome outcome, CommandOutcomeSummary effective,
            TerminalBasis basis, Mega.SharedPrimitives.Derives_ObservationTiming.ObservationTime observed,
            OutcomeFacts facts)
        {
            return new ExecutionDecision(ContinuationKind.Stop, effective,
                new TerminalProposal(outcome, facts.AdmittedThroughSequence, observed, basis));
        }

        private static TerminalBasis CommandBasis(OutcomeCommand command)
        { return new TerminalBasis(BasisKind.Command, command.Command.AdmissionId); }

        private static TerminalBasis LifecycleBasis(LifecycleFact fact)
        { return new TerminalBasis(BasisKind.Lifecycle, fact.Identity); }

        private static bool SameTransition(OutcomeCommand previous, OutcomeCommand accepted)
        {
            return previous != null && accepted != null
                && previous.Classification == accepted.Classification
                && previous.Stage == accepted.Stage
                && previous.Result == accepted.Result
                && previous.Uncertainty == accepted.Uncertainty;
        }

        private static bool IsFailureResult(OutcomeCommand command)
        {
            if (command.Result == ObjectiveResultKind.WaitExpired)
                return command.Classification != EffectiveClassification.Neutral;
            return command.Result == ObjectiveResultKind.Failed || command.Result == ObjectiveResultKind.Unobservable;
        }

        private static bool IsUnresolvedWithoutProviderLoss(OutcomeCommand command)
        {
            return command != null && command.Stage == CommandStage.Uncertain
                && (command.Uncertainty == UncertaintyKind.DeliveryUnconfirmed
                    || command.Uncertainty == UncertaintyKind.CompletionUnobserved);
        }

        private static bool HasUnresolvedDelivery(OutcomeCommand command)
        { return IsUnresolvedWithoutProviderLoss(command); }

        private static bool HasProviderLoss(OutcomeCommand command)
        { return command != null && command.Uncertainty == UncertaintyKind.ProviderLost; }
    }
}
