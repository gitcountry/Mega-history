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
        //   start time (as after PID reuse) is Unknown in the same answer, never Exited.
        [Fact]
        public void ObserveProcesses_ReportsTheExactProcessAlive_AndAnotherStartTimeUnknown()
        {
            ProcessRef own = ObservesHostMachineSetup.Own();
            var reused = new ProcessRef(own.Pid, own.StartTime.AddSeconds(-1), own.Scope);
            ObserveProcessesResult result = ObservesHostMachineSetup.Compose().ObserveProcesses(new ObserveProcessesRequest(ImmutableArray.Create(own, reused), ObservesHostMachineSetup.Cut()), CancellationToken.None);
            Assert.Equal(ReadingStatus.Found, result.Status);
            Assert.Equal(ProcessState.Alive, result.Standings[0].State);
            Assert.Equal(Disposition.Absent, result.Standings[0].ExitCode.Disposition);
            Assert.Equal(ProcessState.Unknown, result.Standings[1].State);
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
        //   clock, and one boot domain across reads whose tick difference covers the time that passed between them.
        [Fact]
        public void ReadClock_GivesUtcTheTickAndOneBootDomain_AcrossReads()
        {
            IHostObservation box = ObservesHostMachineSetup.Compose();
            DateTimeOffset utcBefore = TimeProvider.System.GetUtcNow();
            ClockReading first = box.ReadClock();
            DateTimeOffset utcAfter = TimeProvider.System.GetUtcNow();
            Assert.Equal(Disposition.Observed, first.UtcDisposition);
            Assert.InRange(first.Utc, utcBefore, utcAfter);
            Assert.StartsWith("windows-qpc-boot-", first.BootDomain);
            Thread.Sleep(50);
            ClockReading second = box.ReadClock();
            Assert.Equal(first.BootDomain, second.BootDomain);
            Assert.True(second.MonotonicTick - first.MonotonicTick >= TimeSpan.FromMilliseconds(50).Ticks);
        }
    }
}
