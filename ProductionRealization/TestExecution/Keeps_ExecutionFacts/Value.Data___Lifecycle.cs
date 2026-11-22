//◆ Scope: Carry lifecycle facts, factual evidence qualification, terminal snapshots and election inputs.
using System;
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public enum LifecycleFactKind { NormalEnd,
            Deadline,
            BoundaryObservation,
            Cleanup,
            Intervention,
            TerminalDelivery,
            Participant,
            LiveOwnershipEnded,
            RunnerLost }

    public enum BoundaryKind { None, Runner, RuntimeHost, PageLifecycle, Chrome, Encoder, SharedVideoWorker }

    public enum BoundaryObservationKind { None,
            Disconnected,
            StopObserved,
            Unknown,
            Ambiguous,
            ProcessIdentityObserved,
            ProcessExitObserved,
            ProcessNotPresent }

    public enum ObservedEffect { None, Observed, Failed, Unknown }

    public enum TerminalDeliveryStanding { None, Delivered, Undeliverable }

    public enum TerminalOutcome { Succeeded, Failed, Interrupted }

    public enum OwnClosureScope { None, Session, Execution }

    public enum BasisKind { Command, Lifecycle }

    public sealed class ParticipantIdentity
    {
        public ParticipantIdentity(
            int pid,
            DateTimeOffset startTime,
            string role)
        {
            Pid = pid;
            StartTime = startTime;
            Role = role;
        }
        public int Pid { get; }
        public DateTimeOffset StartTime { get; }
        public string Role { get; }
    }

    public sealed class LifecycleFact
    {
        public LifecycleFact(
            string identity,
            LifecycleFactKind kind,
            BoundaryKind boundary,
            BoundaryObservationKind observation,
            ObservedEffect effect,
            TerminalDeliveryStanding delivery,
            string participantId,
            ParticipantIdentity participant,
            CommandReference command,
            ObservationTime observed,
            ObservationTime source,
            ObservationTime ownClosureBegan,
            OwnClosureScope closureScope,
            ObservedSession closureTarget,
            ObservedSession session,
            long revision)
        {
            Identity = identity;
            Kind = kind;
            Boundary = boundary;
            Observation = observation;
            Effect = effect;
            Delivery = delivery;
            ParticipantId = participantId;
            Participant = participant;
            Command = command;
            Observed = observed;
            Source = source;
            OwnClosureBegan = ownClosureBegan;
            ClosureScope = closureScope;
            ClosureTarget = closureTarget;
            Session = session;
            Revision = revision;
        }
        public string Identity { get; }
        public LifecycleFactKind Kind { get; }
        public BoundaryKind Boundary { get; }
        public BoundaryObservationKind Observation { get; }
        //◆ Invariant:    On NormalEnd, Failed means an observed response-policy fault in Session; Unknown means its
        //◆               closure was not established. None leaves the existing ending rules unchanged. These facts
        //◆               never replace an earlier accepted terminal or clear an earlier supported failure.
        public ObservedEffect Effect { get; }
        public TerminalDeliveryStanding Delivery { get; }
        public string ParticipantId { get; }
        public ParticipantIdentity Participant { get; }
        //◆ BoundInference:
        //◆   From:       Command.
        //◆   Warrants:   It carries this lifecycle fact's positively observed association. Null leaves attribution
        //◆               unknown and preserves the other observations.
        //◆               It is never a historical absence or a link retrofitted from a later fact.
        public CommandReference Command { get; }
        public ObservationTime Observed { get; }
        public ObservationTime Source { get; }
        public ObservationTime OwnClosureBegan { get; }
        public OwnClosureScope ClosureScope { get; }
        public ObservedSession ClosureTarget { get; }
        public ObservedSession Session { get; }
        public long Revision { get; }

        public static bool IsFailedResponsePolicyEnd(LifecycleFact fact)
        { return fact != null && fact.Kind == LifecycleFactKind.NormalEnd && fact.Effect == ObservedEffect.Failed; }

        //◆ Invariant:    Own closure, identity-only or ambiguous observations, encoder and shared-worker exit cannot
        //◆               establish an original automation loss. This qualifies a fact, not an evidence obligation.
        public static bool IsUnplannedAutomationLoss(LifecycleFact fact)
        {
            return fact != null && fact.Kind == LifecycleFactKind.BoundaryObservation
                && fact.ClosureScope == OwnClosureScope.None && fact.OwnClosureBegan == null
                && (fact.Boundary == BoundaryKind.Runner || fact.Boundary == BoundaryKind.RuntimeHost
                    || fact.Boundary == BoundaryKind.PageLifecycle || fact.Boundary == BoundaryKind.Chrome)
                && (fact.Observation == BoundaryObservationKind.Disconnected
                    || fact.Observation == BoundaryObservationKind.StopObserved
                    || fact.Observation == BoundaryObservationKind.ProcessExitObserved
                    || fact.Observation == BoundaryObservationKind.ProcessNotPresent);
        }
    }

    public sealed class TerminalBasis
    {
        public TerminalBasis(
            BasisKind kind,
            string factId)
        {
            Kind = kind;
            FactId = factId;
        }
        public BasisKind Kind { get; }
        public string FactId { get; }
    }

    public sealed class TerminalSnapshot
    {
        public TerminalSnapshot(
            string identity,
            TerminalOutcome outcome,
            long admittedThroughSequence,
            long revision,
            ObservationTime observed,
            TerminalBasis basis)
        {
            Identity = identity;
            Outcome = outcome;
            AdmittedThroughSequence = admittedThroughSequence;
            Revision = revision;
            Observed = observed;
            Basis = basis;
        }
        public string Identity { get; }
        public TerminalOutcome Outcome { get; }
        public long AdmittedThroughSequence { get; }
        public long Revision { get; }
        public ObservationTime Observed { get; }
        public TerminalBasis Basis { get; }
    }

    public sealed class TerminalProposal
    {
        public TerminalProposal(
            TerminalOutcome outcome,
            long admittedThroughSequence,
            ObservationTime observed,
            TerminalBasis basis)
        {
            Outcome = outcome;
            AdmittedThroughSequence = admittedThroughSequence;
            Observed = observed;
            Basis = basis;
        }
        public TerminalOutcome Outcome { get; }
        public long AdmittedThroughSequence { get; }
        public ObservationTime Observed { get; }
        public TerminalBasis Basis { get; }
    }

    public sealed class CommandOutcomeSummary
    {
        public CommandOutcomeSummary(
            int softFailureCount,
            bool supportedFailure,
            int unresolvedWithoutProviderLossCount)
        {
            SoftFailureCount = softFailureCount;
            SupportedFailure = supportedFailure;
            UnresolvedWithoutProviderLossCount = unresolvedWithoutProviderLossCount;
        }
        public int SoftFailureCount { get; }
        public bool SupportedFailure { get; }
        public int UnresolvedWithoutProviderLossCount { get; }
    }

    public sealed class OutcomeFacts
    {
        public OutcomeFacts(
            CommandOutcomeSummary commands,
            OutcomeCommand priorCommand,
            OutcomeCommand sessionEndCommand,
            TerminalSnapshot acceptedTerminal,
            long admittedThroughSequence,
            int softFailureMaximum)
        {
            Commands = commands;
            PriorCommand = priorCommand;
            SessionEndCommand = sessionEndCommand;
            AcceptedTerminal = acceptedTerminal;
            AdmittedThroughSequence = admittedThroughSequence;
            SoftFailureMaximum = softFailureMaximum;
        }
        public CommandOutcomeSummary Commands { get; }
        public OutcomeCommand PriorCommand { get; }
        public OutcomeCommand SessionEndCommand { get; }
        public TerminalSnapshot AcceptedTerminal { get; }
        public long AdmittedThroughSequence { get; }
        public int SoftFailureMaximum { get; }
    }

    public sealed class OutcomeCommand
    {
        public OutcomeCommand(
            CommandReference command,
            CommandIntent intent,
            EffectiveClassification classification,
            CommandStage stage,
            ObjectiveResultKind? result,
            UncertaintyKind uncertainty,
            ObservedSession session,
            ObservationTime observed)
        {
            Command = command;
            Intent = intent;
            Classification = classification;
            Stage = stage;
            Result = result;
            Uncertainty = uncertainty;
            Session = session;
            Observed = observed;
        }
        public CommandReference Command { get; }
        public CommandIntent Intent { get; }
        public EffectiveClassification Classification { get; }
        public CommandStage Stage { get; }
        public ObjectiveResultKind? Result { get; }
        public UncertaintyKind Uncertainty { get; }
        public ObservedSession Session { get; }
        public ObservationTime Observed { get; }
    }

    public sealed class ExecutionDecision
    {
        public ExecutionDecision(
            ContinuationKind continuation,
            CommandOutcomeSummary nextCommands,
            TerminalProposal terminal)
        {
            Continuation = continuation;
            NextCommands = nextCommands;
            Terminal = terminal;
        }
        public ContinuationKind Continuation { get; }
        public CommandOutcomeSummary NextCommands { get; }
        public TerminalProposal Terminal { get; }
    }
}
