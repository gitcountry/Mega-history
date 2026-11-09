//◆ Scope: Check the one admitted launch attempt, its original cut and retirement's account of the call.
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
    //◆ Scope:
    //◆   Covers:     Drive the actual kick and retirement against a single scripted launch port and an owned held-call
    //◆               arrangement.
    //◆   Excludes:   A real process, independent worker, Record work, dispatch or background completion.
    public sealed class ForegroundWorkerKickTest
    {
        private const string RootIdentity = "C:/mega/origin";
        private const string ExecutionId = "exec-9";
        private const string ActivationId = "act-9";
        private const int WorkerPid = 7731;
        private const long WorkerBirth = 637000000000000000L;

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold the admitted launch call at the port and observe its stamped cut.
        //◇   Because:    The kick's answer can return while the call still acts, and neither an invalid initial request
        //◇               nor a second valid request can spend another attempt.
        [Fact]
        public void Kick_AdmitsOneAttemptWithItsOwnStampedLaunchCut()
        {
            HeldKickAttempt.Run(arranged =>
            {
                arranged.Port.Result = Launched();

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

                arranged.Port.Hold();
                long before = TimeProvider.System.GetTimestamp();
                Assert.Equal(KickStatus.Admitted, arranged.Kick.Kick(new KickRequest(Binding(), null)).Status);
                long after = TimeProvider.System.GetTimestamp();
                Assert.True(arranged.Port.AwaitEntered());

                //◆ BoundInference:
                //◆   From:       The literal operator command with no idle argument.
                //◆   Warrants:   The default-selecting shared-worker form for this root and execution identities.
                //◆   LeavesOpen: The worker's subsequent native behavior.
                IndependentLaunchRequest sent = arranged.Port.Received;
                Assert.Equal(new[] { WorkerLaunchTerms.SharedWorkerMode, RootIdentity, ExecutionId, ActivationId },
                    sent.Arguments);
                //◆ BoundInference:
                //◆   From:       The admitted launch request's cut.
                //◆   Warrants:   The kick owner's configured launch budget stamped at admission, independent of any
                //◆               ending-pass budget.
                Assert.Equal(HeldKickAttempt.LaunchBudget, sent.Cut.Bound);
                Assert.InRange(sent.Cut.EntryTimestamp, before, after);

                Assert.Equal(KickStatus.Busy, arranged.Kick.Kick(new KickRequest(Binding(), null)).Status);
                Assert.Equal(1, arranged.Port.Calls);

                arranged.Port.Release();
                Assert.Equal(KickStatus.Busy, arranged.Kick.Kick(new KickRequest(Binding(), null)).Status);
                Assert.Equal(1, arranged.Port.Calls);

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Leave the scripted port ready to answer again.
                //◇   Because:    The one-attempt refusal belongs to the subject rather than an exhausted port.
                Assert.Equal(KickRetireStatus.Retired,
                    arranged.Retirement.Retire(Generous(), CancellationToken.None).Status);
                Assert.Equal(1, arranged.Port.Calls);

                Assert.Equal(KickStatus.Closed, arranged.Kick.Kick(new KickRequest(Binding(), null)).Status);
                Assert.Equal(1, arranged.Port.Calls);
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Compare literal omitted, zero and nonzero idle commands.
        //◇   Because:    The shared-worker grammar must preserve these distinct frozen terms without using the
        //◇               subject's formatter as oracle.
        [Fact]
        public void Kick_WritesTheFrozenIdleBoundOrOmitsIt_AsTheOperatorCommandCarriesIt()
        {
            HeldKickAttempt.Run(arranged =>
            {
                arranged.Port.Result = Launched();
                Assert.Equal(KickStatus.Admitted, arranged.Kick.Kick(new KickRequest(Binding(), null)).Status);
                Assert.True(arranged.Port.AwaitEntered());
                Assert.Equal(new[] { "--mega-shared-worker", RootIdentity, ExecutionId, ActivationId },
                    arranged.Port.Received.Arguments);
            });

            //◆ BoundInference:
            //◆   From:       A frozen zero in the kick request.
            //◆   Warrants:   The literal zero idle argument is handed to the worker.
            //◆   LeavesOpen: The worker's subsequent census behavior.
            HeldKickAttempt.Run(arranged =>
            {
                arranged.Port.Result = Launched();
                Assert.Equal(KickStatus.Admitted,
                    arranged.Kick.Kick(new KickRequest(Binding(), TimeSpan.Zero)).Status);
                Assert.True(arranged.Port.AwaitEntered());
                Assert.Equal(new[] { "--mega-shared-worker", RootIdentity, ExecutionId, ActivationId, "0" },
                    arranged.Port.Received.Arguments);
            });

            HeldKickAttempt.Run(arranged =>
            {
                arranged.Port.Result = Launched();
                Assert.Equal(KickStatus.Admitted,
                    arranged.Kick.Kick(new KickRequest(Binding(), TimeSpan.FromMilliseconds(1500))).Status);
                Assert.True(arranged.Port.AwaitEntered());
                Assert.Equal(new[] { "--mega-shared-worker", RootIdentity, ExecutionId, ActivationId, "1500" },
                    arranged.Port.Received.Arguments);
            });

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Give the kick a negative and a sub-millisecond frozen term, then a valid request.
            //◇   Because:    Each invalid value is refused before spending the one attempt. The positive control
            //◇               rejects silent rounding or use of the default.
            HeldKickAttempt.Run(arranged =>
            {
                arranged.Port.Result = Launched();
                Assert.Equal(KickStatus.Refused, arranged.Kick.Kick(
                    new KickRequest(Binding(), TimeSpan.FromMilliseconds(-1))).Status);
                Assert.Equal(KickStatus.Refused, arranged.Kick.Kick(
                    new KickRequest(Binding(), new TimeSpan(TimeSpan.TicksPerMillisecond + 1))).Status);
                Assert.Equal(0, arranged.Port.Calls);

                Assert.Equal(KickStatus.Admitted, arranged.Kick.Kick(new KickRequest(Binding(), null)).Status);
                Assert.True(arranged.Port.AwaitEntered());
                Assert.Equal(1, arranged.Port.Calls);
            });
        }

        //◆ Scope:        Check retirement reports the actual launch-call ending, observed effect and supplied exact
        //◆               worker identity through the scripted port.
        [Fact]
        public void Retire_ReportsTheActualCallEndAndExactWorkerIdentity()
        {
            HeldKickAttempt.Run(arranged =>
            {
                KickRetireAnswer idle = arranged.Retirement.Retire(Generous(), CancellationToken.None);
                Assert.Equal(KickRetireStatus.Retired, idle.Status);
                Assert.Equal(ObservedEffect.None, idle.Launch);
                Assert.Null(idle.Worker);
                Assert.Equal(0, arranged.Port.Calls);
                Assert.Equal(KickStatus.Closed, arranged.Kick.Kick(new KickRequest(Binding(), null)).Status);
            });

            //◆ BoundInference:
            //◆   From:       An acting launch meets an expired or withdrawn retirement request.
            //◆   Warrants:   The caller's bounded result does not establish end, effect or identity. A later observed
            //◆               end supplies its actual standing.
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

                //◆ BoundInference:
                //◆   From:       A retirement after the arranged late launch ended.
                //◆   Warrants:   The ended call's actual effect and worker PID and birth survive even when that
                //◆               retirement cut is elapsed.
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

            //◆ BoundInference:
            //◆   From:       The scripted port observes creation but cannot establish the start identity.
            //◆   Warrants:   Created remains observed with no invented identity.
            KickRetireAnswer unidentified = Reported(new IndependentLaunchResult(
                IndependentLaunchDisposition.Unknown, IndependentCreation.CreatedIdentityUnknown, null, 0,
                OwnedRefusal.None));
            Assert.Equal(ObservedEffect.Observed, unidentified.Launch);
            Assert.Null(unidentified.Worker);

            //◆ BoundInference:
            //◆   From:       The scripted launch reports actual creation after its original cut ended.
            //◆   Warrants:   The effect follows the observed creation even when the disposition is expired.
            KickRetireAnswer lateCreation = Reported(new IndependentLaunchResult(
                IndependentLaunchDisposition.Expired, IndependentCreation.Created, Worker(), 0,
                OwnedRefusal.None));
            Assert.Equal(ObservedEffect.Observed, lateCreation.Launch);
            Assert.Equal(WorkerPid, lateCreation.Worker.Pid);

            //◆ BoundInference:
            //◆   From:       Scripted failed, refused or unestablished creation.
            //◆   Warrants:   Failed, attempted none, or unknown effect respectively.
            Assert.Equal(ObservedEffect.Failed, Reported(new IndependentLaunchResult(
                IndependentLaunchDisposition.Failed, IndependentCreation.NotCreated, null, 5, OwnedRefusal.None))
                .Launch);
            Assert.Equal(ObservedEffect.None, Reported(new IndependentLaunchResult(
                IndependentLaunchDisposition.Refused, IndependentCreation.NotCreated, null, 0,
                OwnedRefusal.AcquisitionClosed)).Launch);
            Assert.Equal(ObservedEffect.Unknown, Reported(new IndependentLaunchResult(
                IndependentLaunchDisposition.Unknown, IndependentCreation.Unknown, null, 0, OwnedRefusal.None))
                .Launch);

            //◆ BoundInference:
            //◆   From:       The launch port throws instead of answering.
            //◆   Warrants:   The launch activity ends with effect unestablished and retirement observes that end.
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

        private static MonotonicCut Generous()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30));
        }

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
