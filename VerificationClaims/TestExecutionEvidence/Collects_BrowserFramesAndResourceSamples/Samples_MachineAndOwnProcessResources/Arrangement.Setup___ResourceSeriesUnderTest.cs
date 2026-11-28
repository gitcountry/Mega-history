//◆ Scope: Owns one resource series under test with its controlled clock, scripted ports and confirmed exit.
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
    //◆ Scope:
    //◆   Covers:     One independently owned series, clock, execution identity and scripted ports per case.
    //◆   Excludes:   Assertions beyond confirmed cleanup.
    internal sealed class ResourceSeriesUnderTest
    {
        private static readonly TimeSpan CleanupBound = TimeSpan.FromSeconds(30);
        private readonly List<Thread> _wakers = new List<Thread>();

        internal ResourceSeriesUnderTest()
        {
            Clock = new DeliberateWakeClock();
            Source = new ScriptedResourceSource();
            Admission = new ControlledSampleAdmission();
            Series = UnitFactory.Create(Source, Source, Clock);
            ExecutionId = "exec-resource-1";
            Binding = new ExecutionBinding(new StorageRoot(@"C:\test-data\rsa31\record"), ExecutionId, "activation-1");
            var scope = new OwnedScope(ExecutionId, OwnedScopeKind.Execution);
            HostProcess = new ProcessRef(4120, Moment(11), scope);
            MemberProcess = new ProcessRef(7731, Moment(9), scope);
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Give the host participant the exact identity the port reports as Self.
            //◇   Because:    The case can distinguish a named participant from owned-process custody.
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

        //◆ Scope:        A resolved activation with case-supplied sampling cadence and otherwise fixed terms.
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

        //◆ BoundInference:
        //◆   From:       A resolution kind with absent terms.
        //◆   Warrants:   Its kind distinguishes known absent coverage from an unknown resolution.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give unavailable and absent fields independently chosen nonzero sentinels.
        //◇   Because:    The case detects normalization, loss of disposition, and derivation of CPU percent from either
        //◇               adjacent span.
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

        internal MachineSampleResult Unreadable()
        { return new MachineSampleResult(ReadingStatus.Unavailable, null); }

        internal SampleAdmissionAnswer Written()
        {
            return new SampleAdmissionAnswer(SampleAdmissionStanding.Written,
                new FactWriteAnswer(FactWriteStatus.Committed, RecordFault.None, null));
        }

        internal SampleAdmissionAnswer UncertainlyOwed()
        {
            return new SampleAdmissionAnswer(SampleAdmissionStanding.Owed,
                new FactWriteAnswer(FactWriteStatus.Uncertain, RecordFault.IoFailure, null));
        }

        //◆ BoundInference:
        //◆   From:       Owed with no write answer, the shape the capture protocol returns after containing a known
        //◆               operational storage failure at its own admission port.
        //◆   Warrants:   No port answer was established for this sample, so its custody is unknown.
        internal SampleAdmissionAnswer OwedWithoutAnswer()
        { return new SampleAdmissionAnswer(SampleAdmissionStanding.Owed, null); }

        internal SampleAdmissionAnswer Deferred()
        { return new SampleAdmissionAnswer(SampleAdmissionStanding.Deferred, null); }

        internal SampleAdmissionAnswer Refused()
        {
            return new SampleAdmissionAnswer(SampleAdmissionStanding.Refused,
                new FactWriteAnswer(FactWriteStatus.Refused, RecordFault.Closed, null));
        }

        //◆ BoundInference:
        //◆   From:       Membership with scope members but no readable own host identity.
        //◆   Warrants:   The port has not established the own set needed for a sample.
        internal void MembershipWithoutSelf()
        { Source.Members = new OwnedMembers(null, ImmutableArray.Create(MemberProcess)); }

        internal DeliberateWakeClock.WakeTimer ArmedWake()
        {
            DeliberateWakeClock.WakeTimer wake = Clock.ArmedWake;
            if (wake == null) throw new InvalidOperationException("the series armed no wake timer to deliver");
            return wake;
        }

        internal bool Wake()
        { return ArmedWake().Fire(); }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Confirm all owned wakes ended before proceeding.
        //◇   Because:    A release alone can race closure and exercise the wrong order.
        internal bool WakesFinished(TimeSpan bound)
        {
            bool finished = true;
            for (int index = 0; index < _wakers.Count; index++)
                if (!_wakers[index].Join(bound)) finished = false;
            return finished;
        }

        //◆ Duty:
        //◆   Actor:      The arrangement.
        //◆   Do:         Own and join the background wake started for a controlled admission hold.
        internal Thread WakeInBackground(bool consumeArm = false)
        {
            DeliberateWakeClock.WakeTimer wake = ArmedWake();
            var thread = new Thread(() =>
            {
                if (consumeArm) wake.FireOneShot();
                else wake.Fire();
            });
            thread.IsBackground = true;
            _wakers.Add(thread);
            thread.Start();
            return thread;
        }

        //◆ Duty:
        //◆   Actor:      The arrangement.
        //◆   Do:         Always clean up. Preserve the primary assertion and its stack and report cleanup failure
        //◆               beside it.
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

        //◆ Duty:
        //◆   Actor:      The arrangement.
        //◆   Do:         Release any held admission, retire the series, then join every owned wake. Attempt each step
        //◆               after earlier failure and retain unjoined threads for observation.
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
