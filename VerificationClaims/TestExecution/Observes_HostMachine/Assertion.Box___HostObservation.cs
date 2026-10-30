// ◆ Box cases for HostObservation through HostMachineBox.Create on the real OS and clock.
using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;
using Xunit;

namespace Mega.Tests.TestExecution.Observes_HostMachine
{
    public sealed class HostObservationBoxTest
    {
        // [Constraint] REQ-015: the exact test process is Alive with its exit code Absent; the same PID with another
        //   start time (as after PID reuse) is NotPresent in the same answer, never Exited: nothing holds that named
        //   identity, which is no exit of the process actually on that PID.
        [Fact]
        public void ObserveProcesses_ReportsTheExactProcessAlive_AndAnotherStartTimeNotPresent()
        {
            ProcessRef own = ObservesHostMachineSetup.Own();
            var reused = new ProcessRef(own.Pid, own.StartTime.AddSeconds(-1), own.Scope);
            ObserveProcessesResult result = ObservesHostMachineSetup.Compose().ObserveProcesses(new ObserveProcessesRequest(ImmutableArray.Create(own, reused), ObservesHostMachineSetup.Cut()), CancellationToken.None);
            Assert.Equal(ReadingStatus.Found, result.Status);
            Assert.Equal(ProcessState.Alive, result.Standings[0].State);
            Assert.Equal(Disposition.Absent, result.Standings[0].ExitCode.Disposition);
            Assert.Equal(ProcessState.NotPresent, result.Standings[1].State);
            Assert.Same(reused, result.Standings[1].Process);
        }

