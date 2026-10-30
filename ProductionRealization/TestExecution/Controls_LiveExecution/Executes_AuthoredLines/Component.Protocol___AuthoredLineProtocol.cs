// ◆ One authored line's admission, protection, provider call and durable facts.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;

namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    // [Constraint] take the start time on arrival, admit once and protect from that start; the browser obtains fresh
    //   issuance itself with this line's EffectAttempt. Record the result under its issued attempt and close
    //   protection once opened on every exit with a frozen answer: at once, or, while that result is owed, through
    //   SettleOwed after it. Local settings and read-only verifications or waits complete without issuance. A refused
    //   admission opens no protection.
    // [Constraint] Protocol: exceptional exit. Once admitted, and before its protection or provider call is asked, the
    //   line is held in LineCustody as its provisional owed line: exact CommandReference, original attempt and frozen
    //   terms, Unasked until its provider call is asked, then Unanswered. An exception reaches the caller unchanged.
    //   - after the answer is frozen (a record or capture call while settling): the frozen facts stay owed and
    //     SettleOwed resends exactly the values not yet established;
    //   - before any provider call (the Start boundary): nothing was issued, so nothing is recorded and SettleOwed
    //     closes its protection NotPerformed;
    //   - after the provider call was asked (Unanswered: it threw, or returned no answer, null, when Run answers
    //     Unestablished instead of throwing): issuance may or may not have happened, so nothing is
    //     inferred from the missing answer (it is not non-delivery, NotPerformed, provider loss or success). SettleOwed
    //     settles it by the one exact read-back of the committed command (never AuthorizeEffect, never a browser
    //     call): this attempt issued records Uncertain(DeliveryUnconfirmed) under the original attempt with no
    //     observations, then closes EndFailed with no class and no endpoint; a settled revision holding the command
    //     Admitted with no issuance records nothing and closes NotPerformed; another attempt or no such command is
    //     kept refused (EndFailed, no class); a Changing or unreadable read stays owed and is read again. A line that
    //     asked no issuance (a read-only verification or wait) and returned no response is not NotPerformed: its
    //     command stays as committed (Admitted, unfinished), nothing is recorded or fabricated for it (no result,
    //     observations, CompletionUnobserved or ProviderLost), and its protection closes EndFailed with no class and
    //     no endpoint (Unresolved).
    //   After an exit before a frozen answer (Unasked or Unanswered) no further line begins in this unit (Run
    //   answers Refused), even once it is settled, so nothing replays or follows it, and AttributedCommand names no
    //   loss for it; after a frozen answer the line is held only until its facts are established. ExecutionLifecycle
    //   drives the settlement through SettleOwed at Execute entry, its late facts and its ending, and closes its own
    //   admission on the caught exception; no other line or runner End is needed. An exception from AdmitCommand
    //   itself holds nothing: no admitted identity is known, and the record alone decides whether that admission
    //   landed.
    // [Constraint] Protocol: clock. The line reads no arrival clock: it runs only on the raw arrival timestamp and
    //   observation of one returned ClockReading. When ReadClock answered null, no reading exists and
    //   ExecutionLifecycle has no LineContext to give: this unit then stamps no cut, admits nothing, asks no effect
    //   and manufactures no 0, endpoint, domain or budget, and that line's known facts stay on the lifecycle's
    //   unestablished or owed course.
    //   A returned reading whose Observed domain is null or empty is used as given: its raw timestamp stamps the cut,
    //   its Observed is the admission's Started unchanged, and no Elapsed is derived from it.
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
    //   Cuts: the line's arrival cut (MonotonicCut(ArrivalTimestamp, the line's budget), never restarted or
    //   enlarged) covers admission, the Start boundary, the session lookup and all browser work, and is passed
    //   unchanged to each of those seams. Once the operation has answered, Run stamps one settlement cut
    //   (SettlementBound from that moment) for recording the already-obtained answer: Participant facts, the result or
    //   uncertainty and the closing boundary. That cut authorizes no browser operation, issuance, replay or fresh
    //   lookup and changes no frozen fact (elapsed time, result, original attempt, ending phase, endpoint), so a
    //   delay in recording adds no footage and changes no verdict; every stage and retry within it consumes its same
    //   remaining budget. A value the record could not make durable within it (expired, unavailable or refused) stays
    //   owed in LineCustody for SettleOwed under that later call's own cut: no effect budget restarts and no new
    //   attempt is made, and the line answers Unestablished, never FailedContinue over an owed result. The caller's
    //   withdrawal and the execution deadline keep their authority: the caller's token reaches every record and
    //   capture call.
    // [Constraint] Protocol: before admission a malformed line, a line arriving while another line's owed facts are
    //   still held (owed or refused), or a line whose cut already ended (elapsed first; withdrawal second) is answered
    //   Refused, Expired or Cancelled and nothing is called. An admission not Accepted or Existing creates nothing
    //   here and answers Expired, Cancelled, Unestablished (Uncertain: the admission may have landed) or Refused,
    //   whose Message names the record's actual AdmitStatus and RefusalExplanation (Unadmitted); an
    //   Existing one is a retried line (Retried). After an Accepted admission the line asks exactly one operation and
    //   never repeats it; its facts are frozen from that one answer
    //   and settled in order (LineOutcomeRules.Answer decides the line's answer from what was established). The
    //   sender of an owed line is whoever holds LineCustody's claim: Run for its own line, then at most one
    //   SettleOwed at a time; a concurrent SettleOwed answers Owed and sends nothing.
    internal sealed class AuthoredLineProtocol : ILineExecution
    {
        // [Constraint] REQ-021's existing bounded polling interval, private to this owner and passed unchanged in every
        //   PerformRequest; it never repeats an action.
        private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(20);
        // [Constraint] the one bounded attempt to record an operation's already-obtained answer (Participant facts,
        //   then the result or uncertainty, then the closing boundary): ten seconds, private to this owner and stamped
        //   once from the moment the operation returned. It is not an operation budget, never restarts or extends the
        //   line's cut, and authorizes no browser call.
        private static readonly TimeSpan SettlementBound = TimeSpan.FromSeconds(10);
        private readonly IExecutionHistoryRecord _history;
        private readonly IExecutionRead _read;
        private readonly IBrowserSessions _sessions;
        private readonly IBrowserEffects _effects;
        private readonly ICaptureControl _capture;
        private readonly TimeProvider _time;
        private readonly ExecutionReadPageBudget _readPageBudget;
        private readonly ExecutionReadWorkBudget _readWorkBudget;
        private readonly LineStanding _standing = new LineStanding();
        private readonly LineCustody _custody = new LineCustody();

        internal AuthoredLineProtocol(IExecutionHistoryRecord history, IExecutionRead read, IBrowserSessions sessions, IBrowserEffects effects, ICaptureControl capture, TimeProvider time, ExecutionReadPageBudget readPageBudget, ExecutionReadWorkBudget readWorkBudget)
        {
            _history = history;
            _read = read;
            _sessions = sessions;
            _effects = effects;
            _capture = capture;
            _time = time;
            _readPageBudget = readPageBudget;
            _readWorkBudget = readWorkBudget;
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
                    return Unadmitted(admitted);
                CommandAdmission admission = admitted.Admission;
                if (admitted.Status == AdmitStatus.Existing) return Retried(context, admission, cut, cancellation);
                bool verification = CommandSemantics.IsVerification(line);
                string attempt = CommandSemantics.AttemptFor(line, admission.Reference);
                OwedLine unasked = Provisional(context, admission, attempt, verification, budget, LineRecording.Unasked);
                _custody.Acting(unasked);
                _capture.RecordCommandBoundary(new BoundaryRequest(context.Grant, admission.Reference, BoundaryPhase.Start, null, verification, budget, context.Arrival, cut), cancellation);
                OwedLine frozen = Operate(context, line, admission, current, unasked, verification, budget, cut, cancellation, out endedByLoss);
                if (frozen == null) return LineOutcomeRules.Plain(LineStatus.Unestablished);
                var settlement = new MonotonicCut(_time.GetTimestamp(), SettlementBound);
                attributed = admission.Reference;
                _custody.Freeze(frozen);
                OwedLine settled = frozen;
                try
                {
                    Settle(ref settled, settlement, cancellation);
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
        //   exact frozen values under this call's cut; a read-back still owed (Foreign or Unanswered) is read again
        //   here. None when nothing is held, Owed while another caller holds them; otherwise OwedFactRules.Standing.
        public OwedLineFacts SettleOwed(MonotonicCut cut, CancellationToken cancellation)
        {
            OwedLine owed;
            OwedLineClaim claim = _custody.TryClaim(out owed);
            if (claim == OwedLineClaim.Nothing) return OwedLineFacts.None;
            if (claim == OwedLineClaim.Busy) return OwedLineFacts.Owed;
            OwedLine settled = owed;
            try
            {
                Settle(ref settled, cut, cancellation);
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

        // [Constraint] the one operation of an admitted line under the attempt Run already holds in custody (null
        //   for a line that asks no issuance), and its frozen facts. A setting applies to later lines only when it is
        //   applied (a set within range, or a reset); the current session changes only on an Established answer with
        //   a reference, or on Ended for the exact session the end line named. An absent (null) provider answer is no
        //   answer: nothing is frozen (null), so the line stays held Unanswered exactly as if the call had thrown.
        //   A session line gives the browser its exact authored target, never normalized: EstablishSession's
        //   StartLocation and EndSession's AuthoredTarget; for an end line the current SessionRef alone selects the
        //   session closed.
        private OwedLine Operate(LineContext context, Mega.TestExecution.Controls_LiveExecution.AuthoredLine line, CommandAdmission admission, SessionRef current, OwedLine unasked, bool verification, TimeSpan budget, MonotonicCut cut, CancellationToken cancellation, out long endedByLoss)
        {
            endedByLoss = 0;
            string attempt = unasked.OriginalAttempt;
            OwedLine unanswered = WithConclusion(unasked, new LineConclusion(LineRecording.Unanswered, null, UncertaintyKind.None, null, null, false));
            string executionId = context.Binding.ExecutionId;
            CommandReference command = admission.Reference;
            ImmutableArray<LifecycleFact> participants = ImmutableArray<LifecycleFact>.Empty;
            ObservationTime end = null;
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
                _custody.Acting(unanswered);
                SessionAnswer answer = _sessions.EstablishSession(new EstablishSessionRequest(context.Binding, context.Scope, line.Target, Attempt(context, command, attempt), cut), cancellation);
                if (answer == null) return null;
                conclusion = LineOutcomeRules.OfEstablish(answer, attempt, context.Arrival);
                participants = LineOutcomeRules.Participants(executionId, answer);
                end = answer.Observed;
                endedByLoss = answer.EndedByLoss;
                if (answer.Status == SessionStatus.Established && answer.Session != null) _standing.SessionEstablished(executionId, answer.Session);
            }
            else if (line.Intent == CommandIntent.EndSession)
            {
                _custody.Acting(unanswered);
                SessionEndAnswer answer = _sessions.EndSession(new EndSessionRequest(current, line.Target, Attempt(context, command, attempt), cut), cancellation);
                if (answer == null) return null;
                conclusion = LineOutcomeRules.OfEnd(answer, current, attempt, context.Arrival);
                end = answer.Observed;
                endedByLoss = answer.EndedByLoss;
                if (answer.Status == SessionEndStatus.Ended && current != null) _standing.SessionEnded(executionId, current);
            }
            else
            {
                EffectAttempt asked = attempt == null ? null : Attempt(context, command, attempt);
                _custody.Acting(unanswered);
                EffectFacts facts = _effects.Perform(new PerformRequest(current, line.Intent, line.Target, line.ProtectedValue, line.ExpectedValues, asked, PollInterval, cut, line.ReadSelection), cancellation);
                if (facts == null) return null;
                conclusion = LineOutcomeRules.OfEffect(line, facts, attempt, context.Arrival);
                end = facts.Ended;
                endedByLoss = facts.EndedByLoss;
            }
            var standings = new FactStanding[participants.Length];
            for (int at = 0; at < standings.Length; at++) standings[at] = FactStanding.Owed;
            return new OwedLine(context.Grant, command, admission.Revision, admission.Classification, verification, budget, participants, ImmutableArray.Create(standings), conclusion, attempt, conclusion.AttemptId, false, FactStanding.Owed, null, end, FactStanding.Owed);
        }

        // [Constraint] Participants, then the result or uncertainty, then the closing boundary; a value still owed
        //   stops the later ones, a refused one does not. The closing boundary is settled once capture answered it
        //   (capture owns its windows from there). Each established value is kept in line at once, so an exception
        //   leaves exactly the values not yet established owed.
        private void Settle(ref OwedLine line, MonotonicCut cut, CancellationToken cancellation)
        {
            var standings = new FactStanding[line.ParticipantStandings.Length];
            for (int at = 0; at < standings.Length; at++) standings[at] = line.ParticipantStandings[at];
            for (int at = 0; at < standings.Length; at++)
            {
                if (standings[at] == FactStanding.Durable) continue;
                LifecycleAnswer answer = _history.RecordLifecycle(new LifecycleRequest(line.Grant, line.Participants[at], cut), cancellation);
                standings[at] = Participant(answer);
                line = WithParticipants(line, standings);
                if (standings[at] == FactStanding.Owed) return;
            }
            if (OwedFactRules.Records(line.Conclusion.Recording) && line.ResultStanding != FactStanding.Durable)
            {
                line = RecordConclusion(line, cut, cancellation);
                if (OwedFactRules.Records(line.Conclusion.Recording) && line.ResultStanding == FactStanding.Owed) return;
            }
            if (line.BoundaryStanding != FactStanding.Durable)
            {
                _capture.RecordCommandBoundary(new BoundaryRequest(line.Grant, line.Command, LineOutcomeRules.EndingPhase(line), LineOutcomeRules.EndingTrigger(line), line.Verification, line.LineTimeout, line.End, cut), cancellation);
                line = new OwedLine(line.Grant, line.Command, line.AdmissionRevision, line.Classification, line.Verification, line.LineTimeout, line.Participants, line.ParticipantStandings, line.Conclusion, line.OriginalAttempt, line.RecordedAttempt, line.ReadBackOwed, line.ResultStanding, line.Receipt, line.End, FactStanding.Durable);
            }
        }

        // [Constraint] an uncertainty under its frozen attempt; a result under its recorded attempt, where a
        //   Refused(Foreign) answer to the null-attempt pre-issuance route of a line that asked issuance leads to the
        //   one exact read-back (IExecutionRead, the binding, pinned at the admission's revision, this call's cut) and,
        //   only on Issued, to the same result under the original attempt. Owed and Foreign verdicts keep the
        //   read-back owed; no other attempt, no issuance request and no browser call follows.
        private OwedLine RecordConclusion(OwedLine line, MonotonicCut cut, CancellationToken cancellation)
        {
            if (line.Conclusion.Recording == LineRecording.Unanswered)
            {
                line = SettleUnanswered(line, cut, cancellation);
                if (line.Conclusion.Recording != LineRecording.Uncertainty) return line;
            }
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
            ReadExecutionResult read = ReadSelected(line.Grant.Binding, line.AdmissionRevision, null, ExecutionReadSelection.ForCommandReference(line.Command), cut, cancellation);
            ReadBackVerdict verdict = OwedFactRules.ReadBack(read, line.Command, line.OriginalAttempt);
            if (verdict == ReadBackVerdict.Owed || verdict == ReadBackVerdict.NotIssued) return WithResult(line, attempt, true, FactStanding.Owed, null);
            if (verdict == ReadBackVerdict.Foreign) return WithResult(line, attempt, true, FactStanding.Refused, null);
            ResultAnswer issued = _history.RecordCommandResult(new ResultRequest(line.Grant, line.Command, line.OriginalAttempt, conclusion.Result, cut), cancellation);
            ResultStatus issuedStatus = issued == null ? ResultStatus.Unavailable : issued.Status;
            return WithResult(line, line.OriginalAttempt, false, Recorded(issuedStatus), Recorded(issuedStatus) == FactStanding.Durable ? issued.Receipt : null);
        }

        // [Constraint] an Unanswered line's settlement, by the one exact read-back (IExecutionRead, the binding, pinned
        //   at the admission's revision, this call's cut); never AuthorizeEffect, never a browser call. A line that
        //   asked no issuance (a read-only verification or wait) has nothing the record can hold for a missing
        //   response: Unresolved, with no read. Issued under the original attempt: Uncertain(DeliveryUnconfirmed), no
        //   observations, under that attempt. NotIssued: nothing is recorded and its protection closes NotPerformed.
        //   Foreign: kept refused.
        //   Owed: kept owed and read again by the next SettleOwed.
        private OwedLine SettleUnanswered(OwedLine line, MonotonicCut cut, CancellationToken cancellation)
        {
            if (line.OriginalAttempt == null) return WithConclusion(line, LineOutcomeRules.Unresolved());
            ReadExecutionResult read = ReadSelected(line.Grant.Binding, line.AdmissionRevision, null, ExecutionReadSelection.ForCommandReference(line.Command), cut, cancellation);
            ReadBackVerdict verdict = OwedFactRules.ReadBack(read, line.Command, line.OriginalAttempt);
            if (verdict == ReadBackVerdict.Owed) return WithResult(line, null, false, FactStanding.Owed, null);
            if (verdict == ReadBackVerdict.Foreign) return WithResult(line, null, false, FactStanding.Refused, null);
            if (verdict == ReadBackVerdict.NotIssued) return WithConclusion(line, LineOutcomeRules.NotIssued());
            OwedLine issued = WithConclusion(line, LineOutcomeRules.IssuedWithoutAnswer(line.OriginalAttempt));
            return WithResult(issued, line.OriginalAttempt, false, FactStanding.Owed, null);
        }

        // [Constraint] Protocol: a retried line (admission Existing: the record already holds this exact command) asks
        //   no operation and opens no protection, so nothing is observed or effected twice and no earlier issuance is
        //   adopted. It answers from the committed command, read back exactly under its own cut
        //   (LineOutcomeRules.Retried), and holds or attributes nothing.
        private LineAnswer Retried(LineContext context, CommandAdmission admission, MonotonicCut cut, CancellationToken cancellation)
        {
            ReadExecutionResult read = ReadSelected(context.Binding, admission.Revision, null, ExecutionReadSelection.ForCommandReference(admission.Reference), cut, cancellation);
            CommandFact fact = OwedFactRules.Committed(read, admission.Reference);
            if (fact == null) return LineOutcomeRules.Retried(null, null);
            if (fact.Stage != CommandStage.Completed || fact.Result == null) return LineOutcomeRules.Retried(fact, null);
            ReadExecutionResult summary = ReadSelected(context.Binding, admission.Revision, read.Page.Pin, ExecutionReadSelection.ForSummary(), cut, cancellation);
            if (summary == null || summary.Status != ReadExecutionStatus.Ready || summary.Page == null || summary.Page.Summary == null)
                return LineOutcomeRules.Retried(null, null);
            return LineOutcomeRules.Retried(fact, summary.Page.Summary.Terminal);
        }

        // [Constraint] this line's exact read-back and same-pin terminal summary share the original call cut. Only
        //   trusted advancing scan state is continued; all issued state is released even on withdrawal or failure.
        private ReadExecutionResult ReadSelected(ExecutionBinding binding, long minimumRevision, ExecutionHistoryPin exactPin,
            ExecutionReadSelection selection, MonotonicCut cut, CancellationToken cancellation)
        {
            ExecutionReadCursor cursor = null;
            ExecutionHistoryPin captured = exactPin;
            long passes = -1;
            long offset = -1;
            try
            {
                while (true)
                {
                    CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                    if (end != CutEnd.None) return ReadStopped(end == CutEnd.Expired ? ReadExecutionStatus.Expired : ReadExecutionStatus.Cancelled);
                    var request = new ReadExecutionRequest(binding, new ExecutionReadExpectation(exactPin, minimumRevision, null),
                        selection, _readPageBudget, _readWorkBudget, cursor, cut);
                    ReadExecutionResult read = _read.ReadExecution(request, cancellation);
                    ExecutionReadProgress progress = read == null ? null : read.Progress;
                    if (progress != null && progress.Continuation != null) cursor = progress.Continuation;
                    if (read != null && read.Page != null && read.Page.Commands != null && read.Page.Commands.Continuation != null)
                        cursor = read.Page.Commands.Continuation;
                    end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                    if (end != CutEnd.None) return ReadStopped(end == CutEnd.Expired ? ReadExecutionStatus.Expired : ReadExecutionStatus.Cancelled);
                    if (read == null) return ReadStopped(ReadExecutionStatus.Unavailable);
                    if (read.Status == ReadExecutionStatus.Scanning)
                    {
                        if (progress == null || cursor == null || string.IsNullOrEmpty(cursor.Token) || !PinFor(progress.CapturedPin, binding, 0)
                            || captured != null && !SamePin(captured, progress.CapturedPin)
                            || progress.CompletedPasses < 0 || progress.NextOffset < 0 || progress.NextOffset > progress.CapturedPin.CommittedEndOffset
                            || progress.CompletedPasses < passes || progress.CompletedPasses == passes && progress.NextOffset <= offset)
                            return ReadStopped(ReadExecutionStatus.Unavailable);
                        captured = progress.CapturedPin;
                        passes = progress.CompletedPasses;
                        offset = progress.NextOffset;
                        continue;
                    }
                    if (read.Status == ReadExecutionStatus.Ready)
                    {
                        ExecutionReadPage page = read.Page;
                        if (page == null || !PinFor(page.Pin, binding, minimumRevision) || captured != null && !SamePin(captured, page.Pin)
                            || !SameSelection(selection, page.Selection)) return ReadStopped(ReadExecutionStatus.Unavailable);
                        if (selection.Kind == ExecutionReadKind.Summary && page.Summary == null) return ReadStopped(ReadExecutionStatus.Unavailable);
                        if (selection.Kind == ExecutionReadKind.CommandReference && (page.Commands == null || page.Commands.Items.IsDefault
                            || page.Commands.Items.Length != 1 || page.Commands.End != ExecutionPageEnd.Complete || page.Commands.Continuation != null))
                            return ReadStopped(ReadExecutionStatus.Unavailable);
                    }
                    if (read.Status == ReadExecutionStatus.SelectionAbsent || read.Status == ReadExecutionStatus.SelectionUnknown)
                    {
                        ExecutionSelectionConclusion conclusion = read.Conclusion;
                        if (conclusion == null || !PinFor(conclusion.Pin, binding, minimumRevision) || captured != null && !SamePin(captured, conclusion.Pin)
                            || !SameSelection(selection, conclusion.Selection)) return ReadStopped(ReadExecutionStatus.Unavailable);
                    }
                    return read;
                }
            }
            finally { if (cursor != null) _read.ReleaseRead(cursor); }
        }

        private static ReadExecutionResult ReadStopped(ReadExecutionStatus status)
        { return new ReadExecutionResult(status, status == ReadExecutionStatus.Unavailable ? ReadUnavailableReason.Storage : ReadUnavailableReason.None, RefusalExplanation.None); }

        private static bool PinFor(ExecutionHistoryPin pin, ExecutionBinding binding, long minimumRevision)
        {
            return pin != null && pin.Revision >= minimumRevision && pin.CommittedEndOffset >= 0 && !string.IsNullOrEmpty(pin.TailDigest)
                && pin.Binding != null && binding != null && pin.Binding.Root != null && binding.Root != null
                && string.Equals(pin.Binding.Root.Identity, binding.Root.Identity) && string.Equals(pin.Binding.ActivationId, binding.ActivationId)
                && OwedFactRules.SameExecutionId(pin.Binding.ExecutionId, binding.ExecutionId);
        }

        private static bool SamePin(ExecutionHistoryPin a, ExecutionHistoryPin b)
        { return PinFor(a, b == null ? null : b.Binding, 0) && a.Revision == b.Revision && a.CommittedEndOffset == b.CommittedEndOffset && string.Equals(a.TailDigest, b.TailDigest); }

        private static bool SameSelection(ExecutionReadSelection a, ExecutionReadSelection b)
        {
            if (a == null || b == null || a.Kind != b.Kind) return false;
            if (a.Kind == ExecutionReadKind.Summary) return true;
            CommandReference x = a.Reference;
            CommandReference y = b.Reference;
            return a.Kind == ExecutionReadKind.CommandReference && x != null && y != null && x.Sequence == y.Sequence
                && string.Equals(x.AdmissionId, y.AdmissionId) && OwedFactRules.SameExecutionId(x.ExecutionId, y.ExecutionId);
        }

        // [Constraint] an admitted line's provisional owed line before its answer: its frozen terms and original
        //   attempt, no Participants, nothing recorded yet and no closing endpoint (none was read).
        private static OwedLine Provisional(LineContext context, CommandAdmission admission, string attempt, bool verification, TimeSpan budget, LineRecording recording)
        {
            var conclusion = new LineConclusion(recording, null, UncertaintyKind.None, null, null, false);
            return new OwedLine(context.Grant, admission.Reference, admission.Revision, admission.Classification, verification, budget, ImmutableArray<LifecycleFact>.Empty, ImmutableArray<FactStanding>.Empty, conclusion, attempt, null, false, FactStanding.Owed, null, null, FactStanding.Owed);
        }

        private static OwedLine WithConclusion(OwedLine line, LineConclusion conclusion)
        {
            return new OwedLine(line.Grant, line.Command, line.AdmissionRevision, line.Classification, line.Verification, line.LineTimeout, line.Participants, line.ParticipantStandings, conclusion, line.OriginalAttempt, line.RecordedAttempt, line.ReadBackOwed, line.ResultStanding, line.Receipt, line.End, line.BoundaryStanding);
        }

        private static EffectAttempt Attempt(LineContext context, CommandReference command, string attempt)
        {
            return new EffectAttempt(context.Grant, command, attempt, EffectReason.First, null);
        }

        // [Constraint] a Refused answer names the record's actual refusal (the CommandLimitReached bound, Unavailable
        //   storage, StaleAuthority and Closed are not one bare Refused) so the runner sees why the line was not
        //   admitted; no answer, or an Accepted or Existing one without its reference, says so.
        private static LineAnswer Unadmitted(AdmitResult admitted)
        {
            if (admitted != null && admitted.Status == AdmitStatus.Expired) return LineOutcomeRules.Plain(LineStatus.Expired);
            if (admitted != null && admitted.Status == AdmitStatus.Cancelled) return LineOutcomeRules.Plain(LineStatus.Cancelled);
            if (admitted != null && admitted.Status == AdmitStatus.Uncertain) return LineOutcomeRules.Plain(LineStatus.Unestablished);
            string message = admitted == null ? "the record gave no admission answer"
                : admitted.Status == AdmitStatus.Accepted || admitted.Status == AdmitStatus.Existing ? "the record's admission answer " + admitted.Status + " named no admission"
                : "admission " + admitted.Status + (admitted.Refusal == RefusalExplanation.None ? "" : " (" + admitted.Refusal + ")");
            return new LineAnswer(LineStatus.Refused, message, ContinuationKind.Stop, null, TerminalPersistence.NotApplicable);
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
