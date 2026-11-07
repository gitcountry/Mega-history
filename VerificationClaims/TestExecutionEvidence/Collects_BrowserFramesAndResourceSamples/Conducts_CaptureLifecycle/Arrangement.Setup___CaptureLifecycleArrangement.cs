//◆ Owns one composed capture, its controlled ports, their ordered call journal and every held gate's release.
//◆ Best-known arts: per-case isolation; recorded interaction order; release and join before asserting.
//◇ Minimal sufficiency: plain value builders and one journal replace a configurable harness or shared fixture.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    //◆ Each instance owns a fresh execution identity, its own five controlled ports and the gates and threads a
    //◆  case holds, so concurrent cases share no port, journal, capture or identity. Its clock is the real
    //◆  system clock unless a case supplies a scripted one, whose reading moves only when that case moves it.
    internal sealed class CaptureLifecycleArrangement
    {
        private const string ClockDomain = "clock-domain-mi31";
        //◆ The join bound of a held port call this arrangement owns. It bounds the observation, not the work:
        //◆  an unjoined thread is reported, never reported as ended.
        private static readonly TimeSpan HeldJoinBound = TimeSpan.FromSeconds(60);
        private readonly List<Thread> _threads = new List<Thread>();
        private readonly List<ManualResetEventSlim> _gates = new List<ManualResetEventSlim>();

        internal CaptureLifecycleArrangement(string caseName) : this(caseName, TimeProvider.System)
        {
        }

        //◆ The capture and every cut this arrangement stamps read this one clock, so a case lapses a cut at
        //◆  the step it chooses by moving that clock, never by waiting on the host.
        internal CaptureLifecycleArrangement(string caseName, TimeProvider clock)
        {
            Clock = clock;
            CaseName = caseName;
            ExecutionId = "exec-" + caseName + "-" + Guid.NewGuid().ToString("N");
            Binding = new ExecutionBinding(new StorageRoot("root-" + caseName), ExecutionId,
                "activation-" + caseName);
            Journal = new Calls();
            Record = new CaptureRecord(Journal);
            Pool = new FramePoolPorts(Journal);
            Stream = new FrameStreamControl(Journal);
            Series = new SeriesControl(Journal);
            Rules = new WindowRuleCalls(Journal);
        }

        internal string CaseName { get; }
        internal string ExecutionId { get; }
        internal ExecutionBinding Binding { get; }
        internal Calls Journal { get; }
        internal CaptureRecord Record { get; }
        internal FramePoolPorts Pool { get; }
        internal FrameStreamControl Stream { get; }
        internal SeriesControl Series { get; }
        internal WindowRuleCalls Rules { get; }
        internal TimeProvider Clock { get; }
        internal string Domain { get { return ClockDomain; } }

        //◆ The capture as this unit's own factory composes it: the controlled ports and one real pending-state
        //◆  owner the factory creates, reached only through the public control surface.
        internal ICaptureControl Capture()
        {
            return UnitFactory.Create(Record, Stream, Pool, Pool, Pool, Pool, Series, Rules, Clock);
        }

        //◆ A separate pending-state owner for the cases that exercise the State owner's own priority
        //◆  arithmetic. It is not the instance inside Capture(): a case using both says which it observes.
        internal CapturePending Pending()
        {
            return new CapturePending();
        }

        //◆ A Resolved activation whose frozen terms carry exactly the obligations a case states and the owed
        //◆  bound it exercises; every other term is an ordinary valid value.
        internal ActivationSnapshot Activation(int maxOwedRecords, params EvidenceObligation[] obligations)
        {
            var terms = new PolicyTerms(EvidenceSettingsSchema.Current,
                ImmutableArray.Create(obligations),
                new CaptureTerms(TimeSpan.FromMilliseconds(250), 1280, 720, 70, 400000L,
                    TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 400, 50, 8000, 100000000L, 0L,
                    TimeSpan.FromSeconds(1), maxOwedRecords),
                new VideoSpecification(960, 600, 4, 700000, 300000000L),
                new AdmissionTerms(55, 85, "mega-video", TimeSpan.FromSeconds(30)));
            return Snapshot(new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "policy-digest-1", terms,
                InvalidSettingsReason.None));
        }

        //◆ The activation of a run whose settings file is absent: NoConfiguredCoverage legitimately carries no
        //◆  terms and no obligation at all. The resource series is still every run's own obligation (REQ-016
        //◆  O75), so a capture started from this activation must still start it.
        internal ActivationSnapshot NoCoverageActivation()
        {
            return Snapshot(new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage, null, null,
                InvalidSettingsReason.None));
        }

        //◆ An activation whose policy could not be resolved: unknown coverage, which is a different fact from
        //◆  a deliberately empty obligation set.
        internal ActivationSnapshot UnknownCoverageActivation()
        {
            return Snapshot(new FrozenPolicyResolution(FrozenPolicyKind.Invalid, "policy-digest-bad", null,
                InvalidSettingsReason.Malformed));
        }

        internal static EvidenceObligation Video(TriggerClass triggerClass, EvidenceRequirement requirement)
        {
            return new EvidenceObligation(EvidenceSourceKind.FailureVideo, requirement, triggerClass);
        }

        internal static EvidenceObligation Stills(EvidenceRequirement requirement)
        {
            return new EvidenceObligation(EvidenceSourceKind.VerificationStills, requirement, null);
        }

        //◆ A class-scoped obligation that consumes no frame: it must not make a trigger class ask for footage.
        internal static EvidenceObligation Diagnostics(TriggerClass triggerClass)
        {
            return new EvidenceObligation(EvidenceSourceKind.LifecycleObservations, EvidenceRequirement.Required,
                triggerClass);
        }

        internal static EvidenceObligation Series_(EvidenceRequirement requirement)
        {
            return new EvidenceObligation(EvidenceSourceKind.ResourceSeries, requirement, null);
        }

        internal CommandReference Command(string admissionId, long sequence)
        {
            return new CommandReference(ExecutionId, admissionId, sequence);
        }

        //◆ An observed point in this arrangement's clock domain, with a UTC bracket.
        internal ObservationTime Sample(long tick)
        {
            return new ObservationTime(ClockDomain, true, tick, tick, Disposition.Observed, Moment(11),
                Moment(12), TimeShape.Point, TimeSpan.FromMilliseconds(1));
        }

        //◆ A derived mathematical coordinate, as a window rule produces: no known source and no UTC claim.
        internal ObservationTime Derived(long tick)
        {
            return new ObservationTime(ClockDomain, false, 0L, tick, Disposition.Unavailable,
                default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromMilliseconds(1));
        }

        internal ProtectionSpec Protection(long fromTick, long capTicks)
        {
            return new ProtectionSpec(Derived(fromTick), TimeSpan.FromTicks(capTicks));
        }

        internal WindowDecision Window(long fromTick, long toTick, bool clamped)
        {
            return new WindowDecision(WindowDecisionKind.Window, Derived(fromTick), Derived(toTick), clamped);
        }

        internal WindowDecision Unestablished()
        {
            return new WindowDecision(WindowDecisionKind.Unestablished, null, null, false);
        }

        //◆ A frame the pool reports as retained and written: the exact reference a window may promise.
        internal FrameReference Frame(long sequence, long tick)
        {
            string name = "frame-" + sequence.ToString("D4", CultureInfo.InvariantCulture);
            return new FrameReference(name, "frames/" + name + ".jpg",
                new ContentBinding(40L, "digest-" + sequence.ToString(CultureInfo.InvariantCulture)),
                new ObservedSession("session-1", 2), Sample(tick), Sample(tick), FrameRepresentation.Observed,
                sequence);
        }

        //◆ A resource sample whose machine readings are deliberately absent and whose own process reading is
        //◆  unavailable: a capture that normalized, replaced or dropped such a sample would change these values.
        internal ResourceSample UnknownSample(string tickId, long tick)
        {
            var own = ImmutableArray.Create(new ProcessResources(
                new ParticipantIdentity(4120, Moment(11), "runtime-host"),
                new Measured<double>(Disposition.Unavailable, 0d),
                new Measured<TimeSpan>(Disposition.Unavailable, TimeSpan.Zero),
                new Measured<long>(Disposition.Observed, 0L),
                new Measured<long>(Disposition.Absent, 0L),
                new Measured<long>(Disposition.Absent, 0L)));
            return new ResourceSample(tickId, new Measured<double>(Disposition.Observed, 0d),
                new Measured<TimeSpan>(Disposition.Absent, TimeSpan.Zero),
                new Measured<TimeSpan>(Disposition.Absent, TimeSpan.Zero),
                new Measured<long>(Disposition.Unavailable, 0L),
                new Measured<long>(Disposition.Unavailable, 0L),
                new Measured<long>(Disposition.Observed, 0L), own, Sample(tick));
        }

        internal TerminalSnapshot Terminal(TerminalOutcome outcome)
        {
            return new TerminalSnapshot("terminal-1", outcome, 7L, 3L, Sample(900000L),
                new TerminalBasis(BasisKind.Command, "command-fact-1"));
        }

        internal GapFact Gap(string identity, GapKind kind)
        {
            return new GapFact(identity, EvidenceSourceKind.ResourceSeries.ToString(),
                EvidenceSourceKind.ResourceSeries, kind,
                "the series reported this span", null, null,
                new MissingExtent(Sample(100000L), Sample(200000L), "the reported span"),
                Series_(EvidenceRequirement.Required), Sample(200000L));
        }

        internal VideoJob Job(string jobId, params string[] windowIds)
        {
            return new VideoJob(jobId, "policy-digest-1", ClockDomain, 1000L, 9000L,
                ImmutableArray.Create(windowIds));
        }

        //◆ A live operation cut with ample room; a case needing an ended cut uses Lapsed.
        internal MonotonicCut Cut()
        {
            return new MonotonicCut(Clock.GetTimestamp(), TimeSpan.FromMinutes(2));
        }

        //◆ A zero bound is lapsed from its first reading, which establishes the elapsed-first boundary
        //◆  positively rather than by waiting on a clock.
        internal MonotonicCut Lapsed()
        {
            return new MonotonicCut(Clock.GetTimestamp(), TimeSpan.Zero);
        }

        //◆ A gate this arrangement owns and always releases in its own cleanup, whether the case released it,
        //◆  failed before releasing it or never reached it.
        internal ManualResetEventSlim Gate()
        {
            var gate = new ManualResetEventSlim(false);
            _gates.Add(gate);
            return gate;
        }

        //◆ Runs one call of the subject on its own thread so a case can observe whether a second public call
        //◆  progresses while a port is held. The thread is owned here and joined in cleanup.
        internal Thread Start(Action body)
        {
            var thread = new Thread(delegate () { body(); });
            thread.IsBackground = true;
            _threads.Add(thread);
            thread.Start();
            return thread;
        }

        internal bool Joined(Thread thread)
        {
            return thread.Join(HeldJoinBound);
        }

        //◆ Runs one case over this arrangement and then its cleanup, preserving both: the case's primary
        //◆  failure is always reported together with any cleanup failure.
        //◇ A using block, or a cleanup that threw, would replace the case's primary failure and hide the defect
        //◇ the case actually found.
        internal void Run(Action body)
        {
            Exception primary = null;
            try { body(); }
            catch (Exception failure) { primary = failure; }
            string cleanup = Cleanup();
            if (cleanup != null)
            {
                if (primary != null) throw new AggregateException(cleanup, primary);
                throw new InvalidOperationException(cleanup);
            }
            //◆ The case's own failure reaches the runner with its ORIGINAL stack, which is the diagnostic path
            //◆  for every case here; a bare rethrow would replace that stack with this line.
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
        }

        //◆ Releases every owned gate first, so a held port call can return, then joins every owned thread
        //◆  within its bound and reports what did not end. Nothing is reported as ended that was not joined.
        internal string Cleanup()
        {
            var failures = new List<string>();
            for (int i = 0; i < _gates.Count; i++) _gates[i].Set();
            for (int i = 0; i < _threads.Count; i++)
                if (!_threads[i].Join(HeldJoinBound))
                    failures.Add("an owned case thread did not end within its join bound, so it may still act");
            if (failures.Count == 0)
                for (int i = 0; i < _gates.Count; i++) _gates[i].Dispose();
            _threads.Clear();
            if (failures.Count == 0) return null;
            return "Owned capture-case cleanup was not confirmed: " + string.Join("; ", failures);
        }

        private ActivationSnapshot Snapshot(FrozenPolicyResolution policy)
        {
            return new ActivationSnapshot(Binding, "invocation-1",
                new ExternalReferences("run-7", "SuiteA.PageB", "attempt-2"),
                new LifecycleSettings(TimeSpan.FromMinutes(20), false, 3, true), policy,
                new DeadlineCoordinates(880000000L, ClockDomain, TimeSpan.FromMinutes(20)),
                new ParticipantIdentity(4120, Moment(11), "runtime-host"),
                new ParticipantIdentity(915, Moment(3), "runner"), Sample(500000L), 1L, "meaning-digest-1");
        }

        private static DateTimeOffset Moment(int hour)
        {
            return new DateTimeOffset(2026, 10, 31, hour, 15, 0, 0, TimeSpan.FromHours(1));
        }

        //◆ The ordered record of the port calls the capture actually made, which is how a case states an
        //◆  ordering promise (a promise before a reclamation, a closure before its jobs) rather than inferring
        //◆  it from counts. Every port writes through this one monitor, so two case threads observe one order.
        internal sealed class Calls
        {
            private readonly object _gate = new object();
            private readonly List<string> _entries = new List<string>();

            internal void Note(string entry)
            {
                lock (_gate) { _entries.Add(entry); }
            }

            internal string[] Entries
            {
                get { lock (_gate) { return _entries.ToArray(); } }
            }

            internal int Count(string entry)
            {
                lock (_gate)
                {
                    int count = 0;
                    for (int i = 0; i < _entries.Count; i++) if (_entries[i] == entry) count++;
                    return count;
                }
            }

            //◆ True when the first `earlier` entry precedes the first `later` one and both actually happened.
            //◆  A missing entry is never an order: it answers false.
            internal bool Before(string earlier, string later)
            {
                lock (_gate)
                {
                    int first = IndexOf(earlier);
                    int second = IndexOf(later);
                    return first >= 0 && second >= 0 && first < second;
                }
            }

            private int IndexOf(string entry)
            {
                for (int i = 0; i < _entries.Count; i++) if (_entries[i] == entry) return i;
                return -1;
            }
        }
    }
}
