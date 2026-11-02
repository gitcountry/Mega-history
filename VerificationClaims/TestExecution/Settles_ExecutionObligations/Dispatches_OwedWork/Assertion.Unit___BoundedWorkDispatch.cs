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

        public void Dispose()
        {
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
            UnitFactory.CreateDispatch(storage, recovery, record, locks, 10, Long, TimeProvider.System,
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
            UnitFactory.CreateDispatch(storage, recovery, record, locks, 10, Long, TimeProvider.System,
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
            UnitFactory.CreateDispatch(storage, recovery, record, locks, 10, Long, TimeProvider.System,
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
            finally
            {
                recovery.Release();
            }
            Assert.True(pass.Join(Join));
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
            UnitFactory.CreateDispatch(storage, holderRecovery, record, locks, 10, Long, TimeProvider.System,
                out holder, out holderRetirement);
            IWorkDispatch successor;
            IWorkDispatchRetirement successorRetirement;
            UnitFactory.CreateDispatch(storage, successorRecovery, record, locks, 10, Long, TimeProvider.System,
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
            UnitFactory.CreateDispatch(storage, thirdRecovery, record, locks, 10, Long, TimeProvider.System,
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

        //◆ Observe actual owned launch/waiter exit and drain; no process-name kill or timeout-as-cleanup
        //◆ shortcut.
        //◇ Still owed: this names a retirement that races a native operation of the same owner still acting.
        //◇ Driving that needs an acquisition or enumeration held open inside the Mechanism, which no real file
        //◇ course can hold deterministically and no private hook may fake, so it stays a declared failing case.
        [Fact]
        public void Retire_KeepsUnjoinedNativeLaunchOrWaiterOwed()
        { throw new System.NotImplementedException(); }

        private static MonotonicCut Cut()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), Long);
        }
    }
}
