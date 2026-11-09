//◆ Scope: Owns the composed capture, its controlled ports, the call journal and the test gates.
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
    //◆ Invariant:    Each case owns its execution identity, ports, journal and held threads.
    internal sealed class CaptureLifecycleArrangement
    {
        private const string ClockDomain = "clock-domain-mi31";
        //◆ BoundInference:
        //◆   From:       A held thread that does not join within the bound.
        //◆   Warrants:   The arrangement reports unconfirmed thread completion.
        private static readonly TimeSpan HeldJoinBound = TimeSpan.FromSeconds(60);
        private readonly List<Thread> _threads = new List<Thread>();
        private readonly List<ManualResetEventSlim> _gates = new List<ManualResetEventSlim>();

        internal CaptureLifecycleArrangement(string caseName) : this(caseName, TimeProvider.System)
        {
        }

        //◆ Invariant:    The capture and all test cuts use the same clock.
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

        //◆ BoundInference:
        //◆   From:       Capture() through the unit factory.
        //◆   Warrants:   The control surface uses the real pending-state owner with controlled ports.
        internal ICaptureControl Capture()
        {
            return UnitFactory.Create(Record, Stream, Pool, Pool, Pool, Pool, Series, Rules, Clock);
        }

        //◆ Scope:        Pending creates a fresh state owner for the case, separate from the one inside Capture.
        internal CapturePending Pending()
        {
            return new CapturePending();
        }

        internal ActivationSnapshot Activation(int maxOwedRecords, params EvidenceObligation[] obligations)
        {
            return Activation(maxOwedRecords, TimeSpan.Zero, obligations);
        }

        internal ActivationSnapshot Activation(int maxOwedRecords, TimeSpan failureTail,
            params EvidenceObligation[] obligations)
        {
            return Activation(maxOwedRecords, failureTail, null, obligations);
        }

        internal ActivationSnapshot Activation(int maxOwedRecords, TimeSpan failureTail, DeadlineCoordinates deadline,
            params EvidenceObligation[] obligations)
        {
            var terms = new PolicyTerms(EvidenceSettingsSchema.Current,
                ImmutableArray.Create(obligations),
                new CaptureTerms(TimeSpan.FromMilliseconds(250), 1280, 720, 70, 400000L,
                    TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 400, 50, 8000, 100000000L, 0L,
                    TimeSpan.FromSeconds(1), maxOwedRecords, failureTail),
                new VideoSpecification(960, 600, 4, 700000, 300000000L),
                new AdmissionTerms(55, 85, "mega-video", TimeSpan.FromSeconds(30)));
            return Snapshot(new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "policy-digest-1", terms,
                InvalidSettingsReason.None), deadline);
        }

        //◆ BoundInference:
        //◆   From:       An activation with absent settings.
        //◆   Warrants:   NoConfiguredCoverage carries no terms or configured obligations. REQ-016 O75 still
        //◆               requires a resource series for this run.
        internal ActivationSnapshot NoCoverageActivation()
        {
            return Snapshot(new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage, null, null,
                InvalidSettingsReason.None));
        }

        //◆ BoundInference:
        //◆   From:       An activation whose policy could not be resolved.
        //◆   Warrants:   Coverage is unestablished. Unavailable terms do not establish an empty obligation set.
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

        //◆ Invariant:    A diagnostics-only obligation does not consume a frame or request footage.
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

        internal ObservationTime Sample(long tick)
        {
            return new ObservationTime(ClockDomain, true, tick, tick, Disposition.Observed, Moment(11),
                Moment(12), TimeShape.Point, TimeSpan.FromMilliseconds(1));
        }

        //◆ BoundInference:
        //◆   From:       A derived window coordinate.
        //◆   Warrants:   The fixture supplies the receipt coordinate with source time and UTC unavailable.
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

        internal FrameReference Frame(long sequence, long tick)
        {
            string name = "frame-" + sequence.ToString("D4", CultureInfo.InvariantCulture);
            return new FrameReference(name, "frames/" + name + ".jpg",
                new ContentBinding(40L, "digest-" + sequence.ToString(CultureInfo.InvariantCulture)),
                new ObservedSession("session-1", 2), Sample(tick), Sample(tick), FrameRepresentation.Observed,
                sequence);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Supply absent machine values and unavailable process values.
        //◇   Because:    The case distinguishes preserving the sample from normalizing, replacing or dropping it.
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

        internal MonotonicCut Cut()
        {
            return new MonotonicCut(Clock.GetTimestamp(), TimeSpan.FromMinutes(2));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a zero bound for the elapsed-first control.
        //◇   Because:    The cut is already lapsed at its first reading.
        internal MonotonicCut Lapsed()
        {
            return new MonotonicCut(Clock.GetTimestamp(), TimeSpan.Zero);
        }

        //◆ Duty:
        //◆   Actor:      Arrangement.
        //◆   Do:         Release every owned gate during cleanup even when the case fails.
        internal ManualResetEventSlim Gate()
        {
            var gate = new ManualResetEventSlim(false);
            _gates.Add(gate);
            return gate;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Run the held call on a test thread owned by the arrangement.
        //◇   Because:    A second public call can be observed while the first port is held.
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

        //◆ Duty:
        //◆   Actor:      Arrangement.
        //◆   Do:         Report the case's primary failure together with any cleanup failure.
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
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Rethrow through ExceptionDispatchInfo.
            //◇   Because:    The runner keeps the primary failure's original stack.
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
        }

        //◆ Duty:
        //◆   Actor:      Arrangement.
        //◆   Do:         Release the owned gates, then join the threads within the bound and report any unobserved end.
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

        private ActivationSnapshot Snapshot(FrozenPolicyResolution policy, DeadlineCoordinates deadline = null)
        {
            return new ActivationSnapshot(Binding, "invocation-1",
                new ExternalReferences("run-7", "SuiteA.PageB", "attempt-2"),
                new LifecycleSettings(TimeSpan.FromMinutes(20), false, 3, true), policy,
                deadline ?? new DeadlineCoordinates(880000000L, ClockDomain, TimeSpan.FromMinutes(20)),
                new ParticipantIdentity(4120, Moment(11), "runtime-host"),
                new ParticipantIdentity(915, Moment(3), "runner"), Sample(500000L), 1L, "meaning-digest-1");
        }

        private static DateTimeOffset Moment(int hour)
        {
            return new DateTimeOffset(2026, 10, 31, hour, 15, 0, 0, TimeSpan.FromHours(1));
        }

        //◆ BoundInference:
        //◆   From:       The synchronized call journal.
        //◆   Warrants:   The entries establish the recorded order of port calls.
        //◆   LeavesOpen: Whether a call had a durable effect.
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

            //◆ BoundInference:
            //◆   From:       A true result from Before.
            //◆   Warrants:   Both names appear in the journal, and the first earlier match precedes the first later
            //◆               match.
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
