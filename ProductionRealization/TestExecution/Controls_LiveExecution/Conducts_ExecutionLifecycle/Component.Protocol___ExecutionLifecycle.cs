//◆ Order activation, one deadline, truthful terminal election, handoff and actual foreground release.
//◆ Best-known arts: explicit protocol; functional outcome rule; ownership-based cleanup.
//◇ Minimal sufficiency: foreground cleanup and release do not wait for media or publication.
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
using Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal sealed class ExecutionLifecycle : IRunControl, ILifecycleAdvance, ILineFactRecording
    {
        //◆ REQ-021: frozen whole-execution default and accepted override bound (values below); the operation
        //◆ timeout can neither replace nor extend it.
        private static readonly TimeSpan DefaultExecutionDuration = TimeSpan.FromMinutes(20);
        private static readonly TimeSpan ShortestExecutionDuration = TimeSpan.FromSeconds(20);
        //◆ REQ-020: frozen default and highest accepted override for the one continuation counter (values below).
        private const int DefaultSoftFailureMaximum = 4;
        private const int HighestSoftFailureMaximum = 4;
        //◆ Autonomous ending-pass budget; it never extends, restarts or replaces the caller's cut.
        private static readonly TimeSpan EndingPassBudget = TimeSpan.FromSeconds(5);
        //◆ Optional diagnostic pulls/appends must leave time for mandatory ending work within the pass.
        private static readonly TimeSpan DiagnosticsPassBudget = TimeSpan.FromSeconds(2);
        //◆ Per-pass diagnostic-prefix limit; further prefixes remain owed. This owner's own throttle, never a
        //◆  batch size offered to the producer.
        //◇ Drain interleaved sessions in one pass so sealing needn't wait for a wake per session.
        private const int DiagnosticsBatchesPerPass = 32;
        //◆ Unknown diagnostic-collection gaps name this execution, never an unobserved command or window.
        private const string DiagnosticsObserverSource = "browser-diagnostics-observer";
        private const int ProbePageFacts = 256;
        private const long ProbePageBytes = 1048576L;

        private readonly StorageRoot _root;
        private readonly ILineExecution _lines;
        private readonly IRecordControl _record;
        private readonly IRecordCommands _commands;
        //◆ Capture facts and Commands belong to the same record course.
        //◇ Session diagnostics use an independent append slot, so they arrive through a separate port.
        private readonly IRecordCapture _captureFacts;
        private readonly IRecordRead _read;
        private readonly IExecutionOutcomeRules _outcomes;
        private readonly IPolicyResolutionRead _policy;
        private readonly IBrowserSessions _sessions;
        private readonly IBrowserEffects _effects;
        private readonly ICaptureControl _capture;
        private readonly ILiveHandoff _handoff;
        private readonly IWorkKick _kick;
        private readonly IOwnedProcessControl _processes;
        private readonly IOwnedProcessRead _processRead;
        private readonly IHostObservation _observation;
        private readonly ILiveDeadline _deadline;
        private readonly ILifecycleProgress _progress;
        private readonly LifecycleStanding _state;
        private readonly TimeProvider _time;
        //◆ Activate's stop channel, held for exactly this activation's attempt: it carries the one runner timeout
        //◆ response and is never used to deliver an ordinary line answer.
        private IScriptStop _stop;
        //◆ One last observed catch and a count of them, both operational: neither elects an outcome, and a count
        //◆ difference across one ending pass is what names a LifecycleFault blocker for that pass.
        private LifecycleFaultObservation _lastFault;
        private int _lastEndingBlockers = int.MaxValue;

        internal ExecutionLifecycle(StorageRoot root,
            ILineExecution lines,
            IRecordControl record,
            IRecordCommands commands,
            IRecordCapture captureFacts,
            IRecordRead read,
            IExecutionOutcomeRules outcomes, IPolicyResolutionRead policy, IBrowserSessions sessions,
            IBrowserEffects effects, ICaptureControl capture, ILiveHandoff handoff, IWorkKick kick,
            IOwnedProcessControl processes, IOwnedProcessRead processRead, IHostObservation observation,
            ILiveDeadline deadline, ILifecycleProgress progress, LifecycleStanding state, TimeProvider time)
        {
            _root = root;
            _lines = lines;
            _record = record;
            _commands = commands;
            _captureFacts = captureFacts;
            _read = read;
            _outcomes = outcomes;
            _policy = policy;
            _sessions = sessions;
            _effects = effects;
            _capture = capture;
            _handoff = handoff;
            _kick = kick;
            _processes = processes;
            _processRead = processRead;
            _observation = observation;
            _deadline = deadline;
            _progress = progress;
            _state = state;
            _time = time;
        }

        public RunActivationAnswer Activate(RunActivationRequest request,
            IScriptStop stop,
            CancellationToken cancellation)
        {
            if (request == null || string.IsNullOrEmpty(request.InvocationId) || request.ExternalReferences == null
                || request.Runner == null)
                return Refused(RefusalExplanation.Invalid);
            if (!AcceptedSettings(request))
                return Refused(RefusalExplanation.Invalid);
            if (!_state.TryBeginAttempt())
                return Refused(RefusalExplanation.Conflict);
            try
            {
                //◆ This instance already holds its one original activation: a repeat of the same invocation and
                //◆ the same canonical meaning answers Existing, and a different invocation or changed meaning
                //◆ conflicts here too. Nothing is re-proposed, re-armed or re-resolved on either path.
                ActivationSnapshot already = _state.ReadActivation();
                if (already != null)
                {
                    if (!SameProposedMeaning(already, request))
                        return Refused(RefusalExplanation.Conflict);
                    return new RunActivationAnswer(ConfirmRetainedActivation(already, request.Cut, cancellation),
                        already.Binding, PolicyKindOf(already), RefusalExplanation.None);
                }

                //◆ Predecessor settlement precedes acquisition, and an owed, unavailable or absent reply is never
                //◆ read as a release: only an actually Settled predecessor admits this activation.
                RunnerPredecessor predecessor = request.Predecessor;
                if (predecessor != null && predecessor.Standing == PredecessorStanding.Unreleased)
                {
                    SettlementAnswer settled = ReadPredecessorSettlement(predecessor, request.Cut, cancellation);
                    if (settled == null || settled.Status != SettlementStatus.Settled)
                        return new RunActivationAnswer(UnsettledStatus(settled), null, null,
                            RefusalExplanation.None);
                }

                ClockReading reading = ReadClockQuietly();
                if (reading == null)
                    return new RunActivationAnswer(RunActivationStatus.Unavailable, null, null,
                        RefusalExplanation.None);
                CutEnd end = EndOf(request.Cut, reading, cancellation);
                if (end != CutEnd.None)
                    return new RunActivationAnswer(end == CutEnd.Expired
                        ? RunActivationStatus.Expired : RunActivationStatus.Cancelled, null, null,
                        RefusalExplanation.None);

                //◆ Coordinates must be established before the activation is accepted: without the reading's own
                //◆ persisted observation and actual clock domain there is nothing truthful to stamp, and no
                //◆ substitute domain or origin is invented.
                if (reading.Observed == null || string.IsNullOrEmpty(reading.Observed.ClockDomain))
                    return new RunActivationAnswer(RunActivationStatus.Unavailable, null, null,
                        RefusalExplanation.None);

                ExecutionBinding binding = ExecutionIdentity.BindInvocation(_root, request.InvocationId);
                RecordOpenAnswer opened = _record.Open(binding, RecordOpenPurpose.Live, request.Cut, cancellation);
                if (opened == null || opened.Status != RecordOpenStatus.Opened)
                    return new RunActivationAnswer(OpenedStatus(opened), null, null, OpenRefusal(opened));
                //◆ A durable activation read back here is historical evidence, not authority. This instance holds
                //◆ no original proposal or live cut for it, so it is never turned into a live activation: no timer
                //◆ or capture is started, normal admission stays closed, the custody already acquired is driven,
                //◆ and recovery remains the designated consumer of that historical work.
                //◆ The refusal states only that this activation is refused: it is not a claim that the acquired
                //◆ Record course was released. Retire owns re-driving and reporting any still-owed close.
                if (opened.Activation != null)
                {
                    _state.CloseAdmission(reading.Observed);
                    CloseRecordQuietly(request.Cut, cancellation);
                    return new RunActivationAnswer(RunActivationStatus.Refused, null,
                        PolicyKindOf(opened.Activation), RefusalExplanation.OriginalOwnerEnded);
                }

                //◆ Retain the one original proposal and its live cut before the first append, then arm the one
                //◆ deadline and start capture exactly once. A later retry reuses both, so a delayed or lost
                //◆ acknowledgement cannot extend the original duration.
                ActivationSnapshot activation = ProposedActivation(request, binding, reading, cancellation);
                MonotonicCut executionCut = new MonotonicCut(reading.Timestamp,
                    activation.Settings.ExecutionDuration);
                if (!_state.RetainProposedActivation(activation, executionCut))
                    return Refused(RefusalExplanation.Conflict);
                _stop = stop;
                //◆ The deadline owns this execution's ending, so failing to arm it is an activation failure and
                //◆  not evidence degradation: a duration this host cannot enforce was never admitted. It is
                //◆  established here, before capture starts and before the activation is committed or
                //◆  acknowledged, so a failure leaves only a pending proposal with no admitted work and no
                //◆  durable Activation fact, which retirement closes promptly and no later writer can read.
                //◆ That failure is definite, so this activation's admission closes with it, in the same words a
                //◆  refused activation already uses above. The closure is what a later retry of this exact
                //◆  request reads: this instance never arms a second time, because the one arming is the only
                //◆  one its deadline owner accepts, so a course that lost it can only be refused again.
                if (!TryArmDeadline(executionCut))
                {
                    _state.CloseAdmission(reading.Observed);
                    return new RunActivationAnswer(RunActivationStatus.Unavailable, activation.Binding,
                        PolicyKindOf(activation), RefusalExplanation.None);
                }
                FactWriteAnswer written = CommitFact(PendingCommandKind.Activation, activation, null, null, null,
                    null, 0, request.Cut, cancellation);
                if (written == null || !Accepted(written.Status))
                    return new RunActivationAnswer(WriteStatus(written), activation.Binding,
                        PolicyKindOf(activation), RefusalExplanation.None);

                AcknowledgeAndBeginProgress(activation, request.Cut, cancellation);
                return new RunActivationAnswer(RunActivationStatus.Activated, activation.Binding,
                    PolicyKindOf(activation), RefusalExplanation.None);
            }
            catch (Exception error)
            {
                RememberFault(CategoryOf(error), null);
                return new RunActivationAnswer(RunActivationStatus.Failed, null, null, RefusalExplanation.None);
            }
            finally { _state.EndAttempt(); }
        }

        public LineAnswer Execute(ExecuteRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null || string.IsNullOrEmpty(request.RequestId)
                || request.Line == null)
                return RefusedLine(RefusalExplanation.Invalid);
            ActivationSnapshot activation = _state.ReadActivation();
            if (activation == null)
                return new LineAnswer(LineStatus.Unestablished, null, ContinuationKind.Stop, null,
                    TerminalPersistence.NotApplicable);
            if (!SameBinding(activation.Binding, request.Binding))
                return RefusedLine(RefusalExplanation.Foreign);
            if (!_state.TryBeginAttempt())
                return RefusedLine(RefusalExplanation.Conflict);
            try
            {
                //◆ Authored work needs this instance's own acknowledged activation and its own live cut: an
                //◆ unacknowledged or absent one admits no line rather than running on an unknown budget.
                MonotonicCut? retainedCut = LiveExecutionCut();
                if (!retainedCut.HasValue || !_state.IsActivationAcknowledged())
                    return new LineAnswer(LineStatus.Unestablished, null, ContinuationKind.Stop, null,
                        TerminalPersistence.NotApplicable);
                MonotonicCut executionCut = retainedCut.Value;
                ClockReading arrival = ReadClockQuietly();
                if (arrival == null)
                    return new LineAnswer(LineStatus.Unestablished, null, ContinuationKind.Stop, null,
                        TerminalPersistence.NotApplicable);
                //◆ REQ-021: once the original deadline has elapsed or admission has closed, no later normal
                //◆ operation is admitted; the current control answers Stop with whatever terminal is accepted.
                if (executionCut.Lapsed(ElapsedTo(executionCut, arrival)) || Ending())
                    return PresentCurrentTerminal(RefusedLine(RefusalExplanation.Closed));

                //◆ The exact retained write settles before this new request, and no new proposal follows an
                //◆ unknown reply: the line keeps its original owed facts at its own source meanwhile.
                SettlePendingCommandWrite(executionCut, cancellation);
                if (_state.ReadPendingCommit() != null)
                    return PresentCurrentTerminal(new LineAnswer(LineStatus.Unestablished, null,
                        ContinuationKind.Continue, null, TerminalPersistence.NotApplicable));

                LineAnswer answer = _lines.Run(request.Binding, request.RequestId, request.Line, arrival,
                    executionCut, this, cancellation);
                return PresentCurrentTerminal(answer);
            }
            catch (Exception error)
            {
                RememberFault(CategoryOf(error), null);
                return PresentCurrentTerminal(new LineAnswer(LineStatus.Unestablished, null,
                    ContinuationKind.Continue, null, TerminalPersistence.NotApplicable));
            }
            finally { _state.EndAttempt(); }
        }

        public ObservationAnswer ObserveBoundary(BoundaryObservationRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null || request.Observed == null)
                return ObservationAnswer.Ignored;
            ActivationSnapshot activation = _state.ReadActivation();
            if (activation == null || !SameBinding(activation.Binding, request.Binding))
                return ObservationAnswer.Ignored;
            MonotonicCut? retainedCut = LiveExecutionCut();
            if (!retainedCut.HasValue) return ObservationAnswer.Ignored;
            try
            {
                MonotonicCut cut = retainedCut.Value;
                LifecycleFact observed = ObservedBoundaryFact(activation, request);
                bool runnerLoss = request.Boundary == BoundaryKind.Runner
                    && request.Observation == BoundaryObservationKind.Disconnected;
                if (runnerLoss && !_state.TryRetainRunnerLoss(observed, RunnerExitFact(activation, request),
                    out ObservationAnswer declined)) return declined;
                SettlePendingCommandWrite(cut, cancellation);
                if (_state.ReadPendingCommit() != null) return ObservationAnswer.Owed;
                if (runnerLoss) return DrainRunnerLoss(cut, cancellation)
                    ? ObservationAnswer.Recorded : ObservationAnswer.Owed;
                //◆ As for a drained loss: this owner's own original fact asks for its evidence window before the
                //◆ command-log append, which may block or answer unknown.
                RecordExecutionBoundaryQuietly(observed, cut, cancellation);
                FactWriteAnswer written = CommitFact(PendingCommandKind.Lifecycle, null, observed, null, null,
                    observed, 0, cut, cancellation);
                return written != null && Accepted(written.Status)
                    ? ObservationAnswer.Recorded : ObservationAnswer.Owed;
            }
            catch (Exception error)
            {
                RememberFault(CategoryOf(error), null);
                return ObservationAnswer.Owed;
            }
        }

        public EndAnswer End(EndRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null || string.IsNullOrEmpty(request.RequestId))
                return new EndAnswer(EndStatus.Refused, null, true, NoBlockers(), _lastFault);
            ActivationSnapshot activation = _state.ReadActivation();
            if (activation == null || !SameBinding(activation.Binding, request.Binding))
                return new EndAnswer(EndStatus.Refused, null, true, NoBlockers(), _lastFault);

            //◆ The caller's reported supported-completion failure enters this execution's own command standing
            //◆ before anything freezes, so the ending reads one aggregate of the failures the runtime accepted and
            //◆ the one its caller observed. It is recorded for this activation's own binding only, and before the
            //◆ cut is judged, because the report was made whether or not this pass goes on to run.
            //◇ No terminal is decided here: the existing pure rule already elects Failed for a normal end whose
            //◇ summary carries a supported failure, so this adds no outcome and invents no browser effect.
            if (request.SupportedCompletionFailed) _state.ObserveReportedSupportedFailure();

            //◆ End receipt precedes other work: admission closes and every source stop is requested before any
            //◆ fallible record I/O, so a lapsed cut, a withdrawn caller or a failing record port cannot postpone
            //◆ it. Only the original elapsed-first deadline decides normal End versus timeout.
            CloseAdmissionAndStopSources(activation, request.Cut, cancellation);

            ClockReading reading = ReadClockQuietly();
            CutEnd end = reading == null ? CutEnd.None : EndOf(request.Cut, reading, cancellation);
            if (end != CutEnd.None)
                return new EndAnswer(end == CutEnd.Expired ? EndStatus.Expired : EndStatus.Cancelled,
                    _state.ReadAcceptedTerminal(), true, NoBlockers(), _lastFault);

            //◆ A caller that cannot take the slot reports the pass it could not run as owed; it names no blocker
            //◆ it did not observe, so a concurrent pass is never reported as an owed writer.
            if (!_state.TryBeginAttempt())
            {
                RequestProgressQuietly();
                return new EndAnswer(EndStatus.Owed, _state.ReadAcceptedTerminal(), true, NoBlockers(),
                    _lastFault);
            }
            ImmutableArray<ReleaseBlocker> blockers;
            try { blockers = DriveEndingPass(activation, request.Cut, cancellation); }
            finally { _state.EndAttempt(); }
            //◆ Future progress is asked for only after this caller's own pass, and only while something is still
            //◆ owed, so an immediate background pass can never race this caller's own attempt.
            if (blockers.Length > 0) RequestProgressQuietly();
            TerminalSnapshot terminal = _state.ReadAcceptedTerminal();
            return new EndAnswer(terminal != null ? EndStatus.TerminalReported : EndStatus.Owed, terminal,
                blockers.Length > 0, blockers, _lastFault);
        }

        public ReleaseAnswer AwaitRelease(AwaitReleaseRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null)
                return new ReleaseAnswer(ReleaseStatus.Refused, NoBlockers(), _lastFault);
            ActivationSnapshot activation = _state.ReadActivation();
            if (activation == null || !SameBinding(activation.Binding, request.Binding))
                return new ReleaseAnswer(ReleaseStatus.Refused, NoBlockers(), _lastFault);
            if (_state.ReadPhase() == LifecyclePhase.Released)
                return new ReleaseAnswer(ReleaseStatus.Released, NoBlockers(), _lastFault);
            //◆ Release answers for one exact accepted terminal identity; a named other terminal is refused rather
            //◆ than released against this execution's own facts.
            TerminalSnapshot accepted = _state.ReadAcceptedTerminal();
            if (!string.IsNullOrEmpty(request.TerminalIdentity) && accepted != null
                && !string.Equals(accepted.Identity, request.TerminalIdentity))
                return new ReleaseAnswer(ReleaseStatus.Refused, NoBlockers(), _lastFault);
            if (!_state.TryBeginAttempt())
            {
                RequestProgressQuietly();
                return new ReleaseAnswer(ReleaseStatus.Owed, NoBlockers(), _lastFault);
            }
            ImmutableArray<ReleaseBlocker> blockers;
            try { blockers = DriveEndingPass(activation, request.Cut, cancellation); }
            finally { _state.EndAttempt(); }
            if (blockers.Length > 0) RequestProgressQuietly();
            return new ReleaseAnswer(blockers.Length == 0 ? ReleaseStatus.Released : ReleaseStatus.Owed,
                blockers, _lastFault);
        }

        public RunRetireAnswer Retire(RunRetireRequest request, CancellationToken cancellation)
        {
            MonotonicCut cut = request != null ? request.Cut : OwnEndingCut();
            //◆ An acting activation or ending pass retains its owners until that pass returns.
            if (!_state.TryBeginAttempt()) return Unfinished(cut, cancellation);
            try { return RetireOwners(cut, cancellation); }
            finally { _state.EndAttempt(); }
        }

        private RunRetireAnswer RetireOwners(MonotonicCut cut, CancellationToken cancellation)
        {
            ActivationSnapshot activation = _state.ReadActivation();
            //◆ An acknowledged activation that has not released is a live execution, and this call joins owners;
            //◆  it never ends one. Its one original cut was armed before that acknowledgement and still owns the
            //◆  ending, so nothing is retired, stopped or closed here while that stands: disposing the deadline
            //◆  or the progress activity would leave no owner able to reach a terminal, a release or a closure,
            //◆  and the course would be stranded with its record open. Channel loss is recorded as the boundary
            //◆  observation it is and elects no End.
            //◆ The lapse or an actual End drives the existing ending, which stops the deadline itself and
            //◆  releases the durable handoff and physical custody; the next attempt then joins the real owners.
            //◆ A proposal this instance retained but never acknowledged admitted no authored work, so there is
            //◆  no live course to protect and nothing to wait for: its unused resources are closed promptly, and
            //◆  whatever its own append actually established stays the record's to state. A refused append left
            //◆  nothing durable; an unknown one may have left the activation durable, and either way this host
            //◆  invents no End, no runner death and no handoff for it, so the later writer's authority over that
            //◆  durable fact is exactly what it was. Startup and no admission stay prompt for the same reason.
            if (_state.IsActivationAcknowledged() && _state.ReadPhase() != LifecyclePhase.Released)
                return Unfinished(cut, cancellation);
            bool owed = false;
            RunRetireAnswer deadlineRetired = RetireDeadlineQuietly(cut, cancellation);
            if (deadlineRetired == null || deadlineRetired.Status != RunRetireStatus.Retired) owed = true;
            RunRetireAnswer progressRetired = RetireProgressQuietly(cut, cancellation);
            if (progressRetired == null || progressRetired.Status != RunRetireStatus.Retired) owed = true;
            CaptureAnswer captured = RetireCaptureQuietly(_state.ReadAcceptedTerminal(),
                _state.ReadAdmissionClosure(), cut, cancellation);
            if (captured == null || captured.Standing != CaptureStanding.Retired) owed = true;
            if (activation != null)
            {
                BrowserRetireAnswer browser = RetireBrowserQuietly(activation, cut, cancellation);
                if (browser == null || browser.Status != BrowserRetireStatus.Retired) owed = true;
                RetireOwnedResult processes = RetireProcessesQuietly(activation, cut, cancellation);
                if (processes == null || processes.Status != RetireOwnedStatus.Retired) owed = true;
            }
            RecordCloseAnswer closed = CloseRecordQuietly(cut, cancellation);
            if (closed == null || !closed.CommandsClosed || !closed.EvidenceClosed) owed = true;
            if (!owed) return new RunRetireAnswer(RunRetireStatus.Retired);
            return Unfinished(cut, cancellation);
        }

        //◆ A retirement that did not finish, read elapsed-first: a cut that already lapsed is Owed work this
        //◆ owner still keeps, and only a withdrawal before that lapse is Cancelled. The duty is identical
        //◆ either way, so the standing names which end the caller's own cut actually reached.
        private RunRetireAnswer Unfinished(MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp, _time.GetTimestamp()),
                cancellation.IsCancellationRequested);
            return new RunRetireAnswer(end == CutEnd.Withdrawn
                ? RunRetireStatus.Cancelled : RunRetireStatus.Owed);
        }

        //◆ One autonomous pass, covering both of this owner's own duties.
        //◆ The diagnostics pull runs first, outside _attemptSlot (Execute's own conflict slot): a held Evidence
        //◆  append must never block or fail a command, so the drain has its own slot and never runs on a
        //◆  caller's thread.
        //◆ Released answers true only from a phase already Released, or this pass's own completed Ending work
        //◆  reaching it (zero blockers); a pass before Ending never reports Released, however quiet the console.
        public LifecycleAdvanceAnswer AdvanceLifecycle()
        {
            ActivationSnapshot activation = _state.ReadActivation();
            if (activation == null) return new LifecycleAdvanceAnswer(false, false);
            //◆ What this pass actually made durable is read from the acknowledged state it would have moved.
            //◆ A completed drain is NOT progress: it answers true for a healthy empty or unchanged poll, which
            //◆ is the ordinary state of a quiet execution, so treating completeness as progress would have
            //◆ every poll claim advancement forever and hide a permanently owed tail.
            long cursorBefore = _state.ReadDiagnosticsCursor();
            SessionDiagnosticsCoverage coverageBefore = _state.ReadAcknowledgedCoverage();
            bool unknownBefore = _state.IsDiagnosticsUnknownDisclosed();
            bool producerUnestablished;
            //◆ A live pass is never the final disclosure: a reading that failed now may well succeed next.
            DrainSessionDiagnostics(activation, OwnDiagnosticsCut(), CancellationToken.None, false,
                out producerUnestablished);
            if (_state.ReadPhase() == LifecyclePhase.Released)
                return new LifecycleAdvanceAnswer(RecordedDiagnostics(cursorBefore, coverageBefore,
                    unknownBefore), true);
            if (_state.ReadPhase() != LifecyclePhase.Ending)
                return new LifecycleAdvanceAnswer(RecordedDiagnostics(cursorBefore, coverageBefore,
                    unknownBefore), false);
            //◆ Nonblocking: a caller operation already acting yields no progress rather than queueing behind it,
            //◆ so neither the deadline nor the stop callback ever waits for this activity.
            if (!_state.TryBeginAttempt())
                return new LifecycleAdvanceAnswer(RecordedDiagnostics(cursorBefore, coverageBefore,
                    unknownBefore), false);
            try
            {
                //◆ Progress is an actually smaller blocker set than the previous pass left, a newly durable
                //◆ evidence row, or reached release; a completed pass that established nothing new reports none.
                int before = _lastEndingBlockers;
                ImmutableArray<ReleaseBlocker> blockers = DriveEndingPass(activation, OwnEndingCut(),
                    CancellationToken.None);
                return new LifecycleAdvanceAnswer(
                    RecordedDiagnostics(cursorBefore, coverageBefore, unknownBefore)
                    || blockers.Length < before, blockers.Length == 0);
            }
            finally { _state.EndAttempt(); }
        }

        public CommandWriteAnswer Admit(CommandAdmission command, MonotonicCut cut, CancellationToken cancellation)
        {
            if (command == null || command.Reference == null || command.Meaning == null)
                return RefusedCommandWrite(RecordFault.Invalid);
            if (_state.ReadActivation() == null) return RefusedCommandWrite(RecordFault.Unestablished);
            //◆ After admission closure no later command is admitted; an already-admitted command's late result
            //◆ still settles through RecordResult.
            if (Ending()) return RefusedCommandWrite(RecordFault.Closed);
            //◆ This owner's own retained write settles first, so the drain that follows never meets an occupied
            //◆ slot and no boundary observation is proposed over a command payload still owed here.
            SettlePendingCommandWrite(cut, cancellation);
            if (_state.ReadPendingCommit() != null) return OwedCommandWrite();
            //◆ Drain known attributed losses before Admit; owed observations remain original and admit no new
            //◆ command. Real fact debt gates this admission; a standing that reports only the line owner's own
            //◆ record-reader cleanup is native close debt and does not hold back an otherwise admissible line.
            OwedLineFacts owed = SettleKnownLossesBeforeAdmit(cut, cancellation);
            if (owed != OwedLineFacts.None && owed != OwedLineFacts.ReaderOwed) return OwedCommandWrite();
            return CommitCommand(PendingCommandKind.Admission, command, command.Reference, null, null,
                UncertaintyKind.None, null, AdmittedState(command), cut, cancellation);
        }

        public CommandWriteAnswer RecordResult(CommandReference command, string attemptId, ObjectiveResult result,
            MonotonicCut cut, CancellationToken cancellation)
        {
            if (command == null || result == null) return RefusedCommandWrite(RecordFault.Invalid);
            if (_state.ReadActivation() == null) return RefusedCommandWrite(RecordFault.Unestablished);
            SettlePendingCommandWrite(cut, cancellation);
            if (_state.ReadPendingCommit() != null) return OwedCommandWrite();
            bool established;
            OutcomeCommand pending = CompletedState(command, result, cut, cancellation, out established);
            //◆ An admission the record actually read and did not contain is a refused prerequisite; one that
            //◆ could not be read at all is unavailable, so the line keeps its original facts and retries.
            if (pending == null)
                return established ? RefusedCommandWrite(RecordFault.PrerequisiteMissing) : OwedCommandWrite();
            //◆ attemptId reaches the record exactly as the line supplied it, a null or empty one included: a
            //◆ result without a stored state-changing issuance names none, and none is ever fabricated here.
            return CommitCommand(PendingCommandKind.Result, null, command, attemptId, result,
                UncertaintyKind.None, result.Observations, pending, cut, cancellation);
        }

        public CommandWriteAnswer RecordUncertainty(CommandReference command, string attemptId,
            UncertaintyKind uncertainty,
            CommandObservations observations, MonotonicCut cut, CancellationToken cancellation)
        {
            if (command == null || uncertainty == UncertaintyKind.None)
                return RefusedCommandWrite(RecordFault.Invalid);
            if (_state.ReadActivation() == null) return RefusedCommandWrite(RecordFault.Unestablished);
            SettlePendingCommandWrite(cut, cancellation);
            if (_state.ReadPendingCommit() != null) return OwedCommandWrite();
            bool established;
            OutcomeCommand pending = UncertainState(command, uncertainty, observations, cut, cancellation,
                out established);
            if (pending == null)
                return established ? RefusedCommandWrite(RecordFault.PrerequisiteMissing) : OwedCommandWrite();
            //◆ The retained provider facts are recorded as supplied and never replayed: a lost reply cannot
            //◆ recompute observed time, the soft count or a terminal.
            return CommitCommand(PendingCommandKind.Uncertainty, null, command, attemptId, null, uncertainty,
                observations, pending, cut, cancellation);
        }

        public FactWriteAnswer RecordParticipant(LifecycleFact participant, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (participant == null || participant.Identity == null)
                return new FactWriteAnswer(FactWriteStatus.Refused, RecordFault.Invalid, null);
            if (_state.ReadActivation() == null)
                return new FactWriteAnswer(FactWriteStatus.Refused, RecordFault.Unestablished, null);
            SettlePendingCommandWrite(cut, cancellation);
            if (_state.ReadPendingCommit() != null)
                return new FactWriteAnswer(FactWriteStatus.Uncertain, RecordFault.Busy, null);
            return CommitFact(PendingCommandKind.Lifecycle, null, participant, null, null, participant, 0, cut,
                cancellation);
        }

        //◆ The declared line channel into this owner's own transient fault snapshot, classified by the same rule
        //◆ its internal catches use. The error is read once for its category and never retained, serialised or
        //◆ rethrown, and an absent one is Unexpected rather than a refusal, so a contained defect stays visible.
        //◇ Explicit, because the internal catches name the already-classified private operation; one public
        //◇ overload of that name would invite a caller to classify elsewhere.
        void ILineFactRecording.RememberFault(Exception error, LifecycleFaultStep? step)
        {
            RememberFault(CategoryOf(error), step);
        }

        //◆ Resubmit the occupied slot's exact payload and decision; a new storage wait cut never changes observed data.
        //◆ Internal deliberately: this unit's own facts drive the settle course directly, so a retry can be
        //◆ observed without a caller operation also proposing something new.
        internal FactWriteStatus SettlePendingCommandWrite(MonotonicCut cut, CancellationToken cancellation)
        {
            //◆ An empty slot answers Committed: nothing is outstanding. A slot another caller is already settling
            //◆ answers Uncertain, because this caller established nothing about it.
            if (_state.ReadPendingCommit() == null) return FactWriteStatus.Committed;
            if (!_state.TryBeginCommit()) return FactWriteStatus.Uncertain;
            try
            {
                PendingCommandCommit pending = _state.ReadPendingCommit();
                if (pending == null) return FactWriteStatus.Committed;
                if (IsCommandKind(pending.Kind))
                {
                    CommandWriteAnswer acknowledged = SubmitRetainedCommand(pending, cut, cancellation);
                    return acknowledged != null && acknowledged.Write != null
                        ? acknowledged.Write.Status : FactWriteStatus.Uncertain;
                }
                FactWriteAnswer written = SubmitRetainedFact(pending, cut, cancellation);
                return _state.TrySettleUnwrittenRunnerExit(pending, written)
                    ? FactWriteStatus.Committed : written.Status;
            }
            finally { _state.EndCommit(); }
        }

        //◆ Drain known attributed losses before Admit; owed observations remain original and admit no new command.
        //◆ Both courses run: the browser boundary ledger this owner reads, and the line's own retained owed facts.
        internal OwedLineFacts SettleKnownLossesBeforeAdmit(MonotonicCut cut, CancellationToken cancellation)
        {
            bool accounted = DrainBoundaryLosses(cut, cancellation);
            OwedLineFacts owed = SettleOwedLineFacts(cut, cancellation);
            //◆ An owed boundary observation is real fact debt, so it outranks a standing that reports only
            //◆ reader cleanup; an actual refusal keeps its own stronger meaning.
            if (!accounted && (owed == OwedLineFacts.None || owed == OwedLineFacts.ReaderOwed))
                return OwedLineFacts.Owed;
            return owed;
        }

        private OwedLineFacts SettleOwedLineFacts(MonotonicCut cut, CancellationToken cancellation)
        {
            try { return _lines.SettleOwed(cut, cancellation); }
            catch (Exception error)
            {
                RememberFault(CategoryOf(error), LifecycleFaultStep.LateFacts);
                return OwedLineFacts.Owed;
            }
        }

        //◆ Read this execution's browser boundary ledger after the cursor and record each observation once, with
        //◆ its own original sequence, received and source times, exact participant birth identity, session and
        //◆ closure context preserved. The command is asked for that exact loss sequence only, and a loss whose
        //◆ association is not established is recorded with Command null as explicitly unknown attribution.
        //◆ It stops at the first observation it cannot account for and never proceeds over a write already
        //◆ retained here, so no pending command payload or earlier pending boundary is ever proposed over.
        //◆ The cursor advances only for an observation actually accounted for, so an unknown, unavailable or
        //◆ partial reading, an unestablished attribution, or an uncommitted boundary fact stays owed rather
        //◆ than becoming absent.
        //◆ False only when something read is still owed; no causality is inferred from observation order.
        private bool DrainBoundaryLosses(MonotonicCut cut, CancellationToken cancellation)
        {
            ActivationSnapshot activation = _state.ReadActivation();
            if (activation == null) return true;
            //◆ A write this owner already retains must settle on its own course first; its own acknowledgement
            //◆ advances any boundary cursor it carries.
            if (_state.ReadPendingCommit() != null) return false;
            BrowserBoundaryReading reading = ReadBoundaryQuietly(activation, cut, cancellation);
            if (reading == null || reading.Status != BoundaryReadingStatus.Read) return false;
            if (reading.Losses.IsDefault) return false;
            for (int index = 0; index < reading.Losses.Length; index++)
            {
                BrowserLoss loss = reading.Losses[index];
                if (loss == null) return false;
                CommandReference attributed;
                //◆ A throw while asking the line owner is an unavailable call, not an unowned event: the fault
                //◆ is counted, nothing is appended and this loss stays owed for a later drain.
                if (!TryAttributedCommand(loss.Sequence, out attributed)) return false;
                LifecycleFact observed = ObservedLossFact(activation, loss, attributed);
                //◆ This owner's own original fact exists before anything fallible runs, so its evidence window is
                //◆ asked for while the held protection still covers the observation and before the command-log
                //◆ append below, which may block or answer unknown. An unknown attribution does not withhold the
                //◆ window: the window references this exact fact's identity, not a command.
                RecordExecutionBoundaryQuietly(observed, cut, cancellation);
                FactWriteAnswer written = CommitFact(PendingCommandKind.Lifecycle, null, observed, null, null,
                    observed, loss.Sequence, cut, cancellation);
                if (written == null || !Accepted(written.Status)) return false;
            }
            return true;
        }

        //◆ One browser loss as a durable boundary observation. It states no effect and no own closure scope of
        //◆ this owner's making: the loss's own closure context is carried as context, never as a cause.
        //◆ A null attributed command means no association was established, which is unknown, not a positive
        //◆ claim that the event had no owner; a later independently established cause is its own fact and never
        //◆ retrofits this immutable observation.
        private static LifecycleFact ObservedLossFact(ActivationSnapshot activation, BrowserLoss loss,
            CommandReference attributed)
        {
            string subject = LossSubjectOf(loss.Kind);
            ParticipantIdentity participant = loss.Participant != null
                ? new ParticipantIdentity(loss.Participant.Pid, loss.Participant.StartTime, subject) : null;
            return new LifecycleFact(
                LifecycleFactIdentity.OfBoundaryLoss(activation.Binding.ActivationId, subject, loss.Sequence,
                    loss.Participant != null ? loss.Participant.Pid : 0,
                    loss.Received != null ? loss.Received.ReceiptTick : 0L),
                LifecycleFactKind.BoundaryObservation, BoundaryOf(loss.Kind), LossObservationOf(loss.Kind),
                ObservedEffect.Unknown, TerminalDeliveryStanding.None, subject, participant, attributed,
                loss.Received, loss.SourceTime, loss.ClosureBegan, ClosureScopeOf(loss.ClosureScope),
                SessionOf(loss.ClosureTarget), SessionOf(loss.Session), 0);
        }

        private static BoundaryKind BoundaryOf(BrowserLossKind kind)
        { return kind == BrowserLossKind.PageClosed ? BoundaryKind.PageLifecycle : BoundaryKind.Chrome; }

        //◆ ControlDisconnected is Chrome plus Disconnected, MemberExited is Chrome plus ProcessExitObserved, and
        //◆ PageClosed is PageLifecycle plus StopObserved. A disconnection never proves process death, so it is
        //◆ never mapped to an exit, and the observed birth identity and context stay the producer's own facts.
        private static BoundaryObservationKind LossObservationOf(BrowserLossKind kind)
        {
            if (kind == BrowserLossKind.MemberExited) return BoundaryObservationKind.ProcessExitObserved;
            if (kind == BrowserLossKind.PageClosed) return BoundaryObservationKind.StopObserved;
            return BoundaryObservationKind.Disconnected;
        }

        private static string LossSubjectOf(BrowserLossKind kind)
        {
            if (kind == BrowserLossKind.PageClosed) return "page-lifecycle";
            if (kind == BrowserLossKind.MemberExited) return "chrome-member";
            return "chrome-control";
        }

        private static OwnClosureScope ClosureScopeOf(ClosureScope scope)
        {
            if (scope == ClosureScope.Session) return OwnClosureScope.Session;
            if (scope == ClosureScope.Execution) return OwnClosureScope.Execution;
            return OwnClosureScope.None;
        }

        private static ObservedSession SessionOf(SessionRef session)
        { return session != null ? new ObservedSession(session.SessionId, session.Occurrence) : null; }

        //◆ True only when this pass made a diagnostics row durable: the cursor advanced, the acknowledged
        //◆ coverage changed, or the unknown gap landed -- each already this owner's own acknowledgement state,
        //◆ so nothing uncommitted is counted as progress.
        private bool RecordedDiagnostics(long cursorBefore, SessionDiagnosticsCoverage coverageBefore,
            bool unknownBefore)
        {
            if (_state.ReadDiagnosticsCursor() != cursorBefore) return true;
            if (!ReferenceEquals(_state.ReadAcknowledgedCoverage(), coverageBefore)) return true;
            return _state.IsDiagnosticsUnknownDisclosed() != unknownBefore;
        }

        //◆ Carry this execution's retained browser console and page-error callbacks into their own Evidence slot,
        //◆ one acknowledged batch at a time: session-time observations with no command owner and no cause
        //◆ inferred from their order. A retained batch is resubmitted with its exact identity and bytes before
        //◆ anything new is read, and the producer's cursor is presented only from this owner's own acknowledged
        //◆ cursor, so an event read but not made durable is never released from the producer's retention.
        //◆ True only when the whole producer prefix is drained and its coverage is durable -- not merely because
        //◆ one session prefix was acknowledged while later events remain, which would seal the recording over an
        //◆ undrained producer.
        //◆ producerUnestablished means the producer's own ledger could not be read at all: that is unknown, not
        //◆ this owner's owed work, so it is reported separately and never folded into the close debt.
        //◆ finalDisclosure is the ending pass, the last chance to record anything; only there does an
        //◆ unestablished reading become a durable gap, since a live poll that failed now may still succeed next.
        private bool DrainSessionDiagnostics(ActivationSnapshot activation, MonotonicCut cut,
            CancellationToken cancellation, bool finalDisclosure, out bool producerUnestablished)
        {
            producerUnestablished = false;
            if (activation == null || activation.Binding == null) return true;
            if (!_state.TryBeginDiagnostics()) return false;
            try
            {
                //◆ The retained row settles on its own course first; only its acceptance moves the cursor, and
                //◆ nothing new is read while this owner still owes that exact write.
                PendingSessionDiagnostics retained = _state.ReadPendingDiagnostics();
                if (retained != null)
                {
                    SubmitRetainedDiagnostics(retained, cut, cancellation);
                    if (_state.ReadPendingDiagnostics() != null) return false;
                }
                //◆ Several session prefixes are carried within one pass, so A1, B2 and A3 all become durable
                //◆ before this pass can seal anything, instead of needing three separate wakes. The bound is
                //◆ this owner's own finite work per pass: anything still left is reported owed for the next one.
                for (int batches = 0; batches < DiagnosticsBatchesPerPass; batches++)
                {
                    SessionDiagnosticsReading reading = ReadSessionDiagnosticsQuietly(activation, cut,
                        cancellation);
                    //◆ An unavailable, expired, withdrawn or defaulted reading concludes nothing about the
                    //◆ producer's ledger. It is explicitly unestablished rather than an absence of events, and
                    //◆ no coverage is claimed durable from a reading this owner never obtained.
                    if (reading == null || reading.Status != SessionDiagnosticsReadingStatus.Read
                        || reading.Events.IsDefault)
                    {
                        producerUnestablished = true;
                        //◆ This owner observed first-hand that the reading was not established. On the final
                        //◆ pass that observation becomes one durable gap, so the record distinguishes it from
                        //◆ a coverage that was still current at seal. Nothing is inferred about what was lost.
                        if (finalDisclosure) return CarryUnknownCollection(activation, reading, cut, cancellation);
                        return false;
                    }
                    SessionDiagnosticsCoverage coverage = CoverageOf(reading);
                    if (reading.Events.Length == 0)
                    {
                        //◆ The FIRST coverage this owner can report is always recorded, even when it is an
                        //◆ exact zero with nothing dropped and nothing acting. That row is what distinguishes
                        //◆ a positively collected zero from a span never read and from one that failed at the
                        //◆ end; without it an execution with no console events at all leaves no row to tell
                        //◆ those apart.
                        //◆ After that, only an unchanged coverage is skipped, which is what stops this owned
                        //◆ pace appending every quarter second for a whole execution.
                        if (_state.HasAcknowledgedCoverage()
                            && coverage.Matches(_state.ReadAcknowledgedCoverage()))
                            return true;
                        return CarryCoverageOnly(activation, coverage, cut, cancellation);
                    }
                    PendingSessionDiagnostics batch = ContiguousSessionBatch(activation, reading, coverage);
                    if (batch == null) return false;
                    if (!_state.RetainPendingDiagnostics(batch)) return false;
                    SubmitRetainedDiagnostics(batch, cut, cancellation);
                    //◆ An unknown reply keeps that exact row retained; this pass stops rather than reading past
                    //◆ a write whose acceptance it cannot yet claim.
                    if (_state.ReadPendingDiagnostics() != null) return false;
                }
                //◆ The bound was reached with the producer still holding events, so the drain is genuinely
                //◆ incomplete and says so.
                return false;
            }
            finally { _state.EndDiagnostics(); }
        }

        //◆ One counter-only disclosure row: the observer's coverage with no event, and therefore no session to
        //◆ name and no receipt reading of its own. Session is null because these totals belong to the observer
        //◆ across every page of this execution, so naming any one session would attribute them falsely, and
        //◆ Observed is null because no source supplied a clock for a row that reports no observation; neither is
        //◆ replaced by a fresh clock read or a zero.
        //◆ It acknowledges no span, so the cursor does not move.
        private bool CarryCoverageOnly(ActivationSnapshot activation, SessionDiagnosticsCoverage coverage,
            MonotonicCut cut, CancellationToken cancellation)
        {
            string identity = LifecycleFactIdentity.OfSessionDiagnosticsCoverage(activation.Binding.ExecutionId,
                _state.ReadDiagnosticsCursor(), coverage.Collection, coverage.Received, coverage.Dropped,
                coverage.DroppedBytes, coverage.CountsExact, coverage.CallbacksActing);
            PendingSessionDiagnostics row = new PendingSessionDiagnostics(new UnassignedDiagnostics(identity,
                null, ImmutableArray<ResultDiagnostic>.Empty, coverage.Collection, coverage.Received,
                coverage.Dropped, coverage.DroppedBytes, coverage.CountsExact, coverage.CallbacksActing, null), 0);
            if (!_state.RetainPendingDiagnostics(row)) return false;
            SubmitRetainedDiagnostics(row, cut, cancellation);
            return _state.ReadPendingDiagnostics() == null;
        }

        //◆ One gap disclosing that this execution's diagnostics observer could not be read. It is this owner's
        //◆ own first-hand observation that the reading was not established, never a shortage derived from an
        //◆ unmet obligation, and it states no lost-event count, no command and no window because none was
        //◆ observed. The extent is explicitly unknown rather than guessed.
        //◆ Once durable it is never proposed again, so the unknown stops blocking this execution's close.
        private bool CarryUnknownCollection(ActivationSnapshot activation, SessionDiagnosticsReading reading,
            MonotonicCut cut, CancellationToken cancellation)
        {
            if (_state.IsDiagnosticsUnknownDisclosed()) return true;
            //◆ A held event row settles on its own course first; this disclosure never displaces one.
            if (_state.ReadPendingDiagnostics() != null) return false;
            long cursor = _state.ReadDiagnosticsCursor();
            string reason = reading == null
                ? "the diagnostics observer reading could not be obtained"
                : "the diagnostics observer answered " + StandingTextOf(reading.Status);
            ClockReading observedAt = ReadClockQuietly();
            GapFact gap = new GapFact(
                LifecycleFactIdentity.OfSessionDiagnosticsUnknown(activation.Binding.ExecutionId, cursor),
                DiagnosticsObserverSource, EvidenceSourceKind.BrowserDiagnostics, GapKind.Unknown, reason,
                null, null,
                new MissingExtent(null, null, "no extent was established for an unread observer"),
                DiagnosticsObligationOf(activation),
                //◆ The instant this owner actually observed the failure, or absent when no clock could be
                //◆ read: an unobtained reading never becomes a zero or a fabricated time.
                observedAt != null ? observedAt.Observed : null);
            if (!_state.RetainPendingDiagnostics(new PendingSessionDiagnostics(gap))) return false;
            SubmitRetainedDiagnostics(_state.ReadPendingDiagnostics(), cut, cancellation);
            return _state.ReadPendingDiagnostics() == null;
        }

        //◆ This activation's own frozen per-run BrowserDiagnostics obligation, or null when its policy declares
        //◆ none. The requirement is read from that frozen policy and never minted here: asserting Required or
        //◆ Optional on the producer's behalf would be this owner inventing a policy fact.
        //◇ A null obligation keeps the raw unknown observation durable but cannot raise any completeness
        //◇ standing, because the readiness fold only folds a gap whose obligation matches a declared one. That
        //◇ is a disclosed limit of a policy with no diagnostics obligation, not a reason to manufacture one.
        private static EvidenceObligation DiagnosticsObligationOf(ActivationSnapshot activation)
        {
            if (activation.Policy == null || activation.Policy.Terms == null) return null;
            ImmutableArray<EvidenceObligation> obligations = activation.Policy.Terms.Obligations;
            if (obligations.IsDefault) return null;
            for (int index = 0; index < obligations.Length; index++)
            {
                EvidenceObligation each = obligations[index];
                if (each != null && each.Source == EvidenceSourceKind.BrowserDiagnostics
                    && !each.TriggerClass.HasValue)
                    return each;
            }
            return null;
        }

        private static string StandingTextOf(SessionDiagnosticsReadingStatus status)
        {
            switch (status)
            {
                case SessionDiagnosticsReadingStatus.Unavailable: return "unavailable";
                case SessionDiagnosticsReadingStatus.Expired: return "expired";
                case SessionDiagnosticsReadingStatus.Cancelled: return "cancelled";
                default: return "a reading without its events";
            }
        }

        //◆ The observer's own coverage at this exact reading, carried verbatim. These are observer-wide running
        //◆ totals and a live acting gauge, never this batch's or this session's own counts, and two readings are
        //◆ never added together.
        private static SessionDiagnosticsCoverage CoverageOf(SessionDiagnosticsReading reading)
        {
            return new SessionDiagnosticsCoverage(reading.Collection, reading.Received, reading.Dropped,
                reading.DroppedBytes, reading.CountsExact, reading.CallbacksActing);
        }

        //◆ The maximal prefix of the reading that shares its FIRST event's exact session, in the producer's own
        //◆ first-observed order. The prefix stops at the first event of another session and this owner then
        //◆ waits for its own acknowledgement before taking that one, so a batch is never A1+A3 with B2 skipped:
        //◆ acknowledging A3 would release B2 from the producer's retention without ever having persisted it.
        //◆ One session per batch is also what the durable value can state: UnassignedDiagnostics names one
        //◆ ObservedSession for the whole batch, so a mixed batch could only be recorded by losing that identity.
        private PendingSessionDiagnostics ContiguousSessionBatch(ActivationSnapshot activation,
            SessionDiagnosticsReading reading, SessionDiagnosticsCoverage coverage)
        {
            SessionRef first = reading.Events[0].Session;
            int length = 1;
            while (length < reading.Events.Length && SameSession(first, reading.Events[length].Session)) length++;
            ResultDiagnostic[] carried = new ResultDiagnostic[length];
            for (int index = 0; index < length; index++)
            {
                SessionDiagnosticEvent each = reading.Events[index];
                //◆ The producer's own kind, text, omission count and receipt time, unchanged. A missing reading
                //◆ stays missing: no emission time is invented for it and no clock is read here on its behalf.
                carried[index] = new ResultDiagnostic(each.Kind, each.Message, each.OmittedBytes, each.Observed);
            }
            long last = reading.Events[length - 1].Sequence;
            //◆ The covered sequence range IS this batch's identity, derived by this unit's own identity
            //◆ computation, so the exact retry of a batch whose answer was unknown presents the same identity
            //◆ and bytes and the record can answer Existing. It is a retry identity, not a second catalog of
            //◆ events: no per-event identifier is minted anywhere.
            string identity = LifecycleFactIdentity.OfSessionDiagnosticsRange(activation.Binding.ExecutionId,
                reading.Events[0].Sequence, last);
            //◆ The batch's observed time is the first carried event's own receipt reading, never a fresh clock
            //◆ read standing in for one: when the producer obtained no reading it stays absent.
            //◆ Collection is the producer's own standing for this reading, carried unchanged, so an Interrupted
            //◆ or NotCollected span is never recorded as a clean one, and the five coverage values travel with
            //◆ it so a budget-refused console entry, an inexact total or a still-acting callback is disclosed
            //◆ rather than lost. Those five are the observer's own execution-wide figures at this reading: they
            //◆ are recorded beside this session's events, never as counts belonging to this session, and a
            //◆ reader must not add them across rows.
            return new PendingSessionDiagnostics(new UnassignedDiagnostics(identity,
                SessionOf(first), ImmutableArray.Create(carried), coverage.Collection, coverage.Received,
                coverage.Dropped, coverage.DroppedBytes, coverage.CountsExact, coverage.CallbacksActing,
                reading.Events[0].Observed), last);
        }

        private static bool SameSession(SessionRef held, SessionRef asked)
        {
            if (held == null || asked == null) return held == null && asked == null;
            return held.Occurrence == asked.Occurrence
                && string.Equals(held.SessionId, asked.SessionId)
                && string.Equals(held.ExecutionId, asked.ExecutionId);
        }

        //◆ One append of this exact retained batch. A throw is this owner's own counted fault and leaves the
        //◆ batch retained: an escaped native failure must not look like a durable write or clear the slot.
        private void SubmitRetainedDiagnostics(PendingSessionDiagnostics pending, MonotonicCut cut,
            CancellationToken cancellation)
        {
            FactWriteAnswer written;
            try
            {
                written = pending.Gap != null
                    ? _captureFacts.RecordGap(pending.Gap, cut, cancellation)
                    : _captureFacts.RecordSessionDiagnostics(pending.Payload, cut, cancellation);
            }
            catch (Exception error)
            {
                RememberFault(CategoryOf(error), LifecycleFaultStep.LateFacts);
                return;
            }
            //◆ The coverage this exact row states becomes the acknowledged coverage only if the row itself was
            //◆ accepted; a failed or unknown write advances neither the cursor nor that memo, so the next pass
            //◆ still owes the same disclosure.
            _state.ConfirmPendingDiagnostics(pending, written, CarriedCoverageOf(pending));
        }

        //◆ The coverage a retained row already states, read back from the exact payload rather than from a
        //◆ fresh reading: what becomes durable is this row's own disclosure, not whatever the producer reports
        //◆ by the time the acknowledgement arrives.
        private static SessionDiagnosticsCoverage CarriedCoverageOf(PendingSessionDiagnostics pending)
        {
            UnassignedDiagnostics payload = pending.Payload;
            //◆ A gap row states no coverage, so it leaves the acknowledged coverage exactly as it was.
            if (payload == null) return null;
            return new SessionDiagnosticsCoverage(payload.Collection, payload.Received, payload.Dropped,
                payload.DroppedBytes, payload.CountsExact, payload.CallbacksActing);
        }

        private SessionDiagnosticsReading ReadSessionDiagnosticsQuietly(ActivationSnapshot activation,
            MonotonicCut cut, CancellationToken cancellation)
        {
            try
            {
                return _sessions.ReadSessionDiagnostics(new ReadSessionDiagnosticsRequest(activation.Binding,
                    _state.ReadDiagnosticsCursor(), cut), cancellation);
            }
            catch (Exception error)
            {
                RememberFault(CategoryOf(error), LifecycleFaultStep.LateFacts);
                return null;
            }
        }

        //◆ Rare-loss probe of one complete selected prefix: match execution, AdmissionId and sequence, never latest.
        //◆ Unread/partial is unavailable, not absent; no per-line history scan or persistent history cache follows.
        internal NamedCommandProbe ReadNamedCommand(CommandReference command, MonotonicCut cut,
            CancellationToken cancellation)
        {
            ActivationSnapshot activation = _state.ReadActivation();
            if (command == null || activation == null)
                return new NamedCommandProbe(RecordReadStatus.Unavailable, null);
            OutcomeCommand selected;
            TerminalSnapshot latched;
            RecordReadStatus read = ScanAcceptedCommands(activation, command, cut, cancellation, out selected,
                out latched);
            if (read != RecordReadStatus.Read) return new NamedCommandProbe(read, null);
            return new NamedCommandProbe(selected != null ? RecordReadStatus.Read : RecordReadStatus.Absent,
                selected);
        }

        //◆ One bounded forward pass over the authenticated Commands prefix. A prefix, page or reader that cannot
        //◆ be read whole leaves both answers unavailable, never absent and never a partially folded result.
        private RecordReadStatus ScanAcceptedCommands(ActivationSnapshot activation, CommandReference command,
            MonotonicCut cut, CancellationToken cancellation, out OutcomeCommand selected,
            out TerminalSnapshot latched)
        {
            selected = null;
            latched = null;
            //◆ No reader is opened while this owner still holds one whose close was not established Retired, so a
            //◆ read never stacks over outstanding native custody; the holder re-drives that close itself.
            if (!_state.TryClaimReader()) return RecordReadStatus.Unavailable;
            ActivationRead header = _read.ReadActivation(_root, activation.Binding, cut, cancellation);
            if (header == null || header.Status != RecordReadStatus.Read || header.Commands == null)
            {
                //◆ No reader was acquired, so this claim is released without touching any retained reader.
                _state.ReleaseUnusedReaderClaim();
                return header == null ? RecordReadStatus.Unavailable : header.Status;
            }
            ICommandFactReader reader;
            RecordReadStatus opened = _read.OpenCommands(_root, header.Commands, out reader, cut, cancellation);
            //◆ Custody follows the reader, not the status: any non-null reader the port handed back is retained
            //◆ before any further fallible work and its close is driven, whatever status came with it. A failed
            //◆ acquisition that still handed back a reader therefore never frees the slot by itself.
            if (reader != null) _state.RetainOutstandingReader(reader);
            if (opened != RecordReadStatus.Read)
            {
                if (reader == null) _state.ReleaseUnusedReaderClaim();
                else CloseOutstandingReader(cut, cancellation);
                return opened;
            }
            //◆ A Read status that handed back no reader established nothing: that is unavailable, never a
            //◆ complete read and never an absent command.
            if (reader == null)
            {
                _state.ReleaseUnusedReaderClaim();
                return RecordReadStatus.Unavailable;
            }
            try
            {
                OutcomeCommand found = null;
                TerminalSnapshot terminal = null;
                bool complete = false;
                while (!complete)
                {
                    CommandPage page = reader.ReadNext(ProbePageFacts, ProbePageBytes, cut, cancellation);
                    if (page == null) return RecordReadStatus.Unavailable;
                    if (page.Status != RecordReadStatus.Read && page.Status != RecordReadStatus.End)
                        return page.Status;
                    if (!page.Facts.IsDefault)
                        for (int index = 0; index < page.Facts.Length; index++)
                        {
                            RecordedCommand row = page.Facts[index];
                            //◆ The latched terminal is immutable once accepted, so every later row repeats it and
                            //◆ the last one read is that same accepted terminal.
                            if (row.Terminal != null) terminal = row.Terminal;
                            CommandFact fact = row.Command;
                            if (command != null && fact != null && fact.Admission != null
                                && SameCommand(fact.Admission.Reference, command))
                                found = _outcomes.ProjectAccepted(fact);
                        }
                    complete = page.Status == RecordReadStatus.End;
                }
                selected = found;
                latched = terminal;
                return RecordReadStatus.Read;
            }
            finally { CloseOutstandingReader(cut, cancellation); }
        }

        //◆ Close the retained reader and keep it only until its own close establishes Retired. Any other status,
        //◆ and a throwing close, leaves this owner holding that exact reader, which keeps foreground release owed
        //◆ and is re-driven by the owner's next ending pass.
        private bool CloseOutstandingReader(MonotonicCut cut, CancellationToken cancellation)
        {
            ICommandFactReader reader = _state.ReadOutstandingReader();
            if (reader == null) return true;
            ReaderCloseAnswer closed;
            try { closed = reader.Close(cut, cancellation); }
            catch (Exception error)
            {
                RememberFault(CategoryOf(error), null);
                return false;
            }
            if (closed == null || closed.Status != ReaderCloseStatus.Retired) return false;
            _state.ReleaseRetiredReader();
            return true;
        }

        //◆ A newer accepted terminal returns Stop without changing cached semantic payload, count or line observations.
        internal LineAnswer PresentCurrentTerminal(LineAnswer semanticAnswer)
        {
            if (semanticAnswer == null) return null;
            TerminalSnapshot terminal = _state.ReadAcceptedTerminal();
            if (terminal == null) return semanticAnswer;
            return new LineAnswer(semanticAnswer.Status, semanticAnswer.Message, ContinuationKind.Stop, terminal,
                TerminalPersistence.Durable);
        }

        //◆ The same instance retrying its own activation. An already acknowledged activation is Existing. A
        //◆ pending one is settled by resubmitting that exact retained proposal; if the record then reports the
        //◆ same committed activation, this confirms it. Nothing here re-resolves policy, samples a new origin,
        //◆ starts a second timer or capture, extends the duration or proposes a fresh activation.
        private RunActivationStatus ConfirmRetainedActivation(ActivationSnapshot retained, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (_state.IsActivationAcknowledged()) return RunActivationStatus.Existing;
            //◆ A proposal whose admission already closed is refused, not confirmed: the only way an
            //◆  unacknowledged one closes is a definite startup failure, and acknowledging it afterwards would
            //◆  admit the very execution that failure refused. The standing says so without a new flag -- the
            //◆  closure instant is latched and the phase has left admitting -- and nothing is re-proposed,
            //◆  re-armed or extended here, so the answer stays the same definite one the failure gave.
            //◇ An append whose own outcome is unknown is different and still confirmable: it closed no
            //◇ admission, so the branches below settle or reopen it exactly as before.
            if (_state.ReadPhase() != LifecyclePhase.Admitting) return RunActivationStatus.Unavailable;
            PendingCommandCommit pending = _state.ReadPendingCommit();
            bool accepted;
            if (pending != null && pending.Kind == PendingCommandKind.Activation)
                accepted = Accepted(SettlePendingCommandWrite(cut, cancellation));
            else if (pending != null)
                //◆ Another exact write occupies the slot: it settles on its own course, and this activation is
                //◆ never proposed over it.
                accepted = false;
            else
            {
                //◆ Nothing is outstanding because the first attempt never reached the commit slot. Resubmit that
                //◆ same retained snapshot, which is the original proposal, not a fresh one.
                FactWriteAnswer written = CommitFact(PendingCommandKind.Activation, retained, null, null, null,
                    null, 0, cut, cancellation);
                accepted = written != null && Accepted(written.Status);
            }
            if (accepted)
            {
                AcknowledgeAndBeginProgress(retained, cut, cancellation);
                return RunActivationStatus.Existing;
            }
            RecordOpenAnswer reopened = _record.Open(retained.Binding, RecordOpenPurpose.Live, cut, cancellation);
            //◆ Only that same committed activation confirms the retained original; any other durable header is
            //◆ another owner's historical work and confirms nothing.
            if (reopened != null && reopened.Status == RecordOpenStatus.Opened && reopened.Activation != null
                && SameActivationIdentity(retained, reopened.Activation))
            {
                AcknowledgeAndBeginProgress(retained, cut, cancellation);
                return RunActivationStatus.Existing;
            }
            return RunActivationStatus.Uncertain;
        }

        //◆ The one point where this execution becomes live: its activation is durable, so from here it owns
        //◆ autonomous passes and asks for the first immediately.
        //◆ The pace starts at activation rather than at ending because the browser retains console and
        //◆ page-error callbacks against a bounded byte budget it may renew only once this owner has
        //◆ acknowledged them. An execution that drained nothing until exit would leave that budget charged for
        //◆ its whole duration, and the producer would then drop the overflow as a disclosed omission: the
        //◆ evidence would be gone, not merely late. Every acknowledgement path comes through here, including a
        //◆ later retry that confirms a retained proposal, so a late-acknowledged activation is live too.
        //◇ The request is nonblocking and the pass it enables runs on the owned activity, never on a caller's
        //◇ thread, so no command reply waits on an optional evidence write.
        private void AcknowledgeAndBeginProgress(ActivationSnapshot activation, MonotonicCut cut,
            CancellationToken cancellation)
        {
            _state.AcknowledgeActivation();
            MonotonicCut? executionCut = LiveExecutionCut();
            if (executionCut.HasValue && _state.ReadPhase() == LifecyclePhase.Admitting)
                StartCaptureQuietly(activation, executionCut.Value, cut, cancellation);
            RequestProgressQuietly();
        }

        //◆ A different invocation or a changed canonical activation meaning is a conflict, never an Existing.
        private bool SameProposedMeaning(ActivationSnapshot retained, RunActivationRequest request)
        {
            if (!string.Equals(retained.InvocationId, request.InvocationId)) return false;
            return string.Equals(retained.MeaningDigest, MeaningDigestOf(request, ProposedSettings(request)));
        }

        private static bool SameActivationIdentity(ActivationSnapshot retained, ActivationSnapshot durable)
        {
            return SameBinding(retained.Binding, durable.Binding)
                && string.Equals(retained.InvocationId, durable.InvocationId)
                && string.Equals(retained.MeaningDigest, durable.MeaningDigest);
        }

        private static LifecycleSettings ProposedSettings(RunActivationRequest request)
        {
            return new LifecycleSettings(
                request.DurationOverridden ? request.Duration : DefaultExecutionDuration,
                request.DurationOverridden,
                request.SoftMaximumOverridden ? request.SoftMaximum : DefaultSoftFailureMaximum,
                request.SoftMaximumOverridden);
        }

        private ActivationSnapshot ProposedActivation(RunActivationRequest request, ExecutionBinding binding,
            ClockReading reading, CancellationToken cancellation)
        {
            LifecycleSettings settings = ProposedSettings(request);
            //◆ The persisted coordinate is this established reading's own ReceiptTick, in persisted 100 ns units
            //◆ of its actual ClockDomain, with the original Duration. The raw TimeProvider timestamp of the same
            //◆ reading stays process-local in this owner's live cut and is never written here.
            DeadlineCoordinates deadline = new DeadlineCoordinates(reading.Observed.ReceiptTick,
                reading.Observed.ClockDomain, settings.ExecutionDuration);
            FrozenPolicyResolution policy = ResolvePolicyQuietly(request.Cut, cancellation);
            OwnedMembers members = ReadMembersQuietly(ScopeOf(binding));
            ParticipantIdentity host = members != null ? HostIdentity(members.Self) : null;
            return new ActivationSnapshot(binding, request.InvocationId, request.ExternalReferences, settings,
                policy, deadline, host, RunnerIdentity(request.Runner), reading.Observed, 0,
                MeaningDigestOf(request, settings));
        }

        //◆ One pure proposal per accepted append, taken inside the one commit slot so the summary it folds and the
        //◆ payload it decides are the same accepted facts; a losing caller answers owed and keeps its own fact.
        private CommandWriteAnswer CommitCommand(PendingCommandKind kind, CommandAdmission admission,
            CommandReference command, string attemptId, ObjectiveResult result, UncertaintyKind uncertainty,
            CommandObservations observations, OutcomeCommand pendingCommand, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (!_state.TryBeginCommit()) return OwedCommandWrite();
            try
            {
                //◆ An occupied slot is checked before the rule is asked: no new proposal is made for a write
                //◆ that cannot be retained, so the retained payload, observations and frozen decision survive.
                if (_state.ReadPendingCommit() != null) return OwedCommandWrite();
                OutcomeFacts facts = FactsFor(pendingCommand, null, cut, cancellation);
                if (facts == null) return OwedCommandWrite();
                ExecutionDecision decision = _outcomes.Propose(facts, pendingCommand, null);
                if (decision == null) return RefusedCommandWrite(RecordFault.Unestablished);
                PendingCommandCommit pending = new PendingCommandCommit(kind, null, admission, command, attemptId,
                    result, uncertainty, observations, null, null, null, decision, 0);
                if (!_state.RetainPendingCommit(pending)) return OwedCommandWrite();
                return SubmitRetainedCommand(pending, cut, cancellation);
            }
            finally { _state.EndCommit(); }
        }

        //◆ Every retained write occupies the slot with one exact payload plus one decision, so each append asks
        //◆ the rule once; only an outcome-bearing pending cause can make that decision elect a terminal.
        private bool DrainRunnerLoss(MonotonicCut cut, CancellationToken cancellation)
        {
            while (_state.ReadOwedRunnerLoss() is LifecycleFact loss)
            {
                bool corroborating = loss.Kind == LifecycleFactKind.Participant;
                if (!corroborating) RecordExecutionBoundaryQuietly(loss, cut, cancellation);
                FactWriteAnswer written = CommitFact(PendingCommandKind.Lifecycle, null, loss, null, null,
                    corroborating ? null : loss, 0, cut, cancellation, true);
                if (written == null) return _state.ReadOwedRunnerLoss() == null;
                if (!Accepted(written.Status)) return false;
            }
            return true;
        }

        private FactWriteAnswer CommitFact(PendingCommandKind kind, ActivationSnapshot activation,
            LifecycleFact lifecycle, RecordingClosure recordingClosed, HandoffFact handoff,
            LifecycleFact pendingLifecycle, long boundarySequence,
            MonotonicCut cut, CancellationToken cancellation, bool runnerLoss = false)
        {
            if (!_state.TryBeginCommit())
                return new FactWriteAnswer(FactWriteStatus.Uncertain, RecordFault.Busy, null);
            try
            {
                //◆ An occupied slot is checked before the rule is asked, so a later write never proposes over a
                //◆ retained payload and never replaces its original observations or frozen decision.
                if (_state.ReadPendingCommit() != null)
                    return new FactWriteAnswer(FactWriteStatus.Uncertain, RecordFault.Busy, null);
                if (runnerLoss && !ReferenceEquals(_state.ReadOwedRunnerLoss(), lifecycle)) return null;
                //◆ A pending cause whose own exact attributed probe cannot be established stays owed: no decision
                //◆ is asked for, so no terminal can be elected from an unestablished answer.
                ExecutionDecision decision = null;
                if (!runnerLoss || lifecycle.Kind != LifecycleFactKind.Participant)
                {
                    OutcomeFacts facts = FactsFor(null, pendingLifecycle, cut, cancellation);
                    if (facts == null)
                        return new FactWriteAnswer(FactWriteStatus.Uncertain, RecordFault.Unestablished, null);
                    decision = _outcomes.Propose(facts, null, pendingLifecycle);
                    if (decision == null)
                        return new FactWriteAnswer(FactWriteStatus.Refused, RecordFault.Unestablished, null);
                }
                PendingCommandCommit pending = new PendingCommandCommit(kind, activation, null, null, null, null,
                    UncertaintyKind.None, null, lifecycle, recordingClosed, handoff, decision,
                    boundarySequence);
                if (!_state.RetainPendingCommit(pending))
                    return new FactWriteAnswer(FactWriteStatus.Uncertain, RecordFault.Busy, null);
                FactWriteAnswer written = SubmitRetainedFact(pending, cut, cancellation);
                return _state.TrySettleUnwrittenRunnerExit(pending, written) ? null : written;
            }
            finally { _state.EndCommit(); }
        }

        private CommandWriteAnswer SubmitRetainedCommand(PendingCommandCommit pending, MonotonicCut cut,
            CancellationToken cancellation)
        {
            CommandWriteAnswer acknowledged;
            try { acknowledged = SubmitCommand(pending, cut, cancellation); }
            catch (Exception error)
            {
                RememberFault(CategoryOf(error), null);
                return OwedCommandWrite();
            }
            if (acknowledged == null) return OwedCommandWrite();
            //◆ Projecting an accepted command fact into its accepted state is a pure policy question, so it is
            //◆ asked here and handed to the standing as an immutable value; the standing latches it and owns no
            //◆ projector of its own.
            if (_state.ConfirmPendingCommit(pending, acknowledged,
                _outcomes.ProjectAccepted(acknowledged.Command)))
                _state.RememberSucceededSessionEnd(_state.ReadLastAcceptedCommand());
            return acknowledged;
        }

        private FactWriteAnswer SubmitRetainedFact(PendingCommandCommit pending, MonotonicCut cut,
            CancellationToken cancellation)
        {
            FactWriteAnswer written;
            try { written = SubmitFact(pending, cut, cancellation); }
            catch (Exception error)
            {
                RememberFault(CategoryOf(error), FactStepOf(pending.Kind));
                return new FactWriteAnswer(FactWriteStatus.Uncertain, RecordFault.IoFailure, null);
            }
            if (written == null) return new FactWriteAnswer(FactWriteStatus.Uncertain, RecordFault.IoFailure, null);
            _state.ConfirmPendingCommit(pending, written);
            return written;
        }

        private CommandWriteAnswer SubmitCommand(PendingCommandCommit pending, MonotonicCut cut,
            CancellationToken cancellation)
        {
            ExecutionDecision decision = pending.Decision;
            int softFailureCount = decision.NextCommands != null ? decision.NextCommands.SoftFailureCount : 0;
            if (pending.Kind == PendingCommandKind.Admission)
                return _commands.Admit(pending.Admission, cut, cancellation);
            if (pending.Kind == PendingCommandKind.Result)
                return _commands.RecordResult(pending.Command, pending.AttemptId, pending.Result,
                    decision.Continuation, softFailureCount, decision.Terminal, cut, cancellation);
            return _commands.RecordUncertainty(pending.Command, pending.AttemptId, pending.Uncertainty,
                pending.Observations, decision.Continuation, softFailureCount, decision.Terminal, cut,
                cancellation);
        }

        private FactWriteAnswer SubmitFact(PendingCommandCommit pending, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (pending.Kind == PendingCommandKind.Activation)
                return _commands.Activate(pending.Activation, cut, cancellation);
            if (pending.Kind == PendingCommandKind.RecordingClosed)
                return _commands.CloseRecording(pending.RecordingClosed, cut, cancellation);
            if (pending.Kind == PendingCommandKind.Handoff)
                return _commands.BindHandoff(pending.Handoff, cut, cancellation);
            return _commands.RecordLifecycle(pending.Lifecycle, pending.Decision?.Terminal, cut, cancellation);
        }

        //◆ The accepted summary, this exact command's own previous accepted state and the frozen soft maximum are
        //◆ the rule's inputs. PriorCommand is null for a command's first accepted state, so a preceding different
        //◆ authored command is never offered as one.
        //◆ The ending probe follows the actual question. A pending cause that positively names a command selects
        //◆ that EXACT command through the named probe and its own session-end context; otherwise the exact final
        //◆ admitted command and its own succeeded end are selected. An older attributed command never globally
        //◆ replaces the final admitted probe, and no newest-or-older substitute is ever offered.
        //◆ Null when the pending cause's own exact probe cannot be established: the caller must then stay owed
        //◆ rather than let a null-as-absent answer become a false success.
        private OutcomeFacts FactsFor(OutcomeCommand pendingCommand, LifecycleFact pendingLifecycle,
            MonotonicCut cut, CancellationToken cancellation)
        {
            ActivationSnapshot activation = _state.ReadActivation();
            OutcomeCommand lastAccepted = _state.ReadLastAcceptedCommand();
            OutcomeCommand prior;
            OutcomeCommand sessionEnd = null;
            if (pendingCommand != null)
            {
                prior = lastAccepted != null && SameCommand(lastAccepted.Command, pendingCommand.Command)
                    ? lastAccepted : null;
            }
            else if (pendingLifecycle != null && pendingLifecycle.Command != null)
            {
                prior = AttributedCauseCommand(pendingLifecycle.Command, cut, cancellation);
                if (prior == null) return null;
                sessionEnd = _state.FindSucceededSessionEnd(prior.Session);
            }
            else
            {
                prior = SelectedFinalCommand(lastAccepted, cut, cancellation);
                sessionEnd = prior != null ? _state.FindSucceededSessionEnd(prior.Session) : null;
            }
            return new OutcomeFacts(_state.ReadCommandSummary(), prior, sessionEnd,
                _state.ReadAcceptedTerminal(),
                lastAccepted != null ? lastAccepted.Command.Sequence : 0L,
                activation != null && activation.Settings != null
                    ? activation.Settings.SoftFailureMaximum : DefaultSoftFailureMaximum);
        }

        //◆ The exact command a cause positively attributes, read through the named probe. A resolved durable
        //◆ state of that same command answers first; otherwise an established Read of that exact command counts.
        //◆ When the durable probe cannot be established, an already accepted local state for the SAME command
        //◆ still answers, because that is honest known data; only when neither exists does this stay null, and
        //◆ the caller then keeps the cause owed.
        private OutcomeCommand AttributedCauseCommand(CommandReference attributed, MonotonicCut cut,
            CancellationToken cancellation)
        {
            OutcomeCommand lastAccepted = _state.ReadLastAcceptedCommand();
            if (lastAccepted != null && SameCommand(lastAccepted.Command, attributed)
                && lastAccepted.Stage != CommandStage.Uncertain)
                return lastAccepted;
            NamedCommandProbe probe = ProbeNamedCommandQuietly(attributed, cut, cancellation);
            if (probe != null && probe.Status == RecordReadStatus.Read && probe.Command != null)
                return probe.Command;
            return lastAccepted != null && SameCommand(lastAccepted.Command, attributed) ? lastAccepted : null;
        }

        //◆ One live course admits commands in increasing sequence, so the last accepted command names the admitted
        //◆ frontier, and only an unresolved local state is worth one rare exact probe of the durable prefix.
        private OutcomeCommand SelectedFinalCommand(OutcomeCommand lastAccepted, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (lastAccepted == null || lastAccepted.Stage != CommandStage.Uncertain) return lastAccepted;
            NamedCommandProbe probe = ProbeNamedCommandQuietly(lastAccepted.Command, cut, cancellation);
            //◆ Unread or partial is unavailable, not absent: the locally accepted uncertain state then stays the
            //◆ selected probe, and no healthier state is assumed for it.
            return probe != null && probe.Status == RecordReadStatus.Read && probe.Command != null
                ? probe.Command : lastAccepted;
        }

        //◆ Request every source stop first, then latch the closure and its cause. The latches are first-wins, so a
        //◆ delayed or undelivered deadline wake can neither restamp the closure nor replace an elected cause.
        private void CloseAdmissionAndStopSources(ActivationSnapshot activation, MonotonicCut cut,
            CancellationToken cancellation)
        {
            ClockReading reading = ReadClockQuietly();
            ObservationTime observed = reading != null ? reading.Observed : null;
            _state.CloseAdmission(observed);
            //◆ The source cutoff is the latched first closure, not this caller's own reading: a later End or a
            //◆ delayed wake must not move the instant capture was told to stop collecting from.
            ObservationTime cutoff = _state.ReadAdmissionClosure();
            MonotonicCut? retainedCut = LiveExecutionCut();
            bool lapsed = reading != null && retainedCut.HasValue
                && retainedCut.Value.Lapsed(ElapsedTo(retainedCut.Value, reading));
            BrowserInterveneAnswer intervened = InterveneQuietly(activation, cut, cancellation);
            StopCaptureSourcesQuietly(cutoff);
            RequestDeadlineStopQuietly();
            if (cutoff != null)
                _state.RetainEndingCause(EndingCause(activation, lapsed, cutoff));
            if (lapsed) AnswerRunnerTimeout(activation, intervened, cutoff);
        }

        //◆ A timer callback is a wake, not the authority for the execution deadline: the deadline owner calls this
        //◆ only after reading elapsed time against the one original cut, and End decides the same way without it.
        //◆ This course has no caller pass of its own, so it is the one place that asks the ending activity to
        //◆ make future progress; a caller's own End or AwaitRelease asks only after running its own pass.
        private void LapseDeadline()
        {
            ActivationSnapshot activation = _state.ReadActivation();
            MonotonicCut? retainedCut = LiveExecutionCut();
            if (activation == null || !retainedCut.HasValue) return;
            CloseAdmissionAndStopSources(activation, retainedCut.Value, CancellationToken.None);
            RequestProgressQuietly();
        }

        //◆ The runner's one timeout response carries the terminal durability actually known now; it never waits
        //◆ for blocked dispatch or record I/O, and an unconfirmed terminal is reported as unconfirmed.
        private void AnswerRunnerTimeout(ActivationSnapshot activation, BrowserInterveneAnswer intervened,
            ObservationTime observed)
        {
            IScriptStop stop = _stop;
            if (stop == null || observed == null) return;
            TerminalSnapshot terminal = _state.ReadAcceptedTerminal();
            TimeoutNotice notice = new TimeoutNotice(observed, StopStandingOf(intervened),
                terminal != null ? TerminalPersistence.Durable : TerminalPersistence.Unconfirmed, terminal);
            try
            {
                ScriptStopAnswer answered = stop.AnswerTimeout(new ScriptStopRequest(activation.Binding,
                    activation.InvocationId, notice));
                _state.RetainDeliveryStanding(answered == ScriptStopAnswer.ChannelGone
                    ? TerminalDeliveryStanding.Undeliverable : TerminalDeliveryStanding.Delivered);
            }
            catch (Exception error) { RememberFault(CategoryOf(error), LifecycleFaultStep.Delivery); }
        }

        //◆ Settle the retained write and owed line facts before normal terminal election. Then record
        //◆ late boundary observations, join capture, browser and owned processes, seal the recording, bind the
        //◆ finite handoff, kick the owed durable work and close the record last. Release needs every foreground
        //◆ join actually observed; it never waits for background encoding, finalization or publication.
        private ImmutableArray<ReleaseBlocker> DriveEndingPass(ActivationSnapshot activation, MonotonicCut cut,
            CancellationToken cancellation)
        {
            int faultsBefore = _state.ReadFaultGeneration();
            bool writersOwed = false;
            bool terminalOwed = false;
            bool lineFactsOwed = false;
            bool lineFactRefused = false;

            //◆ A reader this owner still holds is re-driven first: its close is retried on every pass, and while
            //◆ it is unestablished the record course cannot be closed and release stays owed.
            bool readerOwed = !CloseOutstandingReader(cut, cancellation);

            SettlePendingCommandWrite(cut, cancellation);
            if (_state.ReadPendingCommit() != null) writersOwed = true;

            OwedLineFacts owed = SettleOwedLineFacts(cut, cancellation);
            lineFactsOwed = owed == OwedLineFacts.Owed;
            lineFactRefused = owed == OwedLineFacts.Refused || owed == OwedLineFacts.RefusedParticipantOnly;
            //◆ Reader-only debt is the line owner's own record-reader cleanup, not an unsettled fact: it is
            //◆ reported as the record close this owner may not claim, and release waits for that actual cleanup.
            if (owed == OwedLineFacts.ReaderOwed) readerOwed = true;

            if (_state.ReadPendingCommit() != null) writersOwed = true;

            if (_state.ReadAcceptedTerminal() == null)
            {
                LifecycleFact cause = EnsureEndingCause(activation);
                if (cause != null && !writersOwed
                    && (cause.Kind != LifecycleFactKind.NormalEnd || !lineFactsOwed))
                {
                    //◆ The retained original cause asks for its evidence window here: after the nonblocking
                    //◆ source stop its own closure already requested, before this append that may block or
                    //◆ answer unknown, and before the capture retirement further down this same pass.
                    //◆ This is the only place that asks, and the same memoised cause is reused rather than
                    //◆ invented again, but asking is not thereby limited to once. An Unestablished election
                    //◆ (no durable write ever retained) leaves terminalOwed and this slot both open, so a later
                    //◆ pass asks again; if that later pass has by then retired capture, the answer is a harmless
                    //◆ truthful Refused, never late footage. An append that instead reaches the record and comes
                    //◆ back unknown retains its pending write, which is what sets writersOwed and so is what
                    //◆ actually withholds the next ask until that retained write settles; it is never re-proposed.
                    RecordExecutionBoundaryQuietly(cause, cut, cancellation);
                    FactWriteAnswer elected = CommitFact(PendingCommandKind.Lifecycle, null, cause, null, null,
                        cause, 0, cut, cancellation);
                    //◆ The terminal this execution reports is the record's own latched fact, read back from the
                    //◆ accepted row, never this protocol's proposal treated as if it had won the latch.
                    if (elected != null && Accepted(elected.Status))
                        _state.RetainAcceptedTerminal(ReadLatchedTerminalQuietly(activation, cut, cancellation));
                    if (_state.ReadPendingCommit() != null) writersOwed = true;
                }
                terminalOwed = _state.ReadAcceptedTerminal() == null;
            }

            //◆ The two late-fact courses are reported separately, so an owed browser boundary observation is not
            //◆ dressed up as an owed line fact.
            //◆ The drain is attempted only while this owner's own retained write permits progress. A deferred
            //◆ drain concludes nothing about the browser's ledger, so it is never reported as that owner's debt:
            //◆ WritersOwed already blocks release, and the next pass drains the actual ledger once the write is
            //◆ acknowledged, before anything is sealed or released.
            if (!writersOwed && !DrainRunnerLoss(cut, cancellation)) writersOwed = true;
            bool boundaryOwed = false;
            if (!writersOwed) boundaryOwed = !DrainBoundaryLosses(cut, cancellation);
            TerminalSnapshot terminal = _state.ReadAcceptedTerminal();
            ObservationTime cutoff = _state.ReadAdmissionClosure();
            CaptureAnswer captured = RetireCaptureQuietly(terminal, cutoff, cut, cancellation);
            bool captureOwed = captured == null || captured.Standing != CaptureStanding.Retired;
            BrowserRetireAnswer browser = RetireBrowserQuietly(activation, cut, cancellation);
            //◆ An owed browser-side observation this owner actually attempted to record keeps the browser course
            //◆ owed, and an unestablished or non-Retired retirement always does, whatever else is owed here: an
            //◆ unsettled write of this owner's own never substitutes for, nor conceals, that retirement debt.
            bool browserOwed = boundaryOwed
                || browser == null || browser.Status != BrowserRetireStatus.Retired;
            RetireOwnedResult processes = RetireProcessesQuietly(activation, cut, cancellation);
            bool cleanupNotObserved = processes == null || processes.Status != RetireOwnedStatus.Retired;

            //◆ Drain once more now that browser retirement has actually been observed. Retirement clears the
            //◆ producer's retention of nothing, so the callbacks that arrived during cleanup are still readable
            //◆ here, and this is the last pass that can carry them before the recording closure is proposed
            //◆ below. It is deliberately a second drain in the same pass rather than a different route: the
            //◆ same slot, cursor, batching and acknowledgement rule apply, and a reading that still reports
            //◆ acting callbacks or an interrupted collection is carried as that disclosure, never as a
            //◆ complete tail. The live pulls above are what keep this final one small.
            bool producerUnestablished;
            //◆ This is the last pass that can record anything, so an unestablished reading is disclosed here as
            //◆ one durable gap rather than vanishing.
            bool diagnosticsDrained = DrainSessionDiagnostics(activation, OwnDiagnosticsCut(), cancellation,
                true, out producerUnestablished);
            //◆ What blocks the close is this owner's own undrained or unacknowledged evidence work: a retained
            //◆ row or gap it must still land, events the producer is still holding, or a coverage disclosure
            //◆ not yet durable. Sealing over any of those would close the recording across console activity or
            //◆ an unknown this execution observed and never persisted.
            //◆ An unestablished reading whose gap IS durable no longer blocks: the unknown is recorded, so
            //◆ waiting further would hold the execution open for optional evidence that may never arrive.
            bool diagnosticsOwed = _state.ReadPendingDiagnostics() != null
                || (!diagnosticsDrained && !producerUnestablished);

            bool recordCloseOwed = true;
            bool handoffOwed = true;
            //◆ Electing the terminal reads the record, so the reader standing is re-read here: this owner never
            //◆ claims the record course closed while it still holds a reader over that same course.
            if (_state.ReadOutstandingReader() != null) readerOwed = true;
            //◆ The sealing facts are proposed once every foreground join is actually observed, so each is
            //◆ appended with its final truthful payload: a handoff first written with owed cleanup and then
            //◆ rewritten with observed cleanup would be a changed payload under one identity, which conflicts.
            bool readyToSeal = terminal != null && !writersOwed && !readerOwed && !captureOwed && !browserOwed
                && !cleanupNotObserved && !diagnosticsOwed && !lineFactsOwed;
            if (readyToSeal && !_state.TryCloseRunnerLossAdmission()) writersOwed = true;
            if (readyToSeal && !writersOwed)
            {
                FactWriteAnswer closedRecording = CommitFact(PendingCommandKind.RecordingClosed, null, null,
                    SealedRecording(activation, terminal, cutoff), null, null, 0, cut, cancellation);
                bool recordingSealed = closedRecording != null && Accepted(closedRecording.Status);
                if (_state.ReadPendingCommit() != null) writersOwed = true;
                if (recordingSealed && !writersOwed)
                {
                    FactWriteAnswer bound = CommitFact(PendingCommandKind.Handoff, null, null, null,
                        BoundHandoff(activation, terminal, captured, cut, cancellation), null, 0, cut,
                        cancellation);
                    handoffOwed = bound == null || !Accepted(bound.Status);
                    if (_state.ReadPendingCommit() != null) writersOwed = true;
                }
                if (!handoffOwed)
                {
                    //◆ The kick is the finite handoff attempt only: Busy admits nothing and claims no settlement,
                    //◆ and no release waits for the owed durable work it hands over.
                    KickOwedWorkQuietly(activation);
                    RecordCloseAnswer closed = CloseRecordQuietly(cut, cancellation);
                    recordCloseOwed = closed == null || !closed.CommandsClosed || !closed.EvidenceClosed;
                }
            }

            //◆ An outstanding reader keeps the record close owed, which is what it actually blocks.
            if (readerOwed) recordCloseOwed = true;
            //◆ So does a retained session-diagnostics batch: the Evidence stream of this same course has an
            //◆ append this owner proposed and cannot yet call durable, so the course is genuinely not closed.
            //◆ It is disclosed through this existing blocker rather than a new one, because the fact being
            //◆ reported is exactly that close debt; it deliberately does NOT enter WritersOwed, which gates the
            //◆ mandatory terminal election and the boundary drain above, and optional evidence may gate neither.
            if (diagnosticsOwed) recordCloseOwed = true;
            bool lifecycleFault = _state.ReadFaultGeneration() != faultsBefore;
            int count = Counted(captureOwed) + Counted(browserOwed) + Counted(cleanupNotObserved)
                + Counted(writersOwed) + Counted(handoffOwed) + Counted(recordCloseOwed) + Counted(terminalOwed)
                + Counted(lineFactsOwed) + Counted(lineFactRefused) + Counted(lifecycleFault);
            ReleaseBlocker[] found = new ReleaseBlocker[count];
            int at = 0;
            if (captureOwed) found[at++] = ReleaseBlocker.CaptureOwed;
            if (browserOwed) found[at++] = ReleaseBlocker.BrowserOwed;
            if (cleanupNotObserved) found[at++] = ReleaseBlocker.CleanupNotObserved;
            if (writersOwed) found[at++] = ReleaseBlocker.WritersOwed;
            if (handoffOwed) found[at++] = ReleaseBlocker.HandoffOwed;
            if (recordCloseOwed) found[at++] = ReleaseBlocker.RecordCloseOwed;
            if (terminalOwed) found[at++] = ReleaseBlocker.TerminalOwed;
            if (lineFactsOwed) found[at++] = ReleaseBlocker.LineFactsOwed;
            if (lineFactRefused) found[at++] = ReleaseBlocker.LineFactRefused;
            if (lifecycleFault) found[at++] = ReleaseBlocker.LifecycleFault;
            _lastEndingBlockers = count;
            if (count == 0) _state.EnterReleased();
            return ImmutableArray.Create(found);
        }

        private LifecycleFact EnsureEndingCause(ActivationSnapshot activation)
        {
            LifecycleFact cause = _state.ReadEndingCause();
            if (cause != null) return cause;
            ClockReading reading = ReadClockQuietly();
            MonotonicCut? retainedCut = LiveExecutionCut();
            if (reading == null || reading.Observed == null || !retainedCut.HasValue) return null;
            MonotonicCut executionCut = retainedCut.Value;
            _state.RetainEndingCause(EndingCause(activation, executionCut.Lapsed(ElapsedTo(executionCut, reading)),
                reading.Observed));
            return _state.ReadEndingCause();
        }

        //◆ Deadline expiry is its own cause and stays Failed; a normal end is NormalEnd. The pure rule, not this
        //◆ protocol, turns either into the proposed terminal outcome.
        private static LifecycleFact EndingCause(ActivationSnapshot activation, bool lapsed, ObservationTime observed)
        {
            LifecycleFactKind kind = lapsed ? LifecycleFactKind.Deadline : LifecycleFactKind.NormalEnd;
            return new LifecycleFact(
                LifecycleFactIdentity.OfPurpose(activation.Binding.ActivationId, lapsed ? "deadline" : "normal-end"),
                kind, BoundaryKind.None, BoundaryObservationKind.None, ObservedEffect.None,
                TerminalDeliveryStanding.None, null, activation.Host, null, observed, observed, observed,
                OwnClosureScope.Execution, null, null, 0);
        }

        private static LifecycleFact RunnerExitFact(ActivationSnapshot activation, BoundaryObservationRequest request)
        {
            ProcessRef runner = request.Participant;
            if (!request.RunnerExitObserved || runner == null || activation.Runner == null
                || runner.Pid != activation.Runner.Pid || runner.StartTime != activation.Runner.StartTime) return null;
            ObservationTime observed = request.Observed;
            ObservationTime source = null;
            if (request.RunnerExitUtc is DateTimeOffset exit && observed.UtcDisposition == Disposition.Observed
                && exit >= runner.StartTime && exit <= observed.UtcAfter)
                source = new ObservationTime(observed.ClockDomain, false, 0, observed.ReceiptTick,
                    Disposition.Observed, exit, observed.UtcAfter, TimeShape.Interval, observed.Precision);
            return new LifecycleFact(LifecycleFactIdentity.OfObservation(activation.Binding.ActivationId,
                "participant-exit", "runner", runner.Pid, observed.ReceiptTick), LifecycleFactKind.Participant,
                BoundaryKind.Runner, BoundaryObservationKind.ProcessExitObserved, ObservedEffect.None,
                TerminalDeliveryStanding.None, "runner", new ParticipantIdentity(runner.Pid, runner.StartTime, "runner"),
                null, observed, source, null, OwnClosureScope.None, null, null, 0);
        }

        private static LifecycleFact ObservedBoundaryFact(ActivationSnapshot activation,
            BoundaryObservationRequest request)
        {
            string subject = SubjectOf(request.Boundary);
            ParticipantIdentity participant = request.Participant != null
                ? new ParticipantIdentity(request.Participant.Pid, request.Participant.StartTime, subject) : null;
            //◆ The observation names the exact observed birth identity and its own source; no command is
            //◆ attributed and no cause is inferred from the order of two observations.
            return new LifecycleFact(
                LifecycleFactIdentity.OfObservation(activation.Binding.ActivationId, "boundary", subject,
                    request.Participant != null ? request.Participant.Pid : 0, request.Observed.ReceiptTick),
                LifecycleFactKind.BoundaryObservation, request.Boundary, request.Observation, ObservedEffect.Unknown,
                TerminalDeliveryStanding.None, subject, participant, null, request.Observed, request.Observed, null,
                OwnClosureScope.None, null, null, 0);
        }

        private static RecordingClosure SealedRecording(ActivationSnapshot activation, TerminalSnapshot terminal,
            ObservationTime observed)
        {
            return new RecordingClosure(
                LifecycleFactIdentity.OfPurpose(activation.Binding.ActivationId, "recording-closed"),
                terminal.Basis, observed != null ? observed : terminal.Observed);
        }

        //◆ The handoff carries the actual capture closure, the current Evidence prefix with its own fault and the
        //◆ original host. Its caller proposes it only once every foreground join was observed, which is what
        //◆ Observed foreground cleanup states here; it never claims a completed background job or publication.
        private HandoffFact BoundHandoff(ActivationSnapshot activation, TerminalSnapshot terminal,
            CaptureAnswer captured, MonotonicCut cut, CancellationToken cancellation)
        {
            SourceRead sources = ReadSourcesQuietly(activation, cut, cancellation);
            return new HandoffFact(
                LifecycleFactIdentity.OfPurpose(activation.Binding.ActivationId, "handoff"),
                terminal.Basis,
                ObservedEffect.Observed,
                _state.ReadDeliveryStanding(),
                captured != null ? captured.Closure : null,
                sources != null ? sources.Evidence : null,
                sources != null ? sources.Fault : RecordFault.Unestablished,
                activation.Host,
                _state.ReadAdmissionClosure() != null ? _state.ReadAdmissionClosure() : terminal.Observed);
        }

        private static OutcomeCommand AdmittedState(CommandAdmission command)
        {
            return new OutcomeCommand(command.Reference, command.Meaning.Intent, command.Classification,
                CommandStage.Admitted, null, UncertaintyKind.None, null, command.Started);
        }

        private OutcomeCommand CompletedState(CommandReference command, ObjectiveResult result, MonotonicCut cut,
            CancellationToken cancellation, out bool established)
        {
            OutcomeCommand admitted = AcceptedAdmissionOf(command, cut, cancellation, out established);
            if (admitted == null) return null;
            CommandObservations observations = result.Observations;
            return new OutcomeCommand(command, admitted.Intent, admitted.Classification, CommandStage.Completed,
                result.Kind, UncertaintyKind.None, observations != null ? observations.Session : admitted.Session,
                observations != null ? observations.Observed : admitted.Observed);
        }

        private OutcomeCommand UncertainState(CommandReference command, UncertaintyKind uncertainty,
            CommandObservations observations, MonotonicCut cut, CancellationToken cancellation,
            out bool established)
        {
            OutcomeCommand admitted = AcceptedAdmissionOf(command, cut, cancellation, out established);
            if (admitted == null) return null;
            return new OutcomeCommand(command, admitted.Intent, admitted.Classification, CommandStage.Uncertain,
                null, uncertainty, observations != null ? observations.Session : admitted.Session,
                observations != null ? observations.Observed : admitted.Observed);
        }

        //◆ A result or uncertainty names an already accepted admission: its frozen intent and effective
        //◆ classification come from that accepted state, probed exactly when this host no longer holds it, and are
        //◆ never guessed from the authored text or from a missing issuance.
        //◆ established distinguishes the two null answers: a probe that actually read the prefix and found no such
        //◆ admission is established absence, while a probe that could not be read is unavailable and must leave
        //◆ the caller owed rather than refused.
        private OutcomeCommand AcceptedAdmissionOf(CommandReference command, MonotonicCut cut,
            CancellationToken cancellation, out bool established)
        {
            established = true;
            OutcomeCommand lastAccepted = _state.ReadLastAcceptedCommand();
            if (lastAccepted != null && SameCommand(lastAccepted.Command, command)) return lastAccepted;
            NamedCommandProbe probe = ProbeNamedCommandQuietly(command, cut, cancellation);
            if (probe != null && probe.Status == RecordReadStatus.Read) return probe.Command;
            established = probe != null && probe.Status == RecordReadStatus.Absent;
            return null;
        }

        //◆ The one live execution cut of this instance, as retained with its own original proposal. It is never
        //◆ rebuilt from the persisted DeadlineCoordinates, from UTC or from a zero origin: those are another
        //◆ clock domain's or another process's units, so an operation without this owner's own cut is
        //◆ unestablished rather than operating on a fabricated budget.
        private MonotonicCut? LiveExecutionCut()
        { return _state.ReadLiveExecutionCut(); }

        private TimeSpan ElapsedTo(MonotonicCut cut, ClockReading reading)
        { return _time.GetElapsedTime(cut.EntryTimestamp, reading.Timestamp); }

        private CutEnd EndOf(MonotonicCut cut, ClockReading reading, CancellationToken cancellation)
        { return cut.End(ElapsedTo(cut, reading), cancellation.IsCancellationRequested); }

        private MonotonicCut OwnEndingCut()
        { return new MonotonicCut(_time.GetTimestamp(), EndingPassBudget); }

        //◆ A fresh own budget for one optional diagnostics pull, stamped per pass like the ending cut above. It
        //◆ is never the live execution cut: that one still has this execution's own REQ-021 duration to run,
        //◆ so handing it to a record append would hand over a budget this optional write has no business holding.
        private MonotonicCut OwnDiagnosticsCut()
        { return new MonotonicCut(_time.GetTimestamp(), DiagnosticsPassBudget); }

        private bool Ending()
        { return _state.ReadPhase() == LifecyclePhase.Ending || _state.ReadPhase() == LifecyclePhase.Released; }

        private bool AcceptedSettings(RunActivationRequest request)
        {
            if (request.DurationOverridden && (request.Duration < ShortestExecutionDuration
                || request.Duration > DefaultExecutionDuration))
                return false;
            return !request.SoftMaximumOverridden
                || (request.SoftMaximum >= 0 && request.SoftMaximum <= HighestSoftFailureMaximum);
        }

        private static string MeaningDigestOf(RunActivationRequest request, LifecycleSettings settings)
        {
            ExternalReferences references = request.ExternalReferences;
            return LifecycleFactIdentity.OfActivationMeaning(request.InvocationId, references.Run,
                references.Test, references.Attempt, request.Runner != null ? request.Runner.Pid : 0,
                settings.ExecutionDuration, settings.SoftFailureMaximum);
        }

        private static OwnedScope ScopeOf(ExecutionBinding binding)
        { return new OwnedScope(binding.ExecutionId, OwnedScopeKind.Execution); }

        private static ParticipantIdentity HostIdentity(ProcessRef self)
        { return self != null ? new ParticipantIdentity(self.Pid, self.StartTime, "runtime-host") : null; }

        private static ParticipantIdentity RunnerIdentity(ProcessRef runner)
        { return runner != null ? new ParticipantIdentity(runner.Pid, runner.StartTime, "runner") : null; }

        private static bool SameBinding(ExecutionBinding held, ExecutionBinding asked)
        {
            return held != null && asked != null && string.Equals(held.ExecutionId, asked.ExecutionId)
                && string.Equals(held.ActivationId, asked.ActivationId);
        }

        private static bool SameCommand(CommandReference held, CommandReference asked)
        {
            return held != null && asked != null && held.Sequence == asked.Sequence
                && string.Equals(held.AdmissionId, asked.AdmissionId)
                && string.Equals(held.ExecutionId, asked.ExecutionId);
        }

        private static bool IsCommandKind(PendingCommandKind kind)
        {
            return kind == PendingCommandKind.Admission || kind == PendingCommandKind.Result
                || kind == PendingCommandKind.Uncertainty;
        }

        private static bool Accepted(FactWriteStatus status)
        { return status == FactWriteStatus.Committed || status == FactWriteStatus.Existing; }

        private static int Counted(bool blocker)
        { return blocker ? 1 : 0; }

        private static ImmutableArray<ReleaseBlocker> NoBlockers()
        { return ImmutableArray<ReleaseBlocker>.Empty; }

        private static RunActivationAnswer Refused(RefusalExplanation refusal)
        { return new RunActivationAnswer(RunActivationStatus.Refused, null, null, refusal); }

        //◆ The refusal reason reaches the caller as this answer's own stable message, since a line answer carries
        //◆ no refusal field; a closed admission is the execution's terminal standing, not a bad request.
        private static LineAnswer RefusedLine(RefusalExplanation refusal)
        {
            return new LineAnswer(refusal == RefusalExplanation.Closed ? LineStatus.Terminal : LineStatus.Refused,
                RefusalMessage(refusal), ContinuationKind.Stop, null, TerminalPersistence.NotApplicable);
        }

        private static string RefusalMessage(RefusalExplanation refusal)
        {
            switch (refusal)
            {
                case RefusalExplanation.Invalid: return "refused: invalid execute request";
                case RefusalExplanation.Foreign: return "refused: foreign execution binding";
                case RefusalExplanation.Conflict: return "refused: another lifecycle operation is acting";
                case RefusalExplanation.Closed: return "terminal: admission closed for this execution";
                default: return null;
            }
        }

        private static CommandWriteAnswer RefusedCommandWrite(RecordFault fault)
        {
            return new CommandWriteAnswer(new FactWriteAnswer(FactWriteStatus.Refused, fault, null), null, null);
        }

        //◆ A losing or unsettled writer answers owed with no fact and no terminal: the caller keeps its original
        //◆ values at their own source and neither drops them nor queues a rewrite.
        private CommandWriteAnswer OwedCommandWrite()
        {
            return new CommandWriteAnswer(new FactWriteAnswer(FactWriteStatus.Uncertain, RecordFault.Busy, null),
                null, _state.ReadAcceptedTerminal());
        }

        //◆ The ONE retryable shape of an unsettled predecessor, named as itself: the exact origin Commands file
        //◆  of that predecessor is held by some writer NOW, after its host was positively observed gone. It is
        //◆  no release, no handoff and no promise of one, so it carries nothing beyond the status and only an
        //◆  actually Settled predecessor still admits this activation.
        //◆ Exactly one blocker, and exactly that one. Any other blocker, or a second standing beside it, is an
        //◆  answer about durable facts or an unestablished observation and keeps the plain refusal.
        //◇ This runtime still samples the settlement ONCE per activation and waits on nothing: the status only
        //◇  tells its caller which refusal is worth re-asking, and it is answered at the predecessor gate,
        //◇  before this execution's record is opened, its activation proposed or any effect armed.
        private static RunActivationStatus UnsettledStatus(SettlementAnswer settled)
        {
            if (settled == null) return RunActivationStatus.PredecessorUnsettled;
            if (settled.Status == SettlementStatus.Expired) return RunActivationStatus.Expired;
            if (settled.Status == SettlementStatus.Cancelled) return RunActivationStatus.Cancelled;
            if (settled.Status == SettlementStatus.Owed && !settled.Blockers.IsDefault
                && settled.Blockers.Length == 1
                && settled.Blockers[0] == SettlementBlocker.OriginWriterBusy)
                return RunActivationStatus.PredecessorWriterBusy;
            return RunActivationStatus.PredecessorUnsettled;
        }

        private static RunActivationStatus OpenedStatus(RecordOpenAnswer opened)
        {
            if (opened == null) return RunActivationStatus.Unavailable;
            if (opened.Status == RecordOpenStatus.Busy) return RunActivationStatus.Refused;
            if (opened.Status == RecordOpenStatus.Refused) return RunActivationStatus.Refused;
            if (opened.Status == RecordOpenStatus.Expired) return RunActivationStatus.Expired;
            if (opened.Status == RecordOpenStatus.Cancelled) return RunActivationStatus.Cancelled;
            return RunActivationStatus.Unavailable;
        }

        private static RefusalExplanation OpenRefusal(RecordOpenAnswer opened)
        {
            if (opened == null) return RefusalExplanation.None;
            if (opened.Status == RecordOpenStatus.Busy) return RefusalExplanation.Conflict;
            if (opened.Status != RecordOpenStatus.Refused) return RefusalExplanation.None;
            //◆ The record's own frame format, read before the explanations that judge its bytes or its identity: a
            //◆  stream this build cannot write live is incompatible, not damaged and not a foreign binding. Said
            //◆  first because the record reports that refusal with the nearest fault it already has.
            if (opened.UnsupportedFormat) return RefusalExplanation.IncompatibleFormat;
            if (opened.Fault == RecordFault.ForeignBinding) return RefusalExplanation.Foreign;
            if (opened.Fault == RecordFault.Closed) return RefusalExplanation.Closed;
            if (opened.Fault == RecordFault.Corrupt) return RefusalExplanation.Corrupt;
            return RefusalExplanation.Invalid;
        }

        private static RunActivationStatus WriteStatus(FactWriteAnswer written)
        {
            if (written == null) return RunActivationStatus.Unavailable;
            if (written.Status == FactWriteStatus.Uncertain) return RunActivationStatus.Uncertain;
            if (written.Status == FactWriteStatus.Conflict) return RunActivationStatus.Refused;
            if (written.Status == FactWriteStatus.Refused) return RunActivationStatus.Refused;
            if (written.Status == FactWriteStatus.Expired) return RunActivationStatus.Expired;
            if (written.Status == FactWriteStatus.Cancelled) return RunActivationStatus.Cancelled;
            return RunActivationStatus.Unavailable;
        }

        private static FrozenPolicyKind? PolicyKindOf(ActivationSnapshot activation)
        {
            return activation != null && activation.Policy != null
                ? activation.Policy.Kind : (FrozenPolicyKind?)null;
        }

        //◆ A closed admission is a requested stop, never an observed one; nothing outstanding is the only
        //◆ standing this protocol reads as observed, and an unestablished answer stays Unknown.
        private static StopStanding StopStandingOf(BrowserInterveneAnswer intervened)
        {
            if (intervened == null) return StopStanding.Unknown;
            if (intervened.Status == BrowserInterveneStatus.NothingOutstanding) return StopStanding.Observed;
            if (intervened.Status == BrowserInterveneStatus.ClosedBeforeAdmission) return StopStanding.Requested;
            if (intervened.Status == BrowserInterveneStatus.Failed) return StopStanding.Failed;
            return StopStanding.Unknown;
        }

        private static string SubjectOf(BoundaryKind boundary)
        {
            switch (boundary)
            {
                case BoundaryKind.Runner: return "runner";
                case BoundaryKind.RuntimeHost: return "runtime-host";
                case BoundaryKind.PageLifecycle: return "page-lifecycle";
                case BoundaryKind.Chrome: return "chrome";
                case BoundaryKind.Encoder: return "encoder";
                case BoundaryKind.SharedVideoWorker: return "shared-video-worker";
                default: return "unnamed";
            }
        }

        private static LifecycleFaultStep? FactStepOf(PendingCommandKind kind)
        {
            if (kind == PendingCommandKind.RecordingClosed) return LifecycleFaultStep.RecordingClose;
            if (kind == PendingCommandKind.Handoff) return LifecycleFaultStep.Handoff;
            if (kind == PendingCommandKind.Lifecycle) return LifecycleFaultStep.Terminal;
            return null;
        }

        private static LifecycleFaultCategory CategoryOf(Exception error)
        {
            if (error is OperationCanceledException) return LifecycleFaultCategory.Cancellation;
            if (error is ArgumentException) return LifecycleFaultCategory.Argument;
            if (error is InvalidOperationException) return LifecycleFaultCategory.InvalidOperation;
            return LifecycleFaultCategory.Unexpected;
        }

        private static LifecycleFaultPhase PhaseOf(LifecyclePhase phase)
        {
            if (phase == LifecyclePhase.Starting) return LifecycleFaultPhase.Starting;
            if (phase == LifecyclePhase.Admitting) return LifecycleFaultPhase.Admitting;
            if (phase == LifecyclePhase.Ending) return LifecycleFaultPhase.Ending;
            return LifecycleFaultPhase.Released;
        }

        //◆ Preserve the original category, the phase actually reached and the step when the vocabulary names one;
        //◆ an unnamed step stays null rather than carrying a wrong label, and no fault elects a new outcome.
        //◇ The catch takes its own clock reading: a failed catch clock yields unknown time, never a stale one, so
        //◇ the clock read itself is guarded and never retried to invent a time.
        private void RememberFault(LifecycleFaultCategory category, LifecycleFaultStep? step)
        {
            ClockReading reading = ReadClockQuietly();
            _lastFault = new LifecycleFaultObservation(category, PhaseOf(_state.ReadPhase()), step,
                reading != null ? reading.Observed : null);
            //◆ The generation is bumped after the observation is published and is counted atomically: caller
            //◆ operations, the deadline callback and the ending activity all record faults without sharing a
            //◆ slot, and a lost increment would hide a real fault from the pass that must report it.
            _state.CountFault();
        }

        private ClockReading ReadClockQuietly()
        {
            try { return _observation.ReadClock(); }
            catch (Exception) { return null; }
        }

        private SettlementAnswer ReadPredecessorSettlement(RunnerPredecessor predecessor, MonotonicCut cut,
            CancellationToken cancellation)
        {
            try
            {
                return _handoff.ReadSettlement(new SettlementRequest(predecessor.Execution,
                    predecessor.ReportedTerminalIdentity, predecessor.ActivationAcknowledged, predecessor.Host,
                    cut), cancellation);
            }
            catch (Exception error)
            {
                RememberFault(CategoryOf(error), LifecycleFaultStep.HostAssociation);
                return null;
            }
        }

        private FrozenPolicyResolution ResolvePolicyQuietly(MonotonicCut cut, CancellationToken cancellation)
        {
            PolicyResolutionResult resolved;
            try
            {
                resolved = _policy.ResolvePolicy(new PolicyResolutionRequest(EvidenceSettingsSchema.Current, cut),
                    cancellation);
            }
            catch (Exception error)
            {
                RememberFault(CategoryOf(error), null);
                resolved = null;
            }
            //◆ Resolution failure stays explicit and invents no default terms; it never blocks this activation.
            if (resolved == null)
                return new FrozenPolicyResolution(FrozenPolicyKind.Unavailable, null, null,
                    InvalidSettingsReason.None);
            return new FrozenPolicyResolution(FrozenKindOf(resolved.Status), resolved.Digest, resolved.Terms,
                resolved.InvalidReason);
        }

        private static FrozenPolicyKind FrozenKindOf(PolicyResolutionStatus status)
        {
            if (status == PolicyResolutionStatus.Resolved) return FrozenPolicyKind.Resolved;
            if (status == PolicyResolutionStatus.NoConfiguredCoverage) return FrozenPolicyKind.NoConfiguredCoverage;
            if (status == PolicyResolutionStatus.Invalid) return FrozenPolicyKind.Invalid;
            if (status == PolicyResolutionStatus.Incompatible) return FrozenPolicyKind.Incompatible;
            return FrozenPolicyKind.Unavailable;
        }

        private OwnedMembers ReadMembersQuietly(OwnedScope scope)
        {
            try { return _processRead.ReadMembers(scope); }
            catch (Exception error)
            {
                RememberFault(CategoryOf(error), LifecycleFaultStep.RunnerObservation);
                return null;
            }
        }

        //◆ Attempts the one arming and reports whether it reached the deadline owner. A thrown failure is the
        //◆  single way it can fail to take: the fault is remembered and the caller refuses the activation
        //◆  rather than admitting an execution with no owner for its ending.
        //◇ There is no second attempt to report. That owner takes the first arming and ignores every later one,
        //◇ so a retry could not tell an arming apart from a silent refusal; the caller closes this activation's
        //◇ admission instead and refuses the retry outright.
        private bool TryArmDeadline(MonotonicCut executionCut)
        {
            try { _deadline.Arm(executionCut, LapseDeadline); return true; }
            catch (Exception error) { RememberFault(CategoryOf(error), null); return false; }
        }

        private void StartCaptureQuietly(ActivationSnapshot activation, MonotonicCut executionCut,
            MonotonicCut cut, CancellationToken cancellation)
        {
            try { _capture.StartCapture(activation, executionCut, cut, cancellation); }
            catch (Exception error) { RememberFault(CategoryOf(error), null); }
        }

        private BrowserInterveneAnswer InterveneQuietly(ActivationSnapshot activation, MonotonicCut cut,
            CancellationToken cancellation)
        {
            try
            {
                return _effects.Intervene(new BrowserInterveneRequest(activation.Binding, cut), cancellation);
            }
            catch (Exception error)
            {
                RememberFault(CategoryOf(error), null);
                return null;
            }
        }

        //◆ Capture orders local frame receipts against the first locally chosen closure point.
        //◇ The clock read defines this cutoff. Keep its UTC bracket for external provider loss.
        private static ObservationTime CaptureCutoff(ObservationTime closure)
        {
            if (closure == null || closure.SourceKnown || string.IsNullOrEmpty(closure.ClockDomain)
                || closure.Shape != TimeShape.Point || closure.Precision.Ticks < 1) return closure;
            return new ObservationTime(closure.ClockDomain, true, closure.ReceiptTick, closure.ReceiptTick,
                closure.UtcDisposition, closure.UtcBefore, closure.UtcAfter, closure.Shape, closure.Precision);
        }

        private void StopCaptureSourcesQuietly(ObservationTime cutoff)
        {
            try { _capture.StopCaptureSources(CaptureCutoff(cutoff)); }
            catch (Exception error) { RememberFault(CategoryOf(error), LifecycleFaultStep.CaptureStopRequest); }
        }

        //◆ Ask the capture owner for the evidence window of an execution-level boundary this owner actually
        //◆ observed, naming that boundary's own already-owned fact. The capture owner owns the extent, the
        //◆ reservation and the closure membership; this owner owns only the original cause and when to ask.
        //◆ An answer that is not a recorded window is left as the capture owner stated it: a missing or owed
        //◆ window stays missing here and is never reported as footage this execution holds.
        private CaptureAnswer RecordExecutionBoundaryQuietly(LifecycleFact cause, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (!CarriesExecutionBoundaryFootage(cause)) return null;
            try { return _capture.RecordExecutionBoundary(cause, cut, cancellation); }
            catch (Exception error)
            {
                RememberFault(CategoryOf(error), LifecycleFaultStep.CaptureStopRequest);
                return null;
            }
        }

        //◆ Only an actual execution-level boundary carries footage: a recorded deadline, an observed boundary
        //◆ loss, or an ended live ownership. A healthy normal end is no trigger, so no window is requested for
        //◆ it and no required footage is invented for an execution that simply finished.
        private static bool CarriesExecutionBoundaryFootage(LifecycleFact cause)
        {
            return cause != null && (cause.Kind == LifecycleFactKind.Deadline
                || cause.Kind == LifecycleFactKind.BoundaryObservation
                || cause.Kind == LifecycleFactKind.LiveOwnershipEnded);
        }

        private void RequestDeadlineStopQuietly()
        {
            try { _deadline.RequestStop(); }
            catch (Exception error) { RememberFault(CategoryOf(error), null); }
        }

        private void RequestProgressQuietly()
        {
            try { _progress.RequestAdvance(this); }
            catch (Exception error) { RememberFault(CategoryOf(error), null); }
        }

        private CaptureAnswer RetireCaptureQuietly(TerminalSnapshot terminal, ObservationTime cutoff,
            MonotonicCut cut, CancellationToken cancellation)
        {
            try { return _capture.RetireCapture(terminal, CaptureCutoff(cutoff), cut, cancellation); }
            catch (Exception error)
            {
                RememberFault(CategoryOf(error), LifecycleFaultStep.CaptureRetirement);
                return null;
            }
        }

        private BrowserBoundaryReading ReadBoundaryQuietly(ActivationSnapshot activation, MonotonicCut cut,
            CancellationToken cancellation)
        {
            try
            {
                return _sessions.ReadBoundary(new ReadBoundaryRequest(activation.Binding,
                    _state.ReadBoundaryCursor(), cut), cancellation);
            }
            catch (Exception error)
            {
                RememberFault(CategoryOf(error), LifecycleFaultStep.LateFacts);
                return null;
            }
        }

        //◆ Asked for one exact loss sequence only. True means the line owner answered: a command is positive
        //◆ attribution, and null is that owner's bounded current knowledge establishing no association, which is
        //◆ unknown and never proof that no command ever owned the event. False means the call itself was
        //◆ unavailable, so this owner records nothing and keeps the loss owed.
        private bool TryAttributedCommand(long lossSequence, out CommandReference attributed)
        {
            attributed = null;
            try
            {
                attributed = _lines.AttributedCommand(lossSequence);
                return true;
            }
            catch (Exception error)
            {
                RememberFault(CategoryOf(error), LifecycleFaultStep.LateFacts);
                return false;
            }
        }

        private BrowserRetireAnswer RetireBrowserQuietly(ActivationSnapshot activation, MonotonicCut cut,
            CancellationToken cancellation)
        {
            try
            {
                return _sessions.RetireBrowser(new RetireBrowserRequest(activation.Binding,
                    ScopeOf(activation.Binding), cut), cancellation);
            }
            catch (Exception error)
            {
                RememberFault(CategoryOf(error), LifecycleFaultStep.Cleanup);
                return null;
            }
        }

        private RetireOwnedResult RetireProcessesQuietly(ActivationSnapshot activation, MonotonicCut cut,
            CancellationToken cancellation)
        {
            try
            {
                return _processes.Retire(new RetireOwnedRequest(ScopeOf(activation.Binding), cut), cancellation);
            }
            catch (Exception error)
            {
                RememberFault(CategoryOf(error), LifecycleFaultStep.PhysicalRetirement);
                return null;
            }
        }

        private void KickOwedWorkQuietly(ActivationSnapshot activation)
        {
            try { _kick.Kick(new KickRequest(activation.Binding, FrozenWorkerIdleBound(activation))); }
            catch (Exception error) { RememberFault(CategoryOf(error), LifecycleFaultStep.Kick); }
        }

        //◆ The worker idle linger this activation already froze, handed over with the work so the successor
        //◆ lingers for the terms this execution was admitted under. It is read from that frozen resolution and
        //◆ never resolved again here, so a settings file that changed since activation cannot alter it.
        //◆ Null when this activation froze no terms at all: only a Resolved resolution carries terms
        //◆ (IPolicyResolutionRead), so no-coverage, invalid, incompatible and unavailable have no configured
        //◆ value, and the launch omits the argument for the worker's documented default rather than handing
        //◆ over a zero nobody configured.
        private static TimeSpan? FrozenWorkerIdleBound(ActivationSnapshot activation)
        {
            if (activation.Policy == null || activation.Policy.Kind != FrozenPolicyKind.Resolved
                || activation.Policy.Terms == null || activation.Policy.Terms.Admission == null) return null;
            return activation.Policy.Terms.Admission.WorkerIdleBound;
        }

        private RecordCloseAnswer CloseRecordQuietly(MonotonicCut cut, CancellationToken cancellation)
        {
            try { return _record.Close(cut, cancellation); }
            catch (Exception error)
            {
                RememberFault(CategoryOf(error), LifecycleFaultStep.RecordClose);
                return null;
            }
        }

        private SourceRead ReadSourcesQuietly(ActivationSnapshot activation, MonotonicCut cut,
            CancellationToken cancellation)
        {
            try { return _read.ReadSources(_root, activation.Binding, cut, cancellation); }
            catch (Exception error)
            {
                RememberFault(CategoryOf(error), LifecycleFaultStep.Handoff);
                return null;
            }
        }

        private TerminalSnapshot ReadLatchedTerminalQuietly(ActivationSnapshot activation, MonotonicCut cut,
            CancellationToken cancellation)
        {
            try
            {
                OutcomeCommand selected;
                TerminalSnapshot latched;
                RecordReadStatus read = ScanAcceptedCommands(activation, null, cut, cancellation, out selected,
                    out latched);
                return read == RecordReadStatus.Read ? latched : null;
            }
            catch (Exception error)
            {
                RememberFault(CategoryOf(error), LifecycleFaultStep.Terminal);
                return null;
            }
        }

        private NamedCommandProbe ProbeNamedCommandQuietly(CommandReference command, MonotonicCut cut,
            CancellationToken cancellation)
        {
            try { return ReadNamedCommand(command, cut, cancellation); }
            catch (Exception error)
            {
                RememberFault(CategoryOf(error), null);
                return null;
            }
        }

        private RunRetireAnswer RetireDeadlineQuietly(MonotonicCut cut, CancellationToken cancellation)
        {
            try { return _deadline.Retire(cut, cancellation); }
            catch (Exception error)
            {
                RememberFault(CategoryOf(error), LifecycleFaultStep.DeadlineRetirement);
                return null;
            }
        }

        private RunRetireAnswer RetireProgressQuietly(MonotonicCut cut, CancellationToken cancellation)
        {
            try { return _progress.Retire(cut, cancellation); }
            catch (Exception error)
            {
                RememberFault(CategoryOf(error), LifecycleFaultStep.ProgressRetirement);
                return null;
            }
        }
    }
}
