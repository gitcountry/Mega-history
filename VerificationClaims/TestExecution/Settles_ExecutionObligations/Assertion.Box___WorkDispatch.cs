// ◆ Box cases for WorkDispatch and the kick through ExecutionObligationsBox.Create over consumer-local neighbours and
//   controlled time: the kick launches only the shared-worker vector and its retirement joins that attempt; the worker
//   reconciles its kicked execution first and then the census through the box's own reconciliation; and boxes composed
//   over one exclusion directory coordinate through the real Run and Waiter lock files.
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Settles_ExecutionObligations;
using Xunit;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations
{
    public sealed class WorkDispatchBoxTest
    {
        private static readonly TimeSpan Step = TimeSpan.FromMilliseconds(250);
        private const int Steps = 240;
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(60);

        // [Constraint] the real-time bound on an answer that needs no controlled wait; time on the controlled clock
        //   does not move meanwhile, so a worker that would wait instead stays parked and the bound reports it.
        private static readonly TimeSpan AtOnce = TimeSpan.FromSeconds(10);

        private static MonotonicCut Cut(SettlesExecutionObligationsSetup setup) { return new MonotonicCut(setup.Clock.GetTimestamp(), TimeSpan.FromSeconds(10)); }

        private static RunDispatchRequest Dispatch(string kicked, TimeSpan idle)
        {
            return new RunDispatchRequest(ObligationsWorld.Root(), idle, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(60), kicked == null ? null : ObligationsWorld.Binding(kicked));
        }

        // [Constraint] moves the shared clock one Step each time every unfinished worker is parked in a wait, until all
        //   have answered; false if they never park, or are still working after Steps of controlled time (a minute,
        //   far beyond every backoff and idle bound here) or the real-time watchdog.
        private static bool Drive(SettlesExecutionObligationsSetup setup, params Task<DispatchSummary>[] workers)
        {
            DateTime limit = DateTime.UtcNow + Watchdog;
            for (int moved = 0; workers.Any(w => !w.IsCompleted); moved++)
            {
                if (DateTime.UtcNow > limit || moved >= Steps) return false;
                if (!setup.Clock.AwaitPending(() => workers.Count(w => !w.IsCompleted))) return false;
                if (workers.All(w => w.IsCompleted)) break;
                setup.Clock.Advance(Step);
            }
            return true;
        }

        // [Constraint] the kick answers Enqueued while its launch is still held, so the caller never waits for it; it
        //   submits exactly [--mega-shared-worker, root, execution id, activation id] under one cut of the box's
        //   LaunchBudget and no caller token, and reconciles, reads or writes nothing in the caller. A second kick
        //   while the attempt acts is Busy. Retire closes admission at once (a later kick is Closed) and answers Owed
        //   while the attempt still acts at its lapsed cut, then Retired once it returned, carrying that attempt's
        //   result.
        [Fact]
        public void Kick_LaunchesOnlyTheSharedWorkerVector_OffTheCallersPath_AndRetireJoinsThatAttempt()
        {
            using (var setup = new SettlesExecutionObligationsSetup())
            {
                ExecutionObligationsOffer box = setup.Compose();
                ExecutionBinding binding = ObligationsWorld.Binding("execution-1");
                setup.Processes.Hold();

                Assert.Equal(KickAnswer.Enqueued, box.Kick.Kick(new KickRequest(binding)));
                Assert.True(setup.Processes.AwaitLaunch(), "the admitted launch never started");
                Assert.Equal(KickAnswer.Busy, box.Kick.Kick(new KickRequest(binding)));
                IndependentLaunchRequest launch = Assert.Single(setup.Processes.Launches);
                Assert.Equal(new[] { "--mega-shared-worker", "C:\\mega box\\root", "execution-1", "activation-execution-1" }, launch.Arguments.ToArray());
                Assert.Equal(SettlesExecutionObligationsSetup.LaunchBudget, launch.Cut.Bound);
                Assert.False(Assert.Single(setup.Processes.LaunchTokens).CanBeCanceled);

                MonotonicCut lapsing = new MonotonicCut(setup.Clock.GetTimestamp(), TimeSpan.FromSeconds(1));
                setup.Clock.Advance(TimeSpan.FromSeconds(2));
                KickRetireAnswer owed = box.KickRetirement.Retire(lapsing, CancellationToken.None);
                Assert.Equal(KickRetireStatus.Owed, owed.Status);
                Assert.Equal(KickAnswer.Closed, box.Kick.Kick(new KickRequest(binding)));

                setup.Processes.Release();
                KickRetireAnswer retired = box.KickRetirement.Retire(Cut(setup), CancellationToken.None);
                Assert.Equal(KickRetireStatus.Retired, retired.Status);
                Assert.Equal(1, retired.Finished);
                Assert.Equal(IndependentLaunchDisposition.Launched, retired.Last.Disposition);
                Assert.Single(setup.Processes.Launches);
                Assert.Equal(new[] { "LaunchIndependent" }, setup.World.Journal);
            }
        }

        // [Constraint] the kicked execution is a killed host's, which no handoff names, so only the kicked-first rule
        //   reconciles it; a second execution's live handoff (Seal and Publish owed) is found by the census. The worker
        //   acquires the kicked execution before its first census, reconciles both through the box's own
        //   reconciliation (each sealed and published once, each grant released), backs off while the census it acted
        //   on still listed owed product work, and exits Idle after a clean census, the idle bound and a clean census
        //   again.
        [Fact]
        public void RunDispatch_ReconcilesTheKickedExecutionFirst_ThenWhatTheCensusFinds_AndExitsIdle()
        {
            using (var setup = new SettlesExecutionObligationsSetup())
            {
                setup.World.KilledHost("execution-1");
                WriterGrant live = setup.World.ReleasedLive("execution-2");
                ExecutionObligationsOffer box = setup.Compose();
                Assert.Equal(LiveHandoffStatus.HandoffBound, box.Handoff.OfferLiveHandoff(new LiveHandoffRequest(live, true, Cut(setup)), CancellationToken.None).Status);
                Assert.Equal(AuthorityReleaseStatus.Released, setup.Writer.Release(new ReleaseRequest(live, Cut(setup)), CancellationToken.None).Status);
                setup.World.ClearJournal();

                Task<DispatchSummary> worker = setup.StartWorker(box, Dispatch("execution-1", TimeSpan.FromSeconds(1)));
                Assert.True(Drive(setup, worker), "the worker never finished");
                DispatchSummary summary = worker.Result;
                Assert.Equal(DispatchExit.Idle, summary.Exit);
                Assert.Equal(2, summary.Reconciled);
                Assert.Equal(0, summary.StillPending);

                string[] journal = setup.World.Journal;
                Assert.True(Array.IndexOf(journal, "Acquire execution-1") < Array.IndexOf(journal, "Enumerate"), string.Join(" | ", journal));
                Assert.Equal(new[] { "Acquire execution-1", "Acquire execution-2" }, journal.Where(e => e.StartsWith("Acquire")).ToArray());
                foreach (string id in new[] { "execution-1", "execution-2" })
                {
                    WorldExecution execution = setup.World.Find(ObligationsWorld.Binding(id));
                    Assert.True(execution.SealedDigest == "manifest-" + id && execution.Publications == 1 && execution.Holder == null, id);
                }
                Assert.True(setup.World.Find(ObligationsWorld.Binding("execution-2")).Handoff.BoundEpoch == ObligationsWorld.LiveEpoch);
                Assert.True(journal.Count(e => e == "Enumerate") >= 3, string.Join(" | ", journal));
            }
        }

        // [Constraint] three boxes composed over one exclusion directory, as three worker processes on one data root.
        //   The first worker holds Run while it waits its idle bound. A second, kicked for a killed host's execution no
        //   census selects, takes Waiter and polls Run without reconciling anything. A third finds Waiter held and
        //   exits WaiterAlreadyPresent at once, reconciling nothing. When the first exits Idle and closes Run, the
        //   Waiter holder takes Run and reconciles the kick that coalesced on it, then exits Idle itself.
        [Fact]
        public void RunDispatch_TheWaiterHolderOwnsACoalescedKick_AndAThirdWorkerExitsAtOnce_OverRealLockFiles()
        {
            using (var setup = new SettlesExecutionObligationsSetup())
            {
                setup.World.KilledHost("execution-1");
                Task<DispatchSummary> first = setup.StartWorker(setup.Compose(), Dispatch("execution-1", TimeSpan.FromSeconds(2)));
                Assert.True(setup.Clock.AwaitPending(() => first.IsCompleted ? -1 : 1), "the first worker never parked holding Run");
                Assert.False(first.IsCompleted);

                setup.World.KilledHost("execution-2");
                Task<DispatchSummary> second = setup.StartWorker(setup.Compose(), Dispatch("execution-2", TimeSpan.FromSeconds(1)));
                Assert.True(setup.Clock.AwaitPending(() => second.IsCompleted ? -1 : 2), "the second worker never parked polling Run");

                Task<DispatchSummary> third = setup.StartWorker(setup.Compose(), Dispatch("execution-3", TimeSpan.FromSeconds(1)));
                Assert.True(third.Wait(AtOnce), "the third worker did not exit at once");
                Assert.Equal(DispatchExit.WaiterAlreadyPresent, third.Result.Exit);
                Assert.Equal(0, third.Result.Reconciled);
                Assert.Equal(new[] { "Acquire execution-1" }, setup.World.Journal.Where(e => e.StartsWith("Acquire")).ToArray());

                Assert.True(Drive(setup, first, second), "the workers never finished");
                Assert.Equal(DispatchExit.Idle, first.Result.Exit);
                Assert.Equal(1, first.Result.Reconciled);
                Assert.Equal(DispatchExit.Idle, second.Result.Exit);
                Assert.Equal(1, second.Result.Reconciled);
                Assert.Equal(new[] { "Acquire execution-1", "Acquire execution-2" }, setup.World.Journal.Where(e => e.StartsWith("Acquire")).ToArray());
                Assert.Equal(1, setup.World.Find(ObligationsWorld.Binding("execution-2")).Publications);
            }
        }
    }
}
