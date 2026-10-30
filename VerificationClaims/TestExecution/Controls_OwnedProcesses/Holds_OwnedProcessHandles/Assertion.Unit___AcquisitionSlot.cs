// ◆ Cases for the acquisition slot through OwnedProcesses: Create and Pin held on the slot's activity, the caller's
//   bounded handoff under delayed timer delivery, a result ready before the cut but taken after it, busy and closed
//   refusals, a second box's progress, root retirement and a failed wait setup. Controlled host and clock only.
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    // [Constraint] A held native call is a script that signals its entry and waits for the case's release (with a
    //   watchdog), so the case acts exactly while Create or Pin is in flight on the slot's activity. A held caller
    //   runs the unbounded call on its own thread, whose join is this test's independent watchdog; a call made on the
    //   case's thread goes through the bounded Processes. Timers fire only when a case delivers them, so a caller
    //   still waiting after a short real pause had no wake left but the held ones.
    public sealed class AcquisitionSlotUnitTest
    {
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(300);

        // [Constraint] Create is held and the cut lapses with the caller's timer undelivered: the caller keeps waiting.
        //   Delivering that timer wakes it; it reads elapsed time first and answers an Expired snapshot while Create
        //   still acts. Until Create returns the slot answers Busy, submitting nothing, and the scope's retirement is
        //   Owed with no reference; afterwards the slot alone cleans the late process up once.
        [Fact]
        public void Launch_HeldCreate_WaitsWhileTheTimerIsHeld_ThenTheDeliveredTimerAnswersExpiredWhileCreateStillActs()
        {
            var o = new ControlledOwnedProcesses();
            var create = new HeldCall();
            PinnedProcess created = o.Host.NewProcess();
            o.Host.OnCreate = (spec, cut, token) => create.Hold(ScriptedProcessHost.Created(created));
            MonotonicCut requested = o.Cut();
            var caller = new Caller<LaunchResult>(() => o.Unbounded.Launch(o.Launch(requested), CancellationToken.None));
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

        // [Constraint] Create is held and no timer is delivered: the caller's withdrawal alone wakes it, and it answers
        //   a Cancelled snapshot while Create still acts. The late process is cleaned up once by the slot.
        [Fact]
        public void Launch_HeldCreate_TheCallersWithdrawalAnswersCancelledWhileCreateStillActs()
        {
            var o = new ControlledOwnedProcesses();
            var create = new HeldCall();
            PinnedProcess created = o.Host.NewProcess();
            o.Host.OnCreate = (spec, cut, token) => create.Hold(ScriptedProcessHost.Created(created));
            using (var withdrawal = new CancellationTokenSource())
            {
                var caller = new Caller<LaunchResult>(() => o.Unbounded.Launch(o.Launch(o.Cut()), withdrawal.Token));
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

        // [Constraint] Pin is held; the delivered timer answers an Expired snapshot while Pin still acts. The pin that
        //   arrives later is never adopted, observed or terminated: the slot releases it once.
        [Fact]
        public void Register_HeldPin_TheDeliveredTimerAnswersExpired_AndTheLatePinIsReleasedNeverTerminated()
        {
            var o = new ControlledOwnedProcesses();
            var pin = new HeldCall();
            o.Host.OnPin = (pid, cut, token) => pin.Hold(ScriptedProcessHost.Pinned(ScriptedProcessHost.Process(pid)));
            var caller = new Caller<RegisterResult>(() => o.Unbounded.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None));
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

        // [Constraint] The required case: Create's result is ready before the cut, but the caller takes it only after
        //   the cut lapsed (its first reading after the result woke it is held while the clock passes the cut). The
        //   handoff answers an Expired snapshot and the slot alone cleans up once. The exactly permitted twin, the same
        //   course taken before the cut, is Launched.
        [Fact]
        public void Launch_ResultReadyBeforeTheCut_TakenAfterIt_AnswersExpired_WhileTheSameCourseTakenInTimeLaunches()
        {
            var late = new ControlledOwnedProcesses();
            PinnedProcess lateProcess = late.Host.NewProcess();
            var lateTaking = new TakenAfterReady(late.Clock);
            late.Host.OnCreate = (spec, cut, token) => lateTaking.Before(ScriptedProcessHost.Created(lateProcess));
            var timely = new ControlledOwnedProcesses();
            PinnedProcess timelyProcess = timely.Host.NewProcess();
            var timelyTaking = new TakenAfterReady(timely.Clock);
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

        // [Constraint] The required case for a registration: the pin is ready before the cut and taken after it. The
        //   answer is an Expired snapshot; the slot releases the pin once, never observing or terminating its target.
        [Fact]
        public void Register_PinReadyBeforeTheCut_TakenAfterIt_AnswersExpired_AndTheSlotReleasesThePin()
        {
            var o = new ControlledOwnedProcesses();
            var taking = new TakenAfterReady(o.Clock);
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

        // [Constraint] The required case for the independent launch: the creation is ready before the cut and taken
        //   after it. The answer is an Expired snapshot with Creation Unknown; the slot releases the temporary pin once
        //   and never terminates the process.
        [Fact]
        public void LaunchIndependent_CreationReadyBeforeTheCut_TakenAfterIt_AnswersASnapshot_AndTheSlotReleasesOnlyThePin()
        {
            var o = new ControlledOwnedProcesses(ControlledOwnedProcesses.Image);
            PinnedProcess created = o.Host.NewProcess();
            var taking = new TakenAfterReady(o.Clock);
            o.Host.OnCreate = (spec, cut, token) => taking.Before(ScriptedProcessHost.Created(created));

            IndependentLaunchResult expired = taking.Take(() => o.Unbounded.LaunchIndependent(new IndependentLaunchRequest(ImmutableArray<string>.Empty, o.Cut()), CancellationToken.None), o.Lapse);

            Assert.Equal(IndependentLaunchDisposition.Expired, expired.Disposition);
            Assert.Equal(IndependentCreation.Unknown, expired.Creation);
            Assert.Null(expired.Process);
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Same(created, o.Host.Released.Single());
            Assert.Equal(0, o.Host.Count("Terminate"));
        }

        // [Constraint] While one Create is held, every further acquisition of that box is refused AcquisitionBusy at
        //   once, submitting nothing and ending its reservation, again and again; a second box launches meanwhile. Once
        //   the held Create returns within its cut it is delivered and Launched, and the slot is free again.
        [Fact]
        public void Acquisitions_WhileOneActs_AreRefusedBusyRepeatedly_SubmittingNothing_WhileASecondBoxLaunches()
        {
            var o = new ControlledOwnedProcesses(ControlledOwnedProcesses.Image);
            var create = new HeldCall();
            o.Host.OnCreate = (spec, cut, token) => create.Hold(ScriptedProcessHost.Created(o.Host.NewProcess()));
            var held = new Caller<LaunchResult>(() => o.Unbounded.Launch(o.Launch(o.Cut()), CancellationToken.None));
            held.Start();
            Assert.True(create.AwaitEntered());

            LaunchResult first = o.LaunchNow(), again = o.LaunchNow();
            RegisterResult register = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None);
            IndependentLaunchResult independent = o.Processes.LaunchIndependent(new IndependentLaunchRequest(ImmutableArray<string>.Empty, o.Cut()), CancellationToken.None);
            var second = new ControlledOwnedProcesses();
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

        // [Constraint] Root retirement while Create is held: admission closes for good, the waiting caller is answered
        //   at once with an Unknown snapshot (no process, creation not established), and the retirement is Owed while
        //   Create acts. Later launches and registrations are refused AcquisitionClosed with nothing submitted. Once
        //   Create returns, the slot cleans the late process up once and a repeated retirement joins the activity.
        [Fact]
        public void RootRetirement_DuringAHeldCreate_AnswersTheCallerUnknown_RefusesNewAcquisitions_AndIsOwedUntilTheJoin()
        {
            var o = new ControlledOwnedProcesses();
            var create = new HeldCall();
            PinnedProcess created = o.Host.NewProcess();
            o.Host.OnCreate = (spec, cut, token) => create.Hold(ScriptedProcessHost.Created(created));
            var caller = new Caller<LaunchResult>(() => o.Unbounded.Launch(o.Launch(o.Cut()), CancellationToken.None));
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

        // [Constraint] Root retirement while Pin is held answers the waiting registration Unavailable with no
        //   reference; the pin that arrives later is released once and never adopted or terminated.
        [Fact]
        public void RootRetirement_DuringAHeldPin_AnswersTheRegistrationUnavailable_AndTheLatePinIsReleasedOnce()
        {
            var o = new ControlledOwnedProcesses();
            var pin = new HeldCall();
            o.Host.OnPin = (pid, cut, token) => pin.Hold(ScriptedProcessHost.Pinned(ScriptedProcessHost.Process(pid)));
            var caller = new Caller<RegisterResult>(() => o.Unbounded.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None));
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

        // [Constraint] Root retirement reaches a course the activity has picked up but not yet submitted: the
        //   activity's last reading before submission is held while the case retires the root. Nothing is submitted,
        //   the waiting caller answers Unknown, the reservation ends and the activity is joined. The exactly permitted
        //   twin, the same course resumed without retirement, submits its Create and launches.
        [Fact]
        public void RootRetirement_BeforeTheActivitySubmitsAnAdmittedCourse_SubmitsNothing_WhileTheSameCourseUnretiredLaunches()
        {
            var closed = new ControlledOwnedProcesses();
            var open = new ControlledOwnedProcesses();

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

        // [Constraint] The handoff's order when both have happened before the caller decides: the cut lapses while
        //   Create or Pin is held and root retirement then wakes the parked caller, whose elapsed-first check answers
        //   Expired (Launch, Register, and the independent launch with Creation Unknown), never the closure snapshot.
        //   A withdrawal whose wake is still being read when closure arrives answers Cancelled. The closure-only twins
        //   are the RootRetirement cases above (Unknown, Unavailable).
        [Fact]
        public void RootRetirement_AfterTheCutLapsedOrTheCallerWithdrew_WhileCreateOrPinIsHeld_AnswersExpiredOrCancelledFirst()
        {
            var launch = new ControlledOwnedProcesses();
            var create = new HeldCall();
            launch.Host.OnCreate = (spec, cut, token) => create.Hold(ScriptedProcessHost.Created(launch.Host.NewProcess()));
            LaunchResult launchExpired = LapsedThenRetired(launch, create, () => launch.Unbounded.Launch(launch.Launch(launch.Cut()), CancellationToken.None));

            var register = new ControlledOwnedProcesses();
            var pin = new HeldCall();
            register.Host.OnPin = (pid, cut, token) => pin.Hold(ScriptedProcessHost.Pinned(ScriptedProcessHost.Process(pid)));
            RegisterResult registerExpired = LapsedThenRetired(register, pin, () => register.Unbounded.Register(register.Register(77, ScriptedProcessHost.StartOf, register.Cut()), CancellationToken.None));

            var independent = new ControlledOwnedProcesses(ControlledOwnedProcesses.Image);
            var independentCreate = new HeldCall();
            independent.Host.OnCreate = (spec, cut, token) => independentCreate.Hold(ScriptedProcessHost.Created(independent.Host.NewProcess()));
            IndependentLaunchResult independentExpired = LapsedThenRetired(independent, independentCreate, () => independent.Unbounded.LaunchIndependent(new IndependentLaunchRequest(ImmutableArray<string>.Empty, independent.Cut()), CancellationToken.None));

            var withdrawn = new ControlledOwnedProcesses();
            var withdrawnCreate = new HeldCall();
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

        // [Constraint] Create is held and the caller is parked; an early timer wake makes it re-arm its wait, and the
        //   clock refuses that arming. The arming failure itself reaches the caller; the acquisition stays the slot's
        //   (Busy until settled), and once Create returns the slot cleans the late process up once and is joined. The
        //   twin: the same early wake with arming allowed re-arms, keeps waiting, and the delivered cut timer then
        //   answers Expired.
        [Fact]
        public void Launch_HeldCreate_ReArmingTheWaitFails_ThrowsToTheCaller_AndTheSlotSettlesTheLateProcessOnceAndJoins()
        {
            var o = new ControlledOwnedProcesses();
            var create = new HeldCall();
            PinnedProcess created = o.Host.NewProcess();
            o.Host.OnCreate = (spec, cut, token) => create.Hold(ScriptedProcessHost.Created(created));
            var twin = new ControlledOwnedProcesses();
            var twinCreate = new HeldCall();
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

        // [Constraint] The result is ready and the caller releases its wait resources before taking delivery, and the
        //   clock refuses the timer's disposal: the failure reaches the caller, but the result was not yet delivered,
        //   so the slot keeps it and cleans the process up once; nothing is left without an owner and the scope
        //   retires. The healthy twin is every delivered launch.
        [Fact]
        public void Launch_ReleasingTheWaitFailsBeforeDelivery_ThrowsToTheCaller_AndTheSlotStillOwnsAndSettlesTheProcess()
        {
            var o = new ControlledOwnedProcesses();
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

        // [Constraint] A temporary pin whose Release throws, on the slot's settlement of a late independent creation
        //   and on the caller's own release after delivery: the pin stays owed by the box, so its retirement answers
        //   Owed after the activity's join instead of certifying the release. Nothing is ever terminated. The twins
        //   are the independent cases whose Release returns (Retired).
        [Fact]
        public void LaunchIndependent_TemporaryPinReleaseThrows_KeepsThePinOwed_AndRetirementAnswersOwed()
        {
            var late = new ControlledOwnedProcesses(ControlledOwnedProcesses.Image);
            PinnedProcess lateProcess = late.Host.NewProcess();
            late.Host.OnCreate = (spec, cut, token) =>
            {
                late.Lapse();
                return ScriptedProcessHost.Created(lateProcess);
            };
            late.Host.OnRelease = process => { throw new InvalidOperationException("release failed"); };
            var delivered = new ControlledOwnedProcesses(ControlledOwnedProcesses.Image);
            delivered.Host.OnRelease = process => { throw new InvalidOperationException("release failed"); };

            IndependentLaunchResult snapshot = late.Processes.LaunchIndependent(new IndependentLaunchRequest(ImmutableArray<string>.Empty, late.Cut()), CancellationToken.None);
            Assert.Throws<InvalidOperationException>(() => delivered.Processes.LaunchIndependent(new IndependentLaunchRequest(ImmutableArray<string>.Empty, delivered.Cut()), CancellationToken.None));

            Assert.Equal(IndependentLaunchDisposition.Expired, snapshot.Disposition);
            Assert.Equal(IndependentCreation.Unknown, snapshot.Creation);
            Assert.Equal(AcquisitionRetirementStatus.Owed, late.Quiesce());
            Assert.Same(lateProcess, late.Host.Released.Single());
            Assert.Equal(AcquisitionRetirementStatus.Owed, delivered.Quiesce());
            Assert.Single(delivered.Host.Released);
            Assert.Equal(0, late.Host.Count("Terminate") + delivered.Host.Count("Terminate"));
        }

        // [Constraint] The caller's wait cannot be set up (the clock refuses its timer): the failure reaches the
        //   caller, the acquisition stays the slot's duty, and the slot settles it, so no reservation is orphaned and
        //   the activity is joined. Both orders are placed: the refusal released only once Create is in flight (the
        //   late process is cleaned up once), and the refusal before the activity's check before submission (held
        //   there), when the abandoned course is never submitted and only its reservation ends.
        [Fact]
        public void Launch_WaitSetupFailure_ThrowsToTheCaller_AndTheSlotKeepsAndSettlesTheAcquisition()
        {
            var o = new ControlledOwnedProcesses();
            var create = new HeldCall();
            PinnedProcess created = o.Host.NewProcess();
            o.Host.OnCreate = (spec, cut, token) => create.Hold(ScriptedProcessHost.Created(created));
            o.Clock.RefuseTimers(true);
            o.Clock.HoldTimerCreation(true);
            var caller = new Caller<LaunchResult>(() => o.Unbounded.Launch(o.Launch(o.Cut()), CancellationToken.None));
            caller.Start();
            Assert.True(create.AwaitEntered());
            o.Clock.HoldTimerCreation(false);
            Exception failure = caller.Failure();
            o.Clock.RefuseTimers(false);
            create.Release();
            var early = new ControlledOwnedProcesses();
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

        // [Constraint] The root's acquisition retirement under a live 10 s cut and an already withdrawn token: it
        //   closes admission and answers within 2 s, without waiting for the activity. The callers' own cuts stay live.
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

        // [Constraint] A first launch starts the activity and names its thread; the activity's next clock reading is
        //   then its last check before submitting the second course, held while the case acts and resumed after.
        private static LaunchResult LaunchWithHeldSubmission(ControlledOwnedProcesses o, Action whileHeld)
        {
            Assert.Equal(LaunchStatus.Launched, o.LaunchNow().Status);
            o.Clock.HoldNextReadingOf(o.Host.Calls.Single(call => call.Name == "Create").Thread);
            var caller = new Caller<LaunchResult>(() => o.Unbounded.Launch(o.Launch(o.Cut()), CancellationToken.None));
            caller.Start();
            Assert.True(o.Clock.AwaitHeld(), "the activity's check before submission was never held");
            whileHeld();
            o.Clock.Resume();
            return caller.Answer();
        }

        // [Constraint] Starts the call on its own thread and returns once its native call is held and the caller is
        //   parked in its handoff wait with its timer armed.
        private static Caller<T> Parked<T>(ControlledOwnedProcesses o, HeldCall held, Func<T> call) where T : class
        {
            var caller = new Caller<T>(call);
            caller.Start();
            Assert.True(held.AwaitEntered());
            Assert.True(Eventually(() => o.Clock.PendingTimers == 1 && (caller.Thread.ThreadState & ThreadState.WaitSleepJoin) != 0), "the caller never parked");
            return caller;
        }

        private static T LapsedThenRetired<T>(ControlledOwnedProcesses o, HeldCall held, Func<T> call) where T : class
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
                _released.Wait(Watchdog);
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

        // [Constraint] Inside the native call, just before its result returns, it waits until the caller is parked in
        //   its handoff wait with its timer armed, then holds the caller's next clock reading: that reading is the one
        //   the result's wake causes, so the result is ready before the case moves the clock.
        private sealed class TakenAfterReady
        {
            private readonly ControlledClock _clock;
            private Thread _caller;
            private bool _parked;

            internal TakenAfterReady(ControlledClock clock)
            {
                _clock = clock;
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
                caller.Start();
                Assert.True(_clock.AwaitHeld(), "the caller's reading after the result was never held");
                Assert.True(_parked, "the caller was not parked in its handoff wait before the result");
                beforeResuming();
                _clock.Resume();
                return caller.Answer();
            }
        }
    }
}
