// ◆ The line boundary's pure mapping: browser answers to record observations and outcomes, Participant facts, the
//   closing boundary and the line's answer.
using System;
using System.Collections.Immutable;
using System.Globalization;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    // [Constraint] Computation: the observation and outcome mapping of AuthoredLineProtocol's Constraints, applied to
    //   one returned answer; nothing here reads a clock, the record or the browser.
    internal static class OperationFacts
    {
        // [Constraint] the role of every process a session answer reports in Members: the browser box names its
        //   members without telling Chrome from its other processes, so none is claimed to be Chrome.
        internal const string ParticipantRole = "BrowserMember";

        internal static bool IsStateChanging(CommandIntent intent)
        {
            return intent == CommandIntent.Navigate || intent == CommandIntent.ConfigureViewport || intent == CommandIntent.ActivateTarget
                || intent == CommandIntent.EnterText || intent == CommandIntent.SelectOption;
        }

        internal static bool IsLocalSetting(CommandIntent intent)
        {
            return intent == CommandIntent.SetOperationTimeout || intent == CommandIntent.ResetOperationTimeout;
        }

        // [Constraint] REQ-022 verification intent: a property or collection verification, or a verification wait.
        internal static bool IsVerification(Mega.TestExecution.Controls_LiveExecution.AuthoredLine line)
        {
            return line.Intent == CommandIntent.VerifyProperty || line.Intent == CommandIntent.VerifyCollection
                || line.Intent == CommandIntent.WaitCondition && line.WaitIntent == WaitIntent.Verification;
        }

        // [Constraint] the one attempt a line asks issuance for: derived from the admitted command's AdmissionId alone,
        //   so a retried line asks again for the same attempt and the record's gate, never a new attempt, decides.
        internal static string AttemptId(CommandReference command)
        {
            return command.AdmissionId + "/attempt-1";
        }

        // [Constraint] Present only when both coordinates exist and ObservedDuration.Between of them is Observed;
        //   otherwise null, never a zero.
        internal static TimeSpan? Elapsed(ObservationTime arrival, ObservationTime observed)
        {
            if (arrival == null || observed == null) return null;
            Measured<TimeSpan> measured = ObservedDuration.Between(arrival, observed);
            if (measured.Disposition != Disposition.Observed) return null;
            return measured.Value;
        }

        internal static CommandObservations OfEffect(EffectFacts facts, ObservationTime arrival)
        {
            return new CommandObservations(facts.ProviderCode, facts.Details, Diagnostics(facts.Diagnostics), facts.DiagnosticsCollection, Polls(facts.Polls), null, facts.Started, facts.DeliveryObserved, facts.CompletionObserved, Elapsed(arrival, facts.Ended), facts.Ended);
        }

        // [Constraint] a session line's protocol collects no diagnostics, polls nothing and reports no detail tree.
        internal static CommandObservations OfEstablish(SessionAnswer answer, ObservationTime arrival)
        {
            return new CommandObservations(answer.ProviderCode, ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty, DiagnosticsCollection.NotCollected, ImmutableArray<ResultPoll>.Empty, Session(answer.Session), answer.Started, answer.DeliveryObserved, answer.CompletionObserved, Elapsed(arrival, answer.Observed), answer.Observed);
        }

        internal static CommandObservations OfEnd(SessionEndAnswer answer, SessionRef ended, ObservationTime arrival)
        {
            return new CommandObservations(answer.ProviderCode, ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty, DiagnosticsCollection.NotCollected, ImmutableArray<ResultPoll>.Empty, Session(ended), answer.Started, answer.DeliveryObserved, answer.CompletionObserved, Elapsed(arrival, answer.Observed), answer.Observed);
        }

        // [Constraint] no provider operation ran and no closing reading exists: no start, delivery, completion,
        //   closing observation or elapsed time is claimed.
        internal static CommandObservations OfLocalSetting()
        {
            return new CommandObservations(null, ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty, DiagnosticsCollection.NotApplicable, ImmutableArray<ResultPoll>.Empty, null, null, false, false, null, null);
        }

        internal static LineConclusion OfSetting(bool applied)
        {
            ObjectiveResult result = new ObjectiveResult(applied ? ObjectiveResultKind.Succeeded : ObjectiveResultKind.Failed, OfLocalSetting());
            return new LineConclusion(LineRecording.Result, result, UncertaintyKind.None, null, null, false);
        }

        // [Constraint] Precondition: attempt is the attempt the operation was asked to issue for a state-changing line,
        //   null for a read-only one. The outcome mapping of AuthoredLineProtocol, from this answer's facts alone.
        internal static LineConclusion OfEffect(Mega.TestExecution.Controls_LiveExecution.AuthoredLine line, EffectFacts facts, string attempt, ObservationTime arrival)
        {
            if (facts == null) return Nothing(false);
            bool issued = attempt != null && facts.Issuance == IssueStatus.FreshIssued;
            switch (facts.Status)
            {
                case EffectStatus.Concluded:
                    if (!facts.Conclusion.HasValue) return Nothing(false);
                    return Completed(facts.Conclusion.Value, OfEffect(facts, arrival), issued ? attempt : null);
                case EffectStatus.CompletionUnknown:
                case EffectStatus.Cancelled:
                    bool withdrawn = facts.Status == EffectStatus.Cancelled;
                    CommandObservations observations = OfEffect(facts, arrival);
                    if (attempt != null)
                    {
                        if (!issued) return Nothing(withdrawn);
                        return Uncertain(IssuedUncertainty(facts.EndedByLoss, facts.DeliveryObserved), observations, attempt, withdrawn);
                    }
                    if (facts.EndedByLoss > 0)
                    {
                        if (IsVerification(line)) return Completed(ObjectiveResultKind.Unobservable, observations, null);
                        return Uncertain(UncertaintyKind.ProviderLost, observations, null, withdrawn);
                    }
                    return Uncertain(UncertaintyKind.CompletionUnobserved, observations, null, withdrawn);
                default:
                    return Nothing(false);
            }
        }

        internal static LineConclusion OfEstablish(SessionAnswer answer, string attempt, ObservationTime arrival)
        {
            if (answer == null) return Nothing(false);
            bool issued = answer.Issuance == IssueStatus.FreshIssued;
            string recorded = issued ? attempt : null;
            switch (answer.Status)
            {
                case SessionStatus.Established:
                    return Completed(ObjectiveResultKind.Succeeded, OfEstablish(answer, arrival), recorded);
                case SessionStatus.Failed:
                case SessionStatus.Expired:
                    return Completed(ObjectiveResultKind.Failed, OfEstablish(answer, arrival), recorded);
                case SessionStatus.Unknown:
                case SessionStatus.Cancelled:
                    bool withdrawn = answer.Status == SessionStatus.Cancelled;
                    if (!issued) return Nothing(withdrawn);
                    return Uncertain(IssuedUncertainty(answer.EndedByLoss, answer.DeliveryObserved), OfEstablish(answer, arrival), attempt, withdrawn);
                default:
                    return Nothing(false);
            }
        }

        internal static LineConclusion OfEnd(SessionEndAnswer answer, SessionRef ended, string attempt, ObservationTime arrival)
        {
            if (answer == null) return Nothing(false);
            bool issued = answer.Issuance == IssueStatus.FreshIssued;
            string recorded = issued ? attempt : null;
            switch (answer.Status)
            {
                case SessionEndStatus.Ended:
                    return Completed(ObjectiveResultKind.Succeeded, OfEnd(answer, ended, arrival), recorded);
                case SessionEndStatus.Failed:
                case SessionEndStatus.Expired:
                    return Completed(ObjectiveResultKind.Failed, OfEnd(answer, ended, arrival), recorded);
                case SessionEndStatus.Unknown:
                case SessionEndStatus.Cancelled:
                    bool withdrawn = answer.Status == SessionEndStatus.Cancelled;
                    if (!issued) return Nothing(withdrawn);
                    return Uncertain(IssuedUncertainty(answer.EndedByLoss, answer.DeliveryObserved), OfEnd(answer, ended, arrival), attempt, withdrawn);
                default:
                    return Nothing(false);
            }
        }

        // [Constraint] one Participant fact per distinct exact process (PID and start time) in Members, in their
        //   order; its identity is ValueDigest.Of(execution id, "participant", PID, start UTC ticks), so a resend or a
        //   second report of the same process is the same fact. Observed is the answer's closing observation.
        internal static ImmutableArray<LifecycleFact> Participants(string executionId, SessionAnswer answer)
        {
            if (answer == null || answer.Members.IsDefault || answer.Members.Length == 0) return ImmutableArray<LifecycleFact>.Empty;
            ImmutableArray<ProcessRef> members = answer.Members;
            var facts = new LifecycleFact[members.Length];
            int count = 0;
            for (int at = 0; at < members.Length; at++)
            {
                ProcessRef member = members[at];
                if (member == null || Reported(members, at)) continue;
                string identity = ValueDigest.Of(ImmutableArray.Create(executionId, "participant", member.Pid.ToString(CultureInfo.InvariantCulture), member.StartTime.UtcTicks.ToString(CultureInfo.InvariantCulture)));
                var participant = new ParticipantIdentity(member.Pid, member.StartTime, ParticipantRole);
                facts[count++] = new LifecycleFact(identity, LifecycleFactKind.Participant, BoundaryKind.None, BoundaryObservationKind.None, ObservedEffect.None, TerminalDeliveryStanding.None, null, participant, null, answer.Observed, null, null, OwnClosureScope.None, null, null, null, 0);
            }
            var kept = new LifecycleFact[count];
            for (int at = 0; at < count; at++) kept[at] = facts[at];
            return ImmutableArray.Create(kept);
        }

        // [Constraint] the closing boundary's phase: Nothing recorded is NotPerformed; a success, or a Neutral wait's
        //   expiry (no failure), EndSucceeded; every failure, unobservable result and uncertainty EndFailed.
        internal static BoundaryPhase EndingPhase(OwedLine line)
        {
            LineConclusion conclusion = line.Conclusion;
            if (conclusion.Recording == LineRecording.Nothing) return BoundaryPhase.NotPerformed;
            if (conclusion.Recording == LineRecording.Uncertainty) return BoundaryPhase.EndFailed;
            ObjectiveResultKind kind = conclusion.Result.Kind;
            if (kind == ObjectiveResultKind.Succeeded) return BoundaryPhase.EndSucceeded;
            if (kind == ObjectiveResultKind.WaitExpired && line.Classification == EffectiveClassification.Neutral) return BoundaryPhase.EndSucceeded;
            return BoundaryPhase.EndFailed;
        }

        // [Constraint] an EndFailed boundary's REQ-040 trigger class: an Unobservable result or ProviderLost is
        //   InterruptionOrBoundaryLoss; a Blocking or Neutral failure BlockingFailure; a ContinuationPermitted failure
        //   ContinuationThreshold when its own durable receipt elected the terminal, else ContinuedFailure (also when
        //   the record refused the result, so no receipt exists). Another uncertainty names no class: no failure is
        //   established. Null for every other phase.
        internal static TriggerClass? EndingTrigger(OwedLine line)
        {
            if (EndingPhase(line) != BoundaryPhase.EndFailed) return null;
            LineConclusion conclusion = line.Conclusion;
            if (conclusion.Recording == LineRecording.Uncertainty)
            {
                if (conclusion.Uncertainty == UncertaintyKind.ProviderLost) return TriggerClass.InterruptionOrBoundaryLoss;
                return null;
            }
            if (conclusion.Result.Kind == ObjectiveResultKind.Unobservable) return TriggerClass.InterruptionOrBoundaryLoss;
            if (line.Classification != EffectiveClassification.ContinuationPermitted) return TriggerClass.BlockingFailure;
            if (line.Receipt != null && line.Receipt.TerminalElected) return TriggerClass.ContinuationThreshold;
            return TriggerClass.ContinuedFailure;
        }

        // [Constraint] a Found revision decides by the command with the exact full reference (execution id, admission
        //   id and sequence as the admission answered them): its issuance under originalAttempt is Issued, under
        //   another attempt or with no such command Foreign, and a command still Admitted with no issuance Owed (a
        //   still-unsettled write). Every other read status is Owed.
        internal static ReadBackVerdict ReadBack(ReadExecutionResult read, CommandReference command, string originalAttempt)
        {
            if (read == null || read.Status != ReadExecutionStatus.Found || read.Snapshot == null || read.Snapshot.Commands.IsDefault) return ReadBackVerdict.Owed;
            ImmutableArray<CommandFact> commands = read.Snapshot.Commands;
            for (int at = 0; at < commands.Length; at++)
            {
                CommandFact fact = commands[at];
                if (fact == null || fact.Admission == null || !SameReference(fact.Admission.Reference, command)) continue;
                if (fact.Issuance == null) return fact.Stage == CommandStage.Admitted ? ReadBackVerdict.Owed : ReadBackVerdict.Foreign;
                return string.Equals(fact.Issuance.AttemptId, originalAttempt) ? ReadBackVerdict.Issued : ReadBackVerdict.Foreign;
            }
            return ReadBackVerdict.Foreign;
        }

        // [Constraint] None once every frozen fact is durable; Owed while one is not; Refused when none is owed and the
        //   record refused one for good.
        internal static OwedLineFacts Standing(OwedLine line)
        {
            if (line == null) return OwedLineFacts.None;
            bool refused = false;
            for (int at = 0; at < line.ParticipantStandings.Length; at++)
            {
                if (line.ParticipantStandings[at] == FactStanding.Owed) return OwedLineFacts.Owed;
                if (line.ParticipantStandings[at] == FactStanding.Refused) refused = true;
            }
            if (line.Conclusion.Recording != LineRecording.Nothing)
            {
                if (line.ResultStanding == FactStanding.Owed) return OwedLineFacts.Owed;
                if (line.ResultStanding == FactStanding.Refused) refused = true;
            }
            if (line.BoundaryStanding == FactStanding.Owed) return OwedLineFacts.Owed;
            return refused ? OwedLineFacts.Refused : OwedLineFacts.None;
        }

        // [Constraint] the line's answer from its settled facts: a durable result by its receipt (a receipt naming a
        //   terminal with Stop is Terminal, Durable; Succeeded Passed; a Neutral wait's expiry Neutral; any other
        //   kind FailedContinue or FailedStop by the receipt's continuation); a durable uncertainty FailedStop, or
        //   Cancelled for a withdrawal; a result or uncertainty still owed FailedStop and one the record refused
        //   Refused; nothing recorded Cancelled for a withdrawal, else Refused. Only a durable receipt continues.
        internal static LineAnswer Answer(OwedLine line)
        {
            LineConclusion conclusion = line.Conclusion;
            if (conclusion.Recording == LineRecording.Nothing) return Plain(conclusion.Withdrawn ? LineStatus.Cancelled : LineStatus.Refused);
            if (line.ResultStanding == FactStanding.Refused) return Plain(LineStatus.Refused);
            if (line.ResultStanding == FactStanding.Owed) return Plain(LineStatus.FailedStop);
            if (conclusion.Recording == LineRecording.Uncertainty) return Plain(conclusion.Withdrawn ? LineStatus.Cancelled : LineStatus.FailedStop);
            CommandReceipt receipt = line.Receipt;
            if (receipt == null) return Plain(LineStatus.FailedStop);
            if (receipt.Terminal != null && receipt.Continuation == ContinuationKind.Stop)
                return new LineAnswer(LineStatus.Terminal, null, ContinuationKind.Stop, receipt.Terminal, TerminalPersistence.Durable);
            ObjectiveResultKind kind = conclusion.Result.Kind;
            LineStatus status;
            if (kind == ObjectiveResultKind.Succeeded) status = LineStatus.Passed;
            else if (kind == ObjectiveResultKind.WaitExpired && line.Classification == EffectiveClassification.Neutral) status = LineStatus.Neutral;
            else status = receipt.Continuation == ContinuationKind.Continue ? LineStatus.FailedContinue : LineStatus.FailedStop;
            return new LineAnswer(status, null, receipt.Continuation, null, TerminalPersistence.NotApplicable);
        }

        // [Constraint] an answer with Stop, no terminal and NotApplicable persistence.
        internal static LineAnswer Plain(LineStatus status)
        {
            return new LineAnswer(status, null, ContinuationKind.Stop, null, TerminalPersistence.NotApplicable);
        }

        // [Constraint] the record's own id and occurrence; null when the answer named no session.
        private static ObservedSession Session(SessionRef session)
        {
            if (session == null) return null;
            return new ObservedSession(session.SessionId, session.Occurrence);
        }

        // [Constraint] an issued line's uncertainty: ProviderLost when EndedByLoss names a loss, else
        //   CompletionUnobserved when its delivery was observed, else DeliveryUnconfirmed.
        private static UncertaintyKind IssuedUncertainty(long endedByLoss, bool deliveryObserved)
        {
            if (endedByLoss > 0) return UncertaintyKind.ProviderLost;
            return deliveryObserved ? UncertaintyKind.CompletionUnobserved : UncertaintyKind.DeliveryUnconfirmed;
        }

        private static LineConclusion Nothing(bool withdrawn)
        {
            return new LineConclusion(LineRecording.Nothing, null, UncertaintyKind.None, null, null, withdrawn);
        }

        private static LineConclusion Completed(ObjectiveResultKind kind, CommandObservations observations, string attempt)
        {
            return new LineConclusion(LineRecording.Result, new ObjectiveResult(kind, observations), UncertaintyKind.None, null, attempt, false);
        }

        private static LineConclusion Uncertain(UncertaintyKind kind, CommandObservations observations, string attempt, bool withdrawn)
        {
            return new LineConclusion(LineRecording.Uncertainty, null, kind, observations, attempt, withdrawn);
        }

        // [Constraint] a missing (default) array stays missing; each entry is copied field for field, in order.
        private static ImmutableArray<ResultDiagnostic> Diagnostics(ImmutableArray<DiagnosticEntry> entries)
        {
            if (entries.IsDefault) return default(ImmutableArray<ResultDiagnostic>);
            var mapped = new ResultDiagnostic[entries.Length];
            for (int at = 0; at < entries.Length; at++)
            {
                DiagnosticEntry entry = entries[at];
                mapped[at] = entry == null ? null : new ResultDiagnostic(entry.Kind, entry.Message, entry.OmittedBytes, entry.Observed);
            }
            return ImmutableArray.Create(mapped);
        }

        private static ImmutableArray<ResultPoll> Polls(ImmutableArray<PollRecord> polls)
        {
            if (polls.IsDefault) return default(ImmutableArray<ResultPoll>);
            var mapped = new ResultPoll[polls.Length];
            for (int at = 0; at < polls.Length; at++)
            {
                PollRecord poll = polls[at];
                mapped[at] = poll == null ? null : new ResultPoll(poll.Index, poll.Satisfied, poll.Observed);
            }
            return ImmutableArray.Create(mapped);
        }

        private static bool Reported(ImmutableArray<ProcessRef> members, int before)
        {
            ProcessRef member = members[before];
            for (int at = 0; at < before; at++)
            {
                ProcessRef earlier = members[at];
                if (earlier != null && earlier.Pid == member.Pid && earlier.StartTime.UtcTicks == member.StartTime.UtcTicks) return true;
            }
            return false;
        }

        private static bool SameReference(CommandReference a, CommandReference b)
        {
            if (a == null || b == null) return false;
            return string.Equals(a.ExecutionId, b.ExecutionId) && string.Equals(a.AdmissionId, b.AdmissionId) && a.Sequence == b.Sequence;
        }
    }
}
