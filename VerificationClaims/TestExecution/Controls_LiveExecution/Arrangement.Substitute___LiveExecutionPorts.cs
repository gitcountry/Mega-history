//◆ Small scenario-local substitutes for every LiveExecutionBox port except the real Record ports.
//◆ Best-known arts: capability substitution over public contracts; honest minimal answers.
//◇ Minimal sufficiency: one call-counted answer per port; issuance and durability stay the real Record's.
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

    //◆ Answer host readings from the one clock this case injected, so the reading, the cuts a case stamps and
    //◆ the owner's own deadline and ending timers all share a single clock domain.
    //◇ Production builds the execution cut from this reading's raw timestamp and judges every lapse as elapsed
    //◇ time between that cut and a later reading, so a reading from another clock would make elapsed time
    //◇ garbage and answer Expired from nothing.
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

        //◆ One reading, shaped as the real host observer shapes a clock finding: this read's own raw timestamp,
        //◆ its persisted coordinate in this clock's own frequency, the UTC bracket of the same read, and a
        //◆ precision never finer than one unit of that frequency. It claims no source occurrence.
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

        //◆ Hold this box's owned native custody open until a case releases it. Thread-safe: the owner's own
        //◆  autonomous pass calls this port too.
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
        //◆ How many times the owner handed its remaining durable work over. A case proving the timeout answer
        //◆  does not wait for dispatch reads this at the moment that answer arrived.
        internal int Calls { get { return Volatile.Read(ref _calls); } }
        //◆ Busy admits nothing and settles nothing: the standing of queued work that is still pending.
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
        //◆ Raised as soon as the runner's timeout response actually arrives, so a case can wait for it rather
        //◆  than sleeping, and observe what else had NOT happened by then.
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

    //◆ Forward every Record commands call to the real port and lose exactly one durable acknowledgement: the
    //◆ real RecordLifecycle call is made first, so its row is genuinely committed and flushed, and only that one
    //◆ reply is degraded to Uncertain. Later calls for the same fact return the real port's own answer.
    //◇ A caller cannot distinguish a lost acknowledgement from an unwritten row, which is the condition the End
    //◇ case needs. Nothing here writes, fabricates or scripts an accepted fact, and the retained real statuses
    //◇ are the record's own words about whether a second physical append happened.
    internal sealed class LostAckRecordCommands : IRecordCommands
    {
        private readonly IRecordCommands _real;
        private readonly object _gate = new object();
        private readonly List<FactWriteStatus> _targetStatuses = new List<FactWriteStatus>();
        private bool _armed;
        private bool _lost;
        private string _targetIdentity;

        internal LostAckRecordCommands(IRecordCommands real) { _real = real; }

        //◆ Arm the one loss; until this is called the port is an exact pass-through.
        internal void LoseNextLifecycleAcknowledgement() { lock (_gate) { _armed = true; } }

        //◆ Hold every lifecycle append inside this port, so a case can prove what the owner answers WITHOUT
        //◆  waiting for record I/O. Entered is raised once an append is actually blocked here.
        internal ManualResetEventSlim Held { get; } = new ManualResetEventSlim(true);
        internal ManualResetEventSlim Entered { get; } = new ManualResetEventSlim(false);

        //◆ The lifecycle fact identity whose acknowledgement was lost, exactly as production built it; null
        //◆ while no armed append has been forwarded.
        internal string TargetIdentity { get { lock (_gate) return _targetIdentity; } }

        internal bool LostAckDelivered { get { lock (_gate) return _lost; } }

        //◆ How many handoff rows this course actually bound: the sealing step a case checks did not happen
        //◆  while a foreground join was still owed.
        internal int BoundHandoffCount { get { return Volatile.Read(ref _boundHandoffs); } }
        private int _boundHandoffs;

        //◆ The real port's own answers for that identity in call order: the first is its actual append, and a
        //◆ later Existing is the record stating it converged on those same bytes rather than appending again.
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
            TriggerClass? triggerClass, bool verification, TimeSpan lineTimeout, ObservationTime observed,
            MonotonicCut cut, CancellationToken cancellation)
        { Interlocked.Increment(ref _calls); return new CaptureAnswer(CaptureStanding.Owed, null, RecordFault.None, null); }

        public CaptureAnswer RecordExecutionBoundary(LifecycleFact cause, MonotonicCut cut,
            CancellationToken cancellation)
        { Interlocked.Increment(ref _calls); return new CaptureAnswer(CaptureStanding.Owed, null, RecordFault.None, null); }

        public CaptureAnswer StopCaptureSources(ObservationTime sourceCutoff)
        { Interlocked.Increment(ref _calls); return new CaptureAnswer(CaptureStanding.StopRequested, null, RecordFault.None, null); }

        public CaptureAnswer RetireCapture(TerminalSnapshot terminal, ObservationTime sourceCutoff, MonotonicCut cut,
            CancellationToken cancellation)
        { Interlocked.Increment(ref _calls); return new CaptureAnswer(CaptureStanding.Retired, null, RecordFault.None, null); }
    }

    //◆ Standing for the real BrowserAutomation unit: it must itself ask the real Record for issuance before
    //◆  reporting any effect, exactly as IBrowserEffects.Perform's own contract requires.
    internal sealed class BrowserEffectsSubstitute : IBrowserEffects
    {
        private readonly IRecordCommands _commands;
        private readonly ExecutionBinding _binding;
        private int _performCalls;
        private int _dispatchCount;

        internal BrowserEffectsSubstitute(IRecordCommands commands, ExecutionBinding binding)
        { _commands = commands; _binding = binding; }

        internal int PerformCalls { get { return _performCalls; } }
        //◇ Counts only invocations the real Record actually answered FreshIssued; never incremented from this
        //◇  substitute's own say-so, so a retried uncertain effect cannot look like a second dispatch.
        internal int DispatchCount { get { return _dispatchCount; } }

        public EffectFacts Perform(PerformRequest request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _performCalls);
            if (request.Attempt == null)
                return new EffectFacts(EffectStatus.Refused, null, false, false, null,
                    ImmutableArray<CommandDetail>.Empty, ImmutableArray<DiagnosticEntry>.Empty,
                    DiagnosticsCollection.NotApplicable, ImmutableArray<PollRecord>.Empty, null, null,
                    BrowserRefusal.Invalid, null, null, 0L);

            //◇ The real admission's own ProtectedInputDigest is ValueDigest.Of(ProtectedValue then each
            //◇  ExpectedValue, in authored order); matching it here is what lets the real Record recognise this
            //◇  as the exact admitted operation rather than refusing a foreign one.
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
            //◇ Lost reply: the dispatch, and its genuine Record issuance write, actually happened; only the
            //◇  caller's answer is uncertain here, matching a dropped FitSharp reply rather than a fabricated
            //◇  success.
            return new EffectFacts(EffectStatus.CompletionUnknown, null, true, false, "substitute-provider",
                ImmutableArray<CommandDetail>.Empty, ImmutableArray<DiagnosticEntry>.Empty,
                DiagnosticsCollection.NotCollected, ImmutableArray<PollRecord>.Empty, null, null,
                BrowserRefusal.None, issued.Status, issued.Issuance, 0L);
        }

        public BrowserInterveneAnswer Intervene(BrowserInterveneRequest request, CancellationToken cancellation)
        { return new BrowserInterveneAnswer(BrowserInterveneStatus.NothingOutstanding, null); }

        //◆ AuthoredCommandRules.Digest(line): the consumed protected value then each expected value, in
        //◆  authored order; never an unused field.
        private static string ConsumedDigest(string protectedValue, ImmutableArray<string> expectedValues)
        {
            int expectedCount = expectedValues.IsDefault ? 0 : expectedValues.Length;
            string[] consumed = new string[1 + expectedCount];
            consumed[0] = protectedValue;
            for (int at = 0; at < expectedCount; at++) consumed[at + 1] = expectedValues[at];
            return ValueDigest.Of(ImmutableArray.Create(consumed));
        }
    }

    //◆ Standing for the real BrowserAutomation unit's own session establishment: it too must ask the real
    //◆  Record for issuance before reporting Established, never an invented session.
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

        //◆ Calls that could change this browser: session establishment, session ending and retirement. A case
        //◆  asking whether an invalid request caused an effect asks this one.
        internal int MutatingCalls { get { return Volatile.Read(ref _calls); } }
        //◆ Read-only observations of what the browser already holds: the boundary ledger and the diagnostics
        //◆  ledger. Counted apart because they change nothing, and because this owner's own autonomous pace
        //◆  makes them on a real clock, so their number is not something a case can pin down or need to.
        internal int Observations { get { return Volatile.Read(ref _observations); } }
        //◇ Counts only invocations the real Record actually answered FreshIssued for EstablishSession.
        internal int EstablishDispatchCount { get { return _establishDispatchCount; } }
        internal int RetireBrowserCalls { get { return Volatile.Read(ref _retireBrowserCalls); } }
        //◇ True once the one armed Owed answer was actually delivered, not merely armed and unused.
        internal bool OwedRetirementDelivered { get { return Volatile.Read(ref _owedRetirementDelivered) != 0; } }

        //◆ Arm exactly one Owed answer for the next RetireBrowser call; every other call, before or after,
        //◆  keeps the default Retired. Thread-safe: the owner's own autonomous pass calls this port too.
        internal void OweNextRetirement() { Interlocked.Exchange(ref _oweNextRetirement, 1); }

        public SessionAnswer EstablishSession(EstablishSessionRequest request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _calls);
            if (request.Attempt == null)
                return new SessionAnswer(SessionStatus.Refused, null, ImmutableArray<ProcessRef>.Empty,
                    CaptureAttachment.NotConfigured, null, null, false, false, null, BrowserRefusal.Invalid, null,
                    null, 0L);

            //◇ AuthoredCommandRules: EstablishSession always consumes the canonical empty session and the
            //◇  empty-sequence digest, whatever the authored line's own unused fields hold.
            var operation = new OperationBinding(_binding, CommandIntent.EstablishSession, "",
                request.StartLocation, ValueDigest.Of(ImmutableArray<string>.Empty));
            IssueAnswer issued = _commands.Issue(request.Attempt.Command, operation, request.Attempt.AttemptId,
                request.Attempt.Reason, request.Attempt.Justification, request.Cut, cancellation);

            if (issued.Status != IssueStatus.FreshIssued)
                return new SessionAnswer(SessionStatus.NotStarted, null, ImmutableArray<ProcessRef>.Empty,
                    CaptureAttachment.NotConfigured, null, null, false, false, null, BrowserRefusal.None,
                    issued.Status, null, 0L);

            Interlocked.Increment(ref _establishDispatchCount);
            var session = new SessionRef(_binding.ExecutionId, "session-1", 0);
            return new SessionAnswer(SessionStatus.Established, session, ImmutableArray<ProcessRef>.Empty,
                CaptureAttachment.NotConfigured, "substitute-provider", null, true, true, null,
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

        //◆ this substitute's existing scope is an empty, always-readable browser: the diagnostics reading
        //◆  answers the same way, with nothing retained and its own cursor returned unmoved.
        public SessionDiagnosticsReading ReadSessionDiagnostics(ReadSessionDiagnosticsRequest request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _observations);
            return new SessionDiagnosticsReading(SessionDiagnosticsReadingStatus.Read,
                ImmutableArray<SessionDiagnosticEvent>.Empty, request.AfterSequence,
                DiagnosticsCollection.NotCollected, 0, 0, 0, true, 0, false);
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
