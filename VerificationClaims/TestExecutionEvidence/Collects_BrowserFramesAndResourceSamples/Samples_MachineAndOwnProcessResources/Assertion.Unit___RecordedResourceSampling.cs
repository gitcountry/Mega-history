//◆ Scope: Check series cadence, original-sample custody, missingness and nonblocking closure.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    //◆ Scope:
    //◆   Covers:     Resource series protocol, cadence arithmetic and custody over controlled ports.
    //◆   Excludes:   Real counters, disk, process identity or a durable Record append.
    public sealed class RecordedResourceSamplingTest
    {
        private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan Run = TimeSpan.FromMinutes(20);
        private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

        //◆ Scope:        A one-shot firing eligible before the arming thread returns must preserve later intervals.
        [Fact]
        public void Sampling_PreservesTheNextWake_WhenTimerDeliveryBeatsTheArmingReturn()
        {
            var owned = new ResourceSeriesUnderTest();
            owned.Run(() =>
            {
                for (int tick = 1; tick <= 4; tick++)
                {
                    owned.Source.Script(owned.Found(owned.Reading(30 + tick, 1000L * tick)));
                    owned.Admission.Script(owned.Written());
                }
                owned.Series.Start(owned.Activation(Second), owned.Admission, owned.Cut(Run), CancellationToken.None);
                DeliberateWakeClock.WakeTimer timer = owned.ArmedWake();
                using (var armed = new ManualResetEventSlim())
                using (var release = new ManualResetEventSlim())
                {
                    bool armWaitExpired = false;
                    timer.AfterNextArm = () =>
                    {
                        armed.Set();
                        armWaitExpired = !release.Wait(Patience);
                    };

                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Deliver tick 1 just before the second boundary, then hold its one-shot Change.
                    //◇   Because:    The second callback can run after the 1 ms due interval on another thread, while
                    //◇               the thread arming it has not returned. It may finish or wait for the series lock.
                    owned.Clock.Advance(TimeSpan.FromMilliseconds(1999));
                    owned.WakeInBackground(true);
                    try
                    {
                        Assert.True(armed.Wait(Patience));
                        Assert.Equal(TimeSpan.FromMilliseconds(1), timer.DueTime);
                        owned.Clock.Advance(TimeSpan.FromMilliseconds(1));
                        Thread next = owned.WakeInBackground(true);
                        Assert.True(SpinWait.SpinUntil(() => !next.IsAlive
                            || (next.ThreadState & ThreadState.WaitSleepJoin) != 0, Patience));
                    }
                    finally
                    {
                        release.Set();
                        Assert.True(owned.WakesFinished(Patience));
                    }
                    Assert.False(armWaitExpired);
                    Assert.Equal(2, owned.Admission.Offers);

                    for (int tick = 3; tick <= 4; tick++)
                    {
                        owned.Clock.Advance(Second);
                        Assert.True(timer.FireOneShot());
                        Assert.Equal(tick, owned.Admission.Offers);
                    }
                    Assert.Equal("tick-1", owned.Admission.SampleAt(0).TickId);
                    Assert.Equal("tick-2", owned.Admission.SampleAt(1).TickId);
                    Assert.Equal("tick-3", owned.Admission.SampleAt(2).TickId);
                    Assert.Equal("tick-4", owned.Admission.SampleAt(3).TickId);
                }
                Assert.Null(owned.Series.Stop(null).Gap);
                timer.Deliver();
                Assert.Equal(4, owned.Source.Requests);
                Assert.Equal(4, owned.Admission.Offers);
            });
        }

        [Fact]
        public void Start_RefusesWithNoTimer_WhenStopAlreadyClosedAdmission()
        {
            var owned = new ResourceSeriesUnderTest();
            owned.Run(() =>
            {
                MonotonicCut execution = owned.Cut(Run);
                Assert.Equal(CaptureStanding.StopRequested, owned.Series.Stop(null).Standing);

                CaptureAnswer answer = owned.Series.Start(owned.Activation(Second), owned.Admission, execution,
                    CancellationToken.None);

                Assert.Equal(CaptureStanding.Refused, answer.Standing);
                Assert.Null(owned.Clock.ArmedWake);
                Assert.Equal(0, owned.Source.Requests);
                Assert.Equal(0, owned.Admission.Offers);
            });
        }

        //◆ Scope:        Exact quantities and dispositions, process identity, and acquisition time as supplied by the
        //◆               ports.
        [Fact]
        public void Sampling_RecordsOneOriginalCpuMemoryProcessSamplePerTick()
        {
            var owned = new ResourceSeriesUnderTest();
            owned.Run(() =>
            {
                MachineSample first = owned.Reading(37.5, 8750);
                MachineSample second = owned.Reading(41.25, 9875);
                owned.Source.Script(owned.Found(first));
                owned.Source.Script(owned.Found(second));
                owned.Admission.Script(owned.Written());
                owned.Admission.Script(owned.Written());
                MonotonicCut execution = owned.Cut(Run);

                CaptureAnswer started = owned.Series.Start(owned.Activation(Second), owned.Admission, execution,
                    CancellationToken.None);

                Assert.Equal(CaptureStanding.Started, started.Standing);
                Assert.Equal(RecordFault.None, started.Fault);
                Assert.Equal(Second, owned.ArmedWake().DueTime);
                Assert.Equal(Timeout.InfiniteTimeSpan, owned.ArmedWake().Period);
                Assert.Equal(0, owned.Admission.Offers);
                Assert.Equal(0, owned.Source.Requests);

                owned.Clock.Advance(Second);
                Assert.True(owned.Wake());
                owned.Clock.Advance(Second);
                Assert.True(owned.Wake());

                Assert.Equal(2, owned.Admission.Offers);
                ResourceSample one = owned.Admission.SampleAt(0);
                ResourceSample two = owned.Admission.SampleAt(1);
                Assert.Equal("tick-1", one.TickId);
                Assert.Equal("tick-2", two.TickId);
                Assert.NotSame(one, two);

                Assert.Equal(Disposition.Observed, one.CpuPercent.Disposition);
                Assert.Equal(37.5, one.CpuPercent.Value);
                Assert.Equal(TimeSpan.FromMilliseconds(8750), one.CpuBusyTime.Value);
                Assert.Equal(TimeSpan.FromMilliseconds(32000), one.CpuCapacityTime.Value);
                Assert.Equal(6442450944L, one.MemoryInUseBytes.Value);
                Assert.Equal(2147483648L, one.MemoryAvailableBytes.Value);
                Assert.Equal(41.25, two.CpuPercent.Value);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Give unavailable free disk a nonzero sentinel.
                //◇   Because:    A body that zeroes unknown quantities fails the field assertion.
                Assert.Equal(Disposition.Unavailable, one.FreeDiskBytes.Disposition);
                Assert.Equal(-1L, one.FreeDiskBytes.Value);
                //◆ BoundInference:
                //◆   From:       Reference identity with the observation returned by the port.
                //◆   Warrants:   The sample retains the original persisted coordinates. Raw timer ticks cannot replace
                //◆               that observation.
                Assert.Same(first.Observed, one.Observed);
                Assert.Equal(ScriptedResourceSource.Domain, one.Observed.ClockDomain);

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Supply both the exact host identity and another owned member.
                //◇   Because:    The case distinguishes an established participant role from owned-process custody.
                Assert.Equal(2, one.Own.Length);
                ProcessResources host = one.Own[0];
                ProcessResources member = one.Own[1];
                Assert.Same(owned.Host, host.Process);
                Assert.Equal("runtime-host", host.Process.Role);
                Assert.Equal(owned.MemberProcess.Pid, member.Process.Pid);
                Assert.Equal(owned.MemberProcess.StartTime, member.Process.StartTime);
                Assert.Equal("owned-process", member.Process.Role);
                Assert.Equal(12.5, host.CpuPercentOfMachine.Value);
                Assert.Equal(734003200L, host.PrivateBytes.Value);
                Assert.Equal(Disposition.Unavailable, host.IoWriteBytes.Disposition);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Give an absent process reading a nonzero sentinel.
                //◇   Because:    The case detects both zeroing and upgrading its disposition.
                Assert.Equal(Disposition.Absent, member.CpuPercentOfMachine.Disposition);
                Assert.Equal(-273.5, member.CpuPercentOfMachine.Value);

                Assert.Equal(2, owned.Source.MemberReads);
                Assert.Equal(owned.ExecutionId, owned.Source.ScopeAsked(0).ScopeId);
                Assert.Equal(OwnedScopeKind.Execution, owned.Source.ScopeAsked(0).Kind);

                MachineSampleRequest asked = owned.Source.RequestAt(0);
                Assert.Equal(owned.Binding.Root.Identity, asked.StorageRoot);
                Assert.Equal(2, asked.OwnProcesses.Length);
                Assert.Same(owned.HostProcess, asked.OwnProcesses[0]);
                Assert.Same(owned.MemberProcess, asked.OwnProcesses[1]);
                //◆ Scope:        One-cadence read budget, distinct from the series' original admission cut.
                Assert.Equal(Second, asked.Cut.Bound);
                //◆ BoundInference:
                //◆   From:       The next reading's Previous equals the first accepted observation.
                //◆   Warrants:   The retained sample opens the next CPU interval.
                Assert.Null(asked.Previous);
                Assert.Same(first, owned.Source.RequestAt(1).Previous);
                Assert.Equal(execution.EntryTimestamp, owned.Admission.CutAt(0).EntryTimestamp);
                Assert.Equal(Run, owned.Admission.CutAt(0).Bound);

                SeriesStopAnswer retired = owned.Series.Retire(owned.Cut(Patience), CancellationToken.None);

                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                Assert.Null(retired.Gap);
                Assert.Equal(0, owned.Source.ClockReads);
                Assert.Equal(1, owned.ArmedWake().Disposals);
            });
        }

        //◆ Scope:        An explicit gap for failed observation, with no fabricated successful sample.
        [Fact]
        public void Sampling_ReportsReadFailureAndMissedIntervalsWithoutInventedZero()
        {
            var owned = new ResourceSeriesUnderTest();
            owned.Run(() =>
            {
                MachineSample late = owned.Reading(63.0, 12500);
                owned.Source.Script(owned.Unreadable());
                owned.Source.Script(owned.Found(late));
                owned.Admission.Script(owned.Written());

                owned.Series.Start(owned.Activation(Second), owned.Admission, owned.Cut(Run),
                    CancellationToken.None);

                owned.Clock.Advance(Second);
                Assert.True(owned.Wake());
                Assert.Equal(0, owned.Admission.Offers);

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Deliver one wake after three cadences.
                //◇   Because:    The case distinguishes two missed intervals from a synthetic backfill.
                owned.Clock.Advance(TimeSpan.FromSeconds(3));
                Assert.True(owned.Wake());

                Assert.Equal(1, owned.Admission.Offers);
                Assert.Equal("tick-4", owned.Admission.SampleAt(0).TickId);
                Assert.Same(late.Observed, owned.Admission.SampleAt(0).Observed);
                //◆ BoundInference:
                //◆   From:       Previous is absent after an unestablished reading.
                //◆   Warrants:   The failed measurement does not open a CPU interval.
                Assert.Null(owned.Source.RequestAt(1).Previous);

                ObservationTime cutoff = ScriptedResourceSource.At(900000000L);
                SeriesStopAnswer stopped = owned.Series.Stop(cutoff);

                Assert.Equal(CaptureStanding.StopRequested, stopped.Standing);
                GapFact gap = stopped.Gap;
                Assert.NotNull(gap);
                Assert.Equal("ResourceSeries", gap.Source);
                //◆ BoundInference:
                //◆   From:       The merged unavailable gap with both counts.
                //◆   Warrants:   A failed reading and a missed interval remain distinct even though one standing is
                //◆               reported.
                Assert.Equal(GapKind.Unavailable, gap.Kind);
                Assert.Contains("unreadable readings 1", gap.Reason);
                Assert.Contains("missed intervals 2", gap.Reason);
                Assert.Null(gap.Command);
                Assert.Null(gap.WindowId);
                Assert.Equal(EvidenceSourceKind.ResourceSeries, gap.Obligation.Source);
                Assert.Equal(EvidenceRequirement.Required, gap.Obligation.Requirement);
                Assert.Null(gap.Obligation.TriggerClass);
                //◆ BoundInference:
                //◆   From:       The same-domain observed extent.
                //◆   Warrants:   The real producing clock supplies its start, and the requested cutoff can supply its
                //◆               end.
                Assert.NotNull(gap.Extent.From);
                Assert.Equal(ScriptedResourceSource.Domain, gap.Extent.From.ClockDomain);
                Assert.Same(cutoff, gap.Extent.To);
                Assert.NotNull(gap.Observed);
            });
        }

        //◆ Scope:
        //◆   Covers:     Resource admission and retirement custody over a held controlled port.
        //◆   Excludes:   A native collection or real Record append.
        [Fact]
        public void Stop_DoesNotWaitForRecordIoAndRetainsUncertainSampleCustody()
        {
            var owned = new ResourceSeriesUnderTest();
            owned.Run(() =>
            {
                owned.Source.Script(owned.Found(owned.Reading(22.5, 4400)));
                owned.Admission.Script(owned.UncertainlyOwed());
                owned.Admission.Script(owned.Written());
                owned.Admission.HoldOffer(2);
                MonotonicCut execution = owned.Cut(Run);

                owned.Series.Start(owned.Activation(Second), owned.Admission, execution, CancellationToken.None);
                owned.Clock.Advance(Second);
                Assert.True(owned.Wake());
                Assert.Equal(1, owned.Admission.Offers);

                owned.Clock.Advance(Second);
                owned.WakeInBackground();
                Assert.True(owned.Admission.WaitUntilHolding(Patience));

                ObservationTime foreign = ScriptedResourceSource.Foreign(900000000L);
                SeriesStopAnswer stopped = owned.Series.Stop(foreign);

                //◆ BoundInference:
                //◆   From:       Stop returns before release of the held append.
                //◆   Warrants:   Stop does not wait for this admission. The ordered rendezvous supplies the evidence
                //◆               without timing a host.
                Assert.True(owned.Admission.Holding);
                Assert.Equal(CaptureStanding.StopRequested, stopped.Standing);

                //◆ BoundInference:
                //◆   From:       Both offers carry the identical sample and cut.
                //◆   Warrants:   Retry preserves the original observation, value and identity.
                Assert.Equal(2, owned.Admission.Offers);
                Assert.Same(owned.Admission.SampleAt(0), owned.Admission.SampleAt(1));
                Assert.Equal("tick-1", owned.Admission.SampleAt(1).TickId);
                Assert.Equal(execution.EntryTimestamp, owned.Admission.CutAt(1).EntryTimestamp);
                Assert.Equal(execution.Bound, owned.Admission.CutAt(1).Bound);
                Assert.Equal(1, owned.Source.Requests);

                owned.Admission.Release();
                SeriesStopAnswer retired = owned.Series.Retire(owned.Cut(Patience), CancellationToken.None);

                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                Assert.Equal(1, owned.Source.Requests);
                Assert.Equal(2, owned.Admission.Offers);
                Assert.Equal(1, owned.ArmedWake().Disposals);

                GapFact gap = retired.Gap;
                Assert.NotNull(gap);
                //◆ BoundInference:
                //◆   From:       One missed interval and no unknown custody after join.
                //◆   Warrants:   Only the interval due while the append was held was missed. The held sample was
                //◆               retained.
                Assert.Equal(GapKind.Missing, gap.Kind);
                Assert.Contains("missed intervals 1", gap.Reason);
                Assert.DoesNotContain("unknown custody", gap.Reason);
                //◆ BoundInference:
                //◆   From:       The extent when given a foreign cutoff.
                //◆   Warrants:   The original observing clock still supplies its end.
                Assert.NotSame(foreign, gap.Extent.To);
                Assert.Equal(ScriptedResourceSource.Domain, gap.Extent.To.ClockDomain);
            });
        }

        //◆ Scope:        Logical ticks through the original execution cut under early, repeated and late callbacks.
        [Fact]
        public void Sampling_UsesLogicalCadenceWithoutCallbackDeadlineAuthority()
        {
            var owned = new ResourceSeriesUnderTest();
            owned.Run(() =>
            {
                owned.Source.Script(owned.Found(owned.Reading(18.0, 3300)));
                owned.Admission.Script(owned.Written());
                owned.Series.Start(owned.Activation(Second), owned.Admission, owned.Cut(TimeSpan.FromSeconds(3)),
                    CancellationToken.None);

                Assert.True(owned.Wake());
                Assert.Equal(0, owned.Admission.Offers);
                Assert.Equal(0, owned.Source.Requests);
                Assert.Equal(Second, owned.ArmedWake().DueTime);

                owned.Clock.Advance(Second);
                Assert.True(owned.Wake());
                Assert.Equal(1, owned.Admission.Offers);

                Assert.True(owned.Wake());
                Assert.True(owned.Wake());
                Assert.True(owned.Wake());
                Assert.Equal(1, owned.Admission.Offers);
                Assert.Equal(1, owned.Source.Requests);
                Assert.Equal("tick-1", owned.Admission.SampleAt(0).TickId);

                int armings = owned.ArmedWake().ChangeCount;
                owned.Clock.Advance(TimeSpan.FromSeconds(9));
                Assert.True(owned.Wake());
                Assert.Equal(1, owned.Admission.Offers);
                Assert.Equal(1, owned.Source.Requests);
                Assert.Equal(armings, owned.ArmedWake().ChangeCount);

                SeriesStopAnswer retired = owned.Series.Retire(owned.Cut(Patience), CancellationToken.None);

                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                GapFact gap = retired.Gap;
                Assert.NotNull(gap);
                //◆ BoundInference:
                //◆   From:       Two missing intervals after a callback delivered past deadline.
                //◆   Warrants:   Only unserved intervals inside the original run budget count.
                Assert.Equal(GapKind.Missing, gap.Kind);
                Assert.Contains("missed intervals 2", gap.Reason);

                owned.ArmedWake().Deliver();
                Assert.Equal(1, owned.Admission.Offers);
                Assert.Equal(1, owned.Source.Requests);
                Assert.Equal(1, owned.ArmedWake().Disposals);
            });
        }

        //◆ BoundInference:
        //◆   From:       No configured coverage versus a failed resolution.
        //◆   Warrants:   Known absence uses the one-second baseline under REQ-016 O75. Unknown resolution produces an
        //◆               unavailable series, without inventing a cadence.
        [Fact]
        public void Sampling_UsesBaselineCadenceWithoutConfiguredCoverage_AndNoneWhenPolicyIsUnresolved()
        {
            var covered = new ResourceSeriesUnderTest();
            covered.Run(() =>
            {
                covered.Source.Script(covered.Found(covered.Reading(29.5, 5500)));
                covered.Admission.Script(covered.Written());

                CaptureAnswer started = covered.Series.Start(
                    covered.ActivationWithoutTerms(FrozenPolicyKind.NoConfiguredCoverage,
                        InvalidSettingsReason.None),
                    covered.Admission, covered.Cut(Run), CancellationToken.None);

                Assert.Equal(CaptureStanding.Started, started.Standing);
                Assert.Equal(Second, covered.ArmedWake().DueTime);
                covered.Clock.Advance(Second);
                Assert.True(covered.Wake());
                Assert.Equal(1, covered.Admission.Offers);
                Assert.Equal("tick-1", covered.Admission.SampleAt(0).TickId);

                SeriesStopAnswer retired = covered.Series.Retire(covered.Cut(Patience), CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                Assert.Null(retired.Gap);
            });

            var unresolved = new ResourceSeriesUnderTest();
            unresolved.Run(() =>
            {
                CaptureAnswer degraded = unresolved.Series.Start(
                    unresolved.ActivationWithoutTerms(FrozenPolicyKind.Invalid, InvalidSettingsReason.Malformed),
                    unresolved.Admission, unresolved.Cut(Run), CancellationToken.None);

                Assert.Equal(CaptureStanding.Degraded, degraded.Standing);
                Assert.Contains("no sample cadence", degraded.Reason);
                Assert.Null(unresolved.Clock.ArmedWake);
                Assert.Equal(0, unresolved.Source.Requests);
                Assert.Equal(0, unresolved.Admission.Offers);

                SeriesStopAnswer stopped = unresolved.Series.Stop(ScriptedResourceSource.At(900000000L));

                GapFact gap = stopped.Gap;
                Assert.NotNull(gap);
                //◆ Scope:
                //◆   Covers:     A timed unavailable disclosure for the whole series.
                //◆   Excludes:   Silence or a fabricated sample.
                Assert.Equal(GapKind.Unavailable, gap.Kind);
                Assert.Contains("no sample cadence", gap.Reason);
                Assert.DoesNotContain("missed intervals", gap.Reason);
                Assert.NotNull(gap.Observed);
                Assert.Equal(ScriptedResourceSource.Domain, gap.Observed.ClockDomain);
                Assert.Equal(EvidenceRequirement.Required, gap.Obligation.Requirement);
            });
        }

        //◆ Scope:
        //◆   Covers:     One unavailable interval per unreadable own-process membership.
        //◆   Excludes:   An inferred empty membership or second missing count.
        [Fact]
        public void Sampling_RecordsOneUnavailableTickWhenOwnMembershipIsUnreadable()
        {
            var owned = new ResourceSeriesUnderTest();
            owned.Run(() =>
            {
                owned.Series.Start(owned.Activation(Second), owned.Admission, owned.Cut(Run),
                    CancellationToken.None);

                owned.Source.MembersFail = true;
                owned.Clock.Advance(Second);
                Assert.True(owned.Wake());

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Return members with unreadable host identity in the second leg.
                //◇   Because:    A sampler must reject both failed membership and membership without its own host.
                owned.Source.MembersFail = false;
                owned.MembershipWithoutSelf();
                owned.Clock.Advance(Second);
                Assert.True(owned.Wake());

                Assert.Equal(2, owned.Source.MemberReads);
                Assert.Equal(0, owned.Source.Requests);
                Assert.Equal(0, owned.Admission.Offers);

                SeriesStopAnswer retired = owned.Series.Retire(owned.Cut(Patience), CancellationToken.None);

                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                GapFact gap = retired.Gap;
                Assert.NotNull(gap);
                Assert.Equal(GapKind.Unavailable, gap.Kind);
                Assert.Contains("unreadable readings 2", gap.Reason);
                Assert.DoesNotContain("missed intervals", gap.Reason);
                Assert.DoesNotContain("unknown custody", gap.Reason);
            });
        }

        //◆ BoundInference:
        //◆   From:       Thrown admission versus definite refusal.
        //◆   Warrants:   Throwing retains the exact original for retry; definite refusal is a known loss and is not
        //◆               retried.
        [Fact]
        public void Offer_KeepsUnknownCustodyWhenAdmissionFaults_AndTreatsRefusalAsKnownLoss()
        {
            var faulted = new ResourceSeriesUnderTest();
            faulted.Run(() =>
            {
                MachineSample first = faulted.Reading(31.0, 6100);
                MachineSample second = faulted.Reading(33.0, 6600);
                faulted.Source.Script(faulted.Found(first));
                faulted.Source.Script(faulted.Found(second));
                faulted.Admission.Script(faulted.Written());
                faulted.Admission.Script(faulted.Written());
                faulted.Admission.FaultOffer(1);

                faulted.Series.Start(faulted.Activation(Second), faulted.Admission, faulted.Cut(Run),
                    CancellationToken.None);
                faulted.Clock.Advance(Second);
                Assert.True(faulted.Wake());
                faulted.Clock.Advance(Second);
                Assert.True(faulted.Wake());

                Assert.Equal(3, faulted.Admission.Offers);
                Assert.Same(faulted.Admission.SampleAt(0), faulted.Admission.SampleAt(1));
                Assert.Equal("tick-1", faulted.Admission.SampleAt(1).TickId);
                Assert.Equal("tick-2", faulted.Admission.SampleAt(2).TickId);
                Assert.Equal(2, faulted.Source.Requests);
                //◆ BoundInference:
                //◆   From:       The predecessor after the original value is later accepted.
                //◆   Warrants:   The next CPU interval opens at the reading actually retained.
                Assert.Same(first, faulted.Source.RequestAt(1).Previous);

                SeriesStopAnswer retired = faulted.Series.Retire(faulted.Cut(Patience), CancellationToken.None);

                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                Assert.Null(retired.Gap);
            });

            var refused = new ResourceSeriesUnderTest();
            refused.Run(() =>
            {
                refused.Source.Script(refused.Found(refused.Reading(44.0, 7700)));
                refused.Source.Script(refused.Found(refused.Reading(46.0, 8100)));
                refused.Admission.Script(refused.Refused());
                refused.Admission.Script(refused.Written());

                refused.Series.Start(refused.Activation(Second), refused.Admission, refused.Cut(Run),
                    CancellationToken.None);
                refused.Clock.Advance(Second);
                Assert.True(refused.Wake());
                refused.Clock.Advance(Second);
                Assert.True(refused.Wake());

                Assert.Equal(2, refused.Admission.Offers);
                Assert.NotSame(refused.Admission.SampleAt(0), refused.Admission.SampleAt(1));
                Assert.Equal("tick-1", refused.Admission.SampleAt(0).TickId);
                Assert.Equal("tick-2", refused.Admission.SampleAt(1).TickId);

                SeriesStopAnswer retired = refused.Series.Retire(refused.Cut(Patience), CancellationToken.None);

                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                GapFact gap = retired.Gap;
                Assert.NotNull(gap);
                Assert.Equal(GapKind.Missing, gap.Kind);
                Assert.DoesNotContain("unknown custody", gap.Reason);
            });
        }

        //◆ BoundInference:
        //◆   From:       An Owed answer carrying no write answer, then a definite refusal of the same value.
        //◆   Warrants:   That admission established no port answer, so the interval keeps unknown custody and the
        //◆               later definite refusal cannot upgrade it to a known miss (REQ-008).
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Script Owed with a null write rather than Owed with an Uncertain write.
        //◇   Because:    This is the shape the capture protocol actually returns when it contains a storage failure
        //◇               at its own port; the Uncertain shape is already covered and takes the same route.
        [Fact]
        public void Offer_KeepsUnknownCustody_WhenAdmissionIsOwedWithNoWriteAnswer()
        {
            var owned = new ResourceSeriesUnderTest();
            owned.Run(() =>
            {
                MachineSample first = owned.Reading(29.0, 5800);
                owned.Source.Script(owned.Found(first));
                owned.Source.Script(owned.Found(owned.Reading(31.0, 6200)));
                owned.Admission.Script(owned.OwedWithoutAnswer());
                owned.Admission.Script(owned.Refused());
                owned.Admission.Script(owned.Written());

                owned.Series.Start(owned.Activation(Second), owned.Admission, owned.Cut(Run),
                    CancellationToken.None);
                owned.Clock.Advance(Second);
                Assert.True(owned.Wake());
                owned.Clock.Advance(Second);
                Assert.True(owned.Wake());

                Assert.Equal(3, owned.Admission.Offers);
                Assert.Same(owned.Admission.SampleAt(0), owned.Admission.SampleAt(1));
                Assert.Equal("tick-1", owned.Admission.SampleAt(1).TickId);
                Assert.Equal("tick-2", owned.Admission.SampleAt(2).TickId);
                Assert.Equal(2, owned.Source.Requests);
                //◆ BoundInference:
                //◆   From:       The predecessor of the next reading.
                //◆   Warrants:   A sample of unknown custody never opened the next CPU interval.
                Assert.Null(owned.Source.RequestAt(1).Previous);

                SeriesStopAnswer retired = owned.Series.Retire(owned.Cut(Patience), CancellationToken.None);

                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                GapFact gap = retired.Gap;
                Assert.NotNull(gap);
                Assert.Equal(GapKind.Unknown, gap.Kind);
                Assert.Contains("samples of unknown custody 1", gap.Reason);
                Assert.DoesNotContain("missed intervals", gap.Reason);
            });
        }

        //◆ Scope:        Exactly one unknown-custody disclosure while an admission remains unjoined, including late
        //◆               completion and repeated retirement.
        [Fact]
        public void Retire_DisclosesActingAdmissionAsUnknownCustodyOnlyOnce()
        {
            var owned = new ResourceSeriesUnderTest();
            owned.Run(() =>
            {
                owned.Source.Script(owned.Found(owned.Reading(27.0, 5200)));
                owned.Admission.Script(owned.Written());
                owned.Admission.HoldOffer(1);

                owned.Series.Start(owned.Activation(Second), owned.Admission, owned.Cut(Run),
                    CancellationToken.None);
                owned.Clock.Advance(Second);
                owned.WakeInBackground();
                Assert.True(owned.Admission.WaitUntilHolding(Patience));

                SeriesStopAnswer unjoined = owned.Series.Retire(owned.Cut(TimeSpan.Zero), CancellationToken.None);

                Assert.True(owned.Admission.Holding);
                Assert.Equal(CaptureStanding.Expired, unjoined.Standing);
                GapFact first = unjoined.Gap;
                Assert.NotNull(first);
                //◆ BoundInference:
                //◆   From:       A value already offered whose admission is still held.
                //◆   Warrants:   Its custody is unknown, so the interval is not a known miss.
                Assert.Equal(GapKind.Unknown, first.Kind);
                Assert.Contains("samples of unknown custody 1", first.Reason);
                Assert.DoesNotContain("missed intervals", first.Reason);

                owned.Admission.Release();
                SeriesStopAnswer joined = owned.Series.Retire(owned.Cut(Patience), CancellationToken.None);

                Assert.Equal(CaptureStanding.Retired, joined.Standing);
                Assert.Equal(1, owned.Admission.Offers);
                GapFact again = joined.Gap;
                Assert.NotNull(again);
                Assert.Equal(GapKind.Unknown, again.Kind);
                Assert.Contains("samples of unknown custody 1", again.Reason);
                Assert.DoesNotContain("unknown custody 2", again.Reason);
                Assert.DoesNotContain("missed intervals", again.Reason);
                Assert.Equal(1, owned.ArmedWake().Disposals);
            });
        }

        [Fact]
        public void Retire_NeverFinishesWithoutTheMissClaimedByAConcurrentStop()
        {
            var owned = new ResourceSeriesUnderTest();
            owned.Run(() =>
            {
                Assert.Equal(CaptureStanding.Started, owned.Series.Start(owned.Activation(Second),
                    owned.Admission, owned.Cut(Run), CancellationToken.None).Standing);
                owned.Clock.Advance(Second + TimeSpan.FromMilliseconds(1));
                owned.Source.HoldNextClockRead();
                ObservationTime cutoff = ScriptedResourceSource.At(900000000L);
                Exception stopFault = null;
                SeriesStopAnswer firstStop = null;
                var stopper = new Thread(() =>
                {
                    try { firstStop = owned.Series.Stop(cutoff); }
                    catch (Exception error) { stopFault = error; }
                });
                stopper.IsBackground = true;
                stopper.Start();

                SeriesStopAnswer whileHeld;
                try
                {
                    Assert.True(owned.Source.WaitUntilReading(Patience), "the due tick reached no loss observation");
                    Assert.Equal(1, owned.Source.ClockReads);
                    Assert.Equal(0, owned.Source.Requests);
                    Assert.Equal(0, owned.Admission.Offers);
                    owned.Clock.Advance(Second);
                    Assert.Equal(CaptureStanding.StopRequested, owned.Series.Stop(cutoff).Standing);
                    whileHeld = owned.Series.Retire(owned.Cut(TimeSpan.Zero), CancellationToken.None);
                    Assert.True(owned.Source.ReadingHeld);
                }
                finally
                {
                    owned.Source.ReleaseReading();
                    Assert.True(stopper.Join(Patience), "the first stop did not end after its reading was released");
                }

                Assert.Null(stopFault);
                Assert.Equal(CaptureStanding.StopRequested, firstStop.Standing);
                SeriesStopAnswer retired = owned.Series.Retire(owned.Cut(Patience), CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                Assert.Equal(GapKind.Missing, retired.Gap.Kind);
                Assert.Equal("resource series: missed intervals 1;", retired.Gap.Reason);
                Assert.Equal(1, owned.ArmedWake().Disposals);
                if (whileHeld.Standing == CaptureStanding.Retired)
                {
                    Assert.NotNull(whileHeld.Gap);
                    Assert.Equal(retired.Gap.Reason, whileHeld.Gap.Reason);
                }
            });
        }

        //◆ Scope:        A timer disable crossing the next due tick after Stop does not create another owed interval.
        [Fact]
        public void Stop_CountsOnlyTheTicksDueBeforeDisablingTheTimer()
        {
            var owned = new ResourceSeriesUnderTest();
            owned.Run(() =>
            {
                owned.Source.Script(owned.Found(owned.Reading(34.0, 6400)));
                owned.Admission.Script(owned.Written());
                Assert.Equal(CaptureStanding.Started, owned.Series.Start(owned.Activation(Second),
                    owned.Admission, owned.Cut(Run), CancellationToken.None).Standing);

                owned.Clock.Advance(Second);
                Assert.True(owned.Wake());
                Assert.Equal("tick-1", owned.Admission.SampleAt(0).TickId);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Start disabling 1 ms before the next tick and let the call take 2 ms.
                //◇   Because:    A reading after the timer call would count a tick due after admission closed.
                owned.Clock.Advance(TimeSpan.FromMilliseconds(999));
                owned.ArmedWake().AfterDisable = () => owned.Clock.Advance(TimeSpan.FromMilliseconds(2));

                SeriesStopAnswer stopped = owned.Series.Stop(null);

                Assert.Equal(CaptureStanding.StopRequested, stopped.Standing);
                Assert.Null(stopped.Gap);
                Assert.Equal(1, owned.Source.Requests);
                Assert.Equal(1, owned.Admission.Offers);
                SeriesStopAnswer retired = owned.Series.Retire(owned.Cut(Patience), CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                Assert.Null(retired.Gap);
            });
        }

        //◆ Scope:        Retire can be the first closure. Timer disposal cannot extend the interval it accounts.
        [Fact]
        public void Retire_CountsOnlyTheTicksDueBeforeDisposingTheTimer()
        {
            var owned = new ResourceSeriesUnderTest();
            owned.Run(() =>
            {
                Assert.Equal(CaptureStanding.Started, owned.Series.Start(owned.Activation(Second),
                    owned.Admission, owned.Cut(Run), CancellationToken.None).Standing);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Leave tick 1 unserved and cross tick 2 only inside disposal.
                //◇   Because:    The count distinguishes retaining the earlier miss from charging the later tick.
                owned.Clock.Advance(Second + TimeSpan.FromMilliseconds(999));
                owned.ArmedWake().AfterDisable = () => owned.Clock.Advance(TimeSpan.FromMilliseconds(2));

                SeriesStopAnswer retired = owned.Series.Retire(owned.Cut(Patience), CancellationToken.None);

                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                Assert.Equal(1, owned.ArmedWake().Disposals);
                Assert.Equal(0, owned.Source.Requests);
                Assert.Equal(0, owned.Admission.Offers);
                Assert.NotNull(retired.Gap);
                Assert.Equal(GapKind.Missing, retired.Gap.Kind);
                Assert.Equal("resource series: missed intervals 1;", retired.Gap.Reason);
            });
        }

        //◆ Scope:        An admitted wake may reoffer its owned sample. It cannot claim ticks past Stop's cutoff.
        [Fact]
        public void Stop_CapsTheTicksAnAdmittedWakeCanClaimWhileRetrying()
        {
            var owned = new ResourceSeriesUnderTest();
            owned.Run(() =>
            {
                owned.Source.Script(owned.Found(owned.Reading(34.0, 6400)));
                owned.Admission.Script(owned.Deferred());
                owned.Admission.Script(owned.Deferred());
                Assert.Equal(CaptureStanding.Started, owned.Series.Start(owned.Activation(Second),
                    owned.Admission, owned.Cut(Run), CancellationToken.None).Standing);
                owned.Clock.Advance(Second);
                Assert.True(owned.Wake());

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Stop after the next wake enters and cross tick 2 before its timestamp returns.
                //◇   Because:    The retry is eligible, but a later due reading cannot extend the closed series.
                owned.Clock.Advance(TimeSpan.FromMilliseconds(999));
                SeriesStopAnswer stopped = null;
                owned.Clock.BeforeNextTimestamp = () =>
                {
                    stopped = owned.Series.Stop(null);
                    owned.Clock.Advance(TimeSpan.FromMilliseconds(2));
                };
                Assert.True(owned.Wake());

                Assert.NotNull(stopped);
                Assert.Equal(CaptureStanding.StopRequested, stopped.Standing);
                Assert.Null(stopped.Gap);
                Assert.Equal(1, owned.Source.Requests);
                Assert.Equal(2, owned.Admission.Offers);
                Assert.Same(owned.Admission.SampleAt(0), owned.Admission.SampleAt(1));
                Assert.Equal("tick-1", owned.Admission.SampleAt(0).TickId);
                SeriesStopAnswer retired = owned.Series.Retire(owned.Cut(Patience), CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                Assert.NotNull(retired.Gap);
                Assert.Equal("resource series: missed intervals 1;", retired.Gap.Reason);
            });
        }

        //◆ Scope:        Retirement closes admission before a disclosed known miss can acquire a retained sample row.
        [Fact]
        public void Retire_AdmitsNoAttemptForAnIntervalItAlreadyDisclosedAsMissing()
        {
            var owned = new ResourceSeriesUnderTest();
            owned.Run(() =>
            {
                owned.Source.Script(owned.Found(owned.Reading(39.0, 7000)));
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Script no admission answer.
                //◇   Because:    A premature offer becomes an observed unscripted call.
                owned.Source.HoldReading(1);

                owned.Series.Start(owned.Activation(Second), owned.Admission, owned.Cut(Run),
                    CancellationToken.None);
                owned.Clock.Advance(Second);
                owned.WakeInBackground();
                //◆ BoundInference:
                //◆   From:       The wake held inside the resource reading port.
                //◆   Warrants:   The series already owns this tick. No sample has been composed or offered.
                Assert.True(owned.Source.WaitUntilReading(Patience));

                SeriesStopAnswer unjoined = owned.Series.Retire(owned.Cut(TimeSpan.Zero), CancellationToken.None);

                Assert.True(owned.Source.ReadingHeld);
                Assert.Equal(CaptureStanding.Expired, unjoined.Standing);
                GapFact disclosed = unjoined.Gap;
                Assert.NotNull(disclosed);
                //◆ BoundInference:
                //◆   From:       Retirement with an owned read still held before admission.
                //◆   Warrants:   One known missed interval, without unknown write custody.
                Assert.Equal(GapKind.Missing, disclosed.Kind);
                Assert.Contains("missed intervals 1", disclosed.Reason);
                Assert.DoesNotContain("unknown custody", disclosed.Reason);

                owned.Source.ReleaseReading();
                SeriesStopAnswer joined = owned.Series.Retire(owned.Cut(Patience), CancellationToken.None);

                Assert.Equal(0, owned.Admission.Offers);
                Assert.Equal(1, owned.Source.Requests);
                Assert.Equal(CaptureStanding.Retired, joined.Standing);
                GapFact again = joined.Gap;
                Assert.NotNull(again);
                Assert.Equal(GapKind.Missing, again.Kind);
                Assert.Contains("missed intervals 1", again.Reason);
                Assert.DoesNotContain("missed intervals 2", again.Reason);
                Assert.DoesNotContain("unknown custody", again.Reason);
                Assert.Equal(1, owned.ArmedWake().Disposals);
            });
        }

        //◆ Scope:
        //◆   Covers:     Stop closes new readings and leaves the owned interval for settlement.
        //◆   Excludes:   A gap claiming a miss for a row that can still be retained.
        [Fact]
        public void Stop_ClaimsNoMissingIntervalForASampleItStillOwesAndLaterRetains()
        {
            var reading = new ResourceSeriesUnderTest();
            reading.Run(() =>
            {
                reading.Source.Script(reading.Found(reading.Reading(24.0, 4800)));
                reading.Admission.Script(reading.Written());
                reading.Source.HoldReading(1);

                reading.Series.Start(reading.Activation(Second), reading.Admission, reading.Cut(Run),
                    CancellationToken.None);
                reading.Clock.Advance(Second);
                reading.WakeInBackground();
                Assert.True(reading.Source.WaitUntilReading(Patience));

                SeriesStopAnswer stopped = reading.Series.Stop(ScriptedResourceSource.At(900000000L));

                Assert.True(reading.Source.ReadingHeld);
                Assert.Equal(CaptureStanding.StopRequested, stopped.Standing);
                Assert.Null(stopped.Gap);

                reading.Source.ReleaseReading();
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Observe the wake completing before retiring it.
                //◇   Because:    Retirement itself closes admission and would test a different path.
                Assert.True(reading.WakesFinished(Patience));
                SeriesStopAnswer retired = reading.Series.Retire(reading.Cut(Patience), CancellationToken.None);

                Assert.Equal(1, reading.Admission.Offers);
                Assert.Equal("tick-1", reading.Admission.SampleAt(0).TickId);
                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                Assert.Null(retired.Gap);
            });

            var admitting = new ResourceSeriesUnderTest();
            admitting.Run(() =>
            {
                admitting.Source.Script(admitting.Found(admitting.Reading(26.0, 5000)));
                admitting.Admission.Script(admitting.Written());
                //◆ Scope:        The companion stop case held in the first admission call.
                admitting.Admission.HoldOffer(1);

                admitting.Series.Start(admitting.Activation(Second), admitting.Admission, admitting.Cut(Run),
                    CancellationToken.None);
                admitting.Clock.Advance(Second);
                admitting.WakeInBackground();
                Assert.True(admitting.Admission.WaitUntilHolding(Patience));

                SeriesStopAnswer stopped = admitting.Series.Stop(ScriptedResourceSource.At(900000000L));

                Assert.True(admitting.Admission.Holding);
                Assert.Equal(CaptureStanding.StopRequested, stopped.Standing);
                Assert.Null(stopped.Gap);

                admitting.Admission.Release();
                Assert.True(admitting.WakesFinished(Patience));
                SeriesStopAnswer retired = admitting.Series.Retire(admitting.Cut(Patience),
                    CancellationToken.None);

                Assert.Equal(1, admitting.Admission.Offers);
                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                Assert.Null(retired.Gap);
            });
        }

        //◆ Scope:        One settlement for an interval Stop left owned, distinguishing a known non-write from unknown
        //◆               write custody.
        [Fact]
        public void Stop_SettlesAnUnretainedOwedIntervalExactlyOnceAcrossRepeatedClosure()
        {
            var declined = new ResourceSeriesUnderTest();
            declined.Run(() =>
            {
                declined.Source.Script(declined.Found(declined.Reading(28.0, 5300)));
                declined.Admission.Script(declined.Deferred());
                declined.Admission.HoldOffer(1);

                declined.Series.Start(declined.Activation(Second), declined.Admission, declined.Cut(Run),
                    CancellationToken.None);
                declined.Clock.Advance(Second);
                declined.WakeInBackground();
                Assert.True(declined.Admission.WaitUntilHolding(Patience));

                Assert.Null(declined.Series.Stop(ScriptedResourceSource.At(900000000L)).Gap);

                declined.Admission.Release();
                SeriesStopAnswer first = declined.Series.Retire(declined.Cut(Patience), CancellationToken.None);

                Assert.Equal(CaptureStanding.Retired, first.Standing);
                Assert.NotNull(first.Gap);
                Assert.Equal(GapKind.Missing, first.Gap.Kind);
                Assert.Contains("missed intervals 1", first.Gap.Reason);
                Assert.DoesNotContain("unknown custody", first.Gap.Reason);

                SeriesStopAnswer again = declined.Series.Retire(declined.Cut(Patience), CancellationToken.None);

                Assert.NotNull(again.Gap);
                Assert.Equal(GapKind.Missing, again.Gap.Kind);
                Assert.Contains("missed intervals 1", again.Gap.Reason);
                Assert.DoesNotContain("missed intervals 2", again.Gap.Reason);
            });

            var unestablished = new ResourceSeriesUnderTest();
            unestablished.Run(() =>
            {
                unestablished.Source.Script(unestablished.Found(unestablished.Reading(30.0, 5600)));
                unestablished.Admission.Script(unestablished.UncertainlyOwed());
                unestablished.Admission.HoldOffer(1);

                unestablished.Series.Start(unestablished.Activation(Second), unestablished.Admission,
                    unestablished.Cut(Run), CancellationToken.None);
                unestablished.Clock.Advance(Second);
                unestablished.WakeInBackground();
                Assert.True(unestablished.Admission.WaitUntilHolding(Patience));

                Assert.Null(unestablished.Series.Stop(ScriptedResourceSource.At(900000000L)).Gap);

                unestablished.Admission.Release();
                SeriesStopAnswer first = unestablished.Series.Retire(unestablished.Cut(Patience),
                    CancellationToken.None);

                Assert.NotNull(first.Gap);
                Assert.Equal(GapKind.Unknown, first.Gap.Kind);
                Assert.Contains("samples of unknown custody 1", first.Gap.Reason);
                Assert.DoesNotContain("missed intervals", first.Gap.Reason);

                SeriesStopAnswer again = unestablished.Series.Retire(unestablished.Cut(Patience),
                    CancellationToken.None);

                Assert.NotNull(again.Gap);
                Assert.Contains("samples of unknown custody 1", again.Gap.Reason);
                Assert.DoesNotContain("unknown custody 2", again.Gap.Reason);
            });
        }

        //◆ Scope:        Charge each later unserved interval even when the earliest interval remains owned by a stalled
        //◆               read.
        [Fact]
        public void Stop_ChargesTicksAboveAStalledReadingWithoutChargingTheIntervalItStillOwes()
        {
            var owned = new ResourceSeriesUnderTest();
            owned.Run(() =>
            {
                owned.Source.Script(owned.Found(owned.Reading(34.0, 6400)));
                owned.Admission.Script(owned.Written());
                owned.Source.HoldReading(1);

                owned.Series.Start(owned.Activation(Second), owned.Admission, owned.Cut(Run),
                    CancellationToken.None);
                owned.Clock.Advance(Second);
                owned.WakeInBackground();
                Assert.True(owned.Source.WaitUntilReading(Patience));

                owned.Clock.Advance(TimeSpan.FromSeconds(3));
                SeriesStopAnswer stopped = owned.Series.Stop(ScriptedResourceSource.At(900000000L));

                Assert.Equal(CaptureStanding.StopRequested, stopped.Standing);
                Assert.NotNull(stopped.Gap);
                Assert.Equal(GapKind.Missing, stopped.Gap.Kind);
                Assert.Contains("missed intervals 3", stopped.Gap.Reason);
                Assert.DoesNotContain("missed intervals 4", stopped.Gap.Reason);
                Assert.DoesNotContain("unknown custody", stopped.Gap.Reason);

                owned.Source.ReleaseReading();
                Assert.True(owned.WakesFinished(Patience));
                SeriesStopAnswer retired = owned.Series.Retire(owned.Cut(Patience), CancellationToken.None);

                Assert.Equal(1, owned.Admission.Offers);
                Assert.Equal("tick-1", owned.Admission.SampleAt(0).TickId);
                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                Assert.NotNull(retired.Gap);
                Assert.Equal(GapKind.Missing, retired.Gap.Kind);
                Assert.Contains("missed intervals 3", retired.Gap.Reason);
                Assert.DoesNotContain("missed intervals 4", retired.Gap.Reason);
            });
        }

        //◆ Scope:        Preserve one unavailable reading when a stopped series' owned tick settles after the closure
        //◆               sweep.
        [Fact]
        public void Stop_RecordsTheUnavailableReadingOfAnIntervalItStillOwes()
        {
            var owned = new ResourceSeriesUnderTest();
            owned.Run(() =>
            {
                owned.Source.Script(owned.Unreadable());
                owned.Source.HoldReading(1);

                owned.Series.Start(owned.Activation(Second), owned.Admission, owned.Cut(Run),
                    CancellationToken.None);
                owned.Clock.Advance(Second);
                owned.WakeInBackground();
                Assert.True(owned.Source.WaitUntilReading(Patience));

                SeriesStopAnswer stopped = owned.Series.Stop(ScriptedResourceSource.At(900000000L));

                Assert.Equal(CaptureStanding.StopRequested, stopped.Standing);
                Assert.Null(stopped.Gap);

                owned.Source.ReleaseReading();
                Assert.True(owned.WakesFinished(Patience));
                SeriesStopAnswer first = owned.Series.Retire(owned.Cut(Patience), CancellationToken.None);

                Assert.Equal(0, owned.Admission.Offers);
                Assert.Equal(CaptureStanding.Retired, first.Standing);
                Assert.NotNull(first.Gap);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Assert a late unavailable interval after the sweep.
                //◇   Because:    A settlement guarded solely by the high-water mark would lose this reading.
                Assert.Equal(GapKind.Unavailable, first.Gap.Kind);
                Assert.Contains("unreadable readings 1", first.Gap.Reason);
                Assert.DoesNotContain("missed intervals", first.Gap.Reason);
                Assert.DoesNotContain("unknown custody", first.Gap.Reason);

                SeriesStopAnswer again = owned.Series.Retire(owned.Cut(Patience), CancellationToken.None);

                Assert.NotNull(again.Gap);
                Assert.Equal(GapKind.Unavailable, again.Gap.Kind);
                Assert.Contains("unreadable readings 1", again.Gap.Reason);
                Assert.DoesNotContain("unreadable readings 2", again.Gap.Reason);
                Assert.DoesNotContain("missed intervals", again.Gap.Reason);
            });
        }
    }
}
