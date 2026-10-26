// ◆ One authored line's admission, protection, provider call and durable facts.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;

namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    // [Constraint] take the start time on arrival, admit once and protect from that start; the browser obtains fresh
    //   issuance itself with this line's EffectAttempt. Record the result under its issued attempt and close
    //   protection on every exit once opened. Local settings and read-only verifications or waits complete without
    //   issuance. A refused admission opens no protection.
    // [Constraint] Owns: one authored line's protocol and the line settings (LineStanding). Does not: own the run's
    //   standing or ending.
    // [Constraint] Protocol: observation mapping at the line boundary, the only place browser facts become record
    //   facts, building one CommandObservations from the operation's answer whatever its outcome: EffectFacts.Details
    //   stay its details; each EffectFacts.Polls entry becomes one ResultPoll with the same index, satisfied value and
    //   observation time (false stays false, never Absent); each EffectFacts.Diagnostics entry becomes one
    //   ResultDiagnostic with the same kind, bounded message, omitted bytes and observation time, and
    //   EffectFacts.DiagnosticsCollection its DiagnosticsCollection unchanged (a session line: NotCollected; a local
    //   setting: NotApplicable). The answer's ProviderCode, Started (EffectStarted), CompletionObserved and closing
    //   observation (EffectFacts.Ended or the session answer's Observed, as Observed) are copied unchanged, never
    //   replaced by arrival, admission or a later read; EffectObserved is the answer's DeliveryObserved (EffectFacts,
    //   SessionAnswer or SessionEndAnswer). Elapsed: when the context's Arrival and Observed are both present,
    //   ObservedDuration.Between(Arrival, Observed) is asked and its Value kept only if its Disposition is Observed;
    //   otherwise (no closing observation, an unestablished domain) Elapsed is null, never a zero, and no other clock
    //   is read. The admission's Started is the context's Arrival. An establish-session line admits with an empty
    //   session id (no session exists before creation). A SessionAnswer's non-null SessionRef, whatever its
    //   status, maps to Session (id and occurrence): a known association, not success. Only Established makes it
    //   current; Failed, Refused or Unknown leave no current session and a null reference claims none. An end-session
    //   line instead takes its Session from the exact EndSessionRequest, whatever the answer; SessionEndAnswer supplies
    //   no new identity. Only Ended clears that current session.
    // [Constraint] Protocol: outcome mapping, in order, from the answer's own facts, never from a loss merely read:
    //   - a conclusion (EffectFacts.Conclusion; Established or Ended is Succeeded, a session Failed is Failed, and a
    //     session Expired, its own cut lapsing before provider work, is Failed) records Completed with that kind and
    //     the observations, even when a loss was also observed: under its issued attempt after FreshIssued; with a
    //     null attempt for a read-only line; and for a state-changing line without FreshIssued, Failed with a null
    //     attempt through the record's narrow pre-issuance route, where the committed stage decides. A
    //     Refused(Foreign) there is no issuance certificate. Its one read-back is IExecutionRead.ReadExecution of the
    //     exact binding, matching the full committed CommandReference and then the original attempt; that read grants
    //     no effect permission, and AuthorizeEffect is never called for it (its settlement of this process's own
    //     landed issuance would answer FreshIssued, a new permission). The line records under its original attempt
    //     only when that read shows this attempt issued; a Changing, unreadable, stale or foreign read, another
    //     attempt or a still-unsettled write keeps its real refusal or owed standing. When the line's own cut has
    //     ended, its frozen facts stay for SettleOwed under that later call's own cut: no effect budget restarts and
    //     no new attempt is made to keep them;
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
    //   uncertainty. The full CommandReference as its admission answered it and that EndedByLoss are kept as the one
    //   attribution pair (AttributedCommand). Each process the answer reports in Members is recorded once as a
    //   Participant lifecycle fact (exact PID and start time) before the result. Nothing is added, merged or
    //   truncated further, so the browser's bounds and omissions are kept exactly; no browser type reaches the
    //   record. The timeline and the sealed execution facts show the same facts. Observations never feed
    //   classification or outcome rules.
    // [Constraint] Protocol: before admission a malformed line, a line arriving while another line's frozen facts are
    //   still held (owed or refused), or a line whose cut already ended (elapsed first; withdrawal second) is answered
    //   Refused, Expired or Cancelled and nothing is called. An admission not Accepted or Existing creates nothing and
    //   answers Expired, Cancelled or Refused. After admission the line asks exactly one operation and never repeats
    //   it; its facts are frozen from that one answer and settled in order (OperationFacts.Answer decides the line's
    //   answer from what became durable). The settlement owner is whoever holds LineSettlement's claim: Run for its
    //   own line, then at most one SettleOwed at a time; a concurrent SettleOwed answers Owed and sends nothing.
    internal sealed class AuthoredLineProtocol : ILineExecution
    {
        // [Constraint] REQ-021's existing bounded polling interval, private to this owner and passed unchanged in every
        //   PerformRequest; it never repeats an action.
        private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(20);
        private readonly IExecutionHistoryRecord _history;
        private readonly IExecutionRead _read;
        private readonly IBrowserSessions _sessions;
        private readonly IBrowserEffects _effects;
        private readonly ICaptureControl _capture;
        private readonly TimeProvider _time;
        private readonly LineStanding _standing = new LineStanding();
        private readonly LineSettlement _settlement = new LineSettlement();

        internal AuthoredLineProtocol(IExecutionHistoryRecord history, IExecutionRead read, IBrowserSessions sessions, IBrowserEffects effects, ICaptureControl capture, TimeProvider time)
        {
            _history = history;
            _read = read;
            _sessions = sessions;
            _effects = effects;
            _capture = capture;
            _time = time;
        }

        public LineAnswer Run(LineContext context, Mega.TestExecution.Controls_LiveExecution.AuthoredLine line, CancellationToken cancellation)
        {
            if (context == null || context.Binding == null || context.Grant == null || !CommandSemantics.IsWellFormed(line)) return OperationFacts.Plain(LineStatus.Refused);
            if (!_settlement.TryBegin()) return OperationFacts.Plain(LineStatus.Refused);
            CommandReference attributed = null;
            long endedByLoss = 0;
            try
            {
                string executionId = context.Binding.ExecutionId;
                string source;
                TimeSpan budget = _standing.Timeout(executionId, out source);
                var cut = new MonotonicCut(context.ArrivalTimestamp, budget);
                CutEnd early = cut.End(_time.GetElapsedTime(context.ArrivalTimestamp), cancellation.IsCancellationRequested);
                if (early == CutEnd.Expired) return OperationFacts.Plain(LineStatus.Expired);
                if (early == CutEnd.Withdrawn) return OperationFacts.Plain(LineStatus.Cancelled);
                SessionRef current;
                bool hasSession = _standing.TryCurrentSession(executionId, out current);
                string sessionId = line.Intent == CommandIntent.EstablishSession || !hasSession ? "" : current.SessionId;
                ProtectedCommandMeaning meaning = CommandSemantics.Meaning(line, sessionId, budget, source);
                AdmitResult admitted = _history.AdmitCommand(new AdmitRequest(context.Grant, meaning, context.Arrival, cut), cancellation);
                if (admitted == null || admitted.Status != AdmitStatus.Accepted && admitted.Status != AdmitStatus.Existing || admitted.Admission == null || admitted.Admission.Reference == null)
                    return OperationFacts.Plain(Unadmitted(admitted));
                CommandAdmission admission = admitted.Admission;
                bool verification = OperationFacts.IsVerification(line);
                _capture.RecordCommandBoundary(new BoundaryRequest(context.Grant, admission.Reference, BoundaryPhase.Start, null, verification, budget, context.Arrival, cut), cancellation);
                OwedLine frozen = Operate(context, line, admission, current, verification, budget, cut, cancellation, out endedByLoss);
                attributed = admission.Reference;
                _settlement.Freeze(frozen);
                OwedLine settled = frozen;
                try
                {
                    settled = Settle(frozen, cut, cancellation);
                }
                finally
                {
                    _settlement.Release(settled, OperationFacts.Standing(settled) == OwedLineFacts.None);
                }
                return OperationFacts.Answer(settled);
            }
            finally
            {
                _settlement.Returned(attributed, endedByLoss);
            }
        }

        // [Constraint] Protocol: claims the held frozen facts and resends each one not yet durable, in order, with the
        //   exact frozen values under this call's cut; a Foreign read-back still owed is read again here. None when
        //   nothing is held, Owed while another caller holds them.
        public OwedLineFacts SettleOwed(MonotonicCut cut, CancellationToken cancellation)
        {
            OwedLine owed;
            SettlementClaim claim = _settlement.TryClaim(out owed);
            if (claim == SettlementClaim.Nothing) return OwedLineFacts.None;
            if (claim == SettlementClaim.Busy) return OwedLineFacts.Owed;
            OwedLine settled = owed;
            try
            {
                settled = Settle(owed, cut, cancellation);
            }
            finally
            {
                _settlement.Release(settled, OperationFacts.Standing(settled) == OwedLineFacts.None);
            }
            return OperationFacts.Standing(settled);
        }

        public CommandReference AttributedCommand(long lossSequence)
        {
            return _settlement.Attributed(lossSequence);
        }

        // [Constraint] the one operation of an admitted line, and its frozen facts. A setting applies to later lines
        //   only when it is applied (a set within range, or a reset); the current session changes only on an
        //   Established answer with a reference, or on Ended for the exact session the end line named.
        private OwedLine Operate(LineContext context, Mega.TestExecution.Controls_LiveExecution.AuthoredLine line, CommandAdmission admission, SessionRef current, bool verification, TimeSpan budget, MonotonicCut cut, CancellationToken cancellation, out long endedByLoss)
        {
            endedByLoss = 0;
            string executionId = context.Binding.ExecutionId;
            CommandReference command = admission.Reference;
            ImmutableArray<LifecycleFact> participants = ImmutableArray<LifecycleFact>.Empty;
            ObservationTime end = null;
            string attempt = null;
            LineConclusion conclusion;
            if (OperationFacts.IsLocalSetting(line.Intent))
            {
                TimeSpan requested = CommandSemantics.RequestedTimeout(line).Value;
                bool reset = line.Intent == CommandIntent.ResetOperationTimeout;
                bool applied = reset || CommandSemantics.InSettableRange(requested);
                if (reset) _standing.ResetTimeout(executionId);
                else if (applied) _standing.SetTimeout(executionId, requested);
                conclusion = OperationFacts.OfSetting(applied);
            }
            else if (line.Intent == CommandIntent.EstablishSession)
            {
                attempt = OperationFacts.AttemptId(command);
                SessionAnswer answer = _sessions.EstablishSession(new EstablishSessionRequest(context.Binding, context.Scope, line.Target, Attempt(context, command, attempt), cut), cancellation);
                conclusion = OperationFacts.OfEstablish(answer, attempt, context.Arrival);
                if (answer != null)
                {
                    participants = OperationFacts.Participants(executionId, answer);
                    end = answer.Observed;
                    endedByLoss = answer.EndedByLoss;
                    if (answer.Status == SessionStatus.Established && answer.Session != null) _standing.SessionEstablished(executionId, answer.Session);
                }
            }
            else if (line.Intent == CommandIntent.EndSession)
            {
                attempt = OperationFacts.AttemptId(command);
                SessionEndAnswer answer = _sessions.EndSession(new EndSessionRequest(current, Attempt(context, command, attempt), cut), cancellation);
                conclusion = OperationFacts.OfEnd(answer, current, attempt, context.Arrival);
                if (answer != null)
                {
                    end = answer.Observed;
                    endedByLoss = answer.EndedByLoss;
                    if (answer.Status == SessionEndStatus.Ended && current != null) _standing.SessionEnded(executionId, current);
                }
            }
            else
            {
                if (OperationFacts.IsStateChanging(line.Intent)) attempt = OperationFacts.AttemptId(command);
                EffectAttempt asked = attempt == null ? null : Attempt(context, command, attempt);
                EffectFacts facts = _effects.Perform(new PerformRequest(current, line.Intent, line.Target, line.ProtectedValue, line.ExpectedValues, asked, PollInterval, cut), cancellation);
                conclusion = OperationFacts.OfEffect(line, facts, attempt, context.Arrival);
                if (facts != null)
                {
                    end = facts.Ended;
                    endedByLoss = facts.EndedByLoss;
                }
            }
            var standings = new FactStanding[participants.Length];
            for (int at = 0; at < standings.Length; at++) standings[at] = FactStanding.Owed;
            return new OwedLine(context.Grant, command, admission.Revision, admission.Classification, verification, budget, participants, ImmutableArray.Create(standings), conclusion, attempt, conclusion.AttemptId, false, FactStanding.Owed, null, end, FactStanding.Owed);
        }

        // [Constraint] Participants, then the result or uncertainty, then the closing boundary; a value still owed
        //   stops the later ones, a refused one does not. The closing boundary is settled once capture answered it
        //   (capture owns its windows from there).
        private OwedLine Settle(OwedLine line, MonotonicCut cut, CancellationToken cancellation)
        {
            var standings = new FactStanding[line.ParticipantStandings.Length];
            for (int at = 0; at < standings.Length; at++) standings[at] = line.ParticipantStandings[at];
            for (int at = 0; at < standings.Length; at++)
            {
                if (standings[at] == FactStanding.Durable) continue;
                LifecycleAnswer answer = _history.RecordLifecycle(new LifecycleRequest(line.Grant, line.Participants[at], cut), cancellation);
                standings[at] = Participant(answer);
                if (standings[at] == FactStanding.Owed) return WithParticipants(line, standings);
            }
            line = WithParticipants(line, standings);
            if (line.Conclusion.Recording != LineRecording.Nothing && line.ResultStanding != FactStanding.Durable)
            {
                line = RecordConclusion(line, cut, cancellation);
                if (line.ResultStanding == FactStanding.Owed) return line;
            }
            if (line.BoundaryStanding != FactStanding.Durable)
            {
                _capture.RecordCommandBoundary(new BoundaryRequest(line.Grant, line.Command, OperationFacts.EndingPhase(line), OperationFacts.EndingTrigger(line), line.Verification, line.LineTimeout, line.End, cut), cancellation);
                line = new OwedLine(line.Grant, line.Command, line.AdmissionRevision, line.Classification, line.Verification, line.LineTimeout, line.Participants, line.ParticipantStandings, line.Conclusion, line.OriginalAttempt, line.RecordedAttempt, line.ReadBackOwed, line.ResultStanding, line.Receipt, line.End, FactStanding.Durable);
            }
            return line;
        }

        // [Constraint] an uncertainty under its frozen attempt; a result under its recorded attempt, where a
        //   Refused(Foreign) answer to the null-attempt pre-issuance route of a line that asked issuance leads to the
        //   one exact read-back (IExecutionRead, the binding, pinned at the admission's revision, this call's cut) and,
        //   only on Issued, to the same result under the original attempt. Owed and Foreign verdicts keep the
        //   read-back owed; no other attempt, no issuance request and no browser call follows.
        private OwedLine RecordConclusion(OwedLine line, MonotonicCut cut, CancellationToken cancellation)
        {
            LineConclusion conclusion = line.Conclusion;
            if (conclusion.Recording == LineRecording.Uncertainty)
            {
                UncertaintyAnswer uncertain = _history.RecordCommandUncertainty(new UncertaintyRequest(line.Grant, line.Command, line.RecordedAttempt, conclusion.Uncertainty, conclusion.Observations, cut), cancellation);
                return WithResult(line, line.RecordedAttempt, false, Recorded(uncertain == null ? ResultStatus.Unavailable : uncertain.Status), null);
            }
            string attempt = line.RecordedAttempt;
            if (!line.ReadBackOwed)
            {
                ResultAnswer first = _history.RecordCommandResult(new ResultRequest(line.Grant, line.Command, attempt, conclusion.Result, cut), cancellation);
                ResultStatus status = first == null ? ResultStatus.Unavailable : first.Status;
                bool foreign = status == ResultStatus.Refused && first.Refusal == RefusalExplanation.Foreign && attempt == null && line.OriginalAttempt != null;
                if (!foreign) return WithResult(line, attempt, false, Recorded(status), Recorded(status) == FactStanding.Durable ? first.Receipt : null);
            }
            ReadExecutionResult read = _read.ReadExecution(new ReadExecutionRequest(line.Grant.Binding, line.AdmissionRevision, "", cut), cancellation);
            ReadBackVerdict verdict = OperationFacts.ReadBack(read, line.Command, line.OriginalAttempt);
            if (verdict == ReadBackVerdict.Owed) return WithResult(line, attempt, true, FactStanding.Owed, null);
            if (verdict == ReadBackVerdict.Foreign) return WithResult(line, attempt, true, FactStanding.Refused, null);
            ResultAnswer issued = _history.RecordCommandResult(new ResultRequest(line.Grant, line.Command, line.OriginalAttempt, conclusion.Result, cut), cancellation);
            ResultStatus issuedStatus = issued == null ? ResultStatus.Unavailable : issued.Status;
            return WithResult(line, line.OriginalAttempt, false, Recorded(issuedStatus), Recorded(issuedStatus) == FactStanding.Durable ? issued.Receipt : null);
        }

        private static EffectAttempt Attempt(LineContext context, CommandReference command, string attempt)
        {
            return new EffectAttempt(context.Grant, command, attempt, EffectReason.First, null);
        }

        private static LineStatus Unadmitted(AdmitResult admitted)
        {
            if (admitted != null && admitted.Status == AdmitStatus.Expired) return LineStatus.Expired;
            if (admitted != null && admitted.Status == AdmitStatus.Cancelled) return LineStatus.Cancelled;
            return LineStatus.Refused;
        }

        private static FactStanding Participant(LifecycleAnswer answer)
        {
            if (answer == null) return FactStanding.Owed;
            switch (answer.Status)
            {
                case LifecycleStatus.Accepted:
                case LifecycleStatus.ExistingFact:
                case LifecycleStatus.AppendedAfterTerminal:
                    return FactStanding.Durable;
                case LifecycleStatus.Refused:
                    return FactStanding.Refused;
                default:
                    return FactStanding.Owed;
            }
        }

        private static FactStanding Recorded(ResultStatus status)
        {
            if (status == ResultStatus.Accepted || status == ResultStatus.Existing) return FactStanding.Durable;
            return status == ResultStatus.Refused ? FactStanding.Refused : FactStanding.Owed;
        }

        private static OwedLine WithParticipants(OwedLine line, FactStanding[] standings)
        {
            return new OwedLine(line.Grant, line.Command, line.AdmissionRevision, line.Classification, line.Verification, line.LineTimeout, line.Participants, ImmutableArray.Create(standings), line.Conclusion, line.OriginalAttempt, line.RecordedAttempt, line.ReadBackOwed, line.ResultStanding, line.Receipt, line.End, line.BoundaryStanding);
        }

        private static OwedLine WithResult(OwedLine line, string recordedAttempt, bool readBackOwed, FactStanding standing, CommandReceipt receipt)
        {
            return new OwedLine(line.Grant, line.Command, line.AdmissionRevision, line.Classification, line.Verification, line.LineTimeout, line.Participants, line.ParticipantStandings, line.Conclusion, line.OriginalAttempt, recordedAttempt, readBackOwed, standing, receipt, line.End, line.BoundaryStanding);
        }
    }
}
