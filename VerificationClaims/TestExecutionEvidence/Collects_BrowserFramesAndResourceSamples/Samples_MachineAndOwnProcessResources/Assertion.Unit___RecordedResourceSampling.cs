//◆ Proves this series' cadence, original-sample custody, honest missingness and nonblocking closure protocol.
//◆ Best-known arts: controlled logical time; independent observation oracle; causal rendezvous.
//◇ Minimal sufficiency: One original sample per tick needs no sample queue or batch identity.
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
    //◆ Scope of these claims: the series' own protocol, cadence arithmetic and custody against controlled ports.
    //◆ They are honest for that protocol and prove nothing about real processor counters, free disk, process
    //◆ identity or an actual Record append, which belong to the owners of those effects.
    public sealed class RecordedResourceSamplingTest
    {
        private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan Run = TimeSpan.FromMinutes(20);
        private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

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

        //◆ Keep machine and exact owned-process identity, units, clock domain and acquisition observations.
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
                //◆ The timer is a wakeup: armed for one cadence period, and given no period of its own, so every
                //◆ wake is one this owner asked for.
                Assert.Equal(Second, owned.ArmedWake().DueTime);
                Assert.Equal(Timeout.InfiniteTimeSpan, owned.ArmedWake().Period);
                //◆ Start takes no reading of its own: the first sample belongs to the first logical tick.
                Assert.Equal(0, owned.Admission.Offers);
                Assert.Equal(0, owned.Source.Requests);

                owned.Clock.Advance(Second);
                Assert.True(owned.Wake());
                owned.Clock.Advance(Second);
                Assert.True(owned.Wake());

                Assert.Equal(2, owned.Admission.Offers);
                ResourceSample one = owned.Admission.SampleAt(0);
                ResourceSample two = owned.Admission.SampleAt(1);
                //◆ One original sample per logical tick, each keyed by its own tick and never by a callback count.
                Assert.Equal("tick-1", one.TickId);
                Assert.Equal("tick-2", two.TickId);
                Assert.NotSame(one, two);

                //◆ Every measured machine quantity arrives exactly as the port reported it.
                Assert.Equal(Disposition.Observed, one.CpuPercent.Disposition);
                Assert.Equal(37.5, one.CpuPercent.Value);
                Assert.Equal(TimeSpan.FromMilliseconds(8750), one.CpuBusyTime.Value);
                Assert.Equal(TimeSpan.FromMilliseconds(32000), one.CpuCapacityTime.Value);
                Assert.Equal(6442450944L, one.MemoryInUseBytes.Value);
                Assert.Equal(2147483648L, one.MemoryAvailableBytes.Value);
                Assert.Equal(41.25, two.CpuPercent.Value);
                //◇ Free disk is unavailable in this reading with a non-zero value beside it, so a body that zeroed
                //◇ an unknown quantity would be caught here instead of passing as a plausible number.
                Assert.Equal(Disposition.Unavailable, one.FreeDiskBytes.Disposition);
                Assert.Equal(-1L, one.FreeDiskBytes.Value);
                //◆ The sample carries the reading's own persisted observation, in the producing port's clock
                //◆ domain, so no raw timestamp of this case's clock can stand in one of its coordinates.
                Assert.Same(first.Observed, one.Observed);
                Assert.Equal(ScriptedResourceSource.Domain, one.Observed.ClockDomain);

                //◆ Each own process keeps its exact identity of pid plus birth time. The process matching the
                //◆ activation's host participant is recorded as that established identity; the other member keeps
                //◆ the honest owned-process custody category, with its exact identity retained.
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
                //◇ An absent own-process reading keeps its disposition and its non-zero sentinel, so a zeroed or
                //◇ promoted own-process quantity cannot pass.
                Assert.Equal(Disposition.Absent, member.CpuPercentOfMachine.Disposition);
                Assert.Equal(-273.5, member.CpuPercentOfMachine.Value);

                //◆ Membership is read fresh for each tick, under this execution's own owned scope.
                Assert.Equal(2, owned.Source.MemberReads);
                Assert.Equal(owned.ExecutionId, owned.Source.ScopeAsked(0).ScopeId);
                Assert.Equal(OwnedScopeKind.Execution, owned.Source.ScopeAsked(0).Kind);

                MachineSampleRequest asked = owned.Source.RequestAt(0);
                Assert.Equal(owned.Binding.Root.Identity, asked.StorageRoot);
                Assert.Equal(2, asked.OwnProcesses.Length);
                Assert.Same(owned.HostProcess, asked.OwnProcesses[0]);
                Assert.Same(owned.MemberProcess, asked.OwnProcesses[1]);
                //◆ The reading has its own one-cadence budget, so one tick's observation cannot occupy the next
                //◆ tick's interval.
                Assert.Equal(Second, asked.Cut.Bound);
                //◆ The first sample opens no interval, and the accepted reading opens the next one, so two
                //◆ recorded samples bracket the interval their CpuPercent covers.
                Assert.Null(asked.Previous);
                Assert.Same(first, owned.Source.RequestAt(1).Previous);
                //◆ The sample is admitted under the series' one original cut, never a cut minted per attempt.
                Assert.Equal(execution.EntryTimestamp, owned.Admission.CutAt(0).EntryTimestamp);
                Assert.Equal(Run, owned.Admission.CutAt(0).Bound);

                SeriesStopAnswer retired = owned.Series.Retire(owned.Cut(Patience), CancellationToken.None);

                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                //◆ Every due tick was served, so a healthy series discloses no gap and reads no clock for one.
                Assert.Null(retired.Gap);
                Assert.Equal(0, owned.Source.ClockReads);
                Assert.Equal(1, owned.ArmedWake().Disposals);
            });
        }

        //◆ A missing/failed reading is an explicit gap; no successful empty sample is fabricated.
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
                //◆ A reading the port could not establish admits nothing: no sample with zeroed CPU, memory or
                //◆ free disk stands in for it.
                Assert.Equal(0, owned.Admission.Offers);

                //◆ Three cadence periods pass with no wake delivered at all, so two intervals are missed outright.
                owned.Clock.Advance(TimeSpan.FromSeconds(3));
                Assert.True(owned.Wake());

                //◆ The one sample taken now is this tick's own reading, never a backfilled reading attributed to an
                //◆ interval nobody observed.
                Assert.Equal(1, owned.Admission.Offers);
                Assert.Equal("tick-4", owned.Admission.SampleAt(0).TickId);
                Assert.Same(late.Observed, owned.Admission.SampleAt(0).Observed);
                //◇ The failed reading opened no interval, so this sample still has no predecessor: a body that had
                //◇ kept the unestablished reading as one would be caught here.
                Assert.Null(owned.Source.RequestAt(1).Previous);

                ObservationTime cutoff = ScriptedResourceSource.At(900000000L);
                SeriesStopAnswer stopped = owned.Series.Stop(cutoff);

                Assert.Equal(CaptureStanding.StopRequested, stopped.Standing);
                GapFact gap = stopped.Gap;
                Assert.NotNull(gap);
                Assert.Equal("ResourceSeries", gap.Source);
                //◆ The two causes stay distinct and are merged into one disclosure without upgrading one another:
                //◆ an unavailable reading outranks a missed interval, and both counts are stated.
                Assert.Equal(GapKind.Unavailable, gap.Kind);
                Assert.Contains("unreadable readings 1", gap.Reason);
                Assert.Contains("missed intervals 2", gap.Reason);
                //◆ The resource series is a per-run obligation, attributed to no command and no window.
                Assert.Null(gap.Command);
                Assert.Null(gap.WindowId);
                Assert.Equal(EvidenceSourceKind.ResourceSeries, gap.Obligation.Source);
                Assert.Equal(EvidenceRequirement.Required, gap.Obligation.Requirement);
                Assert.Null(gap.Obligation.TriggerClass);
                //◆ The extent begins at an actual reading of the producing clock domain, and the requested cutoff
                //◆ ends it because it is established in that same domain and is no earlier.
                Assert.NotNull(gap.Extent.From);
                Assert.Equal(ScriptedResourceSource.Domain, gap.Extent.From.ClockDomain);
                Assert.Same(cutoff, gap.Extent.To);
                Assert.NotNull(gap.Observed);
            });
        }

        //◆ No queue/batch protocol is recreated; actual acting native collection or append remains honestly
        //◆ owed.
        [Fact]
        public void Stop_DoesNotWaitForRecordIoAndRetainsUncertainSampleCustody()
        {
            var owned = new ResourceSeriesUnderTest();
            owned.Run(() =>
            {
                owned.Source.Script(owned.Found(owned.Reading(22.5, 4400)));
                //◆ The first append leaves custody genuinely unknown; the retry of that same value then commits.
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

                //◆ Stop returned while the admission was still inside its held append: closure waited for no
                //◆ record I/O at all.
                //◇ This is a causal observation of the actual hold, not a measured duration, so a fast or slow
                //◇ host cannot make it pass or fail by accident.
                Assert.True(owned.Admission.Holding);
                Assert.Equal(CaptureStanding.StopRequested, stopped.Standing);

                //◆ The held sample is retained and retried as the same observation under the same one original
                //◆ cut: it is never reread, and one tick never acquires a second identity.
                Assert.Equal(2, owned.Admission.Offers);
                Assert.Same(owned.Admission.SampleAt(0), owned.Admission.SampleAt(1));
                Assert.Equal("tick-1", owned.Admission.SampleAt(1).TickId);
                Assert.Equal(execution.EntryTimestamp, owned.Admission.CutAt(1).EntryTimestamp);
                Assert.Equal(execution.Bound, owned.Admission.CutAt(1).Bound);
                Assert.Equal(1, owned.Source.Requests);

                owned.Admission.Release();
                SeriesStopAnswer retired = owned.Series.Retire(owned.Cut(Patience), CancellationToken.None);

                //◆ The held append drained on its own late return, so retirement joined on that actual return
                //◆ without any later unrelated public operation driving it.
                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                //◆ Nothing further was submitted after the stop request.
                Assert.Equal(1, owned.Source.Requests);
                Assert.Equal(2, owned.Admission.Offers);
                Assert.Equal(1, owned.ArmedWake().Disposals);

                GapFact gap = retired.Gap;
                Assert.NotNull(gap);
                //◆ The interval that fell due while the append was held is a missed interval. The sample that
                //◆ drained is not a gap, so no unknown custody is claimed for it.
                Assert.Equal(GapKind.Missing, gap.Kind);
                Assert.Contains("missed intervals 1", gap.Reason);
                Assert.DoesNotContain("unknown custody", gap.Reason);
                //◆ A cutoff of another clock domain never ends this extent: its ticks are not compared with this
                //◆ series' own, and no observation already made is retimed into it.
                Assert.NotSame(foreign, gap.Extent.To);
                Assert.Equal(ScriptedResourceSource.Domain, gap.Extent.To.ClockDomain);
            });
        }

        //◆ Late/undelivered callbacks cannot extend execution or silently merge several original samples.
        [Fact]
        public void Sampling_UsesLogicalCadenceWithoutCallbackDeadlineAuthority()
        {
            var owned = new ResourceSeriesUnderTest();
            owned.Run(() =>
            {
                owned.Source.Script(owned.Found(owned.Reading(18.0, 3300)));
                owned.Admission.Script(owned.Written());
                //◆ A run budget of three cadence periods, so the ticks due inside it are exactly one, two, three.
                owned.Series.Start(owned.Activation(Second), owned.Admission, owned.Cut(TimeSpan.FromSeconds(3)),
                    CancellationToken.None);

                //◆ A wake before its logical boundary serves no tick: it only rearms.
                Assert.True(owned.Wake());
                Assert.Equal(0, owned.Admission.Offers);
                Assert.Equal(0, owned.Source.Requests);
                Assert.Equal(Second, owned.ArmedWake().DueTime);

                owned.Clock.Advance(Second);
                Assert.True(owned.Wake());
                Assert.Equal(1, owned.Admission.Offers);

                //◆ Three further deliveries with no logical time passing invent no sample and no timestamp: a
                //◆ callback count is not a tick count.
                Assert.True(owned.Wake());
                Assert.True(owned.Wake());
                Assert.True(owned.Wake());
                Assert.Equal(1, owned.Admission.Offers);
                Assert.Equal(1, owned.Source.Requests);
                Assert.Equal("tick-1", owned.Admission.SampleAt(0).TickId);

                //◆ A wake delivered long after the execution cut lapsed takes no reading and rearms nothing: it
                //◆ cannot extend that one original budget.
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
                //◆ Exactly the two intervals that fell due inside the run budget and were never served are
                //◆ missing. The nine seconds of wall time past the deadline add none, because the series ended at
                //◆ its budget rather than at a callback.
                Assert.Equal(GapKind.Missing, gap.Kind);
                Assert.Contains("missed intervals 2", gap.Reason);

                //◆ A callback already queued when Dispose returned acts on nothing after retirement.
                owned.ArmedWake().Deliver();
                Assert.Equal(1, owned.Admission.Offers);
                Assert.Equal(1, owned.Source.Requests);
                Assert.Equal(1, owned.ArmedWake().Disposals);
            });
        }

        //◆ A known absence of configured coverage still owes its resource series at the owner's baseline cadence
        //◆ (REQ-016 O75: every run, once a second), while a resolution that failed invents no configured value
        //◆ and stays explicitly unavailable.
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

                //◆ The series runs healthily at one second, independently of any optional frame or video coverage.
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

                //◆ An unknown resolution yields no cadence at all: nothing is armed, nothing is read, and no
                //◆ sample is produced from a value nobody configured.
                Assert.Equal(CaptureStanding.Degraded, degraded.Standing);
                Assert.Contains("no sample cadence", degraded.Reason);
                Assert.Null(unresolved.Clock.ArmedWake);
                Assert.Equal(0, unresolved.Source.Requests);
                Assert.Equal(0, unresolved.Admission.Offers);

                SeriesStopAnswer stopped = unresolved.Series.Stop(ScriptedResourceSource.At(900000000L));

                GapFact gap = stopped.Gap;
                Assert.NotNull(gap);
                //◆ The whole series is explicitly unavailable, with an objectively timed disclosure rather than a
                //◆ silent absence or an invented sample.
                Assert.Equal(GapKind.Unavailable, gap.Kind);
                Assert.Contains("no sample cadence", gap.Reason);
                Assert.DoesNotContain("missed intervals", gap.Reason);
                Assert.NotNull(gap.Observed);
                Assert.Equal(ScriptedResourceSource.Domain, gap.Observed.ClockDomain);
                Assert.Equal(EvidenceRequirement.Required, gap.Obligation.Requirement);
            });
        }

        //◆ Unreadable own-process membership ends its tick as one unavailable reading: no sample is composed from
        //◆ a membership nobody established, and one interval never yields two counts.
        [Fact]
        public void Sampling_RecordsOneUnavailableTickWhenOwnMembershipIsUnreadable()
        {
            var owned = new ResourceSeriesUnderTest();
            owned.Run(() =>
            {
                owned.Series.Start(owned.Activation(Second), owned.Admission, owned.Cut(Run),
                    CancellationToken.None);

                //◆ The membership read itself fails, so this execution's own processes are unknown.
                owned.Source.MembersFail = true;
                owned.Clock.Advance(Second);
                Assert.True(owned.Wake());

                //◆ The host's own identity could not be read, with the scope members still returned, which is the
                //◆ other reachable shape of unreadable membership.
                owned.Source.MembersFail = false;
                owned.MembershipWithoutSelf();
                owned.Clock.Advance(Second);
                Assert.True(owned.Wake());

                //◆ No machine reading is taken over a membership nobody established, and no sample is offered: an
                //◆ empty or host-less Own set would state an own-process absence that was never observed.
                Assert.Equal(2, owned.Source.MemberReads);
                Assert.Equal(0, owned.Source.Requests);
                Assert.Equal(0, owned.Admission.Offers);

                SeriesStopAnswer retired = owned.Series.Retire(owned.Cut(Patience), CancellationToken.None);

                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                GapFact gap = retired.Gap;
                Assert.NotNull(gap);
                //◆ Exactly one unavailable reading per tick, and neither tick is also counted as a missed
                //◆ interval: one interval is accounted once, by one cause.
                Assert.Equal(GapKind.Unavailable, gap.Kind);
                Assert.Contains("unreadable readings 2", gap.Reason);
                Assert.DoesNotContain("missed intervals", gap.Reason);
                Assert.DoesNotContain("unknown custody", gap.Reason);
            });
        }

        //◆ A thrown admission establishes nothing about its write, so the same frozen value is kept and retried
        //◆ and its acceptance still opens the next interval; a definite refusal is a known loss and is not retried.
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

                //◆ The thrown call left custody unknown, so the value stayed this owner's and its next attempt was
                //◆ the same frozen observation, never a reading taken afresh for that tick.
                Assert.Equal(3, faulted.Admission.Offers);
                Assert.Same(faulted.Admission.SampleAt(0), faulted.Admission.SampleAt(1));
                Assert.Equal("tick-1", faulted.Admission.SampleAt(1).TickId);
                Assert.Equal("tick-2", faulted.Admission.SampleAt(2).TickId);
                Assert.Equal(2, faulted.Source.Requests);
                //◆ The late acceptance of that original value opens the next CPU interval exactly once, so the
                //◆ following tick's reading is bracketed by the reading that was actually retained.
                Assert.Same(first, faulted.Source.RequestAt(1).Previous);

                SeriesStopAnswer retired = faulted.Series.Retire(faulted.Cut(Patience), CancellationToken.None);

                //◆ Nothing was lost: the value was eventually retained, so no interval is reported missing. A body
                //◆ that had read the thrown call as a known refusal would have released it and counted one.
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

                //◆ A definite refusal will never become an acceptance, so the value is released instead of being
                //◆ offered again: the next offer is the next tick's own reading, not the refused one retried.
                Assert.Equal(2, refused.Admission.Offers);
                Assert.NotSame(refused.Admission.SampleAt(0), refused.Admission.SampleAt(1));
                Assert.Equal("tick-1", refused.Admission.SampleAt(0).TickId);
                Assert.Equal("tick-2", refused.Admission.SampleAt(1).TickId);

                SeriesStopAnswer retired = refused.Series.Retire(refused.Cut(Patience), CancellationToken.None);

                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                GapFact gap = retired.Gap;
                Assert.NotNull(gap);
                //◆ A refused sample is an interval with no retained sample - a known loss - and never unknown
                //◆ custody, which is a different fact (REQ-008).
                Assert.Equal(GapKind.Missing, gap.Kind);
                Assert.DoesNotContain("unknown custody", gap.Reason);
            });
        }

        //◆ A retirement that cannot join an acting admission still discloses that in-flight sample as unknown
        //◆ custody, exactly once however often retirement is repeated or however late the answer arrives.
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

                //◆ A retirement whose budget is already spent cannot observe the end of the acting append.
                SeriesStopAnswer unjoined = owned.Series.Retire(owned.Cut(TimeSpan.Zero), CancellationToken.None);

                Assert.True(owned.Admission.Holding);
                Assert.Equal(CaptureStanding.Expired, unjoined.Standing);
                GapFact first = unjoined.Gap;
                Assert.NotNull(first);
                //◆ The value was this owner's before the port was crossed, so the interval is disclosed as the
                //◆ unknown custody it actually is, not dropped and not called a known missed interval.
                Assert.Equal(GapKind.Unknown, first.Kind);
                Assert.Contains("samples of unknown custody 1", first.Reason);
                Assert.DoesNotContain("missed intervals", first.Reason);

                owned.Admission.Release();
                SeriesStopAnswer joined = owned.Series.Retire(owned.Cut(Patience), CancellationToken.None);

                //◆ The late answer is observed on the repeated retirement, and the one interval already disclosed
                //◆ is not counted a second time.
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

        //◆ Retirement is the final admission closure: once an interval has been disclosed as one with no retained
        //◆ sample, no attempt on that interval may begin, so the record cannot hold that tick's sample beside a
        //◆ gap stating the interval kept none.
        [Fact]
        public void Retire_AdmitsNoAttemptForAnIntervalItAlreadyDisclosedAsMissing()
        {
            var owned = new ResourceSeriesUnderTest();
            owned.Run(() =>
            {
                owned.Source.Script(owned.Found(owned.Reading(39.0, 7000)));
                //◆ No admission answer is scripted at all: an attempt that began anyway would be an unscripted
                //◆ offer, which this arrangement's cleanup also refuses.
                owned.Source.HoldReading(1);

                owned.Series.Start(owned.Activation(Second), owned.Admission, owned.Cut(Run),
                    CancellationToken.None);
                owned.Clock.Advance(Second);
                owned.WakeInBackground();
                //◆ The wake is inside the reading port, so this tick has been measured but is not yet owned and
                //◆ nothing has been submitted for it.
                Assert.True(owned.Source.WaitUntilReading(Patience));

                SeriesStopAnswer unjoined = owned.Series.Retire(owned.Cut(TimeSpan.Zero), CancellationToken.None);

                Assert.True(owned.Source.ReadingHeld);
                Assert.Equal(CaptureStanding.Expired, unjoined.Standing);
                GapFact disclosed = unjoined.Gap;
                Assert.NotNull(disclosed);
                //◆ Nothing had been submitted, so the honest disclosure is a known interval with no retained
                //◆ sample, not unknown custody.
                Assert.Equal(GapKind.Missing, disclosed.Kind);
                Assert.Contains("missed intervals 1", disclosed.Reason);
                Assert.DoesNotContain("unknown custody", disclosed.Reason);

                owned.Source.ReleaseReading();
                SeriesStopAnswer joined = owned.Series.Retire(owned.Cut(Patience), CancellationToken.None);

                //◆ The reading completed after that disclosure and its value was composed, yet no attempt on it
                //◆ reached the admission port.
                Assert.Equal(0, owned.Admission.Offers);
                Assert.Equal(1, owned.Source.Requests);
                Assert.Equal(CaptureStanding.Retired, joined.Standing);
                GapFact again = joined.Gap;
                Assert.NotNull(again);
                //◆ The one interval stays counted exactly once: the value composed after the sweep is owned but
                //◆ its loss was already accounted.
                Assert.Equal(GapKind.Missing, again.Kind);
                Assert.Contains("missed intervals 1", again.Reason);
                Assert.DoesNotContain("missed intervals 2", again.Reason);
                Assert.DoesNotContain("unknown custody", again.Reason);
                Assert.Equal(1, owned.ArmedWake().Disposals);
            });
        }

        //◆ A stop closes new readings but keeps the interval already under way this owner's duty, so that
        //◆ interval is never claimed missing while its own sample can still be retained: a retained row and a
        //◆ gap asserting its interval kept nothing must never both be true.
        [Fact]
        public void Stop_ClaimsNoMissingIntervalForASampleItStillOwesAndLaterRetains()
        {
            var reading = new ResourceSeriesUnderTest();
            reading.Run(() =>
            {
                reading.Source.Script(reading.Found(reading.Reading(24.0, 4800)));
                reading.Admission.Script(reading.Written());
                //◆ The stop lands while the tick is being measured: owned, with nothing submitted for it yet.
                reading.Source.HoldReading(1);

                reading.Series.Start(reading.Activation(Second), reading.Admission, reading.Cut(Run),
                    CancellationToken.None);
                reading.Clock.Advance(Second);
                reading.WakeInBackground();
                Assert.True(reading.Source.WaitUntilReading(Patience));

                SeriesStopAnswer stopped = reading.Series.Stop(ScriptedResourceSource.At(900000000L));

                Assert.True(reading.Source.ReadingHeld);
                Assert.Equal(CaptureStanding.StopRequested, stopped.Standing);
                //◆ Nothing is claimed lost for an interval this owner still owes.
                Assert.Null(stopped.Gap);

                reading.Source.ReleaseReading();
                //◆ The claim is about what this owner does with an interval it still owes, so the case observes
                //◆ its own callback actually finishing before closing admission. Retiring first would close new
                //◆ admission before the callback resumed, which is the separate retirement claim below.
                Assert.True(reading.WakesFinished(Patience));
                SeriesStopAnswer retired = reading.Series.Retire(reading.Cut(Patience), CancellationToken.None);

                //◆ A stop does not close admission, so the sample this owner still owed was retained.
                Assert.Equal(1, reading.Admission.Offers);
                Assert.Equal("tick-1", reading.Admission.SampleAt(0).TickId);
                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                //◆ The row stands with no gap at all: the interval was never claimed absent.
                Assert.Null(retired.Gap);
            });

            var admitting = new ResourceSeriesUnderTest();
            admitting.Run(() =>
            {
                admitting.Source.Script(admitting.Found(admitting.Reading(26.0, 5000)));
                admitting.Admission.Script(admitting.Written());
                //◆ The same boundary one step later: the stop lands while the first attempt is at the port.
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

        //◆ An interval a stop left this owner's duty, whose sample is then not retained, is settled once and
        //◆ stays settled once however often closure is repeated - as a known loss when nothing was written, and
        //◆ as unknown custody when the write was left unestablished.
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

                //◆ The sink declined and wrote nothing, so the interval is a known one with no retained sample.
                Assert.Equal(CaptureStanding.Retired, first.Standing);
                Assert.NotNull(first.Gap);
                Assert.Equal(GapKind.Missing, first.Gap.Kind);
                Assert.Contains("missed intervals 1", first.Gap.Reason);
                Assert.DoesNotContain("unknown custody", first.Gap.Reason);

                SeriesStopAnswer again = declined.Series.Retire(declined.Cut(Patience), CancellationToken.None);

                //◆ Repeating the closure neither charges that interval again nor forgets it.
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

                //◆ The write may have landed, so custody stays unknown rather than becoming a known loss.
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

        //◆ Leaving one owed interval uncharged must not excuse the intervals above it: a reading stalled across
        //◆ several cadences still charges every tick that came due and went unserved, and charges its own
        //◆ interval neither twice nor not at all.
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

                //◆ Three further cadence periods pass while that one reading is still inside the port, so ticks
                //◆ two, three and four came due and no wake could serve any of them.
                owned.Clock.Advance(TimeSpan.FromSeconds(3));
                SeriesStopAnswer stopped = owned.Series.Stop(ScriptedResourceSource.At(900000000L));

                Assert.Equal(CaptureStanding.StopRequested, stopped.Standing);
                Assert.NotNull(stopped.Gap);
                //◆ Exactly the three unserved intervals are charged. The owed first interval is not among them,
                //◆ and leaving it out has not excused the three above it.
                Assert.Equal(GapKind.Missing, stopped.Gap.Kind);
                Assert.Contains("missed intervals 3", stopped.Gap.Reason);
                Assert.DoesNotContain("missed intervals 4", stopped.Gap.Reason);
                Assert.DoesNotContain("unknown custody", stopped.Gap.Reason);

                owned.Source.ReleaseReading();
                Assert.True(owned.WakesFinished(Patience));
                SeriesStopAnswer retired = owned.Series.Retire(owned.Cut(Patience), CancellationToken.None);

                //◆ The owed interval's sample was retained after the stop, so the count stays at three: it is
                //◆ neither charged late nor lost from the three already established.
                Assert.Equal(1, owned.Admission.Offers);
                Assert.Equal("tick-1", owned.Admission.SampleAt(0).TickId);
                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                Assert.NotNull(retired.Gap);
                Assert.Equal(GapKind.Missing, retired.Gap.Kind);
                Assert.Contains("missed intervals 3", retired.Gap.Reason);
                Assert.DoesNotContain("missed intervals 4", retired.Gap.Reason);
            });
        }

        //◆ An interval a stop left this owner's duty, whose reading then establishes nothing, is recorded as its
        //◆ own unavailable reading - not silently dropped because the closure had already swept past that tick,
        //◆ and not relabelled a missed interval.
        [Fact]
        public void Stop_RecordsTheUnavailableReadingOfAnIntervalItStillOwes()
        {
            var owned = new ResourceSeriesUnderTest();
            owned.Run(() =>
            {
                //◆ The reading this owner is still owed will establish nothing at all.
                owned.Source.Script(owned.Unreadable());
                owned.Source.HoldReading(1);

                owned.Series.Start(owned.Activation(Second), owned.Admission, owned.Cut(Run),
                    CancellationToken.None);
                owned.Clock.Advance(Second);
                owned.WakeInBackground();
                Assert.True(owned.Source.WaitUntilReading(Patience));

                SeriesStopAnswer stopped = owned.Series.Stop(ScriptedResourceSource.At(900000000L));

                //◆ Nothing is claimed lost yet for an interval this owner still owes.
                Assert.Equal(CaptureStanding.StopRequested, stopped.Standing);
                Assert.Null(stopped.Gap);

                owned.Source.ReleaseReading();
                Assert.True(owned.WakesFinished(Patience));
                SeriesStopAnswer first = owned.Series.Retire(owned.Cut(Patience), CancellationToken.None);

                //◆ No sample was composed over a reading that established nothing.
                Assert.Equal(0, owned.Admission.Offers);
                Assert.Equal(CaptureStanding.Retired, first.Standing);
                Assert.NotNull(first.Gap);
                //◆ The interval is its own unavailable reading, counted once. A settlement that had taken the
                //◆ closure's own high-water mark as its guard would have recorded nothing here at all.
                Assert.Equal(GapKind.Unavailable, first.Gap.Kind);
                Assert.Contains("unreadable readings 1", first.Gap.Reason);
                Assert.DoesNotContain("missed intervals", first.Gap.Reason);
                Assert.DoesNotContain("unknown custody", first.Gap.Reason);

                SeriesStopAnswer again = owned.Series.Retire(owned.Cut(Patience), CancellationToken.None);

                //◆ Repeating the closure neither charges that interval again nor forgets it.
                Assert.NotNull(again.Gap);
                Assert.Equal(GapKind.Unavailable, again.Gap.Kind);
                Assert.Contains("unreadable readings 1", again.Gap.Reason);
                Assert.DoesNotContain("unreadable readings 2", again.Gap.Reason);
                Assert.DoesNotContain("missed intervals", again.Gap.Reason);
            });
        }
    }
}
