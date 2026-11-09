//◆ Scope:        Checks native process facts and owned-process recovery on exact live or exited Windows children.
//◆ Best-known arts: real-OS integration tests; exact-identity observations.
//◇ Minimal sufficiency: host reads launch/kill nothing; ownership cases end only adopted children.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;
using Mega.Tests.TestFacilities.Controls_TestProcesses;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    public sealed class NativeProcessHostUnitTest
    {
        private static readonly TimeSpan Generous = TimeSpan.FromSeconds(30);

        [Fact]
        public void Pin_LeasesOwnOsHandle_WhenProcessLive()
        {
            using (var child = new OwnedChildSetup())
            {
                var host = new NativeProcessHost(TimeProvider.System);

                PinnedProcess pin = host.Pin(child.Pid, SystemCut(), CancellationToken.None).Process;

                Assert.NotNull(pin);
                Assert.Equal(child.Pid, pin.Pid);
                Assert.Equal(child.IndependentStartTime, pin.StartTime);
                Assert.False(pin.Handle.IsInvalid);
                Assert.Equal(NativeExitStatus.StillRunning, host.ObserveExit(pin, SystemCut(), CancellationToken.None).Status);
                host.Release(pin);
                Assert.True(pin.Handle.IsClosed);

                JobLaunchResult finished = child.Finish();
                Assert.Equal(OwnedChildSetup.ExitCode, finished.ExitCode);
                Assert.Equal(child.IndependentStartTime.UtcDateTime, finished.ChildCreatedUtc);
            }
        }

        //◇ Reason:
        //◇   Choice:     Keep the original pin while observing a second open of the exited process.
        //◇   Because:    The held pin keeps the exited process object, so the same pid still opens to the same start
        //◇               time and observes Exited.
        [Fact]
        public void ObserveExit_AnswersExited_WithTheExitCode_OnceTheProcessEnded_WhilePinned()
        {
            using (var child = new OwnedChildSetup())
            {
                var host = new NativeProcessHost(TimeProvider.System);
                PinnedProcess pin = host.Pin(child.Pid, SystemCut(), CancellationToken.None).Process;
                Assert.NotNull(pin);
                child.Finish();

                NativeExitOutcome exited = host.ObserveExit(pin, SystemCut(), CancellationToken.None);
                PinnedProcess again = host.Pin(child.Pid, SystemCut(), CancellationToken.None).Process;

                Assert.Equal(NativeExitStatus.Exited, exited.Status);
                Assert.Equal(OwnedChildSetup.ExitCode, exited.ExitCode);
                Assert.NotNull(again);
                Assert.Equal(pin.StartTime, again.StartTime);
                NativeExitOutcome againExited = host.ObserveExit(again, SystemCut(), CancellationToken.None);
                Assert.Equal(NativeExitStatus.Exited, againExited.Status);
                Assert.Equal(OwnedChildSetup.ExitCode, againExited.ExitCode);
                host.Release(again);
                host.Release(pin);
            }
        }

        //◆ Invariant:    Real handles; only the cut's clock is controlled, and no timer is ever armed or delivered.
        [Fact]
        public void ObserveExitAndPin_LapseOrWithdrawal_AnswerBeforeNativeWork_ElapsedFirst()
        {
            using (var child = new OwnedChildSetup())
            using (var withdrawal = new CancellationTokenSource())
            {
                var clock = new UndeliveredTimerClock();
                var host = new NativeProcessHost(clock);
                withdrawal.Cancel();
                PinnedProcess pin = host.Pin(child.Pid, LiveCut(clock), CancellationToken.None).Process;
                Assert.NotNull(pin);
                var lapsed = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(1));
                clock.Advance(TimeSpan.FromSeconds(2));

                Assert.Equal(NativePinStatus.Expired, host.Pin(child.Pid, lapsed, CancellationToken.None).Status);
                Assert.Equal(NativePinStatus.Cancelled, host.Pin(child.Pid, LiveCut(clock), withdrawal.Token).Status);
                Assert.Equal(NativeExitStatus.Expired, host.ObserveExit(pin, lapsed, CancellationToken.None).Status);
                Assert.Equal(NativeExitStatus.Cancelled, host.ObserveExit(pin, LiveCut(clock), withdrawal.Token).Status);
                Assert.Equal(NativeExitStatus.StillRunning, host.ObserveExit(pin, LiveCut(clock), CancellationToken.None).Status);
                child.Finish();

                Assert.Equal(NativeExitStatus.Expired, host.ObserveExit(pin, lapsed, CancellationToken.None).Status);
                Assert.Equal(NativeExitStatus.Cancelled, host.ObserveExit(pin, LiveCut(clock), withdrawal.Token).Status);
                Assert.Equal(NativeExitStatus.Expired, host.ObserveExit(pin, lapsed, withdrawal.Token).Status);
                Assert.Equal(NativeExitStatus.Exited, host.ObserveExit(pin, LiveCut(clock), CancellationToken.None).Status);
                host.Release(pin);
            }
        }

        //◇ Assumption:
        //◇   Source:     The test’s Windows PID assumption.
        //◇   Fact:       Use pid 0x7FFFFFFE, which Windows never issues (pids are multiples of four and far below
        //◇               this), so the open itself is refused with the system's no-such-process answer.
        [Fact]
        public void Pin_AnswersAbsentWithoutACapability_ForAPidNoProcessHas()
        {
            var host = new NativeProcessHost(TimeProvider.System);

            NativePin absent = host.Pin(0x7FFFFFFE, SystemCut(), CancellationToken.None);

            Assert.Equal(NativePinStatus.Absent, absent.Status);
            Assert.Null(absent.Process);
            Assert.Equal(87, absent.Win32Error);
        }

        //◇ Reason:
        //◇   Choice:     Compare handle counts across one thousand ObserveSelf calls.
        //◇   Because:    A leak of one handle per call would add a thousand to the count; other cases running in
        //◇               parallel move it by far less.
        [Fact]
        public void ObserveSelf_MatchesAPinOfThisProcess_AndIssuesNoHandle()
        {
            var host = new NativeProcessHost(TimeProvider.System);
            int handlesBefore;
            DateTime independent;
            using (Process self = Process.GetCurrentProcess())
            {
                handlesBefore = self.HandleCount;
                independent = self.StartTime.ToUniversalTime();
            }

            NativeSelf observed = host.ObserveSelf();
            for (int call = 0; call < 1000; call++) Assert.Equal(NativeSelfStatus.Observed, host.ObserveSelf().Status);

            int handlesAfter;
            using (Process self = Process.GetCurrentProcess()) handlesAfter = self.HandleCount;
            Assert.Equal(NativeSelfStatus.Observed, observed.Status);
            Assert.Equal(Process.GetCurrentProcess().Id, observed.Pid);
            Assert.Equal(independent, observed.StartTime.UtcDateTime);
            Assert.True(handlesAfter - handlesBefore < 500, "ObserveSelf left handles open: " + handlesBefore + " before, " + handlesAfter + " after");
            PinnedProcess pin = host.Pin(observed.Pid, SystemCut(), CancellationToken.None).Process;
            Assert.NotNull(pin);
            Assert.Equal(observed.StartTime, pin.StartTime);
            host.Release(pin);
        }

        private static MonotonicCut SystemCut()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), Generous);
        }

        private static MonotonicCut LiveCut(TimeProvider clock)
        {
            return new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1));
        }
    }

    //◇ Reason:
    //◇   Choice:     Run the real native host and system clock through a recording decorator.
    //◇   Because:    OwnedProcesses over the actual host and system clock, with only a recorder between them; every
    //◇               child is a real process of this test executable. Registration, intervention and retirement act
    //◇               through the retained handle only, and each child's own Job tells the product's kill (exit 137, no
    //◇               cleanup of its own) apart from the child ending by itself (exit 23).
    public sealed class NativeOwnedProcessesUnitTest : IDisposable
    {
        private const int KillExitCode = 137;
        private static readonly TimeSpan Generous = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(10);
        private readonly OwnedScope _scope = new OwnedScope("exec-native", OwnedScopeKind.Execution);
        private readonly List<IDisposable> _children = new List<IDisposable>();
        private readonly List<ChildRoot> _roots = new List<ChildRoot>();

        [Fact]
        public void Register_RealLiveChild_RegistersUnderItsOriginalCut_AndRetirementReleasesOnlyAfterObservedExit()
        {
            OwnedChildSetup child = Child();
            var recorder = new RecordingProcessHost(new NativeProcessHost(TimeProvider.System), null);
            var composed = new ComposedOwnedProcesses(recorder, TimeProvider.System);
            BoundedOwnedProcesses processes = composed.Processes;
            MonotonicCut requested = Cut();

            RegisterResult registered = processes.Register(new RegisterRequest(_scope, child.Pid, child.IndependentStartTime, requested), CancellationToken.None);

            Assert.Equal(RegisterStatus.Registered, registered.Status);
            Assert.Equal(child.Pid, registered.Process.Pid);
            Assert.Equal(child.IndependentStartTime, registered.Process.StartTime);
            Assert.Equal(requested, recorder.ObservedCuts.Single());
            Assert.Empty(recorder.Released);
            Assert.Equal(AcquisitionRetirementStatus.Retired, composed.Quiesce());
            Assert.Empty(recorder.Released);
            Assert.Equal(child.Pid, processes.ReadMembers(_scope).Members.Single().Pid);
            RetireOwnedResult retired = processes.Retire(new RetireOwnedRequest(_scope, Cut()), CancellationToken.None);
            Assert.Equal(RetireOwnedStatus.Retired, retired.Status);
            Assert.Equal(new[] { "ObserveExit", "RequestKill", "AwaitExit", "Release" }, recorder.Order.ToArray());
            Assert.True(recorder.Released.Single().Handle.IsClosed);
            JobLaunchResult job = child.Join();
            Assert.True(job.NormalCompletion, job.Describe());
            Assert.Equal(KillExitCode, job.ExitCode);
            Assert.False(job.ForcedCleanup);
        }

        [Fact]
        public void Register_RealExitedChildStillPinned_AnswersAlreadyExited_AndReleasesItsOwnPin()
        {
            OwnedChildSetup child = Child();
            var host = new NativeProcessHost(TimeProvider.System);
            PinnedProcess keeper = host.Pin(child.Pid, Cut(), CancellationToken.None).Process;
            Assert.NotNull(keeper);
            child.Finish();
            var recorder = new RecordingProcessHost(host, null);

            RegisterResult exited = new ComposedOwnedProcesses(recorder, TimeProvider.System).Processes.Register(new RegisterRequest(_scope, child.Pid, child.IndependentStartTime, Cut()), CancellationToken.None);

            Assert.Equal(RegisterStatus.AlreadyExited, exited.Status);
            PinnedProcess registration = recorder.Released.Single();
            Assert.NotSame(keeper, registration);
            Assert.True(registration.Handle.IsClosed);
            Assert.Equal(0, recorder.Terminations);
            Assert.Equal(NativeExitStatus.Exited, host.ObserveExit(keeper, Cut(), CancellationToken.None).Status);
            host.Release(keeper);
        }

        //◇ Reason:
        //◇   Choice:     Wait for an independently observed gone or reused PID before re-registering.
        //◇   Because:    After child exit, Job completion and release of all held handles, wait until the PID no longer
        //◇               names it. Re-registering that exact identity must answer AlreadyExited (absent or reused PID),
        //◇               with no pin/member/kill/exit observation.
        [Fact]
        public void Register_RealChildThatEndedAndIsGone_AnswersAlreadyExited_ForItsRecordedIdentity()
        {
            OwnedChildSetup child = Child();
            int pid = child.Pid;
            DateTimeOffset recorded = child.IndependentStartTime;
            Assert.Equal(OwnedChildSetup.ExitCode, child.Finish().ExitCode);
            var waited = System.Diagnostics.Stopwatch.StartNew();
            string holder = LaunchedChild.PidHolder(pid, recorded);
            while (holder == "same" && waited.Elapsed < Watchdog)
            {
                Thread.Sleep(20);
                holder = LaunchedChild.PidHolder(pid, recorded);
            }
            Assert.True(holder == "absent" || holder == "other", "the ended child's pid still read as " + holder);
            var recorder = new RecordingProcessHost(new NativeProcessHost(TimeProvider.System), null);
            var processes = new ComposedOwnedProcesses(recorder, TimeProvider.System).Processes;

            RegisterResult exited = processes.Register(new RegisterRequest(_scope, pid, recorded, Cut()), CancellationToken.None);

            Assert.Equal(RegisterStatus.AlreadyExited, exited.Status);
            Assert.Null(exited.Process);
            NativePin observed = recorder.Pins.Single();
            Assert.True(observed.Status == NativePinStatus.Absent || (observed.Status == NativePinStatus.Pinned && observed.Process.StartTime != recorded), "the registration's pin was " + observed.Status);
            Assert.Equal(observed.Process == null ? 0 : 1, recorder.Released.Count);
            Assert.Equal(0, recorder.Terminations);
            Assert.Empty(recorder.ObservedCuts);
            Assert.Empty(processes.ReadMembers(_scope).Members);
        }

        //◇ Reason:
        //◇   Choice:     Use a live holder’s PID with a different expected start time.
        //◇   Because:    The seam for a reused pid: the recorded identity is a live child's pid with another start
        //◇               time, as if an earlier process had held that pid. The child now holding it is pinned only to
        //◇               read its start time and released: never adopted, killed or observed for exit, and it runs on
        //◇               to its own exit.
        [Fact]
        public void Register_RealPidHeldWithAnotherStartTime_AnswersAlreadyExited_AndNeverActsOnTheHolder()
        {
            OwnedChildSetup child = Child();
            var recorder = new RecordingProcessHost(new NativeProcessHost(TimeProvider.System), null);
            var processes = new ComposedOwnedProcesses(recorder, TimeProvider.System).Processes;

            RegisterResult replaced = processes.Register(new RegisterRequest(_scope, child.Pid, child.IndependentStartTime.AddTicks(-1), Cut()), CancellationToken.None);

            Assert.Equal(RegisterStatus.AlreadyExited, replaced.Status);
            Assert.Equal(OwnedRefusal.None, replaced.Refusal);
            Assert.Null(replaced.Process);
            Assert.Equal(child.IndependentStartTime, recorder.Pins.Single().Process.StartTime);
            Assert.True(recorder.Released.Single().Handle.IsClosed);
            Assert.Equal(0, recorder.Terminations);
            Assert.Empty(recorder.ObservedCuts);
            Assert.Empty(processes.ReadMembers(_scope).Members);
            Assert.Equal(OwnedChildSetup.ExitCode, child.Finish().ExitCode);
        }

        //◇ Reason:
        //◇   Choice:     Compare this host’s exact identity with an earlier birth time and an absent PID.
        //◇   Because:    This test process's own current identity is refused Invalid; an earlier identity of its pid
        //◇               (an hour before its start) answers AlreadyExited with no action on this process; a pid no
        //◇               process has answers AlreadyExited from its Absent pin.
        [Fact]
        public void Register_RealSelf_IsRefusedInvalid_WhileAnEarlierIdentityOfItsPidAndAnAbsentPid_AnswerAlreadyExited()
        {
            var recorder = new RecordingProcessHost(new NativeProcessHost(TimeProvider.System), null);
            var processes = new ComposedOwnedProcesses(recorder, TimeProvider.System).Processes;
            NativeSelf self = recorder.ObserveSelf();

            RegisterResult refused = processes.Register(new RegisterRequest(_scope, self.Pid, self.StartTime, Cut()), CancellationToken.None);
            RegisterResult earlier = processes.Register(new RegisterRequest(_scope, self.Pid, self.StartTime.AddHours(-1), Cut()), CancellationToken.None);
            RegisterResult absent = processes.Register(new RegisterRequest(_scope, 0x7FFFFFFE, self.StartTime, Cut()), CancellationToken.None);

            Assert.Equal(RegisterStatus.Refused, refused.Status);
            Assert.Equal(OwnedRefusal.Invalid, refused.Refusal);
            Assert.Equal(RegisterStatus.AlreadyExited, earlier.Status);
            Assert.Equal(RegisterStatus.AlreadyExited, absent.Status);
            Assert.Equal(new[] { NativePinStatus.Pinned, NativePinStatus.Pinned, NativePinStatus.Absent }, recorder.Pins.Select(pin => pin.Status).ToArray());
            Assert.Equal(2, recorder.Released.Count);
            Assert.True(recorder.Released.All(pin => pin.Handle.IsClosed));
            Assert.Equal(0, recorder.Terminations);
            Assert.Empty(processes.ReadMembers(_scope).Members);
        }

        [Fact]
        public void Register_RealChild_ThenInterveneKillsItThroughTheRetainedHandle_AndRetirementReleasesIt()
        {
            OwnedChildSetup child = Child();
            var recorder = new RecordingProcessHost(new NativeProcessHost(TimeProvider.System), null);
            var processes = new ComposedOwnedProcesses(recorder, TimeProvider.System).Processes;
            RegisterResult registered = processes.Register(new RegisterRequest(_scope, child.Pid, child.IndependentStartTime, Cut()), CancellationToken.None);
            Assert.Equal(RegisterStatus.Registered, registered.Status);

            InterveneResult killed = processes.Intervene(new InterveneRequest(registered.Process, InterventionKind.Kill, Cut()), CancellationToken.None);

            Assert.Equal(InterventionStatus.Observed, killed.Status);
            Assert.Equal(Mega.SharedPrimitives.Derives_ObservationTiming.Disposition.Observed, killed.ExitObserved.UtcDisposition);
            Assert.Empty(recorder.Released);
            JobLaunchResult job = child.Join();
            Assert.True(job.NormalCompletion, job.Describe());
            Assert.Equal(KillExitCode, job.ExitCode);
            Assert.Equal(RetireOwnedStatus.Retired, processes.Retire(new RetireOwnedRequest(_scope, Cut()), CancellationToken.None).Status);
            Assert.True(recorder.Released.Single().Handle.IsClosed);
        }

        //◇ Reason:
        //◇   Choice:     Move only the controlled clock after the real Create returns.
        //◇   Because:    The recorder moves only the test clock after the real Create, so the result is ready only
        //◇               after the caller's cut lapsed.
        [Fact]
        public void Launch_RealLateCreation_TakesTheUnpublishedCleanup_AndKillsThroughItsHandle()
        {
            var root = new ChildRoot("late-");
            _roots.Add(root);
            var clock = new UndeliveredTimerClock();
            var recorder = new RecordingProcessHost(new NativeProcessHost(clock), () => clock.Advance(TimeSpan.FromSeconds(2)));
            var composed = new ComposedOwnedProcesses(recorder, clock);
            BoundedOwnedProcesses processes = composed.Processes;
            NativeLaunchSpec worker = LaunchedChild.WorkerSpec(root.Path);
            var request = new LaunchRequest(_scope, worker.Image, worker.Arguments, worker.Environment, worker.Stdio, ProcessContainment.None, new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(1)));

            LaunchResult late = processes.Launch(request, CancellationToken.None);

            Assert.Equal(LaunchStatus.Expired, late.Status);
            Assert.Null(late.Process);
            Assert.Equal(AcquisitionRetirementStatus.Retired, composed.Quiesce());
            Assert.Equal(new[] { "Create", "Terminate", "Release" }, recorder.Order.ToArray());
            Assert.True(recorder.Released.Single().Handle.IsClosed);
            Assert.Empty(processes.ReadMembers(_scope).Members);
            Assert.Equal(RetireOwnedStatus.Retired, processes.Retire(new RetireOwnedRequest(_scope, new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(10))), CancellationToken.None).Status);
        }

        [Fact]
        public void Register_RealChild_ReleaseExitedKeepsItOwnedWhileLive_AndReleasesItOnceAfterItsExit()
        {
            OwnedChildSetup child = Child();
            var recorder = new RecordingProcessHost(new NativeProcessHost(TimeProvider.System), null);
            var processes = new ComposedOwnedProcesses(recorder, TimeProvider.System).Processes;
            RegisterResult registered = processes.Register(new RegisterRequest(_scope, child.Pid, child.IndependentStartTime, Cut()), CancellationToken.None);
            Assert.Equal(RegisterStatus.Registered, registered.Status);

            ExitPinRelease live = processes.ReleaseExited(registered.Process, Cut(), CancellationToken.None);
            Assert.Equal(OwnedChildSetup.ExitCode, child.Finish().ExitCode);
            ExitPinRelease exited = processes.ReleaseExited(registered.Process, Cut(), CancellationToken.None);
            ExitPinRelease again = processes.ReleaseExited(registered.Process, Cut(), CancellationToken.None);

            Assert.Equal(ExitPinRelease.Owed, live);
            Assert.Equal(ExitPinRelease.Released, exited);
            Assert.Equal(ExitPinRelease.NoPin, again);
            Assert.True(recorder.Released.Single().Handle.IsClosed);
            Assert.Equal(0, recorder.Terminations);
            Assert.Empty(processes.ReadMembers(_scope).Members);
        }

        //◇ Reason:
        //◇   Choice:     Compare query-only rights with the exact permitted control mask.
        //◇   Because:    The refusal and its exactly permitted twin: a worker whose DACL lacks PROCESS_TERMINATE is
        //◇               never adopted and runs on; a worker whose DACL grants exactly the control rights is adopted
        //◇               and then retired through the retained handle.
        [Fact]
        public void Register_RealProcessWithoutTerminateRights_IsUnavailable_WhileExactControlRightsAdoptAndRetire()
        {
            var refused = new RestrictedChildSetup(RestrictedChildSetup.QueryOnly);
            _children.Add(refused);
            var permitted = new RestrictedChildSetup(RestrictedChildSetup.ControlOnly);
            _children.Add(permitted);
            int pid;
            DateTimeOffset refusedStart, permittedStart;
            Assert.True(ChildRoot.ReadPublished(refused.Root, Watchdog, out pid, out refusedStart), "the query-only worker published nothing");
            Assert.True(ChildRoot.ReadPublished(permitted.Root, Watchdog, out pid, out permittedStart), "the control-only worker published nothing");
            var recorder = new RecordingProcessHost(new NativeProcessHost(TimeProvider.System), null);
            var processes = new ComposedOwnedProcesses(recorder, TimeProvider.System).Processes;

            RegisterResult unavailable = processes.Register(new RegisterRequest(_scope, refused.Pid, refusedStart, Cut()), CancellationToken.None);
            RegisterResult adopted = processes.Register(new RegisterRequest(_scope, permitted.Pid, permittedStart, Cut()), CancellationToken.None);

            Assert.Equal(RegisterStatus.Unavailable, unavailable.Status);
            Assert.Equal(NativePinStatus.Unavailable, recorder.Pins[0].Status);
            Assert.Equal(5, recorder.Pins[0].Win32Error);
            Assert.True(refused.Running(), "the refused registration touched the worker");
            Assert.Equal(RegisterStatus.Registered, adopted.Status);
            Assert.Equal(permitted.Pid, processes.ReadMembers(_scope).Members.Single().Pid);
            Assert.Equal(RetireOwnedStatus.Retired, processes.Retire(new RetireOwnedRequest(_scope, Cut()), CancellationToken.None).Status);
            Assert.False(permitted.Running(), "the retired worker still runs");
            Assert.True(refused.Running(), "retirement touched the never-adopted worker");
        }

        public void Dispose()
        {
            var problems = new List<string>();
            foreach (IDisposable child in _children)
            {
                try { child.Dispose(); }
                catch (InvalidOperationException failure) { problems.Add(failure.Message); }
            }
            foreach (ChildRoot root in _roots)
            {
                try { root.Dispose(); }
                catch (InvalidOperationException failure) { problems.Add(failure.Message); }
            }
            if (problems.Count > 0) throw new InvalidOperationException("cleanup refused: " + string.Join("; ", problems));
        }

        private OwnedChildSetup Child()
        {
            var child = new OwnedChildSetup();
            _children.Add(child);
            return child;
        }

        private static MonotonicCut Cut()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), Generous);
        }
    }
}
