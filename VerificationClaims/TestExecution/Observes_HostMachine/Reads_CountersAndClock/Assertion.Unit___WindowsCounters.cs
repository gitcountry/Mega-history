//◆ Unit cases for the WindowsCounters mechanism on the real OS: exact-process standing, exit facts, least rights,
//◆  machine counters, the producing clock context, and where each original-cut check falls between native steps.
using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock;
using Xunit;

namespace Mega.Tests.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    public sealed class WindowsCountersUnitTest
    {
        private const uint Synchronize = 0x00100000;
        private const uint QueryLimitedInformation = 0x1000;
        private static readonly TimeSpan Bound = TimeSpan.FromSeconds(30);
        private static readonly Guid Context = new ClockContextSource().Acquire();
        private static readonly string Domain = "mega-clock-" + Context.ToString("N");

        private static ProcessRef Own()
        {
            using (Process self = Process.GetCurrentProcess())
                return new ProcessRef(self.Id, new DateTimeOffset(self.StartTime.ToUniversalTime(), TimeSpan.Zero), new OwnedScope("h1-case", OwnedScopeKind.Execution));
        }

        private static ProcessCounter ReadOne(WindowsCounters counters, TimeProvider time, ProcessRef process)
        {
            return counters.ReadProcesses(ImmutableArray.Create(process), new MonotonicCut(time.GetTimestamp(), Bound), CancellationToken.None)[0];
        }

        private static long Tick() { return ObservedDuration.ToPersistedUnits(TimeProvider.System.GetTimestamp(), TimeProvider.System.TimestampFrequency); }

        [Fact]
        public void ReadProcesses_ObservesTheExactLiveProcess_Alive_WithItsResources()
        {
            var counters = new WindowsCounters(TimeProvider.System, Context);
            long before = Tick();
            ProcessCounter row = ReadOne(counters, TimeProvider.System, Own());
            long after = Tick();
            Assert.Equal(ProcessState.Alive, row.Standing.State);
            Assert.Equal(Disposition.Absent, row.Standing.ExitCode.Disposition);
            Assert.Equal(Disposition.Unavailable, row.Standing.SourceTime.UtcDisposition);
            Assert.False(row.Standing.SourceTime.SourceKnown);
            Assert.Equal(row.Standing.Observed.ReceiptTick, row.Standing.SourceTime.ReceiptTick);
            Assert.InRange(row.Standing.Observed.ReceiptTick, before, after);
            Assert.Equal(Domain, row.Standing.Observed.ClockDomain);
            Assert.Equal(Disposition.Observed, row.Standing.Observed.UtcDisposition);
            Assert.True(row.ProcessorReadable && row.ProcessorTime > TimeSpan.Zero);
            Assert.True(row.MemoryReadable && row.PrivateBytes > 0);
            Assert.True(row.IoReadable && row.IoReadBytes > 0);
        }

        [Fact]
        public void ReadProcesses_AnswersNotPresent_ForAnotherBirthOrAnUnusedPid_AndUnknownForAMalformedPid()
        {
            var counters = new WindowsCounters(TimeProvider.System, Context);
            ProcessRef own = Own();
            const int unused = 0x7FFFFFF8;
            Assert.Throws<ArgumentException>(() => Process.GetProcessById(unused));
            var probes = new[] { new ProcessRef(own.Pid, own.StartTime.AddTicks(1), own.Scope), new ProcessRef(unused, own.StartTime, own.Scope) };
            foreach (ProcessRef probe in probes)
            {
                ProcessCounter row = ReadOne(counters, TimeProvider.System, probe);
                Assert.Equal(ProcessState.NotPresent, row.Standing.State);
                Assert.Equal(Disposition.Unavailable, row.Standing.ExitCode.Disposition);
                Assert.Equal(Disposition.Unavailable, row.Standing.SourceTime.UtcDisposition);
                Assert.False(row.ProcessorReadable || row.MemoryReadable || row.IoReadable);
                Assert.Same(probe, row.Standing.Process);
            }
            foreach (int malformed in new[] { 0, -1 })
            {
                var probe = new ProcessRef(malformed, own.StartTime, own.Scope);
                ProcessCounter row = ReadOne(counters, TimeProvider.System, probe);
                Assert.Equal(ProcessState.Unknown, row.Standing.State);
                Assert.Equal(Disposition.Unavailable, row.Standing.ExitCode.Disposition);
                Assert.False(row.ProcessorReadable || row.MemoryReadable || row.IoReadable);
            }
        }

        //◇ This case still holds a handle, so the exited process object remains to be read; .NET's own exit time is the
        //◇  independent oracle for the OS exit interval.
        [Fact]
        public void ReadProcesses_ObservesAnExactChild_AliveThenExited_WithItsCodeAndExitTime()
        {
            var counters = new WindowsCounters(TimeProvider.System, Context);
            using (var child = new ExactChildProcess(7))
            {
                Assert.NotNull(child.Reference);
                ProcessCounter alive = ReadOne(counters, TimeProvider.System, child.Reference);
                Assert.Equal(ProcessState.Alive, alive.Standing.State);
                Assert.Equal(Disposition.Absent, alive.Standing.ExitCode.Disposition);

                child.Stop();
                Assert.True(child.WaitExited(), "the child did not exit within its watchdog");
                ProcessCounter exited = ReadOne(counters, TimeProvider.System, child.Reference);
                Assert.Equal(ProcessState.Exited, exited.Standing.State);
                Assert.Equal(Disposition.Observed, exited.Standing.ExitCode.Disposition);
                Assert.Equal(7, exited.Standing.ExitCode.Value);
                ObservationTime source = exited.Standing.SourceTime;
                Assert.Equal(Disposition.Observed, source.UtcDisposition);
                Assert.Equal(TimeShape.Interval, source.Shape);
                Assert.InRange(child.ExitTimeUtc, source.UtcBefore, source.UtcAfter);
                Assert.True(source.UtcAfter > source.UtcBefore);
                Assert.False(source.SourceKnown);
                Assert.Equal(exited.Standing.Observed.ReceiptTick, source.ReceiptTick);
                Assert.True(exited.ProcessorReadable);
            }
        }

        //◇ The child's DACL grants this user exactly SYNCHRONIZE | PROCESS_QUERY_LIMITED_INFORMATION, so Alive there
        //◇  proves the mechanism asks for no more.
        [Fact]
        public void ReadProcesses_NeedsExactlyQueryLimitedAndSynchronize_AndAnswersUnknownWithLess()
        {
            var counters = new WindowsCounters(TimeProvider.System, Context);
            using (var child = new ExactChildProcess(0))
            {
                Assert.NotNull(child.Reference);
                try
                {
                    child.GrantOnly(Synchronize | QueryLimitedInformation);
                    ProcessCounter exact = ReadOne(counters, TimeProvider.System, child.Reference);
                    Assert.Equal(ProcessState.Alive, exact.Standing.State);
                    Assert.True(exact.ProcessorReadable && exact.MemoryReadable && exact.IoReadable);

                    foreach (uint less in new[] { Synchronize, QueryLimitedInformation })
                    {
                        child.GrantOnly(less);
                        ProcessCounter refused = ReadOne(counters, TimeProvider.System, child.Reference);
                        Assert.Equal(ProcessState.Unknown, refused.Standing.State);
                        Assert.False(refused.ProcessorReadable || refused.MemoryReadable || refused.IoReadable);
                    }
                }
                finally { child.Restore(); }
            }
        }

        [Fact]
        public void ReadMachine_ReadsProcessorMemoryAndDisk_AndOnlyTheDiskIsUnreadableForAMissingRoot()
        {
            var counters = new WindowsCounters(TimeProvider.System, Context);
            string root = Path.GetTempPath();
            CounterSnapshot present = counters.ReadMachine(root, new MonotonicCut(TimeProvider.System.GetTimestamp(), Bound), CancellationToken.None);
            Assert.True(present.CpuReadable && present.CapacityTime >= present.IdleTime && present.IdleTime >= TimeSpan.Zero);
            Assert.True(present.MemoryReadable && present.MemoryInUse > 0 && present.MemoryAvailable > 0);
            Assert.True(present.DiskReadable && present.FreeDisk > 0);
            Assert.Equal(Domain, present.Clock.ClockDomain);

            string missing = Path.Combine(root, "h1-missing-" + Guid.NewGuid().ToString("N"), "below");
            CounterSnapshot absent = counters.ReadMachine(missing, new MonotonicCut(TimeProvider.System.GetTimestamp(), Bound), CancellationToken.None);
            Assert.False(absent.DiskReadable);
            Assert.True(absent.CpuReadable && absent.MemoryReadable);
        }

        [Fact]
        public void ReadClock_KeepsOneDomainPerContext_AndIndependentContextsNeverShareIt()
        {
            var counters = new WindowsCounters(TimeProvider.System, Context);
            RawClock first = counters.ReadClock();
            RawClock second = counters.ReadClock();
            Assert.Equal(Domain, first.ClockDomain);
            Assert.Equal(first.ClockDomain, second.ClockDomain);
            Assert.True(second.Timestamp >= first.Timestamp);

            Guid other = new ClockContextSource().Acquire();
            Assert.NotEqual(Guid.Empty, other);
            Assert.NotEqual(Context, other);
            Assert.NotEqual(Domain, new WindowsCounters(TimeProvider.System, other).ReadClock().ClockDomain);

            string childA = ClockChildSetup.Run(), childB = ClockChildSetup.Run();
            Assert.StartsWith("mega-clock-", childA);
            Assert.StartsWith("mega-clock-", childB);
            Assert.NotEqual(Domain, childA);
            Assert.NotEqual(Domain, childB);
            Assert.NotEqual(childA, childB);
        }

        [Fact]
        public void ReadClock_BindsATestClockToItsContext_LikeTheSystemClock()
        {
            var controlled = new Mega.Tests.TestFacilities.Controls_TestTime.UndeliveredTimerClock();
            RawClock clock = new WindowsCounters(controlled, Context).ReadClock();
            Assert.Equal(Domain, clock.ClockDomain);
            Assert.Equal(controlled.GetTimestamp(), clock.Timestamp);
            Assert.Equal(controlled.GetUtcNow(), clock.UtcBefore);
        }

        [Fact]
        public void Construction_RefusesAnUnacquiredContext()
        {
            Assert.Throws<ArgumentException>(() => new WindowsCounters(TimeProvider.System, Guid.Empty));
            Assert.Equal(Domain, new WindowsCounters(TimeProvider.System, Context).ReadClock().ClockDomain);
        }

        [Fact]
        public void ReadProcesses_AnswersNotPresent_ForAnExitedProcessNamedWithAnotherStartTime()
        {
            var counters = new WindowsCounters(TimeProvider.System, Context);
            using (var child = new ExactChildProcess(5))
            {
                Assert.NotNull(child.Reference);
                child.Stop();
                Assert.True(child.WaitExited(), "the child did not exit within its watchdog");
                var other = new ProcessRef(child.Reference.Pid, child.Reference.StartTime.AddTicks(1), child.Reference.Scope);
                ProcessCounter mismatched = ReadOne(counters, TimeProvider.System, other);
                Assert.Equal(ProcessState.NotPresent, mismatched.Standing.State);
                Assert.Equal(Disposition.Unavailable, mismatched.Standing.ExitCode.Disposition);
                Assert.False(mismatched.ProcessorReadable || mismatched.MemoryReadable || mismatched.IoReadable);
                Assert.Equal(ProcessState.Exited, ReadOne(counters, TimeProvider.System, child.Reference).Standing.State);
            }
        }

        //◇ Windows records exit time at the system time's update interval: at least one millisecond, at most a few
        //◇  dozen.
        [Fact]
        public void ReadProcesses_GivesTheExitTimeAtTheSystemTimeResolution()
        {
            using (var child = new ExactChildProcess(0))
            {
                Assert.NotNull(child.Reference);
                child.Stop();
                Assert.True(child.WaitExited(), "the child did not exit within its watchdog");
                ObservationTime source = ReadOne(new WindowsCounters(TimeProvider.System, Context), TimeProvider.System, child.Reference).Standing.SourceTime;
                Assert.Equal(Disposition.Observed, source.UtcDisposition);
                Assert.InRange(source.UtcAfter - source.UtcBefore, TimeSpan.FromMilliseconds(1), TimeSpan.FromMilliseconds(50));
            }
        }

        //◇ Oracles: the child commits 256 MiB it never touches, so private bytes as .NET reads them (not the working
        //◇  set) are at least that; it writes 64 MiB and reads 3 MiB, so read below 64 MiB rules out swapped or
        //◇  operation-count values.
        [Fact]
        public void ReadProcesses_ReadsPrivateBytesAndTransferBytes_OfAChildWithAKnownWorkload()
        {
            const long Committed = 256L * 1024 * 1024, Written = 64L * 1024 * 1024, Read = 3L * 1024 * 1024;
            using (var child = new ExactChildProcess(0, true))
            {
                Assert.NotNull(child.Reference);
                ProcessCounter row = ReadOne(new WindowsCounters(TimeProvider.System, Context), TimeProvider.System, child.Reference);
                long oracle = child.PrivateBytesOracle;
                Assert.True(row.MemoryReadable && row.IoReadable);
                Assert.True(row.PrivateBytes >= Committed, "private bytes " + row.PrivateBytes);
                Assert.InRange(row.PrivateBytes, oracle - 32L * 1024 * 1024, oracle + 32L * 1024 * 1024);
                Assert.True(row.IoWriteBytes >= Written, "written " + row.IoWriteBytes);
                Assert.True(row.IoReadBytes >= Read && row.IoReadBytes < Written, "read " + row.IoReadBytes);
            }
        }

        //◇ Oracle: .NET's total processor time read just before and just after brackets the reading.
        [Fact]
        public void ReadProcesses_ReadsKernelPlusUserProcessorTime()
        {
            using (Process self = Process.GetCurrentProcess())
            {
                TimeSpan before = self.TotalProcessorTime;
                ProcessCounter row = ReadOne(new WindowsCounters(TimeProvider.System, Context), TimeProvider.System, Own());
                self.Refresh();
                TimeSpan after = self.TotalProcessorTime;
                Assert.True(row.ProcessorReadable);
                Assert.InRange(row.ProcessorTime, before, after);
            }
        }

        //◇ Oracles: on this one-group host, processor capacity grows by about the wall time times the logical processor
        //◇  count (kernel time includes idle, so idle is not added again); available memory lies within the OS counter
        //◇  Memory, Available Bytes (an English counter name) read just before and just after, widened by 512 MiB, and
        //◇  in-use memory lies outside that bracket whenever the two differ by more than it; free disk is the caller's
        //◇  free bytes as DriveInfo reads them.
        [Fact]
        public void ReadMachine_ReadsCapacityAvailableMemoryAndFreeBytes_AsIndependentSourcesDo()
        {
            var counters = new WindowsCounters(TimeProvider.System, Context);
            string root = Path.GetTempPath();
            using (var available = new PerformanceCounter("Memory", "Available Bytes", true))
            {
                Stopwatch wall = Stopwatch.StartNew();
                CounterSnapshot first = counters.ReadMachine(root, new MonotonicCut(TimeProvider.System.GetTimestamp(), Bound), CancellationToken.None);
                Thread.Sleep(1000);
                double counterBefore = available.NextValue();
                CounterSnapshot second = counters.ReadMachine(root, new MonotonicCut(TimeProvider.System.GetTimestamp(), Bound), CancellationToken.None);
                double counterAfter = available.NextValue();
                double expected = wall.Elapsed.Ticks * (double)Environment.ProcessorCount;
                double ratio = (second.CapacityTime - first.CapacityTime).Ticks / expected;
                Assert.InRange(ratio, 0.8, 1.25);

                const double Tolerance = 512.0 * 1024 * 1024;
                double low = Math.Min(counterBefore, counterAfter) - Tolerance, high = Math.Max(counterBefore, counterAfter) + Tolerance;
                string memory = "available " + second.MemoryAvailable + " in use " + second.MemoryInUse + " counter " + counterBefore + ".." + counterAfter;
                Assert.True(second.MemoryAvailable >= low && second.MemoryAvailable <= high, memory);
                if (Math.Abs(second.MemoryInUse - second.MemoryAvailable) > high - low) Assert.True(second.MemoryInUse < low || second.MemoryInUse > high, memory);

                long drive = new DriveInfo(Path.GetPathRoot(root)).AvailableFreeSpace;
                Assert.InRange(second.FreeDisk, drive - 256L * 1024 * 1024, drive + 256L * 1024 * 1024);
            }
        }

        //◇ Oracle: hundreds of reads, some ending right after the open, leave the test process's handle count where it
        //◇  was.
        [Fact]
        public void ReadProcesses_ClosesEveryHandleItOpens_AlsoWhenTheCutEndsAfterTheOpen()
        {
            ProcessRef own = Own();
            var counters = new WindowsCounters(TimeProvider.System, Context);
            ReadOne(counters, TimeProvider.System, own);
            using (Process self = Process.GetCurrentProcess())
            {
                int before = self.HandleCount;
                for (int i = 0; i < 300; i++) ReadOne(counters, TimeProvider.System, own);
                for (int i = 0; i < 300; i++)
                {
                    var clock = new LapsingClock(1);
                    Assert.Equal(ProcessState.Unknown, new WindowsCounters(clock, Context).ReadProcesses(ImmutableArray.Create(own), new MonotonicCut(clock.Entry, Bound), CancellationToken.None)[0].Standing.State);
                }
                self.Refresh();
                Assert.InRange(self.HandleCount - before, -50, 50);
            }
        }

        //◇ Literal rows by k: 0 open, 1 wait, 2 times, 3 memory, 4 I/O, 5 the finding's timestamp, 6 none. Each row's
        //◇  exact number of clock readings pins where each original-cut check sits.
        [Fact]
        public void ReadProcesses_StopsBeforeTheNextNativeStep_AtEachPinnedReading_ForALiveProcess()
        {
            ProcessRef own = Own();
            var rows = new[]
            {
                new { State = ProcessState.Unknown, Processor = false, Memory = false, Io = false, Readings = 2L },
                new { State = ProcessState.Unknown, Processor = false, Memory = false, Io = false, Readings = 3L },
                new { State = ProcessState.Unknown, Processor = false, Memory = false, Io = false, Readings = 4L },
                new { State = ProcessState.Alive, Processor = true, Memory = false, Io = false, Readings = 6L },
                new { State = ProcessState.Alive, Processor = true, Memory = true, Io = false, Readings = 6L },
                new { State = ProcessState.Alive, Processor = true, Memory = true, Io = true, Readings = 6L },
                new { State = ProcessState.Alive, Processor = true, Memory = true, Io = true, Readings = 6L },
            };
            for (int k = 0; k < rows.Length; k++)
            {
                var clock = new LapsingClock(k);
                ProcessCounter row = new WindowsCounters(clock, Context).ReadProcesses(ImmutableArray.Create(own), new MonotonicCut(clock.Entry, Bound), CancellationToken.None)[0];
                string at = "k=" + k;
                Assert.True(rows[k].State == row.Standing.State, at + " state " + row.Standing.State);
                Assert.True(rows[k].Processor == row.ProcessorReadable && rows[k].Memory == row.MemoryReadable && rows[k].Io == row.IoReadable, at + " readable " + row.ProcessorReadable + "/" + row.MemoryReadable + "/" + row.IoReadable);
                Assert.Equal(Domain, row.Standing.Observed.ClockDomain);
                Assert.True(rows[k].Readings == clock.Readings, at + " read the clock " + clock.Readings + " times");
            }
        }

        //◇ Literal rows by k: 0 open, 1 wait, 2 times, 3 exit code, 4 memory, 5 I/O, 6 the finding's timestamp, 7 the
        //◇  exit-time resolution, 8 none; k = 3 shows an established exit stays Exited with its code Unavailable.
        [Fact]
        public void ReadProcesses_StopsBeforeTheNextNativeStep_AtEachPinnedReading_ForAnExitedProcess()
        {
            using (var child = new ExactChildProcess(5))
            {
                Assert.NotNull(child.Reference);
                child.Stop();
                Assert.True(child.WaitExited(), "the child did not exit within its watchdog");
                var rows = new[]
                {
                    new { State = ProcessState.Unknown, Code = Disposition.Unavailable, Memory = false, Io = false, Utc = Disposition.Unavailable, Readings = 2L },
                    new { State = ProcessState.Unknown, Code = Disposition.Unavailable, Memory = false, Io = false, Utc = Disposition.Unavailable, Readings = 3L },
                    new { State = ProcessState.Unknown, Code = Disposition.Unavailable, Memory = false, Io = false, Utc = Disposition.Unavailable, Readings = 4L },
                    new { State = ProcessState.Exited, Code = Disposition.Unavailable, Memory = false, Io = false, Utc = Disposition.Unavailable, Readings = 8L },
                    new { State = ProcessState.Exited, Code = Disposition.Observed, Memory = false, Io = false, Utc = Disposition.Unavailable, Readings = 8L },
                    new { State = ProcessState.Exited, Code = Disposition.Observed, Memory = true, Io = false, Utc = Disposition.Unavailable, Readings = 8L },
                    new { State = ProcessState.Exited, Code = Disposition.Observed, Memory = true, Io = true, Utc = Disposition.Unavailable, Readings = 8L },
                    new { State = ProcessState.Exited, Code = Disposition.Observed, Memory = true, Io = true, Utc = Disposition.Unavailable, Readings = 8L },
                    new { State = ProcessState.Exited, Code = Disposition.Observed, Memory = true, Io = true, Utc = Disposition.Observed, Readings = 8L },
                };
                for (int k = 0; k < rows.Length; k++)
                {
                    var clock = new LapsingClock(k);
                    ProcessCounter row = new WindowsCounters(clock, Context).ReadProcesses(ImmutableArray.Create(child.Reference), new MonotonicCut(clock.Entry, Bound), CancellationToken.None)[0];
                    string at = "k=" + k;
                    Assert.True(rows[k].State == row.Standing.State, at + " state " + row.Standing.State);
                    Assert.True(rows[k].Code == row.Standing.ExitCode.Disposition, at + " code " + row.Standing.ExitCode.Disposition);
                    if (rows[k].Code == Disposition.Observed) Assert.Equal(5, row.Standing.ExitCode.Value);
                    Assert.True(rows[k].Memory == row.MemoryReadable && rows[k].Io == row.IoReadable, at + " readable " + row.MemoryReadable + "/" + row.IoReadable);
                    Assert.True(rows[k].Utc == row.Standing.SourceTime.UtcDisposition, at + " exit utc " + row.Standing.SourceTime.UtcDisposition);
                    Assert.True(rows[k].Readings == clock.Readings, at + " read the clock " + clock.Readings + " times");
                }
            }
        }

        //◇ Literal rows by k: 0 processor group count, 1 processor times, 2 memory, 3 free disk, 4 none. This host has
        //◇  one active processor group, so processor times are read at k >= 2.
        [Fact]
        public void ReadMachine_StopsBeforeTheNextNativeStep_AtEachPinnedReading()
        {
            string root = Path.GetTempPath();
            var rows = new[]
            {
                new { Cpu = false, Memory = false, Disk = false },
                new { Cpu = false, Memory = false, Disk = false },
                new { Cpu = true, Memory = false, Disk = false },
                new { Cpu = true, Memory = true, Disk = false },
                new { Cpu = true, Memory = true, Disk = true },
            };
            for (int k = 0; k < rows.Length; k++)
            {
                var clock = new LapsingClock(k);
                CounterSnapshot snapshot = new WindowsCounters(clock, Context).ReadMachine(root, new MonotonicCut(clock.Entry, Bound), CancellationToken.None);
                string at = "k=" + k;
                Assert.True(rows[k].Cpu == snapshot.CpuReadable && rows[k].Memory == snapshot.MemoryReadable && rows[k].Disk == snapshot.DiskReadable, at + " readable " + snapshot.CpuReadable + "/" + snapshot.MemoryReadable + "/" + snapshot.DiskReadable);
                Assert.Equal(Domain, snapshot.Clock.ClockDomain);
                Assert.True(clock.Readings == 5, at + " read the clock " + clock.Readings + " times");
            }
        }

        [Fact]
        public void CoversTheWholeMachine_OnlyWithExactlyOneActiveProcessorGroup()
        {
            Assert.False(WindowsCounters.CoversTheWholeMachine(0));
            Assert.True(WindowsCounters.CoversTheWholeMachine(1));
            Assert.False(WindowsCounters.CoversTheWholeMachine(2));
            Assert.False(WindowsCounters.CoversTheWholeMachine(4));
            Assert.False(WindowsCounters.CoversTheWholeMachine(ushort.MaxValue));
        }
    }
}
