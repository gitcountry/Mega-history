// ◆ Soft counter, N+1 stop, blocking, normal end with unestablished command, necessary-boundary loss and recovery
//   election.
using System;
using System.Globalization;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome
{
    internal sealed class TerminalElection : IOutcomeRules
    {
        // [Constraint] REQ-020/023: a Blocking failure or exhausted budget stops at once and elects Failed (basis:
        //   that command); a ContinuationPermitted failure or verification-wait expiry is the next soft failure,
        //   counted over the earlier completed commands: it continues up to SoftFailureMaximum, and failure N+1 stops
        //   and elects Failed. A Neutral wait expiry, a success and a lost observation (Unobservable) neither count nor
        //   reset the counter. With a terminal already elected nothing is elected again and the answer is Stop.
        public EndingDecision OnResult(EndingView ending, CommandOutcomeView commands, CommandAdmission admission, ObjectiveResult result, LifecycleSettings settings)
        {
            if (ending.Terminal != null) return Settled(ContinuationKind.Stop, PriorSoftFailures(commands, admission.Reference.Sequence));
            int prior = PriorSoftFailures(commands, admission.Reference.Sequence);
            bool failed = result.Kind == ObjectiveResultKind.Failed || result.Kind == ObjectiveResultKind.WaitExpired;
            if (!failed || admission.Classification == EffectiveClassification.Neutral) return Settled(ContinuationKind.Continue, prior);
            if (admission.Classification == EffectiveClassification.Blocking) return ElectFromCommand(ending, admission, result, prior);
            int count = prior + 1;
            if (count > settings.SoftFailureMaximum) return ElectFromCommand(ending, admission, result, count);
            return Settled(ContinuationKind.Continue, count);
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

        private static EndingDecision Settled(ContinuationKind continuation, int softFailureCount)
        {
            return new EndingDecision(EndingDecisionKind.NoChange, null, continuation, softFailureCount, RefusalExplanation.None);
        }

        private static EndingDecision ElectFromCommand(EndingView ending, CommandAdmission admission, ObjectiveResult result, int softFailureCount)
        {
            TerminalSnapshot terminal = new TerminalSnapshot("terminal-" + ending.ExecutionId, TerminalOutcome.Failed, ending.CommandHighWater, ending.Revision + 1, result.Observed, new TerminalBasis(BasisKind.Command, admission.Reference.AdmissionId));
            return new EndingDecision(EndingDecisionKind.Proposed, new EndingProposal(null, terminal, null), ContinuationKind.Stop, softFailureCount, RefusalExplanation.None);
        }

        // [Constraint] order: a caller-supplied LiveAuthorityEnded is refused; an equal fact already recorded is
        //   NoChange and a changed closure context a Conflict; then only NormalEnd, Deadline and a required-boundary
        //   loss can elect, and only while no terminal exists. A fact after the terminal appends and leaves the winner.
        //   Recovery-purpose election and required-boundary loss (Chrome, PageLifecycle, RuntimeHost) are owed.
        public EndingDecision OnLifecycle(EndingView ending, CommandOutcomeView commands, LifecycleFact fact, GrantPurpose purpose)
        {
            if (fact.Observation == BoundaryObservationKind.LiveAuthorityEnded) return Refuse(RefusalExplanation.Invalid, ending.Terminal != null);
            int sameIdentity = SameIdentityContext(ending, fact);
            if (sameIdentity == ChangedContext) return Refuse(RefusalExplanation.Conflict, ending.Terminal != null);
            if (sameIdentity == EqualContext || IsRecorded(ending, fact)) return Unchanged(ending);
            bool electing = fact.Kind == LifecycleFactKind.NormalEnd || fact.Kind == LifecycleFactKind.Deadline
                || (fact.Kind == LifecycleFactKind.BoundaryObservation && IsRequiredBoundary(fact.Boundary));
            if (!electing || ending.Terminal != null) return Append(ending, fact);
            if (purpose == GrantPurpose.Recovery) return RecoveryLifecycleOwed();
            if (fact.Kind == LifecycleFactKind.Deadline) return Elect(ending, fact, TerminalOutcome.Failed);
            if (fact.Kind == LifecycleFactKind.NormalEnd) return ElectAtNormalEnd(ending, commands, fact);
            return RequiredBoundaryLossOwed();
        }

        public EndingDecision OnRecordingClosed(EndingView ending, ObservationTime observed) { throw new NotImplementedException(); }

        public EndingDecision OnLiveAuthorityEnded(EndingView ending, CommandOutcomeView commands, LiveTenureView tenure)
        {
            if (ending.Terminal != null) return Unchanged(ending);
            if (tenure.GrantPurpose != GrantPurpose.Recovery || tenure.GrantEpoch <= tenure.LiveEpoch) return Refuse(RefusalExplanation.UnsupportedLoss, false);
            ObservationTime unavailable = new ObservationTime("", false, 0, 0, Disposition.Unavailable, new DateTimeOffset(), new DateTimeOffset(), TimeShape.Point, TimeSpan.Zero);
            LifecycleFact lost = new LifecycleFact("live-authority-ended:" + tenure.LiveEpoch.ToString(CultureInfo.InvariantCulture) + ":" + tenure.GrantEpoch.ToString(CultureInfo.InvariantCulture),
                LifecycleFactKind.BoundaryObservation, BoundaryKind.RuntimeHost, BoundaryObservationKind.LiveAuthorityEnded, ObservedEffect.Unknown,
                TerminalDeliveryStanding.None, null, null, null, tenure.Established, unavailable, unavailable, OwnClosureScope.None, null,
                new LiveAuthorityEnd(tenure.LiveEpoch, tenure.GrantEpoch), ending.Revision + 1);
            TerminalOutcome outcome = HasSupportedFailure(ending, commands) ? TerminalOutcome.Failed : TerminalOutcome.Interrupted;
            return Elect(ending, lost, outcome);
        }

        // [Constraint] REQ-042: Failed when a completed command failed (a wait expiry counts unless the wait is
        //   Neutral) or any command has no established result (Issued or Uncertain: it stays Unknown and is never
        //   replayed); else Interrupted when a required observation was lost (Unobservable); else Succeeded. A
        //   command only Admitted is owed.
        private static EndingDecision ElectAtNormalEnd(EndingView ending, CommandOutcomeView commands, LifecycleFact fact)
        {
            bool failed = false;
            bool unobservable = false;
            bool anyAdmitted = false;
            for (int i = 0; i < commands.Commands.Length; i++)
            {
                CommandOutcome command = commands.Commands[i];
                if (command.Stage == CommandStage.Issued || command.Stage == CommandStage.Uncertain) failed = true;
                else if (command.Stage == CommandStage.Admitted) anyAdmitted = true;
                else if (IsFailure(command)) failed = true;
                else if (command.ResultKind == ObjectiveResultKind.Unobservable) unobservable = true;
            }
            if (failed) return Elect(ending, fact, TerminalOutcome.Failed);
            if (anyAdmitted) return AdmittedAtNormalEndOwed();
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

        // [Constraint] Runner and Encoder observations gain no outcome authority (REQ-019, REQ-047).
        private static bool IsRequiredBoundary(BoundaryKind boundary)
        {
            return boundary == BoundaryKind.RuntimeHost || boundary == BoundaryKind.Chrome || boundary == BoundaryKind.PageLifecycle;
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
            if (a == null || b == null) return false;
            return a.Pid == b.Pid && a.StartTime.UtcTicks == b.StartTime.UtcTicks && string.Equals(a.Role, b.Role);
        }

        private const int NoContext = 0;
        private const int EqualContext = 1;
        private const int ChangedContext = 2;

        // [Constraint] a retry with an equal Identity must also carry equal closure scope, target and time; a changed
        //   context is a conflict, never an existing fact. Unavailable time stays equal only to unavailable time.
        private static int SameIdentityContext(EndingView ending, LifecycleFact fact)
        {
            for (int i = 0; i < ending.Events.Length; i++)
            {
                LifecycleFact recorded = ending.Events[i];
                if (!string.Equals(recorded.Identity, fact.Identity)) continue;
                bool same = recorded.ClosureScope == fact.ClosureScope && SameSession(recorded.ClosureTarget, fact.ClosureTarget) && SameTime(recorded.OwnClosureBegan, fact.OwnClosureBegan);
                return same ? EqualContext : ChangedContext;
            }
            return NoContext;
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

        private static EndingDecision RecoveryLifecycleOwed() { throw new NotImplementedException(); }
        private static EndingDecision RequiredBoundaryLossOwed() { throw new NotImplementedException(); }
        private static EndingDecision AdmittedAtNormalEndOwed() { throw new NotImplementedException(); }
    }
}
