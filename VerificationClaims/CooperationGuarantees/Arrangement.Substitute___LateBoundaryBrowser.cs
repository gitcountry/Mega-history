//◆ Scope: Supplies controlled browser, host and empty process ports for a loss at a foreground join.
using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;

namespace Mega.Tests.CooperationGuarantees
{
    //◆ Scope:
    //◆   Covers:     Exact real Record issuance, one controlled session, a retained loss and a frame-source join.
    //◆   Excludes:   A native browser, page callbacks and frame bytes.
    internal sealed class LateBoundaryBrowser : IBrowserSessions, IBrowserEffects, IFrameStreamControl
    {
        private readonly IEffectAuthorization _authorization;
        private readonly Func<ClockReading> _clock;
        private readonly bool _duringOwnClosure;
        private readonly bool _deferFirstRetirement;
        private readonly object _gate = new object();
        private int _frameStops;
        private SessionRef _session;
        private BrowserLoss _loss;
        private bool _retired;
        private bool _retirementDeferred;
        private bool _admissionClosed;
        private ObservationTime _frameCutoff;

        internal LateBoundaryBrowser(IEffectAuthorization authorization, Func<ClockReading> clock,
            bool duringOwnClosure, bool deferFirstRetirement)
        {
            _authorization = authorization; _clock = clock; _duringOwnClosure = duringOwnClosure;
            _deferFirstRetirement = deferFirstRetirement;
        }

        internal BrowserLoss Loss { get { lock (_gate) return _loss; } }
        internal ObservationTime FrameCutoff { get { lock (_gate) return _frameCutoff; } }
        internal bool RetirementDeferred { get { lock (_gate) return _retirementDeferred; } }

        public SessionAnswer EstablishSession(EstablishSessionRequest request, CancellationToken cancellation)
        {
            var actual = new OperationBinding(request.Binding, CommandIntent.EstablishSession, "",
                request.StartLocation, ValueDigest.Of(ImmutableArray<string>.Empty));
            IssueAnswer issued = _authorization.Issue(request.Attempt.Command, actual, request.Attempt.AttemptId,
                request.Attempt.Reason, request.Attempt.Justification, request.Cut, cancellation);
            if (issued == null || issued.Status != IssueStatus.FreshIssued)
                throw new InvalidOperationException("the controlled session requires real fresh Record issuance");
            ClockReading started = _clock();
            lock (_gate)
            {
                if (_admissionClosed || _session != null)
                    throw new InvalidOperationException("the controlled session is already closed or established");
                _session = new SessionRef(request.Binding.ExecutionId, "late-loss-session", 1);
                return new SessionAnswer(SessionStatus.Established, _session, ImmutableArray<ProcessRef>.Empty,
                    "controlled-session", started.Observed, true, true, _clock().Observed, BrowserRefusal.None,
                    issued.Status, issued.Issuance, 0L);
            }
        }

        public BrowserBoundaryReading ReadBoundary(ReadBoundaryRequest request, CancellationToken cancellation)
        {
            lock (_gate)
            {
                ImmutableArray<BrowserLoss> losses = _loss != null && request.AfterSequence < _loss.Sequence
                    ? ImmutableArray.Create(_loss) : ImmutableArray<BrowserLoss>.Empty;
                return new BrowserBoundaryReading(BoundaryReadingStatus.Read, losses,
                    _loss == null ? request.AfterSequence : Math.Max(request.AfterSequence, _loss.Sequence));
            }
        }

        public BrowserRetireAnswer RetireBrowser(RetireBrowserRequest request, CancellationToken cancellation)
        {
            lock (_gate)
            {
                _admissionClosed = true;
                if (_duringOwnClosure && _loss == null) PublishLoss(ClosureScope.Execution, _clock().Observed);
                if (_deferFirstRetirement && !_retirementDeferred)
                {
                    _retirementDeferred = true;
                    return new BrowserRetireAnswer(BrowserRetireStatus.Owed, ImmutableArray<ProcessRef>.Empty,
                        0, 0, ImmutableArray<BrowserProfileCleanup>.Empty, null, null);
                }
                _retired = true;
                return new BrowserRetireAnswer(BrowserRetireStatus.Retired, ImmutableArray<ProcessRef>.Empty,
                    0, 0, ImmutableArray<BrowserProfileCleanup>.Empty, null, null);
            }
        }

        public SessionDiagnosticsReading ReadSessionDiagnostics(ReadSessionDiagnosticsRequest request,
            CancellationToken cancellation)
        {
            lock (_gate)
                return new SessionDiagnosticsReading(SessionDiagnosticsReadingStatus.Read,
                    ImmutableArray<SessionDiagnosticEvent>.Empty, request.AfterSequence,
                    _session == null ? DiagnosticsCollection.NotApplicable : DiagnosticsCollection.Observed,
                    0L, 0L, 0L, true, 0, _retired);
        }

