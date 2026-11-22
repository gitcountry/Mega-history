//◆ Scope: Orders activation, the original deadline, terminal election, handoff and observed foreground release.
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
        //◆ Invariant:    REQ-021 defines the frozen execution duration and override range. A line timeout cannot extend
        //◆               or replace it.
        private static readonly TimeSpan DefaultExecutionDuration = TimeSpan.FromMinutes(20);
        private static readonly TimeSpan ShortestExecutionDuration = TimeSpan.FromSeconds(20);
        //◆ Invariant:    REQ-020 defines the default and maximum override for the one continuation counter.
        private const int DefaultSoftFailureMaximum = 4;
        private const int HighestSoftFailureMaximum = 4;
        //◆ Invariant:    The autonomous ending budget cannot extend, restart or replace the caller cut.
        private static readonly TimeSpan EndingPassBudget = TimeSpan.FromSeconds(5);
        //◆ Invariant:    Keep time in the pass for mandatory ending work when admitting optional diagnostic I/O.
        private static readonly TimeSpan DiagnosticsPassBudget = TimeSpan.FromSeconds(2);
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Limit the number of diagnostic prefixes per pass.
        //◇   Because:    Drain interleaved sessions within one wake where possible while retaining a finite pass bound.
        private const int DiagnosticsBatchesPerPass = 32;
        //◆ Invariant:    Unknown diagnostic gaps name this execution without naming an unobserved command or window.
        private const string DiagnosticsObserverSource = "browser-diagnostics-observer";
        private const int ProbePageFacts = 256;
        private const long ProbePageBytes = 1048576L;

        private readonly StorageRoot _root;
        private readonly ILineExecution _lines;
        private readonly IRecordControl _record;
        private readonly IRecordCommands _commands;
        //◆ Invariant:    Diagnostics use a separate Evidence append slot on the same record course as Commands.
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
        //◆ Scope:
        //◆   Covers:     Retains the stop port for this activation's timeout notice.
        //◆   Excludes:   Ordinary line replies.
        private IScriptStop _stop;
        //◆ BoundInference:
        //◆   From:       A change in fault generation over an ending pass.
        //◆   Warrants:   The pass reports LifecycleFault. The fault does not elect an outcome.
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
                //◆ Invariant:    A repeat uses this instance's original proposal only on the same invocation and
                //◆               meaning. Changed input conflicts and never re-arms the course.
                ActivationSnapshot already = _state.ReadActivation();
                if (already != null)
                {
                    if (!SameProposedMeaning(already, request))
                        return Refused(RefusalExplanation.Conflict);
                    return new RunActivationAnswer(ConfirmRetainedActivation(already, request.Cut, cancellation),
                        already.Binding, PolicyKindOf(already), RefusalExplanation.None);
                }

                //◆ Precondition: Observe a Settled predecessor before acquiring a new execution. An owed, unavailable
                //◆               or absent answer permits no acquisition.
                RunnerPredecessor predecessor = request.Predecessor;
                if (predecessor != null && predecessor.Standing == PredecessorStanding.Unreleased)
                {
                    SettlementAnswer settled = ReadPredecessorSettlement(predecessor, request.Cut, cancellation);
                    if (settled == null || settled.Status != SettlementStatus.Settled)
                    {
                        //◆ Invariant:    No handover is recorded, so a later refused successor hands the same
                        //◆               owed work over again, and no worker launch is claimed here at all.
                        //◇ JustifyNonobviousChoice:
                        //◇   Choice:     Pass no idle bound for the predecessor.
                        //◇   Because:    Its frozen policy is not this activation's to read, and an existing
                        //◇               shared worker keeps the bound it was launched with.
                        if (Departed(predecessor, settled))
                            KickOwedWorkQuietly(predecessor.Execution, null);
                        return new RunActivationAnswer(UnsettledStatus(settled), null, null,
                            RefusalExplanation.None);
                    }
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

                //◆ Precondition: Accept activation only from an actual clock domain and persisted observation. Do not
                //◆               substitute coordinates.
                if (reading.Observed == null || string.IsNullOrEmpty(reading.Observed.ClockDomain))
                    return new RunActivationAnswer(RunActivationStatus.Unavailable, null, null,
                        RefusalExplanation.None);

                ExecutionBinding binding = ExecutionIdentity.BindInvocation(_root, request.InvocationId);
                RecordOpenAnswer opened = _record.Open(binding, RecordOpenPurpose.Live, request.Cut, cancellation);
                if (opened == null || opened.Status != RecordOpenStatus.Opened)
                    return new RunActivationAnswer(OpenedStatus(opened), null, null, OpenRefusal(opened));
                //◆ BoundInference:
                //◆   From:       A durable header without this instance’s original proposal.
                //◆   Warrants:   It supplies recovery evidence only. Refuse live activation, leave deadline and capture
                //◆               unstarted, and request Record close.
                //◆   LeavesOpen: Whether Record close completed.
                if (opened.Activation != null)
                {
                    _state.CloseAdmission(reading.Observed);
                    CloseRecordQuietly(request.Cut, cancellation);
                    return new RunActivationAnswer(RunActivationStatus.Refused, null,
                        PolicyKindOf(opened.Activation), RefusalExplanation.OriginalOwnerEnded);
                }

                //◆ Invariant:    Retain the original proposal and its live cut before append. Arm the deadline on that
                //◆               cut and start capture only after acknowledgement. Retry cannot extend the duration.
                ActivationSnapshot activation = ProposedActivation(request, binding, reading, cancellation);
                MonotonicCut executionCut = new MonotonicCut(reading.Timestamp,
                    activation.Settings.ExecutionDuration);
                if (!_state.RetainProposedActivation(activation, executionCut))
                    return Refused(RefusalExplanation.Conflict);
                _stop = stop;
                //◆ Duty:
                //◆   Actor:      Lifecycle.
                //◆   Do:         Refuse activation when the deadline cannot arm. Close admission before capture or
                //◆               append, leaving the original proposal unacknowledged. A re-ask cannot arm again or
                //◆               confirm that closed proposal.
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
                //◆ Precondition: Authored work needs this instance's acknowledged activation and original cut.
                MonotonicCut? retainedCut = LiveExecutionCut();
                if (!retainedCut.HasValue || !_state.IsActivationAcknowledged())
                    return new LineAnswer(LineStatus.Unestablished, null, ContinuationKind.Stop, null,
                        TerminalPersistence.NotApplicable);
                MonotonicCut executionCut = retainedCut.Value;
                ClockReading arrival = ReadClockQuietly();
                if (arrival == null)
                    return new LineAnswer(LineStatus.Unestablished, null, ContinuationKind.Stop, null,
                        TerminalPersistence.NotApplicable);
                //◆ Invariant:    REQ-021 bars further normal admission after original lapse or closure. Return Stop
                //◆               with the accepted terminal, when present.
                if (executionCut.Lapsed(ElapsedTo(executionCut, arrival)) || Ending())
                    return PresentCurrentTerminal(RefusedLine(RefusalExplanation.Closed));

                //◆ Invariant:    Settle the exact retained write before a new request. An unknown reply keeps the
                //◆               original facts owed at their producer.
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
                bool laterRunnerExit = request.Boundary == BoundaryKind.Runner
                    && request.Observation == BoundaryObservationKind.ProcessExitObserved;
                LifecycleFact runnerExit = runnerLoss || laterRunnerExit ? RunnerExitFact(activation, request) : null;
                if (runnerLoss && !_state.TryRetainRunnerLoss(observed, runnerExit, out ObservationAnswer declined))
                    return declined;
                if (laterRunnerExit && (runnerExit == null || !_state.TryRetainRunnerExit(runnerExit)))
                    return ObservationAnswer.Ignored;
                //◆ Invariant:    An exact runner death closes live admission before a pending append can delay it.
                if (runnerExit != null && _state.IsActivationAcknowledged() && !Ending())
                {
                    CloseAdmissionAndStopSources(activation, cut, cancellation, runnerExit: runnerExit);
                    RequestProgressQuietly();
                }
                SettlePendingCommandWrite(cut, cancellation);
                if (_state.ReadPendingCommit() != null) return ObservationAnswer.Owed;
                if (runnerLoss || laterRunnerExit) return DrainRunnerLoss(cut, cancellation)
                    ? ObservationAnswer.Recorded : ObservationAnswer.Owed;
                //◆ Invariant:    Ask for this original boundary's evidence window before the fallible command-log
                //◆               append.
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
            if (_state.ReadPhase() == LifecyclePhase.Released)
                return new EndAnswer(EndStatus.TerminalReported, _state.ReadAcceptedTerminal(), false,
                    NoBlockers(), _lastFault);

            //◆ Duty:
            //◆   Actor:      Lifecycle.
            //◆   Do:         Before judging the cut or freezing the ending, latch the caller's supported-completion
            //◆               failure for this activation only. The outcome rule receives the aggregate and elects the
            //◆               terminal.
            if (request.SupportedCompletionFailed) _state.ObserveReportedSupportedFailure();

            //◆ Duty:
            //◆   Actor:      Lifecycle.
            //◆   Do:         Close admission and request source stops before record I/O, even without the attempt slot.
            //◆               Only its holder with a live cut may offer a tail before any ending pass can run.
            bool ownsAttempt = _state.TryBeginAttempt();
            ImmutableArray<ReleaseBlocker> blockers;
            try
            {
                CloseAdmissionAndStopSources(activation, request.Cut, cancellation, permitFailureTail: ownsAttempt);
                ClockReading reading = ReadClockQuietly();
                CutEnd end = reading == null ? CutEnd.None : EndOf(request.Cut, reading, cancellation);
                if (end != CutEnd.None)
                    return new EndAnswer(end == CutEnd.Expired ? EndStatus.Expired : EndStatus.Cancelled,
                        _state.ReadAcceptedTerminal(), true, NoBlockers(), _lastFault);

                //◆ BoundInference:
                //◆   From:       An End caller that did not take the attempt slot.
                //◆   Warrants:   The pass remains owed. The reply names no writer or other unobserved blocker.
                if (!ownsAttempt)
                {
                    RequestProgressQuietly();
                    return new EndAnswer(EndStatus.Owed, _state.ReadAcceptedTerminal(), true, NoBlockers(), _lastFault);
                }
                blockers = DriveEndingPass(activation, request.Cut, cancellation);
            }
            finally { if (ownsAttempt) _state.EndAttempt(); }
            //◆ Invariant:    Request future progress only after the caller's own pass and while work remains owed.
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
            //◆ Precondition: Release must use this activation's exact accepted terminal identity when one is named.
            //◆ Invariant:    Read the phase before the terminal. A release already observed then has its terminal
            //◆               installed, so the comparison is exact before Released is answered.
            bool released = _state.ReadPhase() == LifecyclePhase.Released;
            if (NamesAnotherTerminal(request))
                return new ReleaseAnswer(ReleaseStatus.Refused, NoBlockers(), _lastFault);
            if (released)
                return new ReleaseAnswer(ReleaseStatus.Released, NoBlockers(), _lastFault,
                    _state.ReadAcceptedTerminal());
            if (!_state.TryBeginAttempt())
            {
                RequestProgressQuietly();
                return new ReleaseAnswer(ReleaseStatus.Owed, NoBlockers(), _lastFault);
            }
            ImmutableArray<ReleaseBlocker> blockers;
            try { blockers = DriveEndingPass(activation, request.Cut, cancellation); }
            finally { _state.EndAttempt(); }
            if (blockers.Length > 0) RequestProgressQuietly();
            //◆ Invariant:    This call's own pass, or another caller's, can install the terminal after the first
            //◆               comparison. Compare again before any answer of this pass.
            if (NamesAnotherTerminal(request))
                return new ReleaseAnswer(ReleaseStatus.Refused, NoBlockers(), _lastFault);
            return new ReleaseAnswer(blockers.Length == 0 ? ReleaseStatus.Released : ReleaseStatus.Owed,
                blockers, _lastFault, blockers.Length == 0 ? _state.ReadAcceptedTerminal() : null);
        }

        //◆ BoundInference:
        //◆   From:       A named identity that differs from the accepted terminal.
        //◆   Warrants:   The request is about another terminal.
        //◆   LeavesOpen: No name, or no accepted terminal yet, establishes no difference.
        private bool NamesAnotherTerminal(AwaitReleaseRequest request)
        {
            if (string.IsNullOrEmpty(request.TerminalIdentity)) return false;
            TerminalSnapshot accepted = _state.ReadAcceptedTerminal();
            return accepted != null && !string.Equals(accepted.Identity, request.TerminalIdentity);
        }

        public RunRetireAnswer Retire(RunRetireRequest request, CancellationToken cancellation)
        {
            MonotonicCut cut = request != null ? request.Cut : OwnEndingCut();
            //◆ Invariant:    An acting activation or ending pass retains its owners until it returns.
            if (!_state.TryBeginAttempt()) return Unfinished(cut, cancellation);
            try { return RetireOwners(cut, cancellation); }
            finally { _state.EndAttempt(); }
        }

        private RunRetireAnswer RetireOwners(MonotonicCut cut, CancellationToken cancellation)
        {
            ActivationSnapshot activation = _state.ReadActivation();
        //◆ Duty:
        //◆   Actor:      Lifecycle retirement.
        //◆   Do:         Join owners without ending an acknowledged unreleased execution. Leave its original deadline
        //◆               and progress activity to drive the ending. A retained unacknowledged proposal has admitted no
        //◆               authored work, so close unused resources and leave any durable activation to the later writer.
            //◆ BoundInference:
            //◆   From:       Channel loss or a retirement request.
            //◆   Warrants:   Channel loss supplies a boundary observation. Retirement asks to join the owners. Neither
            //◆               alone submits End, establishes runner death or binds handoff.
            bool released = _state.ReadPhase() == LifecyclePhase.Released;
            if (_state.IsActivationAcknowledged() && !released) return Unfinished(cut, cancellation);
            bool owed = false;
            RunRetireAnswer deadlineRetired = RetireDeadlineQuietly(cut, cancellation);
            if (deadlineRetired == null || deadlineRetired.Status != RunRetireStatus.Retired) owed = true;
            RunRetireAnswer progressRetired = RetireProgressQuietly(cut, cancellation);
            if (progressRetired == null || progressRetired.Status != RunRetireStatus.Retired) owed = true;
            //◆ Invariant:    Released already established the Capture join, even when Evidence could not close.
            if (!released)
            {
                CaptureAnswer captured = RetireCaptureQuietly(_state.ReadAcceptedTerminal(),
                    _state.ReadAdmissionClosure(), cut, cancellation);
                if (captured == null || captured.Standing != CaptureStanding.Retired) owed = true;
            }
            if (activation != null)
            {
                BrowserRetireAnswer browser = RetireBrowserQuietly(activation, cut, cancellation, false);
                if (browser == null || browser.Status != BrowserRetireStatus.Retired) owed = true;
                RetireOwnedResult processes = RetireProcessesQuietly(activation, cut, cancellation, false);
                if (processes == null || processes.Status != RetireOwnedStatus.Retired) owed = true;
            }
            RecordCloseAnswer closed = CloseRecordQuietly(cut, cancellation);
            if (closed == null || !closed.CommandsClosed || !closed.EvidenceClosed) owed = true;
            if (!owed) return new RunRetireAnswer(RunRetireStatus.Retired);
            return Unfinished(cut, cancellation);
        }

        //◆ BoundInference:
        //◆   From:       Unfinished retirement.
        //◆   Warrants:   Owed on lapse, or Cancelled when withdrawal came before lapse. The owner retains its duty.
        private RunRetireAnswer Unfinished(MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp, _time.GetTimestamp()),
                cancellation.IsCancellationRequested);
            return new RunRetireAnswer(end == CutEnd.Withdrawn
                ? RunRetireStatus.Cancelled : RunRetireStatus.Owed);
        }

        //◆ Invariant:    Drain optional diagnostics outside the attempt slot. An Evidence append cannot block a
        //◆               command. Only an actually observed foreground release returns Released, including on an ending
        //◆               pass.
        public LifecycleAdvanceAnswer AdvanceLifecycle()
        {
            ActivationSnapshot activation = _state.ReadActivation();
            if (activation == null) return new LifecycleAdvanceAnswer(false, false);
            if (_state.ReadPhase() == LifecyclePhase.Released) return new LifecycleAdvanceAnswer(false, true);
            long cursorBefore = _state.ReadDiagnosticsCursor();
            SessionDiagnosticsCoverage coverageBefore = _state.ReadAcknowledgedCoverage();
            bool unknownBefore = _state.IsDiagnosticsUnknownDisclosed();
            bool producerUnestablished;
            //◆ Invariant:    A live observer failure emits no final disclosure because a later poll may succeed.
            DrainSessionDiagnostics(activation, OwnDiagnosticsCut(), CancellationToken.None, false,
                out producerUnestablished);
            if (_state.ReadPhase() == LifecyclePhase.Released)
                return new LifecycleAdvanceAnswer(RecordedDiagnostics(cursorBefore, coverageBefore,
                    unknownBefore), true);
            if (_state.ReadPhase() != LifecyclePhase.Ending)
                return new LifecycleAdvanceAnswer(RecordedDiagnostics(cursorBefore, coverageBefore,
                    unknownBefore), false);
            //◆ Invariant:    An occupied attempt slot skips ending without waiting. Any observed diagnostic progress
            //◆               still counts.
            if (!_state.TryBeginAttempt())
                return new LifecycleAdvanceAnswer(RecordedDiagnostics(cursorBefore, coverageBefore,
                    unknownBefore), false);
            try
            {
                //◆ BoundInference:
                //◆   From:       A smaller blocker set, new diagnostic acknowledgement or observed release.
                //◆   Warrants:   The pass reports progress. Completing an unchanged pass does not count.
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
            //◆ Invariant:    Admission closure bars new commands while already admitted results may still settle.
            if (Ending()) return RefusedCommandWrite(RecordFault.Closed);
            //◆ Invariant:    Settle the exact retained write before the loss drain.
            SettlePendingCommandWrite(cut, cancellation);
            if (_state.ReadPendingCommit() != null) return OwedCommandWrite();
            //◆ Duty:
            //◆   Actor:      Lifecycle.
            //◆   Do:         Drain known attributed losses before new admission. Original fact debt gates admission.
            //◆               Reader-close debt alone allows otherwise admissible work.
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
            //◆ BoundInference:
            //◆   From:       An exact admission probe.
            //◆   Warrants:   A complete absence refuses the prerequisite. An unavailable read keeps the original line
            //◆               facts owed.
            if (pending == null)
                return established ? RefusedCommandWrite(RecordFault.PrerequisiteMissing) : OwedCommandWrite();
            //◆ Invariant:    Pass through the line's supplied attempt identity without fabricating issuance.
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
            //◆ Invariant:    Resubmit retained provider facts without replay or recomputing observations, count or
            //◆               terminal.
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

        //◆ Scope:
        //◆   Covers:     Classifies the line's observed error once into a transient category, using Unexpected for an
        //◆               absent error.
        //◆   Excludes:   Retaining, serializing or rethrowing the error.
        void ILineFactRecording.RememberFault(Exception error, LifecycleFaultStep? step)
        {
            RememberFault(CategoryOf(error), step);
        }

        //◆ Invariant:    Retry the exact occupied payload and frozen decision. A new storage wait cut cannot change
        //◆               observations.
        internal FactWriteStatus SettlePendingCommandWrite(MonotonicCut cut, CancellationToken cancellation)
        {
            //◆ BoundInference:
            //◆   From:       Committed with no occupied slot.
            //◆   Warrants:   No write remains outstanding.
            //◆ BoundInference:
            //◆   From:       Uncertain with another holder.
            //◆   Warrants:   This caller established no write outcome.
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

        //◆ Duty:
        //◆   Actor:      Lifecycle.
        //◆   Do:         Drain the browser boundary ledger and the line's own owed facts before new admission.
        internal OwedLineFacts SettleKnownLossesBeforeAdmit(MonotonicCut cut, CancellationToken cancellation)
        {
            bool accounted = DrainBoundaryLosses(cut, cancellation);
            OwedLineFacts owed = SettleOwedLineFacts(cut, cancellation);
            //◆ Invariant:    Real boundary debt outranks reader-only cleanup. An actual refusal retains its stronger
            //◆               standing.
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

        //◆ Duty:
        //◆   Actor:      Lifecycle.
        //◆   Do:         Read the browser ledger after the acknowledged cursor. Preserve each original sequence, times,
        //◆               exact participant birth, session and closure context. Stop at the first unaccounted loss.
        //◆               Retry unavailable lookups and unaccepted appends before advancing the cursor.
        //◆ BoundInference:
        //◆   From:       A successful attribution lookup with null.
        //◆   Warrants:   The loss can be recorded with unknown command attribution. Ledger order supplies no causal
        //◆               association.
        private bool DrainBoundaryLosses(MonotonicCut cut, CancellationToken cancellation,
            bool requestFootage = true)
        {
            ActivationSnapshot activation = _state.ReadActivation();
            if (activation == null) return true;
            //◆ Invariant:    An occupied write settles before a new observation. Its own acknowledgement moves its
            //◆               boundary cursor.
            if (_state.ReadPendingCommit() != null) return false;
            BrowserBoundaryReading reading = ReadBoundaryQuietly(activation, cut, cancellation);
            if (reading == null || reading.Status != BoundaryReadingStatus.Read) return false;
            if (reading.Losses.IsDefault) return false;
            for (int index = 0; index < reading.Losses.Length; index++)
            {
                BrowserLoss loss = reading.Losses[index];
                if (loss == null) return false;
                CommandReference attributed;
                //◆ BoundInference:
                //◆   From:       An attribution lookup throw.
                //◆   Warrants:   The call is unavailable and counted. That loss remains owed without an append.
                if (!TryAttributedCommand(loss.Sequence, out attributed)) return false;
                LifecycleFact observed = ObservedLossFact(activation, loss, attributed);
                //◆ Invariant:    A footage request names the exact loss before its append. The window identifies the
                //◆               fact and needs no command association. The final reconciliation requests no footage.
                if (requestFootage) RecordExecutionBoundaryQuietly(observed, cut, cancellation);
                FactWriteAnswer written = CommitFact(PendingCommandKind.Lifecycle, null, observed, null, null,
                    observed, loss.Sequence, cut, cancellation);
                if (written == null || !Accepted(written.Status)) return false;
            }
            return true;
        }

        //◆ BoundInference:
        //◆   From:       A browser loss fact.
        //◆   Warrants:   It records the producer’s boundary and closure context. Null command means attribution is
        //◆               unestablished. The row carries no inferred effect, owner-caused closure or later cause.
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

        //◆ Invariant:    Keep Chrome control disconnection, Chrome member exit and page stop distinct. Carry the
        //◆               producer's exact birth identity and context.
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

        //◆ BoundInference:
        //◆   From:       A changed cursor, acknowledged coverage memo or accepted unknown gap.
        //◆   Warrants:   Diagnostic acknowledgement advanced since the snapshot. An unchanged pull or unaccepted
        //◆               proposal does not count.
        private bool RecordedDiagnostics(long cursorBefore, SessionDiagnosticsCoverage coverageBefore,
            bool unknownBefore)
        {
            if (_state.ReadDiagnosticsCursor() != cursorBefore) return true;
            if (!ReferenceEquals(_state.ReadAcknowledgedCoverage(), coverageBefore)) return true;
            return _state.IsDiagnosticsUnknownDisclosed() != unknownBefore;
        }

        //◆ Duty:
        //◆   Actor:      Lifecycle.
        //◆   Do:         Carry retained browser console and page-error events into Evidence in exact acknowledged
        //◆               batches. Settle the original row before reading anew and advance producer acknowledgement only
        //◆               over durable events. Report whole-prefix drain only after coverage is durable.
        //◆ BoundInference:
        //◆   From:       An unestablished observer read.
        //◆   Warrants:   The producer’s ledger is unavailable. Only the final drain discloses the unknown as a gap.
        //◆   LeavesOpen: The presence, extent or cause of missing events.
        private bool DrainSessionDiagnostics(ActivationSnapshot activation, MonotonicCut cut,
            CancellationToken cancellation, bool finalDisclosure, out bool producerUnestablished)
        {
            producerUnestablished = false;
            if (activation == null || activation.Binding == null) return true;
            if (!_state.TryBeginDiagnostics()) return false;
            try
            {
                if (_state.ReadPhase() == LifecyclePhase.Released) return true;
                if (_captureFacts.IsEvidenceEndUnestablished()) return false;
                PendingSessionDiagnostics retained = _state.ReadPendingDiagnostics();
                if (retained != null)
                {
                    SubmitRetainedDiagnostics(retained, cut, cancellation);
                    if (_state.ReadPendingDiagnostics() != null) return false;
                }
                //◆ Invariant:    Drain several contiguous session prefixes per pass within the fixed work bound. An
                //◆               unprocessed suffix remains owed.
                for (int batches = 0; batches < DiagnosticsBatchesPerPass; batches++)
                {
                    SessionDiagnosticsReading reading = ReadSessionDiagnosticsQuietly(activation, cut,
                        cancellation);
                    //◆ BoundInference:
                    //◆   From:       An unavailable, expired, withdrawn or defaulted reading.
                    //◆   Warrants:   No producer ledger or coverage was established.
                    if (reading == null || reading.Status != SessionDiagnosticsReadingStatus.Read
                        || reading.Events.IsDefault)
                    {
                        producerUnestablished = true;
                        //◆ Invariant:    A final unknown reading becomes one durable gap without inferring lost events.
                        if (finalDisclosure) return CarryUnknownCollection(activation, reading, cut, cancellation);
                        return false;
                    }
                    SessionDiagnosticsCoverage coverage = CoverageOf(reading);
                    if (reading.Events.Length == 0)
                    {
                        //◆ Invariant:    Record the first coverage, even exact zero with no acting callbacks.
                        //◆               Thereafter skip only unchanged coverage.
                        if (_state.HasAcknowledgedCoverage()
                            && coverage.Matches(_state.ReadAcknowledgedCoverage()))
                            return true;
                        return CarryCoverageOnly(activation, coverage, cut, cancellation);
                    }
                    PendingSessionDiagnostics batch = ContiguousSessionBatch(activation, reading, coverage);
                    if (batch == null) return false;
                    if (!_state.RetainPendingDiagnostics(batch)) return false;
                    SubmitRetainedDiagnostics(batch, cut, cancellation);
                    if (_state.ReadPendingDiagnostics() != null) return false;
                }
                return false;
            }
            finally { _state.EndDiagnostics(); }
        }

        //◆ BoundInference:
        //◆   From:       A coverage-only row.
        //◆   Warrants:   Observer-wide coverage with no event, session or time. It acknowledges no span and cannot
        //◆               advance the event cursor.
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

        //◆ BoundInference:
        //◆   From:       The gap for an unestablished diagnostics read.
        //◆   Warrants:   It records unknown extent without a lost-event count, command or window. Acceptance discharges
        //◆               this unknown for Record close.
        //◆   LeavesOpen: Whether the obligation went unmet.
        private bool CarryUnknownCollection(ActivationSnapshot activation, SessionDiagnosticsReading reading,
            MonotonicCut cut, CancellationToken cancellation)
        {
            if (_state.IsDiagnosticsUnknownDisclosed()) return true;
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
                //◆ Invariant:    Keep only the actual failure observation, absent when the clock did not answer.
                observedAt != null ? observedAt.Observed : null);
            if (!_state.RetainPendingDiagnostics(new PendingSessionDiagnostics(gap))) return false;
            SubmitRetainedDiagnostics(_state.ReadPendingDiagnostics(), cut, cancellation);
            return _state.ReadPendingDiagnostics() == null;
        }

        //◆ Precondition: Take the per-run BrowserDiagnostics requirement only from the frozen activation policy. A gap
        //◆               with no declared matching obligation remains observable but cannot raise completeness.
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

        //◆ Invariant:    Preserve the observer's own coverage verbatim. Never add running totals across readings or
        //◆               attribute the live gauge to one session.
        private static SessionDiagnosticsCoverage CoverageOf(SessionDiagnosticsReading reading)
        {
            return new SessionDiagnosticsCoverage(reading.Collection, reading.Received, reading.Dropped,
                reading.DroppedBytes, reading.CountsExact, reading.CallbacksActing);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the maximal contiguous prefix of the first event's exact session.
        //◇   Because:    One row can name one session. Skipping an intervening session while acknowledging a later
        //◇               sequence would drop its event.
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
                //◆ Invariant:    Carry original kind, text, omissions and receipt. Preserve absent receipt time.
                carried[index] = new ResultDiagnostic(each.Kind, each.Message, each.OmittedBytes, each.Observed);
            }
            long last = reading.Events[length - 1].Sequence;
            //◆ Invariant:    Use the exact producer sequence span as the batch retry identity without a new event
            //◆               identity.
            string identity = LifecycleFactIdentity.OfSessionDiagnosticsRange(activation.Binding.ExecutionId,
                reading.Events[0].Sequence, last);
            //◆ Invariant:    The batch uses the first event's receipt. Preserve the producer's collection standing and
            //◆               observer-wide coverage alongside the session events without adding counters across rows.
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

        //◆ Invariant:    A throwing append leaves the exact batch retained and counts as a lifecycle fault.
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
            //◆ Invariant:    Only acceptance of this exact row advances the cursor or coverage memo.
            _state.ConfirmPendingDiagnostics(pending, written, CarriedCoverageOf(pending));
        }

        //◆ Invariant:    Take acknowledged coverage from the retained payload rather than a later observer read.
        private static SessionDiagnosticsCoverage CarriedCoverageOf(PendingSessionDiagnostics pending)
        {
            UnassignedDiagnostics payload = pending.Payload;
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

        //◆ Invariant:    A named probe matches exact execution, AdmissionId and sequence in a complete prefix. Unread
        //◆               or partial is unavailable, and no command history is cached.
        internal NamedCommandProbe ReadNamedCommand(CommandReference command, MonotonicCut cut,
            CancellationToken cancellation)
        {
            ActivationSnapshot activation = _state.ReadActivation();
            if (command == null || activation == null)
                return new NamedCommandProbe(RecordReadStatus.Unavailable, null);
            OutcomeCommand selected;
            RecordReadStatus read = ScanAcceptedCommands(activation, command, cut, cancellation, out selected);
            if (read != RecordReadStatus.Read) return new NamedCommandProbe(read, null);
            return new NamedCommandProbe(selected != null ? RecordReadStatus.Read : RecordReadStatus.Absent,
                selected);
        }

        //◆ Invariant:    A forward scan must establish the complete authenticated prefix. Any incomplete acquisition or
        //◆               page leaves the answer unavailable.
        private RecordReadStatus ScanAcceptedCommands(ActivationSnapshot activation, CommandReference command,
            MonotonicCut cut, CancellationToken cancellation, out OutcomeCommand selected)
        {
            selected = null;
            //◆ Precondition: Open no new reader while this owner holds one with an unestablished close.
            if (!_state.TryClaimReader()) return RecordReadStatus.Unavailable;
            ActivationRead header = _read.ReadActivation(_root, activation.Binding, cut, cancellation);
            if (header == null || header.Status != RecordReadStatus.Read || header.Commands == null)
            {
                _state.ReleaseUnusedReaderClaim();
                return header == null ? RecordReadStatus.Unavailable : header.Status;
            }
            ICommandFactReader reader;
            RecordReadStatus opened = _read.OpenCommands(_root, header.Commands, out reader, cut, cancellation);
            //◆ Invariant:    Any returned reader is retained and closed regardless of its acquisition status.
            if (reader != null) _state.RetainOutstandingReader(reader);
            if (opened != RecordReadStatus.Read)
            {
                if (reader == null) _state.ReleaseUnusedReaderClaim();
                else CloseOutstandingReader(cut, cancellation);
                return opened;
            }
            //◆ BoundInference:
            //◆   From:       Read with no returned reader.
            //◆   Warrants:   The prefix is unavailable. The answer establishes neither a complete empty read nor
            //◆               command absence.
            if (reader == null)
            {
                _state.ReleaseUnusedReaderClaim();
                return RecordReadStatus.Unavailable;
            }
            try
            {
                OutcomeCommand found = null;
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
                            CommandFact fact = page.Facts[index].Command;
                            if (command != null && fact != null && fact.Admission != null
                                && SameCommand(fact.Admission.Reference, command))
                                found = _outcomes.ProjectAccepted(fact);
                        }
                    complete = page.Status == RecordReadStatus.End;
                }
                selected = found;
                return RecordReadStatus.Read;
            }
            finally { CloseOutstandingReader(cut, cancellation); }
        }

        //◆ Duty:
        //◆   Actor:      Lifecycle.
        //◆   Do:         Re-drive the exact reader's close in ending passes until its own Retired. Retain custody
        //◆               across all other replies and throws, with foreground release still owed.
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

        //◆ Invariant:    A newer accepted terminal forces returned control to Stop without changing the cached command
        //◆               payload, count or observations.
        internal LineAnswer PresentCurrentTerminal(LineAnswer semanticAnswer)
        {
            if (semanticAnswer == null) return null;
            TerminalSnapshot terminal = _state.ReadAcceptedTerminal();
            if (terminal == null) return semanticAnswer;
            return new LineAnswer(semanticAnswer.Status, semanticAnswer.Message, ContinuationKind.Stop, terminal,
                TerminalPersistence.Durable, semanticAnswer.ObservedValue);
        }

        //◆ Invariant:    An acknowledged same-instance retry returns Existing. While admission is open, retry the
        //◆               pending exact proposal without rereading policy, restarting capture or extending the deadline.
        private RunActivationStatus ConfirmRetainedActivation(ActivationSnapshot retained, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (_state.IsActivationAcknowledged()) return RunActivationStatus.Existing;
            //◆ Invariant:    A pending proposal can be confirmed only while its admission remains open. Unknown
            //◆               acknowledgement by itself does not close admission.
            if (_state.ReadPhase() != LifecyclePhase.Admitting) return RunActivationStatus.Unavailable;
            PendingCommandCommit pending = _state.ReadPendingCommit();
            bool accepted;
            if (pending != null && pending.Kind == PendingCommandKind.Activation)
                accepted = Accepted(SettlePendingCommandWrite(cut, cancellation));
            else if (pending != null)
                accepted = false;
            else
            {
                //◆ Invariant:    With no occupied write, submit the original retained proposal.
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
            //◆ Precondition: Only the same committed activation can confirm this instance's retained original.
            if (reopened != null && reopened.Status == RecordOpenStatus.Opened && reopened.Activation != null
                && SameActivationIdentity(retained, reopened.Activation))
            {
                AcknowledgeAndBeginProgress(retained, cut, cancellation);
                return RunActivationStatus.Existing;
            }
            return RunActivationStatus.Uncertain;
        }

        //◆ Duty:
        //◆   Actor:      Lifecycle.
        //◆   Do:         On any acknowledgement path, request the first autonomous pass without waiting for I/O. Begin
        //◆               diagnostics in the live phase so acknowledgement can renew the producer's retention budget
        //◆               before overflow.
        private void AcknowledgeAndBeginProgress(ActivationSnapshot activation, MonotonicCut cut,
            CancellationToken cancellation)
        {
            _state.AcknowledgeActivation();
            MonotonicCut? executionCut = LiveExecutionCut();
            if (executionCut.HasValue && _state.ReadPhase() == LifecyclePhase.Admitting)
                StartCaptureQuietly(activation, executionCut.Value, cut, cancellation);
            RequestProgressQuietly();
        }

        //◆ Invariant:    A different invocation or changed canonical meaning conflicts.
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
            //◆ Invariant:    Persist ReceiptTick in its actual 100 ns clock domain and the original duration. Keep the
            //◆               raw timestamp process-local in the live cut.
            DeadlineCoordinates deadline = new DeadlineCoordinates(reading.Observed.ReceiptTick,
                reading.Observed.ClockDomain, settings.ExecutionDuration);
            FrozenPolicyResolution policy = ResolvePolicyQuietly(request.Cut, cancellation);
            OwnedMembers members = ReadMembersQuietly(ScopeOf(binding));
            ParticipantIdentity host = members != null ? HostIdentity(members.Self) : null;
            return new ActivationSnapshot(binding, request.InvocationId, request.ExternalReferences, settings,
                policy, deadline, host, RunnerIdentity(request.Runner), reading.Observed, 0,
                MeaningDigestOf(request, settings));
        }

        //◆ Invariant:    Use the one commit slot to pair each proposal with the accepted summary it folds. A losing
        //◆               producer retains its original fact.
        private CommandWriteAnswer CommitCommand(PendingCommandKind kind, CommandAdmission admission,
            CommandReference command, string attemptId, ObjectiveResult result, UncertaintyKind uncertainty,
            CommandObservations observations, OutcomeCommand pendingCommand, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (!_state.TryBeginCommit()) return OwedCommandWrite();
            try
            {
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

        //◆ Invariant:    Retain the exact payload with its one outcome decision. Only an outcome-bearing pending cause
        //◆               can propose a terminal.
        private bool DrainRunnerLoss(MonotonicCut cut, CancellationToken cancellation)
        {
            while (_state.ReadOwedRunnerLoss() is LifecycleFact loss)
            {
                bool corroborating = loss.Kind == LifecycleFactKind.Participant;
                if (corroborating) RevokeFailureTailForLoss();
                else RecordExecutionBoundaryQuietly(loss, cut, cancellation);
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
                if (_state.ReadPendingCommit() != null)
                    return new FactWriteAnswer(FactWriteStatus.Uncertain, RecordFault.Busy, null);
                if (runnerLoss && !ReferenceEquals(_state.ReadOwedRunnerLoss(), lifecycle)) return null;
                //◆ Invariant:    Before terminal acceptance, an unestablished attributed probe keeps its cause owed.
                //◆               After acceptance, a new fact needs no outcome proposal or command probe. A held
                //◆               write settles separately with its original decision unchanged.
                ExecutionDecision decision = null;
                if (kind == PendingCommandKind.Lifecycle && _state.ReadAcceptedTerminal() == null
                    && (!runnerLoss || lifecycle.Kind != LifecycleFactKind.Participant))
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
            //◆ Invariant:    The policy projects accepted command meaning and standing only latches the immutable
            //◆               projection.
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

        //◆ Invariant:    The outcome rule receives the accepted summary, frozen soft maximum and prior accepted state
        //◆               for the exact command. An attributed pending cause selects its exact command and session-end
        //◆               context. Otherwise select the final admitted command and its own succeeded end. Unestablished
        //◆               exact cause stays owed.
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

        //◆ Invariant:    Prefer the exact durable command state for an attributed cause. If unavailable, only already
        //◆               accepted local state for that same command can stand in.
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

        //◆ Invariant:    The last accepted command names the admitted sequence frontier. Only unresolved local state
        //◆               needs an exact durable probe.
        private OutcomeCommand SelectedFinalCommand(OutcomeCommand lastAccepted, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (lastAccepted == null || lastAccepted.Stage != CommandStage.Uncertain) return lastAccepted;
            NamedCommandProbe probe = ProbeNamedCommandQuietly(lastAccepted.Command, cut, cancellation);
            //◆ BoundInference:
            //◆   From:       An unread or partial named probe.
            //◆   Warrants:   Retain local uncertainty. The probe cannot establish absence or replace the local command
            //◆               standing.
            return probe != null && probe.Status == RecordReadStatus.Read && probe.Command != null
                ? probe.Command : lastAccepted;
        }

        //◆ Duty:
        //◆   Actor:      Lifecycle.
        //◆   Do:         Latch the first admission cutoff, request source stops before browser intervention and retain
        //◆               the original ending cause. Later closes cannot restamp the cutoff or replace an elected cause.
        //◆ Invariant:    Only the close that actually performed the latch offers the runner's timeout answer, so one
        //◆               lapse is reported once however it is discovered. Every End reaches this and the retained
        //◆               cut stays lapsed once it has lapsed, so an ungated offer would repeat on every later End.
        private void CloseAdmissionAndStopSources(ActivationSnapshot activation, MonotonicCut cut,
            CancellationToken cancellation, bool permitFailureTail = false, LifecycleFact runnerExit = null)
        {
            ClockReading reading = ReadClockQuietly();
            ObservationTime observed = reading?.Observed ?? runnerExit?.Observed;
            MonotonicCut? retainedCut = LiveExecutionCut();
            bool lapsed = retainedCut.HasValue && (reading != null || runnerExit != null)
                && retainedCut.Value.Lapsed(reading != null ? ElapsedTo(retainedCut.Value, reading)
                    : _time.GetElapsedTime(retainedCut.Value.EntryTimestamp));
            LifecycleFact cause = null;
            if (observed != null)
                cause = runnerExit != null && !lapsed
                    ? RunnerLostCause(activation, runnerExit, observed)
                    : EndingCause(activation, lapsed, observed);
            bool firstClose = _state.CloseAdmission(observed, cause);
            if (runnerExit != null && !firstClose) return;
            ObservationTime cutoff = _state.ReadAdmissionClosure();
            bool configuredTail = HasFailureTail(activation);
            bool holdTail = configuredTail && permitFailureTail && firstClose && !lapsed && cutoff != null
                && retainedCut.HasValue && LiveFailureTailOffer(cut, retainedCut.Value, cancellation);
            StopCaptureSourcesQuietly(configuredTail ? observed ?? cutoff : cutoff, holdTail);
            BrowserInterveneAnswer intervened = InterveneQuietly(activation, cut, cancellation);
            _state.RetainEndingResponsePolicy(intervened?.ResponsePolicy);
            RequestDeadlineStopQuietly();
            if (lapsed && firstClose) AnswerRunnerTimeout(activation, intervened, cutoff);
        }

        //◆ Invariant:    A wake follows an actual lapse of the original cut. End independently reads that same cut. The
        //◆               deadline requests an autonomous pass because it runs no caller pass of its own.
        private void LapseDeadline()
        {
            ActivationSnapshot activation = _state.ReadActivation();
            MonotonicCut? retainedCut = LiveExecutionCut();
            if (activation == null || !retainedCut.HasValue) return;
            CloseAdmissionAndStopSources(activation, retainedCut.Value, CancellationToken.None);
            RequestProgressQuietly();
        }

        //◆ Duty:
        //◆   Actor:      Lifecycle.
        //◆   Do:         Send the runner's timeout answer without waiting on blocked dispatch or record I/O. Report
        //◆               only terminal durability actually known at that instant.
        //◆               Interpret the stop result under ScriptStopAnswer in Value.Data___RunControl.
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
                    ? TerminalDeliveryStanding.Undeliverable : TerminalDeliveryStanding.None);
            }
            catch (Exception error) { RememberFault(CategoryOf(error), LifecycleFaultStep.Delivery); }
        }

        //◆ Duty:
        //◆   Actor:      Lifecycle ending.
        //◆   Do:         Settle retained and owed line facts before normal terminal election. Record late boundary
        //◆               observations and join foreground owners before sealing and binding finite handoff. Kick owed
        //◆               work and close the record last. Never wait for background encoding, finalization or
        //◆               publication.
        private ImmutableArray<ReleaseBlocker> DriveEndingPass(ActivationSnapshot activation, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (_state.ReadPhase() == LifecyclePhase.Released) return NoBlockers();
            int faultsBefore = _state.ReadFaultGeneration();
            bool writersOwed = false;
            bool terminalOwed = false;
            bool lineFactsOwed = false;
            bool lineFactRefused = false;

            //◆ Invariant:    Re-drive an outstanding reader close before release. The record cannot close while that
            //◆               reader is held.
            bool readerOwed = !CloseOutstandingReader(cut, cancellation);

            SettlePendingCommandWrite(cut, cancellation);
            if (_state.ReadPendingCommit() != null) writersOwed = true;

            OwedLineFacts owed = SettleOwedLineFacts(cut, cancellation);
            lineFactsOwed = owed == OwedLineFacts.Owed;
            lineFactRefused = owed == OwedLineFacts.Refused || owed == OwedLineFacts.RefusedParticipantOnly;
            //◆ BoundInference:
            //◆   From:       Line reader-only debt.
            //◆   Warrants:   RecordCloseOwed without unsettled line facts.
            if (owed == OwedLineFacts.ReaderOwed) readerOwed = true;

            if (_state.ReadPendingCommit() != null) writersOwed = true;

            if (_state.ReadAcceptedTerminal() == null)
            {
                LifecycleFact cause = EnsureEndingCause(activation, cut, cancellation);
                if (cause != null && !writersOwed
                    && (cause.Kind != LifecycleFactKind.NormalEnd || !lineFactsOwed))
                {
                    //◆ Invariant:    Ask for the original cause's evidence window after nonblocking stop and before
                    //◆               append or capture retirement. An unestablished election with no retained write may
                    //◆               ask again. A retained unknown append must settle before another ask.
                    RecordExecutionBoundaryQuietly(cause, cut, cancellation);
                    CommitFact(PendingCommandKind.Lifecycle, null, cause, null, null,
                        cause, 0, cut, cancellation);
                    if (_state.ReadPendingCommit() != null) writersOwed = true;
                }
                terminalOwed = _state.ReadAcceptedTerminal() == null;
            }

            //◆ Invariant:    Keep owed line facts, attempted boundary debt and retained writer debt separate. An
            //◆               occupied write defers boundary drain without assigning the browser a blocker that this
            //◆               pass did not observe.
            if (!writersOwed && !DrainRunnerLoss(cut, cancellation)) writersOwed = true;
            bool boundaryOwed = false;
            if (!writersOwed) boundaryOwed = !DrainBoundaryLosses(cut, cancellation);
            TerminalSnapshot terminal = _state.ReadAcceptedTerminal();
            ObservationTime cutoff = _state.ReadAdmissionClosure();
            bool configuredTail = HasFailureTail(activation);
            ObservationTime frameDecisionObserved = configuredTail ? CurrentCaptureCutoff() : null;
            CaptureAnswer captured = RetireCaptureQuietly(terminal, cutoff, cut, cancellation, frameDecisionObserved);
            //◆ Duty:
            //◆   When:       Capture positively reports its bounded failure tail still due.
            //◆   Actor:      Lifecycle ending.
            //◆   Do:         Leave browser, owned processes and final diagnostics open for the next progress pass.
            bool finishingTail = configuredTail && captured != null
                && captured.Standing == CaptureStanding.FinishingFailureTail;
            bool captureOwed = captured == null || captured.Standing != CaptureStanding.Retired;
            bool captureJoinedWithoutClosure = captured != null && captured.Standing == CaptureStanding.Degraded
                && captured.Fault == RecordFault.Unestablished && captured.Closure == null;
            bool browserOwed = boundaryOwed;
            bool cleanupNotObserved = false;
            bool diagnosticsOwed = _state.ReadPendingDiagnostics() != null;
            if (!finishingTail)
            {
                if (configuredTail && captureOwed) StopCaptureSourcesQuietly(frameDecisionObserved ?? cutoff);
                //◆ Invariant:    Only this ending call takes the early arm: an eligible browser and an accepted stop
                //◆               of the scope's exact Job clear their blockers. Release then leaves Chrome's exit,
                //◆               browser profile disposition and launch retirement unestablished.
                BrowserRetireAnswer browser = RetireBrowserQuietly(activation, cut, cancellation, true);
                browserOwed |= browser == null || !(browser.Status == BrowserRetireStatus.Retired || browser.ReleaseEligible);
                RetireOwnedResult processes = RetireProcessesQuietly(activation, cut, cancellation, true);
                cleanupNotObserved = processes == null
                    || !(processes.Status == RetireOwnedStatus.Retired || processes.StopAccepted);

                //◆ Duty:
                //◆   Actor:      Lifecycle ending.
                //◆   Do:         After attempting browser retirement, drain diagnostics before any seal. Keep the
                //◆               same cursor and acknowledgement rules. Carry acting or interrupted coverage and
                //◆               disclose an unestablished final reading as a gap.
                bool producerUnestablished;
                bool diagnosticsDrained = DrainSessionDiagnostics(activation, OwnDiagnosticsCut(cut), cancellation,
                    true, out producerUnestablished);
                //◆ Invariant:    Retained or undrained diagnostics block sealing. An unknown read whose gap landed
                //◆               does not.
                diagnosticsOwed = _state.ReadPendingDiagnostics() != null
                    || (!diagnosticsDrained && !producerUnestablished);
            }

            bool observeEvidenceFailure = (!captureOwed || captureJoinedWithoutClosure)
                && _captureFacts.IsEvidenceEndUnestablished();
            bool ownsDiagnostics = observeEvidenceFailure && _state.TryBeginDiagnostics();
            try
            {
                bool evidenceEndUnestablished = ownsDiagnostics && _captureFacts.IsEvidenceEndUnestablished();
                if (observeEvidenceFailure)
                {
                    //◆ Invariant:    A permanent Evidence fault replaces retained diagnostics with a handoff fault
                    //◆               only while no diagnostics call can still act. No cursor is acknowledged.
                    diagnosticsOwed = !evidenceEndUnestablished;
                    if (evidenceEndUnestablished) captureOwed = false;
                }

                bool handoffOwed = true;
                if (_state.ReadOutstandingReader() != null) readerOwed = true;
                //◆ Invariant:    Propose sealing only after foreground joins. The retry keeps their observed standing.
                bool readyToSeal = terminal != null && !writersOwed && !readerOwed && !captureOwed && !browserOwed
                    && !cleanupNotObserved && !diagnosticsOwed && !lineFactsOwed && !lineFactRefused;
                //◆ Invariant:    Reconcile retained losses after retirement attempts and final diagnostics, with no
                //◆               footage request. Only acknowledged facts advance the boundary cursor. This read's
                //◆               acknowledged cursor bounds reconciliation; a later receipt remains outside the seal.
                if (readyToSeal && !writersOwed && !DrainBoundaryLosses(cut, cancellation, false))
                {
                    browserOwed = true;
                    if (_state.ReadPendingCommit() != null) writersOwed = true;
                    readyToSeal = false;
                }
                if (readyToSeal && !_state.TryCloseRunnerLossAdmission()) writersOwed = true;
                if (readyToSeal && !writersOwed)
                {
                    FactWriteAnswer closedRecording = CommitFact(PendingCommandKind.RecordingClosed, null, null,
                        SealedRecording(activation, terminal, cutoff), null, null, 0, cut, cancellation);
                    bool recordingSealed = closedRecording != null && Accepted(closedRecording.Status);
                    if (_state.ReadPendingCommit() != null) writersOwed = true;
                    if (recordingSealed && !writersOwed)
                    {
                        //◆ Invariant:    An accepted handoff fixes the payload before the next Record close attempt.
                        if (!_state.IsHandoffAcknowledged())
                        {
                            CommitFact(PendingCommandKind.Handoff, null, null, null,
                                BoundHandoff(activation, terminal, captured, evidenceEndUnestablished), null, 0, cut,
                                cancellation);
                            if (_state.ReadPendingCommit() != null) writersOwed = true;
                        }
                        handoffOwed = !_state.IsHandoffAcknowledged();
                    }
                    if (!handoffOwed && !writersOwed)
                    {
                        bool closeEligible = _state.ReadFaultGeneration() == faultsBefore;
                        KickOwedWorkQuietly(activation.Binding, FrozenWorkerIdleBound(activation));
                        //◆ Duty:
                        //◆   Actor:      Lifecycle ending.
                        //◆   Do:         Keep every pre-kick fault blocking. The optional kick's failure remains
                        //◆               visible but cannot veto close of the already accepted handoff.
                        if (closeEligible)
                        {
                            RecordCloseAnswer closed = CloseRecordQuietly(cut, cancellation);
                            if (closed != null && closed.CommandsClosed && closed.EvidenceClosed)
                            {
                                _lastEndingBlockers = 0;
                                _state.EnterReleased();
                                return NoBlockers();
                            }
                        }
                    }
                }

                bool lifecycleFault = _state.ReadFaultGeneration() != faultsBefore;
                int count = 1 + Counted(captureOwed) + Counted(browserOwed) + Counted(cleanupNotObserved)
                    + Counted(writersOwed) + Counted(handoffOwed) + Counted(terminalOwed)
                    + Counted(lineFactsOwed) + Counted(lineFactRefused) + Counted(lifecycleFault);
                ReleaseBlocker[] found = new ReleaseBlocker[count];
                int at = 0;
                if (captureOwed) found[at++] = ReleaseBlocker.CaptureOwed;
                if (browserOwed) found[at++] = ReleaseBlocker.BrowserOwed;
                if (cleanupNotObserved) found[at++] = ReleaseBlocker.CleanupNotObserved;
                if (writersOwed) found[at++] = ReleaseBlocker.WritersOwed;
                if (handoffOwed) found[at++] = ReleaseBlocker.HandoffOwed;
                found[at++] = ReleaseBlocker.RecordCloseOwed;
                if (terminalOwed) found[at++] = ReleaseBlocker.TerminalOwed;
                if (lineFactsOwed) found[at++] = ReleaseBlocker.LineFactsOwed;
                if (lineFactRefused) found[at++] = ReleaseBlocker.LineFactRefused;
                if (lifecycleFault) found[at++] = ReleaseBlocker.LifecycleFault;
                _lastEndingBlockers = count;
                return ImmutableArray.Create(found);
            }
            finally { if (ownsDiagnostics) _state.EndDiagnostics(); }
        }

        private LifecycleFact EnsureEndingCause(ActivationSnapshot activation, MonotonicCut cut,
            CancellationToken cancellation)
        {
            LifecycleFact cause = _state.ReadEndingCause();
            if (cause == null)
            {
                ClockReading reading = ReadClockQuietly();
                MonotonicCut? retainedCut = LiveExecutionCut();
                if (reading == null || reading.Observed == null || !retainedCut.HasValue) return null;
                MonotonicCut executionCut = retainedCut.Value;
                _state.RetainEndingCause(EndingCause(activation, executionCut.Lapsed(ElapsedTo(executionCut, reading)),
                    reading.Observed));
                cause = _state.ReadEndingCause();
            }
            if (cause.Kind != LifecycleFactKind.NormalEnd) return cause;
            LifecycleFact offered = _state.ReadOfferedEndingCause();
            if (offered != null) return offered;
            ResponsePolicyClosure policy = _state.ReadEndingResponsePolicy();
            if (policy == null)
            {
                _state.RetainEndingResponsePolicy(InterveneQuietly(activation, cut, cancellation)?.ResponsePolicy);
                policy = _state.ReadEndingResponsePolicy();
            }
            if (policy == null) return null;
            _state.RetainOfferedEndingCause(ResponsePolicyEnding.Bind(cause, policy, activation.Binding.ExecutionId));
            return _state.ReadOfferedEndingCause();
        }

        //◆ Invariant:    Deadline and NormalEnd remain distinct causes. The pure outcome rule elects the terminal.
        private static LifecycleFact EndingCause(ActivationSnapshot activation, bool lapsed, ObservationTime observed)
        {
            LifecycleFactKind kind = lapsed ? LifecycleFactKind.Deadline : LifecycleFactKind.NormalEnd;
            return new LifecycleFact(
                LifecycleFactIdentity.OfPurpose(activation.Binding.ActivationId, lapsed ? "deadline" : "normal-end"),
                kind, BoundaryKind.None, BoundaryObservationKind.None, ObservedEffect.None,
                TerminalDeliveryStanding.None, null, activation.Host, null, observed, observed, observed,
                OwnClosureScope.Execution, null, null, 0);
        }

        //◆ Invariant:    The disconnected-channel fact owns its footage request. This fact names the owner's ending.
        private static LifecycleFact RunnerLostCause(ActivationSnapshot activation, LifecycleFact exit,
            ObservationTime cutoff)
        {
            return new LifecycleFact(LifecycleFactIdentity.OfPurpose(activation.Binding.ActivationId, "runner-lost"),
                LifecycleFactKind.RunnerLost, BoundaryKind.Runner, BoundaryObservationKind.None, ObservedEffect.None,
                TerminalDeliveryStanding.None, "runner", exit.Participant, null, exit.Observed, exit.Source, cutoff,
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
            //◆ Invariant:    Keep the exact birth and source. The observation establishes neither command attribution
            //◆               nor causality from order.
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

        //◆ BoundInference:
        //◆   From:       The bound handoff.
        //◆   Warrants:   It records observed foreground joins, original host and capture closure. It discloses an
        //◆               unestablished capture end, or else leaves the Evidence selection to Record.
        //◆   LeavesOpen: Background completion and publication. After the ending call's early arm, also Chrome's exit,
        //◆               browser profile disposition and launch retirement.
        private HandoffFact BoundHandoff(ActivationSnapshot activation, TerminalSnapshot terminal,
            CaptureAnswer captured, bool evidenceEndUnestablished)
        {
            return new HandoffFact(
                LifecycleFactIdentity.OfPurpose(activation.Binding.ActivationId, "handoff"),
                terminal.Basis,
                ObservedEffect.Observed,
                _state.ReadDeliveryStanding(),
                !evidenceEndUnestablished && captured != null ? captured.Closure : null,
                null,
                evidenceEndUnestablished ? RecordFault.Unestablished : RecordFault.None,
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

        //◆ Invariant:    Use the exact accepted admission's frozen intent and classification. Complete absence refuses
        //◆               the prerequisite. An unavailable probe keeps it owed. Never infer meaning from authored text
        //◆               or missing issuance.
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

        //◆ Invariant:    Use only this instance's live cut from its original proposal. Persisted coordinates, UTC and a
        //◆               fabricated zero cannot stand in for that process-local origin.
        private MonotonicCut? LiveExecutionCut()
        { return _state.ReadLiveExecutionCut(); }

        private TimeSpan ElapsedTo(MonotonicCut cut, ClockReading reading)
        { return _time.GetElapsedTime(cut.EntryTimestamp, reading.Timestamp); }

        private CutEnd EndOf(MonotonicCut cut, ClockReading reading, CancellationToken cancellation)
        { return cut.End(ElapsedTo(cut, reading), cancellation.IsCancellationRequested); }

        private MonotonicCut OwnEndingCut()
        { return new MonotonicCut(_time.GetTimestamp(), EndingPassBudget); }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a fresh bounded cut for the optional diagnostic pull.
        //◇   Because:    An optional append cannot borrow the remaining live execution duration.
        private MonotonicCut OwnDiagnosticsCut()
        { return new MonotonicCut(_time.GetTimestamp(), DiagnosticsPassBudget); }

        private MonotonicCut OwnDiagnosticsCut(MonotonicCut caller)
        {
            long now = _time.GetTimestamp();
            TimeSpan remaining = caller.Remaining(_time.GetElapsedTime(caller.EntryTimestamp, now));
            return new MonotonicCut(now, remaining < DiagnosticsPassBudget ? remaining : DiagnosticsPassBudget);
        }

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

        //◆ Invariant:    Present the refusal as a stable line message. Closed admission reports terminal standing
        //◆               separately from invalid input.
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

        //◆ BoundInference:
        //◆   From:       An unsettled or losing writer.
        //◆   Warrants:   Owed without a new fact or terminal. The original producer retains its values.
        private CommandWriteAnswer OwedCommandWrite()
        {
            return new CommandWriteAnswer(new FactWriteAnswer(FactWriteStatus.Uncertain, RecordFault.Busy, null),
                null, _state.ReadAcceptedTerminal());
        }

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
            //◆ Invariant:    Prefer the record's established incompatible format over a generic corrupt or foreign
            //◆               interpretation.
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

        //◆ BoundInference:
        //◆   From:       ClosedBeforeAdmission.
        //◆   Warrants:   Stop was requested.
        //◆ BoundInference:
        //◆   From:       NothingOutstanding.
        //◆   Warrants:   Stop was observed.
        //◆ BoundInference:
        //◆   From:       An unestablished intervention answer.
        //◆   Warrants:   Stop standing is Unknown.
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

        //◆ Invariant:    Keep the actual fault category, reached phase and named step when available. Read the catch's
        //◆               own clock once. An unavailable reading stays unknown and no fault elects an outcome.
        private void RememberFault(LifecycleFaultCategory category, LifecycleFaultStep? step)
        {
            ClockReading reading = ReadClockQuietly();
            _lastFault = new LifecycleFaultObservation(category, PhaseOf(_state.ReadPhase()), step,
                reading != null ? reading.Observed : null);
            //◆ Invariant:    Publish the observation before atomically advancing the fault generation.
            _state.CountFault();
        }

        private ClockReading ReadClockQuietly()
        {
            try { return _observation.ReadClock(); }
            catch (Exception) { return null; }
        }

        //◆ Invariant:    Only the presence of a reported terminal identity is read here, never its
        //◆               durability or verification. The recovery owner validates the durable terminal
        //◆               before it authors anything.
        private static bool Departed(RunnerPredecessor predecessor, SettlementAnswer settled)
        {
            return settled != null && settled.Status == SettlementStatus.Owed
                && !settled.Blockers.IsDefault && settled.Blockers.Length == 1
                && settled.Blockers[0] == SettlementBlocker.HandoffNotBound
                && !string.IsNullOrEmpty(predecessor.ReportedTerminalIdentity)
                && predecessor.Execution != null && predecessor.Execution.Root != null
                && !string.IsNullOrEmpty(predecessor.Execution.ExecutionId);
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
            //◆ Invariant:    Resolution failure stays explicit, invents no policy terms and does not block activation.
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

        //◆ Duty:
        //◆   Actor:      Lifecycle.
        //◆   Do:         Report an arming failure and close activation admission. A second request cannot establish
        //◆               that the original deadline was armed.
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

        //◆ Invariant:    Order local frame receipts at the first local closure point. Keep its UTC bracket for external
        //◆               provider loss.
        private static ObservationTime CaptureCutoff(ObservationTime closure)
        {
            if (closure == null || closure.SourceKnown || string.IsNullOrEmpty(closure.ClockDomain)
                || closure.Shape != TimeShape.Point || closure.Precision.Ticks < 1) return closure;
            return new ObservationTime(closure.ClockDomain, true, closure.ReceiptTick, closure.ReceiptTick,
                closure.UtcDisposition, closure.UtcBefore, closure.UtcAfter, closure.Shape, closure.Precision);
        }

        private void StopCaptureSourcesQuietly(ObservationTime cutoff, bool permitFailureTail = false)
        {
            try { _capture.StopCaptureSources(CaptureCutoff(cutoff), permitFailureTail); }
            catch (Exception error) { RememberFault(CategoryOf(error), LifecycleFaultStep.CaptureStopRequest); }
        }

        //◆ Duty:
        //◆   Actor:      Lifecycle.
        //◆   Do:         Ask for an observed execution-level boundary's own window using its exact fact. Let capture
        //◆               own extent, reservation and closure membership. Keep unavailable or owed footage in that
        //◆               standing.
        private CaptureAnswer RecordExecutionBoundaryQuietly(LifecycleFact cause, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (!CarriesExecutionBoundaryFootage(cause)) return null;
            if (cause.Kind == LifecycleFactKind.Deadline || (cause.ClosureScope == OwnClosureScope.None
                && (cause.Boundary == BoundaryKind.Runner || cause.Boundary == BoundaryKind.PageLifecycle
                    || cause.Boundary == BoundaryKind.Chrome)))
                RevokeFailureTailForLoss();
            try { return _capture.RecordExecutionBoundary(cause, cut, cancellation); }
            catch (Exception error)
            {
                RememberFault(CategoryOf(error), LifecycleFaultStep.CaptureStopRequest);
                return null;
            }
        }

        //◆ Invariant:    Footage can be requested for an observed execution deadline, boundary loss, ended live
        //◆               ownership or failed response-policy end. A healthy or unknown normal end triggers none.
        private static bool CarriesExecutionBoundaryFootage(LifecycleFact cause)
        {
            return cause != null && (cause.Kind == LifecycleFactKind.Deadline
                || cause.Kind == LifecycleFactKind.BoundaryObservation
                || cause.Kind == LifecycleFactKind.LiveOwnershipEnded
                || LifecycleFact.IsFailedResponsePolicyEnd(cause));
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

        private void RevokeFailureTailForLoss()
        {
            if (_state.ReadPhase() == LifecyclePhase.Ending && HasFailureTail(_state.ReadActivation()))
                StopCaptureSourcesQuietly(CurrentCaptureCutoff() ?? _state.ReadAdmissionClosure());
        }

        private bool LiveFailureTailOffer(MonotonicCut end, MonotonicCut execution, CancellationToken cancellation)
        {
            long now = _time.GetTimestamp();
            return end.End(_time.GetElapsedTime(end.EntryTimestamp, now), cancellation.IsCancellationRequested)
                == CutEnd.None && !execution.Lapsed(_time.GetElapsedTime(execution.EntryTimestamp, now));
        }

        private static bool HasFailureTail(ActivationSnapshot activation)
        {
            return activation?.Policy?.Terms?.Capture?.FailureTail > TimeSpan.Zero;
        }

        private ObservationTime CurrentCaptureCutoff()
        {
            ClockReading current = ReadClockQuietly();
            return CaptureCutoff(current?.Observed);
        }

        private CaptureAnswer RetireCaptureQuietly(TerminalSnapshot terminal, ObservationTime cutoff,
            MonotonicCut cut, CancellationToken cancellation, ObservationTime frameDecisionObserved = null)
        {
            try { return _capture.RetireCapture(terminal, CaptureCutoff(cutoff), cut, cancellation,
                frameDecisionObserved); }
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

        //◆ BoundInference:
        //◆   From:       An exact loss-sequence lookup.
        //◆   Warrants:   True means the line answered, with a command or null for unknown attribution. False means
        //◆               lookup was unavailable and the loss stays owed.
        //◆   LeavesOpen: A historical association when the retained pair supplies none.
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
            CancellationToken cancellation, bool ending)
        {
            try
            {
                return _sessions.RetireBrowser(new RetireBrowserRequest(activation.Binding,
                    ScopeOf(activation.Binding), cut, ending), cancellation);
            }
            catch (Exception error)
            {
                RememberFault(CategoryOf(error), LifecycleFaultStep.Cleanup);
                return null;
            }
        }

        private RetireOwnedResult RetireProcessesQuietly(ActivationSnapshot activation, MonotonicCut cut,
            CancellationToken cancellation, bool ending)
        {
            try
            {
                return _processes.Retire(new RetireOwnedRequest(ScopeOf(activation.Binding), cut, ending), cancellation);
            }
            catch (Exception error)
            {
                RememberFault(CategoryOf(error), LifecycleFaultStep.PhysicalRetirement);
                return null;
            }
        }

        private void KickOwedWorkQuietly(ExecutionBinding binding, TimeSpan? workerIdleBound)
        {
            try { _kick.Kick(new KickRequest(binding, workerIdleBound)); }
            catch (Exception error) { RememberFault(CategoryOf(error), LifecycleFaultStep.Kick); }
        }

        //◆ Invariant:    Hand over the idle bound from this activation's frozen resolved terms. With no terms, omit the
        //◆               argument and let the worker use its operational default.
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
