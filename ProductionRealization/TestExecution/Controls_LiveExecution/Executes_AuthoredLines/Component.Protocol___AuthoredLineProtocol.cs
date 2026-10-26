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
    //   protection once opened on every exit that returns an answer: at once, or, while that result is owed, through
    //   SettleOwed after it. An operation call that throws returns no answer to freeze, so the line records and closes
    //   nothing for it and the exception reaches the caller; that protection is then owned by capture's
    //   RetireCapture, which decides every protection still open. Local settings and read-only verifications or waits
    //   complete without issuance. A refused admission opens no protection.
    // [Constraint] Owns: one authored line's protocol, the line settings (LineStanding) and the custody of its lines
    //   and owed facts (LineCustody). Does not: own the run's standing or ending.
    // [Constraint] Protocol: LineOutcomeRules maps the one returned answer into its observations and outcome (the
    //   only place browser facts become record facts); this protocol orders the calls around it. The admission's
    //   Started is the context's Arrival. An establish-session line admits with an empty session id (no session
    //   exists before creation). Only an Established answer with a reference makes its session current; Failed,
    //   Refused or Unknown leave no current session. Only Ended clears the current session an end line named. Each
    //   Participant fact is recorded before the result. The full CommandReference as its admission answered it and
    //   that answer's EndedByLoss are kept as the one attribution pair (AttributedCommand). The timeline and the
    //   sealed execution facts show the same facts.
    // [Constraint] Protocol: a Refused(Foreign) answer to the pre-issuance route is no issuance certificate. Its one
    //   read-back is IExecutionRead.ReadExecution of the exact binding, matching the full committed CommandReference
    //   and then the original attempt; that read grants no effect permission, and AuthorizeEffect is never called for
    //   it (its settlement of this process's own landed issuance would answer FreshIssued, a new permission). The line
    //   records under its original attempt only when that read shows this attempt issued; a Changing, unreadable,
    //   stale or foreign read, another attempt or a still-unsettled write keeps its real refusal or owed standing.
    //   When the line's own cut has ended, its frozen facts stay for SettleOwed under that later call's own cut: no
    //   effect budget restarts and no new attempt is made to keep them.
    // [Constraint] Protocol: before admission a malformed line, a line arriving while another line's owed facts are
    //   still held (owed or refused), or a line whose cut already ended (elapsed first; withdrawal second) is answered
    //   Refused, Expired or Cancelled and nothing is called. An admission not Accepted or Existing creates nothing and
    //   answers Expired, Cancelled or Refused. After admission the line asks exactly one operation and never repeats
    //   it; its facts are frozen from that one answer and settled in order (LineOutcomeRules.Answer decides the line's
    //   answer from what was established). The sender of an owed line is whoever holds LineCustody's claim: Run for
    //   its own line, then at most one SettleOwed at a time; a concurrent SettleOwed answers Owed and sends nothing.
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
        private readonly LineCustody _custody = new LineCustody();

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
            if (context == null || context.Binding == null || context.Grant == null || !CommandSemantics.IsWellFormed(line)) return LineOutcomeRules.Plain(LineStatus.Refused);
            if (!_custody.TryBegin()) return LineOutcomeRules.Plain(LineStatus.Refused);
            CommandReference attributed = null;
            long endedByLoss = 0;
            try
            {
                string executionId = context.Binding.ExecutionId;
                string source;
                TimeSpan budget = _standing.Timeout(executionId, out source);
                var cut = new MonotonicCut(context.ArrivalTimestamp, budget);
                CutEnd early = cut.End(_time.GetElapsedTime(context.ArrivalTimestamp), cancellation.IsCancellationRequested);
                if (early == CutEnd.Expired) return LineOutcomeRules.Plain(LineStatus.Expired);
                if (early == CutEnd.Withdrawn) return LineOutcomeRules.Plain(LineStatus.Cancelled);
                SessionRef current;
                bool hasSession = _standing.TryCurrentSession(executionId, out current);
                string sessionId = line.Intent == CommandIntent.EstablishSession || !hasSession ? "" : current.SessionId;
                ProtectedCommandMeaning meaning = CommandSemantics.Meaning(line, sessionId, budget, source);
                AdmitResult admitted = _history.AdmitCommand(new AdmitRequest(context.Grant, meaning, context.Arrival, cut), cancellation);
                if (admitted == null || admitted.Status != AdmitStatus.Accepted && admitted.Status != AdmitStatus.Existing || admitted.Admission == null || admitted.Admission.Reference == null)
                    return LineOutcomeRules.Plain(Unadmitted(admitted));
                CommandAdmission admission = admitted.Admission;
                bool verification = CommandSemantics.IsVerification(line);
                _capture.RecordCommandBoundary(new BoundaryRequest(context.Grant, admission.Reference, BoundaryPhase.Start, null, verification, budget, context.Arrival, cut), cancellation);
                OwedLine frozen = Operate(context, line, admission, current, verification, budget, cut, cancellation, out endedByLoss);
                attributed = admission.Reference;
                _custody.Freeze(frozen);
                OwedLine settled = frozen;
                try
                {
                    settled = Settle(frozen, cut, cancellation);
                }
                finally
                {
                    _custody.Release(settled, OwedFactRules.Standing(settled) == OwedLineFacts.None);
                }
                return LineOutcomeRules.Answer(settled);
            }
            finally
            {
                _custody.Returned(attributed, endedByLoss);
            }
        }

        // [Constraint] Protocol: claims the held frozen facts and resends each one not yet durable, in order, with the
        //   exact frozen values under this call's cut; a Foreign read-back still owed is read again here. None when
        //   nothing is held, Owed while another caller holds them.
        public OwedLineFacts SettleOwed(MonotonicCut cut, CancellationToken cancellation)
        {
            OwedLine owed;
            OwedLineClaim claim = _custody.TryClaim(out owed);
            if (claim == OwedLineClaim.Nothing) return OwedLineFacts.None;
            if (claim == OwedLineClaim.Busy) return OwedLineFacts.Owed;
            OwedLine settled = owed;
            try
            {
                settled = Settle(owed, cut, cancellation);
            }
            finally
            {
                _custody.Release(settled, OwedFactRules.Standing(settled) == OwedLineFacts.None);
            }
            return OwedFactRules.Standing(settled);
        }

        public CommandReference AttributedCommand(long lossSequence)
        {
            return _custody.Attributed(lossSequence);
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
            if (CommandSemantics.IsLocalSetting(line.Intent))
            {
                TimeSpan requested = CommandSemantics.RequestedTimeout(line).Value;
                bool reset = line.Intent == CommandIntent.ResetOperationTimeout;
                bool applied = reset || CommandSemantics.InSettableRange(requested);
                if (reset) _standing.ResetTimeout(executionId);
                else if (applied) _standing.SetTimeout(executionId, requested);
                conclusion = LineOutcomeRules.OfSetting(applied);
            }
            else if (line.Intent == CommandIntent.EstablishSession)
            {
                attempt = CommandSemantics.AttemptId(command);
                SessionAnswer answer = _sessions.EstablishSession(new EstablishSessionRequest(context.Binding, context.Scope, line.Target, Attempt(context, command, attempt), cut), cancellation);
                conclusion = LineOutcomeRules.OfEstablish(answer, attempt, context.Arrival);
                if (answer != null)
                {
                    participants = LineOutcomeRules.Participants(executionId, answer);
                    end = answer.Observed;
                    endedByLoss = answer.EndedByLoss;
                    if (answer.Status == SessionStatus.Established && answer.Session != null) _standing.SessionEstablished(executionId, answer.Session);
                }
            }
            else if (line.Intent == CommandIntent.EndSession)
            {
                attempt = CommandSemantics.AttemptId(command);
                SessionEndAnswer answer = _sessions.EndSession(new EndSessionRequest(current, Attempt(context, command, attempt), cut), cancellation);
                conclusion = LineOutcomeRules.OfEnd(answer, current, attempt, context.Arrival);
                if (answer != null)
                {
                    end = answer.Observed;
                    endedByLoss = answer.EndedByLoss;
                    if (answer.Status == SessionEndStatus.Ended && current != null) _standing.SessionEnded(executionId, current);
                }
            }
            else
            {
                if (CommandSemantics.IsStateChanging(line.Intent)) attempt = CommandSemantics.AttemptId(command);
                EffectAttempt asked = attempt == null ? null : Attempt(context, command, attempt);
                EffectFacts facts = _effects.Perform(new PerformRequest(current, line.Intent, line.Target, line.ProtectedValue, line.ExpectedValues, asked, PollInterval, cut), cancellation);
                conclusion = LineOutcomeRules.OfEffect(line, facts, attempt, context.Arrival);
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
                _capture.RecordCommandBoundary(new BoundaryRequest(line.Grant, line.Command, LineOutcomeRules.EndingPhase(line), LineOutcomeRules.EndingTrigger(line), line.Verification, line.LineTimeout, line.End, cut), cancellation);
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
            ReadBackVerdict verdict = OwedFactRules.ReadBack(read, line.Command, line.OriginalAttempt);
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
