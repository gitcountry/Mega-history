// ◆ Soft counter, N+1 stop, blocking, normal end with unestablished command, necessary-boundary loss and recovery
//   election.
using System;
using System.Globalization;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome
{
    // [Constraint] The necessary-loss, expected-stop and NormalEnd rules are realised here on the IOutcomeRules
    //   Constraints, with one pure prevention definition (Prevented). OnLiveAuthorityEnded is unchanged.
    internal sealed class TerminalElection : IOutcomeRules
    {
        public EndingDecision OnResult(EndingView ending, CommandOutcomeView commands, CommandAdmission admission, ObjectiveResult result, LifecycleSettings settings)
        {
            if (commands.Commands.IsDefault) return Refuse(RefusalExplanation.Invalid, ending.Terminal != null);
            long sequence = admission.Reference.Sequence;
            if (ending.RecordingClosure != null && !IsCompleted(commands, sequence)) return Refuse(RefusalExplanation.RecordingClosed, ending.Terminal != null);
            int prior = PriorSoftFailures(commands, sequence);
            bool failed = result.Kind == ObjectiveResultKind.Failed || result.Kind == ObjectiveResultKind.WaitExpired;
            bool counted = failed && admission.Classification == EffectiveClassification.ContinuationPermitted;
            int count = counted ? prior + 1 : prior;
            if (ending.Terminal != null) return Settled(ContinuationKind.Stop, count);
            if (admission.Classification == EffectiveClassification.Neutral)
            {
                return result.Kind == ObjectiveResultKind.Failed ? ElectFromCommand(ending, admission, result, count) : Settled(ContinuationKind.Continue, count);
            }
            if (!failed) return Settled(ContinuationKind.Continue, count);
            if (!counted || count > settings.SoftFailureMaximum) return ElectFromCommand(ending, admission, result, count);
            return Settled(ContinuationKind.Continue, count);
        }

        public EndingDecision OnLifecycle(EndingView ending, CommandOutcomeView commands, LifecycleFact fact, GrantPurpose purpose)
        {
            if (ending.Events.IsDefault || commands.Commands.IsDefault) return Refuse(RefusalExplanation.Invalid, ending.Terminal != null);
            if (fact.Observation == BoundaryObservationKind.LiveAuthorityEnded) return Refuse(RefusalExplanation.Invalid, ending.Terminal != null);
            int sameIdentity = SameIdentityContent(ending, fact);
            if (sameIdentity == ChangedContent) return Refuse(RefusalExplanation.Conflict, ending.Terminal != null);
            if (sameIdentity == EqualContent || IsRecorded(ending, fact)) return Unchanged(ending);
            bool normalOrDeadline = fact.Kind == LifecycleFactKind.NormalEnd || fact.Kind == LifecycleFactKind.Deadline;
            if (purpose == GrantPurpose.Recovery && normalOrDeadline) return Refuse(RefusalExplanation.Invalid, ending.Terminal != null);
            bool boundaryLoss = fact.Kind == LifecycleFactKind.BoundaryObservation && IsRequiredBoundary(fact.Boundary) && IsEstablishedLoss(fact.Observation);
            if (!(normalOrDeadline || boundaryLoss) || ending.Terminal != null || purpose == GrantPurpose.Recovery) return Append(ending, fact);
            if (fact.Kind == LifecycleFactKind.Deadline) return Elect(ending, fact, TerminalOutcome.Failed);
            if (fact.Kind == LifecycleFactKind.NormalEnd) return ElectAtNormalEnd(ending, commands, fact);
            if (HasSupportedFailure(ending, commands)) return Elect(ending, fact, TerminalOutcome.Failed);
            if (IsExpectedStop(commands, fact)) return Append(ending, fact);
            CommandOutcome named = Resolve(commands, fact.Command);
            return named != null && Prevented(named, true) ? Elect(ending, fact, TerminalOutcome.Interrupted) : Append(ending, fact);
        }

        public EndingDecision OnRecordingClosed(EndingView ending, ObservationTime observed)
        {
            if (ending.RecordingClosure != null) return Unchanged(ending);
            if (ending.Terminal == null) return Refuse(RefusalExplanation.Invalid, false);
            return new EndingDecision(EndingDecisionKind.Proposed, new EndingProposal(null, null, new CommandRecordingClosure(ending.Revision + 1, observed)), ContinuationKind.Stop, 0, RefusalExplanation.None);
        }

        public EndingDecision OnLiveAuthorityEnded(EndingView ending, CommandOutcomeView commands, LiveTenureView tenure)
        {
            if (ending.Events.IsDefault || commands.Commands.IsDefault) return Refuse(RefusalExplanation.Invalid, ending.Terminal != null);
            if (ending.Terminal != null) return Unchanged(ending);
            if (tenure.GrantPurpose != GrantPurpose.Recovery || tenure.GrantEpoch <= tenure.LiveEpoch) return Refuse(RefusalExplanation.UnsupportedLoss, false);
            ObservationTime unavailable = new ObservationTime("", false, 0, 0, Disposition.Unavailable, new DateTimeOffset(), new DateTimeOffset(), TimeShape.Point, TimeSpan.FromTicks(1));
            LifecycleFact lost = new LifecycleFact("live-authority-ended:" + tenure.LiveEpoch.ToString(CultureInfo.InvariantCulture) + ":" + tenure.GrantEpoch.ToString(CultureInfo.InvariantCulture),
                LifecycleFactKind.BoundaryObservation, BoundaryKind.RuntimeHost, BoundaryObservationKind.LiveAuthorityEnded, ObservedEffect.Unknown,
                TerminalDeliveryStanding.None, null, null, null, tenure.Established, unavailable, unavailable, OwnClosureScope.None, null, null,
                new LiveAuthorityEnd(tenure.LiveEpoch, tenure.GrantEpoch), ending.Revision + 1);
            TerminalOutcome outcome = HasSupportedFailure(ending, commands) ? TerminalOutcome.Failed : TerminalOutcome.Interrupted;
            return Elect(ending, lost, outcome);
        }

        private static bool IsCompleted(CommandOutcomeView commands, long sequence)
        {
            for (int i = 0; i < commands.Commands.Length; i++)
            {
                if (commands.Commands[i].Sequence == sequence && commands.Commands[i].Stage == CommandStage.Completed) return true;
            }
            return false;
        }

        private static int PriorSoftFailures(CommandOutcomeView commands, long sequence)
        {
            int count = 0;
            for (int i = 0; i < commands.Commands.Length; i++)
            {
                CommandOutcome command = commands.Commands[i];
                if (command.Sequence != sequence && command.Stage == CommandStage.Completed
                    && command.Classification == EffectiveClassification.ContinuationPermitted
                    && (Kind(command, ObjectiveResultKind.Failed) || Kind(command, ObjectiveResultKind.WaitExpired))) count++;
            }
            return count;
        }

        // [Constraint] NormalEnd: a supported failure, or any unfinished command that lacks the positive ProviderLost
        //   fact (ordinary unknown delivery included), elects Failed; otherwise a prevented command (Prevented without
        //   an attribution: Uncertain with ProviderLost, or a non-Neutral Unobservable result) elects Interrupted;
        //   otherwise Succeeded. A recorded loss event is not an input.
        private static EndingDecision ElectAtNormalEnd(EndingView ending, CommandOutcomeView commands, LifecycleFact fact)
        {
            if (HasSupportedFailure(ending, commands)) return Elect(ending, fact, TerminalOutcome.Failed);
            bool prevented = false;
            for (int i = 0; i < commands.Commands.Length; i++)
            {
                CommandOutcome command = commands.Commands[i];
                if (Unresolved(command) && !ProviderLost(command)) return Elect(ending, fact, TerminalOutcome.Failed);
                if (Prevented(command, false)) prevented = true;
            }
            return Elect(ending, fact, prevented ? TerminalOutcome.Interrupted : TerminalOutcome.Succeeded);
        }

        // [Constraint] the one pure prevention definition, for the loss-time and the NormalEnd decisions: a command is
        //   prevented when a non-Neutral command completed Unobservable (a required observation lost), or when it is
        //   unfinished (Admitted, Issued or Uncertain) and either the owning box attributed the loss to it
        //   (attributed) or its own stored fact is the positive ProviderLost. No chronology, member role or session
        //   spelling enters, and an unfinished command with any other uncertainty is not prevented.
        private static bool Prevented(CommandOutcome command, bool attributed)
        {
            return RequiredObservationLost(command) || (Unresolved(command) && (attributed || ProviderLost(command)));
        }

        private static bool Unresolved(CommandOutcome command)
        {
            return command.Stage != CommandStage.Completed;
        }

        private static bool ProviderLost(CommandOutcome command)
        {
            return command.Stage == CommandStage.Uncertain && command.Uncertainty == UncertaintyKind.ProviderLost;
        }

        private static bool RequiredObservationLost(CommandOutcome command)
        {
            return command.Stage == CommandStage.Completed && Kind(command, ObjectiveResultKind.Unobservable) && command.Classification != EffectiveClassification.Neutral;
        }

        // [Constraint] a loss's Command names a committed command only by its whole reference: the ExecutionId by the
        //   ASCII-case rule, the AdmissionId and the Sequence exactly. A foreign execution, a wrong admission or an
        //   unknown sequence resolves to nothing and borrows no local command.
        private static CommandOutcome Resolve(CommandOutcomeView commands, CommandReference reference)
        {
            if (reference == null) return null;
            for (int i = 0; i < commands.Commands.Length; i++)
            {
                CommandReference committed = commands.Commands[i].Reference;
                if (committed != null && SameCommand(committed, reference)) return commands.Commands[i];
            }
            return null;
        }

        // [Constraint] an expected stop: the fact's Session is exactly (session id and occurrence) the EndedSession of
        //   a committed Succeeded EndSession, on a boundary other than the runtime host.
        private static bool IsExpectedStop(CommandOutcomeView commands, LifecycleFact fact)
        {
            if (fact.Session == null || fact.Boundary == BoundaryKind.RuntimeHost) return false;
            for (int i = 0; i < commands.Commands.Length; i++)
            {
                ObservedSession ended = commands.Commands[i].EndedSession;
                if (ended != null && string.Equals(ended.SessionId, fact.Session.SessionId) && ended.Occurrence == fact.Session.Occurrence) return true;
            }
            return false;
        }

        // [Constraint] the command's stored result has exactly this kind; a command without a result has no kind.
        private static bool Kind(CommandOutcome command, ObjectiveResultKind kind)
        {
            return command.ResultKind.HasValue && command.ResultKind.Value == kind;
        }

        private static bool IsFailure(CommandOutcome command)
        {
            if (command.Stage != CommandStage.Completed) return false;
            if (Kind(command, ObjectiveResultKind.Failed)) return true;
            return Kind(command, ObjectiveResultKind.WaitExpired) && command.Classification != EffectiveClassification.Neutral;
        }

        private static bool HasSupportedFailure(EndingView ending, CommandOutcomeView commands)
        {
            for (int i = 0; i < commands.Commands.Length; i++)
            {
                if (IsFailure(commands.Commands[i])) return true;
            }
            for (int i = 0; i < ending.Events.Length; i++)
            {
                if (ending.Events[i].Kind == LifecycleFactKind.Deadline) return true;
            }
            return false;
        }

        private static bool IsRequiredBoundary(BoundaryKind boundary)
        {
            return boundary == BoundaryKind.RuntimeHost || boundary == BoundaryKind.Chrome || boundary == BoundaryKind.PageLifecycle;
        }

        private static bool IsEstablishedLoss(BoundaryObservationKind observation)
        {
            return observation == BoundaryObservationKind.Disconnected || observation == BoundaryObservationKind.StopObserved;
        }

        private static bool IsRecorded(EndingView ending, LifecycleFact fact)
        {
            for (int i = ending.Events.Length - 1; i >= 0; i--)
            {
                LifecycleFact recorded = ending.Events[i];
                if (fact.Kind == LifecycleFactKind.Cleanup && recorded.Kind == LifecycleFactKind.Cleanup) return recorded.Effect == fact.Effect;
                if (fact.Kind == LifecycleFactKind.Participant && recorded.Kind == LifecycleFactKind.Participant && SameProcess(recorded.Participant, fact.Participant)) return true;
            }
            return false;
        }

        private static bool SameProcess(ParticipantIdentity a, ParticipantIdentity b)
        {
            if (a == null || b == null) return a == null && b == null;
            return a.Pid == b.Pid && a.StartTime.UtcTicks == b.StartTime.UtcTicks && string.Equals(a.Role, b.Role);
        }

        private const int NoContent = 0;
        private const int EqualContent = 1;
        private const int ChangedContent = 2;

        private static int SameIdentityContent(EndingView ending, LifecycleFact fact)
        {
            for (int i = 0; i < ending.Events.Length; i++)
            {
                LifecycleFact recorded = ending.Events[i];
                if (!string.Equals(recorded.Identity, fact.Identity)) continue;
                bool same = recorded.Kind == fact.Kind && recorded.Boundary == fact.Boundary && recorded.Observation == fact.Observation
                    && recorded.Effect == fact.Effect && recorded.Delivery == fact.Delivery && string.Equals(recorded.ParticipantId, fact.ParticipantId)
                    && SameProcess(recorded.Participant, fact.Participant) && SameCommand(recorded.Command, fact.Command)
                    && SameTime(recorded.Observed, fact.Observed) && SameTime(recorded.Source, fact.Source)
                    && SameTime(recorded.OwnClosureBegan, fact.OwnClosureBegan) && recorded.ClosureScope == fact.ClosureScope
                    && SameSession(recorded.ClosureTarget, fact.ClosureTarget) && SameSession(recorded.Session, fact.Session) && SameEnd(recorded.AuthorityEnd, fact.AuthorityEnd);
                return same ? EqualContent : ChangedContent;
            }
            return NoContent;
        }

        // [Constraint] the same command: the ExecutionId ignores ASCII case, the admission id and sequence stay exact.
        private static bool SameCommand(CommandReference a, CommandReference b)
        {
            if (a == null || b == null) return a == null && b == null;
            return string.Equals(a.ExecutionId, b.ExecutionId, StringComparison.OrdinalIgnoreCase) && string.Equals(a.AdmissionId, b.AdmissionId) && a.Sequence == b.Sequence;
        }

        // [Constraint] the terminal identity of an execution is derived from its ASCII-lower ExecutionId, so every case
        //   spelling of one execution elects the same terminal.
        private static string TerminalName(string executionId)
        {
            char[] folded = new char[executionId.Length];
            for (int i = 0; i < executionId.Length; i++)
            {
                char c = executionId[i];
                folded[i] = c >= 'A' && c <= 'Z' ? (char)(c - 'A' + 'a') : c;
            }
            return "terminal-" + new string(folded);
        }

        private static bool SameEnd(LiveAuthorityEnd a, LiveAuthorityEnd b)
        {
            if (a == null || b == null) return a == null && b == null;
            return a.OriginalEpoch == b.OriginalEpoch && a.SupersedingEpoch == b.SupersedingEpoch;
        }

        private static bool SameSession(ObservedSession a, ObservedSession b)
        {
            if (a == null || b == null) return a == null && b == null;
            return string.Equals(a.SessionId, b.SessionId) && a.Occurrence == b.Occurrence;
        }

        private static bool SameTime(ObservationTime a, ObservationTime b)
        {
            if (a == null || b == null) return a == null && b == null;
            return string.Equals(a.ClockDomain, b.ClockDomain) && a.SourceKnown == b.SourceKnown && a.SourceTick == b.SourceTick
                && a.ReceiptTick == b.ReceiptTick && a.UtcDisposition == b.UtcDisposition && a.UtcBefore.UtcTicks == b.UtcBefore.UtcTicks
                && a.UtcAfter.UtcTicks == b.UtcAfter.UtcTicks && a.Shape == b.Shape && a.Precision.Ticks == b.Precision.Ticks;
        }

        private static EndingDecision Elect(EndingView ending, LifecycleFact fact, TerminalOutcome outcome)
        {
            TerminalSnapshot terminal = new TerminalSnapshot(TerminalName(ending.ExecutionId), outcome, ending.CommandHighWater, ending.Revision + 1, fact.Observed, new TerminalBasis(BasisKind.Lifecycle, fact.Identity));
            return new EndingDecision(EndingDecisionKind.Proposed, new EndingProposal(fact, terminal, null), ContinuationKind.Stop, 0, RefusalExplanation.None);
        }

        private static EndingDecision ElectFromCommand(EndingView ending, CommandAdmission admission, ObjectiveResult result, int softFailureCount)
        {
            TerminalSnapshot terminal = new TerminalSnapshot(TerminalName(ending.ExecutionId), TerminalOutcome.Failed, ending.CommandHighWater, ending.Revision + 1, result.Observations.Observed, new TerminalBasis(BasisKind.Command, admission.Reference.AdmissionId));
            return new EndingDecision(EndingDecisionKind.Proposed, new EndingProposal(null, terminal, null), ContinuationKind.Stop, softFailureCount, RefusalExplanation.None);
        }

        private static EndingDecision Settled(ContinuationKind continuation, int softFailureCount)
        {
            return new EndingDecision(EndingDecisionKind.NoChange, null, continuation, softFailureCount, RefusalExplanation.None);
        }

        private static EndingDecision Append(EndingView ending, LifecycleFact fact)
        {
            return new EndingDecision(EndingDecisionKind.Proposed, new EndingProposal(fact, null, null), ending.Terminal != null ? ContinuationKind.Stop : ContinuationKind.Continue, 0, RefusalExplanation.None);
        }

        private static EndingDecision Unchanged(EndingView ending)
        {
            return new EndingDecision(EndingDecisionKind.NoChange, null, ending.Terminal != null ? ContinuationKind.Stop : ContinuationKind.Continue, 0, RefusalExplanation.None);
        }

        private static EndingDecision Refuse(RefusalExplanation why, bool terminalExists)
        {
            return new EndingDecision(EndingDecisionKind.Refused, null, terminalExists ? ContinuationKind.Stop : ContinuationKind.Continue, 0, why);
        }
    }
}
