//◆ Order protection, admission, fresh effect issuance and the immutable result settlement for one line.
//◆ Best-known arts: functional core with imperative shell; explicit uncertainty; commit before acknowledgement.
//◇ Minimal sufficiency: no effect replay, store-side classification, or dependency on media completion.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;

using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    internal sealed class AuthoredLineExecution : ILineExecution
    {
        //◆ What a provider established about one authored line, and nothing this owner decided: either an objective
        //◆ conclusion or an explicit uncertainty, with the provider's own observations and closing reading.
        private sealed class LineWork
        {
            internal ObjectiveResult Result;
            internal UncertaintyKind Uncertainty;
            internal CommandObservations Observations;
            internal string AttemptId;
            internal ObservationTime Observed;
            internal long LossSequence;
            internal bool Performed;
            internal bool BudgetExpired;
            //◆ False only when a stored result for this exact attempt already settles the command, so nothing of
            //◆ this owner's is written over it.
            internal bool SettlesCommand;
            //◆ True when the provider never answered a state-changing call, so this fact's attempt provenance must
            //◆ be established from the one bounded probe before it is submitted.
            internal bool AttemptUnresolved;
            //◆ True when the record already holds this exact command's result and its actual stored conclusion is
            //◆ what this row must present.
            internal bool PresentStoredConclusion;
            internal string Note;
        }

        //◆ What the one bounded probe established about this command from one complete prefix: Observed with its
        //◆ stored facts, Absent only after a complete read without it, Unavailable for any failed, changed or
        //◆ partial reading. The issued attempt is the issuance the record stored, absent when none.
        private sealed class NamedCommand
        {
            internal Disposition Standing;
            internal string IssuedAttemptId;
            internal CommandFact Fact;
            internal TerminalSnapshot Terminal;
        }

        //◇ REQ-021 names no polling interval; 50ms is this owner's own design value, not a product default, kept
        //◇ under the 100ms minimum timeout so even the shortest budget admits more than one observation.
        private static readonly TimeSpan VerificationPollInterval = TimeSpan.FromMilliseconds(50);
        //◆ REQ-036 permits one attempt per admitted state-changing command, so its name is derived from the
        //◆ admission and is stable: an exact re-ask converges on Issue instead of minting a second attempt.
        private const string AttemptSuffix = "-attempt1";
        private const string FirstAttempt = "first attempt for this admitted command";
        //◆ The only role this owner can establish for a browser loss's own reported process: a member of the
        //◆ browser the loss concerns, never a main-process or root identity it did not observe.
        private const string BrowserMemberRole = "browser-member";
        //◆ One bounded read-back of one complete prefix; this owner never scans a whole history or keeps one.
        private const int ProbeFacts = 256;
        private const long ProbeBytes = 1048576L;
        private const int ProbePages = 4096;

        private readonly IRecordRead _read;
        private readonly IBrowserSessions _sessions;
        private readonly IBrowserEffects _effects;
        private readonly ICaptureControl _capture;
        private readonly TimeProvider _time;
        private readonly LineStanding _state;

        //◆ Read only the one bounded unanswered-provider read-back; ordinary new lines do not rescan history.
        internal AuthoredLineExecution(IRecordRead read,
            IBrowserSessions sessions, IBrowserEffects effects, ICaptureControl capture, TimeProvider time)
        {
            _read = read;
            _sessions = sessions;
            _effects = effects;
            _capture = capture;
            _time = time;
            _state = new LineStanding(AuthoredCommandRules.DefaultOperationTimeout,
                AuthoredCommandRules.DefaultTimeoutSource);
        }

        //◆ Precondition: the caller serializes requests for one execution, so one line is in flight at a time.
        //◆ Order: exact-replay standing, an earlier line's still-owed facts, admission, protection, one provider
        //◆ operation, then the one settling fact. Nothing is dispatched before the admission is acknowledged, and
        //◆ an admitted command always receives either a result or an explicit uncertainty.
        //◆ Before admission the line answers Expired, Cancelled or Refused and nothing is proposed; after it the
        //◆ answer comes from its own accepted fact, so a withdrawn or lapsed dispatch answers Unestablished rather
        //◆ than a status this owner did not establish.
        public LineAnswer Run(ExecutionBinding binding,
            string requestId,
            AuthoredLine line,
            ClockReading arrival,
            MonotonicCut executionCut,
            ILineFactRecording facts, CancellationToken cancellation)
        {
            if (binding == null || string.IsNullOrEmpty(requestId) || line == null || arrival == null
                || facts == null)
                return Answer(LineStatus.Refused, "the line request is not complete");

            LineAnswer remembered;
            LineReplayStanding standing = _state.ReadLastAnswer(binding, requestId, line, out remembered);
            if (standing == LineReplayStanding.Exact) return remembered;
            if (standing == LineReplayStanding.Conflict)
                return Answer(LineStatus.Refused, "this request id already answered a different authored line");

            //◆ The one current request is frozen before its first admission submit, so a matching re-ask re-drives
            //◆ that same proposal and its own owed facts and then presents their actual answer. It never allocates
            //◆ another sequence, prepares against newer ambient values, restamps a cut or dispatches again.
            LineReplayStanding pendingStanding = _state.ReadPendingRequest(binding, requestId, line);
            if (pendingStanding == LineReplayStanding.Conflict)
                return Answer(LineStatus.Refused, "this request id is pending for a different authored line");
            bool redrive = pendingStanding == LineReplayStanding.Exact;

            _state.RetainRecording(facts);
            CommandWriteAnswer settled;
            //◆ Persistence runs on the already received original execution cut, never on this line's own provider
            //◆ budget: an expired provider cut is no permission to append, and the execution cut is never
            //◆ restamped. The frozen line cut still bounds every provider dispatch, poll and the start boundary's
            //◆ own protected extent, so no retry gains fresh provider budget; the post-work evidence boundary is
            //◆ an observation of what this same persistence just settled, so it rides this cut with it. SettleOwed
            //◆ keeps taking its own caller's storage wait cut.
            //◇ One value for every storage submission of this call, a first attempt included: this owner has no
            //◇ second persistence budget to choose from, and the provider budget is reached only through the
            //◇ frozen request.
            MonotonicCut storageCut = executionCut;
            LineWork performed = null;
            if (!redrive)
            {
                OwedLineFacts earlier = Settle(executionCut, cancellation, out settled);
                if (earlier != OwedLineFacts.None && earlier != OwedLineFacts.ReaderOwed)
                    return Answer(LineStatus.Unestablished, "an earlier line's facts are still owed");
                if (!_state.TryBegin(requestId))
                    return Answer(LineStatus.Unestablished, "an earlier line is still unsettled");

                //◆ The original execution cut is read elapsed first and bounds this line, so a lapsed or withdrawn
                //◆ execution admits no new command at all.
                TimeSpan sinceExecution = _time.GetElapsedTime(executionCut.EntryTimestamp, arrival.Timestamp);
                CutEnd end = executionCut.End(sinceExecution, cancellation.IsCancellationRequested);
                if (end == CutEnd.Expired)
                    return Answer(LineStatus.Expired, "the execution budget ended before this line");
                if (end == CutEnd.Withdrawn)
                    return Answer(LineStatus.Cancelled, "withdrawn before this line was admitted");

                CommandPreparation prepared = AuthoredCommandRules.Prepare(line, _state.CurrentSessionId,
                    _state.CurrentTimeout, _state.CurrentTimeoutSource, _state.CurrentPoint);
                //◆ One cut for this line, stamped from its own arrival with the operational budget and never
                //◆ restarted; the execution cut's remaining budget bounds it, so no provider dispatch or poll of
                //◆ this line outlives the original deadline. A refused authored setting keeps its requested number
                //◆ in the frozen meaning but cannot be that budget: the valid ambient setting is.
                MonotonicCut lineCut = new MonotonicCut(arrival.Timestamp,
                    Shorter(OperationalBudget(prepared), executionCut.Remaining(sinceExecution)));

                CommandReference reference = new CommandReference(binding.ExecutionId, requestId,
                    _state.ReserveSequence());
                _state.FreezePendingRequest(binding, requestId, prepared,
                    new CommandAdmission(reference, prepared.Meaning, prepared.Classification, arrival.Observed, 0),
                    lineCut, arrival);
            }

            //◆ The provider step runs once, only after this exact admission is actually acknowledged. A re-drive
            //◆ resubmits that identical admission and, once acknowledged, continues from the same frozen values.
            if (!_state.PendingAdmitted)
            {
                CommandWriteAnswer admitted = facts.Admit(_state.PendingAdmission, storageCut, cancellation);
                if (admitted == null || !Accepted(admitted.Write)) return UnadmittedLine(admitted);
                //◆ The reserved ordinal is consumed once here, on an actually acknowledged admission.
                _state.AdvanceSequenceOnAcknowledgement();
                _state.MarkPendingAdmitted();
                _state.RetainUnsettled(_state.PendingAdmission.Reference);
                performed = PerformPendingLine(binding, line, storageCut, cancellation);
            }

            OwedLineFacts owed = Settle(storageCut, cancellation, out settled);
            //◆ An owed standing answers Unestablished without rewriting any accepted fact. Reader-close debt alone
            //◆ is not an unsettled fact, so it never understates a row whose own fact is acknowledged.
            if (owed != OwedLineFacts.None && owed != OwedLineFacts.ReaderOwed)
                return Answer(LineStatus.Unestablished,
                    (performed == null ? null : performed.Note) ?? "this line's facts are not yet recorded");

            //◆ The record already holds this command's result, so its actual stored conclusion is this row's
            //◆ answer; an unavailable or partial prefix leaves it honestly unestablished and the frozen request
            //◆ standing, so a later equal request re-reads that same stored command rather than being answered
            //◆ unestablished forever. Any participant duty of this line was settled just above and a reader duty
            //◆ stays retained on its own.
            if (_state.PendingPresentsStoredConclusion)
                return StoredConclusion(storageCut, cancellation, performed == null ? null : performed.Note);

            if (settled == null)
                return Answer(LineStatus.Unestablished,
                    (performed == null ? null : performed.Note) ?? "this line's facts are not yet recorded");

            //◆ Settling an acknowledged command fact is what completes the pending request, so this is that one
            //◆ established answer rather than a second presentation of the same fact.
            return _state.LastAnswer;
        }

        //◆ Present the record's own stored conclusion for this exact command, read once through the one bounded
        //◆ probe. Nothing is written and no provider is called; an unavailable or partial prefix stays
        //◆ unestablished and the frozen request remains, so a later re-ask can read it again.
        private LineAnswer StoredConclusion(MonotonicCut cut, CancellationToken cancellation, string note)
        {
            NamedCommand probed = ProbeNamedCommand(_state.PendingBinding, _state.PendingAdmission.Reference,
                cut, cancellation);
            if (probed.Standing != Disposition.Observed || probed.Fact == null)
                return Answer(LineStatus.Unestablished, note ?? "this command's stored result is not readable");
            LineAnswer answer = PresentAcknowledgedLine(new CommandWriteAnswer(
                new FactWriteAnswer(FactWriteStatus.Existing, RecordFault.None, null), probed.Fact,
                probed.Terminal));
            _state.RememberPendingAnswer(answer);
            return answer;
        }

        //◆ Perform this frozen request's one provider operation and retain its raw facts. Every provider value
        //◆ comes from the frozen request, so a re-drive that reaches here after a lost admission acknowledgement
        //◆ uses the original meaning, arrival, start and line cut, never newer ones.
        private LineWork PerformPendingLine(ExecutionBinding binding, AuthoredLine line, MonotonicCut storageCut,
            CancellationToken cancellation)
        {
            CommandPreparation prepared = _state.PendingPreparation;
            CommandReference reference = _state.PendingAdmission.Reference;
            MonotonicCut lineCut = _state.PendingCut;
            ClockReading arrival = _state.PendingArrival;
            TimeSpan budget = OperationalBudget(prepared);

            bool verification = Verification(line);
            RecordBoundary(reference, BoundaryPhase.Start, null, verification, budget, arrival.Observed, lineCut,
                cancellation);

            LineWork work = Work(binding, line, prepared, reference, lineCut, arrival, cancellation);
            TimeSpan executionRemaining = storageCut.Remaining(_time.GetElapsedTime(storageCut.EntryTimestamp, arrival.Timestamp));
            bool executionExpired = work.BudgetExpired && lineCut.Bound == executionRemaining
                && !Succeeding(work, prepared.Classification);
            if (executionExpired)
            {
                work.Result = null;
                work.Note = "the execution deadline ended this operation";
            }
            //◆ A standalone wait's own expiry is neutral even when the condition remained undecided (REQ-023).
            else if (work.BudgetExpired && work.Result == null && work.Performed && work.Observed != null
                && work.LossSequence == 0 && prepared.Classification == EffectiveClassification.Neutral)
            {
                work.Result = new ObjectiveResult(ObjectiveResultKind.WaitExpired, work.Observations);
            }

            //◆ The ending is observed on the received persistence cut, the one this command's own settling fact is
            //◆ submitted under: an operation that legitimately concluded AT its own provider expiry must still be
            //◆ able to request the failure footage its frozen obligation requires, and notifying the evidence
            //◆ owner is no provider work. Nothing is restamped or extended, so an already lapsed or withdrawn
            //◆ execution still reaches this boundary with that exact ended value and records nothing.
            RecordBoundary(reference, Phase(work, prepared.Classification),
                executionExpired ? null : Trigger(work, prepared.Classification), verification, budget,
                work.Observed ?? arrival.Observed, storageCut, cancellation);

            //◆ Attribution comes from this command's own provider answer naming the loss that ended its call; it is
            //◆ retained even when the boundary detail cannot be read, and no other sequence is ever claimed.
            _state.RetainAttribution(reference, work.LossSequence);
            if (work.LossSequence > 0)
            {
                LifecycleFact cause = ObservedCause(binding, reference, work.LossSequence, lineCut, cancellation);
                if (cause != null) _state.RetainOwedParticipant(cause);
            }
            if (work.PresentStoredConclusion) _state.MarkPendingPresentsStoredConclusion();
            if (work.SettlesCommand)
            {
                if (work.Result != null) _state.RetainOwedResult(work.AttemptId, work.Result);
                else _state.RetainOwedUncertainty(work.AttemptId, work.Uncertainty, work.Observations,
                    work.AttemptUnresolved);
            }
            return work;
        }

        //◆ This line's provider budget: its accepted authored setting, or the valid ambient setting when its own
        //◆ requested setting was refused. The refused number stays in the frozen meaning for the record and never
        //◆ becomes a budget. Persistence does not use it; storage submissions run on the execution cut.
        private TimeSpan OperationalBudget(CommandPreparation prepared)
        {
            return prepared.Refusal == RefusalExplanation.None
                ? prepared.Meaning.EffectiveTimeout : _state.CurrentTimeout;
        }

        //◆ Resubmit the retained payload and observed times exactly, under the supplied wait cut; no provider is
        //◆ called again, no later clock is read and no continuation, count or terminal is recomputed here.
        //◆ It also re-drives any retained record reader's own close. Once every fact is settled and only that close
        //◆ remains, it answers ReaderOwed, so an unobserved native reader never passes as settled and is never
        //◆ reported as an unsettled fact.
        public OwedLineFacts SettleOwed(MonotonicCut cut, CancellationToken cancellation)
        {
            CommandWriteAnswer ignored;
            return Settle(cut, cancellation, out ignored);
        }

        //◆ Only a loss positively named by an answered command's own provider call is attributed; every other
        //◆ sequence, and an unread or partial boundary, stays unknown rather than borrowing the latest line.
        public CommandReference AttributedCommand(long lossSequence)
        {
            return _state.ReadAttributedCommand(lossSequence);
        }

        //◆ A returned terminal requires Stop even when the accepted immutable command payload originally said Continue.
        internal LineAnswer PresentAcknowledgedLine(CommandWriteAnswer acknowledged)
        {
            if (acknowledged == null) return Answer(LineStatus.Unestablished, "the fact owner gave no answer");
            CommandFact fact = acknowledged.Command;
            TerminalSnapshot terminal = acknowledged.Terminal;
            ContinuationKind continuation = terminal != null || fact == null
                ? ContinuationKind.Stop : fact.Continuation;
            TerminalPersistence persistence = terminal == null
                ? TerminalPersistence.NotApplicable : TerminalPersistence.Durable;
            LineStatus status = Status(fact, continuation);
            return new LineAnswer(status, Message(fact), continuation, terminal, persistence,
                ObservedValue(fact, status));
        }

        //◆ The value a pure read line returns, read from that line's own accepted fact and nowhere else: the one
        //◆ Observed cell's exact text, or null for the Absent cell of an attribute the element does not set. No
        //◆ provider is called again, no message text is parsed and no earlier reading is reused.
        //◆ Null for every other intent and for any status but Passed, where this owner established no value at
        //◆ all: the row's own status carries that, and this field never stands in for it.
        private static string ObservedValue(CommandFact fact, LineStatus status)
        {
            if (status != LineStatus.Passed || fact == null || fact.Admission == null
                || fact.Admission.Meaning == null
                || fact.Admission.Meaning.Intent != CommandIntent.ObserveValue) return null;
            CommandObservations observations = fact.Observations;
            if (observations == null || observations.Details.IsDefault
                || observations.Details.Length != 1) return null;
            CommandDetail detail = observations.Details[0];
            if (detail == null || detail.Cells.IsDefault || detail.Cells.Length != 1) return null;
            ComparisonCell cell = detail.Cells[0];
            return cell == null ? null : cell.ProtectedObserved;
        }

        //◆ The accepted fact alone decides the authored row's status; this owner never recomputes the continuation,
        //◆ soft count or terminal the fact owner elected.
        private static LineStatus Status(CommandFact fact, ContinuationKind continuation)
        {
            if (fact == null || fact.Uncertainty != UncertaintyKind.None || fact.Result == null
                || fact.Result.Kind == ObjectiveResultKind.Unobservable)
                return LineStatus.Unestablished;
            if (fact.Result.Kind == ObjectiveResultKind.Succeeded) return LineStatus.Passed;
            //◆ REQ-023: a pure standalone wait's expiry is neutral and elects nothing; a verification-only wait's
            //◆ expiry is an ordinary continuation-permitted failure.
            if (fact.Result.Kind == ObjectiveResultKind.WaitExpired && fact.Admission != null
                && fact.Admission.Classification == EffectiveClassification.Neutral)
                return LineStatus.Neutral;
            return continuation == ContinuationKind.Continue ? LineStatus.FailedContinue : LineStatus.FailedStop;
        }

        private static string Message(CommandFact fact)
        {
            if (fact == null || fact.Result == null) return "the authored line's outcome is not established";
            if (fact.Result.Kind == ObjectiveResultKind.Unobservable)
                return "the authored operation's result is not observable";
            return null;
        }

        private OwedLineFacts Settle(MonotonicCut cut, CancellationToken cancellation,
            out CommandWriteAnswer acknowledged)
        {
            acknowledged = null;
            //◆ Native reader custody is re-driven first: it needs no fact owner, and this line's own facts can be
            //◆ fully accepted while an unretired reader still owns native work.
            DriveOwedReader(cut, cancellation);
            if (!_state.HasOwedFacts)
            {
                //◆ Every fact is settled; only this owner's native close debt can remain, and it is reported as
                //◆ exactly that so its consumer names the record-close blocker rather than an unsettled fact.
                if (_state.OwedReader != null) return OwedLineFacts.ReaderOwed;
                _state.EndAfterSettlement();
                return OwedLineFacts.None;
            }
            ILineFactRecording facts = _state.Recording;
            if (facts == null) return OwedLineFacts.Owed;

            //◆ A fact whose provider never answered is submitted only once its attempt provenance is established
            //◆ from the one bounded probe: the exact stored issuance, or its complete absence. An unavailable or
            //◆ partial prefix stays unresolved and is re-driven later, with no second provider call.
            if (_state.CommandFactOwed && _state.OwedAttemptUnresolved)
            {
                NamedCommand probed = ProbeNamedCommand(_state.PendingBinding, _state.OwedCommand, cut,
                    cancellation);
                if (probed.Standing == Disposition.Unavailable) return OwedLineFacts.Owed;
                _state.ResolveOwedAttempt(probed.IssuedAttemptId);
            }

            bool participantRefused = false;
            //◆ The observed cause is submitted before the command's own fact: it is that fact's cause, and it
            //◆ admits no new command.
            if (_state.OwedParticipant != null)
            {
                FactWriteAnswer written = facts.RecordParticipant(_state.OwedParticipant, cut, cancellation);
                if (Accepted(written)) _state.SettleParticipant();
                else if (written != null && written.Status == FactWriteStatus.Refused) participantRefused = true;
            }

            bool commandRefused = false;
            if (_state.CommandFactOwed)
            {
                acknowledged = _state.OwedResult != null
                    ? facts.RecordResult(_state.OwedCommand, _state.OwedAttemptId, _state.OwedResult, cut,
                        cancellation)
                    : facts.RecordUncertainty(_state.OwedCommand, _state.OwedAttemptId, _state.OwedUncertainty,
                        _state.OwedObservations, cut, cancellation);
                if (acknowledged != null && Accepted(acknowledged.Write))
                {
                    _state.SettleCommandFact();
                    //◆ The authored row's own fact is acknowledged here, so the frozen request completes into this
                    //◆ owner's one stable answer even while a participant fact or reader custody stays owed. A
                    //◆ previously unestablished response therefore becomes that actual fact, not a fresh attempt.
                    _state.RememberPendingAnswer(PresentAcknowledgedLine(acknowledged));
                }
                else if (acknowledged != null && acknowledged.Write != null
                    && acknowledged.Write.Status == FactWriteStatus.Refused) commandRefused = true;
            }

            if (!_state.HasOwedFacts)
            {
                //◆ Accepted facts close this line's fact custody; an unretired reader then leaves only this owner's
                //◆ native close debt, reported distinctly so it blocks final release and nothing else.
                _state.EndAfterSettlement();
                return _state.OwedReader == null ? OwedLineFacts.None : OwedLineFacts.ReaderOwed;
            }
            if (commandRefused) return OwedLineFacts.Refused;
            if (participantRefused && !_state.CommandFactOwed) return OwedLineFacts.RefusedParticipantOnly;
            return OwedLineFacts.Owed;
        }

        private LineWork Work(ExecutionBinding binding, AuthoredLine line, CommandPreparation prepared,
            CommandReference reference, MonotonicCut lineCut, ClockReading arrival,
            CancellationToken cancellation)
        {
            if (line.Intent == CommandIntent.SetOperationTimeout
                || line.Intent == CommandIntent.ResetOperationTimeout)
                return Setting(prepared, arrival);
            if (line.Intent == CommandIntent.SetVerificationPoint) return Point(arrival);
            //◆ The pure rules refuse a verification input on an operation that does not accept one. Like a
            //◆ refused setting it is an admitted, recorded local failure: no session is needed for it, no browser
            //◆ is called and no issuance is fabricated, so a misplaced input can never reach an act or a
            //◆ collection verification and be performed with the input quietly dropped.
            //◆ A wait that stated its own out-of-range timeout is refused for that, and says so in the same
            //◆ words a refused authored setting uses, so one recorded reason never stands in for the other.
            if (prepared.Refusal != RefusalExplanation.None)
                return Local(RefusalResult(line),
                    AuthoredCommandRules.TimeoutOverrideRefused(line)
                        ? "the authored operation timeout is outside the accepted bounds"
                        : "this authored operation does not accept the verification inputs this line carries",
                    arrival);
            if (line.Intent == CommandIntent.EstablishSession)
                return Established(binding, line, reference, lineCut, arrival, cancellation);
            ObservedSession current = _state.CurrentSession;
            if (current == null)
                return Local(RefusalResult(line), "no UI session is established for this authored line",
                    arrival);
            if (line.Intent == CommandIntent.EndSession)
                return Ended(binding, line, reference, current, lineCut, arrival, cancellation);
            return Performed(binding, line, reference, current, lineCut, arrival, prepared.Meaning, cancellation);
        }

        //◆ REQ-021 and the root authored-timeout ruling: a representable setting outside the accepted bounds is
        //◆ still admitted and recorded as a local failure, with no browser dispatch, no fabricated issuance and no
        //◆ ambient update. An accepted setting wins the ambient value for later authored lines.
        //◇ The accepted value is applied at its local conclusion rather than at acknowledgement: no later line is
        //◇ admitted while this line's fact stays owed or refused, so the setting cannot outlive an unrecorded line.
        private LineWork Setting(CommandPreparation prepared, ClockReading arrival)
        {
            if (prepared.Refusal != RefusalExplanation.None)
                return Local(ObjectiveResultKind.Failed,
                    "the authored operation timeout is outside the accepted bounds", arrival);
            _state.AcceptTimeout(prepared.Meaning.EffectiveTimeout, prepared.Meaning.TimeoutSource);
            return Local(ObjectiveResultKind.Succeeded, null, arrival);
        }

        //◆ The verification point is an authored setting like the operation timeout: a local success with no
        //◆ browser dispatch and no fabricated issuance, which raises the ambient point and leaves the ambient
        //◆ budget and its winning source untouched. It is in range by construction, so it has no refusal of its
        //◆ own; a later valid timeout set or reset clears it.
        private LineWork Point(ClockReading arrival)
        {
            _state.AcceptPoint();
            return Local(ObjectiveResultKind.Succeeded, null, arrival);
        }

        //◆ A local conclusion involves no provider at all: its one established reading is the line's own arrival,
        //◆ and no provider code, detail, diagnostic, poll, delivery or completion is invented for it. Its result
        //◆ names no effect issuance, so its attempt stays absent.
        private LineWork Local(ObjectiveResultKind kind, string note, ClockReading arrival)
        {
            CommandObservations observations = new CommandObservations(null,
                ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty,
                DiagnosticsCollection.NotApplicable, ImmutableArray<ResultPoll>.Empty, _state.CurrentSession,
                null, false, false, _time.GetElapsedTime(arrival.Timestamp), arrival.Observed);
            LineWork work = new LineWork();
            work.SettlesCommand = true;
            work.Observed = arrival.Observed;
            work.Observations = observations;
            work.Result = new ObjectiveResult(kind, observations);
            work.Note = note;
            return work;
        }

        //◆ The browser performs the establishment and asks the record for issuance itself; only its own answer's
        //◆ confirmed Established changes the one active session, by the exact observed pair it reports.
        private LineWork Established(ExecutionBinding binding, AuthoredLine line, CommandReference reference,
            MonotonicCut lineCut, ClockReading arrival, CancellationToken cancellation)
        {
            string attemptId = Attempt(reference);
            SessionAnswer answer = _sessions.EstablishSession(new EstablishSessionRequest(binding,
                new OwnedScope(binding.ExecutionId, OwnedScopeKind.Execution), line.Target,
                new EffectAttempt(reference, attemptId, EffectReason.First, FirstAttempt), lineCut), cancellation);
            if (answer == null) return Unanswered(true, arrival);
            ObservedSession session = answer.Session == null
                ? _state.CurrentSession : new ObservedSession(answer.Session.SessionId, answer.Session.Occurrence);
            if (answer.Status == SessionStatus.Established && answer.Session != null)
                _state.AcceptSession(answer.Session.SessionId, answer.Session.Occurrence);
            CommandObservations observations = SessionObservations(answer.ProviderCode, answer.Diagnostics,
                answer.DiagnosticsCollection, session, answer.Started, answer.DeliveryObserved,
                answer.CompletionObserved, answer.Observed, arrival);
            return Settlement(Outcome(answer.Status), Conclusion(answer.Status), answer.DeliveryObserved,
                answer.EndedByLoss, answer.IssueAnswer, IssuedAttempt(answer.Issued), true, observations,
                answer.Observed, answer.Started != null, answer.BudgetExpired);
        }

        //◆ Ending one exact session ends neither another session nor the execution; only its own confirmed Ended
        //◆ answer clears the active session.
        private LineWork Ended(ExecutionBinding binding, AuthoredLine line, CommandReference reference,
            ObservedSession current, MonotonicCut lineCut, ClockReading arrival, CancellationToken cancellation)
        {
            string attemptId = Attempt(reference);
            SessionEndAnswer answer = _sessions.EndSession(new EndSessionRequest(
                new SessionRef(reference.ExecutionId, current.SessionId, current.Occurrence), line.Target,
                new EffectAttempt(reference, attemptId, EffectReason.First, FirstAttempt), lineCut), cancellation);
            if (answer == null) return Unanswered(true, arrival);
            if (answer.Status == SessionEndStatus.Ended) _state.ClearSession();
            CommandObservations observations = SessionObservations(answer.ProviderCode, answer.Diagnostics,
                answer.DiagnosticsCollection, current, answer.Started, answer.DeliveryObserved,
                answer.CompletionObserved, answer.Observed, arrival);
            return Settlement(Outcome(answer.Status), Conclusion(answer.Status), answer.DeliveryObserved,
                answer.EndedByLoss, answer.IssueAnswer, IssuedAttempt(answer.Issued), true, observations,
                answer.Observed, answer.Started != null, answer.BudgetExpired);
        }

        //◆ A read-only verification or wait asks for no issuance, so its attempt stays null while it does perform
        //◆ the provider's reads and polls; a state-changing operation supplies the one attempt the browser offers to
        //◆ IEffectAuthorization, where only its own FreshIssued answer permits a dispatch.
        //◆ The single-observation rule, the comparison and its polarity all come from this row's own frozen
        //◆ meaning and reach the browser once, on the one request: a row that observes once carries no poll
        //◆ interval, and every polling row keeps the interval below. None of them changes the line cut, which
        //◆ stays this row's whole finite budget, and none is read from the authored line again here.
        private LineWork Performed(ExecutionBinding binding, AuthoredLine line, CommandReference reference,
            ObservedSession current, MonotonicCut lineCut, ClockReading arrival, ProtectedCommandMeaning meaning,
            CancellationToken cancellation)
        {
            bool singleObservation = meaning.SingleObservation;
            bool readOnly = ReadOnly(line.Intent);
            string attemptId = readOnly ? null : Attempt(reference);
            EffectAttempt attempt = readOnly
                ? null : new EffectAttempt(reference, attemptId, EffectReason.First, FirstAttempt);
            EffectFacts answer = _effects.Perform(new PerformRequest(
                new SessionRef(reference.ExecutionId, current.SessionId, current.Occurrence), line.Intent,
                line.Target, line.ProtectedValue, ExpectedValuesOf(line), attempt,
                singleObservation ? TimeSpan.Zero : VerificationPollInterval,
                lineCut, line.ReadSelection, singleObservation, meaning.Match, meaning.Negated,
                meaning.ExpectedPatternFlags), cancellation);
            if (answer == null) return Unanswered(!readOnly, arrival);
            CommandObservations observations = new CommandObservations(answer.ProviderCode,
                Details(answer.Details), Diagnostics(answer.Diagnostics), answer.DiagnosticsCollection,
                Polls(answer.Polls), current, answer.Started, answer.DeliveryObserved,
                answer.CompletionObserved, _time.GetElapsedTime(arrival.Timestamp), answer.Ended);
            return Settlement(Outcome(answer.Status), answer.Conclusion, answer.DeliveryObserved,
                answer.EndedByLoss, answer.IssueAnswer, IssuedAttempt(answer.Issued), !readOnly, observations,
                answer.Ended, answer.Started != null, answer.BudgetExpired, RefusalResult(line));
        }

        //◆ A refused property or count check establishes no comparison. The record owns the admitted failure.
        private static ObjectiveResultKind RefusalResult(AuthoredLine line)
        {
            return line.Intent == CommandIntent.VerifyProperty
                || line.ReadSelection?.Kind == BrowserReadKind.SelectorMatchCount
                ? ObjectiveResultKind.Unobservable : ObjectiveResultKind.Failed;
        }

        //◆ R1: the settlement fact names an attempt only where the record's own issuance receipt establishes one.
        //◆ The EffectAttempt id carried on the request is a request for issuance, never a claim that one exists.
        private static string IssuedAttempt(EffectIssuance issued)
        {
            return issued == null ? null : issued.AttemptId;
        }

        //◆ R10: a missing authored collection crosses as present-and-empty, matching the canonical consumed
        //◆ meaning the pure preparation already froze; a real nonempty list is never reinterpreted here.
        private static ImmutableArray<string> ExpectedValuesOf(AuthoredLine line)
        {
            return line.ExpectedValues.IsDefault ? ImmutableArray<string>.Empty : line.ExpectedValues;
        }

        //◆ One settling fact for the admitted command. Only an actual provider conclusion, or the provider's own
        //◆ definite refusal of the authored operation before any effect, supports an objective result; every other
        //◆ ending stays an explicit uncertainty carrying the actual observations, so a withdrawal, a lapse before
        //◆ issuance or an unknown grant is never counted as an authored failure and no effect is inferred from a
        //◆ grant. A possible or existing issuance never permits another state-changing effect.
        private LineWork Settlement(ProviderOutcome outcome, ObjectiveResultKind? conclusion, bool delivery,
            long loss, IssueStatus? issue, string issuedAttempt, bool askedIssuance,
            CommandObservations observations, ObservationTime observed, bool performed, bool budgetExpired,
            ObjectiveResultKind refusedResult = ObjectiveResultKind.Failed)
        {
            LineWork work = new LineWork();
            work.AttemptId = issuedAttempt;
            work.Observations = observations;
            work.Observed = observed;
            work.LossSequence = loss;
            work.Performed = performed;
            work.BudgetExpired = budgetExpired;
            work.SettlesCommand = true;
            work.Uncertainty = Uncertainty(loss, askedIssuance, delivery);
            if (outcome == ProviderOutcome.Concluded && conclusion.HasValue)
            {
                work.Result = new ObjectiveResult(conclusion.Value, observations);
                return work;
            }
            if (outcome == ProviderOutcome.Refused)
            {
                work.Result = new ObjectiveResult(refusedResult, observations);
                work.Note = "the provider refused this authored operation before any effect";
                return work;
            }
            //◆ The record already holds this exact command's result: its actual stored conclusion is presented from
            //◆ the one bounded probe, and nothing of this owner's is written over it.
            if (outcome == ProviderOutcome.NotStarted && issue.HasValue
                && issue.Value == IssueStatus.ExistingResult)
            {
                work.SettlesCommand = false;
                work.PresentStoredConclusion = true;
                work.Note = "a stored result for this exact command already settles it";
                return work;
            }
            work.Note = UnestablishedNote(outcome, issue);
            return work;
        }

        //◆ A named loss that ended this operation's own call is ProviderLost; otherwise an asked-for state-changing
        //◆ issuance whose delivery was never confirmed is DeliveryUnconfirmed, and a confirmed delivery or a
        //◆ read-only operation leaves the completion unobserved.
        private static UncertaintyKind Uncertainty(long loss, bool askedIssuance, bool delivery)
        {
            if (loss > 0) return UncertaintyKind.ProviderLost;
            return askedIssuance && !delivery
                ? UncertaintyKind.DeliveryUnconfirmed : UncertaintyKind.CompletionUnobserved;
        }

        //◆ Why THIS attempt established nothing. Every branch states only that no effect was issued here and no
        //◆  conclusion was reached; none of them says the command never acted, because a negative issuance answer
        //◆  proves no historical absence.
        private static string UnestablishedNote(ProviderOutcome outcome, IssueStatus? issue)
        {
            if (outcome == ProviderOutcome.Unknown)
                return "the provider's completion was not established and is never replayed";
            if (outcome == ProviderOutcome.Withdrawn)
                return "withdrawn before this authored operation was admitted";
            if (!issue.HasValue) return "the provider performed nothing and named no issuance answer";
            if (issue.Value == IssueStatus.ExistingIssuance || issue.Value == IssueStatus.Uncertain)
                return "an existing or uncertain issuance never permits another state-changing effect";
            return "no effect was issued and no conclusion was established";
        }

        //◆ A missing provider answer establishes nothing at all. The fact keeps the uncertainty its own facts
        //◆ support, and where a state-changing issuance was asked for its attempt provenance stays unresolved until
        //◆ the one bounded probe establishes it, so no unknown grant is written as an issuance or as its absence.
        private LineWork Unanswered(bool askedIssuance, ClockReading arrival)
        {
            LineWork work = new LineWork();
            work.AttemptId = null;
            work.AttemptUnresolved = askedIssuance;
            work.Observed = arrival.Observed;
            work.SettlesCommand = true;
            work.Note = "the provider returned no answer for this authored operation";
            work.Observations = new CommandObservations(null, ImmutableArray<CommandDetail>.Empty,
                ImmutableArray<ResultDiagnostic>.Empty, DiagnosticsCollection.NotCollected,
                ImmutableArray<ResultPoll>.Empty, _state.CurrentSession, null, false, false,
                _time.GetElapsedTime(arrival.Timestamp), arrival.Observed);
            work.Uncertainty = Uncertainty(0, askedIssuance, false);
            return work;
        }

        //◆ The one bounded probe of this exact command over one complete prefix, used for its two actual purposes:
        //◆ the issued-attempt provenance of a lost provider reply, and the stored conclusion of an existing result.
        //◆ Observed carries the stored facts, Absent follows only a complete read without them, and every failed,
        //◆ changed or partial reading stays Unavailable. No history is cached and no other command is examined.
        //◆ No reader is opened while this owner still owns an unretired one, so a retained reader is never
        //◆ displaced; an unestablished close keeps that exact reader owed without making the facts it already read
        //◆ unknown, because the prefix itself was complete and authenticated.
        private NamedCommand ProbeNamedCommand(ExecutionBinding binding, CommandReference reference,
            MonotonicCut cut, CancellationToken cancellation)
        {
            NamedCommand probed = new NamedCommand();
            probed.Standing = Disposition.Unavailable;
            if (binding == null || reference == null || _state.OwedReader != null) return probed;
            ActivationRead header = _read.ReadActivation(binding.Root, binding, cut, cancellation);
            if (header == null || header.Status != RecordReadStatus.Read || header.Commands == null) return probed;
            ICommandFactReader reader;
            if (_read.OpenCommands(binding.Root, header.Commands, out reader, cut, cancellation)
                != RecordReadStatus.Read || reader == null) return probed;
            bool complete = false;
            int pages = 0;
            while (!complete && pages < ProbePages)
            {
                pages++;
                CommandPage page = reader.ReadNext(ProbeFacts, ProbeBytes, cut, cancellation);
                if (page == null
                    || (page.Status != RecordReadStatus.Read && page.Status != RecordReadStatus.End)) break;
                if (!page.Facts.IsDefault)
                    for (int at = 0; at < page.Facts.Length; at++)
                    {
                        CommandFact fact = page.Facts[at].Command;
                        if (fact == null || fact.Admission == null
                            || !SameCommand(fact.Admission.Reference, reference)) continue;
                        probed.Fact = fact;
                        if (page.Facts[at].Terminal != null) probed.Terminal = page.Facts[at].Terminal;
                        if (fact.Issuance != null) probed.IssuedAttemptId = fact.Issuance.AttemptId;
                    }
                if (page.Status == RecordReadStatus.End)
                {
                    complete = true;
                    probed.Standing = probed.Fact == null ? Disposition.Absent : Disposition.Observed;
                }
            }
            if (!RequestCloseAndObserveRetired(reader, cut, cancellation)) _state.RetainOwedReader(reader);
            return probed;
        }

        //◆ Acts: it requests this exact reader's close, then answers only from that reader's own reply. Retired
        //◆ alone ends its native custody; Owed, a lapse, a withdrawal or an absent answer leaves it owning work.
        private static bool RequestCloseAndObserveRetired(ICommandFactReader reader, MonotonicCut cut,
            CancellationToken cancellation)
        {
            ReaderCloseAnswer closed = reader.Close(cut, cancellation);
            return closed != null && closed.Status == ReaderCloseStatus.Retired;
        }

        //◆ Re-drive the retained reader's own close under the supplied wait cut. It needs no fact owner, so an
        //◆ expired or withdrawn caller never skips it, and no second reader is opened or substituted for it.
        private void DriveOwedReader(MonotonicCut cut, CancellationToken cancellation)
        {
            ICommandFactReader reader = _state.OwedReader;
            if (reader == null) return;
            if (RequestCloseAndObserveRetired(reader, cut, cancellation)) _state.SettleReaderAfterRetirement();
        }

        //◆ Read exactly the loss this command's own answer named and forward it unchanged: its received and source
        //◆ times, its exact session, its own closure scope/target/began, and the process identity the loss itself
        //◆ reported. An unavailable or absent reading forwards nothing rather than inventing an observation.
        private LifecycleFact ObservedCause(ExecutionBinding binding, CommandReference command, long lossSequence,
            MonotonicCut cut, CancellationToken cancellation)
        {
            BrowserBoundaryReading reading = _sessions.ReadBoundary(
                new ReadBoundaryRequest(binding, lossSequence - 1, cut), cancellation);
            if (reading == null || reading.Status != BoundaryReadingStatus.Read || reading.Losses.IsDefault)
                return null;
            for (int at = 0; at < reading.Losses.Length; at++)
            {
                BrowserLoss loss = reading.Losses[at];
                if (loss == null || loss.Sequence != lossSequence) continue;
                return new LifecycleFact(Identity(command, lossSequence),
                    LifecycleFactKind.BoundaryObservation, Boundary(loss.Kind), Observation(loss.Kind),
                    ObservedEffect.None, TerminalDeliveryStanding.None, null, Participant(loss.Participant),
                    command, loss.Received, loss.SourceTime, loss.ClosureBegan, Closure(loss.ClosureScope),
                    Session(loss.ClosureTarget), Session(loss.Session), 0);
            }
            return null;
        }

        //◆ The boundary names the layer that was lost and the observation names which kind of event, so a confirmed
        //◆ member exit, a browser-control connection loss and an observed page closure stay distinct facts. A
        //◆ control loss is a browser-control boundary, not a page-lifecycle one, and per PRODUCT642 it never
        //◆ establishes which process died, so its observation is never rewritten into a process exit.
        private static BoundaryKind Boundary(BrowserLossKind kind)
        {
            return kind == BrowserLossKind.PageClosed ? BoundaryKind.PageLifecycle : BoundaryKind.Chrome;
        }

        private static BoundaryObservationKind Observation(BrowserLossKind kind)
        {
            if (kind == BrowserLossKind.ControlDisconnected) return BoundaryObservationKind.Disconnected;
            if (kind == BrowserLossKind.MemberExited) return BoundaryObservationKind.ProcessExitObserved;
            return BoundaryObservationKind.StopObserved;
        }

        private static OwnClosureScope Closure(ClosureScope scope)
        {
            if (scope == ClosureScope.Session) return OwnClosureScope.Session;
            if (scope == ClosureScope.Execution) return OwnClosureScope.Execution;
            return OwnClosureScope.None;
        }

        private static ObservedSession Session(SessionRef session)
        {
            return session == null ? null : new ObservedSession(session.SessionId, session.Occurrence);
        }

        //◆ Forward the exact process identity the loss itself reported, by PID and start time, so an established
        //◆ identity is not erased; absent it the participant stays unknown and none is invented. The label stays
        //◆ null because the source supplies no participant token.
        private static ParticipantIdentity Participant(ProcessRef participant)
        {
            return participant == null
                ? null : new ParticipantIdentity(participant.Pid, participant.StartTime, BrowserMemberRole);
        }

        //◆ A capture failure is evidence degradation, never an authored line's outcome, so its answer elects
        //◆ nothing here.
        //◆ REQ-047: a thrown capture boundary is contained to this one ordered call, so it can neither hold back
        //◆ this admitted command's one provider operation at the start nor discard an already performed
        //◆ operation's attribution and owed facts at the end. Nothing is replayed and no answer becomes a line
        //◆ failure; the frozen request's own retained fact owner is notified of the defect instead.
        private void RecordBoundary(CommandReference command, BoundaryPhase phase, TriggerClass? trigger,
            bool verification, TimeSpan lineTimeout, ObservationTime observed, MonotonicCut cut,
            CancellationToken cancellation)
        {
            try
            {
                _capture.RecordCommandBoundary(command, phase, trigger, verification, lineTimeout, observed, cut,
                    cancellation);
            }
            //◆ Only this call is guarded: the provider work and the whole run stay unguarded. A filter keeps an
            //◆ exhausted-memory failure uncaught rather than unwinding it here, and claims nothing about fatal CLR
            //◆ failures, which no filter observes. A cancelling capture port is an ordinary contained fault, since
            //◆ an admitted command must still be answered.
            catch (Exception error) when (!(error is OutOfMemoryException))
            {
                //◆ The sink is this pending request's own frozen one, so the fault reaches the fact owner that
                //◆ received the request; this owner never classifies the error or keeps one of its own.
                ILineFactRecording facts = _state.Recording;
                if (facts != null) facts.RememberFault(error, LifecycleFaultStep.CaptureBoundary);
            }
        }

        private static BoundaryPhase Phase(LineWork work, EffectiveClassification classification)
        {
            if (!work.Performed) return BoundaryPhase.NotPerformed;
            return Succeeding(work, classification) ? BoundaryPhase.EndSucceeded : BoundaryPhase.EndFailed;
        }

        private static TriggerClass? Trigger(LineWork work, EffectiveClassification classification)
        {
            if (Succeeding(work, classification)) return null;
            //◆ A request answered from the record's own already stored result performed nothing here and has no
            //◆ local conclusion, so this call requests no footage: that command's own failure boundaries belong to
            //◆ the execution that actually performed it, and inventing them again would duplicate its footage.
            if (work.PresentStoredConclusion) return null;
            if (work.LossSequence > 0) return TriggerClass.InterruptionOrBoundaryLoss;
            return classification == EffectiveClassification.Blocking
                ? TriggerClass.BlockingFailure : TriggerClass.ContinuedFailure;
        }

        //◆ REQ-023: only a standalone Neutral wait's expiry is neutral, so it alone ends succeeding and requests no
        //◆ footage. Every other expiry is the failure its own classification describes, which is the same reading
        //◆ the presented row and the accepted outcome rule use; this is a local capture description, not a second
        //◆ outcome policy.
        private static bool Succeeding(LineWork work, EffectiveClassification classification)
        {
            if (work.Result == null) return false;
            if (work.Result.Kind == ObjectiveResultKind.Succeeded) return true;
            return work.Result.Kind == ObjectiveResultKind.WaitExpired
                && classification == EffectiveClassification.Neutral;
        }

        //◆ A session operation reports no comparison detail or poll of its own; its total elapsed duration is
        //◆ measured from this line's own arrival timestamp, never derived back from a persisted observation.
        private CommandObservations SessionObservations(string providerCode,
            ImmutableArray<DiagnosticEntry> diagnostics, DiagnosticsCollection collection, ObservedSession session,
            ObservationTime started, bool delivery, bool completion, ObservationTime observed, ClockReading arrival)
        {
            return new CommandObservations(providerCode, ImmutableArray<CommandDetail>.Empty,
                Diagnostics(diagnostics), collection, ImmutableArray<ResultPoll>.Empty, session, started,
                delivery, completion, _time.GetElapsedTime(arrival.Timestamp), observed);
        }

        private enum ProviderOutcome { Concluded, Unknown, NotStarted, Refused, Withdrawn }

        private static ProviderOutcome Outcome(SessionStatus status)
        {
            if (status == SessionStatus.Established || status == SessionStatus.Failed
                || status == SessionStatus.Expired) return ProviderOutcome.Concluded;
            if (status == SessionStatus.Refused) return ProviderOutcome.Refused;
            if (status == SessionStatus.Cancelled) return ProviderOutcome.Withdrawn;
            if (status == SessionStatus.NotStarted) return ProviderOutcome.NotStarted;
            return ProviderOutcome.Unknown;
        }

        //◆ Establishment and end retain the browser's conclusion. Settlement separates an original execution lapse.
        private static ObjectiveResultKind? Conclusion(SessionStatus status)
        {
            if (status == SessionStatus.Established) return ObjectiveResultKind.Succeeded;
            if (status == SessionStatus.Failed || status == SessionStatus.Expired)
                return ObjectiveResultKind.Failed;
            return null;
        }

        private static ProviderOutcome Outcome(SessionEndStatus status)
        {
            if (status == SessionEndStatus.Ended || status == SessionEndStatus.Failed
                || status == SessionEndStatus.Expired) return ProviderOutcome.Concluded;
            if (status == SessionEndStatus.Refused) return ProviderOutcome.Refused;
            if (status == SessionEndStatus.Cancelled) return ProviderOutcome.Withdrawn;
            if (status == SessionEndStatus.NotStarted) return ProviderOutcome.NotStarted;
            return ProviderOutcome.Unknown;
        }

        private static ObjectiveResultKind? Conclusion(SessionEndStatus status)
        {
            if (status == SessionEndStatus.Ended) return ObjectiveResultKind.Succeeded;
            if (status == SessionEndStatus.Failed || status == SessionEndStatus.Expired)
                return ObjectiveResultKind.Failed;
            return null;
        }

        private static ProviderOutcome Outcome(EffectStatus status)
        {
            if (status == EffectStatus.Concluded) return ProviderOutcome.Concluded;
            if (status == EffectStatus.Refused) return ProviderOutcome.Refused;
            if (status == EffectStatus.Cancelled) return ProviderOutcome.Withdrawn;
            if (status == EffectStatus.NotStarted) return ProviderOutcome.NotStarted;
            return ProviderOutcome.Unknown;
        }

        //◆ A provably unaccepted admission. A definitive refusal or conflict establishes that nothing was admitted
        //◆ and nothing ever will be, so it becomes this request's own stable answer: an exact re-ask reports it
        //◆ again with no provider work, its reserved ordinal stays free, and a distinct request may proceed.
        //◆ Busy, unavailable, uncertain, expired or withdrawn acknowledgement establishes no such thing and keeps
        //◆ the frozen proposal for a re-drive.
        private LineAnswer UnadmittedLine(CommandWriteAnswer admitted)
        {
            FactWriteStatus status = admitted == null || admitted.Write == null
                ? FactWriteStatus.Uncertain : admitted.Write.Status;
            if (status == FactWriteStatus.Refused || status == FactWriteStatus.Conflict)
            {
                LineAnswer refused = Answer(LineStatus.Refused, "the fact owner refused this line's admission");
                _state.RememberPendingAnswer(refused);
                return refused;
            }
            if (status == FactWriteStatus.Expired)
                return Answer(LineStatus.Expired, "the admission budget ended before this line was admitted");
            if (status == FactWriteStatus.Cancelled)
                return Answer(LineStatus.Cancelled, "withdrawn before this line was admitted");
            return Answer(LineStatus.Unestablished, "this line's admission was not acknowledged");
        }

        private static LineAnswer Answer(LineStatus status, string message)
        {
            return new LineAnswer(status, message, ContinuationKind.Stop, null,
                TerminalPersistence.NotApplicable);
        }

        private static bool Accepted(FactWriteAnswer written)
        {
            return written != null && (written.Status == FactWriteStatus.Committed
                || written.Status == FactWriteStatus.Existing);
        }

        private static bool SameCommand(CommandReference accepted, CommandReference proposed)
        {
            return accepted != null && proposed != null
                && string.Equals(accepted.ExecutionId, proposed.ExecutionId)
                && string.Equals(accepted.AdmissionId, proposed.AdmissionId)
                && accepted.Sequence == proposed.Sequence;
        }

        private static bool ReadOnly(CommandIntent intent)
        {
            return intent == CommandIntent.VerifyProperty || intent == CommandIntent.VerifyCollection
                || intent == CommandIntent.WaitCondition || intent == CommandIntent.ObserveValue;
        }

        private static bool Verification(AuthoredLine line)
        {
            return line.Intent == CommandIntent.VerifyProperty || line.Intent == CommandIntent.VerifyCollection
                || (line.Intent == CommandIntent.WaitCondition && line.WaitIntent == WaitIntent.Verification);
        }

        private static TimeSpan Shorter(TimeSpan authored, TimeSpan remaining)
        {
            return remaining < authored ? remaining : authored;
        }

        private static string Attempt(CommandReference reference)
        {
            return reference.AdmissionId + AttemptSuffix;
        }

        private static string Identity(CommandReference command, long lossSequence)
        {
            return command.AdmissionId + "-loss-" + Digits(lossSequence);
        }

        //◇ Invariant decimal text without a culture-dependent provider or an ambient culture getter, which this
        //◇ kind does not acquire.
        private static string Digits(long value)
        {
            char[] digits = new char[20];
            int at = digits.Length;
            long remaining = value;
            do
            {
                digits[--at] = (char)('0' + (int)(remaining % 10));
                remaining /= 10;
            }
            while (remaining > 0);
            return new string(digits, at, digits.Length - at);
        }

        private static ImmutableArray<CommandDetail> Details(ImmutableArray<CommandDetail> details)
        {
            return details.IsDefault ? ImmutableArray<CommandDetail>.Empty : details;
        }

        private static ImmutableArray<ResultDiagnostic> Diagnostics(ImmutableArray<DiagnosticEntry> entries)
        {
            if (entries.IsDefault) return ImmutableArray<ResultDiagnostic>.Empty;
            ResultDiagnostic[] mapped = new ResultDiagnostic[entries.Length];
            for (int at = 0; at < entries.Length; at++)
                mapped[at] = new ResultDiagnostic(entries[at].Kind, entries[at].Message,
                    entries[at].OmittedBytes, entries[at].Observed);
            return ImmutableArray.Create(mapped);
        }

        private static ImmutableArray<ResultPoll> Polls(ImmutableArray<PollRecord> polls)
        {
            if (polls.IsDefault) return ImmutableArray<ResultPoll>.Empty;
            ResultPoll[] mapped = new ResultPoll[polls.Length];
            for (int at = 0; at < polls.Length; at++)
                mapped[at] = new ResultPoll(polls[at].Index, polls[at].Satisfied, polls[at].Observed);
            return ImmutableArray.Create(mapped);
        }
    }
}