        public BrowserInterveneAnswer Intervene(BrowserInterveneRequest request, CancellationToken cancellation)
        {
            lock (_gate) _admissionClosed = true;
            return new BrowserInterveneAnswer(BrowserInterveneStatus.NothingOutstanding, _clock().Observed,
                new ResponsePolicyClosure(ResponsePolicyClosureKind.Unprofiled, null));
        }

        public FrameControlAnswer StartFrames(StartFramesRequest request, IFrameSink sink,
            CancellationToken cancellation)
        { return new FrameControlAnswer(FrameControlStatus.Started, BrowserRefusal.None); }

        public bool TryReadFirstFrameActivity(ExecutionBinding binding, out ObservationTime first)
        { first = null; return false; }

        public FrameAdmissionSnapshot ReadAdmission(ExecutionBinding binding) { return new FrameAdmissionSnapshot(0L, false); }

        //◆ Invariant:    Stop first reports source delivery owed. The later join observation publishes the loss,
        //◆               after Lifecycle's initial boundary read and before Capture can append its closure.
        public FrameRetireAnswer RetireFrames(RetireFramesRequest request)
        {
            lock (_gate)
            {
                _frameStops++;
                if (_frameStops == 1)
                {
                    _frameCutoff = request.CaptureCutoff;
                    return new FrameRetireAnswer(FrameRetireStatus.Owed, 0L, 0L, FrameOwedStage.Delivery,
                        ImmutableArray<FrameLoss>.Empty);
                }
                if (!_duringOwnClosure && _loss == null) PublishLoss(ClosureScope.None, null);
                return new FrameRetireAnswer(FrameRetireStatus.Retired, 0L, 0L, FrameOwedStage.None,
                    ImmutableArray<FrameLoss>.Empty);
            }
        }

        private void PublishLoss(ClosureScope scope, ObservationTime closureBegan)
        {
            if (_session == null) throw new InvalidOperationException("a loss requires the established session");
            _loss = new BrowserLoss(1L, BrowserLossKind.ControlDisconnected, _session, null, _clock().Observed,
                null, scope, null, closureBegan);
        }

        public SessionEndAnswer EndSession(EndSessionRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("this course ends the execution without an authored session end"); }

        public EffectFacts Perform(PerformRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("this course establishes one session and dispatches no other action"); }

        public VerificationImageAnswer CaptureVerificationImage(SessionRef session, MonotonicCut cut,
            CancellationToken cancellation)
        { throw new NotSupportedException("this course admits no verification command"); }
    }
    //◆ Scope: Supplies actual same-clock receipt coordinates and no acquired child resources or machine sample.
    internal sealed class LateBoundaryEnvironment : IHostObservation, IOwnedProcessRead, IOwnedProcessControl,
        ILiveHandoff, IWorkKick, IScriptStop
    {
        private readonly TimeProvider _time;
        private readonly string _domain = "late-loss-" + Guid.NewGuid().ToString("N");
        internal LateBoundaryEnvironment(TimeProvider time) { _time = time; }

        public ClockReading ReadClock()
        {
            DateTimeOffset before = _time.GetUtcNow();
            long raw = _time.GetTimestamp();
            DateTimeOffset after = _time.GetUtcNow();
            long receipt = ObservedDuration.ToPersistedUnits(raw, _time.TimestampFrequency);
            return new ClockReading(raw, new ObservationTime(_domain, false, 0L, receipt,
                after >= before ? Disposition.Observed : Disposition.Unavailable, before, after, TimeShape.Point,
                TimeSpan.FromTicks(Math.Max(1L, (TimeSpan.TicksPerSecond + _time.TimestampFrequency - 1)
                    / _time.TimestampFrequency))));
        }

        public OwnedMembers ReadMembers(OwnedScope scope)
        {
            using (Process self = Process.GetCurrentProcess())
                return new OwnedMembers(new ProcessRef(self.Id, self.StartTime, scope),
                    ImmutableArray<ProcessRef>.Empty);
        }

        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
        { return new MachineSampleResult(ReadingStatus.Unavailable, null); }

        public RetireOwnedResult Retire(RetireOwnedRequest request, CancellationToken cancellation)
        { return new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty); }

        public KickAnswer Kick(KickRequest request) { return new KickAnswer(KickStatus.Busy); }
        public ScriptStopAnswer AnswerTimeout(ScriptStopRequest request) { return ScriptStopAnswer.NoOutstanding; }
        public SettlementAnswer ReadSettlement(SettlementRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("this activation declares no predecessor"); }
        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("this Live course requests no process observation"); }
        public LaunchResult Launch(LaunchRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("the controlled browser acquires no process"); }
        public RegisterResult Register(RegisterRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("the controlled browser adopts no process"); }
        public ExitPinRelease ReleaseExited(ProcessRef process, MonotonicCut cut, CancellationToken cancellation)
        { throw new NotSupportedException("no process pin is acquired in this course"); }
        public ContainedMembersResult ObserveContainedMembers(OwnedScope scope, MonotonicCut cut,
            CancellationToken cancellation)
        { throw new NotSupportedException("no owned Job is acquired in this course"); }
    }
}