        // [Constraint] the original cut and token decide, elapsed first: a cut that already lapsed answers Expired and
        //   a withdrawn call Cancelled, each with no standings; the open-cut twin is the case above.
        [Fact]
        public void ObserveProcesses_AnswersExpiredOrCancelled_FromTheOriginalCut()
        {
            IHostObservation box = ObservesHostMachineSetup.Compose();
            ImmutableArray<ProcessRef> own = ImmutableArray.Create(ObservesHostMachineSetup.Own());
            ObserveProcessesResult expired = box.ObserveProcesses(new ObserveProcessesRequest(own, new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.Zero)), CancellationToken.None);
            Assert.Equal(ReadingStatus.Expired, expired.Status);
            Assert.Empty(expired.Standings);
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                ObserveProcessesResult cancelled = box.ObserveProcesses(new ObserveProcessesRequest(own, ObservesHostMachineSetup.Cut()), withdrawn.Token);
                Assert.Equal(ReadingStatus.Cancelled, cancelled.Status);
                Assert.Empty(cancelled.Standings);
            }
        }

        // [Constraint] REQ-016: a first sample has no CPU share and Observed memory and free disk; the next sample,
        //   given the first as Previous, has a machine CPU share and the test process's share of the machine over that
        //   one interval, both within 0..100, the process's share positive after it spent processor time.
        [Fact]
        public void SampleMachine_GivesMachineAndOwnShares_OverTheIntervalFromTheCallersPrevious()
        {
            IHostObservation box = ObservesHostMachineSetup.Compose();
            ImmutableArray<ProcessRef> own = ImmutableArray.Create(ObservesHostMachineSetup.Own());
            string root = Path.GetTempPath();
            MachineSampleResult first = box.SampleMachine(new MachineSampleRequest(root, own, null, ObservesHostMachineSetup.Cut()), CancellationToken.None);
            Assert.Equal(ReadingStatus.Found, first.Status);
            Assert.Equal(Disposition.Unavailable, first.Sample.CpuPercent.Disposition);
            Assert.Equal(Disposition.Unavailable, first.Sample.Own[0].CpuPercentOfMachine.Disposition);
            Assert.Equal(Disposition.Observed, first.Sample.MemoryInUseBytes.Disposition);
            Assert.Equal(Disposition.Observed, first.Sample.MemoryAvailableBytes.Disposition);
            Assert.Equal(Disposition.Observed, first.Sample.FreeDiskBytes.Disposition);
            Assert.Equal(Disposition.Observed, first.Sample.Own[0].PrivateBytes.Disposition);

            Stopwatch busy = Stopwatch.StartNew();
            double spin = 0;
            while (busy.ElapsedMilliseconds < 300) spin += Math.Sqrt(busy.ElapsedTicks);
            Assert.True(spin > 0);

            MachineSampleResult second = box.SampleMachine(new MachineSampleRequest(root, own, first.Sample, ObservesHostMachineSetup.Cut()), CancellationToken.None);
            Assert.Equal(ReadingStatus.Found, second.Status);
            Assert.Equal(Disposition.Observed, second.Sample.CpuPercent.Disposition);
            Assert.InRange(second.Sample.CpuPercent.Value, 0.0, 100.0);
            Assert.Equal(Disposition.Observed, second.Sample.Own[0].CpuPercentOfMachine.Disposition);
            Assert.InRange(second.Sample.Own[0].CpuPercentOfMachine.Value, double.Epsilon, 100.0);
            Assert.True(second.Sample.Own[0].ProcessorTime.Value > first.Sample.Own[0].ProcessorTime.Value);
            Assert.Equal(first.Sample.Observed.ClockDomain, second.Sample.Observed.ClockDomain);
            Assert.True(ObservedDuration.Between(first.Sample.Observed, second.Sample.Observed).Value >= TimeSpan.FromMilliseconds(300));
        }

        // [Constraint] a storage root that does not exist makes only the free-disk value Unavailable; every other
        //   machine field stays Observed.
        [Fact]
        public void SampleMachine_MarksOnlyFreeDiskUnavailable_ForAMissingStorageRoot()
        {
            string missing = Path.Combine(Path.GetTempPath(), "h1-missing-" + Guid.NewGuid().ToString("N"), "below");
            MachineSampleResult result = ObservesHostMachineSetup.Compose().SampleMachine(new MachineSampleRequest(missing, ImmutableArray.Create(ObservesHostMachineSetup.Own()), null, ObservesHostMachineSetup.Cut()), CancellationToken.None);
            Assert.Equal(ReadingStatus.Found, result.Status);
            Assert.Equal(Disposition.Unavailable, result.Sample.FreeDiskBytes.Disposition);
            Assert.Equal(Disposition.Observed, result.Sample.CpuBusyTime.Disposition);
            Assert.Equal(Disposition.Observed, result.Sample.MemoryInUseBytes.Disposition);
            Assert.Equal(Disposition.Observed, result.Sample.Own[0].ProcessorTime.Disposition);
        }

        // [Constraint] REQ-025: UTC Observed within the caller's bracket, the tick in persisted units of the process
        //   clock, and the options' producing clock domain ("mega-clock-" and the acquired context) on every reading,
        //   whose tick difference covers the time that passed between them.
        [Fact]
        public void ReadClock_GivesUtcTheTickAndTheContextsDomain_AcrossReads()
        {
            HostMachineOptions options = ObservesHostMachineSetup.Options();
            IHostObservation box = HostMachineBox.Create(options);
            DateTimeOffset utcBefore = TimeProvider.System.GetUtcNow();
            ClockReading first = box.ReadClock();
            DateTimeOffset utcAfter = TimeProvider.System.GetUtcNow();
            Assert.Equal(Disposition.Observed, first.Observed.UtcDisposition);
            Assert.InRange(first.Observed.UtcBefore, utcBefore, utcAfter);
            Assert.InRange(first.Observed.UtcAfter, first.Observed.UtcBefore, utcAfter);
            Assert.Equal("mega-clock-" + options.ClockContext.ToString("N"), first.Observed.ClockDomain);
            Thread.Sleep(50);
            ClockReading second = box.ReadClock();
            Assert.Equal(first.Observed.ClockDomain, second.Observed.ClockDomain);
            Assert.True(second.Observed.ReceiptTick - first.Observed.ReceiptTick >= TimeSpan.FromMilliseconds(50).Ticks);
        }

        // [Constraint] ReadClock's raw timestamp, through the box on the process's real clock: the reading's raw
        //   timestamp lies within the caller's own timestamp bracket on the same TimeProvider, and its tick is that
        //   same timestamp converted once (not a second read), so a cut stamped on this clock can be decided from it.
        [Fact]
        public void ReadClock_GivesTheRawTimestampOfTheSameReading_ThatItsTickWasConvertedFrom()
        {
            IHostObservation box = ObservesHostMachineSetup.Compose();
            long before = TimeProvider.System.GetTimestamp();
            ClockReading reading = box.ReadClock();
            long after = TimeProvider.System.GetTimestamp();
            Assert.InRange(reading.Timestamp, before, after);
            Assert.Equal(ObservedDuration.ToPersistedUnits(reading.Timestamp, TimeProvider.System.TimestampFrequency), reading.Observed.ReceiptTick);
        }

        // [Constraint] two views over one actual context (two boxes from the same options) name one domain, and the
        //   clock reading, process findings and machine sample of one box all carry it; a box over a separately
        //   acquired context names another.
        [Fact]
        public void Domain_IsOneForOneContext_AcrossViewsAndReadings_AndAnotherForAnotherContext()
        {
            HostMachineOptions options = ObservesHostMachineSetup.Options();
            IHostObservation first = HostMachineBox.Create(options), second = HostMachineBox.Create(options);
            string domain = first.ReadClock().Observed.ClockDomain;
            Assert.Equal(domain, second.ReadClock().Observed.ClockDomain);
            ObserveProcessesResult standings = first.ObserveProcesses(new ObserveProcessesRequest(ImmutableArray.Create(ObservesHostMachineSetup.Own()), ObservesHostMachineSetup.Cut()), CancellationToken.None);
            Assert.Equal(domain, standings.Standings[0].Observed.ClockDomain);
            Assert.Equal(domain, standings.Standings[0].SourceTime.ClockDomain);
            MachineSampleResult sample = second.SampleMachine(new MachineSampleRequest(Path.GetTempPath(), ImmutableArray<ProcessRef>.Empty, null, ObservesHostMachineSetup.Cut()), CancellationToken.None);
            Assert.Equal(domain, sample.Sample.Observed.ClockDomain);
            Assert.NotEqual(domain, ObservesHostMachineSetup.Compose().ReadClock().Observed.ClockDomain);
        }

        // [Constraint] the acquisition path draws a fresh, non-empty namespace on every Acquire; Create refuses an
        //   unacquired (empty) context as a startup failure, and composes with an acquired one.
        [Fact]
        public void ClockContext_IsAcquiredFresh_AndAnUnacquiredContextFailsAtCreate()
        {
            IClockContextSource source = HostMachineBox.CreateClockContextSource();
            Guid first = source.Acquire(), second = source.Acquire();
            Assert.NotEqual(Guid.Empty, first);
            Assert.NotEqual(first, second);
            Assert.Throws<ArgumentException>(() => HostMachineBox.Create(new HostMachineOptions(TimeProvider.System, Guid.Empty)));
            Assert.Equal("mega-clock-" + first.ToString("N"), HostMachineBox.Create(new HostMachineOptions(TimeProvider.System, first)).ReadClock().Observed.ClockDomain);
        }

        // [Constraint] a test clock is bound like the system clock: its context names the domain and two samples over
        //   it give a machine CPU share (one interval of one domain); there is no fake-clock exception.
        [Fact]
        public void SampleMachine_GivesAShare_OverATestClockBoundToItsContext()
        {
            var controlled = new Mega.Tests.TestFacilities.Controls_TestTime.UndeliveredTimerClock();
            Guid context = HostMachineBox.CreateClockContextSource().Acquire();
            IHostObservation box = HostMachineBox.Create(new HostMachineOptions(controlled, context));
            Func<MachineSample, MachineSampleResult> sample = previous => box.SampleMachine(new MachineSampleRequest(Path.GetTempPath(), ImmutableArray<ProcessRef>.Empty, previous, new MonotonicCut(controlled.GetTimestamp(), ObservesHostMachineSetup.Bound)), CancellationToken.None);
            MachineSampleResult first = sample(null);
            Assert.Equal("mega-clock-" + context.ToString("N"), first.Sample.Observed.ClockDomain);
            Thread.Sleep(200);
            MachineSampleResult second = sample(first.Sample);
            Assert.Equal(Disposition.Observed, second.Sample.CpuPercent.Disposition);
            Assert.InRange(second.Sample.CpuPercent.Value, 0.0, 100.0);
        }

        // [Constraint] observations of two different producing clock contexts give no duration by ticks (Unavailable),
        //   while two of one context do (Observed). Order is not tested here: these findings have no known source time,
        //   so ObservedOrder uses only their UTC whatever their domains; the discriminating order case is
        //   ReadExecution_InAnotherProcess_KeepsTheStoredClockCoordinates_AndTheirOriginalDomains in
        //   TestExecution/Maintains_ExecutionRecord/Assertion.Box___ExecutionRead.cs.
        [Fact]
        public void DifferentContexts_GiveNoDuration_WhileOneContextDoes()
        {
            IHostObservation one = ObservesHostMachineSetup.Compose(), other = ObservesHostMachineSetup.Compose();
            ImmutableArray<ProcessRef> own = ImmutableArray.Create(ObservesHostMachineSetup.Own());
            ObservationTime a = one.ObserveProcesses(new ObserveProcessesRequest(own, ObservesHostMachineSetup.Cut()), CancellationToken.None).Standings[0].Observed;
            ObservationTime b = other.ObserveProcesses(new ObserveProcessesRequest(own, ObservesHostMachineSetup.Cut()), CancellationToken.None).Standings[0].Observed;
            ObservationTime again = one.ObserveProcesses(new ObserveProcessesRequest(own, ObservesHostMachineSetup.Cut()), CancellationToken.None).Standings[0].Observed;
            Assert.Equal(Disposition.Unavailable, ObservedDuration.Between(a, b).Disposition);
            Assert.Equal(Disposition.Observed, ObservedDuration.Between(a, again).Disposition);
        }
    }
}
