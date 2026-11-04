//◆ Scripts the foreground cleanup participants' stop requests and their separate observed-join standings.
//◆ Best-known arts: request distinct from observed join; explicit resource ownership.
//◇ Minimal sufficiency: it scripts standings only; no real Chrome, capture or owned process is involved here.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    //◆ A stop request and an observed join are separate recorded facts here, so a case can arrange a requested
    //◆ stop whose join is still owed and observe that no release follows.
    internal sealed class ScriptedCleanupParticipants : ICaptureControl, IBrowserSessions, IBrowserEffects,
        IOwnedProcessControl, IOwnedProcessRead
    {
        private readonly ProcessRef _self;
        private readonly TimeProvider _time;

        internal ScriptedCleanupParticipants(ProcessRef self, TimeProvider time)
        { _self = self; _time = time; }

        internal List<ObservationTime> CaptureStopRequests { get; } = new List<ObservationTime>();
        internal List<ObservationTime> CaptureRetireCutoffs { get; } = new List<ObservationTime>();
        internal List<MonotonicCut> InterveneCuts { get; } = new List<MonotonicCut>();
        internal int CaptureStartCalls { get; private set; }
        internal int CaptureRetireCalls { get; private set; }
        internal int BrowserRetireCalls { get; private set; }
        internal int ProcessRetireCalls { get; private set; }
        internal int InterveneCalls { get; private set; }
        internal int MembersReadCalls { get; private set; }
        internal CaptureStanding CaptureRetirement { get; set; } = CaptureStanding.Retired;
        internal BrowserRetireStatus BrowserRetirement { get; set; } = BrowserRetireStatus.Retired;
        internal RetireOwnedStatus ProcessRetirement { get; set; } = RetireOwnedStatus.Retired;
        internal BrowserInterveneStatus Intervention { get; set; } = BrowserInterveneStatus.ClosedBeforeAdmission;
        internal CaptureClosure Closure { get; set; }
        internal bool CaptureStartThrows { get; set; }
        //◆ A scripted throw establishes the fault entry point positively; the participant still records that the
        //◆ call reached it, so an assertion can tell a reached fault from a call that never happened.
        internal bool BrowserRetireThrows { get; set; }
        internal bool CaptureStopThrows { get; set; }
        //◆ The browser's own retained loss ledger and the sequences each read asked to start after.
        internal List<BrowserLoss> Losses { get; } = new List<BrowserLoss>();
        internal List<long> BoundaryReads { get; } = new List<long>();
        internal BoundaryReadingStatus BoundaryReading { get; set; } = BoundaryReadingStatus.Read;
        //◆ One ordered journal of this capture owner's own lifetime calls, so a case can observe the required
        //◆ order of stop, execution boundary and retirement instead of only their counts.
        internal List<string> CaptureJournal { get; } = new List<string>();
        //◆ The exact cause facts the producer asked windows for, in order, kept as received.
        internal List<LifecycleFact> BoundaryCauses { get; } = new List<LifecycleFact>();
        internal List<MonotonicCut> BoundaryCuts { get; } = new List<MonotonicCut>();
        //◆ The standing a recorded window answers with while this capture is still admitting.
        internal CaptureStanding BoundaryStanding { get; set; } = CaptureStanding.Recorded;
        private bool _retired;
        internal List<SessionDiagnosticEvent> SessionDiagnostics { get; } = new List<SessionDiagnosticEvent>();
        internal List<long> DiagnosticReads { get; } = new List<long>();
        internal SessionDiagnosticsReadingStatus DiagnosticsReading { get; set; } = SessionDiagnosticsReadingStatus.Read;
        //◆ The collection standing and the count of callbacks still inside the producer at the reading, scripted
        //◆ so a case can hand back an explicitly incomplete span and show it is carried rather than flattened.
        internal DiagnosticsCollection Collection { get; set; } = DiagnosticsCollection.Observed;
        internal int CallbacksActing { get; set; }
        //◆ The observer's own running totals and exactness, scripted so a case can report a real budget-refused
        //◆ omission. Received defaults to null meaning "as many as this ledger holds"; a case that wants a
        //◆ total differing from the retained count, as a real producer's would after a drop, sets it.
        internal long? Received { get; set; }
        internal long Dropped { get; set; }
        internal long DroppedBytes { get; set; }
        internal bool CountsExact { get; set; } = true;
        internal bool Retired { get; set; }

        public CaptureAnswer StartCapture(ActivationSnapshot activation, MonotonicCut executionCut,
            MonotonicCut cut, CancellationToken cancellation)
        {
            CaptureStartCalls++;
            CaptureJournal.Add("start");
            if (CaptureStartThrows)
                throw new InvalidOperationException("Scripted capture degradation at activation.");
            return new CaptureAnswer(CaptureStanding.Started, null, RecordFault.None, null);
        }

        //◆ Records a window for the cause this producer owns. A stopped-but-unretired capture still admits one;
        //◆ once this capture has actually retired it refuses truthfully rather than accepting late footage, so a
        //◆ producer that asked out of order is visible instead of silently green.
        //◆ A received cut already lapsed against this arranged clock is refused the same way a real capture
        //◆ owner refuses a late admission: a nonzero EntryTimestamp alone is never accepted as proof that the
        //◆ caller handed over a live budget rather than a stale or foreign one.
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
            return new CaptureAnswer(BoundaryStanding, null, RecordFault.None, null);
        }

        public CaptureAnswer RecordCommandBoundary(CommandReference command, BoundaryPhase phase,
            TriggerClass? triggerClass, bool verification, TimeSpan lineTimeout, ObservationTime observed,
            MonotonicCut cut, CancellationToken cancellation)
        { throw new NotSupportedException("Capture window admission is a separate owed increment."); }

        public CaptureAnswer StopCaptureSources(ObservationTime sourceCutoff)
        {
            CaptureStopRequests.Add(sourceCutoff);
            CaptureJournal.Add("stop");
            if (CaptureStopThrows)
                throw new InvalidOperationException("Scripted capture stop-request failure.");
            return new CaptureAnswer(CaptureStanding.StopRequested, null, RecordFault.None, null);
        }

        //◆ A stop request is not a physical join: only an answered Retired standing actually retires this
        //◆ capture, and only then does it stop admitting a boundary window.
        public CaptureAnswer RetireCapture(TerminalSnapshot terminal, ObservationTime sourceCutoff,
            MonotonicCut cut, CancellationToken cancellation)
        {
            CaptureRetireCalls++;
            CaptureRetireCutoffs.Add(sourceCutoff);
            CaptureJournal.Add("retire");
            if (CaptureRetirement == CaptureStanding.Retired) _retired = true;
            return new CaptureAnswer(CaptureRetirement, Closure, RecordFault.None, null);
        }

        public SessionAnswer EstablishSession(EstablishSessionRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("Session establishment belongs to the authored-line owner."); }

        public SessionEndAnswer EndSession(EndSessionRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("Session ending belongs to the authored-line owner."); }

        //◆ A retained diagnostic ledger with its OWN cursor, deliberately separate from the loss ledger above:
        //◆ a case can then show that reading one order never moves the other's. This substitute's scope stays a
        //◆ scripted ledger; it infers no collection standing of its own.
        public SessionDiagnosticsReading ReadSessionDiagnostics(ReadSessionDiagnosticsRequest request, CancellationToken cancellation)
        {
            DiagnosticReads.Add(request.AfterSequence);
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

        //◆ A retained loss ledger in first-observed order, read from after the caller's own sequence exactly as
        //◆ the real reading promises. It keeps every loss readable after retirement and drops none.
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
            if (BrowserRetireThrows)
                throw new InvalidOperationException("Scripted browser retirement failure.");
            return new BrowserRetireAnswer(BrowserRetirement, ImmutableArray<ProcessRef>.Empty, 0, 0,
                new BrowserRetirementObservation(BrowserRetirement == BrowserRetireStatus.Retired
                    ? BrowserRetirementPrerequisite.None : BrowserRetirementPrerequisite.ActivityJoin), null);
        }

        public EffectFacts Perform(PerformRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("Provider effects belong to the authored-line owner."); }

        public BrowserInterveneAnswer Intervene(BrowserInterveneRequest request, CancellationToken cancellation)
        {
            InterveneCalls++;
            InterveneCuts.Add(request.Cut);
            return new BrowserInterveneAnswer(Intervention, null);
        }

        public LaunchResult Launch(LaunchRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("The lifecycle launches no process."); }

        public RegisterResult Register(RegisterRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("The lifecycle adopts no process."); }

        public InterveneResult Intervene(InterveneRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("Process intervention is not this increment's course."); }

        internal Action BeforeProcessRetirement { get; set; }
        public RetireOwnedResult Retire(RetireOwnedRequest request, CancellationToken cancellation)
        {
            BeforeProcessRetirement?.Invoke();
            ProcessRetireCalls++;
            return new RetireOwnedResult(ProcessRetirement, ImmutableArray<ProcessRef>.Empty);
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
