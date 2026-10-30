// ◆ The line boundary's outcome rules: one returned answer to its record observations and outcome, its Participant
//   facts, its closing boundary's phase and trigger class, and the line's answer.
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
    // [Constraint] Computation: the only place browser facts become record facts; it reads no clock, record or browser.
    // [Constraint] observation mapping, building one CommandObservations from the operation's answer whatever its
    //   outcome: EffectFacts.Details stay its details; each EffectFacts.Polls entry becomes one ResultPoll with the
    //   same index, satisfied value and observation time (false stays false, never Absent); each
    //   EffectFacts.Diagnostics entry becomes one ResultDiagnostic with the same kind, bounded message, omitted
    //   bytes and observation time, and EffectFacts.DiagnosticsCollection its DiagnosticsCollection unchanged (a
    //   session line: NotCollected; a local setting: NotApplicable). The answer's ProviderCode, Started
    //   (EffectStarted), CompletionObserved and closing observation (EffectFacts.Ended or the session answer's
    //   Observed, as Observed) are copied unchanged, never
    //   replaced by arrival, admission or a later read; EffectObserved is the answer's DeliveryObserved (EffectFacts,
    //   SessionAnswer or SessionEndAnswer). Elapsed: when the context's Arrival and Observed are both present,
    //   ObservedDuration.Between(Arrival, Observed) is asked and its Value kept only if its Disposition is Observed;
    //   otherwise (no closing observation, an unestablished domain) Elapsed is null, never a zero, and no other clock
    //   is read. A SessionAnswer's non-null SessionRef, whatever its status, maps to Session (id and occurrence): a
    //   known association, not success; a null reference claims none. An end-session line instead takes its Session
    //   from the exact EndSessionRequest, whatever the answer; SessionEndAnswer supplies no new identity. Nothing is
    //   added, merged or truncated further, so the browser's bounds and omissions are kept exactly; no browser type
    //   reaches the record. Observations never feed classification or outcome rules.
    // [Constraint] outcome mapping, in order, from the answer's own facts, never from a loss merely read:
    //   - a conclusion (EffectFacts.Conclusion; Established or Ended is Succeeded, a session Failed is Failed, and a
    //     session Expired, its own cut lapsing before provider work, is Failed) records Completed with that kind and
    //     the observations, even when a loss was also observed: under its issued attempt after FreshIssued; with a
    //     null attempt for a read-only line; and for a state-changing line without FreshIssued, Failed with a null
    //     attempt through the record's narrow pre-issuance route, where the committed stage decides (a
    //     Refused(Foreign) there is no issuance certificate: AuthoredLineProtocol owns its one read-back);
    //   - an unknown or withdrawn answer that returned a response (CompletionUnknown or Cancelled, a session Unknown or
    //     Cancelled) never records success. An issued line (state-changing or session) records uncertainty under its
    //     own attempt with the observations: ProviderLost when EndedByLoss names a loss, else CompletionUnobserved when
    //     its delivery was observed, else DeliveryUnconfirmed. An admitted read-only verification (VerifyProperty,
    //     VerifyCollection or a verification wait) whose answer names a loss records Completed Unobservable with them;
    //     a Neutral standalone wait naming a loss records Uncertain(ProviderLost) with a null attempt, no issuance and
    //     them, never a completed neutral result it did not reach. Any other admitted read-only unknown or withdrawn
    //     response records Uncertain(CompletionUnobserved) with a null attempt, no issuance and its returned
    //     observations, gaining no result, success, delivery or inferred loss; normal-end election of generic unknown
    //     work is unchanged. An unissued state-changing line's withdrawal records nothing: it gains no effect
    //     permission and no made-up result merely to keep a response. An absent response is never empty-filled;
    //   - a refusal, a non-fresh issuance (NotStarted) or an invocation the record never admitted creates nothing; a
    //     refused or never admitted line is never created in the record.
    //   A local setting is no provider operation: it completes with NotApplicable diagnostics and never records
    //   uncertainty.
    internal static class LineOutcomeRules
    {
        // [Constraint] the role of every process a session answer reports in Members: the browser box names its
        //   members without telling Chrome from its other processes, so none is claimed to be Chrome.
        internal const string ParticipantRole = "BrowserMember";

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
        //   null for a read-only one. A conclusion without FreshIssued for a line that asked issuance is recorded only
        //   as Failed (the pre-issuance route); any other kind there contradicts the answer's own contract and records
        //   nothing, as does a session Established or Ended without FreshIssued.
        // [Constraint] Precondition for OfEffect, OfEstablish and OfEnd: the answer is present. An absent answer never
        //   reaches these rules: AuthoredLineProtocol holds that line Unanswered, as if its call had thrown.
        internal static LineConclusion OfEffect(AuthoredLine line, EffectFacts facts, string attempt, ObservationTime arrival)
        {
            bool issued = attempt != null && facts.Issuance == IssueStatus.FreshIssued;
            switch (facts.Status)
            {
                case EffectStatus.Concluded:
                    if (!facts.Conclusion.HasValue) return Nothing(false);
                    if (attempt != null && !issued && facts.Conclusion.Value != ObjectiveResultKind.Failed) return Nothing(false);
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
                        if (CommandSemantics.IsVerification(line)) return Completed(ObjectiveResultKind.Unobservable, observations, null);
                        return Uncertain(UncertaintyKind.ProviderLost, observations, null, withdrawn);
                    }
                    return Uncertain(UncertaintyKind.CompletionUnobserved, observations, null, withdrawn);
                default:
                    return Nothing(false);
            }
        }

        internal static LineConclusion OfEstablish(SessionAnswer answer, string attempt, ObservationTime arrival)
        {
            bool issued = answer.Issuance == IssueStatus.FreshIssued;
            string recorded = issued ? attempt : null;
            switch (answer.Status)
            {
                case SessionStatus.Established:
                    if (!issued) return Nothing(false);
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
            bool issued = answer.Issuance == IssueStatus.FreshIssued;
            string recorded = issued ? attempt : null;
            switch (answer.Status)
            {
                case SessionEndStatus.Ended:
                    if (!issued) return Nothing(false);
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

        // [Constraint] each process the answer reports in Members becomes one Participant fact (exact PID and start
        //   time), once per distinct process, in their order; its identity is ValueDigest.Of(execution id,
        //   "participant", PID, start UTC ticks), so a resend or a second report of the same process is the same fact.
        //   Observed is the answer's closing observation.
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

        // [Constraint] the closing boundary's phase: Nothing recorded, or Unasked (no provider call, so nothing was
        //   issued), is NotPerformed; a success, or a Neutral wait's expiry (no failure), EndSucceeded; every failure,
        //   unobservable result and uncertainty, an Unanswered line whose read-back never settled, and an Unresolved
        //   line, EndFailed.
        internal static BoundaryPhase EndingPhase(OwedLine line)
        {
            LineConclusion conclusion = line.Conclusion;
            if (conclusion.Recording == LineRecording.Nothing || conclusion.Recording == LineRecording.Unasked) return BoundaryPhase.NotPerformed;
            if (conclusion.Recording == LineRecording.Uncertainty || conclusion.Recording == LineRecording.Unanswered || conclusion.Recording == LineRecording.Unresolved) return BoundaryPhase.EndFailed;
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
            if (conclusion.Recording == LineRecording.Unanswered || conclusion.Recording == LineRecording.Unresolved) return null;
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

        // [Constraint] the line's answer from its settled facts: a durable result by its receipt (a receipt whose
        //   result elected the terminal, with Stop, is Terminal, Durable; Succeeded Passed; a Neutral wait's expiry
        //   Neutral; any other kind FailedContinue or FailedStop by the receipt's continuation); nothing recorded
        //   Cancelled for a withdrawal, else Refused (nothing was performed). Unestablished (Stop, no terminal)
        //   wherever no final answer can be frozen: a result or uncertainty still owed, or refused by the record for
        //   good; a durable result whose receipt is missing; a durable uncertainty (it asserts neither success nor an
        //   observed failure), except a withdrawal's, which is Cancelled. The recorded facts stay exactly as they are.
        //   Only a durable receipt continues.
        internal static LineAnswer Answer(OwedLine line)
        {
            LineConclusion conclusion = line.Conclusion;
            if (conclusion.Recording == LineRecording.Nothing || conclusion.Recording == LineRecording.Unasked) return Plain(conclusion.Withdrawn ? LineStatus.Cancelled : LineStatus.Refused);
            if (line.ResultStanding != FactStanding.Durable) return Plain(LineStatus.Unestablished);
            if (conclusion.Recording == LineRecording.Uncertainty) return Plain(conclusion.Withdrawn ? LineStatus.Cancelled : LineStatus.Unestablished);
            CommandReceipt receipt = line.Receipt;
            if (receipt == null) return Plain(LineStatus.Unestablished);
            if (receipt.TerminalElected && receipt.Terminal != null && receipt.Continuation == ContinuationKind.Stop)
                return new LineAnswer(LineStatus.Terminal, null, ContinuationKind.Stop, receipt.Terminal, TerminalPersistence.Durable);
            ObjectiveResultKind kind = conclusion.Result.Kind;
            LineStatus status;
            if (kind == ObjectiveResultKind.Succeeded) status = LineStatus.Passed;
            else if (kind == ObjectiveResultKind.WaitExpired && line.Classification == EffectiveClassification.Neutral) status = LineStatus.Neutral;
            else status = receipt.Continuation == ContinuationKind.Continue ? LineStatus.FailedContinue : LineStatus.FailedStop;
            return new LineAnswer(status, null, receipt.Continuation, null, TerminalPersistence.NotApplicable);
        }

        // [Constraint] the settlement of an Unanswered line whose exact read-back shows its own original attempt
        //   issued: Uncertain(DeliveryUnconfirmed) under that attempt with no observations, since none were returned.
        //   It claims no delivery, non-delivery, loss or result.
        internal static LineConclusion IssuedWithoutAnswer(string attempt)
        {
            return new LineConclusion(LineRecording.Uncertainty, null, UncertaintyKind.DeliveryUnconfirmed, null, attempt, false);
        }

        // [Constraint] the settlement of an Unanswered read-only line: nothing can be recorded for a missing response
        //   and nothing is fabricated; the command stays as committed and only the closing boundary remains.
        internal static LineConclusion Unresolved()
        {
            return new LineConclusion(LineRecording.Unresolved, null, UncertaintyKind.None, null, null, false);
        }

        // [Constraint] the settlement of an Unanswered line whose settled read-back shows its command Admitted with no
        //   issuance: nothing was issued, so nothing is recorded (positively established, never inferred) and its
        //   protection closes NotPerformed. Nothing, not Unasked: the provider call was made.
        internal static LineConclusion NotIssued()
        {
            return new LineConclusion(LineRecording.Nothing, null, UncertaintyKind.None, null, null, false);
        }

        // [Constraint] a retried line's answer from its committed command, read back exactly: Completed answers by its
        //   result and the committed continuation (Terminal, Durable, only when the revision's terminal names this
        //   command as its basis and the continuation is Stop; Succeeded Passed; a Neutral wait's expiry Neutral; any
        //   other kind FailedContinue or FailedStop). Unestablished (Stop, no terminal) where no final answer exists to
        //   freeze: an Uncertain command, a command still Admitted or Issued (unfinished), or no command read (a read
        //   that is Changing, Unavailable, Expired, Cancelled or refused). Nothing is asked again.
        internal static LineAnswer Retried(CommandFact fact, TerminalSnapshot terminal)
        {
            if (fact == null) return Plain(LineStatus.Unestablished);
            if (fact.Stage != CommandStage.Completed || fact.Result == null) return Plain(LineStatus.Unestablished);
            if (ElectedBy(terminal, fact.Admission.Reference) && fact.Continuation == ContinuationKind.Stop)
                return new LineAnswer(LineStatus.Terminal, null, ContinuationKind.Stop, terminal, TerminalPersistence.Durable);
            ObjectiveResultKind kind = fact.Result.Kind;
            LineStatus status;
            if (kind == ObjectiveResultKind.Succeeded) status = LineStatus.Passed;
            else if (kind == ObjectiveResultKind.WaitExpired && fact.Admission.Classification == EffectiveClassification.Neutral) status = LineStatus.Neutral;
            else status = fact.Continuation == ContinuationKind.Continue ? LineStatus.FailedContinue : LineStatus.FailedStop;
            return new LineAnswer(status, null, fact.Continuation, null, TerminalPersistence.NotApplicable);
        }

        // [Constraint] the terminal names this exact command as its basis (Command, its AdmissionId).
        private static bool ElectedBy(TerminalSnapshot terminal, CommandReference command)
        {
            return terminal != null && terminal.Basis != null && terminal.Basis.Kind == BasisKind.Command && command != null && string.Equals(terminal.Basis.FactId, command.AdmissionId);
        }

        // [Constraint] an answer with Stop, no terminal and NotApplicable persistence.
        internal static LineAnswer Plain(LineStatus status)
        {
            return new LineAnswer(status, null, ContinuationKind.Stop, null, TerminalPersistence.NotApplicable);
        }

        private static ObservedSession Session(SessionRef session)
        {
            if (session == null) return null;
            return new ObservedSession(session.SessionId, session.Occurrence);
        }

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
    }
}
