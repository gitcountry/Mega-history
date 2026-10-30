// ◆ Cases for the OwnedJob course of OwnedProcesses, over the scripted port and on a real tree: one Job per scope,
//   its launch, its membership observation and its shutdown by Retire or by an unadmitted launch's cleanup.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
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
    // [Constraint] The scripted cases' Jobs and pins are inert (ScriptedProcessHost): they prove ownership order and
    //   honest answers, not OS behaviour; the real cases run the actual NativeProcessHost under the composed unit.
    //   A held native call is released by its case under this test's real-time watchdog.
    public sealed class OwnedJobLaunchUnitTest : IDisposable
    {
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
            var o = new ControlledOwnedProcesses();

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

        // [Constraint] One OwnedJob per scope, decided with the reservation: a second one is refused Invalid while the
        //   first is still being created (never AcquisitionBusy) and after it is owned, with no second CreateContained;
        //   an ordinary None launch into the same scope is unaffected.
        [Fact]
        public void Launch_ASecondOwnedJob_IsRefusedInvalid_BeforeAnyCreation_WhetherTheFirstIsPendingOrOwned()
        {
            var o = new ControlledOwnedProcesses();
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
            var o = new ControlledOwnedProcesses();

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

        // [Constraint] NoContainment only when it is true: no OwnedJob launch was ever reserved in the scope. An
        //   ordinary None launch is a member of the scope and never of a Job; no membership round runs.
        [Fact]
        public void ObserveContainedMembers_WithNoOwnedJobLaunch_IsNoContainment_AndANoneLaunchIsNeverAJobMember()
        {
            var o = new ControlledOwnedProcesses();
            LaunchResult ordinary = o.LaunchNow();

            ContainedMembersResult observed = o.Observe();

            Assert.Equal(ContainedMembersStatus.NoContainment, observed.Status);
            Assert.Empty(observed.Members);
            Assert.Equal(ContainedMembersCoverage.Unknown, observed.Coverage);
            Assert.Equal(Disposition.Unavailable, observed.ObservedAt.UtcDisposition);
            Assert.Equal(0, o.Host.Count("ObserveMembers"));
            Assert.True(ControlledOwnedProcesses.Same(ordinary.Process, o.Processes.ReadMembers(o.Scope).Members.Single()));
        }

        // [Constraint] A failed or faulted OwnedJob launch leaves the scope with no Job, and observation answers
        //   Unknown, never NoContainment, with no round; a later OwnedJob launch may reserve again.
        [Fact]
        public void ObserveContainedMembers_AfterAFailedOrFaultedOwnedJobLaunch_IsUnknown_NeverNoContainment()
        {
            var o = new ControlledOwnedProcesses();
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
            var o = new ControlledOwnedProcesses();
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

        // [Constraint] A new member pinned in time becomes an ordinary exact member of the scope, which ReadMembers
        //   then lists; the round receives every pin the scope already holds in its Job, so none is opened again.
        [Fact]
        public void ObserveContainedMembers_ANewJobMemberInTime_IsAdmittedAsAnOrdinaryExactMember()
        {
            var o = new ControlledOwnedProcesses();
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

        // [Constraint] A round whose cut lapsed while it acted is answered Expired; its new pin stays owned by the
        //   scope but is never admitted or published, and nothing stops the Job or any member. Only the scope's
        //   Retire then stops the Job and releases that pin.
        [Fact]
        public void ObserveContainedMembers_ARoundThatOutlivesItsCut_KeepsItsNewPinOwned_NeverAdmitsIt_AndStopsNothing()
        {
            var o = new ControlledOwnedProcesses();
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
            var o = new ControlledOwnedProcesses();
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

        // [Constraint] A held membership round never delays the stop of the scope's known Job: while the round holds
        //   the Job, Retire requests the Job's stop (lent) and every pin's stop and answers Owed, and
        //   ReleaseContainment waits until the round returned its claim; a later attempt then claims, reads empty and
        //   releases the Job.
        [Fact]
        public void Retire_WhileARoundHoldsTheJob_StillRequestsItsStop_AndReleasesItOnlyAfterTheRoundReturns()
        {
            var o = new ControlledOwnedProcesses();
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

        // [Constraint] Retire requests the Job's stop and every pin's stop before any wait, releases the Job only
        //   after it was read empty and each pin only after its observed exit, and leaves the scope closed to
        //   observation and to any later OwnedJob launch.
        [Fact]
        public void Retire_AnOwnedJob_RequestsEveryStopBeforeAnyWait_AndReleasesTheJobOnlyAfterItWasReadEmpty()
        {
            var o = new ControlledOwnedProcesses();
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

        // [Constraint] A Job not read empty stays owned, claimed and unreleased, and the scope Owed; a later attempt
        //   that reads it empty releases it, and root retirement then joins an idle cleanup.
        [Fact]
        public void Retire_AJobNotYetReadEmpty_StaysOwedAndUnreleased_UntilALaterAttemptReadsItEmpty()
        {
            var o = new ControlledOwnedProcesses();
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

        // [Constraint] A contained launch delivered after its caller lapsed is never admitted: the slot's unpublished
        //   contained cleanup reads the Job empty, releases it, awaits the root's exit and releases the root. The
        //   scope then has no Job, so observation is Unknown, never NoContainment.
        [Fact]
        public void Launch_OwnedJob_CreatedAfterTheCallerLapsed_TakesTheUnpublishedContainedCleanup_AndIsNeverAdmitted()
        {
            var o = new ControlledOwnedProcesses();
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

        // [Constraint] When that cleanup cannot read the Job empty, it requests the root's stop, releases the root
        //   after its observed exit and leaves the Job owned by the scope, unreleased; the scope's Retire then ends it.
        [Fact]
        public void Launch_OwnedJob_UnpublishedCleanupThatCannotReadTheJobEmpty_LeavesItOwnedByTheScope_UntilRetire()
        {
            var o = new ControlledOwnedProcesses();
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
        // [Constraint] The course on real processes: an OwnedJob tree worker's real grandchild becomes an exact member
        //   of the scope with its published identity, an ordinary None worker of the same scope never does, and Retire
        //   kills all three (each shows exit 137), reads the Job empty and releases every pin and the Job.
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

        // [Constraint] Healthy progress: released, the tree ends by itself (exit 29); a later round still lists its
        //   held members and kills nothing, and Retire then reads the Job empty and releases everything without
        //   changing either exit.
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

        // [Constraint] Whatever a failed case left: every release file is written, every scope retired (which kills
        //   and releases through the unit itself) and every composition joined, then each root removed; refusals are
        //   reported, never ignored.
        public void Dispose()
        {
            var problems = new List<string>();
            foreach (ChildRoot root in _roots)
            {
                root.Release();
                LaunchedChild.ReleaseGrandchild(root.Path);
            }
            for (int at = 0; at < _composed.Count; at++)
            {
                RetireOwnedResult retired = _composed[at].Processes.Retire(new RetireOwnedRequest(_scopes[at], Live()), CancellationToken.None);
                if (retired.Status != RetireOwnedStatus.Retired) problems.Add(_scopes[at].ScopeId + " retired " + retired.Status);
                AcquisitionRetirementStatus quiesced = _composed[at].Quiesce();
                if (quiesced != AcquisitionRetirementStatus.Retired) problems.Add(_scopes[at].ScopeId + " root retirement " + quiesced);
            }
            foreach (SafeWaitHandle process in _watched) process.Dispose();
            foreach (ChildRoot root in _roots)
            {
                try { root.Dispose(); }
                catch (InvalidOperationException failure) { problems.Add(failure.Message); }
            }
            if (problems.Count > 0) throw new InvalidOperationException("cleanup refused: " + string.Join("; ", problems));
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

        // [Constraint] Rounds until one lists the pid as a member, at most this test's watchdog.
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

        // [Constraint] Handles that only wait and read the exit code (never terminate), opened while each is alive.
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
