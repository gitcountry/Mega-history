//◆ Scope: Checks retirement whose caller wait ends before its independently budgeted cleanup.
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
    public sealed class ScopeCleanupUnitTest : System.IDisposable
    {
        private readonly OwnedProcessCase _case = new OwnedProcessCase();

        private const int KillExitCode = 137;
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(15);
        private static readonly TimeSpan EndingAnswer = TimeSpan.FromSeconds(5);
        private readonly List<OwnedChildSetup> _children = new List<OwnedChildSetup>();

        [Fact]
        public void Retire_AnEntryLapsedCaller_IsAnsweredExpiredAtOnce_WhileTheRequestedCleanupFinishesWithoutAnotherCall()
        {
            var o = _case.Controlled();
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
            var o = _case.Controlled();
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
            var o = _case.Controlled();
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
            var o = _case.Controlled();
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
                Exception primary = null, cleanup = null;
                try
                {
                    o.Composed.Cleanup.Request(o.Scope, o.Composed.Registry.ClaimRetirement(o.Scope));
                    Assert.True(entered.Wait(Watchdog), "the cleanup never reached the held exit call");

                    Assert.Equal(AcquisitionRetirementStatus.Owed, o.Composed.Cleanup.Retire(new MonotonicCut(o.Clock.GetTimestamp(), TimeSpan.Zero), CancellationToken.None));
                    Assert.Empty(o.Host.Released);
                }
                catch (Exception error) { primary = error; }
                finally
                {
                    release.Set();
                    try { Assert.Equal(AcquisitionRetirementStatus.Retired, BoundedCall.Within(() => o.Composed.Cleanup.Retire(o.Cut(), CancellationToken.None), "released cleanup retirement")); }
                    catch (Exception error) { cleanup = error; }
                }
                if (primary != null && cleanup != null) throw new AggregateException(primary, cleanup);
                if (primary != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(primary).Throw();
                if (cleanup != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(cleanup).Throw();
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
            var o = _case.Controlled();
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
                Exception primary = null, cleanup = null;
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
                catch (Exception error) { primary = error; }
                finally
                {
                    release.Set();
                    try { Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce()); }
                    catch (Exception error) { cleanup = error; }
                }
                if (primary != null && cleanup != null) throw new AggregateException(primary, cleanup);
                if (primary != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(primary).Throw();
                if (cleanup != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(cleanup).Throw();
            }
        }

        [Fact]
        public void Retire_StillActingCleanup_StaysOwnedAndOwed_UntilTheExitIsObserved_ThenRootRetirementIsRetired()
        {
            var o = _case.Controlled();
            LaunchResult member = o.LaunchNow();
            o.Host.OnAwaitExit = (process, cut, token) => ScriptedProcessHost.StillRunning();

            RetireOwnedResult owed = o.Retire();

            Assert.Equal(RetireOwnedStatus.Owed, owed.Status);
            Assert.True(ControlledOwnedProcesses.Same(member.Process, owed.StillOwned.Single()));
            Assert.Empty(o.Host.Released);
            Assert.True(Until(() => o.Clock.PendingTimers == 1), "the still-owned cleanup never reached its pause");
            using (var withdrawal = new CancellationTokenSource())
            {
                withdrawal.Cancel();
                Assert.Equal(AcquisitionRetirementStatus.Owed, o.Composed.RetireAcquisitions(o.Cut(), withdrawal.Token));
            }
            Assert.Empty(o.Host.Released);
            o.Host.OnAwaitExit = null;
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(member.Process.Pid, o.Host.Released.Single().Pid);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold the first exit wait until the request has returned, let the pin exit only after the
        //◇               cleanup has paused, then fail every release and wait for the next pause's timer or a retry.
        //◇   Because:    The request's own wake can cancel the first pause. A failed release frees nothing, so the
        //◇               next attempt must follow the no-progress pause. Only this case delivers that timer, so a
        //◇               retry seen before the delivery is a loop without pacing.
        [Fact]
        public void Request_AnExitedPinWhoseReleaseKeepsThrowing_StaysOwed_AndIsRetriedOnlyAfterTheNoProgressPause()
        {
            var o = _case.Controlled();
            LaunchResult member = o.LaunchNow();
            int awaits = 0, exited = 0, failing = 1;
            using (var go = new ManualResetEventSlim(false))
            using (var released = new SemaphoreSlim(0))
            {
                o.Host.OnAwaitExit = (process, cut, token) =>
                {
                    if (Interlocked.Increment(ref awaits) == 1 && !go.Wait(Watchdog)) throw new InvalidOperationException("the first exit wait was never let go");
                    return Volatile.Read(ref exited) == 1 ? ScriptedProcessHost.Exited() : ScriptedProcessHost.StillRunning();
                };
                o.Host.OnRelease = process =>
                {
                    bool fail = Volatile.Read(ref failing) == 1;
                    released.Release();
                    if (fail) throw new InvalidOperationException("the scripted release failed");
                };
                Exception primary = null, cleanup = null;
                try
                {
                    Assert.Equal(0, o.Clock.PendingTimers);
                    o.Composed.Cleanup.Request(o.Scope, o.Composed.Registry.ClaimRetirement(o.Scope));
                    go.Set();
                    Assert.True(Until(() => o.Clock.PendingTimers == 1), "the cleanup never paused while the pin ran");
                    Volatile.Write(ref exited, 1);
                    o.Clock.Advance(TimeSpan.FromMilliseconds(100));
                    Assert.Equal(1, o.Clock.Deliver());
                    Assert.True(released.Wait(Watchdog), "the cleanup never released the exited pin");
                    Assert.True(Until(() => o.Clock.PendingTimers == 1 || o.Host.Count("Release") > 1), "the cleanup neither paused nor retried");
                    Assert.True(o.Host.Count("Release") == 1, "the failed release was retried without the no-progress pause: " + o.Host.Count("Release") + " releases");
                    Assert.True(ControlledOwnedProcesses.Same(member.Process, o.Composed.Registry.ReadRetirement(o.Scope).StillOwned.Single()));
                    o.Clock.Advance(TimeSpan.FromMilliseconds(100));
                    Assert.Equal(1, o.Clock.Deliver());
                    Assert.True(released.Wait(Watchdog), "the delivered pause never led to a retry");
                }
                catch (Exception error) { primary = error; }
                finally
                {
                    go.Set();
                    Volatile.Write(ref exited, 1);
                    Volatile.Write(ref failing, 0);
                    try { Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce()); }
                    catch (Exception error) { cleanup = error; }
                }
                if (primary != null && cleanup != null) throw new AggregateException(primary, cleanup);
                if (primary != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(primary).Throw();
                if (cleanup != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(cleanup).Throw();
            }
            Assert.Equal(3, o.Host.Count("Release", member.Process.Pid));
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
        }

        [Fact]
        public void Retire_EndingCaller_AnAcceptedStopOfTheScopesJob_EndsTheWaitOwedWithStopAccepted_WhileTheJobEmptyWaitActs()
        {
            var o = _case.Controlled();
            LaunchResult root = o.LaunchContainedNow();
            using (var release = new ManualResetEventSlim(false))
            {
                o.Host.OnTerminateContainment = (job, cut, token) =>
                {
                    if (!release.Wait(Watchdog)) throw new InvalidOperationException("the held Job-empty wait was never released");
                    return new NativeContainmentEnd(ContainmentEndStatus.Empty, null, 0, ScriptedProcessHost.StartOf);
                };
                RetireOwnedResult early;
                int releasedDuringHold, jobsReleasedDuringHold;
                try
                {
                    early = BoundedCall.Within(() => o.Processes.Retire(new RetireOwnedRequest(o.Scope, o.Cut(), true), CancellationToken.None), "the ending Retire during the held Job-empty wait", EndingAnswer);
                    releasedDuringHold = o.Host.Released.Count;
                    jobsReleasedDuringHold = o.Host.ReleasedJobs.Count;
                }
                finally
                {
                    release.Set();
                }

                Assert.Equal(RetireOwnedStatus.Owed, early.Status);
                Assert.True(early.StopAccepted, "an accepted stop of the closed scope's exact Job did not end the ending wait");
                Assert.True(ControlledOwnedProcesses.Same(root.Process, early.StillOwned.Single()));
                Assert.Equal(0, releasedDuringHold);
                Assert.Equal(0, jobsReleasedDuringHold);
                Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            }
            Assert.Single(o.Host.ReleasedJobs);
            Assert.Equal(root.Process.Pid, o.Host.Released.Single().Pid);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
        }

        [Fact]
        public void Retire_WithoutTheEndingFlag_KeepsWaitingThroughAnAcceptedStop_UntilItsFirstAttemptFinishes()
        {
            var o = _case.Controlled();
            o.LaunchContainedNow();
            using (var entered = new ManualResetEventSlim(false))
            using (var release = new ManualResetEventSlim(false))
            {
                o.Host.OnTerminateContainment = (job, cut, token) =>
                {
                    entered.Set();
                    if (!release.Wait(Watchdog)) throw new InvalidOperationException("the held Job-empty wait was never released");
                    return new NativeContainmentEnd(ContainmentEndStatus.Empty, null, 0, ScriptedProcessHost.StartOf);
                };
                RetireOwnedResult full = null;
                Exception retireFault = null;
                var retiring = new Thread(() =>
                {
                    try { full = o.Processes.Retire(new RetireOwnedRequest(o.Scope, o.Cut()), CancellationToken.None); }
                    catch (Exception failure) { retireFault = failure; }
                }) { IsBackground = true };
                retiring.Start();
                bool answeredDuringHold, joined;
                try
                {
                    Assert.True(entered.Wait(Watchdog), "the cleanup never reached the Job-empty wait");
                    answeredDuringHold = retiring.Join(TimeSpan.FromMilliseconds(300));
                }
                finally
                {
                    release.Set();
                    joined = retiring.Join(Watchdog);
                }

                Assert.False(answeredDuringHold, "a Retire without the ending flag answered at the accepted stop");
                Assert.True(joined, "the full Retire never answered");
                Assert.Null(retireFault);
                Assert.Equal(RetireOwnedStatus.Retired, full.Status);
                Assert.False(full.StopAccepted);
            }
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
        }

        [Fact]
        public void Retire_EndingCaller_ARefusedJobStop_GrantsNothing_AndTheWaitRunsToTheFirstAttempt() { RefusedStop(false); }

        [Fact]
        public void Retire_EndingCaller_AThrowingJobStop_GrantsNothing_AndTheWaitRunsToTheFirstAttempt() { RefusedStop(true); }

        private void RefusedStop(bool throws)
        {
            var o = _case.Controlled();
            o.LaunchContainedNow();
            o.Host.OnRequestContainmentStop = (job, cut, token) =>
            {
                if (throws) throw new InvalidOperationException("the scripted stop request faulted");
                return false;
            };
            o.Host.OnTerminateContainment = (job, cut, token) => new NativeContainmentEnd(ContainmentEndStatus.Expired, null, 0, ScriptedProcessHost.StartOf);
            o.Host.OnAwaitExit = (process, cut, token) => ScriptedProcessHost.StillRunning();

            RetireOwnedResult owed = BoundedCall.Within(() => o.Processes.Retire(new RetireOwnedRequest(o.Scope, o.Cut(), true), CancellationToken.None), "the ending Retire after a refused stop");

            Assert.Equal(RetireOwnedStatus.Owed, owed.Status);
            Assert.False(owed.StopAccepted);
            Assert.False(o.Composed.Registry.ReadRetirement(o.Scope).StopAccepted);
            Assert.True(o.Host.Count("TerminateContainment") >= 1, "the refused stop skipped the Job-empty wait");
            o.Host.OnRequestContainmentStop = null;
            o.Host.OnTerminateContainment = null;
            o.Host.OnAwaitExit = null;
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Single(o.Host.ReleasedJobs);
        }

        [Fact]
        public void Retire_EndingCaller_LapsedOrWithdrawn_AnswersWithoutStopAccepted_ThoughTheLedgerHoldsIt()
        {
            var o = _case.Controlled();
            o.LaunchContainedNow();
            o.Host.OnTerminateContainment = (job, cut, token) => new NativeContainmentEnd(ContainmentEndStatus.Expired, null, 0, ScriptedProcessHost.StartOf);
            o.Host.OnAwaitExit = (process, cut, token) => ScriptedProcessHost.StillRunning();
            BoundedCall.Within(() => o.Processes.Retire(new RetireOwnedRequest(o.Scope, o.Cut(), true), CancellationToken.None), "the first ending Retire");
            Assert.True(o.Composed.Registry.ReadRetirement(o.Scope).StopAccepted, "the ledger never latched the accepted stop");
            MonotonicCut lapsed = o.Cut();
            o.Lapse();

            RetireOwnedResult expired = BoundedCall.Within(() => o.Processes.Retire(new RetireOwnedRequest(o.Scope, lapsed, true), CancellationToken.None), "the lapsed ending Retire");
            RetireOwnedResult cancelled;
            using (var withdrawal = new CancellationTokenSource())
            {
                withdrawal.Cancel();
                cancelled = BoundedCall.Within(() => o.Processes.Retire(new RetireOwnedRequest(o.Scope, o.Cut(), true), withdrawal.Token), "the withdrawn ending Retire");
            }

            Assert.Equal(RetireOwnedStatus.Expired, expired.Status);
            Assert.False(expired.StopAccepted);
            Assert.Equal(RetireOwnedStatus.Cancelled, cancelled.Status);
            Assert.False(cancelled.StopAccepted);
            o.Host.OnTerminateContainment = null;
            o.Host.OnAwaitExit = null;
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
        }

        [Fact]
        public void Retire_WhileACreateIsHeld_StillStopsTheKnownMember_AndAnswersOwedForThePendingAcquisition()
        {
            var o = _case.Controlled();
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
                Assert.Equal(LaunchStatus.Refused, late.Status);
                Assert.Equal(OwnedRefusal.RetiredScope, late.Refusal);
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
            var composed = _case.Compose(recorder, TimeProvider.System);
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

        public void Dispose() { _case.EndCase(ReleaseChildren); }

        private void ReleaseChildren()
        {
            var problems = new List<Exception>();
            foreach (OwnedChildSetup child in _children) OwnedProcessCase.CleanupStep(problems, child.Dispose);
            if (problems.Count > 0) throw new AggregateException("cleanup refused", problems);
        }

        private static void AwaitReleased(ControlledOwnedProcesses o, int count)
        {
            var waited = Stopwatch.StartNew();
            while (o.Host.Released.Count < count && waited.Elapsed < Watchdog) Thread.Sleep(20);
            Assert.True(o.Host.Released.Count >= count, "the requested cleanup released " + o.Host.Released.Count + " of " + count + " without another call");
        }

        private static bool Until(Func<bool> condition)
        {
            var waited = Stopwatch.StartNew();
            while (!condition() && waited.Elapsed < Watchdog) Thread.Sleep(5);
            return condition();
        }

        private static MonotonicCut Live()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30));
        }
    }
}
