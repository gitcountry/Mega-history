//◆ Scope: Checks Exited, NotPresent and Unknown against measured Windows identity answers.
using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock;
using Mega.Tests.TestFacilities.Controls_TestTime;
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

        [Fact]
        public void PinnedExitedChild_IsReadWithItsExactBirthAndExitCode()
        {
            const int Code = 11;
            new ExactChildProcess(Code).Run(child =>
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
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Bracket the product reads with measured refusals.
        //◇   Because:    The test cannot control when Windows lets go of an exited child's identifier.
        [Fact]
        public void NativeOpenRefusedWithError87_IsReadNotPresent()
        {
            const int CandidatePid = int.MaxValue - 3; // Positive and divisible by four. The probe establishes the refusal.
            ProcessRef requested;
            using (Process current = Process.GetCurrentProcess())
            {
                var birth = new DateTimeOffset(current.StartTime.ToUniversalTime(), TimeSpan.Zero);
                RawPresence control = ExactProcessPresenceProbe.Observe(current.Id);
                Assert.True(control.Opened && control.TimesRead, "the live control could not be read: " + control.Describe());
                Assert.Equal(birth.UtcDateTime.ToFileTimeUtc(), control.CreationFileTime);
                requested = new ProcessRef(CandidatePid, birth, HostSpecimen.Scope);
            }

            CheckInvalidParameter(CandidatePid);
            ProcessStanding absent = ReadOnce(requested);
            _output.WriteLine("current reading of the refused identifier: " + Describe(absent));
            Assert.Equal(ProcessState.NotPresent, absent.State);
            Assert.Equal(Disposition.Unavailable, absent.ExitCode.Disposition);
            Assert.Equal(Disposition.Unavailable, absent.SourceTime.UtcDisposition);
            Assert.False(absent.SourceTime.SourceKnown);

            var lapsing = new CountingClock(1);
            ProcessCounter lapsed = new WindowsCounters(lapsing, _context).ReadProcesses(
                ImmutableArray.Create(requested), new MonotonicCut(0, Bound), CancellationToken.None)[0];
            _output.WriteLine("raw row with the cut lapsing right after the open: " + Describe(lapsed.Standing));
            Assert.Equal(ProcessState.NotPresent, lapsed.Standing.State);
            Assert.Equal(Disposition.Unavailable, lapsed.Standing.ExitCode.Disposition);
            var expired = new CountingClock(1);
            ObserveProcessesResult whole = UnitFactory.Create(expired, _context).ObserveProcesses(
                new ObserveProcessesRequest(ImmutableArray.Create(requested), new MonotonicCut(0, Bound)), CancellationToken.None);
            Assert.Equal(ReadingStatus.Expired, whole.Status);
            Assert.Empty(whole.Standings);
            CheckInvalidParameter(CandidatePid);
        }

        private void CheckInvalidParameter(int candidatePid)
        {
            RawPresence refused = ExactProcessPresenceProbe.Observe(candidatePid);
            _output.WriteLine("native probe of pid " + Text(candidatePid) + ": " + refused.Describe());
            Assert.False(refused.Opened, "the refused-open premise is unestablished: " + refused.Describe());
            Assert.Equal(ErrorInvalidParameter, refused.OpenError);
        }

        //◆ Duty:
        //◆   Actor:      Case.
        //◆   Do:         Restore query access through its held handle before stopping the child so the Job can observe
        //◆               the exit.
        [Fact]
        public void OpenOfALiveIdentityWithTheQueryRightDenied_IsRefusedWithError5_AndStaysUnknown()
        {
            new ExactChildProcess(0).Run(child =>
            {
                ProcessRef exact = child.Reference;
                child.WithAccess(Synchronize, () =>
                {
                    RawPresence denied = ExactProcessPresenceProbe.Observe(exact.Pid);
                    _output.WriteLine("probe of the live child granted SYNCHRONIZE only: " + denied.Describe());
                    Assert.True(!denied.Opened, "the open was not refused for a child granted SYNCHRONIZE only: " + denied.Describe());
                    Assert.Equal(ErrorAccessDenied, denied.OpenError);

                    ProcessStanding standing = ReadOnce(exact);
                    _output.WriteLine("current reading of the denied live identity: " + Describe(standing));
                    Assert.Equal(ProcessState.Unknown, standing.State);
                    Assert.Equal(Disposition.Unavailable, standing.ExitCode.Disposition);
                    Assert.Equal(Disposition.Unavailable, standing.SourceTime.UtcDisposition);
                });
            });
        }

        [Fact]
        public void ReadableLiveIdentityNamedWithAnotherBirth_ShowsTheActualCreation_AndIsReadNotPresent()
        {
            new ExactChildProcess(0).Run(child =>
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
            });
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
