//◆ Scope: Checks one bounded dispatch pass: target first, real Run exclusion, bounded page and disclosed reads.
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
    //◆ Scope:
    //◆   Covers:     Observe Run exclusion with a second real DispatchFiles instance on the same file. Record and
    //◆               recovery responses are scripted.
    //◆   Excludes:   Actual reconciliation, publication or Record writes.
    public sealed class BoundedWorkDispatchTest : IDisposable
    {
        private static readonly TimeSpan Long = TimeSpan.FromHours(1);
        private static readonly TimeSpan Join = TimeSpan.FromSeconds(30);
        private readonly DispatchFilesRootSetup _root = new DispatchFilesRootSetup();
        //◆ Invariant:    An unconfirmed join keeps the owned root and reports its path. Only an ended pass permits
        //◆               removal.
        private Thread _unjoinedPass;

        public void Dispose()
        {
            if (_unjoinedPass != null)
                throw new InvalidOperationException(
                    "a dispatch pass did not join; the owned root is retained at " + _root.Path);
            _root.Dispose();
        }

        //◆ Scope:
        //◆   Covers:     Current dispatch classification and fresh rereads of scripted authenticated-format standing.
        //◆   Excludes:   Physical head authentication and actual shared-worker retirement.
        [Fact]
        public void RunDispatch_ClassifiesOnlyAnAuthenticatedUnsupportedHeadAsBlocked_AndReadsItAgainNextPass()
        {
            var storage = new StorageRoot(_root.Sub("unsupported-head"));
            var record = new ScriptedRecordRead();
            var recovery = new ScriptedRecovery();
            var files = new ScriptedDispatchFiles();
            var dispatch = new WorkDispatch(storage, recovery, record, files, files, 7, TimeProvider.System);
            record.Answers("alpha", RecordReadStatus.Unavailable, RecordFault.Corrupt, unsupportedFormat: true);
            record.Validates("beta", new ExecutionBinding(storage, "beta", "activation-beta"));
            recovery.Answers("beta", ReconcileStatus.Settled, false);
            files.Pages(ImmutableArray.Create("alpha", "beta"), null, true, false);

            DispatchSummary blocked = dispatch.RunDispatch(new RunDispatchRequest(null, Cut()), CancellationToken.None);
            Assert.Equal(DispatchStanding.Unavailable, blocked.Standing);
            Assert.True(blocked.TraversalComplete);
            Assert.False(blocked.Partial);
            Assert.Equal(2, blocked.Visited);
            Assert.Equal(1, blocked.Settled);
            Assert.Equal(0, blocked.Pending);
            Assert.Equal(0, recovery.AskedFor("alpha"));
            Assert.Equal(1, recovery.AskedFor("beta"));

            record.Answers("alpha", RecordReadStatus.Unavailable, RecordFault.Corrupt);
            files.Pages(ImmutableArray.Create("alpha", "beta"), null, true, false);
            DispatchSummary damaged = dispatch.RunDispatch(new RunDispatchRequest(null, Cut()), CancellationToken.None);
            Assert.True(damaged.Partial);
            Assert.False(damaged.TraversalComplete);

            record.Validates("alpha", new ExecutionBinding(storage, "alpha", "activation-alpha"));
            recovery.Answers("alpha", ReconcileStatus.Settled, false);
            files.Pages(ImmutableArray.Create("alpha", "beta"), null, true, false);
            DispatchSummary healed = dispatch.RunDispatch(new RunDispatchRequest(null, Cut()), CancellationToken.None);
            Assert.Equal(DispatchStanding.Idle, healed.Standing);
            Assert.True(healed.TraversalComplete);
            Assert.False(healed.Partial);
            Assert.Equal(2, healed.Settled);
            Assert.Equal(1, recovery.AskedFor("alpha"));
            Assert.Equal(new[] { "alpha", "beta", "alpha", "beta", "alpha", "beta" }, record.Asked);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Observe the real Run holder and the competing caller before releasing custody.
        //◇   Because:    The deferred invocation consumes no work. The healthy retry must reach the kicked target once
        //◇               even when it also appears in the folder page.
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
            UnitFactory.CreateDispatch(storage, recovery, record, locks, 10, TimeProvider.System,
                out IWorkDispatch dispatch, out IWorkDispatchRetirement retirement);
            _root.Own(retirement);

            var contender = _root.Own(new DispatchFiles(locks, TimeProvider.System));
            Assert.Equal(WorkerExclusionStanding.Held, contender.AcquireRun(Cut(), CancellationToken.None));

            DispatchSummary busy = dispatch.RunDispatch(new RunDispatchRequest(binding, Cut()),
                CancellationToken.None);
            Assert.Equal(DispatchStanding.Pending, busy.Standing);
            Assert.Equal(0, busy.Visited);
            Assert.False(busy.NativeCustodyOwed);
            Assert.Empty(recovery.Asked);

            Assert.Equal(ReaderCloseStatus.Retired, contender.Retire(Cut(), CancellationToken.None).Status);

            DispatchSummary healthy = dispatch.RunDispatch(new RunDispatchRequest(binding, Cut()),
                CancellationToken.None);
            Assert.Equal(DispatchStanding.Idle, healthy.Standing);
            Assert.Equal(1, healthy.Visited);
            Assert.Equal(1, healthy.Settled);
            Assert.True(healthy.TraversalComplete);
            Assert.False(healthy.Partial);
            Assert.Equal(1, recovery.AskedFor("alpha"));
            Assert.Equal(ReaderCloseStatus.Retired, retirement.Retire(Cut(), CancellationToken.None).Status);
        }

        //◆ Scope:        Observe one pending target attempt and still reach a healthy folder in the same pass. Retry is
        //◆               paced by the next invocation.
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
            UnitFactory.CreateDispatch(storage, recovery, record, locks, 10, TimeProvider.System,
                out IWorkDispatch dispatch, out IWorkDispatchRetirement retirement);
            _root.Own(retirement);

            DispatchSummary first = dispatch.RunDispatch(new RunDispatchRequest(alpha, Cut()),
                CancellationToken.None);
            Assert.Equal(DispatchStanding.Pending, first.Standing);
            Assert.Equal(2, first.Visited);
            Assert.Equal(1, first.Settled);
            Assert.Equal(1, first.Pending);
            Assert.True(first.TraversalComplete);
            Assert.Equal(1, recovery.AskedFor("alpha"));
            Assert.Equal(1, recovery.AskedFor("beta"));

            DispatchSummary second = dispatch.RunDispatch(new RunDispatchRequest(alpha, Cut()),
                CancellationToken.None);
            Assert.Equal(DispatchStanding.Idle, second.Standing);
            Assert.Equal(2, second.Settled);
            Assert.Equal(0, second.Pending);
            Assert.Equal(2, recovery.AskedFor("alpha"));
            Assert.Equal(ReaderCloseStatus.Retired, retirement.Retire(Cut(), CancellationToken.None).Status);
        }

        //◆ Scope:
        //◆   Covers:     Each binding reaches Recovery with the activation host Record discovered for it, for the
        //◆               kicked target and for a name the folder sweep reached.
        //◆   Excludes:   What Recovery does with that host, which its own cases cover.
        [Fact]
        public void RunDispatch_PassesEachDiscoveredActivationHost_ForTheKickedTargetAndASweptName()
        {
            string locks = _root.Sub("locks-host");
            var storage = new StorageRoot(_root.Sub("root-host"));
            Directory.CreateDirectory(Path.Combine(storage.Identity, "alpha"));
            Directory.CreateDirectory(Path.Combine(storage.Identity, "beta"));
            var alpha = new ExecutionBinding(storage, "alpha", "activation-alpha");
            var beta = new ExecutionBinding(storage, "beta", "activation-beta");
            var alphaHost = new ParticipantIdentity(777, new DateTimeOffset(2026, 11, 1, 11, 30, 0, TimeSpan.Zero),
                "runtime-host");
            var betaHost = new ParticipantIdentity(888, new DateTimeOffset(2026, 11, 1, 12, 15, 0, TimeSpan.Zero),
                "runtime-host");
            var record = new ScriptedRecordRead();
            var recovery = new ScriptedRecovery();
            record.Validates("alpha", alpha, alphaHost);
            record.Validates("beta", beta, betaHost);
            UnitFactory.CreateDispatch(storage, recovery, record, locks, 10, TimeProvider.System,
                out IWorkDispatch dispatch, out IWorkDispatchRetirement retirement);
            _root.Own(retirement);

            try
            {
                DispatchSummary summary = dispatch.RunDispatch(new RunDispatchRequest(alpha, Cut()),
                    CancellationToken.None);
                Assert.Equal(2, summary.Visited);
                Assert.Equal(1, recovery.AskedFor("alpha"));
                Assert.Equal(1, recovery.AskedFor("beta"));
                Assert.Same(alphaHost, recovery.HostAskedFor("alpha"));
                Assert.Same(betaHost, recovery.HostAskedFor("beta"));
            }
            catch (Exception primary)
            {
                Exception unretired = RetiredAfterFailure(retirement);
                if (unretired != null) throw new AggregateException(primary, unretired);
                throw;
            }
            Assert.Equal(ReaderCloseStatus.Retired, retirement.Retire(Cut(), CancellationToken.None).Status);
        }

        //◆ Duty:
        //◆   Actor:      The arrangement.
        //◆   Do:         Retire a failed case's dispatcher so its real Run exclusion does not outlive the case.
        //◆               Return a failed or unsettled retirement for the caller to report beside its own failure.
        private static Exception RetiredAfterFailure(IWorkDispatchRetirement retirement)
        {
            try
            {
                ReaderCloseStatus status = retirement.Retire(Cut(), CancellationToken.None).Status;
                if (status == ReaderCloseStatus.Retired) return null;
                return new InvalidOperationException("the failed case's dispatcher answered " + status
                    + " to retirement, so its Run exclusion may still be held");
            }
            catch (Exception failure)
            {
                return failure;
            }
        }

        //◆ Scope:
        //◆   Covers:     Observe that a bounded caller return cannot give a second owner the still-held OS Run place.
        //◆   Excludes:   Actual encoder custody in the scripted reconciliation.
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
            UnitFactory.CreateDispatch(storage, recovery, record, locks, 10, TimeProvider.System,
                out IWorkDispatch dispatch, out IWorkDispatchRetirement retirement);
            _root.Own(retirement);
            var contender = _root.Own(new DispatchFiles(locks, TimeProvider.System));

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
            //◆ BoundInference:
            //◆   From:       The dispatch pass returns while its worker still owns Run.
            //◆   Warrants:   A second real worker stays excluded until actual retirement.
            Assert.Equal(WorkerExclusionStanding.Busy, contender.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(ReaderCloseStatus.Retired, retirement.Retire(Cut(), CancellationToken.None).Status);
            Assert.Equal(WorkerExclusionStanding.Held, contender.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(ReaderCloseStatus.Retired, contender.Retire(Cut(), CancellationToken.None).Status);
        }

        //◆ Scope:        Observe the actual discovery arguments, bounded page, reused continuation and disclosed read
        //◆               failures.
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
            Assert.Equal(1, ports.WaiterCloses);

            ports.Pages(ImmutableArray.Create("c"), "c", false, true);
            DispatchSummary second = dispatch.RunDispatch(new RunDispatchRequest(null, Cut()),
                CancellationToken.None);
            Assert.Equal("b", ports.Cursors[1]);
            Assert.True(second.Partial);
            Assert.False(second.TraversalComplete);
            Assert.Equal(1, second.Visited);
            Assert.Equal(0, second.Settled);

            ports.Pages(ImmutableArray<string>.Empty, null, true, false);
            DispatchSummary third = dispatch.RunDispatch(new RunDispatchRequest(null, Cut()),
                CancellationToken.None);
            Assert.True(third.TraversalComplete);
            Assert.False(third.Partial);
            Assert.Equal(DispatchStanding.Idle, third.Standing);

            ports.Pages(ImmutableArray.Create("a"), "a", false, false);
            dispatch.RunDispatch(new RunDispatchRequest(null, Cut()), CancellationToken.None);
            Assert.Null(ports.Cursors[3]);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Advance the actual case clock immediately before the named beta reconciliation.
        //◇   Because:    The recovery substitute reads the same original cut and answers Expired only after the
        //◇               advance, independent of incidental clock-read count.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Retry with a fresh cut after the advance on the same continuation.
        //◇   Because:    Each reached name receives its pass's entry timestamp. The driven beta lapse and fresh
        //◇               pass exercise the two boundaries over the same page and input cursor.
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
            Assert.Equal(cut1.EntryTimestamp, recovery.Asked[0].EntryTimestamp);
            Assert.Equal(cut1.EntryTimestamp, recovery.Asked[1].EntryTimestamp);

            recovery.BeforeCutReading = null;
            var cut2 = new MonotonicCut(clock.GetTimestamp(), Long);
            Assert.NotEqual(cut1.EntryTimestamp, cut2.EntryTimestamp);
            ports.Pages(ImmutableArray.Create("alpha", "beta"), null, true, false);
            DispatchSummary healthy = dispatch.RunDispatch(new RunDispatchRequest(null, cut2),
                CancellationToken.None);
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Change the reached reconcile from Unavailable with a named owed obligation to Settled on the
        //◇               same complete page.
        //◇   Because:    The blocked work is trusted but still owed. The healthy control is Idle, so no-work progress
        //◇               alone cannot explain Unavailable.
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
            Assert.Equal(1, blocked.Visited);
            Assert.Equal(0, blocked.Pending);
            Assert.Equal(0, blocked.Settled);
            Assert.True(blocked.TraversalComplete);
            Assert.False(blocked.Partial);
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

        //◆ Scope:
        //◆   Covers:     Check a blocked execution does not hide eligible work or Busy. Preserve partial and unfinished
        //◆               traversal on the pass.
        //◆   Excludes:   A root-wide conclusion from one incomplete or untrusted page.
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

            ports.Pages(ImmutableArray.Create("record-blocked", "video-eligible"), null, true, false);
            DispatchSummary mixed = dispatch.RunDispatch(new RunDispatchRequest(null, Cut()),
                CancellationToken.None);
            Assert.Equal(DispatchStanding.Pending, mixed.Standing);
            Assert.Equal(2, mixed.Visited);
            Assert.Equal(1, mixed.Pending);
            Assert.True(mixed.TraversalComplete);
            Assert.Equal(1, recovery.AskedFor("record-blocked"));
            Assert.Equal(1, recovery.AskedFor("video-eligible"));

            ports.Pages(ImmutableArray.Create("record-blocked"), "record-blocked", false, false);
            DispatchSummary unfinished = dispatch.RunDispatch(new RunDispatchRequest(null, Cut()),
                CancellationToken.None);
            Assert.Equal(DispatchStanding.Unavailable, unfinished.Standing);
            Assert.False(unfinished.TraversalComplete);
            Assert.False(unfinished.Partial);
            Assert.Equal(1, unfinished.Visited);

            ports.Pages(ImmutableArray.Create("record-blocked", "untrusted"), null, true, true);
            DispatchSummary untrusted = dispatch.RunDispatch(new RunDispatchRequest(null, Cut()),
                CancellationToken.None);
            Assert.True(untrusted.Partial);
            Assert.False(untrusted.TraversalComplete);
            Assert.Equal(0, untrusted.Pending);

            //◆ BoundInference:
            //◆   From:       Busy from another activation's live work.
            //◆   Warrants:   The pass remains runnable Pending rather than classifying that execution as blocked.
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

        //◆ Scope:        Observe the queued successor's own paced discovery without another kick. A late worker can
        //◆               reserve its released queued place while Run stays held.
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
            UnitFactory.CreateDispatch(storage, holderRecovery, record, locks, 10, TimeProvider.System,
                out IWorkDispatch holder, out IWorkDispatchRetirement holderRetirement);
            _root.Own(holderRetirement);
            UnitFactory.CreateDispatch(storage, successorRecovery, record, locks, 10, TimeProvider.System,
                out IWorkDispatch successor, out IWorkDispatchRetirement successorRetirement);
            _root.Own(successorRetirement);

            Assert.Equal(DispatchStanding.Idle,
                holder.RunDispatch(new RunDispatchRequest(binding, Cut()), CancellationToken.None).Standing);
            DispatchSummary queued = successor.RunDispatch(new RunDispatchRequest(binding, Cut()),
                CancellationToken.None);
            Assert.Equal(DispatchStanding.Pending, queued.Standing);
            Assert.Equal(0, queued.Visited);
            Assert.Empty(successorRecovery.Asked);

            Assert.Equal(ReaderCloseStatus.Retired,
                holderRetirement.Retire(Cut(), CancellationToken.None).Status);

            DispatchSummary progressed = successor.RunDispatch(new RunDispatchRequest(null, Cut()),
                CancellationToken.None);
            Assert.Equal(DispatchStanding.Idle, progressed.Standing);
            Assert.Equal(1, progressed.Visited);
            Assert.Equal(1, progressed.Settled);
            Assert.True(progressed.TraversalComplete);
            Assert.Equal(1, successorRecovery.AskedFor("alpha"));

            var late = _root.Own(new DispatchFiles(locks, TimeProvider.System));
            Assert.Equal(WorkerExclusionStanding.Held, late.AcquireWaiter(Cut(), CancellationToken.None));
            Assert.Equal(WorkerExclusionStanding.Busy, late.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(ReaderCloseStatus.Retired, late.Retire(Cut(), CancellationToken.None).Status);
            Assert.Equal(ReaderCloseStatus.Retired,
                successorRetirement.Retire(Cut(), CancellationToken.None).Status);
        }

        //◆ Scope:        Observe a worker holding neither place reach no record or recovery, while both independent
        //◆               holders keep their places.
        [Fact]
        public void RunDispatch_ThirdWorkerHoldingNeitherIsCoalescedAndSweepsNothing()
        {
            string locks = _root.Sub("locks-coalesced");
            var storage = new StorageRoot(_root.Sub("root-coalesced"));
            Directory.CreateDirectory(Path.Combine(storage.Identity, "alpha"));
            var binding = new ExecutionBinding(storage, "alpha", "activation-alpha");
            var record = new ScriptedRecordRead();
            record.Validates("alpha", binding);
            var runHolder = _root.Own(new DispatchFiles(locks, TimeProvider.System));
            var successorHolder = _root.Own(new DispatchFiles(locks, TimeProvider.System));
            Assert.Equal(WorkerExclusionStanding.Held, runHolder.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(WorkerExclusionStanding.Held,
                successorHolder.AcquireWaiter(Cut(), CancellationToken.None));
            var thirdRecovery = new ScriptedRecovery();
            UnitFactory.CreateDispatch(storage, thirdRecovery, record, locks, 10, TimeProvider.System,
                out IWorkDispatch third, out IWorkDispatchRetirement thirdRetirement);
            _root.Own(thirdRetirement);

            DispatchSummary coalesced = third.RunDispatch(new RunDispatchRequest(binding, Cut()),
                CancellationToken.None);
            Assert.Equal(DispatchStanding.Coalesced, coalesced.Standing);
            Assert.Equal(0, coalesced.Visited);
            Assert.Equal(0, coalesced.Settled);
            Assert.Equal(0, coalesced.Pending);
            Assert.False(coalesced.TraversalComplete);
            Assert.False(coalesced.Partial);
            Assert.False(coalesced.NativeCustodyOwed);
            Assert.Empty(record.Asked);
            Assert.Empty(thirdRecovery.Asked);

            Assert.Equal(ReaderCloseStatus.Retired, thirdRetirement.Retire(Cut(), CancellationToken.None).Status);
            Assert.Equal(WorkerExclusionStanding.Held, runHolder.AcquireRun(Cut(), CancellationToken.None));
            Assert.Equal(WorkerExclusionStanding.Held,
                successorHolder.AcquireWaiter(Cut(), CancellationToken.None));
            Assert.Equal(ReaderCloseStatus.Retired, runHolder.Retire(Cut(), CancellationToken.None).Status);
            Assert.Equal(ReaderCloseStatus.Retired,
                successorHolder.Retire(Cut(), CancellationToken.None).Status);
        }

        //◆ BoundInference:
        //◆   From:       The scripted Waiter release leaves native custody owed.
        //◆   Warrants:   The healthy pass continues sweeping and discloses the owed custody.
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
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold the scripted managed reconcile after all dispatch-owned native calls returned.
        //◇   Because:    Retirement can join its own work and give up its real Run handle while the reconcile still
        //◇               acts. The resumed pass must then disclose its own later admission refusal.
        //◆ Scope:
        //◆   Covers:     Observe Retired for dispatch-owned native custody, second-instance Run acquisition, then a
        //◆               partial incomplete pass and healthy independent progress.
        //◆   Excludes:   Retirement of a real reconcile or encoder. The DispatchFiles unit covers the opposite
        //◆               interleaving with the dispatcher's own native open still in flight.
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
            UnitFactory.CreateDispatch(storage, recovery, record, locks, 10, TimeProvider.System,
                out IWorkDispatch dispatch, out IWorkDispatchRetirement retirement);
            _root.Own(retirement);
            var contender = _root.Own(new DispatchFiles(locks, TimeProvider.System));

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
                Assert.Equal(ReaderCloseStatus.Retired, retirement.Retire(Cut(), CancellationToken.None).Status);
                Assert.Equal(WorkerExclusionStanding.Held, contender.AcquireRun(Cut(), CancellationToken.None));
                Assert.Equal(ReaderCloseStatus.Retired, contender.Retire(Cut(), CancellationToken.None).Status);
            }
            catch (Exception primary)
            {
                string unconfirmed = ReleaseAndJoin(recovery, pass);
                if (unconfirmed != null) throw new AggregateException(unconfirmed, primary);
                throw;
            }
            string ended = ReleaseAndJoin(recovery, pass);
            if (ended != null) throw new InvalidOperationException(ended);

            Assert.Equal(1, summary.Visited);
            Assert.Equal(1, summary.Settled);
            Assert.Equal(0, summary.Pending);
            Assert.True(summary.Partial);
            Assert.False(summary.TraversalComplete);
            Assert.False(summary.NativeCustodyOwed);
            Assert.Equal(DispatchStanding.Idle, summary.Standing);

            var freshRecovery = new ScriptedRecovery();
            freshRecovery.Answers("alpha", ReconcileStatus.Settled, false);
            UnitFactory.CreateDispatch(storage, freshRecovery, record, locks, 10, TimeProvider.System,
                out IWorkDispatch freshDispatch, out IWorkDispatchRetirement freshRetirement);
            _root.Own(freshRetirement);
            DispatchSummary healthy = freshDispatch.RunDispatch(new RunDispatchRequest(binding, Cut()),
                CancellationToken.None);
            Assert.Equal(DispatchStanding.Idle, healthy.Standing);
            Assert.True(healthy.TraversalComplete);
            Assert.False(healthy.Partial);
            Assert.Equal(ReaderCloseStatus.Retired, freshRetirement.Retire(Cut(), CancellationToken.None).Status);
        }

        //◆ Duty:
        //◆   Actor:      The arrangement.
        //◆   Do:         Release the held reconcile and join its pass within the independent cleanup bound. Preserve
        //◆               the root if the join remains unconfirmed.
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
