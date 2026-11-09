//◆ Scope: Checks NotPresent and Unknown against three measured Windows identity answers.
//◆ Best-known arts: characterization tests; independent native probe.
//◇ Minimal sufficiency: records the existing meaning; adds no stronger process-death promise.
using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.ExceptionServices;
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
    public sealed class ExactProcessPresenceUnitTest
    {
        private const uint Synchronize = 0x00100000;
        private const int ErrorAccessDenied = 5;
        private const int ErrorInvalidParameter = 87;
        private static readonly TimeSpan Bound = TimeSpan.FromSeconds(30);
        private readonly ITestOutputHelper _output;
        private readonly Guid _context;

        public ExactProcessPresenceUnitTest(ITestOutputHelper output)
        {
            _output = output;
            _context = UnitFactory.CreateClockContextSource().Acquire();
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Calibrate the probe while the child is pinned.
        //◇   Because:    A later refused open must be a changed OS answer from a probe that could open this child.
        [Fact]
        public void OpenOfTheReleasedIdentity_IsRefusedWithError87_AndIsReadNotPresent()
        {
            const int Code = 11;
            WithOwnedChild(Code, child =>
            {
                ProcessRef exact = child.Reference;
                long expected = exact.StartTime.UtcDateTime.ToFileTimeUtc();
                _output.WriteLine("owned child: pid " + Text(exact.Pid) + " creation filetime " + Text(expected));

                child.Stop();
                Assert.True(child.WaitExited(), "the owned child did not exit within its watchdog");
                ProcessStanding pinned = ReadOnce(exact);
                _output.WriteLine("pinned and exited: " + Describe(pinned));
                Assert.Equal(ProcessState.Exited, pinned.State);
                Assert.Equal(Disposition.Observed, pinned.ExitCode.Disposition);
                Assert.Equal(Code, pinned.ExitCode.Value);

                RawPresence held = ExactProcessPresenceProbe.Observe(exact.Pid);
                _output.WriteLine("probe while pinned: " + held.Describe());
                Assert.True(held.Opened && held.TimesRead, "the probe could not read the pinned identity: " + held.Describe());
                Assert.Equal(expected, held.CreationFileTime);

                child.Dispose();
                RawPresence afterRelease = ExactProcessPresenceProbe.Observe(exact.Pid);
                _output.WriteLine("probe after releasing every handle: " + afterRelease.Describe());
                Assert.True(!afterRelease.Opened, "the identifier still opened after the release (" + afterRelease.Describe()
                    + "): either a handle keeps that process object or the identifier was reassigned, so the error-"
                    + Text(ErrorInvalidParameter) + " premise is unestablished.");
                Assert.Equal(ErrorInvalidParameter, afterRelease.OpenError);

                ProcessStanding released = ReadOnce(exact);
                _output.WriteLine("current reading after the release: " + Describe(released));
                Assert.Equal(ProcessState.NotPresent, released.State);
                Assert.Equal(Disposition.Unavailable, released.ExitCode.Disposition);
                Assert.NotEqual(Code, released.ExitCode.Value);
                Assert.Equal(Disposition.Unavailable, released.SourceTime.UtcDisposition);
                Assert.False(released.SourceTime.SourceKnown);

                var lapsing = new LapsingClock(1);
                ProcessCounter lapsed = new WindowsCounters(lapsing, _context).ReadProcesses(ImmutableArray.Create(exact), new MonotonicCut(lapsing.Entry, Bound), CancellationToken.None)[0];
                _output.WriteLine("raw row with the cut lapsing right after the open: " + Describe(lapsed.Standing));
                Assert.Equal(ProcessState.NotPresent, lapsed.Standing.State);
                Assert.Equal(Disposition.Unavailable, lapsed.Standing.ExitCode.Disposition);
                var expired = new LapsingClock(1);
                ObserveProcessesResult whole = UnitFactory.Create(expired, _context).ObserveProcesses(
                    new ObserveProcessesRequest(ImmutableArray.Create(exact), new MonotonicCut(expired.Entry, Bound)), CancellationToken.None);
                Assert.Equal(ReadingStatus.Expired, whole.Status);
                Assert.Empty(whole.Standings);
                return true;
            });
        }

        //◆ Duty:
        //◆   Actor:      Case.
        //◆   Do:         Restore query access through its held handle before stopping the child so the Job can observe
        //◆               the exit.
        [Fact]
        public void OpenOfALiveIdentityWithTheQueryRightDenied_IsRefusedWithError5_AndStaysUnknown()
        {
            WithOwnedChild(0, child =>
            {
                ProcessRef exact = child.Reference;
                try
                {
                    child.GrantOnly(Synchronize);
                    RawPresence denied = ExactProcessPresenceProbe.Observe(exact.Pid);
                    _output.WriteLine("probe of the live child granted SYNCHRONIZE only: " + denied.Describe());
                    Assert.True(!denied.Opened, "the open was not refused for a child granted SYNCHRONIZE only: " + denied.Describe());
                    Assert.Equal(ErrorAccessDenied, denied.OpenError);

                    ProcessStanding standing = ReadOnce(exact);
                    _output.WriteLine("current reading of the denied live identity: " + Describe(standing));
                    Assert.Equal(ProcessState.Unknown, standing.State);
                    Assert.Equal(Disposition.Unavailable, standing.ExitCode.Disposition);
                    Assert.Equal(Disposition.Unavailable, standing.SourceTime.UtcDisposition);
                }
                finally { child.Restore(); }
                return false;
            });
        }

        [Fact]
        public void ReadableLiveIdentityNamedWithAnotherBirth_ShowsTheActualCreation_AndIsReadNotPresent()
        {
            WithOwnedChild(0, child =>
            {
                ProcessRef exact = child.Reference;
                var requested = new ProcessRef(exact.Pid, exact.StartTime.AddTicks(1), exact.Scope);
                long asked = requested.StartTime.UtcDateTime.ToFileTimeUtc();

                RawPresence readable = ExactProcessPresenceProbe.Observe(exact.Pid);
                _output.WriteLine("probe of the live child: " + readable.Describe() + "; requested creation filetime " + Text(asked));
                Assert.True(readable.Opened && readable.TimesRead, "the probe could not read the live child: " + readable.Describe());
                Assert.Equal(exact.StartTime.UtcDateTime.ToFileTimeUtc(), readable.CreationFileTime);
                Assert.NotEqual(asked, readable.CreationFileTime);

                ProcessStanding standing = ReadOnce(requested);
                _output.WriteLine("current reading of the other-birth identity: " + Describe(standing));
                Assert.Equal(ProcessState.NotPresent, standing.State);
                Assert.Equal(Disposition.Unavailable, standing.ExitCode.Disposition);
                Assert.Equal(Disposition.Unavailable, standing.SourceTime.UtcDisposition);
                Assert.Same(requested, standing.Process);
                Assert.Equal(ProcessState.Alive, ReadOnce(exact).State);
                return false;
            });
        }

        //◆ Invariant:    The case releases its owned child on every outcome and reports cleanup alongside any original
        //◆               failure.
        private static void WithOwnedChild(int exitCode, Func<ExactChildProcess, bool> body)
        {
            var child = new ExactChildProcess(exitCode);
            Exception primary = null;
            bool disposed = false;
            try
            {
                Assert.NotNull(child.Reference);
                disposed = body(child);
            }
            catch (Exception failure) { primary = failure; }
            if (!disposed)
            {
                try { child.Dispose(); }
                catch (Exception cleanup)
                {
                    if (primary == null) throw;
                    throw new AggregateException("the case failed and its owned child's cleanup also failed", primary, cleanup);
                }
            }
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
        }

        private ProcessStanding ReadOnce(ProcessRef exact)
        {
            IHostObservation observer = UnitFactory.Create(TimeProvider.System, _context);
            var request = new ObserveProcessesRequest(ImmutableArray.Create(exact), new MonotonicCut(TimeProvider.System.GetTimestamp(), Bound));
            ObserveProcessesResult reading = observer.ObserveProcesses(request, CancellationToken.None);
            Assert.Equal(ReadingStatus.Found, reading.Status);
            Assert.Equal(1, reading.Standings.Length);
            return reading.Standings[0];
        }

        private static string Text(long value) { return value.ToString(CultureInfo.InvariantCulture); }

        private static string Describe(ProcessStanding standing)
        {
            return "state " + standing.State + "; exit code " + standing.ExitCode.Disposition + "(" + Text(standing.ExitCode.Value) + ")"
                + "; occurrence " + standing.SourceTime.UtcDisposition
                + "; finding " + standing.Observed.UtcBefore.ToString("o", CultureInfo.InvariantCulture);
        }
    }
}
