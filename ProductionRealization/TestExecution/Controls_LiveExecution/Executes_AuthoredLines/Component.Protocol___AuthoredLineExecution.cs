//◆ Scope: Orders line admission, protection, fresh issuance and settlement of the original result.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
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
        //◆ Scope:
        //◆   Covers:     Carries the provider's objective conclusion or uncertainty and its own observations.
        //◆   Excludes:   An outcome decided by this line owner.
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
            //◆ BoundInference:
            //◆   From:       SettlesCommand false.
            //◆   Warrants:   A stored result already settles this exact attempt. This owner writes nothing over it.
            internal bool SettlesCommand;
            //◆ BoundInference:
            //◆   From:       An unanswered state-changing call.
            //◆   Warrants:   The bounded probe must establish attempt provenance before submission.
            internal bool AttemptUnresolved;
            //◆ BoundInference:
            //◆   From:       PresentStoredConclusion.
            //◆   Warrants:   Return the exact stored result without redoing the operation.
            internal bool PresentStoredConclusion;
            internal string Note;
        }

        //◆ BoundInference:
        //◆   From:       A complete named-command probe.
        //◆   Warrants:   Stored facts on Observed, or established absence only after a complete prefix without them.
        //◆               Other readings are Unavailable. The issued attempt is the record's own.
        private sealed class NamedCommand
        {
            internal Disposition Standing;
            internal string IssuedAttemptId;
            internal CommandFact Fact;
            internal TerminalSnapshot Terminal;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a 50 ms polling interval.
        //◇   Because:    REQ-021 sets a 100 ms minimum timeout and leaves cadence to this owner.
        private static readonly TimeSpan VerificationPollInterval = TimeSpan.FromMilliseconds(50);
        private static readonly TimeSpan VerificationImageBudget = TimeSpan.FromMilliseconds(500);
        //◆ Invariant:    REQ-036 permits one state-changing attempt per admitted command. Derive its stable name from
        //◆               the admission.
        private const string AttemptSuffix = "-attempt1";
        private const string FirstAttempt = "first attempt for this admitted command";
        //◆ BoundInference:
        //◆   From:       The process identity in a browser loss.
        //◆   Warrants:   It names the reported member.
        //◆   LeavesOpen: Whether that member was the browser root.
        private const string BrowserMemberRole = "browser-member";
        private const int ProbeFacts = 256;
        private const long ProbeBytes = 1048576L;
        private const int ProbePages = 4096;

        private readonly IRecordRead _read;
        private readonly IBrowserSessions _sessions;
        private readonly IBrowserEffects _effects;
        private readonly ICaptureControl _capture;
        private readonly TimeProvider _time;
        private readonly LineStanding _state;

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

        //◆ Precondition: The caller serializes authored requests for this execution.
        //◆ Duty:
        //◆   Actor:      Line owner.
        //◆   Do:         Check exact replay and older owed facts, then acknowledge admission, arrange protection, and
        //◆               perform the single provider operation. Retain its result or explicit uncertainty. Refuse or
        //◆               end before admission without proposing when the input or original cut does not allow it.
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
            //◆ Invariant:    A request declaration rides only an activation. Refuse one on any other intent with the
            //◆               input shape, before replay and admission, so it can neither return a remembered answer,
            //◆               re-drive a pending admission nor reach the record.
            if (line.ExpectedRequest != null && line.Intent != CommandIntent.ActivateTarget)
                return Answer(LineStatus.Refused, "a request declaration rides only a target activation");

            LineAnswer remembered;
            LineReplayStanding standing = _state.ReadLastAnswer(binding, requestId, line, out remembered);
            if (standing == LineReplayStanding.Exact) return remembered;
            if (standing == LineReplayStanding.Conflict)
                return Answer(LineStatus.Refused, "this request id already answered a different authored line");

            LineReplayStanding pendingStanding = _state.ReadPendingRequest(binding, requestId, line);
            if (pendingStanding == LineReplayStanding.Conflict)
                return Answer(LineStatus.Refused, "this request id is pending for a different authored line");
            bool redrive = pendingStanding == LineReplayStanding.Exact;

            _state.RetainRecording(facts);
            CommandWriteAnswer settled;
            //◆ Invariant:    Use the original execution cut for this call's storage submissions and post-work evidence
            //◆               boundary. The frozen line cut bounds provider calls, polling and initial protection.
            //◆               SettleOwed receives its own storage wait cut.
            MonotonicCut storageCut = executionCut;
            LineWork performed = null;
            if (!redrive)
            {
                OwedLineFacts earlier = Settle(executionCut, cancellation, out settled);
                if (earlier != OwedLineFacts.None && earlier != OwedLineFacts.ReaderOwed)
                    return Answer(LineStatus.Unestablished, "an earlier line's facts are still owed");
                if (!_state.TryBegin(requestId))
                    return Answer(LineStatus.Unestablished, "an earlier line is still unsettled");

                //◆ Invariant:    Read original elapsed time first. A lapsed or withdrawn execution admits no new line.
                TimeSpan sinceExecution = _time.GetElapsedTime(executionCut.EntryTimestamp, arrival.Timestamp);
                CutEnd end = executionCut.End(sinceExecution, cancellation.IsCancellationRequested);
                if (end == CutEnd.Expired)
                    return Answer(LineStatus.Expired, "the execution budget ended before this line");
                if (end == CutEnd.Withdrawn)
                    return Answer(LineStatus.Cancelled, "withdrawn before this line was admitted");

                CommandPreparation prepared = AuthoredCommandRules.Prepare(line, _state.CurrentSessionId,
                    _state.CurrentTimeout, _state.CurrentTimeoutSource, _state.CurrentPoint);
                //◆ Invariant:    Stamp the line cut at its own arrival, with its operational budget capped by the
                //◆               execution remainder. Use valid ambient budget when a requested setting refused.
                MonotonicCut lineCut = new MonotonicCut(arrival.Timestamp,
                    Shorter(OperationalBudget(prepared), executionCut.Remaining(sinceExecution)));

                CommandReference reference = new CommandReference(binding.ExecutionId, requestId,
                    _state.ReserveSequence());
                _state.FreezePendingRequest(binding, requestId, prepared,
                    new CommandAdmission(reference, prepared.Meaning, prepared.Classification, arrival.Observed, 0),
                    lineCut, arrival);
            }

            //◆ Invariant:    Perform once after acknowledgement of this exact admission. Re-drive reuses the original
            //◆               proposal and frozen values.
            if (!_state.PendingAdmitted)
            {
                CommandWriteAnswer admitted = facts.Admit(_state.PendingAdmission, storageCut, cancellation);
                if (admitted == null || !Accepted(admitted.Write)) return UnadmittedLine(admitted);
                //◆ Invariant:    Consume the ordinal once on acknowledged admission.
                _state.AdvanceSequenceOnAcknowledgement();
                _state.MarkPendingAdmitted();
                _state.RetainUnsettled(_state.PendingAdmission.Reference);
                performed = PerformPendingLine(binding, line, storageCut, cancellation);
            }

            OwedLineFacts owed = Settle(storageCut, cancellation, out settled);
            //◆ BoundInference:
            //◆   From:       Owed line fact or reader close.
            //◆   Warrants:   An owed fact yields Unestablished. Reader-only close debt leaves an acknowledged line
            //◆               answer intact.
            if (owed != OwedLineFacts.None && owed != OwedLineFacts.ReaderOwed)
                return Answer(LineStatus.Unestablished,
                    (performed == null ? null : performed.Note) ?? "this line's facts are not yet recorded");

            //◆ Invariant:    Present the record's exact stored result. An unavailable prefix keeps the frozen request
            //◆               for another equal read. Retain reader and participant custody separately.
            if (_state.PendingPresentsStoredConclusion)
                return StoredConclusion(storageCut, cancellation, performed == null ? null : performed.Note);

            if (settled == null)
                return Answer(LineStatus.Unestablished,
                    (performed == null ? null : performed.Note) ?? "this line's facts are not yet recorded");

            return _state.LastAnswer;
        }

        //◆ Invariant:    A stored conclusion is read from the complete exact prefix without writing or calling the
        //◆               provider. An unavailable read keeps the request eligible for exact retry.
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

        //◆ Invariant:    Use only the frozen meaning, arrival, start and cut for the one provider operation and retain
        //◆               its own facts.
        private LineWork PerformPendingLine(ExecutionBinding binding, AuthoredLine line, MonotonicCut storageCut,
            CancellationToken cancellation)
        {
            CommandPreparation prepared = _state.PendingPreparation;
            CommandReference reference = _state.PendingAdmission.Reference;
            MonotonicCut lineCut = _state.PendingCut;
            ClockReading arrival = _state.PendingArrival;

            bool verification = Verification(line);
            TimeSpan? captureBudget = line.Intent == CommandIntent.WaitUntil
                && prepared.Refusal == RefusalExplanation.None ? lineCut.Bound : (TimeSpan?)null;
            RecordBoundary(reference, BoundaryPhase.Start, null, verification, arrival.Observed, lineCut,
                cancellation, captureBudget);

            LineWork work = Work(binding, line, prepared, reference, lineCut, arrival, cancellation);
            TimeSpan executionRemaining = storageCut.Remaining(_time.GetElapsedTime(storageCut.EntryTimestamp, arrival.Timestamp));
            bool executionExpired = work.BudgetExpired && lineCut.Bound == executionRemaining
                && !Succeeding(work, prepared.Classification);
            if (executionExpired)
            {
                work.Result = null;
                work.Note = "the execution deadline ended this operation";
            }
            //◆ Invariant:    REQ-023 treats a standalone wait's own undecided expiry as neutral.
            else if (work.BudgetExpired && work.Result == null && work.Performed && work.Observed != null
                && work.LossSequence == 0 && prepared.Classification == EffectiveClassification.Neutral)
            {
                work.Result = new ObjectiveResult(ObjectiveResultKind.WaitExpired, work.Observations);
            }

            //◆ Invariant:    Use the original storage cut for the end evidence boundary. The line can request owed
            //◆               failure footage after its provider cut lapses without extending either cut.
            CaptureAnswer evidence = RecordBoundary(reference, Phase(work, prepared.Classification),
                executionExpired ? null : Trigger(work, prepared.Classification), verification,
                work.Observed ?? arrival.Observed, storageCut, cancellation);
            if (evidence?.StillNeed != null)
                CompleteVerificationStill(evidence.StillNeed, work.Observations?.Session, storageCut, cancellation);

            //◆ Invariant:    Retain the provider's positively named exact loss sequence even when the boundary details
            //◆               cannot be read.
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

        //◆ Invariant:    Use accepted authored timeout or valid ambient timeout after refusal. Preserve a refused value
        //◆               in meaning. Persistence uses the original execution cut.
        private TimeSpan OperationalBudget(CommandPreparation prepared)
        {
            return prepared.Refusal == RefusalExplanation.None
                ? prepared.Meaning.EffectiveTimeout : _state.CurrentTimeout;
        }

        //◆ Duty:
        //◆   Actor:      Line owner.
        //◆   Do:         Resubmit the original payload and observations on the received wait cut without replay or new
        //◆               outcome election. Re-drive the retained reader separately and report ReaderOwed only after
        //◆               every fact settled.
        public OwedLineFacts SettleOwed(MonotonicCut cut, CancellationToken cancellation)
        {
            CommandWriteAnswer ignored;
            return Settle(cut, cancellation, out ignored);
        }

        public CommandReference AttributedCommand(long lossSequence)
        {
            return _state.ReadAttributedCommand(lossSequence);
        }

        //◆ Invariant:    An accepted terminal forces returned control to Stop without rewriting the accepted payload.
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
            return new LineAnswer(status, Message(fact, status), continuation, terminal, persistence,
                ObservedValue(fact, status));
        }

        //◆ BoundInference:
        //◆   From:       The accepted cell of a passed pure read.
        //◆   Warrants:   Return its observed text, including empty, or null for an absent attribute. Never infer a
        //◆               value from messages, other rows or nonpassing status.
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

        //◆ Invariant:    Present the accepted fact's row status. Leave continuation, soft count and terminal election
        //◆               to the fact owner.
        private static LineStatus Status(CommandFact fact, ContinuationKind continuation)
        {
            if (fact == null || fact.Uncertainty != UncertaintyKind.None || fact.Result == null
                || fact.Result.Kind == ObjectiveResultKind.Unobservable)
                return LineStatus.Unestablished;
            if (fact.Result.Kind == ObjectiveResultKind.Succeeded) return LineStatus.Passed;
            //◆ Invariant:    REQ-023 keeps standalone expiry neutral and verification-only expiry
            //◆               continuation-permitted.
            if (fact.Result.Kind == ObjectiveResultKind.WaitExpired && fact.Admission != null
                && fact.Admission.Classification == EffectiveClassification.Neutral)
                return LineStatus.Neutral;
            return continuation == ContinuationKind.Continue ? LineStatus.FailedContinue : LineStatus.FailedStop;
        }

        //◆ Invariant:    Explain only the accepted result. A row may preview page text, table cells, counts,
        //◆               disabled, focused or checked state or HTTP status codes. Omit authored action inputs,
        //◆               field values and arbitrary attributes.
        private static string Message(CommandFact fact, LineStatus status)
        {
            if (fact == null || fact.Result == null) return "the authored line's outcome is not established";
            if (status == LineStatus.Passed || status == LineStatus.Neutral) return null;
            CommandObservations observations = fact.Result.Observations;
            ProtectedCommandMeaning meaning = fact.Admission?.Meaning;
            string cause = HttpFailureMessage(fact, meaning, observations) ?? FailureCause(observations?.ProviderCode);
            if (fact.Result.Kind == ObjectiveResultKind.Unobservable)
                return cause ?? "the authored operation's result is not observable";
            if (status == LineStatus.Unestablished) return null;
            if (fact.Result.Kind == ObjectiveResultKind.WaitExpired)
                return cause ?? "the wait condition did not settle";
            if (meaning != null && (meaning.Intent == CommandIntent.VerifyProperty || meaning.Intent == CommandIntent.VerifyCollection))
            {
                BrowserReadKind? read = meaning.ReadSelection?.Kind;
                if (read == BrowserReadKind.TextContent || read == BrowserReadKind.TableRow
                    || read == BrowserReadKind.ChildElementCount || read == BrowserReadKind.SelectorMatchCount
                    || read == BrowserReadKind.DisabledState || read == BrowserReadKind.FocusedState
                    || read == BrowserReadKind.CheckedState || read == BrowserReadKind.SelectedOptionMatchCount)
                {
                    ComparisonCell mismatch = FirstObservedMismatch(observations);
                    if (mismatch != null && mismatch.Matcher == "ordinal-equals")
                        return "verification did not match: expected " + Preview(mismatch.ProtectedExpected)
                            + ", observed " + Preview(mismatch.ProtectedObserved);
                }
                return cause ?? "verification failed; see the recorded row for details";
            }
            return cause ?? "the operation failed; see the recorded row for details";
        }

        private static string HttpFailureMessage(CommandFact fact, ProtectedCommandMeaning meaning,
            CommandObservations observations)
        {
            if (meaning == null || fact.Uncertainty != UncertaintyKind.None
                || observations == null || observations.Details.IsDefault)
                return null;
            ExpectedRequest request = meaning.Intent == CommandIntent.ActivateTarget ? meaning.ExpectedRequest : null;
            bool check = meaning.Intent == CommandIntent.CheckHttpStatus;
            bool server = meaning.Intent == CommandIntent.CheckAnswer;
            if (request == null && !check && !server) return null;

            CommandDetail detail = null;
            foreach (CommandDetail candidate in observations.Details)
            {
                if (candidate == null || candidate.ParentIdentity != null) continue;
                bool own = request != null
                    ? candidate.Identity == "observed-request:" + request.Method + " " + request.Origin + request.Path
                    : server ? SameServerAnswer(candidate)
                    : SameHttpCheck(candidate.Identity, meaning.OriginalTarget, candidate.Stage == "no-status");
                if (!own) continue;
                if (detail != null) return null;
                detail = candidate;
            }
            if (detail == null || detail.ParentIdentity != null || detail.Cells.IsDefault || detail.Cells.Length != 1)
                return null;
            if (request != null && request.BodyFields.Length != 0 && detail.Stage == "observed")
                return BodyFailureMessage(fact.Result.Kind, detail.Identity, request, observations.Details);
            ComparisonCell cell = detail.Cells[0];
            if (cell == null || cell.Row != 0 || cell.Column != "httpStatus" || cell.Matcher != "ordinal-equals"
                || cell.Matched || detail.Observation != cell.Observation || HttpStatusNumber(cell.ProtectedExpected) == 0)
                return null;

            if (request != null)
            {
                if (detail.Identity != "observed-request:" + request.Method + " " + request.Origin + request.Path
                    || HttpStatusNumber(cell.ProtectedExpected) != request.Status)
                    return null;
            }
            else if (server)
            {
                if (meaning.OriginalFields.IsDefault || (meaning.OriginalFields.Length != 2 && meaning.OriginalFields.Length != 3)
                    || cell.ProtectedExpected != meaning.OriginalFields[1]) return null;
            }
            else if (!SameHttpCheck(detail.Identity, meaning.OriginalTarget, detail.Stage == "no-status"))
                return null;

            ObjectiveResultKind result = fact.Result.Kind;
            if (detail.Stage == "status-differs" && result == ObjectiveResultKind.Failed
                && cell.Observation == Disposition.Observed && HttpStatusNumber(cell.ProtectedObserved) != 0
                && cell.ProtectedObserved != cell.ProtectedExpected)
                return "expected HTTP status " + cell.ProtectedExpected + ", observed " + cell.ProtectedObserved;
            if (cell.ProtectedObserved != null) return null;
            if (request != null && detail.Stage == "not-observed" && result == ObjectiveResultKind.Failed
                && cell.Observation == Disposition.Absent)
                return "no matching request was observed before the window closed";
            if (result != ObjectiveResultKind.Unobservable || cell.Observation != Disposition.Unavailable) return null;
            if (check) return detail.Stage == "no-status" ? "the GET did not establish an HTTP status" : null;
            if (server) return detail.Stage == "no-status" ? "the session has no established server answer" : null;
            switch (detail.Stage)
            {
                case "not-attributable": return "more than one request matched before the window closed";
                case "no-response": return "the matching request had no response before the window closed";
                case "not-closed": return "the request observation window was not confirmed closed";
                default: return null;
            }
        }

        //◆ Invariant:    Name only the declared paths and their dispositions, never an expected or observed value.
        //◆               Only the one body detail under the answered status detail speaks.
        private static string BodyFailureMessage(ObjectiveResultKind result, string parent, ExpectedRequest request,
            ImmutableArray<CommandDetail> details)
        {
            CommandDetail body = null;
            foreach (CommandDetail candidate in details)
            {
                if (candidate == null || candidate.ParentIdentity != parent || candidate.Identity
                    != "observed-request-body:" + request.Method + " " + request.Origin + request.Path) continue;
                if (body != null) return null;
                body = candidate;
            }
            if (body == null || body.Cells.IsDefault || body.Cells.Length != request.BodyFields.Length) return null;
            if (result == ObjectiveResultKind.Unobservable)
                return body.Stage == "body-unavailable" ? "the matching request's body was not one readable JSON value"
                    : body.Stage == "not-compared" ? "the matching request's body was not compared" : null;
            if (result != ObjectiveResultKind.Failed || body.Stage != "body-differs") return null;
            string named = null;
            for (int at = 0; at < body.Cells.Length; at++)
            {
                ComparisonCell cell = body.Cells[at];
                if (cell == null || cell.Column != request.BodyFields[at]) return null;
                if (cell.Matched) continue;
                string disposition = cell.Observation == Disposition.Observed ? " differs"
                    : cell.Observation == Disposition.Absent ? " missing" : null;
                if (disposition == null) return null;
                named = (named == null ? "" : named + ", ") + cell.Column + disposition;
            }
            return named == null ? null : "the matching request's body did not match its declared fields: " + named;
        }

        private static bool SameServerAnswer(CommandDetail detail)
        {
            const string prefix = "server-answer:";
            if (detail.Stage == "no-status") return detail.Identity == "server-answer";
            return detail.Identity != null && detail.Identity.Length > prefix.Length
                && detail.Identity.StartsWith(prefix, StringComparison.Ordinal);
        }

        private static bool SameHttpCheck(string identity, string path, bool noStatus)
        {
            const string prefix = "api-request:GET ";
            if (string.IsNullOrEmpty(path) || path[0] != '/' || identity == null) return false;
            if (noStatus) return identity == prefix + path;
            int authority = identity.StartsWith(prefix + "https://", StringComparison.Ordinal) ? prefix.Length + 8
                : identity.StartsWith(prefix + "http://", StringComparison.Ordinal) ? prefix.Length + 7 : -1;
            if (authority < 0) return false;
            int pathStart = authority;
            while (pathStart < identity.Length && identity[pathStart] != '/') pathStart++;
            if (pathStart == authority || identity.Length - pathStart != path.Length) return false;
            for (int at = 0; at < path.Length; at++)
                if (identity[pathStart + at] != path[at]) return false;
            return true;
        }

        private static int HttpStatusNumber(string text)
        {
            if (text == null || text.Length != 3 || text[0] < '1' || text[0] > '5'
                || text[1] < '0' || text[1] > '9' || text[2] < '0' || text[2] > '9') return 0;
            return 100 * (text[0] - '0') + 10 * (text[1] - '0') + (text[2] - '0');
        }

        private static ComparisonCell FirstObservedMismatch(CommandObservations observations)
        {
            if (observations == null || observations.Details.IsDefault || observations.Details.Length != 1) return null;
            CommandDetail detail = observations.Details[0];
            if (detail == null || detail.Cells.IsDefault) return null;
            foreach (ComparisonCell cell in detail.Cells)
            {
                if (cell != null && cell.Observation == Disposition.Observed && !cell.Matched
                    && cell.ProtectedExpected != null && cell.ProtectedObserved != null)
                    return cell;
            }
            return null;
        }

        private static string FailureCause(string code)
        {
            switch (code)
            {
                case "wait-until:elapsed": return "the ready condition was not established before the wait limit";
                case "wait-until:failure-visible": return "the named failure condition became visible";
                case "server-answer:schema-mismatch": return "the server answer does not conform to the selected schema";
                case "server-answer:schema-body-invalid": return "the server answer is invalid or ambiguous JSON";
                case "server-answer:schema-contract-unavailable": return "the selected answer schema is unavailable";
                case "server-answer:schema-contract-invalid": return "the selected answer schema is invalid or unsupported";
                case "server-answer:schema-body-too-large": return "the server answer body exceeds the comparison limit";
                case "server-answer:schema-body-unavailable": return "the server answer body is unavailable";
                case "server-answer:schema-evaluation-unavailable": return "the server answer cannot be evaluated within the supported schema bounds";
                case "target-duplicate":
                case "read:target-duplicate": return "the target matched more than one element";
                case "target-missing-at-lapse": return "the target was not found before the operation deadline";
                case "read:target-missing": return "the target was not found";
                case "read:attribute-absent": return "the target has no such attribute";
                case "read:row-missing": return "no table row matched the key";
                case "read:row-duplicate": return "more than one table row matched the key";
                case "read:key-column-missing": return "the key column was not found";
                case "read:column-missing": return "a requested column was not found";
                case "call:Expired":
                case "call:timeout": return "the browser operation timed out";
                case "call:playwright": return "the browser could not complete the action";
                default: return null;
            }
        }

        //◆ Invariant:    Bound the preview before copying. Omit text that cannot be shown as a plain quoted row value.
        private static string Preview(string text)
        {
            const int maximum = 80;
            int length = text.Length <= maximum ? text.Length : maximum;
            if (length < text.Length && text[length - 1] >= '\uD800' && text[length - 1] <= '\uDBFF') length--;
            char[] preview = new char[length];
            for (int at = 0; at < length; at++)
            {
                char unit = text[at];
                if (unit < ' ' || unit >= '\u007F' && unit <= '\u009F' || unit == '\u2028' || unit == '\u2029'
                    || unit == '"' || unit == '<' || unit == '>' || unit == '&') return "(see recorded row)";
                preview[at] = unit;
            }
            return "\"" + new string(preview) + (length < text.Length ? "…\"" : "\"");
        }

        private OwedLineFacts Settle(MonotonicCut cut, CancellationToken cancellation,
            out CommandWriteAnswer acknowledged)
        {
            acknowledged = null;
            //◆ Invariant:    Re-drive reader close first without requiring a fact owner.
            DriveOwedReader(cut, cancellation);
            if (!_state.HasOwedFacts)
            {
                if (_state.OwedReader != null) return OwedLineFacts.ReaderOwed;
                _state.EndAfterSettlement();
                return OwedLineFacts.None;
            }
            ILineFactRecording facts = _state.Recording;
            if (facts == null) return OwedLineFacts.Owed;

            //◆ Invariant:    For an unanswered call, keep settlement owed until the exact stored issuance or its
            //◆               complete absence is established. An unread prefix permits neither a submission nor replay.
            if (_state.CommandFactOwed && _state.OwedAttemptUnresolved)
            {
                NamedCommand probed = ProbeNamedCommand(_state.PendingBinding, _state.OwedCommand, cut,
                    cancellation);
                if (probed.Standing == Disposition.Unavailable) return OwedLineFacts.Owed;
                _state.ResolveOwedAttempt(probed.IssuedAttemptId);
            }

            bool participantRefused = false;
            //◆ Invariant:    Submit the observed cause before the command fact without admitting a new command.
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
                    //◆ Invariant:    An acknowledged command fact can become the stable answer while participant or
                    //◆               reader custody remains owed.
                    _state.RememberPendingAnswer(PresentAcknowledgedLine(acknowledged));
                }
                else if (acknowledged != null && acknowledged.Write != null
                    && acknowledged.Write.Status == FactWriteStatus.Refused) commandRefused = true;
            }

            if (!_state.HasOwedFacts)
            {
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
            //◆ Invariant:    Admit and record misplaced verification inputs and out-of-range authored timeouts as local
            //◆               refusals with their own reasons. They require no session, browser call or issuance.
            if (prepared.Refusal != RefusalExplanation.None)
                return Local(RefusalResult(line),
                    AuthoredCommandRules.TimeoutOverrideRefused(line)
                        ? "the authored operation timeout is outside the accepted bounds"
                        : "this authored operation does not accept the verification inputs this line carries",
                    arrival);
            if (line.Intent == CommandIntent.SetVerificationPoint) return Point(arrival);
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

        //◆ Duty:
        //◆   Actor:      Line owner.
        //◆   Do:         Record a representable out-of-range REQ-021 setting as local failure without browser work or
        //◆               ambient change. Apply a valid setting at local conclusion. Its owed or refused fact bars later
        //◆               authored admission.
        private LineWork Setting(CommandPreparation prepared, ClockReading arrival)
        {
            if (prepared.Refusal != RefusalExplanation.None)
                return Local(ObjectiveResultKind.Failed,
                    "the authored operation timeout is outside the accepted bounds", arrival);
            _state.AcceptTimeout(prepared.Meaning.EffectiveTimeout, prepared.Meaning.TimeoutSource);
            return Local(ObjectiveResultKind.Succeeded, null, arrival);
        }

        //◆ Invariant:    Verification point succeeds locally, without dispatch or issuance, and preserves the ambient
        //◆               budget and source. A valid timeout set or reset clears it.
        private LineWork Point(ClockReading arrival)
        {
            _state.AcceptPoint();
            return Local(ObjectiveResultKind.Succeeded, null, arrival);
        }

        //◆ Invariant:    A local conclusion uses the line's arrival reading, with no provider facts or attempt
        //◆               invented.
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

        //◆ Invariant:    The browser obtains establishment issuance. Only confirmed Established installs the returned
        //◆               exact session pair.
        private LineWork Established(ExecutionBinding binding, AuthoredLine line, CommandReference reference,
            MonotonicCut lineCut, ClockReading arrival, CancellationToken cancellation)
        {
            string attemptId = Attempt(reference);
            SessionAnswer answer = _sessions.EstablishSession(new EstablishSessionRequest(binding,
                new OwnedScope(binding.ExecutionId, OwnedScopeKind.Execution), line.Target,
                new EffectAttempt(reference, attemptId, EffectReason.First, FirstAttempt), lineCut,
                line.ProtectedValue), cancellation);
            if (answer == null) return Unanswered(true, arrival);
            ObservedSession session = answer.Session == null
                ? _state.CurrentSession : new ObservedSession(answer.Session.SessionId, answer.Session.Occurrence);
            if (answer.Status == SessionStatus.Established && answer.Session != null)
                _state.AcceptSession(answer.Session.SessionId, answer.Session.Occurrence);
            CommandObservations observations = SessionObservations(answer.ProviderCode, answer.Diagnostics,
                answer.DiagnosticsCollection, session, answer.Started, answer.DeliveryObserved,
                answer.CompletionObserved, answer.Observed, arrival, answer.Details);
            return Settlement(Outcome(answer.Status), Conclusion(answer.Status), answer.DeliveryObserved,
                answer.EndedByLoss, answer.IssueAnswer, IssuedAttempt(answer.Issued), true, observations,
                answer.Observed, answer.Started != null, answer.BudgetExpired);
        }

        //◆ Invariant:    Only confirmed Ended clears the exact active session. Ending one session ends neither another
        //◆               nor the execution.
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

        //◆ Invariant:    Read-only work asks for no issuance and retains its real read and poll observations. State
        //◆               changes supply one attempt, with dispatch allowed only on FreshIssued. Carry the frozen
        //◆               comparison, polarity and declared request, and omit polling for a single observation.
        private LineWork Performed(ExecutionBinding binding, AuthoredLine line, CommandReference reference,
            ObservedSession current, MonotonicCut lineCut, ClockReading arrival, ProtectedCommandMeaning meaning,
            CancellationToken cancellation)
        {
            bool singleObservation = meaning.SingleObservation;
            bool readOnly = ReadOnly(line.Intent)
                || line.Intent == CommandIntent.WaitUntil && line.WaitUntil?.RefreshInterval == null;
            string attemptId = readOnly ? null : Attempt(reference);
            EffectAttempt attempt = readOnly
                ? null : new EffectAttempt(reference, attemptId, EffectReason.First, FirstAttempt);
            EffectFacts answer = _effects.Perform(new PerformRequest(
                new SessionRef(reference.ExecutionId, current.SessionId, current.Occurrence), line.Intent,
                line.Target, line.ProtectedValue, ExpectedValuesOf(line), attempt,
                singleObservation ? TimeSpan.Zero : VerificationPollInterval,
                lineCut, line.ReadSelection, singleObservation, meaning.Match, meaning.Negated,
                meaning.ExpectedPatternFlags, meaning.ExpectedRequest, line.ServerMethod, line.WaitUntil,
                AccessibleCommand.FromWord(meaning.OriginalCommand)?.Role ?? AccessibleRole.None), cancellation);
            if (answer == null) return Unanswered(!readOnly, arrival);
            CommandObservations observations = new CommandObservations(answer.ProviderCode,
                Details(answer.Details), Diagnostics(answer.Diagnostics), answer.DiagnosticsCollection,
                Polls(answer.Polls), current, answer.Started, answer.DeliveryObserved,
                answer.CompletionObserved, _time.GetElapsedTime(arrival.Timestamp), answer.Ended);
            return Settlement(Outcome(answer.Status), answer.Conclusion, answer.DeliveryObserved,
                answer.EndedByLoss, answer.IssueAnswer, IssuedAttempt(answer.Issued), !readOnly, observations,
                answer.Ended, answer.Started != null, answer.BudgetExpired, RefusalResult(line));
        }

        //◆ Invariant:    A refused property or count check establishes no comparison. Record its admitted failure.
        private static ObjectiveResultKind RefusalResult(AuthoredLine line)
        {
            return line.Intent == CommandIntent.VerifyProperty
                || line.Intent == CommandIntent.CheckAnswer
                || line.ReadSelection?.Kind == BrowserReadKind.SelectorMatchCount
                ? ObjectiveResultKind.Unobservable : ObjectiveResultKind.Failed;
        }

        //◆ Invariant:    Name an attempt only from the record's own issuance receipt. A requested EffectAttempt
        //◆               establishes no stored attempt.
        private static string IssuedAttempt(EffectIssuance issued)
        {
            return issued == null ? null : issued.AttemptId;
        }

        //◆ Invariant:    Carry a missing expected-value collection as present and empty to match canonical consumed
        //◆               meaning.
        private static ImmutableArray<string> ExpectedValuesOf(AuthoredLine line)
        {
            return line.ExpectedValues.IsDefault ? ImmutableArray<string>.Empty : line.ExpectedValues;
        }

        //◆ Invariant:    Settle the admitted command once. Only an actual conclusion or definite pre-effect refusal
        //◆               supports an objective result. Otherwise retain explicit uncertainty with actual observations.
        //◆               A possible or existing issuance cannot authorize a second effect.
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

        //◆ Invariant:    Use ProviderLost for this operation's own named loss. An unconfirmed state-changing delivery
        //◆               uses DeliveryUnconfirmed. Confirmed delivery and read-only work without a conclusion remain
        //◆               completion-unobserved.
        private static UncertaintyKind Uncertainty(long loss, bool askedIssuance, bool delivery)
        {
            if (loss > 0) return UncertaintyKind.ProviderLost;
            return askedIssuance && !delivery
                ? UncertaintyKind.DeliveryUnconfirmed : UncertaintyKind.CompletionUnobserved;
        }

        //◆ BoundInference:
        //◆   From:       A negative issuance answer for this attempt.
        //◆   Warrants:   No effect issued here and no conclusion was established.
        //◆   LeavesOpen: Earlier effects.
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

        //◆ Invariant:    A missing provider answer establishes neither issuance nor absence. Use the bounded probe to
        //◆               resolve attempt provenance for a requested effect.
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

        //◆ Invariant:    Use one complete authenticated prefix to probe exact attempt provenance or stored conclusion.
        //◆               Unread or partial means unavailable. Never open over retained reader custody. An owed close
        //◆               cannot erase a completed read.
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

        //◆ BoundInference:
        //◆   From:       The exact reader's close answer.
        //◆   Warrants:   Only Retired clears custody. Lapse, withdrawal, Owed or absence keeps it held.
        private static bool RequestCloseAndObserveRetired(ICommandFactReader reader, MonotonicCut cut,
            CancellationToken cancellation)
        {
            ReaderCloseAnswer closed = reader.Close(cut, cancellation);
            return closed != null && closed.Status == ReaderCloseStatus.Retired;
        }

        //◆ Duty:
        //◆   Actor:      Line owner.
        //◆   Do:         Re-drive the retained reader's close under the supplied cut without needing a fact owner or
        //◆               substituting a reader.
        private void DriveOwedReader(MonotonicCut cut, CancellationToken cancellation)
        {
            ICommandFactReader reader = _state.OwedReader;
            if (reader == null) return;
            if (RequestCloseAndObserveRetired(reader, cut, cancellation)) _state.SettleReaderAfterRetirement();
        }

        //◆ Invariant:    Forward only the exact named loss, preserving received and source times, session, closure
        //◆               context and reported process identity. An unavailable or absent read forwards nothing.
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

        //◆ Invariant:    Keep control disconnection, member exit and page closure distinct. Control disconnection
        //◆               establishes no process exit.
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

        //◆ Invariant:    Preserve reported PID and birth. Keep absent identity and an unsupplied participant token
        //◆               absent.
        private static ParticipantIdentity Participant(ProcessRef participant)
        {
            return participant == null
                ? null : new ParticipantIdentity(participant.Pid, participant.StartTime, BrowserMemberRole);
        }

        //◆ Duty:
        //◆   Actor:      Line owner.
        //◆   Do:         Contain a capture boundary fault to the reached call and notify the original sink. REQ-047
        //◆               keeps evidence degradation from blocking the admitted provider operation or discarding its
        //◆               original settlement or attribution.
        private CaptureAnswer RecordBoundary(CommandReference command, BoundaryPhase phase, TriggerClass? trigger,
            bool verification, ObservationTime observed, MonotonicCut cut,
            CancellationToken cancellation, TimeSpan? admittedOperationBudget = null)
        {
            try
            {
                return _capture.RecordCommandBoundary(command, phase, trigger, verification, observed, cut,
                    cancellation, admittedOperationBudget);
            }
            //◆ Invariant:    Only the capture call is guarded. Capture cancellation is contained. Exhausted-memory
            //◆               failure propagates, and the filter makes no claim about fatal CLR failures.
            catch (Exception error) when (!(error is OutOfMemoryException))
            {
                //◆ Invariant:    Notify the pending request's original sink without classifying the error here.
                ILineFactRecording facts = _state.Recording;
                if (facts != null) facts.RememberFault(error, LifecycleFaultStep.CaptureBoundary);
                return null;
            }
        }

        //◆ Duty:
        //◆   Actor:      The row owner
        //◆   Do:         Request the image only after the verified row's outcome. Return no image after the short cut;
        //◆               keep subsequent still storage on the original execution cut.
        private void CompleteVerificationStill(VerificationStillNeed need, ObservedSession session,
            MonotonicCut executionCut, CancellationToken cancellation)
        {
            VerificationStillImage still = AskForVerificationImage(need, session, executionCut, cancellation);
            try
            {
                _capture.CompleteVerificationStill(need, still, executionCut, cancellation);
            }
            catch (Exception error) when (!(error is OutOfMemoryException))
            {
                _state.Recording?.RememberFault(error, LifecycleFaultStep.CaptureBoundary);
            }
        }

        private VerificationStillImage AskForVerificationImage(VerificationStillNeed need, ObservedSession session,
            MonotonicCut executionCut, CancellationToken cancellation)
        {
            try
            {
                long now = _time.GetTimestamp();
                TimeSpan remaining = executionCut.Remaining(_time.GetElapsedTime(executionCut.EntryTimestamp, now));
                var cut = new MonotonicCut(now, remaining < VerificationImageBudget
                    ? remaining : VerificationImageBudget);
                VerificationImageAnswer image = session == null || remaining <= TimeSpan.Zero
                    ? null : _effects.CaptureVerificationImage(
                        new SessionRef(need.Command.ExecutionId, session.SessionId, session.Occurrence), cut,
                        cancellation);
                bool exact = image?.Standing == VerificationImageStanding.Captured && image.Session != null
                    && image.Session.ExecutionId == need.Command.ExecutionId
                    && image.Session.SessionId == session.SessionId && image.Session.Occurrence == session.Occurrence;
                GapKind reason = image?.Standing == VerificationImageStanding.Expired ? GapKind.Missing
                    : image == null || image.Standing == VerificationImageStanding.Unavailable
                        ? GapKind.Unavailable : GapKind.Unknown;
                return exact ? new VerificationStillImage(session, image.Observed, image.Jpeg)
                    : new VerificationStillImage(null, null, default, reason);
            }
            catch (Exception error) when (!(error is OutOfMemoryException))
            {
                _state.Recording?.RememberFault(error, LifecycleFaultStep.CaptureBoundary);
                return new VerificationStillImage(null, null, default, GapKind.Unknown);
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
            //◆ Invariant:    A stored-result presentation requests no footage. The owner that performed the command
            //◆               owns its failure boundaries.
            if (work.PresentStoredConclusion) return null;
            if (work.LossSequence > 0) return TriggerClass.InterruptionOrBoundaryLoss;
            return classification == EffectiveClassification.Blocking
                ? TriggerClass.BlockingFailure : TriggerClass.ContinuedFailure;
        }

        //◆ Invariant:    REQ-023 makes only a standalone Neutral wait's expiry neutral. Other expiries request footage
        //◆               according to their own failure classification without electing an outcome here.
        private static bool Succeeding(LineWork work, EffectiveClassification classification)
        {
            if (work.Result == null) return false;
            if (work.Result.Kind == ObjectiveResultKind.Succeeded) return true;
            return work.Result.Kind == ObjectiveResultKind.WaitExpired
                && classification == EffectiveClassification.Neutral;
        }

        //◆ Invariant:    Session operations report no comparison or poll. Measure duration from this line's arrival
        //◆               timestamp.
        private CommandObservations SessionObservations(string providerCode,
            ImmutableArray<DiagnosticEntry> diagnostics, DiagnosticsCollection collection, ObservedSession session,
            ObservationTime started, bool delivery, bool completion, ObservationTime observed, ClockReading arrival,
            ImmutableArray<CommandDetail> details = default(ImmutableArray<CommandDetail>))
        {
            return new CommandObservations(providerCode, details.IsDefault ? ImmutableArray<CommandDetail>.Empty : details,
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

        //◆ Invariant:    Keep the browser's actual establish/end conclusion and distinguish an original execution lapse
        //◆               at settlement.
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

        //◆ BoundInference:
        //◆   From:       Refused or Conflict on admission.
        //◆   Warrants:   This request was not admitted. An exact retry reuses the refusal and leaves the ordinal free.
        //◆               Busy, unavailable, uncertain, expired or withdrawn replies keep the original proposal owed.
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
                || intent == CommandIntent.WaitCondition || intent == CommandIntent.ObserveValue
                || intent == CommandIntent.CheckAnswer;
        }

        private static bool Verification(AuthoredLine line)
        {
            return line.Intent == CommandIntent.VerifyProperty || line.Intent == CommandIntent.VerifyCollection
                || line.Intent == CommandIntent.WaitUntil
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Form invariant decimal text locally.
        //◇   Because:    This kind cannot acquire a culture provider or ambient culture.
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
