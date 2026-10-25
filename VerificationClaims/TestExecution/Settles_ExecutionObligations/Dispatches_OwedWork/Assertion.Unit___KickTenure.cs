// ◆ Unit cases for the caller-side kick over a controlled independent launch and clock: the exact startup vector, one
//   attempt at a time off the caller's path, and its own retirement.
using System;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    public sealed class KickTenureUnitTest : IDisposable
    {
        private readonly ArmedWaitClock _clock = new ArmedWaitClock(new DateTimeOffset(2026, 10, 25, 10, 0, 0, TimeSpan.Zero));
        private readonly ScriptedIndependentLaunch _launch = new ScriptedIndependentLaunch();
        private readonly KickTenure _tenure;

        public KickTenureUnitTest()
        {
            _launch.Answer = new IndependentLaunchResult(IndependentLaunchDisposition.Launched, IndependentCreation.Created, new ProcessRef(6100, new DateTimeOffset(2026, 10, 25, 10, 0, 1, TimeSpan.Zero), new OwnedScope("independent", OwnedScopeKind.SharedWorker)), 0, OwnedRefusal.None);
            _tenure = new KickTenure(_launch, new WorkerLaunchTerms(TimeSpan.FromSeconds(7)), _clock);
        }

        public void Dispose() { _launch.Dispose(); }

        private static KickRequest Kick(string root, string executionId, string activationId) { return new KickRequest(new ExecutionBinding(new StorageRoot(root), executionId, activationId)); }

        private MonotonicCut Lapsed() { return new MonotonicCut(_clock.GetTimestamp(), TimeSpan.Zero); }

        // [Constraint] an admitted kick answers Enqueued while its launch is still held, and the launch receives
        //   exactly ["--mega-shared-worker", root, execution id, activation id] with the root's spaces and backslashes
        //   intact (literal expectation, not the producer's formatter), a cut stamped at admission with the
        //   LaunchBudget, and no caller token; once it returns, Retire answers Retired with that one result.
        [Fact]
        public void Kick_LaunchesExactlyTheStartupVector_OffTheCallersPath()
        {
            long admitted = _clock.GetTimestamp();
            Assert.Equal(KickAnswer.Enqueued, _tenure.Kick(Kick(@"C:\mega data\root", "execution-1", "activation-1")));
            Assert.True(_launch.AwaitEntered(), "the launch never started");
            IndependentLaunchRequest request = _launch.Requests.Single();
            Assert.Equal(new[] { "--mega-shared-worker", @"C:\mega data\root", "execution-1", "activation-1" }, request.Arguments.ToArray());
            Assert.True(request.Cut.EntryTimestamp == admitted && request.Cut.Bound == TimeSpan.FromSeconds(7), "launch cut");
            Assert.False(_launch.Tokens.Single().CanBeCanceled);

            _launch.ReleaseOne();
            KickRetireAnswer retired = _tenure.Retire(new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30)), CancellationToken.None);
            Assert.True(retired.Status == KickRetireStatus.Retired && retired.Finished == 1 && retired.Last == _launch.Answer, retired.Status + " finished " + retired.Finished);
        }

        // [Constraint] one attempt slot: a kick while it acts is Busy and launches nothing; after it returns the next
        //   kick is admitted; after Retire every kick is Closed and nothing more launches.
        [Fact]
        public void Kick_IsBusyWhileItsAttemptActs_AndClosedOnceRetired()
        {
            Assert.Equal(KickAnswer.Enqueued, _tenure.Kick(Kick("root-1", "execution-1", "activation-1")));
            Assert.True(_launch.AwaitEntered());
            Assert.Equal(KickAnswer.Busy, _tenure.Kick(Kick("root-1", "execution-2", "activation-2")));
            Assert.Single(_launch.Requests);
            _launch.ReleaseOne();

            KickAnswer next = KickAnswer.Busy;
            for (int i = 0; i < 300 && next == KickAnswer.Busy; i++)
            {
                next = _tenure.Kick(Kick("root-1", "execution-3", "activation-3"));
                if (next == KickAnswer.Busy) Thread.Sleep(10);
            }
            Assert.Equal(KickAnswer.Enqueued, next);
            Assert.True(_launch.AwaitEntered());
            Assert.Equal(new[] { "execution-1", "execution-3" }, _launch.Requests.Select(r => r.Arguments[2]).ToArray());
            _launch.ReleaseOne();
            KickRetireAnswer retired = _tenure.Retire(new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30)), CancellationToken.None);
            Assert.True(retired.Status == KickRetireStatus.Retired && retired.Finished == 2, retired.Status + " finished " + retired.Finished);
            Assert.Equal(KickAnswer.Closed, _tenure.Kick(Kick("root-1", "execution-4", "activation-4")));
            Assert.Equal(2, _launch.Requests.Count);
        }

        // [Constraint] Retire never waits beyond its cut or token: with the attempt still held it answers Owed (no
        //   result yet) and closes admission; once the attempt returns, a later Retire answers Retired. A launch that
        //   throws ends the attempt with an Unknown result and frees the slot.
        [Fact]
        public void Retire_IsOwedWhileTheAttemptActs_AndRetiredOnceItReturned()
        {
            Assert.Equal(KickAnswer.Enqueued, _tenure.Kick(Kick("root-1", "execution-1", "activation-1")));
            Assert.True(_launch.AwaitEntered());
            KickRetireAnswer owed = _tenure.Retire(Lapsed(), CancellationToken.None);
            Assert.True(owed.Status == KickRetireStatus.Owed && owed.Finished == 0 && owed.Last == null, "owed: " + owed.Status);
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                Assert.Equal(KickRetireStatus.Owed, _tenure.Retire(new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30)), withdrawn.Token).Status);
            }
            Assert.Equal(KickAnswer.Closed, _tenure.Kick(Kick("root-1", "execution-2", "activation-2")));
            _launch.Throw = true;
            _launch.ReleaseOne();
            KickRetireAnswer retired = _tenure.Retire(new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30)), CancellationToken.None);
            Assert.True(retired.Status == KickRetireStatus.Retired && retired.Finished == 1, "retired: " + retired.Status);
            Assert.True(retired.Last.Disposition == IndependentLaunchDisposition.Unknown && retired.Last.Creation == IndependentCreation.Unknown, "a fault became " + retired.Last.Disposition);
        }

        // [Constraint] Retire waiting on a running cut with the attempt still acting answers Owed once the clock passes
        //   the cut (its timer wakes it), not before.
        [Fact]
        public void Retire_AnswersOwed_WhenTheClockPassesItsCutWhileItWaits()
        {
            KickRetireAnswer answer = RetireWhileWaiting(CancellationToken.None, () => _clock.Advance(TimeSpan.FromSeconds(31)));
            Assert.True(answer.Status == KickRetireStatus.Owed && answer.Finished == 0, answer.Status + " " + answer.Finished);
        }

        // [Constraint] Retire waiting on a running cut answers Owed once its caller withdraws mid-wait (its token
        //   registration wakes it).
        [Fact]
        public void Retire_AnswersOwed_WhenItsCallerWithdrawsWhileItWaits()
        {
            using (var source = new CancellationTokenSource())
            {
                KickRetireAnswer answer = RetireWhileWaiting(source.Token, () => source.Cancel());
                Assert.True(answer.Status == KickRetireStatus.Owed && answer.Finished == 0, answer.Status + " " + answer.Finished);
            }
        }

        // [Constraint] Retire waiting on a running cut answers Retired, with the one finished result, once the attempt
        //   returns during the wait.
        [Fact]
        public void Retire_AnswersRetired_WhenTheAttemptReturnsWhileItWaits()
        {
            KickRetireAnswer answer = RetireWhileWaiting(CancellationToken.None, () => _launch.ReleaseOne());
            Assert.True(answer.Status == KickRetireStatus.Retired && answer.Finished == 1, answer.Status + " " + answer.Finished);
            Assert.Equal(IndependentLaunchDisposition.Launched, answer.Last.Disposition);
        }

        // [Constraint] admits one held attempt, starts Retire under a 30 s cut on its own thread, and applies the
        //   stimulus only after Retire armed its wake timer (the step before it waits); Retire still running before the
        //   stimulus, and its return within a bounded real time, are both required.
        private KickRetireAnswer RetireWhileWaiting(CancellationToken token, Action stimulus)
        {
            Assert.Equal(KickAnswer.Enqueued, _tenure.Kick(Kick("root-1", "execution-1", "activation-1")));
            Assert.True(_launch.AwaitEntered());
            KickRetireAnswer answer = null;
            var cut = new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30));
            var retiring = new Thread(() => { answer = _tenure.Retire(cut, token); }) { IsBackground = true };
            retiring.Start();
            Assert.True(_clock.AwaitArmed(), "Retire never armed its wait");
            Assert.True(retiring.IsAlive, "Retire answered before the stimulus: " + (answer == null ? "none" : answer.Status.ToString()));
            stimulus();
            Assert.True(retiring.Join(TimeSpan.FromSeconds(10)), "Retire did not return after the stimulus");
            return answer;
        }
    }
}
