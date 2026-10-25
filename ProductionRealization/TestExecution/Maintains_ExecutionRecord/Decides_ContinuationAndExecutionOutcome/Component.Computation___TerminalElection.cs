// ◆ Soft counter, N+1 stop, blocking, normal end with unestablished command, necessary-boundary loss and recovery
//   election.
using System;
using System.Globalization;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome
{
    // [Constraint] Owed: the necessary-loss election, the expected session stop and the recovery Succeeded condition
    //   are declared on IOutcomeRules, CommandOutcome and LifecycleFact and not yet realised here; OnLifecycle still
    //   elects on any established required-boundary loss and never reads LifecycleFact.Session, LifecycleFact.Command
    //   or EndedSession.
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
            return Elect(ending, fact, HasSupportedFailure(ending, commands) ? TerminalOutcome.Failed : TerminalOutcome.Interrupted);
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
                    && (command.ResultKind == ObjectiveResultKind.Failed || command.ResultKind == ObjectiveResultKind.WaitExpired)) count++;
            }
            return count;
        }

        private static EndingDecision ElectAtNormalEnd(EndingView ending, CommandOutcomeView commands, LifecycleFact fact)
        {
            bool unobservable = false;
            for (int i = 0; i < commands.Commands.Length; i++)
            {
                CommandOutcome command = commands.Commands[i];
                if (command.Stage != CommandStage.Completed || IsFailure(command)) return Elect(ending, fact, TerminalOutcome.Failed);
                if (command.ResultKind == ObjectiveResultKind.Unobservable && command.Classification != EffectiveClassification.Neutral) unobservable = true;
            }
            return Elect(ending, fact, unobservable ? TerminalOutcome.Interrupted : TerminalOutcome.Succeeded);
        }

        private static bool IsFailure(CommandOutcome command)
        {
            if (command.Stage != CommandStage.Completed) return false;
            if (command.ResultKind == ObjectiveResultKind.Failed) return true;
            return command.ResultKind == ObjectiveResultKind.WaitExpired && command.Classification != EffectiveClassification.Neutral;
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
            TerminalSnapshot terminal = new TerminalSnapshot(TerminalName(ending.ExecutionId), TerminalOutcome.Failed, ending.CommandHighWater, ending.Revision + 1, result.Observed, new TerminalBasis(BasisKind.Command, admission.Reference.AdmissionId));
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
