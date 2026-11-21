//◆ Scope: Checks held acquisition, late handoff, busy/closed refusal and independent box progress.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    public sealed class AcquisitionSlotUnitTest : System.IDisposable
    {
        private readonly OwnedProcessCase _case = new OwnedProcessCase();
        private readonly List<HeldCall> _holds = new List<HeldCall>();
        private readonly List<ControlledClock> _clocks = new List<ControlledClock>();
        private readonly List<Thread> _callers = new List<Thread>();
        public void Dispose() { _case.EndCase(ReleaseHeldWork); }

        private ControlledOwnedProcesses Controlled(string independentImage = null)
        {
            ControlledOwnedProcesses owned = _case.Controlled(independentImage);
            _clocks.Add(owned.Clock);
            return owned;
        }

        private HeldCall Held()
        {
            var held = new HeldCall();
            _holds.Add(held);
            return held;
        }

        private Caller<T> NewCaller<T>(Func<T> call) where T : class
        {
            var caller = new Caller<T>(call);
            _callers.Add(caller.Thread);
            return caller;
        }

        private TakenAfterReady Taking(ControlledClock clock) { return new TakenAfterReady(clock, _callers); }

        //◇ Scope: Releases only this case's injected holds and joins its exact callers before composition retirement.
        private void ReleaseHeldWork()
        {
            foreach (ControlledClock clock in _clocks)
            {
                clock.RefuseTimers(false);
                clock.RefuseArming(false);
                clock.RefuseDisposal(false);
                clock.HoldTimerCreation(false);
                clock.Resume();
            }
            foreach (HeldCall held in _holds) held.Release();
            var failures = new List<Exception>();
            foreach (Thread caller in _callers)
            {
                try
                {
                    if (!caller.Join(Watchdog))
                        throw new TimeoutException("an acquisition caller did not join after its case released holds");
                }
                catch (Exception error) { failures.Add(error); }
            }
            if (failures.Count > 0) throw new AggregateException(failures);
        }

        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(300);

        [Fact]
        public void FailedCase_ReleasesBothHeldAcquisitions_AndJoinsTheirCallersBeforeBothOwnersRetire()
        {
            var owned = new AcquisitionSlotUnitTest();
            ControlledOwnedProcesses first = owned.Controlled(), second = owned.Controlled();
            HeldCall firstHold = owned.Held(), secondHold = owned.Held();
            first.Host.OnCreate = (spec, cut, token) => firstHold.Hold(
                ScriptedProcessHost.Created(first.Host.NewProcess()));
            second.Host.OnCreate = (spec, cut, token) => secondHold.Hold(
                ScriptedProcessHost.Created(second.Host.NewProcess()));
            Caller<LaunchResult> firstCaller = owned.NewCaller(() => first.Unbounded.Launch(
                first.Launch(first.Cut()), CancellationToken.None));
            Caller<LaunchResult> secondCaller = owned.NewCaller(() => second.Unbounded.Launch(
                second.Launch(second.Cut()), CancellationToken.None));
            var failure = new InvalidOperationException("the case assertion failed with both native substitutes held");
            Exception primary = null, cleanup = null;
            try
            {
                firstCaller.Start();
                secondCaller.Start();
                Assert.True(firstHold.AwaitEntered());
                Assert.True(secondHold.AwaitEntered());
                throw failure;
            }
            catch (Exception error) { primary = error; }
            finally
            {
                try { owned.Dispose(); }
                catch (Exception error) { cleanup = error; }
            }
            Assert.Same(failure, primary);
            Assert.Null(cleanup);
            Assert.True(firstCaller.Thread.Join(0));
            Assert.True(secondCaller.Thread.Join(0));
            Assert.Empty(first.Processes.ReadMembers(first.Scope).Members);
            Assert.Empty(second.Processes.ReadMembers(second.Scope).Members);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold Create and withhold the caller timer until the cut has lapsed.
        //◇   Because:    Create is held and the cut lapses with the caller's timer undelivered, so only that timer's
        //◇               delivery wakes the caller.
        [Fact]
        public void Launch_HeldCreate_WaitsWhileTheTimerIsHeld_ThenTheDeliveredTimerAnswersExpiredWhileCreateStillActs()
        {
            var o = Controlled();
            var create = Held();
            PinnedProcess created = o.Host.NewProcess();
            o.Host.OnCreate = (spec, cut, token) => create.Hold(ScriptedProcessHost.Created(created));
            MonotonicCut requested = o.Cut();
            var caller = NewCaller<LaunchResult>(() => o.Unbounded.Launch(o.Launch(requested), CancellationToken.None));
            caller.Start();

            Assert.True(create.AwaitEntered());
            Assert.True(Eventually(() => o.Clock.PendingTimers == 1));
            o.Lapse();
            Assert.False(caller.Finished(Pause));
            Assert.Equal(1, o.Clock.Deliver());
            LaunchResult expired = caller.Answer();

            Assert.Equal(LaunchStatus.Expired, expired.Status);
            Assert.Null(expired.Process);
            Assert.Equal(0, o.Host.Count("Terminate"));
            Assert.Empty(o.Host.Released);
            LaunchResult busy = o.LaunchNow();
            Assert.Equal(LaunchStatus.Refused, busy.Status);
            Assert.Equal(OwnedRefusal.AcquisitionBusy, busy.Refusal);
            Assert.Null(busy.Process);
            Assert.Equal(1, o.Host.Count("Create"));
            RetireOwnedResult owed = o.Retire();
            Assert.Equal(RetireOwnedStatus.Owed, owed.Status);
            Assert.Empty(owed.StillOwned);
            create.Release();
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            ScriptedProcessHost.Call cleanup = o.Host.Calls.Single(call => call.Name == "Terminate");
            Assert.Equal(created.Pid, cleanup.Pid);
            Assert.NotEqual(requested, cleanup.Cut);
            Assert.False(cleanup.Token.CanBeCanceled);
            Assert.Same(created, o.Host.Released.Single());
            Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Leave the timer undelivered.
        //◇   Because:    Only the caller’s withdrawal wakes this held acquisition.
        [Fact]
        public void Launch_HeldCreate_TheCallersWithdrawalAnswersCancelledWhileCreateStillActs()
        {
            var o = Controlled();
            var create = Held();
            PinnedProcess created = o.Host.NewProcess();
            o.Host.OnCreate = (spec, cut, token) => create.Hold(ScriptedProcessHost.Created(created));
            using (var withdrawal = new CancellationTokenSource())
            {
                var caller = NewCaller<LaunchResult>(() => o.Unbounded.Launch(o.Launch(o.Cut()), withdrawal.Token));
                caller.Start();
                Assert.True(create.AwaitEntered());
                Assert.False(caller.Finished(Pause));

                withdrawal.Cancel();
                LaunchResult cancelled = caller.Answer();

                Assert.Equal(LaunchStatus.Cancelled, cancelled.Status);
                Assert.Null(cancelled.Process);
                Assert.Equal(0, o.Host.Count("Terminate"));
            }
            create.Release();
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(1, o.Host.Count("Terminate", created.Pid));
            Assert.Same(created, o.Host.Released.Single());
            Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
        }

        [Fact]
        public void Register_HeldPin_TheDeliveredTimerAnswersExpired_AndTheLatePinIsReleasedNeverTerminated()
        {
            var o = Controlled();
            var pin = Held();
            o.Host.OnPin = (pid, cut, token) => pin.Hold(ScriptedProcessHost.Pinned(ScriptedProcessHost.Process(pid)));
            var caller = NewCaller<RegisterResult>(() => o.Unbounded.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None));
            caller.Start();

            Assert.True(pin.AwaitEntered());
            Assert.True(Eventually(() => o.Clock.PendingTimers == 1));
            o.Lapse();
            Assert.Equal(1, o.Clock.Deliver());
            RegisterResult expired = caller.Answer();

            Assert.Equal(RegisterStatus.Expired, expired.Status);
            Assert.Null(expired.Process);
            Assert.Empty(o.Host.Released);
            pin.Release();
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(1, o.Host.Count("Release", 77));
            Assert.Equal(0, o.Host.Count("ObserveExit"));
            Assert.Equal(0, o.Host.Count("Terminate"));
            Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold the first result-woken reading until the cut lapses.
        //◇   Because:    This separates result readiness from the later delivery decision.
        [Fact]
        public void Launch_ResultReadyBeforeTheCut_TakenAfterIt_AnswersExpired_WhileTheSameCourseTakenInTimeLaunches()
        {
            var late = Controlled();
            PinnedProcess lateProcess = late.Host.NewProcess();
            var lateTaking = Taking(late.Clock);
            late.Host.OnCreate = (spec, cut, token) => lateTaking.Before(ScriptedProcessHost.Created(lateProcess));
            var timely = Controlled();
            PinnedProcess timelyProcess = timely.Host.NewProcess();
            var timelyTaking = Taking(timely.Clock);
            timely.Host.OnCreate = (spec, cut, token) => timelyTaking.Before(ScriptedProcessHost.Created(timelyProcess));

            LaunchResult expired = lateTaking.Take(() => late.Unbounded.Launch(late.Launch(late.Cut()), CancellationToken.None), late.Lapse);
            LaunchResult launched = timelyTaking.Take(() => timely.Unbounded.Launch(timely.Launch(timely.Cut()), CancellationToken.None), () => { });

            Assert.Equal(LaunchStatus.Expired, expired.Status);
            Assert.Null(expired.Process);
            Assert.Equal(AcquisitionRetirementStatus.Retired, late.Quiesce());
            Assert.Equal(1, late.Host.Count("Terminate", lateProcess.Pid));
            Assert.Same(lateProcess, late.Host.Released.Single());
            Assert.Empty(late.Processes.ReadMembers(late.Scope).Members);
            Assert.Equal(RetireOwnedStatus.Retired, late.Retire().Status);
            Assert.Equal(LaunchStatus.Launched, launched.Status);
            Assert.True(ControlledOwnedProcesses.Same(ControlledOwnedProcesses.Reference(timelyProcess, timely.Scope), launched.Process));
            Assert.Equal(0, timely.Host.Count("Terminate"));
            Assert.Equal(AcquisitionRetirementStatus.Retired, timely.Quiesce());
        }

        [Fact]
        public void FailedCase_AfterAResultReadyHold_StillResumesAndJoinsTheOriginalCaller()
        {
            var o = Controlled();
            PinnedProcess created = o.Host.NewProcess();
            var taking = Taking(o.Clock);
            o.Host.OnCreate = (spec, cut, token) => taking.Before(ScriptedProcessHost.Created(created));
            var failure = new InvalidOperationException("the case failed while the result reading was held");
            Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => taking.Take(
                () => o.Unbounded.Launch(o.Launch(o.Cut()), CancellationToken.None), () => { throw failure; })));
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(1, o.Host.Count("Create"));
        }

        [Fact]
        public void Register_PinReadyBeforeTheCut_TakenAfterIt_AnswersExpired_AndTheSlotReleasesThePin()
        {
            var o = Controlled();
            var taking = Taking(o.Clock);
            o.Host.OnPin = (pid, cut, token) => taking.Before(ScriptedProcessHost.Pinned(ScriptedProcessHost.Process(pid)));

            RegisterResult expired = taking.Take(() => o.Unbounded.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None), o.Lapse);

            Assert.Equal(RegisterStatus.Expired, expired.Status);
            Assert.Null(expired.Process);
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(1, o.Host.Count("Release", 77));
            Assert.Equal(0, o.Host.Count("ObserveExit"));
            Assert.Equal(0, o.Host.Count("Terminate"));
            Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
        }

        [Fact]
        public void LaunchIndependent_CreationReadyBeforeTheCut_TakenAfterIt_AnswersASnapshot_AndTheSlotReleasesOnlyThePin()
        {
            var o = Controlled(ControlledOwnedProcesses.Image);
            PinnedProcess created = o.Host.NewProcess();
            var taking = Taking(o.Clock);
            o.Host.OnCreate = (spec, cut, token) => taking.Before(ScriptedProcessHost.Created(created));

            IndependentLaunchResult expired = taking.Take(() => o.Unbounded.LaunchIndependent(new IndependentLaunchRequest(ImmutableArray<string>.Empty, o.Cut()), CancellationToken.None), o.Lapse);

            Assert.Equal(IndependentLaunchDisposition.Expired, expired.Disposition);
            Assert.Equal(IndependentCreation.Unknown, expired.Creation);
            Assert.Null(expired.Process);
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Same(created, o.Host.Released.Single());
            Assert.Equal(0, o.Host.Count("Terminate"));
        }

        [Fact]
        public void Acquisitions_WhileOneActs_AreRefusedBusyRepeatedly_SubmittingNothing_WhileASecondBoxLaunches()
        {
            var o = Controlled(ControlledOwnedProcesses.Image);
            var create = Held();
            o.Host.OnCreate = (spec, cut, token) => create.Hold(ScriptedProcessHost.Created(o.Host.NewProcess()));
            var held = NewCaller<LaunchResult>(() => o.Unbounded.Launch(o.Launch(o.Cut()), CancellationToken.None));
            held.Start();
            Assert.True(create.AwaitEntered());

            LaunchResult first = o.LaunchNow(), again = o.LaunchNow();
            RegisterResult register = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None);
            IndependentLaunchResult independent = o.Processes.LaunchIndependent(new IndependentLaunchRequest(ImmutableArray<string>.Empty, o.Cut()), CancellationToken.None);
            var second = Controlled();
            LaunchResult elsewhere = second.LaunchNow();

            Assert.Equal(OwnedRefusal.AcquisitionBusy, first.Refusal);
            Assert.Equal(LaunchStatus.Refused, first.Status);
            Assert.Equal(OwnedRefusal.AcquisitionBusy, again.Refusal);
            Assert.Equal(RegisterStatus.Refused, register.Status);
            Assert.Equal(OwnedRefusal.AcquisitionBusy, register.Refusal);
            Assert.Equal(IndependentLaunchDisposition.Refused, independent.Disposition);
            Assert.Equal(IndependentCreation.NotCreated, independent.Creation);
            Assert.Equal(OwnedRefusal.AcquisitionBusy, independent.Refusal);
            Assert.Equal(1, o.Host.Count("Create"));
            Assert.Equal(0, o.Host.Count("Pin"));
            Assert.Equal(LaunchStatus.Launched, elsewhere.Status);
            create.Release();
            Assert.Equal(LaunchStatus.Launched, held.Answer().Status);
            o.Host.OnCreate = null;
            Assert.Equal(LaunchStatus.Launched, o.LaunchNow().Status);
            Assert.Equal(2, o.Processes.ReadMembers(o.Scope).Members.Length);
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(AcquisitionRetirementStatus.Retired, second.Quiesce());
        }

        [Fact]
        public void RootRetirement_DuringAHeldCreate_AnswersTheCallerUnknown_RefusesNewAcquisitions_AndIsOwedUntilTheJoin()
        {
            var o = Controlled();
            var create = Held();
            PinnedProcess created = o.Host.NewProcess();
            o.Host.OnCreate = (spec, cut, token) => create.Hold(ScriptedProcessHost.Created(created));
            var caller = NewCaller<LaunchResult>(() => o.Unbounded.Launch(o.Launch(o.Cut()), CancellationToken.None));
            caller.Start();
            Assert.True(create.AwaitEntered());
            Assert.False(caller.Finished(Pause));

            AcquisitionRetirementStatus whileActing = RetireWithdrawn(o);
            LaunchResult unknown = caller.Answer();
            LaunchResult closed = o.LaunchNow();
            RegisterResult closedRegistration = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None);

            Assert.Equal(AcquisitionRetirementStatus.Owed, whileActing);
            Assert.Equal(LaunchStatus.Unknown, unknown.Status);
            Assert.Null(unknown.Process);
            Assert.Equal(OwnedRefusal.None, unknown.Refusal);
            Assert.Equal(LaunchStatus.Refused, closed.Status);
            Assert.Equal(OwnedRefusal.AcquisitionClosed, closed.Refusal);
            Assert.Equal(RegisterStatus.Refused, closedRegistration.Status);
            Assert.Equal(OwnedRefusal.AcquisitionClosed, closedRegistration.Refusal);
            Assert.Equal(1, o.Host.Count("Create"));
            Assert.Equal(0, o.Host.Count("Pin"));
            Assert.Equal(0, o.Host.Count("Terminate"));
            create.Release();
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(1, o.Host.Count("Terminate", created.Pid));
            Assert.Same(created, o.Host.Released.Single());
            Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(1, o.Host.Count("Create"));
        }

        [Fact]
        public void RootRetirement_DuringAHeldPin_AnswersTheRegistrationUnavailable_AndTheLatePinIsReleasedOnce()
        {
            var o = Controlled();
            var pin = Held();
            o.Host.OnPin = (pid, cut, token) => pin.Hold(ScriptedProcessHost.Pinned(ScriptedProcessHost.Process(pid)));
            var caller = NewCaller<RegisterResult>(() => o.Unbounded.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None));
            caller.Start();
            Assert.True(pin.AwaitEntered());

            Assert.Equal(AcquisitionRetirementStatus.Owed, RetireWithdrawn(o));
            RegisterResult unavailable = caller.Answer();

            Assert.Equal(RegisterStatus.Unavailable, unavailable.Status);
            Assert.Null(unavailable.Process);
            Assert.Equal(OwnedRefusal.None, unavailable.Refusal);
            pin.Release();
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(1, o.Host.Count("Release", 77));
            Assert.Equal(0, o.Host.Count("ObserveExit"));
            Assert.Equal(0, o.Host.Count("Terminate"));
            Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold the last activity reading before native submission.
        //◇   Because:    The activity's last reading before submission is held while the case retires the root. The
        //◇               exactly permitted twin, the same course resumed without retirement, submits its Create and
        //◇               launches.
        [Fact]
        public void RootRetirement_BeforeTheActivitySubmitsAnAdmittedCourse_SubmitsNothing_WhileTheSameCourseUnretiredLaunches()
        {
            var closed = Controlled();
            var open = Controlled();

            AcquisitionRetirementStatus whileHeld = AcquisitionRetirementStatus.Retired;
            LaunchResult unknown = LaunchWithHeldSubmission(closed, () => whileHeld = RetireWithdrawn(closed));
            LaunchResult launched = LaunchWithHeldSubmission(open, () => { });

            Assert.Equal(AcquisitionRetirementStatus.Owed, whileHeld);
            Assert.Equal(LaunchStatus.Unknown, unknown.Status);
            Assert.Null(unknown.Process);
            Assert.Equal(AcquisitionRetirementStatus.Retired, closed.Quiesce());
            Assert.Equal(1, closed.Host.Count("Create"));
            Assert.Equal(1, closed.Processes.ReadMembers(closed.Scope).Members.Length);
            Assert.Equal(RetireOwnedStatus.Retired, closed.Retire().Status);
            Assert.Single(closed.Host.Released);
            Assert.Equal(LaunchStatus.Launched, launched.Status);
            Assert.Equal(2, open.Host.Count("Create"));
            Assert.Equal(2, open.Processes.ReadMembers(open.Scope).Members.Length);
            Assert.Equal(AcquisitionRetirementStatus.Retired, open.Quiesce());
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Retire the root while Create or Pin is held after the cut ends.
        //◇   Because:    The wake must preserve elapsed or withdrawal precedence over closure.
        [Fact]
        public void RootRetirement_AfterTheCutLapsedOrTheCallerWithdrew_WhileCreateOrPinIsHeld_AnswersExpiredOrCancelledFirst()
        {
            var launch = Controlled();
            var create = Held();
            launch.Host.OnCreate = (spec, cut, token) => create.Hold(ScriptedProcessHost.Created(launch.Host.NewProcess()));
            LaunchResult launchExpired = LapsedThenRetired(launch, create, () => launch.Unbounded.Launch(launch.Launch(launch.Cut()), CancellationToken.None));

            var register = Controlled();
            var pin = Held();
            register.Host.OnPin = (pid, cut, token) => pin.Hold(ScriptedProcessHost.Pinned(ScriptedProcessHost.Process(pid)));
            RegisterResult registerExpired = LapsedThenRetired(register, pin, () => register.Unbounded.Register(register.Register(77, ScriptedProcessHost.StartOf, register.Cut()), CancellationToken.None));

            var independent = Controlled(ControlledOwnedProcesses.Image);
            var independentCreate = Held();
            independent.Host.OnCreate = (spec, cut, token) => independentCreate.Hold(ScriptedProcessHost.Created(independent.Host.NewProcess()));
            IndependentLaunchResult independentExpired = LapsedThenRetired(independent, independentCreate, () => independent.Unbounded.LaunchIndependent(new IndependentLaunchRequest(ImmutableArray<string>.Empty, independent.Cut()), CancellationToken.None));

            var withdrawn = Controlled();
            var withdrawnCreate = Held();
            withdrawn.Host.OnCreate = (spec, cut, token) => withdrawnCreate.Hold(ScriptedProcessHost.Created(withdrawn.Host.NewProcess()));
            LaunchResult cancelled;
            using (var withdrawal = new CancellationTokenSource())
            {
                Caller<LaunchResult> caller = Parked(withdrawn, withdrawnCreate, () => withdrawn.Unbounded.Launch(withdrawn.Launch(withdrawn.Cut()), withdrawal.Token));
                withdrawn.Clock.HoldNextReadingOf(caller.Thread);
                withdrawal.Cancel();
                Assert.True(withdrawn.Clock.AwaitHeld(), "the withdrawal did not wake the caller");
                Assert.Equal(AcquisitionRetirementStatus.Owed, RetireWithdrawn(withdrawn));
                withdrawn.Clock.Resume();
                cancelled = caller.Answer();
            }
            withdrawnCreate.Release();

            Assert.Equal(LaunchStatus.Expired, launchExpired.Status);
            Assert.Null(launchExpired.Process);
            Assert.Equal(RegisterStatus.Expired, registerExpired.Status);
            Assert.Null(registerExpired.Process);
            Assert.Equal(IndependentLaunchDisposition.Expired, independentExpired.Disposition);
            Assert.Equal(IndependentCreation.Unknown, independentExpired.Creation);
            Assert.Equal(LaunchStatus.Cancelled, cancelled.Status);
            Assert.Null(cancelled.Process);
            foreach (ControlledOwnedProcesses o in new[] { launch, register, independent, withdrawn })
            {
                Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
                Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
            }
            Assert.Equal(1, launch.Host.Count("Terminate"));
            Assert.Equal(1, register.Host.Count("Release", 77));
            Assert.Equal(0, register.Host.Count("Terminate"));
            Assert.Single(independent.Host.Released);
            Assert.Equal(0, independent.Host.Count("Terminate"));
            Assert.Equal(1, withdrawn.Host.Count("Terminate"));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Inject a failed timer re-arm after an early wake.
        //◇   Because:    An early timer wake makes the parked caller re-arm its wait, and the clock refuses that
        //◇               arming. The twin: the same early wake with arming allowed re-arms, keeps waiting, and the
        //◇               delivered cut timer then answers Expired.
        [Fact]
        public void Launch_HeldCreate_ReArmingTheWaitFails_ThrowsToTheCaller_AndTheSlotSettlesTheLateProcessOnceAndJoins()
        {
            var o = Controlled();
            var create = Held();
            PinnedProcess created = o.Host.NewProcess();
            o.Host.OnCreate = (spec, cut, token) => create.Hold(ScriptedProcessHost.Created(created));
            var twin = Controlled();
            var twinCreate = Held();
            twin.Host.OnCreate = (spec, cut, token) => twinCreate.Hold(ScriptedProcessHost.Created(twin.Host.NewProcess()));

            Caller<LaunchResult> caller = Parked(o, create, () => o.Unbounded.Launch(o.Launch(o.Cut()), CancellationToken.None));
            o.Clock.RefuseArming(true);
            Assert.Equal(1, o.Clock.DeliverEarly());
            Exception failure = caller.Failure();
            o.Clock.RefuseArming(false);
            Caller<LaunchResult> waiting = Parked(twin, twinCreate, () => twin.Unbounded.Launch(twin.Launch(twin.Cut()), CancellationToken.None));
            Assert.Equal(1, twin.Clock.DeliverEarly());
            Assert.False(waiting.Finished(Pause));
            Assert.True(Eventually(() => twin.Clock.PendingTimers == 1));
            twin.Lapse();
            Assert.Equal(1, twin.Clock.Deliver());
            LaunchResult expired = waiting.Answer();
            twinCreate.Release();

            Assert.IsType<InvalidOperationException>(failure);
            Assert.Equal(ControlledClock.ArmingRefused, failure.Message);
            Assert.Equal(0, o.Host.Count("Terminate"));
            Assert.Equal(OwnedRefusal.AcquisitionBusy, o.LaunchNow().Refusal);
            create.Release();
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(1, o.Host.Count("Create"));
            ScriptedProcessHost.Call cleanup = o.Host.Calls.Single(call => call.Name == "Terminate");
            Assert.Equal(created.Pid, cleanup.Pid);
            Assert.False(cleanup.Token.CanBeCanceled);
            Assert.Same(created, o.Host.Released.Single());
            Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
            Assert.Equal(LaunchStatus.Expired, expired.Status);
            Assert.Equal(AcquisitionRetirementStatus.Retired, twin.Quiesce());
            Assert.Equal(1, twin.Host.Count("Terminate"));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Refuse disposal before the ownership handoff.
        //◇   Because:    The caller releases its wait resources before taking delivery and the clock refuses the
        //◇               timer's disposal, so the result was not yet delivered. The healthy twin is every delivered
        //◇               launch.
        [Fact]
        public void Launch_ReleasingTheWaitFailsBeforeDelivery_ThrowsToTheCaller_AndTheSlotStillOwnsAndSettlesTheProcess()
        {
            var o = Controlled();
            PinnedProcess created = o.Host.NewProcess();
            o.Host.OnCreate = (spec, cut, token) => ScriptedProcessHost.Created(created);
            o.Clock.RefuseDisposal(true);

            InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() => o.LaunchNow());

            o.Clock.RefuseDisposal(false);
            Assert.Equal(ControlledClock.DisposalRefused, failure.Message);
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(1, o.Host.Count("Terminate", created.Pid));
            Assert.Same(created, o.Host.Released.Single());
            Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Refuse temporary release on both late and delivered independent launches.
        //◇   Because:    The temporary pin's Release throws both on the slot's settlement of a late independent
        //◇               creation and on the caller's own release after delivery. The twins are the independent cases
        //◇               whose Release returns (Retired).
        [Fact]
        public void LaunchIndependent_TemporaryPinReleaseThrows_KeepsThePinOwed_AndRetirementAnswersOwed()
        {
            InertTemporaryPinDebt debt = _case.OwnInertTemporaryPinDebt();
            ControlledOwnedProcesses late = debt.Late;
            PinnedProcess lateProcess = late.Host.NewProcess();
            late.Host.OnCreate = (spec, cut, token) =>
            {
                late.Lapse();
                return ScriptedProcessHost.Created(lateProcess);
            };
            ControlledOwnedProcesses delivered = debt.Delivered;

            IndependentLaunchResult snapshot = late.Processes.LaunchIndependent(new IndependentLaunchRequest(ImmutableArray<string>.Empty, late.Cut()), CancellationToken.None);
            Assert.Throws<InvalidOperationException>(() => delivered.Processes.LaunchIndependent(new IndependentLaunchRequest(ImmutableArray<string>.Empty, delivered.Cut()), CancellationToken.None));

            Assert.Equal(IndependentLaunchDisposition.Expired, snapshot.Disposition);
            Assert.Equal(IndependentCreation.Unknown, snapshot.Creation);
            Assert.Equal(AcquisitionRetirementStatus.Owed, debt.QuiesceLate());
            Assert.Same(lateProcess, late.Host.Released.Single());
            Assert.Equal(AcquisitionRetirementStatus.Owed, debt.QuiesceDelivered());
            Assert.True(debt.LateJoined);
            Assert.True(debt.DeliveredJoined);
            Assert.Single(delivered.Host.Released);
            Assert.Equal(0, late.Host.Count("Terminate") + delivered.Host.Count("Terminate"));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Exercise both wait-setup failure orders.
        //◇   Because:    Both orders are placed: the refusal released only once Create is in flight, and the refusal
        //◇               before the activity's check before submission (held there), when the abandoned course is never
        //◇               submitted and only its reservation ends.
        [Fact]
        public void Launch_WaitSetupFailure_ThrowsToTheCaller_AndTheSlotKeepsAndSettlesTheAcquisition()
        {
            var o = Controlled();
            var create = Held();
            PinnedProcess created = o.Host.NewProcess();
            o.Host.OnCreate = (spec, cut, token) => create.Hold(ScriptedProcessHost.Created(created));
            o.Clock.RefuseTimers(true);
            o.Clock.HoldTimerCreation(true);
            var caller = NewCaller<LaunchResult>(() => o.Unbounded.Launch(o.Launch(o.Cut()), CancellationToken.None));
            caller.Start();
            Assert.True(create.AwaitEntered());
            o.Clock.HoldTimerCreation(false);
            Exception failure = caller.Failure();
            o.Clock.RefuseTimers(false);
            create.Release();
            var early = Controlled();
            Assert.Equal(LaunchStatus.Launched, early.LaunchNow().Status);
            early.Clock.HoldNextReadingOf(early.Host.Calls.Single(call => call.Name == "Create").Thread);
            early.Clock.RefuseTimers(true);
            Assert.Throws<InvalidOperationException>(() => early.LaunchNow());
            early.Clock.RefuseTimers(false);
            Assert.True(early.Clock.AwaitHeld(), "the activity's check before submission was never held");
            early.Clock.Resume();

            Assert.IsType<InvalidOperationException>(failure);
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(1, o.Host.Count("Create"));
            Assert.Equal(1, o.Host.Count("Terminate", created.Pid));
            Assert.Same(created, o.Host.Released.Single());
            Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
            Assert.Equal(AcquisitionRetirementStatus.Retired, early.Quiesce());
            Assert.Equal(1, early.Host.Count("Create"));
            Assert.Equal(1, early.Processes.ReadMembers(early.Scope).Members.Length);
            Assert.Equal(RetireOwnedStatus.Retired, early.Retire().Status);
            Assert.Single(early.Host.Released);
        }

        //◆ Invariant:    The root's acquisition retirement under a live 10 s cut and an already withdrawn token: it
        //◆               closes admission and answers within 2 s, without waiting for the activity. The callers' own
        //◆               cuts stay live.
        private static AcquisitionRetirementStatus RetireWithdrawn(ControlledOwnedProcesses o)
        {
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                var answered = System.Diagnostics.Stopwatch.StartNew();
                AcquisitionRetirementStatus status = o.Composed.RetireAcquisitions(o.Cut(), withdrawn.Token);
                Assert.True(answered.Elapsed < TimeSpan.FromSeconds(2), "the withdrawn retirement waited");
                return status;
            }
        }

        //◆ Invariant:    A first launch starts the activity and names its thread; the activity's next clock reading is
        //◆               then its last check before submitting the second course, held while the case acts and resumed
        //◆               after.
        private LaunchResult LaunchWithHeldSubmission(ControlledOwnedProcesses o, Action whileHeld)
        {
            Assert.Equal(LaunchStatus.Launched, o.LaunchNow().Status);
            o.Clock.HoldNextReadingOf(o.Host.Calls.Single(call => call.Name == "Create").Thread);
            var caller = NewCaller<LaunchResult>(() => o.Unbounded.Launch(o.Launch(o.Cut()), CancellationToken.None));
            caller.Start();
            Assert.True(o.Clock.AwaitHeld(), "the activity's check before submission was never held");
            whileHeld();
            o.Clock.Resume();
            return caller.Answer();
        }

        //◆ Duty:
        //◆   Actor:      The test arrangement
        //◆   Do:         Starts the call on its own thread and returns once its native call is held and the caller is
        //◆               parked in its handoff wait with its timer armed.
        private Caller<T> Parked<T>(ControlledOwnedProcesses o, HeldCall held, Func<T> call) where T : class
        {
            var caller = NewCaller<T>(call);
            caller.Start();
            Assert.True(held.AwaitEntered());
            Assert.True(Eventually(() => o.Clock.PendingTimers == 1 && (caller.Thread.ThreadState & ThreadState.WaitSleepJoin) != 0), "the caller never parked");
            return caller;
        }

        private T LapsedThenRetired<T>(ControlledOwnedProcesses o, HeldCall held, Func<T> call) where T : class
        {
            Caller<T> caller = Parked(o, held, call);
            o.Lapse();
            Assert.Equal(AcquisitionRetirementStatus.Owed, RetireWithdrawn(o));
            T answer = caller.Answer();
            held.Release();
            return answer;
        }

        private static bool Eventually(Func<bool> condition)
        {
            DateTime deadline = DateTime.UtcNow + Watchdog;
            while (!condition())
            {
                if (DateTime.UtcNow >= deadline) return false;
                Thread.Sleep(1);
            }
            return true;
        }

        private sealed class HeldCall
        {
            private readonly ManualResetEventSlim _entered = new ManualResetEventSlim(false);
            private readonly ManualResetEventSlim _released = new ManualResetEventSlim(false);

            internal T Hold<T>(T answer)
            {
                _entered.Set();
                if (!_released.Wait(Watchdog))
                    throw new TimeoutException("the case did not release its held native call");
                return answer;
            }

            internal bool AwaitEntered()
            {
                return _entered.Wait(Watchdog);
            }

            internal void Release()
            {
                _released.Set();
            }
        }

        private sealed class Caller<T> where T : class
        {
            private readonly Thread _thread;
            private T _answer;
            private Exception _failure;

            internal Caller(Func<T> call)
            {
                _thread = new Thread(() =>
                {
                    try { _answer = call(); }
                    catch (Exception failure) { _failure = failure; }
                }) { IsBackground = true };
            }

            internal Thread Thread { get { return _thread; } }

            internal void Start()
            {
                _thread.Start();
            }

            internal bool Finished(TimeSpan within)
            {
                return _thread.Join(within);
            }

            internal Exception Failure()
            {
                Assert.True(_thread.Join(Watchdog), "the caller did not finish within the watchdog");
                Assert.True(_failure != null, "the caller answered instead of failing");
                return _failure;
            }

            internal T Answer()
            {
                Assert.True(_thread.Join(Watchdog), "the caller did not answer within the watchdog");
                if (_failure != null) throw new InvalidOperationException("the caller failed", _failure);
                return _answer;
            }
        }

        //◆ Duty:
        //◆   Actor:      The test arrangement
        //◆   Do:         Inside the native call, just before its result returns, it waits until the caller is parked in
        //◆               its handoff wait with its timer armed, then holds the caller's next clock reading: that
        //◆               reading is the one the result's wake causes, so the result is ready before the case moves the
        //◆               clock.
        private sealed class TakenAfterReady
        {
            private readonly ControlledClock _clock;
            private readonly List<Thread> _callers;
            private Thread _caller;
            private bool _parked;

            internal TakenAfterReady(ControlledClock clock, List<Thread> callers)
            {
                _clock = clock;
                _callers = callers;
            }

            internal TResult Before<TResult>(TResult result)
            {
                _parked = Eventually(() => _clock.PendingTimers == 1 && (_caller.ThreadState & ThreadState.WaitSleepJoin) != 0);
                _clock.HoldNextReadingOf(_caller);
                return result;
            }

            internal T Take<T>(Func<T> call, Action beforeResuming) where T : class
            {
                var caller = new Caller<T>(call);
                _caller = caller.Thread;
                _callers.Add(_caller);
                caller.Start();
                Exception primary = null, cleanup = null;
                try
                {
                    Assert.True(_clock.AwaitHeld(), "the caller's reading after the result was never held");
                    Assert.True(_parked, "the caller was not parked in its handoff wait before the result");
                    beforeResuming();
                }
                catch (Exception error) { primary = error; }
                _clock.Resume();
                T answer = null;
                try { answer = caller.Answer(); }
                catch (Exception error) { cleanup = error; }
                if (primary != null && cleanup != null) throw new AggregateException(primary, cleanup);
                if (primary != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(primary).Throw();
                if (cleanup != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(cleanup).Throw();
                return answer;
            }
        }
    }
}
