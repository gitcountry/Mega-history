//◆ Scope: Scripts the live box's case-local ports around the real Record course.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Computes_ValueDigests;

namespace Mega.Tests.TestExecution.Controls_LiveExecution
{
    internal sealed class PolicyResolutionReadSubstitute : IPolicyResolutionRead
    {
        public PolicyResolutionResult ResolvePolicy(PolicyResolutionRequest request, CancellationToken cancellation)
        {
            return new PolicyResolutionResult(PolicyResolutionStatus.NoConfiguredCoverage, null, null,
                InvalidSettingsReason.None);
        }
    }

    //◆ Precondition: Host observation, caller cuts and owner timers share this case's single clock domain.
    internal sealed class HostObservationSubstitute : IHostObservation
    {
        private readonly TimeProvider _clock;
        private readonly string _clockDomain;

        internal HostObservationSubstitute(TimeProvider clock, string clockDomain)
        { _clock = clock; _clockDomain = clockDomain; }

        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation)
        { return new ObserveProcessesResult(ReadingStatus.Found, ImmutableArray<ProcessStanding>.Empty); }

        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
        { return new MachineSampleResult(ReadingStatus.Unavailable, null); }

        //◆ BoundInference:
        //◆   From:       A scripted host reading.
        //◆   Warrants:   Raw timestamp, its persisted coordinate, UTC bracket and precision from the same read.
        //◆   LeavesOpen: A source occurrence.
        public ClockReading ReadClock()
        {
            DateTimeOffset before = _clock.GetUtcNow();
            long timestamp = _clock.GetTimestamp();
            DateTimeOffset after = _clock.GetUtcNow();
            long frequency = _clock.TimestampFrequency;
            long period = (ObservedDuration.UnitsPerSecond + frequency - 1) / frequency;
            return new ClockReading(timestamp, new ObservationTime(_clockDomain, false, 0,
                ObservedDuration.ToPersistedUnits(timestamp, frequency),
                after >= before ? Disposition.Observed : Disposition.Unavailable, before, after, TimeShape.Point,
                new TimeSpan(period < 1 ? 1 : period)));
        }
    }

    internal sealed class OwnedProcessControlSubstitute : IOwnedProcessControl
    {
        public LaunchResult Launch(LaunchRequest request, CancellationToken cancellation)
        { return new LaunchResult(LaunchStatus.Refused, null, 0, OwnedRefusal.Unsupported); }

        public RegisterResult Register(RegisterRequest request, CancellationToken cancellation)
        { return new RegisterResult(RegisterStatus.Refused, null, OwnedRefusal.Unsupported); }

        public InterveneResult Intervene(InterveneRequest request, CancellationToken cancellation)
        { return new InterveneResult(InterventionStatus.Refused, null, OwnedRefusal.Unsupported); }

        private int _oweRetirement;
        private int _retireCalls;

        //◆ Invariant:    Hold process retirement owed until the case releases it, including calls from autonomous
        //◆               passes.
        internal void OweRetirementUntilReleased() { Interlocked.Exchange(ref _oweRetirement, 1); }
        internal void ReleaseRetirement() { Interlocked.Exchange(ref _oweRetirement, 0); }
        internal int RetireCalls { get { return Volatile.Read(ref _retireCalls); } }

        public RetireOwnedResult Retire(RetireOwnedRequest request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _retireCalls);
            return new RetireOwnedResult(Volatile.Read(ref _oweRetirement) != 0
                ? RetireOwnedStatus.Owed : RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty);
        }

        public ExitPinRelease ReleaseExited(ProcessRef process, MonotonicCut cut, CancellationToken cancellation)
        { return ExitPinRelease.NoPin; }

        public ContainedMembersResult ObserveContainedMembers(OwnedScope scope, MonotonicCut cut,
            CancellationToken cancellation)
        {
            return new ContainedMembersResult(ContainedMembersStatus.NoContainment, ImmutableArray<ProcessRef>.Empty,
                ContainedMembersCoverage.Unknown, 0, OwnedRefusal.None, null);
        }
    }

    internal sealed class OwnedProcessReadSubstitute : IOwnedProcessRead
    {
        public OwnedMembers ReadMembers(OwnedScope scope)
        { return new OwnedMembers(null, ImmutableArray<ProcessRef>.Empty); }
    }

    internal sealed class LiveHandoffSubstitute : ILiveHandoff
    {
        public SettlementAnswer ReadSettlement(SettlementRequest request, CancellationToken cancellation)
        { return new SettlementAnswer(SettlementStatus.Owed, SettlementBasis.None, ImmutableArray<SettlementBlocker>.Empty); }
    }

    internal sealed class WorkKickSubstitute : IWorkKick
    {
        private int _calls;
        //◆ BoundInference:
        //◆   From:       Kick call count.
        //◆   Warrants:   Counts dispatch requests, including at the observed stop-port signal. The substitute starts no
        //◆               worker and settles no media.
        internal int Calls { get { return Volatile.Read(ref _calls); } }
        //◆ BoundInference:
        //◆   From:       Scripted Busy.
        //◆   Warrants:   The substitute admits no kick.
        internal KickStatus Standing { get; set; } = KickStatus.Admitted;

        public KickAnswer Kick(KickRequest request)
        {
            Interlocked.Increment(ref _calls);
            return new KickAnswer(Standing);
        }
    }

    internal sealed class ScriptStopSubstitute : IScriptStop
    {
        private readonly object _gate = new object();
        private readonly List<ScriptStopRequest> _requests = new List<ScriptStopRequest>();
        //◆ BoundInference:
        //◆   From:       Answered signalled.
        //◆   Warrants:   The substitute recorded the stop request and answers NoOutstanding.
        //◆   LeavesOpen: Runner receipt or first-answer arbitration.
        internal ManualResetEventSlim Answered { get; } = new ManualResetEventSlim(false);

        internal ImmutableArray<ScriptStopRequest> Requests
        { get { lock (_gate) { return ImmutableArray.Create(_requests.ToArray()); } } }

        public ScriptStopAnswer AnswerTimeout(ScriptStopRequest request)
        {
            lock (_gate) { _requests.Add(request); }
            Answered.Set();
            return ScriptStopAnswer.NoOutstanding;
        }
    }

    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Forward to the real Commands owner before withholding one reply.
    //◇   Because:    The case distinguishes an accepted append from whether the caller saw it.
    internal sealed class LostAckRecordCommands : IRecordCommands
    {
        private readonly IRecordCommands _real;
        private readonly object _gate = new object();
        private readonly List<FactWriteStatus> _targetStatuses = new List<FactWriteStatus>();
        private bool _armed;
        private bool _lost;
        private string _targetIdentity;

        internal LostAckRecordCommands(IRecordCommands real) { _real = real; }

        //◆ Invariant:    Before arming, every real answer passes through unchanged.
        internal void LoseNextLifecycleAcknowledgement() { lock (_gate) { _armed = true; } }

        //◆ BoundInference:
        //◆   From:       Entered signalled.
        //◆   Warrants:   A lifecycle append reached the hold barrier before the real port.
        internal ManualResetEventSlim Held { get; } = new ManualResetEventSlim(true);
        internal ManualResetEventSlim Entered { get; } = new ManualResetEventSlim(false);

        //◆ BoundInference:
        //◆   From:       Target identity.
        //◆   Warrants:   The real lifecycle fact whose acknowledgement the wrapper targets, or null before it reaches
        //◆               the wrapper.
        internal string TargetIdentity { get { lock (_gate) return _targetIdentity; } }

        internal bool LostAckDelivered { get { lock (_gate) return _lost; } }

        //◆ BoundInference:
        //◆   From:       BoundHandoffCount.
        //◆   Warrants:   The number of Committed or Existing replies from the real handoff port.
        //◆   LeavesOpen: A count of distinct physical rows.
        internal int BoundHandoffCount { get { return Volatile.Read(ref _boundHandoffs); } }
        private int _boundHandoffs;

        //◆ BoundInference:
        //◆   From:       The real statuses for the target identity.
        //◆   Warrants:   The port's answers in call order. Existing establishes convergence rather than another append.
        internal ImmutableArray<FactWriteStatus> TargetRealStatuses
        { get { lock (_gate) return ImmutableArray.Create(_targetStatuses.ToArray()); } }

        public FactWriteAnswer RecordLifecycle(LifecycleFact fact, TerminalProposal terminal, MonotonicCut cut,
            CancellationToken cancellation)
        {
            Entered.Set();
            Held.Wait();
            FactWriteAnswer real = _real.RecordLifecycle(fact, terminal, cut, cancellation);
            bool lose;
            lock (_gate)
            {
                if (_armed && _targetIdentity == null && fact != null) _targetIdentity = fact.Identity;
                bool target = fact != null && _targetIdentity != null
                    && string.Equals(_targetIdentity, fact.Identity);
                if (target && real != null) _targetStatuses.Add(real.Status);
                lose = target && _armed && !_lost;
                if (lose) _lost = true;
            }
            if (!lose || real == null) return real;
            return new FactWriteAnswer(FactWriteStatus.Uncertain, RecordFault.IoFailure, real.Prefix);
        }

        public IssueAnswer Issue(CommandReference command, OperationBinding operation, string attemptId,
            EffectReason reason, string justification, MonotonicCut cut, CancellationToken cancellation)
        { return _real.Issue(command, operation, attemptId, reason, justification, cut, cancellation); }

        public FactWriteAnswer Activate(ActivationSnapshot activation, MonotonicCut cut,
            CancellationToken cancellation)
        { return _real.Activate(activation, cut, cancellation); }

        public CommandWriteAnswer Admit(CommandAdmission command, MonotonicCut cut, CancellationToken cancellation)
        { return _real.Admit(command, cut, cancellation); }

        public CommandWriteAnswer RecordResult(CommandReference command, string attemptId, ObjectiveResult result,
            ContinuationKind continuation, int softFailureCount, TerminalProposal terminal, MonotonicCut cut,
            CancellationToken cancellation)
        {
            return _real.RecordResult(command, attemptId, result, continuation, softFailureCount, terminal, cut,
                cancellation);
        }

        public CommandWriteAnswer RecordUncertainty(CommandReference command, string attemptId,
            UncertaintyKind uncertainty, CommandObservations observations, ContinuationKind continuation,
            int softFailureCount, TerminalProposal terminal, MonotonicCut cut, CancellationToken cancellation)
        {
            return _real.RecordUncertainty(command, attemptId, uncertainty, observations, continuation,
                softFailureCount, terminal, cut, cancellation);
        }

        public FactWriteAnswer CloseRecording(RecordingClosure closure, MonotonicCut cut,
            CancellationToken cancellation)
        { return _real.CloseRecording(closure, cut, cancellation); }

        public FactWriteAnswer BindHandoff(HandoffFact handoff, MonotonicCut cut, CancellationToken cancellation)
        {
            FactWriteAnswer bound = _real.BindHandoff(handoff, cut, cancellation);
            if (bound != null && (bound.Status == FactWriteStatus.Committed
                || bound.Status == FactWriteStatus.Existing))
                Interlocked.Increment(ref _boundHandoffs);
            return bound;
        }
    }

    internal sealed class CaptureControlSubstitute : ICaptureControl
    {
        private int _calls;
        internal int Calls { get { return _calls; } }

        public CaptureAnswer StartCapture(ActivationSnapshot activation, MonotonicCut executionCut, MonotonicCut cut,
            CancellationToken cancellation)
        { Interlocked.Increment(ref _calls); return new CaptureAnswer(CaptureStanding.Owed, null, RecordFault.None, null); }

        public CaptureAnswer RecordCommandBoundary(CommandReference command, BoundaryPhase phase,
            TriggerClass? triggerClass, bool verification, ObservationTime observed,
            MonotonicCut cut, CancellationToken cancellation)
        { Interlocked.Increment(ref _calls); return new CaptureAnswer(CaptureStanding.Owed, null, RecordFault.None, null); }

        public CaptureAnswer RecordExecutionBoundary(LifecycleFact cause, MonotonicCut cut,
            CancellationToken cancellation)
        { Interlocked.Increment(ref _calls); return new CaptureAnswer(CaptureStanding.Owed, null, RecordFault.None, null); }

        public CaptureAnswer StopCaptureSources(ObservationTime sourceCutoff, bool permitFailureTail = false)
        { Interlocked.Increment(ref _calls); return new CaptureAnswer(CaptureStanding.StopRequested, null, RecordFault.None, null); }

        public CaptureAnswer RetireCapture(TerminalSnapshot terminal, ObservationTime sourceCutoff, MonotonicCut cut,
            CancellationToken cancellation, ObservationTime frameDecisionObserved = null)
        { Interlocked.Increment(ref _calls); return new CaptureAnswer(CaptureStanding.Retired, null, RecordFault.None, null); }
    }

    //◆ Precondition: Ask the real Record for issuance before reporting a scripted browser effect.
    internal sealed class BrowserEffectsSubstitute : IBrowserEffects
    {
        private readonly IRecordCommands _commands;
        private readonly ExecutionBinding _binding;
        private int _performCalls;
        private int _dispatchCount;

        internal BrowserEffectsSubstitute(IRecordCommands commands, ExecutionBinding binding)
        { _commands = commands; _binding = binding; }

        internal int PerformCalls { get { return _performCalls; } }
        //◆ BoundInference:
        //◆   From:       Effect dispatch counter.
        //◆   Warrants:   Counts only real FreshIssued replies. The substitute runs no provider.
        internal int DispatchCount { get { return _dispatchCount; } }

        public EffectFacts Perform(PerformRequest request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _performCalls);
            if (request.Attempt == null)
                return new EffectFacts(EffectStatus.Refused, null, false, false, null,
                    ImmutableArray<CommandDetail>.Empty, ImmutableArray<DiagnosticEntry>.Empty,
                    DiagnosticsCollection.NotApplicable, ImmutableArray<PollRecord>.Empty, null, null,
                    BrowserRefusal.Invalid, null, null, 0L);

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Use the consumed protected and expected values in authored order.
            //◇   Because:    The digest must match the admitted operation's exact binding.
            var operation = new OperationBinding(_binding, request.Intent, request.Session.SessionId,
                request.AuthoredTarget, ConsumedDigest(request.Value, request.ExpectedValues));
            IssueAnswer issued = _commands.Issue(request.Attempt.Command, operation, request.Attempt.AttemptId,
                request.Attempt.Reason, request.Attempt.Justification, request.Cut, cancellation);

            if (issued.Status != IssueStatus.FreshIssued)
                return new EffectFacts(EffectStatus.NotStarted, null, false, false, null,
                    ImmutableArray<CommandDetail>.Empty, ImmutableArray<DiagnosticEntry>.Empty,
                    DiagnosticsCollection.NotApplicable, ImmutableArray<PollRecord>.Empty, null, null,
                    BrowserRefusal.None, issued.Status, null, 0L);

            Interlocked.Increment(ref _dispatchCount);
            //◆ BoundInference:
            //◆   From:       A scripted lost effect reply.
            //◆   Warrants:   Real Record issued the attempt, and the substitute returns CompletionUnknown.
            //◆   LeavesOpen: Native effect or transport behavior.
            return new EffectFacts(EffectStatus.CompletionUnknown, null, true, false, "substitute-provider",
                ImmutableArray<CommandDetail>.Empty, ImmutableArray<DiagnosticEntry>.Empty,
                DiagnosticsCollection.NotCollected, ImmutableArray<PollRecord>.Empty, null, null,
                BrowserRefusal.None, issued.Status, issued.Issuance, 0L);
        }

        public BrowserInterveneAnswer Intervene(BrowserInterveneRequest request, CancellationToken cancellation)
        { return new BrowserInterveneAnswer(BrowserInterveneStatus.NothingOutstanding, null); }

        private static string ConsumedDigest(string protectedValue, ImmutableArray<string> expectedValues)
        {
            int expectedCount = expectedValues.IsDefault ? 0 : expectedValues.Length;
            string[] consumed = new string[1 + expectedCount];
            consumed[0] = protectedValue;
            for (int at = 0; at < expectedCount; at++) consumed[at + 1] = expectedValues[at];
            return ValueDigest.Of(ImmutableArray.Create(consumed));
        }
    }

    //◆ Precondition: Ask the real Record for issuance before reporting scripted session establishment.
    internal sealed class BrowserSessionsSubstitute : IBrowserSessions
    {
        private readonly IRecordCommands _commands;
        private readonly ExecutionBinding _binding;
        private int _calls;
        private int _observations;
        private int _establishDispatchCount;

        internal BrowserSessionsSubstitute(IRecordCommands commands, ExecutionBinding binding)
        { _commands = commands; _binding = binding; }

        private int _oweNextRetirement;
        private int _owedRetirementDelivered;
        private int _retireBrowserCalls;

        //◆ BoundInference:
        //◆   From:       Session work count.
        //◆   Warrants:   Only establishment, ending and retirement calls that could mutate browser state.
        internal int MutatingCalls { get { return Volatile.Read(ref _calls); } }
        //◆ BoundInference:
        //◆   From:       Separate observation count.
        //◆   Warrants:   Read-only ledger calls, whose count may change with autonomous pacing.
        internal int Observations { get { return Volatile.Read(ref _observations); } }
        //◆ BoundInference:
        //◆   From:       Establishment counter.
        //◆   Warrants:   FreshIssued answers from the real Record.
        internal int EstablishDispatchCount { get { return _establishDispatchCount; } }
        internal int RetireBrowserCalls { get { return Volatile.Read(ref _retireBrowserCalls); } }
        //◆ BoundInference:
        //◆   From:       Owed delivered.
        //◆   Warrants:   The armed retirement answer actually reached the caller.
        internal bool OwedRetirementDelivered { get { return Volatile.Read(ref _owedRetirementDelivered) != 0; } }

        //◆ Invariant:    Arm one Owed retirement answer, including when an autonomous pass consumes it. Other calls use
        //◆               Retired.
        internal void OweNextRetirement() { Interlocked.Exchange(ref _oweNextRetirement, 1); }

        public SessionAnswer EstablishSession(EstablishSessionRequest request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _calls);
            if (request.Attempt == null)
                return new SessionAnswer(SessionStatus.Refused, null, ImmutableArray<ProcessRef>.Empty,
                    null, null, false, false, null, BrowserRefusal.Invalid, null,
                    null, 0L);

            //◆ Invariant:    EstablishSession uses the canonical empty session and empty-sequence digest.
            var operation = new OperationBinding(_binding, CommandIntent.EstablishSession, "",
                request.StartLocation, ValueDigest.Of(ImmutableArray<string>.Empty));
            IssueAnswer issued = _commands.Issue(request.Attempt.Command, operation, request.Attempt.AttemptId,
                request.Attempt.Reason, request.Attempt.Justification, request.Cut, cancellation);

            if (issued.Status != IssueStatus.FreshIssued)
                return new SessionAnswer(SessionStatus.NotStarted, null, ImmutableArray<ProcessRef>.Empty,
                    null, null, false, false, null, BrowserRefusal.None,
                    issued.Status, null, 0L);

            Interlocked.Increment(ref _establishDispatchCount);
            var session = new SessionRef(_binding.ExecutionId, "session-1", 0);
            return new SessionAnswer(SessionStatus.Established, session, ImmutableArray<ProcessRef>.Empty,
                "substitute-provider", null, true, true, null,
                BrowserRefusal.None, issued.Status, issued.Issuance, 0L);
        }

        public SessionEndAnswer EndSession(EndSessionRequest request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _calls);
            return new SessionEndAnswer(SessionEndStatus.NotStarted, null, null, false, false, null,
                BrowserRefusal.None, null, null, 0L);
        }

        public BrowserBoundaryReading ReadBoundary(ReadBoundaryRequest request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _observations);
            return new BrowserBoundaryReading(BoundaryReadingStatus.Read, ImmutableArray<BrowserLoss>.Empty,
                request.AfterSequence);
        }

        private SessionDiagnosticEvent _diagnostic;

        //◆ BoundInference:
        //◆   From:       DiagnosticsEntered signalled.
        //◆   Warrants:   A read of the scripted event reached the hold barrier, so the lifecycle pass that asked
        //◆               still holds its diagnostics drain.
        internal ManualResetEventSlim DiagnosticsHeld { get; } = new ManualResetEventSlim(true);
        internal ManualResetEventSlim DiagnosticsEntered { get; } = new ManualResetEventSlim(false);

        //◆ Invariant:    From now on report this one event as sequence 1 of an observed collection.
        internal void ScriptDiagnostic(string message, ObservationTime observed)
        {
            Volatile.Write(ref _diagnostic, new SessionDiagnosticEvent(1L,
                new SessionRef(_binding.ExecutionId, "session-1", 0), "console.error", message, 0, observed));
        }

        //◆ BoundInference:
        //◆   From:       The scripted diagnostic read.
        //◆   Warrants:   Without a scripted event the empty page leaves its cursor unchanged and explicitly reports
        //◆               NotCollected. With one, the page carries it until the cursor passes it.
        public SessionDiagnosticsReading ReadSessionDiagnostics(ReadSessionDiagnosticsRequest request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _observations);
            SessionDiagnosticEvent scripted = Volatile.Read(ref _diagnostic);
            if (scripted == null)
                return new SessionDiagnosticsReading(SessionDiagnosticsReadingStatus.Read,
                    ImmutableArray<SessionDiagnosticEvent>.Empty, request.AfterSequence,
                    DiagnosticsCollection.NotCollected, 0, 0, 0, true, 0, false);
            DiagnosticsEntered.Set();
            DiagnosticsHeld.Wait();
            return new SessionDiagnosticsReading(SessionDiagnosticsReadingStatus.Read,
                request.AfterSequence < scripted.Sequence
                    ? ImmutableArray.Create(scripted) : ImmutableArray<SessionDiagnosticEvent>.Empty,
                scripted.Sequence, DiagnosticsCollection.Observed, 1, 0, 0, true, 0, false);
        }

        public BrowserRetireAnswer RetireBrowser(RetireBrowserRequest request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _calls);
            Interlocked.Increment(ref _retireBrowserCalls);
            if (Interlocked.CompareExchange(ref _oweNextRetirement, 0, 1) == 1)
            {
                Interlocked.Exchange(ref _owedRetirementDelivered, 1);
                return new BrowserRetireAnswer(BrowserRetireStatus.Owed, ImmutableArray<ProcessRef>.Empty, 0, 0,
                    null, null);
            }
            return new BrowserRetireAnswer(BrowserRetireStatus.Retired, ImmutableArray<ProcessRef>.Empty, 0, 0,
                null, null);
        }
    }
}
