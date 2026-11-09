//◆ Scope: Checks retirement whose caller wait ends before its independently budgeted cleanup.
//◆ Best-known arts: controlled interleavings; real-child cleanup observations.
//◇ Minimal sufficiency: separate caller and cleanup budgets; no global timing harness.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;
using Mega.Tests.TestFacilities.Controls_TestProcesses;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Poll for actual release under a test-owned watchdog.
    //◇   Because:    Waits for the cleanup's later progress poll an actual condition (released pins) under this test's
    //◇               real-time watchdog; no case relies on a sleep to establish progress.
    public sealed class ScopeCleanupUnitTest : IDisposable
    {
        private const int KillExitCode = 137;
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(15);
        private readonly List<OwnedChildSetup> _children = new List<OwnedChildSetup>();

        [Fact]
        public void Retire_AnEntryLapsedCaller_IsAnsweredExpiredAtOnce_WhileTheRequestedCleanupFinishesWithoutAnotherCall()
        {
            var o = new ControlledOwnedProcesses();
            LaunchResult first = o.LaunchNow(), second = o.LaunchNow();
            MonotonicCut lapsed = o.Cut();
            o.Lapse();

            RetireOwnedResult expired = o.Processes.Retire(new RetireOwnedRequest(o.Scope, lapsed), CancellationToken.None);

            Assert.Equal(RetireOwnedStatus.Expired, expired.Status);
            AwaitReleased(o, 2);
            Assert.Equal(1, o.Host.Count("Release", first.Process.Pid));
            Assert.Equal(1, o.Host.Count("Release", second.Process.Pid));
            foreach (ScriptedProcessHost.Call stop in o.Host.Calls.Where(call => call.Name == "RequestKill"))
            {
                Assert.NotEqual(lapsed, stop.Cut);
                Assert.False(stop.Token.CanBeCanceled);
            }
            Assert.Equal(LaunchStatus.Refused, o.LaunchNow().Status);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
        }

        [Fact]
        public void Retire_AWithdrawnCaller_IsAnsweredCancelled_WhileTheRequestedCleanupFinishesWithoutAnotherCall()
        {
            var o = new ControlledOwnedProcesses();
            LaunchResult member = o.LaunchNow();
            using (var withdrawal = new CancellationTokenSource())
            {
                withdrawal.Cancel();

                RetireOwnedResult cancelled = o.Processes.Retire(new RetireOwnedRequest(o.Scope, o.Cut()), withdrawal.Token);

                Assert.Equal(RetireOwnedStatus.Cancelled, cancelled.Status);
            }
            AwaitReleased(o, 1);
            Assert.Equal(member.Process.Pid, o.Host.Released.Single().Pid);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
        }

        [Fact]
        public void Retire_Healthy_RequestsEveryStopBeforeAnyWait_ReleasesEachOnce_AndRootRetirementJoins()
        {
            var o = new ControlledOwnedProcesses();
            LaunchResult first = o.LaunchNow(), second = o.LaunchNow();

            RetireOwnedResult retired = o.Retire();

            Assert.Equal(RetireOwnedStatus.Retired, retired.Status);
            string[] native = o.Host.Calls.Select(call => call.Name).Where(name => name == "RequestKill" || name == "AwaitExit").ToArray();
            Assert.Equal(new[] { "RequestKill", "RequestKill", "AwaitExit", "AwaitExit" }, native);
            Assert.Equal(1, o.Host.Count("Release", first.Process.Pid));
            Assert.Equal(1, o.Host.Count("Release", second.Process.Pid));
            Assert.Equal(0, o.Host.Count("Terminate"));
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
        }

        [Fact]
        public void RootRetire_AHeldCleanupCall_StaysOwed_ThenJoins_AndALaterRequestStillProgresses()
        {
            var o = new ControlledOwnedProcesses();
            LaunchResult member = o.LaunchNow();
            using (var entered = new ManualResetEventSlim(false))
            using (var release = new ManualResetEventSlim(false))
            {
                o.Host.OnAwaitExit = (process, cut, token) =>
                {
                    entered.Set();
                    if (!release.Wait(Watchdog)) throw new InvalidOperationException("the cleanup call was never released");
                    return ScriptedProcessHost.Exited();
                };
                try
                {
                    o.Composed.Cleanup.Request(o.Scope, o.Composed.Registry.ClaimRetirement(o.Scope));
                    Assert.True(entered.Wait(Watchdog), "the cleanup never reached the held exit call");

                    Assert.Equal(AcquisitionRetirementStatus.Owed, o.Composed.Cleanup.Retire(new MonotonicCut(o.Clock.GetTimestamp(), TimeSpan.Zero), CancellationToken.None));
                    Assert.Empty(o.Host.Released);
                }
                finally
                {
                    release.Set();
                    Assert.Equal(AcquisitionRetirementStatus.Retired, BoundedCall.Within(() => o.Composed.Cleanup.Retire(o.Cut(), CancellationToken.None), "released cleanup retirement"));
                }
            }
            Assert.Equal(member.Process.Pid, o.Host.Released.Single().Pid);
            o.Host.OnAwaitExit = null;
            var later = new OwnedScope("exec-after-cleanup-retirement", OwnedScopeKind.Execution);
            PinnedProcess tail = o.Host.NewProcess();
            Reservation reservation = o.Composed.Registry.BeginAcquisition(later);
            Assert.True(o.Composed.Registry.TryAdmit(reservation, tail));
            o.Composed.Registry.EndAcquisition(reservation);
            o.Composed.Cleanup.Request(later, o.Composed.Registry.ClaimRetirement(later));

            Assert.Equal(AcquisitionRetirementStatus.Retired, BoundedCall.Within(() => o.Composed.Cleanup.Retire(o.Cut(), CancellationToken.None), "later cleanup retirement"));
            Assert.Equal(1, o.Host.Count("Release", tail.Pid));
            Assert.Equal(RetireOwnedStatus.Retired, o.Composed.Registry.ReadRetirement(later).Status);
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Withhold timer delivery after the first attempt that releases nothing.
        //◇   Because:    No timer is delivered, even though the earlier attempt released nothing and would pause.
        [Fact]
        public void Request_DuringAHeldAttempt_IsNotLostToItsFollowingPause_AndTheNextAttemptProgresses()
        {
            var o = new ControlledOwnedProcesses();
            LaunchResult member = o.LaunchNow();
            using (var entered = new ManualResetEventSlim(false))
            using (var release = new ManualResetEventSlim(false))
            {
                int waits = 0;
                o.Host.OnAwaitExit = (process, cut, token) =>
                {
                    if (Interlocked.Increment(ref waits) != 1) return ScriptedProcessHost.Exited();
                    entered.Set();
                    if (!release.Wait(Watchdog)) throw new InvalidOperationException("the first attempt was never released");
                    return ScriptedProcessHost.StillRunning();
                };
                try
                {
                    long first = o.Composed.Cleanup.Request(o.Scope, o.Composed.Registry.ClaimRetirement(o.Scope));
                    Assert.True(entered.Wait(Watchdog), "the first cleanup attempt never reached its held call");
                    long later = o.Composed.Cleanup.Request(o.Scope, o.Composed.Registry.ClaimRetirement(o.Scope));
                    Assert.True(later > first);
                    release.Set();

                    AwaitReleased(o, 1);
                    Assert.Equal(1, o.Host.Count("Release", member.Process.Pid));
                    Assert.Equal(RetireOwnedStatus.Retired, o.Composed.Registry.ReadRetirement(o.Scope).Status);
                }
                finally
                {
                    release.Set();
                    Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
                }
            }
        }

        [Fact]
        public void Retire_StillActingCleanup_StaysOwnedAndOwed_UntilTheExitIsObserved_ThenRootRetirementIsRetired()
        {
            var o = new ControlledOwnedProcesses();
            LaunchResult member = o.LaunchNow();
            o.Host.OnAwaitExit = (process, cut, token) => ScriptedProcessHost.StillRunning();

            RetireOwnedResult owed = o.Retire();

            Assert.Equal(RetireOwnedStatus.Owed, owed.Status);
            Assert.True(ControlledOwnedProcesses.Same(member.Process, owed.StillOwned.Single()));
            Assert.Empty(o.Host.Released);
            using (var shortWait = new CancellationTokenSource(TimeSpan.FromMilliseconds(500)))
            {
                Assert.Equal(AcquisitionRetirementStatus.Owed, o.Composed.RetireAcquisitions(o.Cut(), shortWait.Token));
            }
            Assert.Empty(o.Host.Released);
            o.Host.OnAwaitExit = null;
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(member.Process.Pid, o.Host.Released.Single().Pid);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
        }

        [Fact]
        public void Retire_WhileACreateIsHeld_StillStopsTheKnownMember_AndAnswersOwedForThePendingAcquisition()
        {
            var o = new ControlledOwnedProcesses();
            LaunchResult known = o.LaunchNow();
            using (var entered = new ManualResetEventSlim(false))
            using (var release = new ManualResetEventSlim(false))
            {
                o.Host.OnCreate = (spec, cut, token) =>
                {
                    entered.Set();
                    if (!release.Wait(Watchdog)) throw new InvalidOperationException("the held Create was never released");
                    return ScriptedProcessHost.Created(o.Host.NewProcess());
                };
                LaunchResult late = null;
                RetireOwnedResult owed = null;
                PinnedProcess[] releasedDuringHold = null;
                Exception launchFault = null;
                var launching = new Thread(() =>
                {
                    try { late = o.Unbounded.Launch(o.Launch(new MonotonicCut(o.Clock.GetTimestamp(), TimeSpan.FromHours(1))), CancellationToken.None); }
                    catch (Exception failure) { launchFault = failure; }
                }) { IsBackground = true };
                launching.Start();
                bool heldThroughTheStop, joined;
                try
                {
                    Assert.True(entered.Wait(Watchdog), "the second Create never started");

                    owed = o.Retire();
                    releasedDuringHold = o.Host.Released.ToArray();
                    heldThroughTheStop = !launching.Join(0);
                }
                finally
                {
                    release.Set();
                    joined = launching.Join(Watchdog);
                }

                Assert.Equal(RetireOwnedStatus.Owed, owed.Status);
                Assert.Equal(known.Process.Pid, releasedDuringHold.Single().Pid);
                Assert.True(heldThroughTheStop, "the held Create returned before the known member's stop");
                Assert.True(joined, "the late launch never answered");
                Assert.Null(launchFault);
                Assert.NotEqual(LaunchStatus.Launched, late.Status);
            }
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Observe the real adopted child’s exit through its containing test Job.
        //◇   Because:    On a real adopted child, its Job sees exit 137 from the kill through the retained handle.
        [Fact]
        public void Retire_RealChild_EntryLapsedCaller_AnswersExpired_AndTheCleanupStillKillsAndReleasesIt()
        {
            var child = new OwnedChildSetup();
            _children.Add(child);
            var recorder = new RecordingProcessHost(new NativeProcessHost(TimeProvider.System), null);
            var composed = new ComposedOwnedProcesses(recorder, TimeProvider.System);
            var scope = new OwnedScope("exec-cleanup", OwnedScopeKind.Execution);
            RegisterResult registered = composed.Processes.Register(new RegisterRequest(scope, child.Pid, child.IndependentStartTime, Live()), CancellationToken.None);
            Assert.Equal(RegisterStatus.Registered, registered.Status);

            RetireOwnedResult expired = composed.Processes.Retire(new RetireOwnedRequest(scope, new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.Zero)), CancellationToken.None);

            Assert.Equal(RetireOwnedStatus.Expired, expired.Status);
            JobLaunchResult job = child.Join();
            Assert.True(job.NormalCompletion, job.Describe());
            Assert.Equal(KillExitCode, job.ExitCode);
            var waited = Stopwatch.StartNew();
            while (recorder.Released.Count == 0 && waited.Elapsed < Watchdog) Thread.Sleep(20);
            Assert.True(recorder.Released.Single().Handle.IsClosed);
            Assert.Equal(RetireOwnedStatus.Retired, composed.Processes.Retire(new RetireOwnedRequest(scope, Live()), CancellationToken.None).Status);
            Assert.Equal(AcquisitionRetirementStatus.Retired, composed.Quiesce());
        }

        public void Dispose()
        {
            var problems = new List<string>();
            foreach (OwnedChildSetup child in _children)
            {
                try { child.Dispose(); }
                catch (InvalidOperationException failure) { problems.Add(failure.Message); }
            }
            if (problems.Count > 0) throw new InvalidOperationException("cleanup refused: " + string.Join("; ", problems));
        }

        private static void AwaitReleased(ControlledOwnedProcesses o, int count)
        {
            var waited = Stopwatch.StartNew();
            while (o.Host.Released.Count < count && waited.Elapsed < Watchdog) Thread.Sleep(20);
            Assert.True(o.Host.Released.Count >= count, "the requested cleanup released " + o.Host.Released.Count + " of " + count + " without another call");
        }

        private static MonotonicCut Live()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30));
        }
    }
}
