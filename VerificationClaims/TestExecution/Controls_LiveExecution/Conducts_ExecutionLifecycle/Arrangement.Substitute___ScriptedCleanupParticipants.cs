//◆ Scope: Scripts browser intervention, independent observation ledgers, stop requests and cleanup joins.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    //◆ BoundInference:
    //◆   From:       Scripted stop and retirement.
    //◆   Warrants:   The request and observed join are independent.
    //◆   LeavesOpen: Physical browser, capture or process cleanup.
    internal sealed class ScriptedCleanupParticipants : ICaptureControl, IBrowserSessions, IBrowserEffects,
        IOwnedProcessControl, IOwnedProcessRead
    {
        private readonly ProcessRef _self;
        private readonly TimeProvider _time;

        internal ScriptedCleanupParticipants(ProcessRef self, TimeProvider time)
        { _self = self; _time = time; }

        internal List<ObservationTime> CaptureStopRequests { get; } = new List<ObservationTime>();
        internal List<bool> FailureTailOffers { get; } = new List<bool>();
        internal List<ObservationTime> CaptureRetireCutoffs { get; } = new List<ObservationTime>();
        internal List<MonotonicCut> InterveneCuts { get; } = new List<MonotonicCut>();
        internal int CaptureStartCalls { get; private set; }
        internal int CaptureRetireCalls { get; private set; }
        internal int BrowserRetireCalls { get; private set; }
        internal int StopsBeforeBrowserRetire { get; private set; }
        internal int ProcessRetireCalls { get; private set; }
        internal int InterveneCalls { get; private set; }
        internal int MembersReadCalls { get; private set; }
        internal CaptureStanding CaptureRetirement { get; set; } = CaptureStanding.Retired;
        internal RecordFault CaptureRetirementFault { get; set; }
        internal BrowserRetireStatus BrowserRetirement { get; set; } = BrowserRetireStatus.Retired;
        internal RetireOwnedStatus ProcessRetirement { get; set; } = RetireOwnedStatus.Retired;
        //◆ Invariant:    Each applies only to an Owed answer, as the real owners report it.
        internal bool BrowserReleaseEligible { get; set; }
        internal bool ProcessStopAccepted { get; set; }
        //◆ Invariant:    Record each caller's ending flag in call order.
        internal List<bool> BrowserEndingFlags { get; } = new List<bool>();
        internal List<bool> ProcessEndingFlags { get; } = new List<bool>();
        internal BrowserInterveneStatus Intervention { get; set; } = BrowserInterveneStatus.ClosedBeforeAdmission;
        //◆ Precondition: Existing cases have no selected response profile; new policy cases state their reading.
        internal ResponsePolicyClosure ResponsePolicy { get; set; }
            = new ResponsePolicyClosure(ResponsePolicyClosureKind.Unprofiled, null);
        internal Action BeforeInterveneAnswer { get; set; }
        internal CaptureClosure Closure { get; set; }
        internal bool CaptureStartThrows { get; set; }
        //◆ Invariant:    Record the reached fault entry before throwing.
        internal bool BrowserRetireThrows { get; set; }
        internal bool CaptureStopThrows { get; set; }
        internal List<BrowserLoss> Losses { get; } = new List<BrowserLoss>();
        internal List<long> BoundaryReads { get; } = new List<long>();
        internal BoundaryReadingStatus BoundaryReading { get; set; } = BoundaryReadingStatus.Read;
        //◆ BoundInference:
        //◆   From:       Capture call journal.
        //◆   Warrants:   Relative order of stop, execution boundary and retirement.
        internal List<string> CaptureJournal { get; } = new List<string>();
        internal List<LifecycleFact> BoundaryCauses { get; } = new List<LifecycleFact>();
        internal List<LifecycleFact> AdmittedBoundaryCauses { get; } = new List<LifecycleFact>();
        internal List<MonotonicCut> BoundaryCuts { get; } = new List<MonotonicCut>();
        internal CaptureStanding BoundaryStanding { get; set; } = CaptureStanding.Recorded;
        private bool _retired;
        internal List<SessionDiagnosticEvent> SessionDiagnostics { get; } = new List<SessionDiagnosticEvent>();
        internal List<long> DiagnosticReads { get; } = new List<long>();
        internal List<MonotonicCut> AdmittedDiagnosticCuts { get; } = new List<MonotonicCut>();
        internal SessionDiagnosticsReadingStatus DiagnosticsReading { get; set; } = SessionDiagnosticsReadingStatus.Read;
        internal DiagnosticsCollection Collection { get; set; } = DiagnosticsCollection.Observed;
        internal int CallbacksActing { get; set; }
        //◆ Invariant:    Script running totals and exactness independently of retained events. An absent Received
        //◆               override uses ledger length.
        internal long? Received { get; set; }
        internal long Dropped { get; set; }
        internal long DroppedBytes { get; set; }
        internal bool CountsExact { get; set; } = true;
        internal bool Retired { get; set; }
        //◆ Invariant:    Hold a diagnostics read, bounded, until the case releases it. The fake owns no timer or
        //◆               thread.
        internal ManualResetEventSlim ReadHeld { get; } = new ManualResetEventSlim(true);
        //◆ BoundInference:
        //◆   From:       ReadEntered signalled.
        //◆   Warrants:   A diagnostics read reached the hold barrier.
        internal ManualResetEventSlim ReadEntered { get; } = new ManualResetEventSlim(false);
        internal Exception HoldFailure { get; private set; }

        public CaptureAnswer StartCapture(ActivationSnapshot activation, MonotonicCut executionCut,
            MonotonicCut cut, CancellationToken cancellation)
        {
            CaptureStartCalls++;
            CaptureJournal.Add("start");
            if (CaptureStartThrows)
                throw new InvalidOperationException("Scripted capture degradation at activation.");
            return new CaptureAnswer(CaptureStanding.Started, null, RecordFault.None, null);
        }

        //◆ Invariant:    A stopped but unretired capture still admits a window on a live cut. Retirement or an ended
        //◆               cut refuses it. Record the exact cause received.
        public CaptureAnswer RecordExecutionBoundary(LifecycleFact cause, MonotonicCut cut,
            CancellationToken cancellation)
        {
            CaptureJournal.Add("boundary");
            BoundaryCauses.Add(cause);
            BoundaryCuts.Add(cut);
            if (_retired)
                return new CaptureAnswer(CaptureStanding.Refused, null, RecordFault.Closed,
                    "capture already retired");
            if (cut.Lapsed(_time.GetElapsedTime(cut.EntryTimestamp)))
                return new CaptureAnswer(CaptureStanding.Refused, null, RecordFault.Unestablished,
                    "received cut already lapsed");
            if (BoundaryStanding == CaptureStanding.Recorded || BoundaryStanding == CaptureStanding.Owed)
                AdmittedBoundaryCauses.Add(cause);
            return new CaptureAnswer(BoundaryStanding, null, RecordFault.None, null);
        }

        public void CompleteVerificationStill(VerificationStillNeed need, VerificationStillImage image,
            MonotonicCut cut, CancellationToken cancellation) { }

        public CaptureAnswer RecordCommandBoundary(CommandReference command, BoundaryPhase phase,
            TriggerClass? triggerClass, bool verification, ObservationTime observed,
            MonotonicCut cut, CancellationToken cancellation, TimeSpan? admittedOperationBudget = null)
        { throw new NotSupportedException("Capture window admission is a separate owed increment."); }

        public CaptureAnswer StopCaptureSources(ObservationTime sourceCutoff, bool permitFailureTail = false)
        {
            CaptureStopRequests.Add(sourceCutoff);
            FailureTailOffers.Add(permitFailureTail);
            CaptureJournal.Add("stop");
            if (CaptureStopThrows)
                throw new InvalidOperationException("Scripted capture stop-request failure.");
            return new CaptureAnswer(CaptureStanding.StopRequested, null, RecordFault.None, null);
        }

        //◆ Invariant:    Only a Retired answer closes capture window admission. A stop request leaves it open.
        public CaptureAnswer RetireCapture(TerminalSnapshot terminal, ObservationTime sourceCutoff,
            MonotonicCut cut, CancellationToken cancellation, ObservationTime frameDecisionObserved = null)
        {
            CaptureRetireCalls++;
            CaptureRetireCutoffs.Add(sourceCutoff);
            CaptureJournal.Add("retire");
            if (CaptureRetirement == CaptureStanding.Retired) _retired = true;
            return new CaptureAnswer(CaptureRetirement, Closure, CaptureRetirementFault, null);
        }

        public SessionAnswer EstablishSession(EstablishSessionRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("Session establishment belongs to the authored-line owner."); }

        public SessionEndAnswer EndSession(EndSessionRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("Session ending belongs to the authored-line owner."); }

        //◆ Invariant:    Diagnostic and loss ledgers have separate cursors. Scripted diagnostics supply their own
        //◆               collection standing.
        public SessionDiagnosticsReading ReadSessionDiagnostics(ReadSessionDiagnosticsRequest request, CancellationToken cancellation)
        {
            DiagnosticReads.Add(request.AfterSequence);
            ReadEntered.Set();
            if (!ReadHeld.Wait(TimeSpan.FromSeconds(30)))
            {
                HoldFailure = HoldFailure ?? new TimeoutException("The held diagnostics read was never released.");
                throw HoldFailure;
            }
            CutEnd end = request.Cut.End(_time.GetElapsedTime(request.Cut.EntryTimestamp),
                cancellation.IsCancellationRequested);
            if (end != CutEnd.None)
                return new SessionDiagnosticsReading(end == CutEnd.Expired
                    ? SessionDiagnosticsReadingStatus.Expired : SessionDiagnosticsReadingStatus.Cancelled,
                    ImmutableArray<SessionDiagnosticEvent>.Empty, request.AfterSequence,
                    DiagnosticsCollection.NotApplicable, 0, 0, 0, false, 0, false);
            AdmittedDiagnosticCuts.Add(request.Cut);
            if (DiagnosticsReading != SessionDiagnosticsReadingStatus.Read)
                return new SessionDiagnosticsReading(DiagnosticsReading, ImmutableArray<SessionDiagnosticEvent>.Empty, 0,
                    DiagnosticsCollection.NotApplicable, 0, 0, 0, false, 0, false);
            List<SessionDiagnosticEvent> after = new List<SessionDiagnosticEvent>();
            long lastSeen = 0;
            for (int index = 0; index < SessionDiagnostics.Count; index++)
            {
                SessionDiagnosticEvent each = SessionDiagnostics[index];
                if (each.Sequence > lastSeen) lastSeen = each.Sequence;
                if (each.Sequence > request.AfterSequence) after.Add(each);
            }
            return new SessionDiagnosticsReading(SessionDiagnosticsReadingStatus.Read,
                ImmutableArray.Create(after.ToArray()), lastSeen, Collection,
                Received.HasValue ? Received.Value : SessionDiagnostics.Count,
                Dropped, DroppedBytes, CountsExact, CallbacksActing, Retired);
        }

        //◆ Invariant:    Read losses after the caller's cursor in retained order, even after retirement.
        public BrowserBoundaryReading ReadBoundary(ReadBoundaryRequest request, CancellationToken cancellation)
        {
            BoundaryReads.Add(request.AfterSequence);
            if (BoundaryReading != BoundaryReadingStatus.Read)
                return new BrowserBoundaryReading(BoundaryReading, ImmutableArray<BrowserLoss>.Empty, 0);
            List<BrowserLoss> after = new List<BrowserLoss>();
            long last = 0;
            for (int index = 0; index < Losses.Count; index++)
            {
                BrowserLoss loss = Losses[index];
                if (loss.Sequence > last) last = loss.Sequence;
                if (loss.Sequence > request.AfterSequence) after.Add(loss);
            }
            return new BrowserBoundaryReading(BoundaryReadingStatus.Read, ImmutableArray.Create(after.ToArray()),
                last);
        }

        public BrowserRetireAnswer RetireBrowser(RetireBrowserRequest request, CancellationToken cancellation)
        {
            BrowserRetireCalls++;
            BrowserEndingFlags.Add(request.ReleaseEligibilityEndsWait);
            StopsBeforeBrowserRetire = CaptureStopRequests.Count;
            if (BrowserRetireThrows)
                throw new InvalidOperationException("Scripted browser retirement failure.");
            return new BrowserRetireAnswer(BrowserRetirement, ImmutableArray<ProcessRef>.Empty, 0, 0,
                default(ImmutableArray<BrowserProfileCleanup>), new BrowserRetirementObservation(BrowserRetirement == BrowserRetireStatus.Retired
                    ? BrowserRetirementPrerequisite.None : BrowserRetirementPrerequisite.ActivityJoin), null,
                BrowserRetirement == BrowserRetireStatus.Owed && BrowserReleaseEligible);
        }

        public VerificationImageAnswer CaptureVerificationImage(SessionRef session, MonotonicCut cut,
            CancellationToken cancellation)
        {
            return new VerificationImageAnswer(VerificationImageStanding.Unavailable);
        }

        public EffectFacts Perform(PerformRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("Provider effects belong to the authored-line owner."); }

        public BrowserInterveneAnswer Intervene(BrowserInterveneRequest request, CancellationToken cancellation)
        {
            InterveneCalls++;
            InterveneCuts.Add(request.Cut);
            Action before = BeforeInterveneAnswer;
            BeforeInterveneAnswer = null;
            before?.Invoke();
            return new BrowserInterveneAnswer(Intervention, null, ResponsePolicy);
        }

        public LaunchResult Launch(LaunchRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("The lifecycle launches no process."); }

        public RegisterResult Register(RegisterRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("The lifecycle adopts no process."); }

        internal Action BeforeProcessRetirement { get; set; }
        public RetireOwnedResult Retire(RetireOwnedRequest request, CancellationToken cancellation)
        {
            BeforeProcessRetirement?.Invoke();
            ProcessRetireCalls++;
            ProcessEndingFlags.Add(request.StopAcceptedEndsWait);
            return new RetireOwnedResult(ProcessRetirement, ImmutableArray<ProcessRef>.Empty,
                ProcessRetirement == RetireOwnedStatus.Owed && ProcessStopAccepted);
        }

        public ExitPinRelease ReleaseExited(ProcessRef process, MonotonicCut cut, CancellationToken cancellation)
        { throw new NotSupportedException("Pin release is the owned-process owner's own course."); }

        public ContainedMembersResult ObserveContainedMembers(OwnedScope scope, MonotonicCut cut,
            CancellationToken cancellation)
        { throw new NotSupportedException("Contained membership is not this increment's course."); }

        public OwnedMembers ReadMembers(OwnedScope scope)
        {
            MembersReadCalls++;
            return new OwnedMembers(_self, ImmutableArray<ProcessRef>.Empty);
        }
    }
}
