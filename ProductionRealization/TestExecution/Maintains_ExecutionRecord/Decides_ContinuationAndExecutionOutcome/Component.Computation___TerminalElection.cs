// ◆ Soft counter, N+1 stop, blocking, normal end with unestablished command, necessary-boundary loss and recovery
//   election.
using System;
using System.Globalization;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome
{
    // [Constraint] Precondition: LifecycleSettings are the activation's frozen, validated settings (SoftFailureMaximum
    //   0 through 4); an invalid value is not interpreted. A missing (default) Events or Commands array is
    //   Refused(Invalid).
    internal sealed class TerminalElection : IOutcomeRules
    {
        // [Constraint] REQ-020/023: a Blocking failure, or a Neutral Failed result, stops at once and elects Failed
        //   (basis: that command) without using the counter. A ContinuationPermitted Failed or WaitExpired result is
        //   the next soft failure of one execution-wide cumulative counter, never reset: it continues up to
        //   SoftFailureMaximum and failure N+1 stops and elects Failed. A Neutral wait expiry, a success and an
        //   Unobservable result continue uncounted. A terminal already elected is never replaced and the answer is
        //   Stop, but a newly accepted counted result still counts; a command already Completed in the view is
        //   counted once, so an exact retry never counts twice. Recording closure refuses a new result.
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

        // [Constraint] order: a caller-supplied LiveAuthorityEnded is refused; a fact with a recorded Identity is
        //   NoChange when its content is equal and a Conflict when it differs; a Participant already recorded by
        //   exact process or a Cleanup equal in effect to the last Cleanup is NoChange. A fact after the terminal
        //   appends and leaves the winner. Only NormalEnd, Deadline and an established loss (Disconnected,
        //   StopObserved) of a required boundary elect, and only under a Live grant: a Recovery grant cannot record
        //   a NormalEnd or Deadline, and its boundary facts append without election.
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

        // [Constraint] an existing closure is NoChange; closing needs the terminal (Invalid before it) and proposes the
        //   closure at the next revision with the supplied observation.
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
                TerminalDeliveryStanding.None, null, null, null, tenure.Established, unavailable, unavailable, OwnClosureScope.None, null,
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

        // [Constraint] REQ-042, NormalEnd: Failed when any line is unfinished (Admitted, Issued or Uncertain: it stays
        //   Unknown and is never replayed) or a completed command failed (a wait expiry counts unless the wait is
        //   Neutral); else Interrupted when a required observation was lost (Unobservable), which a Neutral
        //   standalone wait cannot cause; else Succeeded.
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

        // [Constraint] Runner and Encoder observations gain no outcome authority (REQ-019, REQ-047); Unknown and
        //   Ambiguous observations never establish a loss.
        private static bool IsRequiredBoundary(BoundaryKind boundary)
        {
            return boundary == BoundaryKind.RuntimeHost || boundary == BoundaryKind.Chrome || boundary == BoundaryKind.PageLifecycle;
        }

        private static bool IsEstablishedLoss(BoundaryObservationKind observation)
        {
            return observation == BoundaryObservationKind.Disconnected || observation == BoundaryObservationKind.StopObserved;
        }

        // [Constraint] a Participant is recorded once per exact process identity; a Cleanup equal in effect to the last
        //   recorded Cleanup is not recorded again.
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

        // [Constraint] a fact whose Identity is already recorded is an existing fact only when every field but the
        //   writer-stamped Revision is equal; any other difference (kind, observation, time, closure context) is a
        //   conflict, never an existing fact.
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
                    && SameSession(recorded.ClosureTarget, fact.ClosureTarget) && SameEnd(recorded.AuthorityEnd, fact.AuthorityEnd);
                return same ? EqualContent : ChangedContent;
            }
            return NoContent;
        }

        private static bool SameCommand(CommandReference a, CommandReference b)
        {
            if (a == null || b == null) return a == null && b == null;
            return string.Equals(a.ExecutionId, b.ExecutionId) && string.Equals(a.AdmissionId, b.AdmissionId) && a.Sequence == b.Sequence;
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
            TerminalSnapshot terminal = new TerminalSnapshot("terminal-" + ending.ExecutionId, outcome, ending.CommandHighWater, ending.Revision + 1, fact.Observed, new TerminalBasis(BasisKind.Lifecycle, fact.Identity));
            return new EndingDecision(EndingDecisionKind.Proposed, new EndingProposal(fact, terminal, null), ContinuationKind.Stop, 0, RefusalExplanation.None);
        }

        private static EndingDecision ElectFromCommand(EndingView ending, CommandAdmission admission, ObjectiveResult result, int softFailureCount)
        {
            TerminalSnapshot terminal = new TerminalSnapshot("terminal-" + ending.ExecutionId, TerminalOutcome.Failed, ending.CommandHighWater, ending.Revision + 1, result.Observed, new TerminalBasis(BasisKind.Command, admission.Reference.AdmissionId));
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
