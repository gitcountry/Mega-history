// ◆ Unit cases for the WindowsCounters adapter on the real OS: exact-process standing, exit facts, least rights,
//   machine counters, the boot domain, and where each original-cut check falls between native steps.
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

        // [Constraint] the test process itself, by its exact PID and start time: Alive, exit code Absent, exit source
        //   Unavailable, its processor time, private bytes and I/O counters readable, and the finding taken during the
        //   call in this boot's domain.
        [Fact]
        public void ReadProcesses_ObservesTheExactLiveProcess_Alive_WithItsResources()
        {
            var counters = new WindowsCounters(TimeProvider.System);
            long before = Tick();
            ProcessCounter row = ReadOne(counters, TimeProvider.System, Own());
            long after = Tick();
            Assert.Equal(ProcessState.Alive, row.Standing.State);
            Assert.Equal(Disposition.Absent, row.Standing.ExitCode.Disposition);
            Assert.Equal(Disposition.Unavailable, row.Standing.SourceTime.UtcDisposition);
            Assert.False(row.Standing.SourceTime.SourceKnown);
            Assert.Equal(row.Standing.Observed.ReceiptTick, row.Standing.SourceTime.ReceiptTick);
            Assert.InRange(row.Standing.Observed.ReceiptTick, before, after);
            Assert.StartsWith("windows-qpc-boot-", row.Standing.Observed.ClockDomain);
            Assert.Equal(Disposition.Observed, row.Standing.Observed.UtcDisposition);
            Assert.True(row.ProcessorReadable && row.ProcessorTime > TimeSpan.Zero);
            Assert.True(row.MemoryReadable && row.PrivateBytes > 0);
            Assert.True(row.IoReadable && row.IoReadBytes > 0);
        }

        // [Constraint] a live process named with another start time (as after PID reuse) and a PID no process has are
        //   Unknown with nothing readable: never Exited, never Alive. The exact identity in the case above is Alive.
        [Fact]
        public void ReadProcesses_AnswersUnknown_ForAMismatchedStartTime_AndForAnUnusedPid()
        {
            var counters = new WindowsCounters(TimeProvider.System);
            ProcessRef own = Own();
            const int unused = 0x7FFFFFF8;
            Assert.Throws<ArgumentException>(() => Process.GetProcessById(unused));
            var probes = new[] { new ProcessRef(own.Pid, own.StartTime.AddTicks(1), own.Scope), new ProcessRef(unused, own.StartTime, own.Scope) };
            foreach (ProcessRef probe in probes)
            {
                ProcessCounter row = ReadOne(counters, TimeProvider.System, probe);
                Assert.Equal(ProcessState.Unknown, row.Standing.State);
                Assert.Equal(Disposition.Unavailable, row.Standing.ExitCode.Disposition);
                Assert.Equal(Disposition.Unavailable, row.Standing.SourceTime.UtcDisposition);
                Assert.False(row.ProcessorReadable || row.MemoryReadable || row.IoReadable);
                Assert.Same(probe, row.Standing.Process);
            }
        }

        // [Constraint] a real child, by the identity it reported itself: Alive while it waits. After it exits, this
        //   case still holds a handle, so the exited process object remains: Exited with its exit code, and the OS exit
        //   time as the UTC interval [exit, exit + resolution] containing .NET's independent exit time, with no source
        //   tick; its processor time is still readable.
        [Fact]
        public void ReadProcesses_ObservesAnExactChild_AliveThenExited_WithItsCodeAndExitTime()
        {
            var counters = new WindowsCounters(TimeProvider.System);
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

        // [Constraint] least rights: a child whose DACL grants this user exactly SYNCHRONIZE |
        //   PROCESS_QUERY_LIMITED_INFORMATION is Alive with its resources readable, so the adapter asks for no more;
        //   granted only one of the two, the same exact process is Unknown, never Exited.
        [Fact]
        public void ReadProcesses_NeedsExactlyQueryLimitedAndSynchronize_AndAnswersUnknownWithLess()
        {
            var counters = new WindowsCounters(TimeProvider.System);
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

        // [Constraint] machine counters: processor capacity at least idle, physical memory in use and available, free
        //   bytes on an existing root's volume, and a finding in this boot's domain; a root that does not exist makes
        //   only the disk value unreadable.
        [Fact]
        public void ReadMachine_ReadsProcessorMemoryAndDisk_AndOnlyTheDiskIsUnreadableForAMissingRoot()
        {
            var counters = new WindowsCounters(TimeProvider.System);
            string root = Path.GetTempPath();
            CounterSnapshot present = counters.ReadMachine(root, new MonotonicCut(TimeProvider.System.GetTimestamp(), Bound), CancellationToken.None);
            Assert.True(present.CpuReadable && present.CapacityTime >= present.IdleTime && present.IdleTime >= TimeSpan.Zero);
            Assert.True(present.MemoryReadable && present.MemoryInUse > 0 && present.MemoryAvailable > 0);
            Assert.True(present.DiskReadable && present.FreeDisk > 0);
            Assert.StartsWith("windows-qpc-boot-", present.Clock.BootDomain);

            string missing = Path.Combine(root, "h1-missing-" + Guid.NewGuid().ToString("N"), "below");
            CounterSnapshot absent = counters.ReadMachine(missing, new MonotonicCut(TimeProvider.System.GetTimestamp(), Bound), CancellationToken.None);
            Assert.False(absent.DiskReadable);
            Assert.True(absent.CpuReadable && absent.MemoryReadable);
        }

        // [Constraint] with the system performance counter as the clock, the boot domain is the same in this process
        //   and in two independent processes of this boot running the subject, stable between reads, and its boot start
        //   is within one second of the boot time Windows Management reports to another process (a source cross-check).
        [Fact]
        public void ReadClock_NamesOneBootDomain_InIndependentProcessesOfThisBoot()
        {
            var counters = new WindowsCounters(TimeProvider.System);
            RawClock first = counters.ReadClock();
            RawClock second = counters.ReadClock();
            Assert.StartsWith("windows-qpc-boot-", first.BootDomain);
            Assert.Equal(first.BootDomain, second.BootDomain);
            Assert.Equal(first.BootDomain, ClockChildSetup.Run());
            Assert.Equal(first.BootDomain, ClockChildSetup.Run());
            DateTimeOffset? reported = BootTimeOracle.Read();
            Assert.True(reported.HasValue, "Windows Management did not report a boot time");
            var named = new DateTimeOffset(DateTime.FromFileTimeUtc(long.Parse(first.BootDomain.Substring("windows-qpc-boot-".Length), System.Globalization.CultureInfo.InvariantCulture)), TimeSpan.Zero);
            Assert.InRange((named - reported.Value).Duration(), TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }

        // [Constraint] a clock whose timestamps are not the system performance counter gets an empty (unresolved)
        //   domain with its UTC and tick still given; the twin above, the system clock, is named.
        [Fact]
        public void ReadClock_LeavesTheDomainEmpty_ForAClockThatIsNotThePerformanceCounter()
        {
            var controlled = new Mega.Tests.TestFacilities.Controls_TestTime.UndeliveredTimerClock();
            RawClock clock = new WindowsCounters(controlled).ReadClock();
            Assert.Equal("", clock.BootDomain);
            Assert.Equal(controlled.GetTimestamp(), clock.Timestamp);
            Assert.Equal(controlled.GetUtcNow(), clock.UtcBefore);
        }

        // [Constraint] every native step of a live process's reading is preceded by an original-cut check: a lapse at
        //   reading k+1 stops before that step (k = 0 open, 1 wait, 2 times, 3 memory, 4 I/O; 5 none). Literal rows:
        //   state, which values were read, and the exact number of clock readings (the finding reads once more).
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
            };
            for (int k = 0; k < rows.Length; k++)
            {
                var clock = new LapsingClock(k);
                ProcessCounter row = new WindowsCounters(clock).ReadProcesses(ImmutableArray.Create(own), new MonotonicCut(clock.Entry, Bound), CancellationToken.None)[0];
                string at = "k=" + k;
                Assert.True(rows[k].State == row.Standing.State, at + " state " + row.Standing.State);
                Assert.True(rows[k].Processor == row.ProcessorReadable && rows[k].Memory == row.MemoryReadable && rows[k].Io == row.IoReadable, at + " readable " + row.ProcessorReadable + "/" + row.MemoryReadable + "/" + row.IoReadable);
                Assert.True(rows[k].Readings == clock.Readings, at + " read the clock " + clock.Readings + " times");
            }
        }

        // [Constraint] the same for an exited child (k = 0 open, 1 wait, 2 times, 3 exit code, 4 memory, 5 I/O, 6
        //   none): once the exit is established it stays Exited even when the cut lapses before its code is read
        //   (k = 3: code Unavailable), and the code is Observed only when read.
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
                    new { State = ProcessState.Unknown, Code = Disposition.Unavailable, Memory = false, Io = false, Readings = 2L },
                    new { State = ProcessState.Unknown, Code = Disposition.Unavailable, Memory = false, Io = false, Readings = 3L },
                    new { State = ProcessState.Unknown, Code = Disposition.Unavailable, Memory = false, Io = false, Readings = 4L },
                    new { State = ProcessState.Exited, Code = Disposition.Unavailable, Memory = false, Io = false, Readings = 7L },
                    new { State = ProcessState.Exited, Code = Disposition.Observed, Memory = false, Io = false, Readings = 7L },
                    new { State = ProcessState.Exited, Code = Disposition.Observed, Memory = true, Io = false, Readings = 7L },
                    new { State = ProcessState.Exited, Code = Disposition.Observed, Memory = true, Io = true, Readings = 7L },
                };
                for (int k = 0; k < rows.Length; k++)
                {
                    var clock = new LapsingClock(k);
                    ProcessCounter row = new WindowsCounters(clock).ReadProcesses(ImmutableArray.Create(child.Reference), new MonotonicCut(clock.Entry, Bound), CancellationToken.None)[0];
                    string at = "k=" + k;
                    Assert.True(rows[k].State == row.Standing.State, at + " state " + row.Standing.State);
                    Assert.True(rows[k].Code == row.Standing.ExitCode.Disposition, at + " code " + row.Standing.ExitCode.Disposition);
                    if (rows[k].Code == Disposition.Observed) Assert.Equal(5, row.Standing.ExitCode.Value);
                    Assert.True(rows[k].Memory == row.MemoryReadable && rows[k].Io == row.IoReadable, at + " readable " + row.MemoryReadable + "/" + row.IoReadable);
                    Assert.True(rows[k].Readings == clock.Readings, at + " read the clock " + clock.Readings + " times");
                }
            }
        }

        // [Constraint] the machine reading checks the original cut before each native step (k = 0 processor times,
        //   1 memory, 2 free disk; 3 none) and then reads its finding clock once.
        [Fact]
        public void ReadMachine_StopsBeforeTheNextNativeStep_AtEachPinnedReading()
        {
            string root = Path.GetTempPath();
            var rows = new[]
            {
                new { Cpu = false, Memory = false, Disk = false },
                new { Cpu = true, Memory = false, Disk = false },
                new { Cpu = true, Memory = true, Disk = false },
                new { Cpu = true, Memory = true, Disk = true },
            };
            for (int k = 0; k < rows.Length; k++)
            {
                var clock = new LapsingClock(k);
                CounterSnapshot snapshot = new WindowsCounters(clock).ReadMachine(root, new MonotonicCut(clock.Entry, Bound), CancellationToken.None);
                string at = "k=" + k;
                Assert.True(rows[k].Cpu == snapshot.CpuReadable && rows[k].Memory == snapshot.MemoryReadable && rows[k].Disk == snapshot.DiskReadable, at + " readable " + snapshot.CpuReadable + "/" + snapshot.MemoryReadable + "/" + snapshot.DiskReadable);
                Assert.True(clock.Readings == 4, at + " read the clock " + clock.Readings + " times");
            }
        }
    }
}
