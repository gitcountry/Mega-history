//◆ Proves the one admitted launch attempt, its own stamped cut, and what retirement reports about that call.
//◆ Best-known arts: state-transition testing; held-call rendezvous; exact process identity.
//◇ Minimal sufficiency: a real join decides a lapsed or generous cut, so no controlled clock or sleep is added.
using System;
using System.Threading;
using Xunit;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Settles_ExecutionObligations;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    //◆ Composition limit: the launch port is scripted, so no case below starts a process, and none claims a real
    //◆ independent worker, its own work or any background completion. They establish what this owner does with
    //◆ the answers that port offers; the actual native launch join is its own later Pair and Product proof.
    //◆ This owner receives only that one port, so no record, dispatch, recovery or worker state can reach it.
    //◆ Every case runs inside the arrangement that owns the launch activity, which ends it on any exit.
    public sealed class ForegroundWorkerKickTest
    {
        private const string RootIdentity = "C:/mega/origin";
        private const string ExecutionId = "exec-9";
        private const string ActivationId = "act-9";
        private const int WorkerPid = 7731;
        private const long WorkerBirth = 637000000000000000L;

        //◆ One attempt is admitted and no second shared worker is ever launched; the answer arrives while the
        //◆ launch call is still acting, and that call carries this owner's own stamped budget.
        [Fact]
        public void Kick_AdmitsOneAttemptWithItsOwnStampedLaunchCut()
        {
            HeldKickAttempt.Run(arranged =>
            {
                arranged.Port.Result = Launched();

                //◆ A request naming no execution to hand over is refused before admission, so it never spends
                //◆ the one attempt and never reaches the port.
                Assert.Equal(KickStatus.Refused, arranged.Kick.Kick(null).Status);
                Assert.Equal(KickStatus.Refused, arranged.Kick.Kick(new KickRequest(null, null)).Status);
                Assert.Equal(KickStatus.Refused, arranged.Kick.Kick(
                    new KickRequest(new ExecutionBinding(null, ExecutionId, ActivationId), null)).Status);
                Assert.Equal(KickStatus.Refused, arranged.Kick.Kick(new KickRequest(
                    new ExecutionBinding(new StorageRoot(null), ExecutionId, ActivationId), null)).Status);
                Assert.Equal(KickStatus.Refused, arranged.Kick.Kick(new KickRequest(
                    new ExecutionBinding(new StorageRoot(RootIdentity), string.Empty, ActivationId), null)).Status);
                Assert.Equal(KickStatus.Refused, arranged.Kick.Kick(new KickRequest(
                    new ExecutionBinding(new StorageRoot(RootIdentity), ExecutionId, null), null)).Status);
                Assert.Equal(0, arranged.Port.Calls);

                //◆ The admitted attempt answers while its launch call is held inside the port, which is what
                //◆ nonblocking means here: the ending pass is never made to wait for a process launch.
                arranged.Port.Hold();
                long before = TimeProvider.System.GetTimestamp();
                Assert.Equal(KickStatus.Admitted, arranged.Kick.Kick(new KickRequest(Binding(), null)).Status);
                long after = TimeProvider.System.GetTimestamp();
                Assert.True(arranged.Port.AwaitEntered());

                //◆ Exactly the operator's shared-worker command for this execution's own root and identities,
                //◆ with no idle value, which selects the product idle default.
                IndependentLaunchRequest sent = arranged.Port.Received;
                Assert.Equal(new[] { WorkerLaunchTerms.SharedWorkerMode, RootIdentity, ExecutionId, ActivationId },
                    sent.Arguments);
                //◆ One cut of the configured launch budget, stamped at this admission. The request carries no
                //◆ caller cut at all, so no ending-pass budget bounds, extends or restarts this launch.
                Assert.Equal(HeldKickAttempt.LaunchBudget, sent.Cut.Bound);
                Assert.InRange(sent.Cut.EntryTimestamp, before, after);

                //◆ While that call acts, a second kick admits nothing and submits nothing.
                Assert.Equal(KickStatus.Busy, arranged.Kick.Kick(new KickRequest(Binding(), null)).Status);
                Assert.Equal(1, arranged.Port.Calls);

                //◆ A spent attempt is no fresh licence either: once released, a further kick still admits
                //◆ nothing and no second worker is launched. The bounded sweep owns what a Busy kick leaves.
                arranged.Port.Release();
                Assert.Equal(KickStatus.Busy, arranged.Kick.Kick(new KickRequest(Binding(), null)).Status);
                Assert.Equal(1, arranged.Port.Calls);

                //◇ Control that the arrangement could have launched again: the single refusal above is the
                //◇ owner's one-attempt rule, not a port that stopped answering.
                Assert.Equal(KickRetireStatus.Retired,
                    arranged.Retirement.Retire(Generous(), CancellationToken.None).Status);
                Assert.Equal(1, arranged.Port.Calls);

                //◆ Retirement closed admission, so a later kick is Closed rather than Busy and still submits
                //◆ nothing.
                Assert.Equal(KickStatus.Closed, arranged.Kick.Kick(new KickRequest(Binding(), null)).Status);
                Assert.Equal(1, arranged.Port.Calls);
            });
        }

        //◆ The caller's own frozen idle linger reaches the launch exactly as the shared-worker grammar carries
        //◆ it, and an absent one is absent from the command rather than filled in: omitted, zero and nonzero are
        //◆ three different commands, which is the whole reason the value is handed over at all.
        //◇ Every expected command is this case's own literal text, so nothing here is checked against the
        //◇ owner's own formatting of the same value.
        [Fact]
        public void Kick_WritesTheFrozenIdleBoundOrOmitsIt_AsTheOperatorCommandCarriesIt()
        {
            //◆ No frozen bound: the three positional arguments alone, so the worker takes its own default.
            HeldKickAttempt.Run(arranged =>
            {
                arranged.Port.Result = Launched();
                Assert.Equal(KickStatus.Admitted, arranged.Kick.Kick(new KickRequest(Binding(), null)).Status);
                Assert.True(arranged.Port.AwaitEntered());
                Assert.Equal(new[] { "--mega-shared-worker", RootIdentity, ExecutionId, ActivationId },
                    arranged.Port.Received.Arguments);
            });

            //◆ A frozen zero is a real instruction rather than an absent one: census once more and stop.
            HeldKickAttempt.Run(arranged =>
            {
                arranged.Port.Result = Launched();
                Assert.Equal(KickStatus.Admitted,
                    arranged.Kick.Kick(new KickRequest(Binding(), TimeSpan.Zero)).Status);
                Assert.True(arranged.Port.AwaitEntered());
                Assert.Equal(new[] { "--mega-shared-worker", RootIdentity, ExecutionId, ActivationId, "0" },
                    arranged.Port.Received.Arguments);
            });

            //◆ A nonzero bound is written as invariant decimal milliseconds, so the command does not depend on
            //◆ the launching host's culture.
            HeldKickAttempt.Run(arranged =>
            {
                arranged.Port.Result = Launched();
                Assert.Equal(KickStatus.Admitted,
                    arranged.Kick.Kick(new KickRequest(Binding(), TimeSpan.FromMilliseconds(1500))).Status);
                Assert.True(arranged.Port.AwaitEntered());
                Assert.Equal(new[] { "--mega-shared-worker", RootIdentity, ExecutionId, ActivationId, "1500" },
                    arranged.Port.Received.Arguments);
            });

            //◆ A bound the grammar cannot carry exactly is refused before admission and spends no attempt: a
            //◆ negative one, and one finer than the whole millisecond that argument is read as. Neither is
            //◆ rounded nor dropped to the default, because either would hand over terms nobody froze.
            HeldKickAttempt.Run(arranged =>
            {
                arranged.Port.Result = Launched();
                Assert.Equal(KickStatus.Refused, arranged.Kick.Kick(
                    new KickRequest(Binding(), TimeSpan.FromMilliseconds(-1))).Status);
                Assert.Equal(KickStatus.Refused, arranged.Kick.Kick(
                    new KickRequest(Binding(), new TimeSpan(TimeSpan.TicksPerMillisecond + 1))).Status);
                Assert.Equal(0, arranged.Port.Calls);

                //◇ Control that the one attempt survived both refusals: a well-formed request is still admitted.
                Assert.Equal(KickStatus.Admitted, arranged.Kick.Kick(new KickRequest(Binding(), null)).Status);
                Assert.True(arranged.Port.AwaitEntered());
                Assert.Equal(1, arranged.Port.Calls);
            });
        }

        //◆ Retirement reports this owner's own launch call: its actual end, the effect that call observed and
        //◆ the exact worker identity it reported, never a returned bound as an ended call.
        [Fact]
        public void Retire_ReportsTheActualCallEndAndExactWorkerIdentity()
        {
            //◆ No attempt was ever admitted, so nothing is owed and no effect is claimed.
            HeldKickAttempt.Run(arranged =>
            {
                KickRetireAnswer idle = arranged.Retirement.Retire(Generous(), CancellationToken.None);
                Assert.Equal(KickRetireStatus.Retired, idle.Status);
                Assert.Equal(ObservedEffect.None, idle.Launch);
                Assert.Null(idle.Worker);
                Assert.Equal(0, arranged.Port.Calls);
                Assert.Equal(KickStatus.Closed, arranged.Kick.Kick(new KickRequest(Binding(), null)).Status);
            });

            //◆ A call still acting is not an ended call: a lapsed cut keeps it owed as Expired with an
            //◆ unestablished effect and no invented identity, and the same request later reports its real end.
            HeldKickAttempt.Run(arranged =>
            {
                arranged.Port.Result = Launched();
                arranged.Port.Hold();
                Assert.Equal(KickStatus.Admitted, arranged.Kick.Kick(new KickRequest(Binding(), null)).Status);
                Assert.True(arranged.Port.AwaitEntered());

                KickRetireAnswer acting = arranged.Retirement.Retire(Lapsed(), CancellationToken.None);
                Assert.Equal(KickRetireStatus.Expired, acting.Status);
                Assert.Equal(ObservedEffect.Unknown, acting.Launch);
                Assert.Null(acting.Worker);

                //◆ Late observation: the call ends after that lapsed request, and a further retirement reports
                //◆ the actual end and the exact worker PID and birth even though its own cut had already lapsed.
                arranged.Port.Release();
                Assert.Equal(KickRetireStatus.Retired,
                    arranged.Retirement.Retire(Generous(), CancellationToken.None).Status);
                KickRetireAnswer late = arranged.Retirement.Retire(Lapsed(), CancellationToken.None);
                Assert.Equal(KickRetireStatus.Retired, late.Status);
                Assert.Equal(ObservedEffect.Observed, late.Launch);
                Assert.Equal(WorkerPid, late.Worker.Pid);
                Assert.Equal(new DateTimeOffset(WorkerBirth, TimeSpan.Zero), late.Worker.StartTime);
                Assert.Equal("shared-worker", late.Worker.Role);
            });

            //◆ A withdrawn caller stays itself while the call acts, and is likewise no ended call.
            HeldKickAttempt.Run(arranged =>
            {
                arranged.Port.Result = Launched();
                arranged.Port.Hold();
                Assert.Equal(KickStatus.Admitted, arranged.Kick.Kick(new KickRequest(Binding(), null)).Status);
                Assert.True(arranged.Port.AwaitEntered());
                using (var withdrawal = new CancellationTokenSource())
                {
                    withdrawal.Cancel();
                    KickRetireAnswer stopped = arranged.Retirement.Retire(Generous(), withdrawal.Token);
                    Assert.Equal(KickRetireStatus.Cancelled, stopped.Status);
                    Assert.Equal(ObservedEffect.Unknown, stopped.Launch);
                    Assert.Null(stopped.Worker);
                }
            });

            //◆ A created process whose start identity could not be read is still an observed launch, and no
            //◆ identity is invented for it.
            KickRetireAnswer unidentified = Reported(new IndependentLaunchResult(
                IndependentLaunchDisposition.Unknown, IndependentCreation.CreatedIdentityUnknown, null, 0,
                OwnedRefusal.None));
            Assert.Equal(ObservedEffect.Observed, unidentified.Launch);
            Assert.Null(unidentified.Worker);

            //◆ A process created after the attempt's own cut lapsed was still created, so the effect follows the
            //◆ observed creation and not the disposition.
            KickRetireAnswer lateCreation = Reported(new IndependentLaunchResult(
                IndependentLaunchDisposition.Expired, IndependentCreation.Created, Worker(), 0,
                OwnedRefusal.None));
            Assert.Equal(ObservedEffect.Observed, lateCreation.Launch);
            Assert.Equal(WorkerPid, lateCreation.Worker.Pid);

            //◆ A failed creation is a failed effect; a refusal submitted nothing, so it attempted none; and an
            //◆ unestablished creation stays unknown rather than becoming either.
            Assert.Equal(ObservedEffect.Failed, Reported(new IndependentLaunchResult(
                IndependentLaunchDisposition.Failed, IndependentCreation.NotCreated, null, 5, OwnedRefusal.None))
                .Launch);
            Assert.Equal(ObservedEffect.None, Reported(new IndependentLaunchResult(
                IndependentLaunchDisposition.Refused, IndependentCreation.NotCreated, null, 0,
                OwnedRefusal.AcquisitionClosed)).Launch);
            Assert.Equal(ObservedEffect.Unknown, Reported(new IndependentLaunchResult(
                IndependentLaunchDisposition.Unknown, IndependentCreation.Unknown, null, 0, OwnedRefusal.None))
                .Launch);

            //◆ A port that throws leaves the attempt unestablished rather than ending the launch activity
            //◆ unobserved: the activity still ends and retirement still reports a real end.
            HeldKickAttempt.Run(arranged =>
            {
                arranged.Port.Throws = true;
                Assert.Equal(KickStatus.Admitted, arranged.Kick.Kick(new KickRequest(Binding(), null)).Status);
                KickRetireAnswer threw = arranged.Retirement.Retire(Generous(), CancellationToken.None);
                Assert.Equal(KickRetireStatus.Retired, threw.Status);
                Assert.Equal(ObservedEffect.Unknown, threw.Launch);
                Assert.Null(threw.Worker);
                Assert.Equal(1, arranged.Port.Calls);
            });
        }

        //◆ One admitted attempt answered with this exact result, retired and reported.
        private static KickRetireAnswer Reported(IndependentLaunchResult result)
        {
            KickRetireAnswer reported = null;
            HeldKickAttempt.Run(arranged =>
            {
                arranged.Port.Result = result;
                Assert.Equal(KickStatus.Admitted, arranged.Kick.Kick(new KickRequest(Binding(), null)).Status);
                reported = arranged.Retirement.Retire(Generous(), CancellationToken.None);
                Assert.Equal(KickRetireStatus.Retired, reported.Status);
            });
            return reported;
        }

        private static ExecutionBinding Binding()
        {
            return new ExecutionBinding(new StorageRoot(RootIdentity), ExecutionId, ActivationId);
        }

        //◆ A cut wide enough for the scripted port to answer and the activity to be joined.
        private static MonotonicCut Generous()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30));
        }

        //◆ A cut already lapsed when the request arrives, which is what a root hands a retirement after its own
        //◆ budget ran out; it is decided elapsed first, with no waiting and no dependence on host speed.
        private static MonotonicCut Lapsed()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.Zero);
        }

        private static ProcessRef Worker()
        {
            return new ProcessRef(WorkerPid, new DateTimeOffset(WorkerBirth, TimeSpan.Zero), null);
        }

        private static IndependentLaunchResult Launched()
        {
            return new IndependentLaunchResult(IndependentLaunchDisposition.Launched, IndependentCreation.Created,
                Worker(), 0, OwnedRefusal.None);
        }
    }
}
