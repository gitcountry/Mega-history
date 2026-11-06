//◆ Checks one bounded dispatch pass: target first, real Run exclusion, bounded page and disclosed reads.
//◆ Best-known arts: counted-work testing; deterministic resource ownership; test-owned rendezvous.
//◇ Minimal sufficiency: One coalesced Run/Waiter protocol needs no permanent watcher or queue database.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork;
using Xunit;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    //◇ Every Busy and every held Run here is established by a second real DispatchFiles instance on the same
    //◇  real exclusion file: an instance's own memory alone cannot prove the OS refuses a competing open. The
    //◇  record and recovery sides are scripted, so no case claims an actual recovery, publication or record.
    public sealed class BoundedWorkDispatchTest : IDisposable
    {
        private static readonly TimeSpan Long = TimeSpan.FromHours(1);
        private static readonly TimeSpan Join = TimeSpan.FromSeconds(30);
        private readonly DispatchFilesRootSetup _root = new DispatchFilesRootSetup();
        //◆ Set once a held pass's join did not confirm its end; Dispose then retains the root instead
        //◆  of deleting it under a worker that may still act.
        private Thread _unjoinedPass;

        //◆ Deletes the owned root only once no held pass is left unjoined; otherwise retains it and
        //◆  reports the path, never a silent false success or a delete racing a live actor.
        public void Dispose()
        {
            if (_unjoinedPass != null)
                throw new InvalidOperationException(
                    "a dispatch pass did not join; the owned root is retained at " + _root.Path);
            _root.Dispose();
        }

        //◆ Positive rendezvous establishes real contenders; after release, accepted durable work receives a
        //◆ healthy attempt.
        [Fact]
        public void RunDispatch_CoalescesRunAndWaiterWithoutLosingBusyKickWork()
        {
            string locks = _root.Sub("locks-coalesce");
            var storage = new StorageRoot(_root.Sub("root-coalesce"));
            Directory.CreateDirectory(Path.Combine(storage.Identity, "alpha"));
            var binding = new ExecutionBinding(storage, "alpha", "activation-alpha");
            var record = new ScriptedRecordRead();
            var recovery = new ScriptedRecovery();
            record.Validates("alpha", binding);
            recovery.Answers("alpha", ReconcileStatus.Settled, false);
            IWorkDispatch dispatch;
            IWorkDispatchRetirement retirement;
            UnitFactory.CreateDispatch(storage, recovery, record, locks, 10, TimeProvider.System,
                out dispatch, out retirement);

            var contender = new DispatchFiles(locks, TimeProvider.System);
            Assert.Equal(WorkerExclusionStanding.Held, contender.AcquireRun(Cut(), CancellationToken.None));

            DispatchSummary busy = dispatch.RunDispatch(new RunDispatchRequest(binding, Cut()),
                CancellationToken.None);
            Assert.Equal(DispatchStanding.Pending, busy.Standing);
            Assert.Equal(0, busy.Visited);
            Assert.False(busy.NativeCustodyOwed);
            //◇ A deferred invocation attempts nothing at all, so the kicked work is neither consumed nor lost.
            Assert.Empty(recovery.Asked);

            Assert.Equal(ReaderCloseStatus.Retired, contender.CloseRun(Cut(), CancellationToken.None).Status);

            DispatchSummary healthy = dispatch.RunDispatch(new RunDispatchRequest(binding, Cut()),
                CancellationToken.None);
            Assert.Equal(DispatchStanding.Idle, healthy.Standing);
            Assert.Equal(1, healthy.Visited);
            Assert.Equal(1, healthy.Settled);
            Assert.True(healthy.TraversalComplete);
            Assert.False(healthy.Partial);
            //◇ The kicked target also appears as a folder of the same pass; attempting it twice would show here.
            Assert.Equal(1, recovery.AskedFor("alpha"));
            Assert.Equal(ReaderCloseStatus.Retired, retirement.Retire(Cut(), CancellationToken.None).Status);
        }

        //◆ Transient scarcity stays Pending and yields only after actual native tenure ends, avoiding retry
        //◆ spinning.
        [Fact]
        public void RunDispatch_YieldsRetiredPendingAttemptToHealthyWorkBeforeRetry()
        {
            string locks = _root.Sub("locks-yield");
            var storage = new StorageRoot(_root.Sub("root-yield"));
            Directory.CreateDirectory(Path.Combine(storage.Identity, "alpha"));
            Directory.CreateDirectory(Path.Combine(storage.Identity, "beta"));
            var alpha = new ExecutionBinding(storage, "alpha", "activation-alpha");
            var beta = new ExecutionBinding(storage, "beta", "activation-beta");
            var record = new ScriptedRecordRead();
            var recovery = new ScriptedRecovery();
            record.Validates("alpha", alpha);
            record.Validates("beta", beta);
            recovery.Answers("alpha", ReconcileStatus.Pending, false);
            recovery.Answers("alpha", ReconcileStatus.Settled, false);
            recovery.Answers("beta", ReconcileStatus.Settled, false);
            IWorkDispatch dispatch;
            IWorkDispatchRetirement retirement;
            UnitFactory.CreateDispatch(storage, recovery, record, locks, 10, TimeProvider.System,
                out dispatch, out retirement);

            DispatchSummary first = dispatch.RunDispatch(new RunDispatchRequest(alpha, Cut()),
                CancellationToken.None);
            Assert.Equal(DispatchStanding.Pending, first.Standing);
            Assert.Equal(2, first.Visited);
            Assert.Equal(1, first.Settled);
            Assert.Equal(1, first.Pending);
            Assert.True(first.TraversalComplete);
            //◇ One attempt of the pending target, and the healthy folder still reached: no retry spin.
            Assert.Equal(1, recovery.AskedFor("alpha"));
            Assert.Equal(1, recovery.AskedFor("beta"));

            DispatchSummary second = dispatch.RunDispatch(new RunDispatchRequest(alpha, Cut()),
                CancellationToken.None);
            Assert.Equal(DispatchStanding.Idle, second.Standing);
            Assert.Equal(2, second.Settled);
            Assert.Equal(0, second.Pending);
            //◇ The retry belongs to the next invocation, which its caller paces.
            Assert.Equal(2, recovery.AskedFor("alpha"));
            Assert.Equal(ReaderCloseStatus.Retired, retirement.Retire(Cut(), CancellationToken.None).Status);
        }

        //◆ A timed return/stop request cannot permit a second encoder inside still-held native custody.
        [Fact]
        public void RunDispatch_DoesNotYieldExclusionWhileNativeAttemptStillActs()
        {
            string locks = _root.Sub("locks-acting");
            var storage = new StorageRoot(_root.Sub("root-acting"));
            Directory.CreateDirectory(Path.Combine(storage.Identity, "alpha"));
            var binding = new ExecutionBinding(storage, "alpha", "activation-alpha");
            var record = new ScriptedRecordRead();
            var recovery = new ScriptedRecovery();
            record.Validates("alpha", binding);
            recovery.Answers("alpha", ReconcileStatus.Pending, true);
            IWorkDispatch dispatch;
            IWorkDispatchRetirement retirement;
            UnitFactory.CreateDispatch(storage, recovery, record, locks, 10, TimeProvider.System,
                out dispatch, out retirement);
            var contender = new DispatchFiles(locks, TimeProvider.System);

            DispatchSummary summary = null;
            recovery.Hold();
            var pass = new Thread(delegate ()
            {
                summary = dispatch.RunDispatch(new RunDispatchRequest(binding, Cut()), CancellationToken.None);
            });
            pass.IsBackground = true;
            pass.Start();
            try
            {
                Assert.True(recovery.AwaitEntered());
                //◇ The pass is inside its reconcile and still holds Run, so a competing owner is refused by
                //◇ the operating system, not by this instance's own memory.
                Assert.Equal(WorkerExclusionStanding.Busy, contender.AcquireRun(Cut(), CancellationToken.None));
            }
            catch (Exception primary)
            {
                string unconfirmed = ReleaseAndJoin(recovery, pass);
                if (unconfirmed != null) throw new AggregateException(unconfirmed, primary);
                throw;
            }
            string ended = ReleaseAndJoin(recovery, pass);
            if (ended != null) throw new InvalidOperationException(ended);
            Assert.Equal(DispatchStanding.Pending, summary.Standing);
            Assert.True(summary.NativeCustodyOwed);
            //◇ An ended pass does not give its Run place back: this worker keeps it for its process lifetime, so
            //◇ the competing owner is still refused by the operating system. Only the actual retirement releases
            //◇ it, which is what the earlier per-call close expectation was replaced by.
            Assert.Equal(WorkerExclusionStanding.Busy, contender.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(ReaderCloseStatus.Retired, retirement.Retire(Cut(), CancellationToken.None).Status);
            Assert.Equal(WorkerExclusionStanding.Held, contender.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(ReaderCloseStatus.Retired, contender.CloseRun(Cut(), CancellationToken.None).Status);
        }

        //◆ Count the actual reached discovery port; finite healthy profile and over-limit/failure are distinct.
        [Fact]
        public void RunDispatch_BoundsFolderDiscoveryAndDisclosesPartialOrFailedReads()
        {
            var storage = new StorageRoot(_root.Sub("root-bounds"));
            var ports = new ScriptedDispatchFiles();
            var record = new ScriptedRecordRead();
            var recovery = new ScriptedRecovery();
            record.Validates("a", new ExecutionBinding(storage, "a", "activation-a"));
            record.Validates("b", new ExecutionBinding(storage, "b", "activation-b"));
            record.Answers("c", RecordReadStatus.Unavailable);
            var dispatch = new WorkDispatch(storage, recovery, record, ports, ports, 7, TimeProvider.System);

            ports.Pages(ImmutableArray.Create("a", "b"), "b", false, false);
            DispatchSummary first = dispatch.RunDispatch(new RunDispatchRequest(null, Cut()),
                CancellationToken.None);
            Assert.Equal(1, ports.Reads);
            Assert.Equal(7, ports.Bounds[0]);
            Assert.Null(ports.Cursors[0]);
            Assert.Equal(2, first.Visited);
            Assert.Equal(2, first.Settled);
            Assert.False(first.TraversalComplete);
            Assert.False(first.Partial);
            //◇ A pass gives up its queued place and keeps its Run place: that retained place is the coalescing.
            Assert.Equal(0, ports.RunCloses);
            Assert.Equal(1, ports.WaiterCloses);

            ports.Pages(ImmutableArray.Create("c"), "c", false, true);
            DispatchSummary second = dispatch.RunDispatch(new RunDispatchRequest(null, Cut()),
                CancellationToken.None);
            //◇ The cursor advanced to the page's own continuation rather than restarting the listing.
            Assert.Equal("b", ports.Cursors[1]);
            Assert.True(second.Partial);
            Assert.False(second.TraversalComplete);
            Assert.Equal(1, second.Visited);
            //◇ A read the reader did not establish is observed and disclosed, never counted as settled work.
            Assert.Equal(0, second.Settled);

            ports.Pages(ImmutableArray<string>.Empty, null, true, false);
            DispatchSummary third = dispatch.RunDispatch(new RunDispatchRequest(null, Cut()),
                CancellationToken.None);
            Assert.True(third.TraversalComplete);
            Assert.False(third.Partial);
            Assert.Equal(DispatchStanding.Idle, third.Standing);

            ports.Pages(ImmutableArray.Create("a"), "a", false, false);
            dispatch.RunDispatch(new RunDispatchRequest(null, Cut()), CancellationToken.None);
            //◇ A completed traversal starts the next pass at the beginning of the listing again.
            Assert.Null(ports.Cursors[3]);
        }

        //◆ The pass-cut law itself, not a collaborator's say-so: one real cut is stamped healthy, this case's
        //◆  own scenario knowledge places a real elapsed-time advance immediately before the already-observed
        //◆  reconcile of beta (never a counted read, so an innocuous extra read anywhere cannot move this to
        //◆  the wrong step), and the honoring recovery below measures the SAME cut against the SAME clock and
        //◆  answers Expired only because it actually has, never because a case told it to. The pass stops
        //◆  there, settles nothing further, and leaves its continuation exactly where it was.
        //◇ The control is a FRESH cut, stamped after the advance, so it reads healthy throughout its own pass:
        //◇ the identical page served again, the same unadvanced cursor recorded twice, and this time every
        //◇ name settles, completing the traversal. Every cut the recovery substitute was asked about is
        //◇ recorded, so this proves the SAME cut reached it across both calls of one pass, and a materially
        //◇ different one reached it in the next.
        [Fact]
        public void RunDispatch_StopsAtAGenuinelyLapsedCut_AndAFreshCutOverTheSamePageThenProgresses()
        {
            var storage = new StorageRoot(_root.Sub("root-cut"));
            var ports = new ScriptedDispatchFiles();
            var record = new ScriptedRecordRead();
            var clock = new AdvanceableDispatchClock();
            var recovery = new CutHonoringRecovery(clock);
            record.Validates("alpha", new ExecutionBinding(storage, "alpha", "activation-alpha"));
            record.Validates("beta", new ExecutionBinding(storage, "beta", "activation-beta"));
            recovery.Answers("alpha", ReconcileStatus.Settled);
            recovery.Answers("beta", ReconcileStatus.Settled);
            var dispatch = new WorkDispatch(storage, recovery, record, ports, ports, 10, clock);

            //◆ This case's own scenario knowledge, not the substitute's: the real lapse belongs immediately
            //◆  before beta is actually reconciled, named by its own execution id rather than by counting
            //◆  reads, and fires exactly once for this one pass.
            recovery.BeforeCutReading = executionId =>
            {
                if (executionId == "alpha") clock.Advance(TimeSpan.FromTicks(1));
                else if (executionId == "beta") clock.Advance(TimeSpan.FromDays(1));
            };
            var cut1 = new MonotonicCut(clock.GetTimestamp(), Long);
            ports.Pages(ImmutableArray.Create("alpha", "beta"), null, true, false);
            DispatchSummary exhausted = dispatch.RunDispatch(new RunDispatchRequest(null, cut1),
                CancellationToken.None);
            Assert.Equal(DispatchStanding.Expired, exhausted.Standing);
            Assert.Equal(2, exhausted.Visited);
            Assert.Equal(1, exhausted.Settled);
            Assert.False(exhausted.TraversalComplete);
            Assert.False(exhausted.Partial);
            Assert.Null(ports.Cursors[0]);
            Assert.Equal(2, recovery.Asked.Count);
            //◇ The SAME originally stamped cut reached the recovery substitute for both names of this pass.
            Assert.Equal(cut1.EntryTimestamp, recovery.Asked[0].EntryTimestamp);
            Assert.Equal(cut1.EntryTimestamp, recovery.Asked[1].EntryTimestamp);

            //◆ Disarmed before this second pass, so its own reconcile of beta reads this clock, genuinely
            //◆  healthy, and never advances it again; the cut below is stamped after the one real advance
            //◆  above, so it carries the clock's now-advanced reading and reads healthy against itself
            //◆  throughout this whole pass.
            recovery.BeforeCutReading = null;
            var cut2 = new MonotonicCut(clock.GetTimestamp(), Long);
            Assert.NotEqual(cut1.EntryTimestamp, cut2.EntryTimestamp);
            ports.Pages(ImmutableArray.Create("alpha", "beta"), null, true, false);
            DispatchSummary healthy = dispatch.RunDispatch(new RunDispatchRequest(null, cut2),
                CancellationToken.None);
            //◇ The same unadvanced continuation reached the folder again: nothing this cut cost was skipped.
            Assert.Null(ports.Cursors[1]);
            Assert.Equal(DispatchStanding.Idle, healthy.Standing);
            Assert.Equal(2, healthy.Visited);
            Assert.Equal(2, healthy.Settled);
            Assert.True(healthy.TraversalComplete);
            Assert.False(healthy.Partial);
            Assert.Equal(4, recovery.Asked.Count);
            Assert.Equal(cut2.EntryTimestamp, recovery.Asked[2].EntryTimestamp);
            Assert.Equal(cut2.EntryTimestamp, recovery.Asked[3].EntryTimestamp);
        }

        //◆ A reconcile that answers unavailable while still NAMING its own owed obligation is work this worker
        //◆ cannot advance, not an untrusted read: a completed traversal reaching only such work is Unavailable,
        //◆ so its caller can finish honestly instead of reading a still-owed root as quiet.
        //◇ The control is the same folder and the same completed page answered Settled, which is Idle, so the
        //◇ standing follows the reconcile's own named owed answer and not every pass that settles nothing new.
        [Fact]
        public void RunDispatch_ReportsUnavailable_WhenItsCompletedTraversalReachedOnlyBlockedWork()
        {
            var storage = new StorageRoot(_root.Sub("root-blocked"));
            var ports = new ScriptedDispatchFiles();
            var record = new ScriptedRecordRead();
            var recovery = new ScriptedRecovery();
            record.Validates("alpha", new ExecutionBinding(storage, "alpha", "activation-alpha"));
            recovery.Owes("alpha", ReconcileStatus.Unavailable, ReconcilePending.FinalizationOwed, true);
            var dispatch = new WorkDispatch(storage, recovery, record, ports, ports, 5, TimeProvider.System);

            ports.Pages(ImmutableArray.Create("alpha"), null, true, false);
            DispatchSummary blocked = dispatch.RunDispatch(new RunDispatchRequest(null, Cut()),
                CancellationToken.None);
            Assert.Equal(DispatchStanding.Unavailable, blocked.Standing);
            //◇ It was actually reached and its answer trusted: counted as visited, owed by neither the pending
            //◇ nor the settled count, and disclosed as no partial read.
            Assert.Equal(1, blocked.Visited);
            Assert.Equal(0, blocked.Pending);
            Assert.Equal(0, blocked.Settled);
            Assert.True(blocked.TraversalComplete);
            Assert.False(blocked.Partial);
            //◇ Its disclosed custody still travels, so no caller reads this standing as custody handed back.
            Assert.True(blocked.NativeCustodyOwed);
            Assert.Equal(1, recovery.AskedFor("alpha"));

            var settling = new ScriptedRecovery();
            settling.Answers("alpha", ReconcileStatus.Settled, false);
            var settled = new WorkDispatch(storage, settling, record, ports, ports, 5, TimeProvider.System);
            ports.Pages(ImmutableArray.Create("alpha"), null, true, false);
            DispatchSummary healthy = settled.RunDispatch(new RunDispatchRequest(null, Cut()),
                CancellationToken.None);
            Assert.Equal(DispatchStanding.Idle, healthy.Standing);
            Assert.True(healthy.TraversalComplete);
        }

        //◆ Blocked work never swallows work that can still progress: reached eligible work and Busy both keep
        //◆ this pass runnable Pending. And one blocked pass certifies no root — its own traversal and trust
        //◆ standings travel unchanged, so an incomplete or untrusted page is reached again, never abandoned.
        [Fact]
        public void RunDispatch_KeepsProgressableWorkRunnable_AndCertifiesNoRootFromOneBlockedPass()
        {
            var storage = new StorageRoot(_root.Sub("root-mixed"));
            var ports = new ScriptedDispatchFiles();
            var record = new ScriptedRecordRead();
            var recovery = new ScriptedRecovery();
            record.Validates("record-blocked", new ExecutionBinding(storage, "record-blocked", "activation-1"));
            record.Validates("video-eligible", new ExecutionBinding(storage, "video-eligible", "activation-2"));
            record.Answers("untrusted", RecordReadStatus.Unavailable);
            recovery.Owes("record-blocked", ReconcileStatus.Unavailable, ReconcilePending.FinalizationOwed, true);
            recovery.Answers("video-eligible", ReconcileStatus.Pending, true);
            var dispatch = new WorkDispatch(storage, recovery, record, ports, ports, 5, TimeProvider.System);

            //◆ A mixed root: the blocked record does not hide the still-eligible video work, and both of them
            //◆  were actually attempted in that one pass.
            ports.Pages(ImmutableArray.Create("record-blocked", "video-eligible"), null, true, false);
            DispatchSummary mixed = dispatch.RunDispatch(new RunDispatchRequest(null, Cut()),
                CancellationToken.None);
            Assert.Equal(DispatchStanding.Pending, mixed.Standing);
            Assert.Equal(2, mixed.Visited);
            Assert.Equal(1, mixed.Pending);
            Assert.True(mixed.TraversalComplete);
            Assert.Equal(1, recovery.AskedFor("record-blocked"));
            Assert.Equal(1, recovery.AskedFor("video-eligible"));

            //◆ This standing answers for the PASS, never for the root: an incomplete page of blocked work
            //◆  alone still reports its own traversal as unfinished, so no caller may conclude the root from
            //◆  it while pages it has not reached may hold eligible work.
            ports.Pages(ImmutableArray.Create("record-blocked"), "record-blocked", false, false);
            DispatchSummary unfinished = dispatch.RunDispatch(new RunDispatchRequest(null, Cut()),
                CancellationToken.None);
            Assert.Equal(DispatchStanding.Unavailable, unfinished.Standing);
            Assert.False(unfinished.TraversalComplete);
            Assert.False(unfinished.Partial);
            //◇ It reached one, which is what separates this standing from a request this dispatcher could not
            //◇ act on at all.
            Assert.Equal(1, unfinished.Visited);

            //◆ A read this pass could not trust is disclosed Partial beside that standing and certifies no
            //◆  complete traversal, so an untrusted observation is never read as a blocked root.
            ports.Pages(ImmutableArray.Create("record-blocked", "untrusted"), null, true, true);
            DispatchSummary untrusted = dispatch.RunDispatch(new RunDispatchRequest(null, Cut()),
                CancellationToken.None);
            Assert.True(untrusted.Partial);
            Assert.False(untrusted.TraversalComplete);
            Assert.Equal(0, untrusted.Pending);

            //◆ An execution another activation still holds answers Busy, which is live work progressing
            //◆  elsewhere: it stays runnable Pending and is never read as blocked.
            var contended = new ScriptedRecovery();
            contended.Answers("record-blocked", ReconcileStatus.Busy, true);
            var busyDispatch = new WorkDispatch(storage, contended, record, ports, ports, 5,
                TimeProvider.System);
            ports.Pages(ImmutableArray.Create("record-blocked"), null, true, false);
            DispatchSummary busy = busyDispatch.RunDispatch(new RunDispatchRequest(null, Cut()),
                CancellationToken.None);
            Assert.Equal(DispatchStanding.Pending, busy.Standing);
            Assert.Equal(1, busy.Pending);
        }

        //◆ The queued successor reaches durable work on its own paced call, with no later kick, and the place it
        //◆ gives up when it takes Run is reservable again by a late worker.
        [Fact]
        public void RunDispatch_QueuedSuccessorProgressesWithoutALaterKickAndFreesItsWaiter()
        {
            string locks = _root.Sub("locks-successor");
            var storage = new StorageRoot(_root.Sub("root-successor"));
            Directory.CreateDirectory(Path.Combine(storage.Identity, "alpha"));
            var binding = new ExecutionBinding(storage, "alpha", "activation-alpha");
            var record = new ScriptedRecordRead();
            record.Validates("alpha", binding);
            var holderRecovery = new ScriptedRecovery();
            var successorRecovery = new ScriptedRecovery();
            holderRecovery.Answers("alpha", ReconcileStatus.Settled, false);
            successorRecovery.Answers("alpha", ReconcileStatus.Settled, false);
            IWorkDispatch holder;
            IWorkDispatchRetirement holderRetirement;
            UnitFactory.CreateDispatch(storage, holderRecovery, record, locks, 10, TimeProvider.System,
                out holder, out holderRetirement);
            IWorkDispatch successor;
            IWorkDispatchRetirement successorRetirement;
            UnitFactory.CreateDispatch(storage, successorRecovery, record, locks, 10, TimeProvider.System,
                out successor, out successorRetirement);

            Assert.Equal(DispatchStanding.Idle,
                holder.RunDispatch(new RunDispatchRequest(binding, Cut()), CancellationToken.None).Standing);
            DispatchSummary queued = successor.RunDispatch(new RunDispatchRequest(binding, Cut()),
                CancellationToken.None);
            Assert.Equal(DispatchStanding.Pending, queued.Standing);
            Assert.Equal(0, queued.Visited);
            Assert.Empty(successorRecovery.Asked);

            //◇ The Run holder's own process ends, which is the only thing that gives its place back.
            Assert.Equal(ReaderCloseStatus.Retired,
                holderRetirement.Retire(Cut(), CancellationToken.None).Status);

            //◇ No later kick and no other caller: the successor's own paced call names no kicked execution, and
            //◇ it still reaches the durable folder work.
            DispatchSummary progressed = successor.RunDispatch(new RunDispatchRequest(null, Cut()),
                CancellationToken.None);
            Assert.Equal(DispatchStanding.Idle, progressed.Standing);
            Assert.Equal(1, progressed.Visited);
            Assert.Equal(1, progressed.Settled);
            Assert.True(progressed.TraversalComplete);
            Assert.Equal(1, successorRecovery.AskedFor("alpha"));

            //◇ Taking Run released its queued place, so one late worker can reserve that successor place again
            //◇ while the sweeping worker keeps Run.
            var late = new DispatchFiles(locks, TimeProvider.System);
            Assert.Equal(WorkerExclusionStanding.Held, late.AcquireWaiter(Cut(), CancellationToken.None));
            Assert.Equal(WorkerExclusionStanding.Busy, late.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(ReaderCloseStatus.Retired, late.Retire(Cut(), CancellationToken.None).Status);
            Assert.Equal(ReaderCloseStatus.Retired,
                successorRetirement.Retire(Cut(), CancellationToken.None).Status);
        }

        //◆ A worker that holds neither place is told so and sweeps nothing, leaving both real holders intact.
        [Fact]
        public void RunDispatch_ThirdWorkerHoldingNeitherIsCoalescedAndSweepsNothing()
        {
            string locks = _root.Sub("locks-coalesced");
            var storage = new StorageRoot(_root.Sub("root-coalesced"));
            Directory.CreateDirectory(Path.Combine(storage.Identity, "alpha"));
            var binding = new ExecutionBinding(storage, "alpha", "activation-alpha");
            var record = new ScriptedRecordRead();
            record.Validates("alpha", binding);
            var runHolder = new DispatchFiles(locks, TimeProvider.System);
            var successorHolder = new DispatchFiles(locks, TimeProvider.System);
            Assert.Equal(WorkerExclusionStanding.Held, runHolder.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(WorkerExclusionStanding.Held,
                successorHolder.AcquireWaiter(Cut(), CancellationToken.None));
            var thirdRecovery = new ScriptedRecovery();
            IWorkDispatch third;
            IWorkDispatchRetirement thirdRetirement;
            UnitFactory.CreateDispatch(storage, thirdRecovery, record, locks, 10, TimeProvider.System,
                out third, out thirdRetirement);

            DispatchSummary coalesced = third.RunDispatch(new RunDispatchRequest(binding, Cut()),
                CancellationToken.None);
            Assert.Equal(DispatchStanding.Coalesced, coalesced.Standing);
            Assert.Equal(0, coalesced.Visited);
            Assert.Equal(0, coalesced.Settled);
            Assert.Equal(0, coalesced.Pending);
            Assert.False(coalesced.TraversalComplete);
            Assert.False(coalesced.Partial);
            Assert.False(coalesced.NativeCustodyOwed);
            //◇ It attempted nothing at all: neither the record reader nor recovery was reached.
            Assert.Empty(record.Asked);
            Assert.Empty(thirdRecovery.Asked);

            Assert.Equal(ReaderCloseStatus.Retired, thirdRetirement.Retire(Cut(), CancellationToken.None).Status);
            //◇ Retiring a worker that held neither place gives back nothing and leaves both owners holding.
            Assert.Equal(WorkerExclusionStanding.Held, runHolder.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(WorkerExclusionStanding.Held,
                successorHolder.AcquireWaiter(Cut(), CancellationToken.None));
            Assert.Equal(ReaderCloseStatus.Retired, runHolder.Retire(Cut(), CancellationToken.None).Status);
            Assert.Equal(ReaderCloseStatus.Retired,
                successorHolder.Retire(Cut(), CancellationToken.None).Status);
        }

        //◆ A release of the queued place that did not end is disclosed as owed custody, and the pass still
        //◆ sweeps healthily rather than refusing its work.
        [Fact]
        public void RunDispatch_DisclosesCustodyWhenReleasingTheQueuedWaiterFails()
        {
            var storage = new StorageRoot(_root.Sub("root-release-fault"));
            var ports = new ScriptedDispatchFiles();
            var record = new ScriptedRecordRead();
            var recovery = new ScriptedRecovery();
            ports.WaiterClose = ReaderCloseStatus.Owed;
            ports.Pages(ImmutableArray<string>.Empty, null, true, false);
            var dispatch = new WorkDispatch(storage, recovery, record, ports, ports, 5, TimeProvider.System);

            DispatchSummary summary = dispatch.RunDispatch(new RunDispatchRequest(null, Cut()),
                CancellationToken.None);
            Assert.True(summary.NativeCustodyOwed);
            Assert.Equal(DispatchStanding.Idle, summary.Standing);
            Assert.True(summary.TraversalComplete);
            Assert.Equal(1, ports.WaiterCloses);
            Assert.Equal(0, ports.RunCloses);
        }

        //◆ Retirement observes only its own native acquisitions, closes and enumeration; a caller's reconcile
        //◆  still acting elsewhere is not this owner's custody to track. A real held reconcile proves exactly
        //◆  that scope: Retire truthfully reports Retired because nothing of its own remains unsettled, the
        //◆  real Run handle it actually closed is immediately reservable by a fresh worker, and the
        //◆  still-acting pass's own later native step is honestly refused once admission has actually closed
        //◆  under it -- disclosed Partial with TraversalComplete false, never a silently claimed healthy sweep.
        //◇ The held collaborator is a managed reconcile, which this unit's own call order reaches only after
        //◇  every DispatchFiles-owned native step of that same pass already returned and reset its acting
        //◇  claim. The opposite window, a retirement meeting this owner's own native open still in flight, is
        //◇  established on real OS custody by
        //◇  DispatchFilesUnitTest.Retire_KeepsOwnRunCustodyOwedWhileItsNativeOpenActs_AndIssuesNoPlaceAfterwards.
        [Fact]
        public void Retire_ClosesOwnCustodyAndRefusesTheLaterSweep_WhileACallersReconcileStillActs()
        {
            string locks = _root.Sub("locks-retire-race");
            var storage = new StorageRoot(_root.Sub("root-retire-race"));
            Directory.CreateDirectory(Path.Combine(storage.Identity, "alpha"));
            var binding = new ExecutionBinding(storage, "alpha", "activation-alpha");
            var record = new ScriptedRecordRead();
            var recovery = new ScriptedRecovery();
            record.Validates("alpha", binding);
            recovery.Answers("alpha", ReconcileStatus.Settled, false);
            IWorkDispatch dispatch;
            IWorkDispatchRetirement retirement;
            UnitFactory.CreateDispatch(storage, recovery, record, locks, 10, TimeProvider.System,
                out dispatch, out retirement);
            var contender = new DispatchFiles(locks, TimeProvider.System);

            DispatchSummary summary = null;
            recovery.Hold();
            var pass = new Thread(delegate ()
            {
                summary = dispatch.RunDispatch(new RunDispatchRequest(binding, Cut()), CancellationToken.None);
            });
            pass.IsBackground = true;
            pass.Start();
            try
            {
                Assert.True(recovery.AwaitEntered());
                //◇ The pass's own AcquireRun and CloseWaiter already ended before it ever reached the one
                //◇ held call this Unit can drive, so nothing of this owner's own native state is acting right
                //◇ now: Retire truthfully closes the real Run handle rather than falsely reporting it owed.
                Assert.Equal(ReaderCloseStatus.Retired, retirement.Retire(Cut(), CancellationToken.None).Status);
                //◇ The handle this Retire actually closed is a real OS release, immediately reservable by a
                //◇ fresh worker, never a place merely marked given back.
                Assert.Equal(WorkerExclusionStanding.Held, contender.AcquireRun(Cut(), CancellationToken.None));
                Assert.Equal(ReaderCloseStatus.Retired, contender.CloseRun(Cut(), CancellationToken.None).Status);
            }
            catch (Exception primary)
            {
                string unconfirmed = ReleaseAndJoin(recovery, pass);
                if (unconfirmed != null) throw new AggregateException(unconfirmed, primary);
                throw;
            }
            string ended = ReleaseAndJoin(recovery, pass);
            if (ended != null) throw new InvalidOperationException(ended);

            //◆ The still-acting pass resumes once released, reaches its own later native step and finds this
            //◆  owner's admission already closed underneath it.
            Assert.Equal(1, summary.Visited);
            Assert.Equal(1, summary.Settled);
            Assert.Equal(0, summary.Pending);
            Assert.True(summary.Partial);
            Assert.False(summary.TraversalComplete);
            Assert.False(summary.NativeCustodyOwed);
            Assert.Equal(DispatchStanding.Idle, summary.Standing);

            //◆ Independent healthy progress and cleanup: a fresh worker on the same real exclusion files, after
            //◆  the prior owner's actual close, sweeps and retires cleanly.
            var freshRecovery = new ScriptedRecovery();
            freshRecovery.Answers("alpha", ReconcileStatus.Settled, false);
            IWorkDispatch freshDispatch;
            IWorkDispatchRetirement freshRetirement;
            UnitFactory.CreateDispatch(storage, freshRecovery, record, locks, 10, TimeProvider.System,
                out freshDispatch, out freshRetirement);
            DispatchSummary healthy = freshDispatch.RunDispatch(new RunDispatchRequest(binding, Cut()),
                CancellationToken.None);
            Assert.Equal(DispatchStanding.Idle, healthy.Standing);
            Assert.True(healthy.TraversalComplete);
            Assert.False(healthy.Partial);
            Assert.Equal(ReaderCloseStatus.Retired, freshRetirement.Retire(Cut(), CancellationToken.None).Status);
        }

        //◆ Releases a held reconcile and joins its pass within this class's own bound, reporting what
        //◆  stays unconfirmed: null only once the thread actually ended. An unjoined pass is recorded
        //◆  in `_unjoinedPass`, read by this instance's own Dispose.
        private string ReleaseAndJoin(ScriptedRecovery recovery, Thread pass)
        {
            string failure = null;
            try { recovery.Release(); }
            catch (Exception released)
            { failure = "releasing the held reconcile failed: " + released.Message; }
            if (!pass.Join(Join))
            {
                _unjoinedPass = pass;
                return Combined(failure,
                    "the dispatch pass did not join within its bound, so its thread may still act");
            }
            return failure;
        }

        private static string Combined(string first, string second)
        {
            if (first == null) return second;
            return first + "; " + second;
        }

        private static MonotonicCut Cut()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), Long);
        }
    }
}
