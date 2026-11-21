//◆ Scope: Checks retained, unissued processes and their reservation until native cleanup settles.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;
using Mega.Tests.TestFacilities.Controls_TestProcesses;
using Microsoft.Win32.SafeHandles;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    //◆ Scope:
    //◆   Covers:     Set up retained native handles through this unit's KeepUnissued, then check their settlement.
    //◆   Excludes:   An allocation failure during Create or transfer into KeepUnissued from that failure.
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Use each child’s own test Job to distinguish termination from natural exit.
    //◇   Because:    Each child's own Job tells a kill (137) from its own end (23).
    public sealed class UnissuedCreationUnitTest : System.IDisposable
    {
        private readonly OwnedProcessCase _case = new OwnedProcessCase();

        private const int KillExitCode = 137;
        private static readonly TimeSpan Generous = TimeSpan.FromSeconds(30);
        private readonly List<OwnedChildSetup> _children = new List<OwnedChildSetup>();
        private readonly List<ChildRoot> _trees = new List<ChildRoot>();
        private readonly List<SafeWaitHandle> _watched = new List<SafeWaitHandle>();

        [Fact]
        public void SettleUnissued_Stop_KillsAKeptOwnedCreation_ObservesItsExit_AndOnlyThenClosesItsHandle()
        {
            OwnedChildSetup child = Child();
            var host = new NativeProcessHost(TimeProvider.System);
            PinnedProcess pin = host.Pin(child.Pid, Cut(), CancellationToken.None).Process;
            Assert.NotNull(pin);
            host.KeepUnissued(pin.Handle, IntPtr.Zero);
            Assert.False(pin.Handle.IsClosed);

            UnissuedSettlement stopped = host.SettleUnissued(UnissuedCourse.Stop, Cut(), CancellationToken.None);

            Assert.Equal(UnissuedStatus.Settled, stopped.Status);
            Assert.Equal(0, stopped.Kept);
            Assert.True(pin.Handle.IsClosed);
            JobLaunchResult job = child.Join();
            Assert.True(job.NormalCompletion, job.Describe());
            Assert.Equal(KillExitCode, job.ExitCode);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Refuse termination through the actual kept handle, then let the child end itself.
        //◇   Because:    The decisive case: a kill refused through the kept handle never closes it while the process
        //◇               may live. Stop and Continue answer Owed with the handle open; only after the process ended by
        //◇               itself (23, not a kill) does Continue observe the exit and close the handle.
        [Fact]
        public void SettleUnissued_ARefusedKill_KeepsTheLiveProcessOwnedAndOpen_UntilItsExitIsObserved()
        {
            OwnedChildSetup child = Child();
            var host = new NativeProcessHost(TimeProvider.System);
            SafeWaitHandle limited = LaunchedChild.OpenWithoutTerminate(child.Pid);
            Assert.False(limited.IsInvalid);
            host.KeepUnissued(limited, IntPtr.Zero);

            UnissuedSettlement stopped = host.SettleUnissued(UnissuedCourse.Stop, Cut(), CancellationToken.None);
            UnissuedSettlement again = host.SettleUnissued(UnissuedCourse.Continue, Cut(), CancellationToken.None);

            Assert.Equal(UnissuedStatus.Owed, stopped.Status);
            Assert.Equal(1, stopped.Kept);
            Assert.Equal(UnissuedStatus.Owed, again.Status);
            Assert.False(limited.IsClosed);
            Assert.Equal(OwnedChildSetup.ExitCode, child.Finish().ExitCode);
            UnissuedSettlement settled = host.SettleUnissued(UnissuedCourse.Continue, Cut(), CancellationToken.None);
            Assert.Equal(UnissuedStatus.Settled, settled.Status);
            Assert.True(limited.IsClosed);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     End the original cut at the observation after a real signalled probe.
        //◇   Because:    The limited handle refuses the kill. Two checks admit the zero-time probe, one before
        //◇               requesting the kill and one after its refusal. The next reading classifies the signal.
        [Fact]
        public void SettleUnissued_KeepsTheSignalledProcessOwed_WhenItsFinalObservationLapsesOrWithdraws()
        {
            OwnedChildSetup child = Child();
            SafeWaitHandle limited = Watch(child.Pid);
            Assert.Equal(OwnedChildSetup.ExitCode, child.Finish().ExitCode);
            Assert.Equal(OwnedChildSetup.ExitCode, LaunchedChild.ExitCodeWithin(limited, TimeSpan.Zero));
            var clock = new SteppingClock();
            var host = new NativeProcessHost(clock);
            host.KeepUnissued(limited, IntPtr.Zero);
            HandOver(limited);
            try
            {
                var lateCut = new MonotonicCut(clock.GetTimestamp(), Generous);
                clock.LapseAt(clock.Reads + 3);
                UnissuedSettlement late = host.SettleUnissued(UnissuedCourse.Stop, lateCut, CancellationToken.None);
                Assert.Equal(UnissuedStatus.Owed, late.Status);
                Assert.Equal(1, late.Kept);
                Assert.False(limited.IsClosed);

                using (var withdrawal = new CancellationTokenSource())
                {
                    var liveCut = new MonotonicCut(clock.GetTimestamp(), Generous);
                    clock.WithdrawAt(clock.Reads + 3, withdrawal);
                    UnissuedSettlement withdrawn = host.SettleUnissued(UnissuedCourse.Continue, liveCut, withdrawal.Token);
                    Assert.True(withdrawal.IsCancellationRequested);
                    Assert.Equal(UnissuedStatus.Owed, withdrawn.Status);
                    Assert.Equal(1, withdrawn.Kept);
                    Assert.False(limited.IsClosed);
                }

                var fresh = new MonotonicCut(clock.GetTimestamp(), Generous);
                UnissuedSettlement settled = host.SettleUnissued(UnissuedCourse.Continue, fresh, CancellationToken.None);
                Assert.Equal(UnissuedStatus.Settled, settled.Status);
                Assert.Equal(0, settled.Kept);
                Assert.True(limited.IsClosed);
            }
            finally
            {
                clock.LapseAt(long.MaxValue);
                clock.WithdrawAt(long.MaxValue, null);
                if (!limited.IsClosed)
                    host.SettleUnissued(UnissuedCourse.Continue, new MonotonicCut(clock.GetTimestamp(), Generous),
                        CancellationToken.None);
            }
        }

        [Fact]
        public void SettleUnissued_Release_ClosesAKeptIndependentCreation_NeverKillsIt_AndLeavesAStoppingOneKept()
        {
            OwnedChildSetup stopping = Child(), independent = Child();
            var host = new NativeProcessHost(TimeProvider.System);
            SafeWaitHandle refused = LaunchedChild.OpenWithoutTerminate(stopping.Pid);
            host.KeepUnissued(refused, IntPtr.Zero);
            Assert.Equal(UnissuedStatus.Owed, host.SettleUnissued(UnissuedCourse.Stop, Cut(), CancellationToken.None).Status);
            PinnedProcess pin = host.Pin(independent.Pid, Cut(), CancellationToken.None).Process;
            Assert.NotNull(pin);
            host.KeepUnissued(pin.Handle, IntPtr.Zero);

            UnissuedSettlement released = host.SettleUnissued(UnissuedCourse.Release, Cut(), CancellationToken.None);

            Assert.Equal(UnissuedStatus.Owed, released.Status);
            Assert.Equal(1, released.Kept);
            Assert.True(pin.Handle.IsClosed);
            Assert.False(refused.IsClosed);
            Assert.Equal(OwnedChildSetup.ExitCode, independent.Finish().ExitCode);
            Assert.Equal(OwnedChildSetup.ExitCode, stopping.Finish().ExitCode);
            Assert.Equal(UnissuedStatus.Settled, host.SettleUnissued(UnissuedCourse.Continue, Cut(), CancellationToken.None).Status);
            Assert.True(refused.IsClosed);
        }

        [Fact]
        public void Launch_FaultAfterCreation_KeepsTheReservationOwed_UntilRootRetirementObservesTheKeptProcessEnded()
        {
            var o = _case.Controlled();
            var fault = new InvalidOperationException("allocation failed after creation");
            o.Host.OnCreate = (spec, cut, token) => { throw fault; };
            UnissuedStatus continued = UnissuedStatus.Owed;
            o.Host.OnSettleUnissued = (course, cut, token) => new UnissuedSettlement(course == UnissuedCourse.Continue ? continued : UnissuedStatus.Owed, continued == UnissuedStatus.Settled && course == UnissuedCourse.Continue ? 0 : 1);

            InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(() => o.LaunchNow());

            Assert.Same(fault, thrown);
            Assert.Equal(RetireOwnedStatus.Owed, o.Retire().Status);
            Assert.Equal(AcquisitionRetirementStatus.Owed, o.Quiesce());
            continued = UnissuedStatus.Settled;
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
            Assert.Equal(new[] { "SettleUnissued:Stop", "SettleUnissued:Continue", "SettleUnissued:Continue" }, Courses(o));
        }

        [Fact]
        public void RetireAcquisitions_SettlesJoinedCreationOnce_WhenTwoRetirementsOverlap()
        {
            var o = _case.Controlled();
            var fault = new InvalidOperationException("allocation failed after creation");
            o.Host.OnCreate = (spec, cut, token) => { throw fault; };
            using (var entered = new ManualResetEventSlim(false))
            using (var release = new ManualResetEventSlim(false))
            using (var withdrawal = new CancellationTokenSource())
            {
                int continues = 0;
                o.Host.OnSettleUnissued = (course, cut, token) =>
                {
                    if (course == UnissuedCourse.Stop) return new UnissuedSettlement(UnissuedStatus.Owed, 1);
                    if (Interlocked.Increment(ref continues) == 1)
                    {
                        entered.Set();
                        if (!release.Wait(Generous)) throw new InvalidOperationException("retirement settlement stayed held");
                    }
                    return new UnissuedSettlement(UnissuedStatus.Settled, 0);
                };
                Assert.Same(fault, Assert.Throws<InvalidOperationException>(() => o.LaunchNow()));
                MonotonicCut original = o.Cut();
                AcquisitionRetirementStatus first = AcquisitionRetirementStatus.Owed;
                AcquisitionRetirementStatus concurrent = AcquisitionRetirementStatus.Retired;
                Exception failure = null;
                var retiring = new Thread(() =>
                {
                    try { first = o.Composed.RetireAcquisitions(original, withdrawal.Token); }
                    catch (Exception error) { failure = error; }
                }) { IsBackground = true };
                retiring.Start();
                bool joined;
                try
                {
                    Assert.True(entered.Wait(Generous), "retirement never reached the joined host settlement");
                    concurrent = o.Composed.RetireAcquisitions(o.Cut(), CancellationToken.None);
                }
                finally
                {
                    release.Set();
                    joined = retiring.Join(Generous);
                }

                Assert.True(joined, "retirement never answered after the host was released");
                Assert.Null(failure);
                Assert.Equal(AcquisitionRetirementStatus.Owed, concurrent);
                Assert.Equal(AcquisitionRetirementStatus.Retired, first);
                Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
                Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
                Assert.Equal(new[] { "SettleUnissued:Stop", "SettleUnissued:Continue" }, Courses(o));
                ScriptedProcessHost.Call continued = Assert.Single(o.Host.Calls.Where(call => call.Name == "SettleUnissued:Continue"));
                Assert.Equal(original, continued.Cut);
                Assert.Equal(withdrawal.Token, continued.Token);
            }
        }

        [Fact]
        public void Launch_FaultAfterCreation_StoppedAtOnce_EndsTheReservation_AndTheScopeRetires()
        {
            var o = _case.Controlled();
            var fault = new InvalidOperationException("allocation failed after creation");
            o.Host.OnCreate = (spec, cut, token) => { throw fault; };

            InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(() => o.LaunchNow());

            Assert.Same(fault, thrown);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(new[] { "SettleUnissued:Stop", "SettleUnissued:Continue" }, Courses(o));
        }

        [Fact]
        public void LaunchIndependent_FaultAfterCreation_ReleasesTheKeptProcess_AndNeverStopsIt()
        {
            var o = _case.Controlled(ControlledOwnedProcesses.Image);
            var fault = new InvalidOperationException("allocation failed after creation");
            o.Host.OnCreate = (spec, cut, token) => { throw fault; };

            InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(() => o.Processes.LaunchIndependent(new IndependentLaunchRequest(System.Collections.Immutable.ImmutableArray.Create("worker"), o.Cut()), CancellationToken.None));

            Assert.Same(fault, thrown);
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(new[] { "SettleUnissued:Release", "SettleUnissued:Continue" }, Courses(o));
        }

        [Fact]
        public void Register_PinFault_EndsTheReservation_WithoutSettlingAnyCreation()
        {
            var o = _case.Controlled();
            var fault = new InvalidOperationException("allocation failed while pinning");
            o.Host.OnPin = (pid, cut, token) => { throw fault; };

            InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(() => o.Processes.Register(o.Register(4242, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None));

            Assert.Same(fault, thrown);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(new[] { "SettleUnissued:Continue" }, Courses(o));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Exercise the held contained creation against a real root and grandchild.
        //◇   Because:    The contained fault course on a real tree: a created root kept with its Job is never released
        //◇               (Release leaves both kept and open, the tree running); Stop terminates the Job, reads it
        //◇               empty, observes the root's exit through its kept handle and only then closes both; the root
        //◇               and its grandchild show 137.
        [Fact]
        public void SettleUnissued_AKeptContainedRoot_IsNeverReleased_AndStopEndsItsJobBeforeClosingBoth()
        {
            ChildRoot tree = Tree();
            var host = new NativeProcessHost(TimeProvider.System);
            NativeContainedLaunch launch = host.CreateContained(LaunchedChild.TreeWorkerSpec(tree.Path), Cut(), CancellationToken.None);
            Assert.Equal(NativeLaunchStatus.Created, launch.Status);
            int grandPid;
            DateTimeOffset grandStart;
            Assert.True(ChildRoot.ReadPublished(LaunchedChild.GrandchildOf(tree.Path), Generous, out grandPid, out grandStart), "the grandchild published nothing");
            SafeWaitHandle root = Watch(launch.Process.Pid), grandchild = Watch(grandPid);
            host.KeepUnissued(launch.Process.Handle, IntPtr.Zero, launch.Containment.Handle);

            UnissuedSettlement released = host.SettleUnissued(UnissuedCourse.Release, Cut(), CancellationToken.None);

            Assert.Equal(UnissuedStatus.Owed, released.Status);
            Assert.Equal(1, released.Kept);
            Assert.False(launch.Containment.Handle.IsClosed || launch.Process.Handle.IsClosed);
            Assert.Null(LaunchedChild.ExitCodeWithin(root, TimeSpan.Zero));
            Assert.Null(LaunchedChild.ExitCodeWithin(grandchild, TimeSpan.Zero));

            UnissuedSettlement stopped = host.SettleUnissued(UnissuedCourse.Stop, Cut(), CancellationToken.None);

            Assert.True(stopped.Status == UnissuedStatus.Settled, "Stop answered " + stopped.Status + " with " + stopped.Kept + " kept; root exit " + LaunchedChild.ExitCodeWithin(root, TimeSpan.Zero) + ", grandchild exit " + LaunchedChild.ExitCodeWithin(grandchild, TimeSpan.Zero));
            Assert.Equal(0, stopped.Kept);
            Assert.True(launch.Containment.Handle.IsClosed && launch.Process.Handle.IsClosed);
            Assert.Equal(KillExitCode, LaunchedChild.ExitCodeWithin(root, Generous));
            Assert.Equal(KillExitCode, LaunchedChild.ExitCodeWithin(grandchild, Generous));
        }

        [Fact]
        public void LaunchOwnedJob_FaultAfterCreation_KeepsTheContainedReservationPending_UntilTheKeptRootIsObservedEnded()
        {
            var o = _case.Controlled();
            var fault = new InvalidOperationException("allocation failed after contained creation");
            o.Host.OnCreateContained = (spec, cut, token) => { throw fault; };
            UnissuedStatus continued = UnissuedStatus.Owed;
            o.Host.OnSettleUnissued = (course, cut, token) => new UnissuedSettlement(course == UnissuedCourse.Continue ? continued : UnissuedStatus.Owed, continued == UnissuedStatus.Settled && course == UnissuedCourse.Continue ? 0 : 1);

            InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(() => o.LaunchContainedNow());

            Assert.Same(fault, thrown);
            Assert.Equal(RetireOwnedStatus.Owed, o.Composed.Registry.ReadRetirement(o.Scope).Status);
            Assert.Equal(ContainedMembersStatus.Unknown, o.Observe().Status);
            o.Host.OnCreateContained = null;
            LaunchResult second = o.LaunchContainedNow();
            Assert.Equal(LaunchStatus.Refused, second.Status);
            Assert.Equal(OwnedRefusal.Invalid, second.Refusal);
            Assert.Equal(1, o.Host.Count("CreateContained"));
            Assert.Equal(RetireOwnedStatus.Owed, o.Retire().Status);
            Assert.Equal(AcquisitionRetirementStatus.Owed, o.Quiesce());
            continued = UnissuedStatus.Settled;
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
            Assert.Equal(new[] { "SettleUnissued:Stop", "SettleUnissued:Continue", "SettleUnissued:Continue" }, Courses(o));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold each creation at a native boundary while settlement observes its keeper.
        //◇   Because:    A Create is held at its last check before CreateProcess (the caller withdrawing at that
        //◇               reading), and a CreateContained at its check after its Job was created, so a settlement meets
        //◇               an in-flight keeper.
        [Fact]
        public void SettleUnissued_ACreationInFlight_IsOwedUntilItsKeeperIsVacated_ForCreateAndCreateContained()
        {
            var clock = new SteppingClock();
            var host = new NativeProcessHost(clock);
            var spec = new NativeLaunchSpec(LaunchedChild.Executable, System.Collections.Immutable.ImmutableArray.Create("worker", "never-started"), System.Collections.Immutable.ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.Disabled, ConsoleAttachment.Ordinary);
            UnissuedSettlement createInFlight = null, containedInFlight = null;
            NativeLaunchOutcome created;
            NativeContainedLaunch contained;
            using (var withdrawal = new CancellationTokenSource())
            {
                var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromMinutes(1));
                withdrawal.Token.Register(() => createInFlight = host.SettleUnissued(UnissuedCourse.Continue, cut, CancellationToken.None));
                clock.WithdrawAt(clock.Reads + 2, withdrawal);

                created = host.Create(spec, cut, withdrawal.Token);
            }
            UnissuedSettlement afterCreate = host.SettleUnissued(UnissuedCourse.Continue, Cut(), CancellationToken.None);
            using (var withdrawal = new CancellationTokenSource())
            {
                var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromMinutes(1));
                withdrawal.Token.Register(() => containedInFlight = host.SettleUnissued(UnissuedCourse.Stop, cut, CancellationToken.None));
                clock.WithdrawAt(clock.Reads + 3, withdrawal);

                contained = host.CreateContained(spec, cut, withdrawal.Token);
            }
            UnissuedSettlement afterContained = host.SettleUnissued(UnissuedCourse.Continue, Cut(), CancellationToken.None);

            Assert.Equal(NativeLaunchStatus.Cancelled, created.Status);
            Assert.NotNull(createInFlight);
            Assert.Equal(UnissuedStatus.Owed, createInFlight.Status);
            Assert.Equal(1, createInFlight.Kept);
            Assert.Equal(UnissuedStatus.Settled, afterCreate.Status);
            Assert.Equal(NativeLaunchStatus.Cancelled, contained.Status);
            Assert.NotNull(containedInFlight);
            Assert.Equal(UnissuedStatus.Owed, containedInFlight.Status);
            Assert.Equal(1, containedInFlight.Kept);
            Assert.Equal(UnissuedStatus.Settled, afterContained.Status);
            Assert.Equal(0, afterContained.Kept);
        }

        [Fact]
        public void SettleUnissued_AfterAHealthyCreate_KeepsNothing()
        {
            ChildRoot worker = Tree();
            var host = new NativeProcessHost(TimeProvider.System);
            NativeLaunchOutcome created = host.Create(LaunchedChild.WorkerSpec(worker.Path), Cut(), CancellationToken.None);
            Assert.Equal(NativeLaunchStatus.Created, created.Status);
            SafeWaitHandle watched = Watch(created.Process.Pid);

            UnissuedSettlement settled = host.SettleUnissued(UnissuedCourse.Continue, Cut(), CancellationToken.None);

            Assert.Equal(UnissuedStatus.Settled, settled.Status);
            Assert.Equal(0, settled.Kept);
            Assert.False(created.Process.Handle.IsClosed);
            worker.Release();
            Assert.Equal(LaunchedChild.WorkerExitCode, LaunchedChild.ExitCodeWithin(watched, Generous));
            host.Release(created.Process);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Request scope retirement once and let only idle-slot retry end the reservation.
        //◇   Because:    Exactly one scope retirement requests cleanup and no public retirement or root closure
        //◇               follows, so only the idle slot's paced Continue retries can end the reservation; a still-owed
        //◇               retry must re-arm. The test releases its fault duty even on red.
        [Fact]
        public void Launch_FaultAfterCreation_TheIdleSlotRetriesTheKeptCreation_AndEndsTheReservationOnceSettled()
        {
            var o = _case.Controlled();
            var fault = new InvalidOperationException("allocation failed after creation");
            o.Host.OnCreate = (spec, cut, token) => { throw fault; };
            int continued = (int)UnissuedStatus.Owed;
            o.Host.OnSettleUnissued = (course, cut, token) =>
            {
                UnissuedStatus status = course == UnissuedCourse.Continue ? (UnissuedStatus)Volatile.Read(ref continued) : UnissuedStatus.Owed;
                return new UnissuedSettlement(status, status == UnissuedStatus.Settled ? 0 : 1);
            };

            Exception primary = null, cleanup = null;
            try
            {
                Assert.Same(fault, Assert.Throws<InvalidOperationException>(() => o.LaunchNow()));
                Assert.True(Until(() => o.Clock.PendingTimers == 1), "the idle slot never armed its retry");
                Assert.Equal(new[] { "SettleUnissued:Stop" }, Courses(o));
                Assert.Equal(RetireOwnedStatus.Owed, o.Retire().Status);
                o.Clock.Advance(TimeSpan.FromSeconds(1));
                Assert.True(o.Clock.Deliver() >= 1);
                Assert.True(Until(() => Courses(o).Length == 2 && o.Clock.PendingTimers == 2), "the retry and requested cleanup never both re-armed");
                Assert.Equal(RetireOwnedStatus.Owed, o.Composed.Registry.ReadRetirement(o.Scope).Status);
                Volatile.Write(ref continued, (int)UnissuedStatus.Settled);
                o.Clock.Advance(TimeSpan.FromSeconds(1));
                Assert.True(o.Clock.Deliver() >= 1);

                Assert.True(Until(() => o.Composed.Registry.ReadRetirement(o.Scope).Status == RetireOwnedStatus.Retired), "the settled retry never ended the reservation after the one scope cleanup request");
                Assert.Equal(new[] { "SettleUnissued:Stop", "SettleUnissued:Continue", "SettleUnissued:Continue" }, Courses(o));
            }
            catch (Exception error) { primary = error; }
            finally
            {
                Volatile.Write(ref continued, (int)UnissuedStatus.Settled);
                o.Clock.DeliverEarly();
                try { Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce()); }
                catch (Exception error) { cleanup = error; }
            }
            if (primary != null && cleanup != null) throw new AggregateException(primary, cleanup);
            if (primary != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(primary).Throw();
            if (cleanup != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(cleanup).Throw();
        }

        //◆ Duty:
        //◆   Actor:      The test arrangement
        //◆   Do:         Release and join every child inside the case's own end, then remove the tree directories only
        //◆               once that end returned. EndCase runs this callback before it disposes the registered
        //◆               compositions, and those disposals are what retire and join the scopes' processes, so a
        //◆               successful return establishes both the watched processes joined here and those owners. A
        //◆               refused end keeps every tree with its release file and reports its own error.
        public void Dispose()
        {
            _case.EndCase(ReleaseChildren);
            RemoveTrees();
        }

        //◆ Duty:
        //◆   Actor:      The test arrangement
        //◆   Do:         Ask every release first, each owned child through its own owner, and only then establish the
        //◆               actual exit of each process this case watched, through the handle it already holds and inside
        //◆               the bound its cases use. A case that failed before its own release leaves a real worker —
        //◆               including the uncontained one created directly on a host — waiting inside a tree root, and
        //◆               closing a watch handle observes nothing. Each owned child is disposed through its own owner
        //◆               before these waits, since that is what writes its release. An unestablished exit, or a
        //◆               handle this fixture still owns that can no longer answer, is a refusal: this end fails and
        //◆               the trees keep their release files, while every handle is still closed.
        private void ReleaseChildren()
        {
            var problems = new List<Exception>();
            foreach (ChildRoot tree in _trees)
            {
                OwnedProcessCase.CleanupStep(problems, tree.Release);
                OwnedProcessCase.CleanupStep(problems, () => LaunchedChild.ReleaseGrandchild(tree.Path));
            }
            foreach (OwnedChildSetup child in _children) OwnedProcessCase.CleanupStep(problems, child.Dispose);
            foreach (SafeWaitHandle watched in _watched)
            {
                try
                {
                    OwnedProcessCase.CleanupStep(problems, () =>
                    {
                        if (watched.IsInvalid || watched.IsClosed)
                            problems.Add(new InvalidOperationException("a process this fixture still watched can no longer "
                                + "answer: its handle is " + (watched.IsInvalid ? "invalid" : "closed")
                                + ", so its exit is unknown"));
                        else if (!LaunchedChild.ExitCodeWithin(watched, Generous).HasValue)
                            problems.Add(new InvalidOperationException("a process this case watched did not end within "
                                + "its bound, so its exit was not established"));
                    });
                }
                finally { OwnedProcessCase.CleanupStep(problems, watched.Dispose); }
            }
            if (problems.Count > 0) throw new AggregateException("cleanup refused", problems);
        }

        //◆ Invariant:    Every tree's own removal is attempted and every refusal stays visible; one refused removal
        //◆               never hides another tree's.
        private void RemoveTrees()
        {
            var problems = new List<Exception>();
            foreach (ChildRoot tree in _trees) OwnedProcessCase.CleanupStep(problems, tree.Dispose);
            if (problems.Count > 0) throw new AggregateException("cleanup refused", problems);
        }

        private static string[] Courses(ControlledOwnedProcesses o)
        {
            return o.Host.Calls.Where(call => call.Name.StartsWith("SettleUnissued", StringComparison.Ordinal)).Select(call => call.Name).ToArray();
        }

        private OwnedChildSetup Child()
        {
            var child = new OwnedChildSetup();
            _children.Add(child);
            return child;
        }

        //◆ Duty:
        //◆   Actor:      The test arrangement
        //◆   Do:         Polls a condition the slot's activity establishes, under this test's real-time watchdog.
        private static bool Until(Func<bool> condition)
        {
            var waited = System.Diagnostics.Stopwatch.StartNew();
            while (!condition() && waited.Elapsed < TimeSpan.FromSeconds(15)) Thread.Sleep(5);
            return condition();
        }

        private ChildRoot Tree()
        {
            var tree = new ChildRoot("tree-");
            _trees.Add(tree);
            return tree;
        }

        //◆ Scope:        A handle that only waits and reads the exit code (never terminates), opened while it is alive.
        //◆ Duty:
        //◆   Actor:      A case that hands a watched handle to the subject
        //◆   Do:         Give up this fixture's cleanup ownership of that exact handle once the subject accepted it,
        //◆               with that process's own exit already established through it. The subject closes such a
        //◆               handle on its own settlement, so one still owned here that cannot answer stays a refusal
        //◆               rather than being passed over or falsely blamed on the subject.
        private void HandOver(SafeWaitHandle watched)
        {
            _watched.Remove(watched);
        }

        //◆ Duty:
        //◆   Actor:      This fixture
        //◆   Do:         Take every acquired watch into this list before judging it, a refused acquisition included.
        //◆               A watch that cannot answer leaves that process's exit unknown, which this fixture still
        //◆               owes: its cleanup then reports it and the trees keep their release files. A refused
        //◆               acquisition is never read as that process being absent.
        private SafeWaitHandle Watch(int pid)
        {
            SafeWaitHandle watched = LaunchedChild.OpenWithoutTerminate(pid);
            _watched.Add(watched);
            Assert.False(watched.IsInvalid, "pid " + pid + " could not be watched");
            return watched;
        }

        private static MonotonicCut Cut()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), Generous);
        }
    }
}
