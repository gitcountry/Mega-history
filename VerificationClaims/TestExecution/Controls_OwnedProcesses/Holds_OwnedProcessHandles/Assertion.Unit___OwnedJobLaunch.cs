//◆ Scope: Checks one Job per scope, observed membership and retirement of actual or scripted launches.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;
using Microsoft.Win32.SafeHandles;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    //◆ Scope:        The scripted cases' Jobs and pins are inert (ScriptedProcessHost): they prove ownership order and
    //◆               honest answers, not OS behaviour; the real cases run the actual NativeProcessHost under the
    //◆               composed unit. A held native call is released by its case under this test's real-time watchdog.
    public sealed class OwnedJobLaunchUnitTest : System.IDisposable
    {
        private readonly OwnedProcessCase _case = new OwnedProcessCase();

        private const int KillExitCode = 137;
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(15);
        private readonly List<ChildRoot> _roots = new List<ChildRoot>();
        private readonly List<ComposedOwnedProcesses> _composed = new List<ComposedOwnedProcesses>();
        private readonly List<OwnedScope> _scopes = new List<OwnedScope>();
        private readonly List<SafeWaitHandle> _watched = new List<SafeWaitHandle>();
        private static readonly string[] StopCalls = { "RequestContainmentStop", "RequestKill", "TerminateContainment", "ReleaseContainment", "AwaitExit" };

        [Fact]
        public void Launch_OwnedJob_CreatesTheRootInItsOwnJob_AndAdmitsItAsAnOrdinaryExactMember()
        {
            var o = _case.Controlled();

            LaunchResult launched = o.LaunchContainedNow();

            Assert.Equal(LaunchStatus.Launched, launched.Status);
            Assert.Equal(1, o.Host.Count("CreateContained"));
            Assert.Equal(0, o.Host.Count("Create"));
            Assert.True(ControlledOwnedProcesses.Same(launched.Process, o.Processes.ReadMembers(o.Scope).Members.Single()));
            ContainedMembersResult observed = o.Observe();
            Assert.Equal(ContainedMembersStatus.Observed, observed.Status);
            Assert.Equal(ContainedMembersCoverage.Partial, observed.Coverage);
            Assert.Equal(OwnedRefusal.None, observed.Refusal);
            Assert.Equal(Disposition.Observed, observed.ObservedAt.UtcDisposition);
            Assert.True(ControlledOwnedProcesses.Same(launched.Process, observed.Members.Single()));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Try the duplicate while the first Job is pending and again after it is owned.
        //◇   Because:    The second OwnedJob launch is tried both while the first is still being created (never
        //◇               AcquisitionBusy) and after it is owned; an ordinary None launch into the same scope is the
        //◇               control.
        [Fact]
        public void Launch_ASecondOwnedJob_IsRefusedInvalid_BeforeAnyCreation_WhetherTheFirstIsPendingOrOwned()
        {
            var o = _case.Controlled();
            using (var entered = new ManualResetEventSlim(false))
            using (var release = new ManualResetEventSlim(false))
            {
                o.Host.OnCreateContained = (spec, cut, token) =>
                {
                    entered.Set();
                    if (!release.Wait(Watchdog)) throw new InvalidOperationException("the held CreateContained was never released");
                    return ScriptedProcessHost.Contained(ScriptedProcessHost.NewJob(), o.Host.NewProcess());
                };
                LaunchResult first = null, whilePending = null;
                Exception launchFault = null;
                var launching = new Thread(() =>
                {
                    try { first = o.Unbounded.Launch(o.Launch(new MonotonicCut(o.Clock.GetTimestamp(), TimeSpan.FromHours(1)), ProcessContainment.OwnedJob), CancellationToken.None); }
                    catch (Exception failure) { launchFault = failure; }
                }) { IsBackground = true };
                launching.Start();
                bool joined;
                try
                {
                    Assert.True(entered.Wait(Watchdog), "the first CreateContained never started");

                    whilePending = o.LaunchContainedNow();
                }
                finally
                {
                    release.Set();
                    joined = launching.Join(Watchdog);
                }

                Assert.True(joined, "the first OwnedJob launch never answered");
                Assert.Null(launchFault);
                Assert.Equal(LaunchStatus.Refused, whilePending.Status);
                Assert.Equal(OwnedRefusal.Invalid, whilePending.Refusal);
                Assert.Equal(LaunchStatus.Launched, first.Status);
            }
            o.Host.OnCreateContained = null;

            LaunchResult whileOwned = o.LaunchContainedNow();

            Assert.Equal(LaunchStatus.Refused, whileOwned.Status);
            Assert.Equal(OwnedRefusal.Invalid, whileOwned.Refusal);
            Assert.Equal(1, o.Host.Count("CreateContained"));
            Assert.Equal(LaunchStatus.Launched, o.LaunchNow().Status);
            Assert.Equal(1, o.Host.Count("Create"));
        }

        [Fact]
        public void Launch_AnUnknownContainmentOrAnOwnedJobIntoARetiredScope_IsRefusedWithNothingCreated()
        {
            var o = _case.Controlled();

            LaunchResult unknown = o.Processes.Launch(o.Launch(o.Cut(), (ProcessContainment)7), CancellationToken.None);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
            LaunchResult retired = o.LaunchContainedNow();

            Assert.Equal(LaunchStatus.Refused, unknown.Status);
            Assert.Equal(OwnedRefusal.Invalid, unknown.Refusal);
            Assert.Equal(LaunchStatus.Refused, retired.Status);
            Assert.Equal(OwnedRefusal.RetiredScope, retired.Refusal);
            Assert.Equal(0, o.Host.Count("CreateContained"));
            Assert.Equal(0, o.Host.Count("Create"));
        }

        [Fact]
        public void ObserveContainedMembers_WithNoOwnedJobLaunch_IsNoContainment_AndANoneLaunchIsNeverAJobMember()
        {
            var o = _case.Controlled();
            LaunchResult ordinary = o.LaunchNow();

            ContainedMembersResult observed = o.Observe();

            Assert.Equal(ContainedMembersStatus.NoContainment, observed.Status);
            Assert.Empty(observed.Members);
            Assert.Equal(ContainedMembersCoverage.Unknown, observed.Coverage);
            Assert.Equal(Disposition.Unavailable, observed.ObservedAt.UtcDisposition);
            Assert.Equal(0, o.Host.Count("ObserveMembers"));
            Assert.True(ControlledOwnedProcesses.Same(ordinary.Process, o.Processes.ReadMembers(o.Scope).Members.Single()));
        }

        [Fact]
        public void ObserveContainedMembers_AfterAFailedOrFaultedOwnedJobLaunch_IsUnknown_NeverNoContainment()
        {
            var o = _case.Controlled();
            o.Host.OnCreateContained = (spec, cut, token) => new NativeContainedLaunch(NativeLaunchStatus.Failed, null, null, 50);

            LaunchResult failed = o.LaunchContainedNow();
            ContainedMembersResult afterFailure = o.Observe();
            o.Host.OnCreateContained = (spec, cut, token) => { throw new InvalidOperationException("contained port fault"); };
            InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(() => o.LaunchContainedNow());
            ContainedMembersResult afterFault = o.Observe();

            Assert.Equal(LaunchStatus.Failed, failed.Status);
            Assert.Equal(50, failed.Win32Error);
            Assert.Equal(ContainedMembersStatus.Unknown, afterFailure.Status);
            Assert.Equal("contained port fault", thrown.Message);
            Assert.Equal(ContainedMembersStatus.Unknown, afterFault.Status);
            Assert.Equal(0, o.Host.Count("ObserveMembers"));
            o.Host.OnCreateContained = null;
            Assert.Equal(LaunchStatus.Launched, o.LaunchContainedNow().Status);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
        }

        [Fact]
        public void ObserveContainedMembers_WhileTheOwnedJobLaunchIsPending_IsUnknown_WithNoRound()
        {
            var o = _case.Controlled();
            using (var entered = new ManualResetEventSlim(false))
            using (var release = new ManualResetEventSlim(false))
            {
                o.Host.OnCreateContained = (spec, cut, token) =>
                {
                    entered.Set();
                    if (!release.Wait(Watchdog)) throw new InvalidOperationException("the held CreateContained was never released");
                    return ScriptedProcessHost.Contained(ScriptedProcessHost.NewJob(), o.Host.NewProcess());
                };
                LaunchResult launched = null;
                ContainedMembersResult pending = null;
                Exception launchFault = null;
                var launching = new Thread(() =>
                {
                    try { launched = o.Unbounded.Launch(o.Launch(new MonotonicCut(o.Clock.GetTimestamp(), TimeSpan.FromHours(1)), ProcessContainment.OwnedJob), CancellationToken.None); }
                    catch (Exception failure) { launchFault = failure; }
                }) { IsBackground = true };
                launching.Start();
                bool joined;
                try
                {
                    Assert.True(entered.Wait(Watchdog), "the CreateContained never started");

                    pending = o.Observe();
                }
                finally
                {
                    release.Set();
                    joined = launching.Join(Watchdog);
                }

                Assert.True(joined, "the OwnedJob launch never answered");
                Assert.Null(launchFault);
                Assert.Equal(ContainedMembersStatus.Unknown, pending.Status);
                Assert.Empty(pending.Members);
                Assert.Equal(LaunchStatus.Launched, launched.Status);
            }
            Assert.Equal(0, o.Host.Count("ObserveMembers"));
        }

        [Fact]
        public void ObserveContainedMembers_ANewJobMemberInTime_IsAdmittedAsAnOrdinaryExactMember()
        {
            var o = _case.Controlled();
            LaunchResult root = o.LaunchContainedNow();
            PinnedProcess member = o.Host.NewProcess();
            ImmutableArray<PinnedProcess> heldFirst = default(ImmutableArray<PinnedProcess>);
            o.Host.OnObserveMembers = (job, held, cut, token) =>
            {
                heldFirst = held;
                return ScriptedProcessHost.Membership(NativeMembershipStatus.Observed, held, ImmutableArray.Create(member), MembershipCoverage.Partial);
            };

            ContainedMembersResult observed = o.Observe();

            Assert.Equal(ContainedMembersStatus.Observed, observed.Status);
            Assert.Equal(root.Process.Pid, heldFirst.Single().Pid);
            Assert.Equal(2, observed.Members.Length);
            Assert.Contains(observed.Members, reference => ControlledOwnedProcesses.Same(reference, ControlledOwnedProcesses.Reference(member, o.Scope)));
            Assert.Contains(o.Processes.ReadMembers(o.Scope).Members, reference => ControlledOwnedProcesses.Same(reference, ControlledOwnedProcesses.Reference(member, o.Scope)));
            ImmutableArray<PinnedProcess> heldAgain = default(ImmutableArray<PinnedProcess>);
            o.Host.OnObserveMembers = (job, held, cut, token) =>
            {
                heldAgain = held;
                return ScriptedProcessHost.Membership(NativeMembershipStatus.Observed, held, ImmutableArray<PinnedProcess>.Empty, MembershipCoverage.Partial);
            };
            Assert.Equal(2, o.Observe().Members.Length);
            Assert.Equal(2, heldAgain.Length);
        }

        [Fact]
        public void ObserveContainedMembers_ARoundThatOutlivesItsCut_KeepsItsNewPinOwned_NeverAdmitsIt_AndStopsNothing()
        {
            var o = _case.Controlled();
            LaunchResult root = o.LaunchContainedNow();
            PinnedProcess late = o.Host.NewProcess();
            o.Host.OnObserveMembers = (job, held, cut, token) =>
            {
                o.Lapse();
                return ScriptedProcessHost.Membership(NativeMembershipStatus.Expired, held, ImmutableArray.Create(late), MembershipCoverage.Unknown);
            };

            ContainedMembersResult expired = o.Observe();

            Assert.Equal(ContainedMembersStatus.Expired, expired.Status);
            Assert.Equal(ContainedMembersCoverage.Unknown, expired.Coverage);
            Assert.True(ControlledOwnedProcesses.Same(root.Process, expired.Members.Single()));
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.DoesNotContain(o.Processes.ReadMembers(o.Scope).Members, reference => reference.Pid == late.Pid);
            foreach (string stop in StopCalls) Assert.Equal(0, o.Host.Count(stop));
            Assert.Empty(o.Host.Released);

            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);

            Assert.Equal(1, o.Host.Count("RequestContainmentStop"));
            Assert.Single(o.Host.ReleasedJobs);
            Assert.Equal(1, o.Host.Count("Release", late.Pid));
            Assert.Equal(1, o.Host.Count("Release", root.Process.Pid));
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
        }

        [Fact]
        public void ObserveContainedMembers_WhileAnotherRoundHoldsTheJob_IsRefusedAcquisitionBusy()
        {
            var o = _case.Controlled();
            o.LaunchContainedNow();
            using (var entered = new ManualResetEventSlim(false))
            using (var release = new ManualResetEventSlim(false))
            {
                o.Host.OnObserveMembers = (job, held, cut, token) =>
                {
                    entered.Set();
                    if (!release.Wait(Watchdog)) throw new InvalidOperationException("the held round was never released");
                    return ScriptedProcessHost.Membership(NativeMembershipStatus.Observed, held, ImmutableArray<PinnedProcess>.Empty, MembershipCoverage.Partial);
                };
                ContainedMembersResult first = null, busy = null;
                Exception observeFault = null;
                var observing = new Thread(() =>
                {
                    try { first = o.Unbounded.ObserveContainedMembers(o.Scope, new MonotonicCut(o.Clock.GetTimestamp(), TimeSpan.FromHours(1)), CancellationToken.None); }
                    catch (Exception failure) { observeFault = failure; }
                }) { IsBackground = true };
                observing.Start();
                bool joined;
                try
                {
                    Assert.True(entered.Wait(Watchdog), "the first round never started");

                    busy = o.Observe();
                }
                finally
                {
                    release.Set();
                    joined = observing.Join(Watchdog);
                }

                Assert.True(joined, "the first round never answered");
                Assert.Null(observeFault);
                Assert.Equal(ContainedMembersStatus.Refused, busy.Status);
                Assert.Equal(OwnedRefusal.AcquisitionBusy, busy.Refusal);
                Assert.Equal(ContainedMembersStatus.Observed, first.Status);
            }
            Assert.Equal(1, o.Host.Count("ObserveMembers"));
        }

        [Fact]
        public void Retire_WhileARoundHoldsTheJob_StillRequestsItsStop_AndReleasesItOnlyAfterTheRoundReturns()
        {
            var o = _case.Controlled();
            LaunchResult root = o.LaunchContainedNow();
            using (var entered = new ManualResetEventSlim(false))
            using (var release = new ManualResetEventSlim(false))
            {
                o.Host.OnObserveMembers = (job, held, cut, token) =>
                {
                    entered.Set();
                    if (!release.Wait(Watchdog)) throw new InvalidOperationException("the held round was never released");
                    return ScriptedProcessHost.Membership(NativeMembershipStatus.Observed, held, ImmutableArray<PinnedProcess>.Empty, MembershipCoverage.Partial);
                };
                ContainedMembersResult round = null;
                RetireOwnedResult owed = null;
                int stopsDuringHold = 0, releasesDuringHold = 0;
                Exception observeFault = null;
                var observing = new Thread(() =>
                {
                    try { round = o.Unbounded.ObserveContainedMembers(o.Scope, new MonotonicCut(o.Clock.GetTimestamp(), TimeSpan.FromHours(1)), CancellationToken.None); }
                    catch (Exception failure) { observeFault = failure; }
                }) { IsBackground = true };
                observing.Start();
                bool joined;
                try
                {
                    Assert.True(entered.Wait(Watchdog), "the round never started");

                    owed = o.Retire();
                    stopsDuringHold = o.Host.Count("RequestContainmentStop");
                    releasesDuringHold = o.Host.ReleasedJobs.Count;
                }
                finally
                {
                    release.Set();
                    joined = observing.Join(Watchdog);
                }

                Assert.True(joined, "the round never answered");
                Assert.Null(observeFault);
                Assert.Equal(RetireOwnedStatus.Owed, owed.Status);
                Assert.True(stopsDuringHold >= 1, "no stop of the lent Job was requested while the round held it");
                Assert.Equal(0, releasesDuringHold);
                Assert.Equal(root.Process.Pid, o.Host.Released.Single().Pid);
            }
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Single(o.Host.ReleasedJobs);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
        }

        [Fact]
        public void Retire_AnOwnedJob_RequestsEveryStopBeforeAnyWait_AndReleasesTheJobOnlyAfterItWasReadEmpty()
        {
            var o = _case.Controlled();
            o.LaunchNow();
            o.LaunchContainedNow();
            PinnedProcess member = o.Host.NewProcess();
            o.Host.OnObserveMembers = (job, held, cut, token) => ScriptedProcessHost.Membership(NativeMembershipStatus.Observed, held, ImmutableArray.Create(member), MembershipCoverage.Partial);
            Assert.Equal(ContainedMembersStatus.Observed, o.Observe().Status);

            RetireOwnedResult retired = o.Retire();

            Assert.Equal(RetireOwnedStatus.Retired, retired.Status);
            string[] stops = o.Host.Calls.Select(call => call.Name).Where(name => StopCalls.Contains(name)).ToArray();
            Assert.Equal(new[] { "RequestContainmentStop", "RequestKill", "RequestKill", "RequestKill", "TerminateContainment", "ReleaseContainment", "AwaitExit", "AwaitExit", "AwaitExit" }, stops);
            Assert.Equal(3, o.Host.Released.Count);
            Assert.Single(o.Host.ReleasedJobs);
            ContainedMembersResult closed = o.Observe();
            Assert.Equal(ContainedMembersStatus.Refused, closed.Status);
            Assert.Equal(OwnedRefusal.RetiredScope, closed.Refusal);
            Assert.Equal(OwnedRefusal.RetiredScope, o.LaunchContainedNow().Refusal);
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
        }

        [Fact]
        public void Retire_EndingCaller_WhileARoundHoldsTheJob_AnAcceptedLentStopEndsTheWaitWithStopAccepted() { LentStop(true); }

        [Fact]
        public void Retire_EndingCaller_WhileARoundHoldsTheJob_ARefusedLentStopGrantsNothing() { LentStop(false); }

        private void LentStop(bool accepted)
        {
            var o = _case.Controlled();
            LaunchResult root = o.LaunchContainedNow();
            o.Host.OnRequestContainmentStop = (job, cut, token) => accepted;
            using (var entered = new ManualResetEventSlim(false))
            using (var release = new ManualResetEventSlim(false))
            {
                o.Host.OnObserveMembers = (job, held, cut, token) =>
                {
                    entered.Set();
                    if (!release.Wait(Watchdog)) throw new InvalidOperationException("the held round was never released");
                    return ScriptedProcessHost.Membership(NativeMembershipStatus.Observed, held, ImmutableArray<PinnedProcess>.Empty, MembershipCoverage.Partial);
                };
                ContainedMembersResult round = null;
                RetireOwnedResult owed = null;
                int jobsReleasedDuringHold = 0;
                Exception observeFault = null;
                var observing = new Thread(() =>
                {
                    try { round = o.Unbounded.ObserveContainedMembers(o.Scope, new MonotonicCut(o.Clock.GetTimestamp(), TimeSpan.FromHours(1)), CancellationToken.None); }
                    catch (Exception failure) { observeFault = failure; }
                }) { IsBackground = true };
                observing.Start();
                bool joined;
                try
                {
                    Assert.True(entered.Wait(Watchdog), "the round never started");

                    owed = BoundedCall.Within(() => o.Processes.Retire(new RetireOwnedRequest(o.Scope, o.Cut(), true), CancellationToken.None), "the ending Retire during the held round");
                    jobsReleasedDuringHold = o.Host.ReleasedJobs.Count;
                }
                finally
                {
                    release.Set();
                    joined = observing.Join(Watchdog);
                }

                Assert.True(joined, "the round never answered");
                Assert.Null(observeFault);
                Assert.Equal(RetireOwnedStatus.Owed, owed.Status);
                Assert.Equal(accepted, owed.StopAccepted);
                Assert.Equal(0, jobsReleasedDuringHold);
            }
            o.Host.OnRequestContainmentStop = null;
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Single(o.Host.ReleasedJobs);
            Assert.Equal(root.Process.Pid, o.Host.Released.Single().Pid);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
        }

        [Fact]
        public void Retire_AHeldJobsTrueStopReturnedAfterTheAttemptCut_IsKeptForALaterInCutCaller_AndGrantsTheLapsedCallerNothing() { LateStop(false); }

        [Fact]
        public void Retire_ALentJobsTrueStopReturnedAfterTheAttemptCut_IsKeptForALaterInCutCaller_AndGrantsTheLapsedCallerNothing() { LateStop(true); }

        private const int NoStep = 0, EndBeforeSubmission = 1, LateTrueAnswer = 2;

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Script the stop like the native host: an ended cut submits nothing and answers false. One
        //◇               armed step moves the clock 6 s before that check, past the 5 s attempt cut only. The other
        //◇               moves it 11 s after the check, past the ending caller's 10 s cut too, then answers true. It
        //◇               moves the clock only once that caller is parked in its wait, so the caller reads its answer
        //◇               only after the receipt was latched. Every unarmed submission is refused, and the exit hold
        //◇               keeps the Job and pin owed.
        //◇   Because:    The late true answer is then the only receipt. The lapsed caller must gain nothing from
        //◇               it, a later in-cut caller on the exact scope must read it, and full retirement must stay owed
        //◇               until the hold ends. Both publication paths share this control.
        private void LateStop(bool lent)
        {
            var o = _case.Controlled();
            LaunchResult root = o.LaunchContainedNow();
            int armed = NoStep, unsubmitted = 0, exitHeld = 1, callerParked = 0;
            Thread lapsingCaller = null;
            o.Host.OnRequestContainmentStop = (job, cut, token) =>
            {
                int step = Interlocked.Exchange(ref armed, NoStep);
                if (step == EndBeforeSubmission) o.Clock.Advance(TimeSpan.FromSeconds(6));
                if (cut.End(o.Clock.GetElapsedTime(cut.EntryTimestamp), token.IsCancellationRequested) != CutEnd.None)
                {
                    Interlocked.Increment(ref unsubmitted);
                    return false;
                }
                if (step != LateTrueAnswer) return false;
                var waited = Stopwatch.StartNew();
                while (!Waiting(Volatile.Read(ref lapsingCaller)) && waited.Elapsed < Watchdog) Thread.Sleep(1);
                Volatile.Write(ref callerParked, Waiting(Volatile.Read(ref lapsingCaller)) ? 1 : 0);
                o.Lapse();
                return true;
            };
            o.Host.OnTerminateContainment = (job, cut, token) => new NativeContainmentEnd(
                Volatile.Read(ref exitHeld) == 1 ? ContainmentEndStatus.Expired : ContainmentEndStatus.Empty, null, 0, ScriptedProcessHost.StartOf);
            o.Host.OnAwaitExit = (process, cut, token) => Volatile.Read(ref exitHeld) == 1 ? ScriptedProcessHost.StillRunning() : ScriptedProcessHost.Exited();
            using (var entered = new ManualResetEventSlim(false))
            using (var release = new ManualResetEventSlim(false))
            {
                Thread observing = null;
                Thread retiring = null;
                Exception observeFault = null, lapsedFault = null;
                var failures = new List<Exception>();
                if (lent)
                {
                    o.Host.OnObserveMembers = (job, held, cut, token) =>
                    {
                        entered.Set();
                        if (!release.Wait(Watchdog)) throw new InvalidOperationException("the held round was never released");
                        return ScriptedProcessHost.Membership(NativeMembershipStatus.Observed, held, ImmutableArray<PinnedProcess>.Empty, MembershipCoverage.Partial);
                    };
                    observing = new Thread(() =>
                    {
                        try { o.Unbounded.ObserveContainedMembers(o.Scope, new MonotonicCut(o.Clock.GetTimestamp(), TimeSpan.FromHours(1)), CancellationToken.None); }
                        catch (Exception failure) { observeFault = failure; }
                    }) { IsBackground = true };
                    observing.Start();
                }
                try
                {
                    if (lent) Assert.True(entered.Wait(Watchdog), "the round never started");
                    Volatile.Write(ref armed, EndBeforeSubmission);
                    RetireOwnedResult beforeSubmission = BoundedCall.Within(() => o.Processes.Retire(new RetireOwnedRequest(o.Scope, o.Cut(), true), CancellationToken.None), "the ending Retire whose attempt cut ended before submission");
                    Assert.Equal(RetireOwnedStatus.Owed, beforeSubmission.Status);
                    Assert.False(beforeSubmission.StopAccepted, "a stop whose attempt cut ended before submission was accepted");
                    Assert.Equal(1, Volatile.Read(ref unsubmitted));
                    Assert.False(o.Composed.Registry.ReadRetirement(o.Scope).StopAccepted, "an unsubmitted stop latched a receipt");

                    MonotonicCut lapsing = o.Cut();
                    RetireOwnedResult lapsed = null;
                    retiring = new Thread(() =>
                    {
                        try { lapsed = o.Unbounded.Retire(new RetireOwnedRequest(o.Scope, lapsing, true), CancellationToken.None); }
                        catch (Exception failure) { lapsedFault = failure; }
                    }) { IsBackground = true };
                    Volatile.Write(ref lapsingCaller, retiring);
                    Volatile.Write(ref armed, LateTrueAnswer);
                    retiring.Start();
                    Assert.True(retiring.Join(Watchdog), "the ending Retire whose cut lapsed during the late stop never answered");
                    Assert.Equal(1, Volatile.Read(ref callerParked));
                    Assert.Null(lapsedFault);
                    Assert.Equal(RetireOwnedStatus.Expired, lapsed.Status);
                    Assert.False(lapsed.StopAccepted, "the caller whose own cut lapsed received the late receipt");

                    RetireOwnedResult later = BoundedCall.Within(() => o.Processes.Retire(new RetireOwnedRequest(o.Scope, o.Cut(), true), CancellationToken.None), "the later in-cut ending Retire");
                    Assert.Equal(RetireOwnedStatus.Owed, later.Status);
                    Assert.True(later.StopAccepted, "the true stop answer returned after the attempt cut was not kept");
                    Assert.True(ControlledOwnedProcesses.Same(root.Process, later.StillOwned.Single()));
                    Assert.False(o.Composed.Registry.ReadRetirement(new OwnedScope("exec-2", OwnedScopeKind.Execution)).StopAccepted);

                    RetireOwnedResult full = BoundedCall.Within(() => o.Processes.Retire(new RetireOwnedRequest(o.Scope, o.Cut()), CancellationToken.None), "the full Retire while the exit hold acts");
                    Assert.Equal(RetireOwnedStatus.Owed, full.Status);
                    Assert.True(ControlledOwnedProcesses.Same(root.Process, full.StillOwned.Single()));
                    Assert.Empty(o.Host.ReleasedJobs);
                    Assert.Empty(o.Host.Released);
                }
                catch (Exception error) { failures.Add(error); }
                finally
                {
                    release.Set();
                    Volatile.Write(ref exitHeld, 0);
                    o.Host.OnRequestContainmentStop = null;
                    try
                    {
                        if (observing != null)
                            Assert.True(observing.Join(Watchdog), "the round never answered");
                        if (observeFault != null) failures.Add(observeFault);
                    }
                    catch (Exception error) { failures.Add(error); }
                    try
                    {
                        if (retiring != null)
                            Assert.True(retiring.Join(Watchdog), "the retiring caller did not join");
                        if (lapsedFault != null) failures.Add(lapsedFault);
                    }
                    catch (Exception error) { failures.Add(error); }
                }
                if (failures.Count == 1)
                    System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failures[0]).Throw();
                if (failures.Count > 1) throw new AggregateException(failures);
            }
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Single(o.Host.ReleasedJobs);
            Assert.Equal(root.Process.Pid, o.Host.Released.Single().Pid);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
        }

        //◆ Invariant:    The caller thread is blocked, which in this case means parked in its settlement wait: the
        //◆               cleanup activity holds no lock the caller needs while the scripted stop runs.
        private static bool Waiting(Thread caller)
        {
            return caller != null && (caller.ThreadState & System.Threading.ThreadState.WaitSleepJoin) != 0;
        }

        [Fact]
        public void Retire_EndingCaller_APinOutsideTheJobSeenExited_IsReleasedBeforeTheJobEmptyWait_AndTheWaitEndsAtTheAcceptedStop()
        {
            var o = _case.Controlled();
            LaunchResult root = o.LaunchContainedNow();
            LaunchResult driver = o.LaunchNow();
            o.Host.OnObserveExit = (process, cut, token) => process.Pid == driver.Process.Pid ? ScriptedProcessHost.Exited() : ScriptedProcessHost.StillRunning();
            using (var release = new ManualResetEventSlim(false))
            {
                o.Host.OnTerminateContainment = (job, cut, token) =>
                {
                    if (!release.Wait(Watchdog)) throw new InvalidOperationException("the held Job-empty wait was never released");
                    return new NativeContainmentEnd(ContainmentEndStatus.Empty, null, 0, ScriptedProcessHost.StartOf);
                };
                RetireOwnedResult early;
                PinnedProcess[] releasedDuringHold;
                try
                {
                    early = BoundedCall.Within(() => o.Processes.Retire(new RetireOwnedRequest(o.Scope, o.Cut(), true), CancellationToken.None), "the ending Retire during the held Job-empty wait", TimeSpan.FromSeconds(5));
                    releasedDuringHold = o.Host.Released.ToArray();
                }
                finally
                {
                    release.Set();
                }

                Assert.Equal(RetireOwnedStatus.Owed, early.Status);
                Assert.True(early.StopAccepted, "the exited outside pin's release did not leave only Job members");
                Assert.True(ControlledOwnedProcesses.Same(root.Process, early.StillOwned.Single()));
                Assert.Equal(driver.Process.Pid, releasedDuringHold.Single().Pid);
                Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            }
            string[] order = o.Host.Calls.Select(call => call.Name + ":" + call.Pid).ToArray();
            Assert.True(Array.IndexOf(order, "Release:" + driver.Process.Pid) < Array.IndexOf(order, "TerminateContainment:0"), "the outside pin was released after the Job-empty wait");
            Assert.Equal(0, o.Host.Count("AwaitExit", driver.Process.Pid));
            Assert.Single(o.Host.ReleasedJobs);
            Assert.Equal(2, o.Host.Released.Count);
        }

        [Fact]
        public void Retire_EndingCaller_APinOutsideTheJobThatNeverSignals_GrantsNothing_AndTheJobDutyStillRunsInTheSameAttempt()
        {
            var o = _case.Controlled();
            LaunchResult root = o.LaunchContainedNow();
            LaunchResult driver = o.LaunchNow();
            o.Host.OnAwaitExit = (process, cut, token) => process.Pid == driver.Process.Pid ? ScriptedProcessHost.StillRunning() : ScriptedProcessHost.Exited();

            RetireOwnedResult owed = BoundedCall.Within(() => o.Processes.Retire(new RetireOwnedRequest(o.Scope, o.Cut(), true), CancellationToken.None), "the ending Retire with an unsignalled outside pin");

            Assert.Equal(RetireOwnedStatus.Owed, owed.Status);
            Assert.False(owed.StopAccepted);
            Assert.True(ControlledOwnedProcesses.Same(driver.Process, owed.StillOwned.Single()));
            Assert.Single(o.Host.ReleasedJobs);
            Assert.Equal(root.Process.Pid, o.Host.Released.Single().Pid);
            o.Host.OnAwaitExit = null;
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold the await of the Job root, first in pin order, and signal the outside pin just after its
        //◇               first look answered StillRunning, while the stand-in reads the Job empty.
        //◇   Because:    The ending caller can leave while the root is held and the attempt cut is live only if the
        //◇               outside pin is awaited first, after the Job duty, and its release wakes the caller.
        [Fact]
        public void Retire_EndingCaller_AnExitedOutsidePinBehindAHeldJobRoot_IsAwaitedFirst_AndItsReleaseEndsTheWaitInCut()
        {
            var pins = new OrderedPins(_case.Controlled());
            ControlledOwnedProcesses o = pins.O;
            pins.Park(pins.Root);
            pins.SignalAfterLook(pins.Outside);
            try
            {
                RetireOwnedResult answer = BoundedCall.Within(() => o.Processes.Retire(new RetireOwnedRequest(o.Scope, o.Cut(), true), CancellationToken.None), "the ending Retire while the Job root's await is held", TimeSpan.FromSeconds(5));
                ScriptedProcessHost.Call awaited = o.Host.Calls.Single(call => call.Name == "AwaitExit" && call.Pid == pins.Outside);
                Assert.False(awaited.Cut.Lapsed(o.Clock.GetElapsedTime(awaited.Cut.EntryTimestamp)), "the outside pin was awaited past the attempt cut");
                Assert.True(answer.StopAccepted, "the outside pin's release did not end the wait at the accepted stop");
                Assert.Equal(RetireOwnedStatus.Owed, answer.Status);
                Assert.Equal(new[] { pins.Root, pins.Member }, answer.StillOwned.Select(owned => owned.Pid).ToArray());
                Assert.Equal(new[] { pins.Outside }, o.Host.Released.Select(released => released.Pid).ToArray());
            }
            finally
            {
                pins.Free();
            }
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Park the outside pin's await, unsignalled, until the attempt cut has lapsed, and signal the
        //◇               Job member behind it only while it is parked.
        //◇   Because:    The Job duty must already have run when the stuck await parks. The member, which no lapsed
        //◇               await may look at, must be settled by the next attempt's sweep before that await parks again.
        [Fact]
        public void Retire_AnOutsidePinUnsignalledForAWholeAttempt_FollowsTheJobDuty_AndTheNextSweepSettlesASignalledPinBehindIt()
        {
            var pins = new OrderedPins(_case.Controlled());
            ControlledOwnedProcesses o = pins.O;
            pins.Park(pins.Outside);
            Exception fault = null;
            var caller = new Thread(() =>
            {
                try { o.Unbounded.Retire(new RetireOwnedRequest(o.Scope, o.Cut()), CancellationToken.None); }
                catch (Exception failure) { fault = failure; }
            }) { IsBackground = true };
            caller.Start();
            try
            {
                Assert.True(pins.Parked.Wait(Watchdog), "the outside pin's await never parked");
                Assert.Equal(1, o.Host.Count("TerminateContainment"));
                pins.Signal(pins.Member);
                o.Clock.Advance(TimeSpan.FromSeconds(6));
                pins.Go.Release();
                Assert.True(pins.Parked.Wait(Watchdog), "the next attempt never reached the outside pin's await");
                Assert.Equal(new[] { pins.Member }, o.Host.Released.Select(released => released.Pid).ToArray());
            }
            finally
            {
                pins.Free();
            }
            Assert.True(caller.Join(Watchdog), "the explicit Retire never answered");
            Assert.Null(fault);
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
        }

        //◆ Invariant:    The Job root comes first in pin order, a pin outside the Job second and a member admitted by
        //◆               a later round third. A pin reads StillRunning until signalled, and a look or await under a
        //◆               lapsed cut answers Expired without looking, as the native host does. The Job reads empty.
        //◆               Each await of the parked pin releases Parked and waits for Go, until Free signals every pin.
        private sealed class OrderedPins
        {
            private readonly object _gate = new object();
            private readonly HashSet<int> _signalled = new HashSet<int>();
            private int _parked, _signalAfterLook;
            private bool _free;

            internal OrderedPins(ControlledOwnedProcesses processes)
            {
                O = processes;
                Root = O.LaunchContainedNow().Process.Pid;
                Outside = O.LaunchNow().Process.Pid;
                PinnedProcess member = O.Host.NewProcess();
                Member = member.Pid;
                O.Host.OnObserveMembers = (job, held, cut, token) => ScriptedProcessHost.Membership(NativeMembershipStatus.Observed, held, ImmutableArray.Create(member), MembershipCoverage.Partial);
                Assert.Equal(ContainedMembersStatus.Observed, O.Observe().Status);
                O.Host.OnObserveExit = (process, cut, token) => Look(process.Pid, cut);
                O.Host.OnAwaitExit = (process, cut, token) => Await(process.Pid, cut);
            }

            internal ControlledOwnedProcesses O { get; }
            internal int Root { get; }
            internal int Outside { get; }
            internal int Member { get; }
            internal SemaphoreSlim Parked { get; } = new SemaphoreSlim(0);
            internal SemaphoreSlim Go { get; } = new SemaphoreSlim(0);

            internal void Park(int pid) { lock (_gate) _parked = pid; }

            internal void SignalAfterLook(int pid) { lock (_gate) _signalAfterLook = pid; }

            internal void Signal(int pid) { lock (_gate) _signalled.Add(pid); }

            internal void Free()
            {
                lock (_gate)
                {
                    _free = true;
                    _signalled.UnionWith(new[] { Root, Outside, Member });
                }
                Go.Release();
            }

            private NativeExitOutcome Look(int pid, MonotonicCut cut)
            {
                NativeExitOutcome seen = Read(pid, cut);
                lock (_gate)
                {
                    if (pid == _signalAfterLook) _signalled.Add(pid);
                }
                return seen;
            }

            private NativeExitOutcome Await(int pid, MonotonicCut cut)
            {
                bool park;
                lock (_gate) park = pid == _parked && !_free;
                if (park)
                {
                    Parked.Release();
                    if (!Go.Wait(Watchdog)) throw new InvalidOperationException("the parked await was never let go");
                }
                return Read(pid, cut);
            }

            private NativeExitOutcome Read(int pid, MonotonicCut cut)
            {
                if (cut.Lapsed(O.Clock.GetElapsedTime(cut.EntryTimestamp))) return ScriptedProcessHost.Outcome(NativeExitStatus.Expired);
                lock (_gate) return _signalled.Contains(pid) ? ScriptedProcessHost.Exited() : ScriptedProcessHost.StillRunning();
            }
        }

        [Fact]
        public void NoteContainmentStop_LatchesOnlyTheClosedScopesExactOwnedJob_WithNothingPending()
        {
            var o = _case.Controlled();
            ContainmentJob job = ScriptedProcessHost.NewJob();
            o.Host.OnCreateContained = (spec, cut, token) => ScriptedProcessHost.Contained(job, o.Host.NewProcess());
            o.LaunchContainedNow();
            OwnedProcessRegistry registry = o.Composed.Registry;
            var foreign = new OwnedScope("exec-foreign", OwnedScopeKind.Execution);
            var pendingScope = new OwnedScope("exec-pending", OwnedScopeKind.Execution);
            bool duplicate;
            Reservation pending = registry.BeginContainedAcquisition(pendingScope, out duplicate);
            ImmutableArray<PinnedProcess> claims = ImmutableArray<PinnedProcess>.Empty;
            try
            {
                Assert.NotNull(pending);
                registry.ClaimRetirement(pendingScope);

                Assert.False(registry.NoteContainmentStop(o.Scope, job), "a stop latched while admission was open");
                claims = registry.ClaimRetirement(o.Scope);
                Assert.False(registry.NoteContainmentStop(foreign, job), "a foreign scope latched the Job's stop");
                Assert.False(registry.NoteContainmentStop(o.Scope, ScriptedProcessHost.NewJob()), "another Job latched the scope's stop");
                Assert.False(registry.NoteContainmentStop(pendingScope, job), "a pending containment latched a stop");
                Assert.False(registry.ReadRetirement(o.Scope).StopAccepted);
                Assert.True(registry.NoteContainmentStop(o.Scope, job));
                Assert.False(registry.NoteContainmentStop(o.Scope, job), "a second note claimed to set the latch");
                Assert.True(registry.ReadRetirement(o.Scope).StopAccepted);
                Assert.False(registry.ReadRetirement(pendingScope).StopAccepted);
                Assert.False(registry.ReadRetirement(foreign).StopAccepted);
            }
            finally
            {
                //◆ Invariant:    No creation was submitted for pending. Return pin claims without claiming release;
                //◆               the composed owner still owes their observed retirement.
                if (pending != null) registry.SettleContained(pending, null, null);
                foreach (PinnedProcess pin in claims) registry.FinishRetirement(pin, false);
            }
        }

        [Fact]
        public void ReadRetirement_AnAcceptedStop_IsStopAcceptedOnlyOnceEveryRemainingEntryIsAnUnpendingJobPin()
        {
            var o = _case.Controlled();
            ContainmentJob job = ScriptedProcessHost.NewJob();
            PinnedProcess rootPin = o.Host.NewProcess();
            o.Host.OnCreateContained = (spec, cut, token) => ScriptedProcessHost.Contained(job, rootPin);
            o.LaunchContainedNow();
            LaunchResult outside = o.LaunchNow();
            OwnedProcessRegistry registry = o.Composed.Registry;
            Reservation pending = registry.BeginAcquisition(o.Scope);
            ImmutableArray<PinnedProcess> claims = ImmutableArray<PinnedProcess>.Empty;
            try
            {
                claims = registry.ClaimRetirement(o.Scope);
                PinnedProcess outsidePin = claims.Single(pin => pin.Pid == outside.Process.Pid);
                Assert.True(registry.OutsideOwnedJob(outsidePin));
                Assert.False(registry.OutsideOwnedJob(rootPin));
                Assert.True(registry.NoteContainmentStop(o.Scope, job));

                Assert.False(registry.ReadRetirement(o.Scope).StopAccepted, "an uncontained pin still owned was read as StopAccepted");
                registry.FinishRetirement(outsidePin, true);
                Assert.False(registry.ReadRetirement(o.Scope).StopAccepted, "a pending acquisition was read as StopAccepted");
                registry.EndAcquisition(pending);
                RetireOwnedResult ledger = registry.ReadRetirement(o.Scope);

                Assert.Equal(RetireOwnedStatus.Owed, ledger.Status);
                Assert.True(ledger.StopAccepted);
                Assert.Equal(rootPin.Pid, ledger.StillOwned.Single().Pid);
                registry.FinishRetirement(rootPin, true);
                registry.FinishContainment(o.Scope, true);
                RetireOwnedResult retired = registry.ReadRetirement(o.Scope);
                Assert.Equal(RetireOwnedStatus.Retired, retired.Status);
                Assert.False(retired.StopAccepted);
            }
            finally
            {
                //◆ Invariant:    Finished claims no longer match. Return remaining claims without asserting release.
                registry.EndAcquisition(pending);
                foreach (PinnedProcess pin in claims) registry.FinishRetirement(pin, false);
            }
        }

        [Fact]
        public void Retire_AJobNotYetReadEmpty_StaysOwedAndUnreleased_UntilALaterAttemptReadsItEmpty()
        {
            var o = _case.Controlled();
            o.LaunchContainedNow();
            o.Host.OnTerminateContainment = (job, cut, token) => new NativeContainmentEnd(ContainmentEndStatus.Expired, null, 0, ScriptedProcessHost.StartOf);

            RetireOwnedResult owed = o.Retire();

            Assert.Equal(RetireOwnedStatus.Owed, owed.Status);
            Assert.Empty(o.Host.ReleasedJobs);
            o.Host.OnTerminateContainment = null;
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Single(o.Host.ReleasedJobs);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
        }

        [Fact]
        public void Launch_OwnedJob_CreatedAfterTheCallerLapsed_TakesTheUnpublishedContainedCleanup_AndIsNeverAdmitted()
        {
            var o = _case.Controlled();
            PinnedProcess root = o.Host.NewProcess();
            o.Host.OnCreateContained = (spec, cut, token) =>
            {
                o.Lapse();
                return ScriptedProcessHost.Contained(ScriptedProcessHost.NewJob(), root);
            };

            LaunchResult expired = o.LaunchContainedNow();

            Assert.Equal(LaunchStatus.Expired, expired.Status);
            Assert.Null(expired.Process);
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            string[] cleanup = o.Host.Calls.Select(call => call.Name).Where(name => StopCalls.Contains(name)).ToArray();
            Assert.Equal(new[] { "TerminateContainment", "ReleaseContainment", "AwaitExit" }, cleanup);
            Assert.Equal(root.Pid, o.Host.Released.Single().Pid);
            Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
            Assert.Equal(ContainedMembersStatus.Unknown, o.Observe().Status);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
        }

        [Fact]
        public void Launch_OwnedJob_UnpublishedCleanupThatCannotReadTheJobEmpty_LeavesItOwnedByTheScope_UntilRetire()
        {
            var o = _case.Controlled();
            o.Host.OnCreateContained = (spec, cut, token) =>
            {
                o.Lapse();
                return ScriptedProcessHost.Contained(ScriptedProcessHost.NewJob(), o.Host.NewProcess());
            };
            o.Host.OnTerminateContainment = (job, cut, token) => new NativeContainmentEnd(ContainmentEndStatus.Failed, null, 5, ScriptedProcessHost.StartOf);

            LaunchResult expired = o.LaunchContainedNow();

            Assert.Equal(LaunchStatus.Expired, expired.Status);
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(1, o.Host.Count("RequestKill"));
            Assert.Single(o.Host.Released);
            Assert.Empty(o.Host.ReleasedJobs);
            Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
            Assert.Equal(RetireOwnedStatus.Owed, o.Composed.Registry.ReadRetirement(o.Scope).Status);
            o.Host.OnTerminateContainment = null;

            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);

            Assert.Single(o.Host.ReleasedJobs);
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
        }
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep an ordinary uncontained process in the same scope as the Job tree.
        //◇   Because:    An ordinary None worker of the same scope is the control that never becomes a Job member; each
        //◇               of the three shows exit 137, the kill's code.
        [Fact]
        public void OwnedJob_RealTree_ObservesTheGrandchildExactly_ANoneWorkerIsNeverAMember_AndRetireEndsAll()
        {
            ChildRoot tree = Root("tree-"), plain = Root("worker-");
            RecordingProcessHost recorder;
            OwnedScope scope;
            ComposedOwnedProcesses composed = Composed("exec-ownedjob-kill", out recorder, out scope);
            LaunchResult ordinary = composed.Processes.Launch(Request(scope, LaunchedChild.WorkerSpec(plain.Path), ProcessContainment.None), CancellationToken.None);
            LaunchResult root = composed.Processes.Launch(Request(scope, LaunchedChild.TreeWorkerSpec(tree.Path), ProcessContainment.OwnedJob), CancellationToken.None);
            Assert.Equal(LaunchStatus.Launched, ordinary.Status);
            Assert.Equal(LaunchStatus.Launched, root.Status);
            int grandPid;
            DateTimeOffset grandStart;
            Assert.True(ChildRoot.ReadPublished(LaunchedChild.GrandchildOf(tree.Path), Watchdog, out grandPid, out grandStart), "the grandchild published nothing");

            ContainedMembersResult observed = AwaitMember(composed, scope, grandPid);

            Assert.Equal(ContainedMembersStatus.Observed, observed.Status);
            Assert.Equal(ContainedMembersCoverage.Partial, observed.Coverage);
            Assert.Equal(grandStart, observed.Members.Single(member => member.Pid == grandPid).StartTime);
            Assert.Contains(observed.Members, member => ControlledOwnedProcesses.Same(member, root.Process));
            Assert.DoesNotContain(observed.Members, member => member.Pid == ordinary.Process.Pid);
            Assert.Contains(composed.Processes.ReadMembers(scope).Members, member => member.Pid == grandPid);
            SafeWaitHandle[] watched = Watch(ordinary.Process.Pid, root.Process.Pid, grandPid);

            RetireOwnedResult retired = composed.Processes.Retire(new RetireOwnedRequest(scope, Live()), CancellationToken.None);

            Assert.Equal(RetireOwnedStatus.Retired, retired.Status);
            foreach (SafeWaitHandle process in watched) Assert.Equal(KillExitCode, ExitCodeOf(process));
            string[] order = recorder.Order.ToArray();
            Assert.Equal(1, order.Count(name => name == "ReleaseContainment"));
            Assert.Contains("RequestContainmentStop", order);
            Assert.True(Array.IndexOf(order, "RequestContainmentStop") < Array.IndexOf(order, "AwaitExit"), "a wait came before the Job's stop request");
            Assert.Equal(3, recorder.Released.Count);
            Assert.True(recorder.Released.All(pin => pin.Handle.IsClosed));
            Assert.Equal(AcquisitionRetirementStatus.Retired, composed.Quiesce());
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Release the real tree and read its exit codes before and after retirement.
        //◇   Because:    The root and descendant each end naturally with exit 29. The assertion verifies those
        //◇               unchanged exits and one Job release; it does not count stop requests on an empty Job.
        [Fact]
        public void OwnedJob_RealTreeThatEndsByItself_IsRetiredWithoutAKill()
        {
            ChildRoot tree = Root("tree-");
            RecordingProcessHost recorder;
            OwnedScope scope;
            ComposedOwnedProcesses composed = Composed("exec-ownedjob-healthy", out recorder, out scope);
            LaunchResult root = composed.Processes.Launch(Request(scope, LaunchedChild.TreeWorkerSpec(tree.Path), ProcessContainment.OwnedJob), CancellationToken.None);
            Assert.Equal(LaunchStatus.Launched, root.Status);
            int grandPid;
            DateTimeOffset grandStart;
            Assert.True(ChildRoot.ReadPublished(LaunchedChild.GrandchildOf(tree.Path), Watchdog, out grandPid, out grandStart), "the grandchild published nothing");
            AwaitMember(composed, scope, grandPid);
            SafeWaitHandle[] watched = Watch(root.Process.Pid, grandPid);

            tree.Release();

            foreach (SafeWaitHandle process in watched) Assert.Equal(LaunchedChild.WorkerExitCode, ExitCodeOf(process));
            ContainedMembersResult after = composed.Processes.ObserveContainedMembers(scope, Live(), CancellationToken.None);
            Assert.Equal(ContainedMembersStatus.Observed, after.Status);
            Assert.Equal(2, after.Members.Length);
            Assert.Equal(RetireOwnedStatus.Retired, composed.Processes.Retire(new RetireOwnedRequest(scope, Live()), CancellationToken.None).Status);
            foreach (SafeWaitHandle process in watched) Assert.Equal(LaunchedChild.WorkerExitCode, ExitCodeOf(process));
            Assert.Equal(1, recorder.Order.Count(name => name == "ReleaseContainment"));
            Assert.Equal(AcquisitionRetirementStatus.Retired, composed.Quiesce());
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold Mega's own Job-emptiness answer on the real host after the real Job stop was accepted.
        //◇   Because:    The hold stands for an old browser exit not yet observed. The exited outside worker stands
        //◇               for the driver. The ending caller must leave with the accepted stop while the hold acts, and
        //◇               a later caller still waits for the full join.
        [Fact]
        public void OwnedJob_RealAcceptedStop_EndsTheEndingCallersWaitWhileTheJobEmptyAnswerIsHeld_AndALaterRetireJoinsAll()
        {
            ChildRoot browser = Root("browser-"), driver = Root("driver-");
            RecordingProcessHost recorder;
            OwnedScope scope;
            ComposedOwnedProcesses composed = Composed("exec-ownedjob-accepted", out recorder, out scope);
            LaunchResult outside = composed.Processes.Launch(Request(scope, LaunchedChild.WorkerSpec(driver.Path), ProcessContainment.None), CancellationToken.None);
            LaunchResult inside = composed.Processes.Launch(Request(scope, LaunchedChild.WorkerSpec(browser.Path), ProcessContainment.OwnedJob), CancellationToken.None);
            Assert.Equal(LaunchStatus.Launched, outside.Status);
            Assert.Equal(LaunchStatus.Launched, inside.Status);
            SafeWaitHandle[] watched = Watch(outside.Process.Pid, inside.Process.Pid);
            driver.Release();
            Assert.Equal(LaunchedChild.WorkerExitCode, ExitCodeOf(watched[0]));

            using (var held = new ManualResetEventSlim(false))
            {
                recorder.BeforeContainmentEnd = () =>
                {
                    if (!held.Wait(Watchdog)) throw new TimeoutException("the Job-empty observation hold was not released");
                };
                try
                {
                    RetireOwnedResult early = BoundedCall.Within(() => composed.Processes.Retire(new RetireOwnedRequest(scope, Live(), true), CancellationToken.None), "the ending Retire during the held Job-empty answer", TimeSpan.FromSeconds(10));
                    Assert.Equal(RetireOwnedStatus.Owed, early.Status);
                    Assert.True(early.StopAccepted, "the real Job stop was not reported accepted");
                    Assert.True(ControlledOwnedProcesses.Same(inside.Process, early.StillOwned.Single()));
                    Assert.Equal(KillExitCode, ExitCodeOf(watched[1]));
                    Assert.Equal(0, recorder.Order.Count(name => name == "ReleaseContainment"));
                }
                finally
                {
                    held.Set();
                }
                recorder.BeforeContainmentEnd = null;
                Assert.Equal(RetireOwnedStatus.Retired, composed.Processes.Retire(new RetireOwnedRequest(scope, Live()), CancellationToken.None).Status);
                Assert.Equal(AcquisitionRetirementStatus.Retired, composed.Quiesce());
            }
            Assert.Equal(1, recorder.Order.Count(name => name == "ReleaseContainment"));
            Assert.Equal(2, recorder.Released.Count);
            Assert.True(recorder.Released.All(pin => pin.Handle.IsClosed));
        }

        //◆ Duty:
        //◆   Actor:      The test arrangement
        //◆   Do:         Whatever a failed case left: every release file is written, every scope retired (which kills
        //◆               and releases through the unit itself) and every composition joined, then each root removed
        //◆               once that retirement was established; a scope that did not retire keeps its root, named,
        //◆               because its creator may still act under that path. Refusals are reported, never ignored.
        public void Dispose() { _case.EndCase(ReleaseChildren); }

        private void ReleaseChildren()
        {
            var problems = new List<Exception>();
            foreach (ChildRoot root in _roots)
            {
                OwnedProcessCase.CleanupStep(problems, root.Release);
                OwnedProcessCase.CleanupStep(problems, () => LaunchedChild.ReleaseGrandchild(root.Path));
            }
            for (int at = 0; at < _composed.Count; at++)
            {
                OwnedProcessCase.CleanupStep(problems, () =>
                {
                    RetireOwnedResult retired = _composed[at].Processes.Retire(
                        new RetireOwnedRequest(_scopes[at], Live()), CancellationToken.None);
                    if (retired.Status != RetireOwnedStatus.Retired)
                        problems.Add(new InvalidOperationException(_scopes[at].ScopeId + " retired " + retired.Status));
                });
                OwnedProcessCase.CleanupStep(problems, () =>
                {
                    AcquisitionRetirementStatus quiesced = _composed[at].Quiesce();
                    if (quiesced != AcquisitionRetirementStatus.Retired)
                        problems.Add(new InvalidOperationException(_scopes[at].ScopeId + " root retirement " + quiesced));
                });
            }
            foreach (SafeWaitHandle process in _watched) OwnedProcessCase.CleanupStep(problems, process.Dispose);
            bool retirementEstablished = problems.Count == 0;
            foreach (ChildRoot root in _roots)
            {
                if (!retirementEstablished)
                {
                    if (Directory.Exists(root.Path)) problems.Add(new InvalidOperationException(
                        "this root is kept because the retirement of its tree's creator was not established: " + root.Path));
                    continue;
                }
                OwnedProcessCase.CleanupStep(problems, root.Dispose);
            }
            if (problems.Count > 0) throw new AggregateException("cleanup refused", problems);
        }

        private ComposedOwnedProcesses Composed(string scopeId, out RecordingProcessHost recorder, out OwnedScope scope)
        {
            recorder = new RecordingProcessHost(new NativeProcessHost(TimeProvider.System), null);
            var composed = new ComposedOwnedProcesses(recorder, TimeProvider.System);
            scope = new OwnedScope(scopeId, OwnedScopeKind.Execution);
            _composed.Add(composed);
            _scopes.Add(scope);
            return composed;
        }

        private static LaunchRequest Request(OwnedScope scope, NativeLaunchSpec spec, ProcessContainment containment)
        {
            return new LaunchRequest(scope, spec.Image, spec.Arguments, spec.Environment, spec.Stdio, containment, Live());
        }

        //◆ Duty:
        //◆   Actor:      The test arrangement
        //◆   Do:         Rounds until one lists the pid as a member, at most this test's watchdog.
        private static ContainedMembersResult AwaitMember(ComposedOwnedProcesses composed, OwnedScope scope, int pid)
        {
            var waited = Stopwatch.StartNew();
            ContainedMembersResult observed = composed.Processes.ObserveContainedMembers(scope, Live(), CancellationToken.None);
            while (!observed.Members.Any(member => member.Pid == pid) && waited.Elapsed < Watchdog)
            {
                Thread.Sleep(20);
                observed = composed.Processes.ObserveContainedMembers(scope, Live(), CancellationToken.None);
            }
            Assert.True(observed.Members.Any(member => member.Pid == pid), "no round listed pid " + pid + " as a member: " + observed.Status);
            return observed;
        }

        //◆ Scope:        Handles that only wait and read the exit code (never terminate), opened while each is alive.
        private SafeWaitHandle[] Watch(params int[] pids)
        {
            var handles = new SafeWaitHandle[pids.Length];
            for (int at = 0; at < pids.Length; at++)
            {
                handles[at] = LaunchedChild.OpenWithoutTerminate(pids[at]);
                _watched.Add(handles[at]);
                Assert.False(handles[at].IsInvalid, "pid " + pids[at] + " could not be watched");
            }
            return handles;
        }

        private static int ExitCodeOf(SafeWaitHandle process)
        {
            int? code = LaunchedChild.ExitCodeWithin(process, Watchdog);
            Assert.True(code.HasValue, "a watched process was not observed exited");
            return code.Value;
        }

        private ChildRoot Root(string prefix)
        {
            var root = new ChildRoot(prefix);
            _roots.Add(root);
            return root;
        }

        private static MonotonicCut Live()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30));
        }
    }
}
