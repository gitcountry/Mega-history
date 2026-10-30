// ◆ Unit case on the real OS for this unit's reading of an owned child's established exit once every handle the case
//   and its launcher held is released: what a later observer of the same exact identity can still establish.
using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    // [Constraint] an exit this unit established while a handle was held stops being establishable once no handle
    //   remains: what follows is NotPresent, which states only that nothing holds that identity, and is not the exit,
    //   not its code or occurrence, not a settled successor and no evidence the process was alive.
    public sealed class UnpinnedProcessObservationUnitTest
    {
        private static readonly TimeSpan Bound = TimeSpan.FromSeconds(30);
        private readonly ITestOutputHelper _output;
        private readonly Guid _context;
        private readonly string _domain;

        public UnpinnedProcessObservationUnitTest(ITestOutputHelper output)
        {
            _output = output;
            _context = UnitFactory.CreateClockContextSource().Acquire();
            _domain = "mega-clock-" + _context.ToString("N");
        }

        // [Constraint] one owned child, one identity, four recorded phases read through this unit's own composition:
        //   Alive while the case pins it; Exited with the code the child actually exited with and its exit interval,
        //   with the pin still held (the control); then Dispose releases every handle the case and its launcher held,
        //   the case's process handle, the launcher's retained root handle and the owned Job handle, and joins the
        //   launcher with the Job's cleanup confirmed; the same identity is then NotPresent with no exit code and no
        //   occurrence, so the established exit is gone and nonpresence takes its place. Exited in that last reading
        //   would mean a handle still kept the process object, so the unpinned condition was not established and this
        //   case fails; Alive would mean the identifier now names another running process. No handle is kept anywhere
        //   to preserve the second reading's answer.
        [Fact]
        public void ObserveProcesses_LosesTheEstablishedExit_WhenEveryHandleToTheOwnedChildIsReleased()
        {
            const int Code = 11;
            var child = new ExactChildProcess(Code);
            bool released = false;
            try
            {
                Assert.NotNull(child.Reference);
                ProcessRef exact = child.Reference;
                _output.WriteLine("owned child: pid " + exact.Pid + " born " + exact.StartTime.ToString("o") + "; observer domain " + _domain);

                ProcessStanding running = ReadAgain(exact);
                _output.WriteLine("1 pinned and running at " + Now() + ": " + Describe(running));
                Assert.Equal(ProcessState.Alive, running.State);
                Assert.Equal(Disposition.Absent, running.ExitCode.Disposition);
                Assert.Equal(Disposition.Unavailable, running.SourceTime.UtcDisposition);

                child.Stop();
                Assert.True(child.WaitExited(), "the owned child did not exit within its watchdog");
                ProcessStanding exited = ReadAgain(exact);
                _output.WriteLine("2 pinned and exited at " + Now() + ": " + Describe(exited));
                Assert.Equal(ProcessState.Exited, exited.State);
                Assert.Equal(Disposition.Observed, exited.ExitCode.Disposition);
                Assert.Equal(Code, exited.ExitCode.Value);
                Assert.Equal(Disposition.Observed, exited.SourceTime.UtcDisposition);

                child.Dispose();
                released = true;
                _output.WriteLine("3 released at " + Now() + ": the case's process handle, the launcher's retained root handle and the owned Job handle are closed, the launcher joined and the Job's cleanup confirmed");

                ProcessStanding unpinned = ReadAgain(exact);
                _output.WriteLine("4 unpinned at " + Now() + ": " + Describe(unpinned) + "; the identifier is " + Listing(exact.Pid));
                Assert.True(unpinned.State == ProcessState.NotPresent,
                    "the same identity answered " + unpinned.State + " after the release: " + Describe(unpinned) +
                    ". Exited means a handle still keeps that process object, so the unpinned condition was not established;" +
                    " Alive means the identifier now names another running process; Unknown means the open was refused" +
                    " for some other reason than no process having that pid.");
                Assert.Equal(Disposition.Unavailable, unpinned.ExitCode.Disposition);
                Assert.NotEqual(Code, unpinned.ExitCode.Value);
                Assert.Equal(Disposition.Unavailable, unpinned.SourceTime.UtcDisposition);
                Assert.False(unpinned.SourceTime.SourceKnown);
                Assert.Same(exact, unpinned.Process);
                Assert.True(running.Observed.ReceiptTick < exited.Observed.ReceiptTick && exited.Observed.ReceiptTick < unpinned.Observed.ReceiptTick,
                    "the readings are not in phase order: " + running.Observed.ReceiptTick + ", " + exited.Observed.ReceiptTick + ", " + unpinned.Observed.ReceiptTick);
            }
            finally { if (!released) child.Dispose(); }
        }

        // [Constraint] a later observer as this unit's own composition builds one, holding nothing from the reading
        //   before it; its findings share this case's clock domain, so their receipt ticks are comparable.
        private ProcessStanding ReadAgain(ProcessRef exact)
        {
            IHostObservation observer = UnitFactory.Create(TimeProvider.System, _context);
            var request = new ObserveProcessesRequest(ImmutableArray.Create(exact), new MonotonicCut(TimeProvider.System.GetTimestamp(), Bound));
            ObserveProcessesResult reading = observer.ObserveProcesses(request, CancellationToken.None);
            Assert.Equal(ReadingStatus.Found, reading.Status);
            Assert.Equal(1, reading.Standings.Length);
            Assert.Equal(_domain, reading.Standings[0].Observed.ClockDomain);
            return reading.Standings[0];
        }

        private static string Now() { return TimeProvider.System.GetUtcNow().ToString("o"); }

        private static string Describe(ProcessStanding standing)
        {
            string occurrence = standing.SourceTime.UtcDisposition == Disposition.Observed
                ? standing.SourceTime.Shape + " [" + standing.SourceTime.UtcBefore.ToString("o") + ".." + standing.SourceTime.UtcAfter.ToString("o") + "]"
                : "none";
            return "state " + standing.State + "; exit code " + standing.ExitCode.Disposition + "(" + standing.ExitCode.Value + ")"
                + "; occurrence " + standing.SourceTime.UtcDisposition + " " + occurrence
                + "; finding " + standing.Observed.UtcBefore.ToString("o") + " tick " + standing.Observed.ReceiptTick;
        }

        // [Constraint] a recorded diagnostic of this case's own child identifier, never an oracle: an identifier an
        //   enumeration does not list is not a death, and a listed one does not establish that an exited object is
        //   still held. It names no other process.
        private static string Listing(int pid)
        {
            try
            {
                using (Process listed = Process.GetProcessById(pid))
                    return "listed, born " + listed.StartTime.ToUniversalTime().ToString("o");
            }
            catch (ArgumentException) { return "not listed"; }
            catch (InvalidOperationException problem) { return "listed, birth unreadable: " + problem.Message; }
            catch (System.ComponentModel.Win32Exception problem) { return "listed, birth unreadable: " + problem.Message; }
        }
    }
}
