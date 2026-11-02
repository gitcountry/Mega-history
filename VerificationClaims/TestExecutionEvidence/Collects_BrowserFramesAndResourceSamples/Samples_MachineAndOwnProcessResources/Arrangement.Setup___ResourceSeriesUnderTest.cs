//◆ Owns one resource series under test with its controlled clock, scripted ports and confirmed exit.
//◆ Best-known arts: per-case resource isolation; owner-driven cleanup; product-aware value arrangement.
//◇ Minimal sufficiency: one owned series plus plain value builders replace a shared fixture or a value donor.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    //◆ Each instance owns one series, one clock and one execution identity, so concurrent cases share no timer,
    //◆ no scripted answer and no pending sample.
    //◆ It composes the series exactly as this unit's own factory composes it, and holds no assertion of its own
    //◆ beyond the cleanup it confirms.
    internal sealed class ResourceSeriesUnderTest
    {
        //◇ Generous and finite: a join or a held release that needs longer than this is a defect, and the case
        //◇ reports it instead of waiting on the host.
        private static readonly TimeSpan CleanupBound = TimeSpan.FromSeconds(30);
        private readonly List<Thread> _wakers = new List<Thread>();

        internal ResourceSeriesUnderTest()
        {
            Clock = new DeliberateWakeClock();
            Source = new ScriptedResourceSource();
            Admission = new ControlledSampleAdmission();
            Series = UnitFactory.Create(Source, Source, Clock);
            ExecutionId = "exec-resource-1";
            Binding = new ExecutionBinding(new StorageRoot(@"C:\MW\t\rsa31\record"), ExecutionId, "activation-1");
            var scope = new OwnedScope(ExecutionId, OwnedScopeKind.Execution);
            HostProcess = new ProcessRef(4120, Moment(11), scope);
            MemberProcess = new ProcessRef(7731, Moment(9), scope);
            //◆ The activation's own host participant carries the same exact identity the port reports as Self, so
            //◆ a case can tell an established participant from the honest owned-process custody category.
            Host = new ParticipantIdentity(HostProcess.Pid, HostProcess.StartTime, "runtime-host");
            Source.Members = new OwnedMembers(HostProcess, ImmutableArray.Create(MemberProcess));
        }

        internal DeliberateWakeClock Clock { get; }
        internal ScriptedResourceSource Source { get; }
        internal ControlledSampleAdmission Admission { get; }
        internal ISeriesControl Series { get; }
        internal string ExecutionId { get; }
        internal ExecutionBinding Binding { get; }
        internal ProcessRef HostProcess { get; }
        internal ProcessRef MemberProcess { get; }
        internal ParticipantIdentity Host { get; }

        internal MonotonicCut Cut(TimeSpan bound)
        { return new MonotonicCut(Clock.GetTimestamp(), bound); }

        //◆ An activation whose frozen policy resolved, carrying exactly the sample cadence the case supplies. Its
        //◆ frame, video and admission terms are ordinary valid values the resource series must not consult.
        internal ActivationSnapshot Activation(TimeSpan sampleCadence)
        {
            var obligations = ImmutableArray.Create(
                new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null),
                new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional,
                    TriggerClass.BlockingFailure));
            var terms = new PolicyTerms(EvidenceSettingsSchema.Current, obligations,
                new CaptureTerms(TimeSpan.FromMilliseconds(250), 1280, 720, 70, 400000L, TimeSpan.FromSeconds(10),
                    TimeSpan.FromSeconds(90), 400, 50, 9000, 4000000000L, 0L, sampleCadence, 64),
                new VideoSpecification(1280, 720, 4, 1200000, 300000000L),
                new AdmissionTerms(55, 85, "mega-video", TimeSpan.FromSeconds(30)));
            return Activation(new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "policy-digest-1", terms,
                InvalidSettingsReason.None));
        }

        //◆ An activation whose policy resolution ended in the given kind with no terms at all, which is what a
        //◆ known absence of coverage and an unknown resolution both look like to a consumer.
        internal ActivationSnapshot ActivationWithoutTerms(FrozenPolicyKind kind, InvalidSettingsReason reason)
        { return Activation(new FrozenPolicyResolution(kind, "policy-digest-2", null, reason)); }

        private ActivationSnapshot Activation(FrozenPolicyResolution policy)
        {
            return new ActivationSnapshot(Binding, "invocation-1",
                new ExternalReferences("run-7", "SuiteA.PageB", "attempt-2"),
                new LifecycleSettings(TimeSpan.FromMinutes(20), false, 4, false), policy,
                new DeadlineCoordinates(880000000L, ScriptedResourceSource.Domain, TimeSpan.FromMinutes(20)),
                Host, new ParticipantIdentity(915, Moment(3), "runner"),
                ScriptedResourceSource.At(100000L), 1L, "meaning-digest-1");
        }

        //◆ One machine reading over this execution's host and one scope member, with a deliberately non-zero value
        //◆ beside every disposition that says the reading is absent or unavailable: a body that quietly zeroed an
        //◆ unknown quantity, or derived the percentage from the two spans beside it, is caught because all three
        //◆ are supplied independently here.
        internal MachineSample Reading(double cpuPercent, long busyMilliseconds)
        {
            var own = ImmutableArray.Create(
                new OwnProcessSample(HostProcess, new Measured<double>(Disposition.Observed, 12.5),
                    new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromMilliseconds(2345)),
                    new Measured<long>(Disposition.Observed, 734003200L),
                    new Measured<long>(Disposition.Observed, 51200L),
                    new Measured<long>(Disposition.Unavailable, -7L)),
                new OwnProcessSample(MemberProcess, new Measured<double>(Disposition.Absent, -273.5),
                    new Measured<TimeSpan>(Disposition.Absent, TimeSpan.FromTicks(-99L)),
                    new Measured<long>(Disposition.Observed, 10485760L),
                    new Measured<long>(Disposition.Unavailable, -13L),
                    new Measured<long>(Disposition.Unavailable, -17L)));
            return new MachineSample(new Measured<double>(Disposition.Observed, cpuPercent),
                new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromMilliseconds(busyMilliseconds)),
                new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromMilliseconds(32000)),
                new Measured<long>(Disposition.Observed, 6442450944L),
                new Measured<long>(Disposition.Observed, 2147483648L),
                new Measured<long>(Disposition.Unavailable, -1L), own, ScriptedResourceSource.At(200000L));
        }

        internal MachineSampleResult Found(MachineSample sample)
        { return new MachineSampleResult(ReadingStatus.Found, sample); }

        //◆ A reading the port could not establish: no sample at all, never an empty one.
        internal MachineSampleResult Unreadable()
        { return new MachineSampleResult(ReadingStatus.Unavailable, null); }

        internal SampleAdmissionAnswer Written()
        {
            return new SampleAdmissionAnswer(SampleAdmissionStanding.Written,
                new FactWriteAnswer(FactWriteStatus.Committed, RecordFault.None, null));
        }

        //◆ An append whose outcome is genuinely unknown: the row may or may not have reached the file, which is
        //◆ not the same fact as a deferral.
        internal SampleAdmissionAnswer UncertainlyOwed()
        {
            return new SampleAdmissionAnswer(SampleAdmissionStanding.Owed,
                new FactWriteAnswer(FactWriteStatus.Uncertain, RecordFault.IoFailure, null));
        }

        //◆ A deferral: the sink declined to take this sample now and wrote nothing, so the interval is a known
        //◆ one with no retained sample rather than an uncertain one.
        internal SampleAdmissionAnswer Deferred()
        { return new SampleAdmissionAnswer(SampleAdmissionStanding.Deferred, null); }

        //◆ A definite refusal: this sample will never be taken, so nothing was written and nothing is uncertain.
        internal SampleAdmissionAnswer Refused()
        {
            return new SampleAdmissionAnswer(SampleAdmissionStanding.Refused,
                new FactWriteAnswer(FactWriteStatus.Refused, RecordFault.Closed, null));
        }

        //◆ Membership whose own host identity could not be read, with the scope members still returned, which is
        //◆ exactly the shape OwnedMembers documents for an unreadable own start time.
        internal void MembershipWithoutSelf()
        { Source.Members = new OwnedMembers(null, ImmutableArray.Create(MemberProcess)); }

        internal DeliberateWakeClock.WakeTimer ArmedWake()
        {
            DeliberateWakeClock.WakeTimer wake = Clock.ArmedWake;
            if (wake == null) throw new InvalidOperationException("the series armed no wake timer to deliver");
            return wake;
        }

        //◆ Deliver one wake on this thread. A timer that is not enabled delivers nothing and answers false, which
        //◆ the case asserts rather than this arrangement.
        internal bool Wake()
        { return ArmedWake().Fire(); }

        //◆ Wait, bounded, until every wake this case started has actually finished, and answer whether they did.
        //◆ A case that needs the subject's own callback to have completed asserts this instead of assuming it:
        //◆ a false answer is a failed case, never a silent continuation.
        //◇ Without it, a case that releases a rendezvous and then calls a closure operation races its own wake,
        //◇ and the closure can legitimately win - which is a different claim from the one such a case makes.
        internal bool WakesFinished(TimeSpan bound)
        {
            bool finished = true;
            for (int index = 0; index < _wakers.Count; index++)
                if (!_wakers[index].Join(bound)) finished = false;
            return finished;
        }

        //◆ Deliver one wake on its own thread, so a case can call a public operation while the wake is actually
        //◆ inside a held admission. This arrangement's cleanup joins the thread.
        internal void WakeInBackground()
        {
            DeliberateWakeClock.WakeTimer wake = ArmedWake();
            var thread = new Thread(() => wake.Fire());
            thread.IsBackground = true;
            _wakers.Add(thread);
            thread.Start();
        }

        //◆ Run one case against this arrangement and always clean up after it. A failing assertion stays the
        //◆ reported failure; a cleanup that also fails is reported together with it, never instead of it, which is
        //◆ what plain `using` cannot do because a throwing Dispose replaces the primary error.
        //◇ The primary failure is rethrown with its own stack, so a failed assertion reads exactly as the runner
        //◇ reported it; only a cleanup that also failed replaces it, and then with both inside.
        internal void Run(Action body)
        {
            Exception primary = null;
            try { body(); }
            catch (Exception failure) { primary = failure; throw; }
            finally
            {
                List<string> failures = Cleanup();
                if (failures.Count > 0)
                {
                    var unconfirmed = new InvalidOperationException(
                        "Owned resource-series cleanup was not confirmed: " + string.Join("; ", failures));
                    if (primary != null)
                        throw new AggregateException("the case failed and its cleanup was not confirmed", primary,
                            unconfirmed);
                    throw unconfirmed;
                }
            }
        }

        //◆ Release any held admission first so a blocked wake can finish, then retire the series and observe its
        //◆ actual answer, then join every wake thread this case started. Each step runs even when an earlier one
        //◆ failed, and nothing here throws: the failures are answered so the caller can report them beside a
        //◆ primary error.
        //◇ The wake list is never cleared, so a thread that did not join stays visible to this arrangement rather
        //◇ than being forgotten by the very cleanup that failed to join it.
        private List<string> Cleanup()
        {
            var failures = new List<string>();
            try
            {
                Admission.Release();
                if (Admission.HeldWaitExpired)
                    failures.Add("a held admission waited out its bound and was never released");
            }
            catch (Exception failure) { failures.Add("releasing the admission failed: " + failure.Message); }
            try
            {
                Source.ReleaseReading();
                if (Source.HeldReadingExpired)
                    failures.Add("a held reading waited out its bound and was never released");
            }
            catch (Exception failure) { failures.Add("releasing the reading failed: " + failure.Message); }
            try
            {
                SeriesStopAnswer retired = Series.Retire(Cut(CleanupBound), CancellationToken.None);
                if (retired.Standing != CaptureStanding.Retired)
                    failures.Add("the series did not retire: " + retired.Standing);
            }
            catch (Exception failure) { failures.Add("retiring the series failed: " + failure.Message); }
            for (int index = 0; index < _wakers.Count; index++)
            {
                try
                {
                    if (!_wakers[index].Join(CleanupBound)) failures.Add("a wake thread did not finish");
                }
                catch (Exception failure) { failures.Add("joining a wake thread failed: " + failure.Message); }
            }
            if (Clock.ArmedWake != null && !Clock.ArmedWake.Disposed)
                failures.Add("the series left its wake timer undisposed");
            if (Source.Overruns > 0) failures.Add("unscripted readings asked for: " + Count(Source.Overruns));
            if (Admission.Overruns > 0) failures.Add("unscripted samples offered: " + Count(Admission.Overruns));
            return failures;
        }

        private static string Count(int value)
        { return value.ToString(CultureInfo.InvariantCulture); }

        private static DateTimeOffset Moment(int hour)
        { return new DateTimeOffset(2026, 10, 31, hour, 15, 0, 0, TimeSpan.FromHours(1)); }
    }
}
