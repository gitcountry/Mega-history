//◆ Decide the same automation outcome for live ending and verified recovery from accepted passive facts.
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
            //◆ A late result for a command already inside the accepted frontier is a real, previously-admitted
            //◆ transition and is counted once; a result above the frontier was never admitted, so it is not a
            //◆ new counted command and leaves the summary exactly as already accepted.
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
                    //◆ An older command's unresolved delivery/completion persists in the aggregate across a
                    //◆ later distinct command's own healthy state; the two selected probes alone can miss it.
                    if (effective.UnresolvedWithoutProviderLossCount > 0
                        || HasUnresolvedDelivery(facts.PriorCommand) || HasUnresolvedDelivery(facts.SessionEndCommand))
                        return Terminal(TerminalOutcome.Failed, effective, lifecycleBasis, pendingLifecycle.Observed, facts);
                    if (HasProviderLoss(facts.PriorCommand) || HasProviderLoss(facts.SessionEndCommand))
                        return Terminal(TerminalOutcome.Interrupted, effective, lifecycleBasis, pendingLifecycle.Observed, facts);
                    return Terminal(TerminalOutcome.Succeeded, effective, lifecycleBasis, pendingLifecycle.Observed, facts);

                case LifecycleFactKind.LiveOwnershipEnded:
                    return Terminal(
                        effective.SupportedFailure ? TerminalOutcome.Failed : TerminalOutcome.Interrupted,
                        effective, lifecycleBasis, pendingLifecycle.Observed, facts);

                default:
                    return new ExecutionDecision(ContinuationKind.Continue, effective, null);
            }
        }

        //◆ This policy's own projection of one accepted Commands fact, shared by the live owner and the later
        //◆  writer so neither derives a second view of the same accepted state.
        //◆ A completed fact's observations come with its result, an uncertain fact's from its own retained
        //◆  observations, and an admitted fact has only its admission time. The original uncertainty,
        //◆  classification, intent, session and observation are carried through unchanged.
        //◆ Null when there is no accepted admission reference or authored meaning to project from; no intent,
        //◆  classification or time is substituted for a missing one.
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

        public bool HasSupportedFailure(OutcomeFacts facts)
        { return facts.Commands.SupportedFailure; }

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
