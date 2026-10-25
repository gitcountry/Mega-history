// ◆ TemporaryFrames real-effects cases on owned Windows directories: the execution directory, write tails, admission,
//   absence and reported deletion failures; and recovery removal over the real store.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Xunit;
using static Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames.FrameFacts;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    // [Constraint] Each case owns its root; every path beneath it is listed before and after, so "touches nothing
    //   else" is an observed difference, not an assumption. Disposal releases test handles before the root goes.
    public sealed class TemporaryFramesUnitTest : IDisposable
    {
        private readonly OwnedFrameRoot _root = new OwnedFrameRoot();
        private readonly RecordingWriteTail _tails = new RecordingWriteTail();
        private readonly TemporaryFrames _store;
        private FileStream _held;

        public TemporaryFramesUnitTest()
        {
            _store = new TemporaryFrames(_root.Path, _tails, TimeProvider.System, null);
        }

        public void Dispose()
        {
            if (_held != null) _held.Dispose();
            _root.Dispose();
        }

        [Fact]
        public void WriteReadDelete_ActOnlyInTheGrantsExecutionDirectory_AndDisposeEachTailOnReturn()
        {
            WriterGrant grant = Grant();
            byte[] bytes = Jpeg(7, 40);

            Assert.Equal(TemporaryStatus.Done, _store.Write(grant, "f1", ImmutableArray.Create(bytes), Cut(), CancellationToken.None).Status);
            Assert.Same(grant, _tails.LastPresented);
            Assert.Equal(0, _tails.Active);
            Assert.Equal(new[] { "\\" + Key(), "\\" + Key() + "\\f1.jpg" }, _root.Snapshot());
            Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(_root.Path, Key(), "f1.jpg")));

            TemporaryRead read = _store.Read(grant, "f1", Cut(), CancellationToken.None);
            Assert.Equal(TemporaryStatus.Done, read.Status);
            Assert.Equal(bytes, read.Bytes);
            Assert.Equal(TemporaryStatus.Done, _store.Delete(grant, "f1", Cut(), CancellationToken.None).Status);
            Assert.Equal(TemporaryStatus.AlreadyAbsent, _store.Delete(grant, "f1", Cut(), CancellationToken.None).Status);
            Assert.Equal(TemporaryStatus.AlreadyAbsent, _store.Read(grant, "f1", Cut(), CancellationToken.None).Status);

            Assert.Equal(5, _tails.Begins);
            Assert.Equal(0, _tails.Active);
            Assert.Equal(new[] { "\\" + Key() }, _root.Snapshot());
        }

        [Fact]
        public void Calls_UnderAStaleOrClosedGrant_AreNotAdmitted_AndCreateNothing()
        {
            foreach (BeginTailStatus refusal in new[] { BeginTailStatus.Stale, BeginTailStatus.Closed })
            {
                _tails.Answer = refusal;
                Assert.Equal(TemporaryStatus.NotAdmitted, _store.Write(Grant(), "f1", ImmutableArray.Create(Jpeg(1)), Cut(), CancellationToken.None).Status);
                Assert.Equal(TemporaryStatus.NotAdmitted, _store.Read(Grant(), "f1", Cut(), CancellationToken.None).Status);
                Assert.Equal(TemporaryStatus.NotAdmitted, _store.Delete(Grant(), "f1", Cut(), CancellationToken.None).Status);
                Assert.Equal(DirectoryRemovalStatus.NotAdmitted, _store.RemoveExecution(Grant(), Cut(), CancellationToken.None).Status);
                Assert.Equal(TemporaryStatus.NotAdmitted, _store.HoldsTenure(Grant()).Status);
            }
            Assert.Equal(10, _tails.Begins);
            Assert.Empty(_root.Snapshot());
        }

        [Fact]
        public void Calls_WithALapsedOrWithdrawnCut_SubmitNothing_AndBeginNoTail()
        {
            var lapsed = new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.Zero);
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                Assert.Equal(TemporaryStatus.Expired, _store.Write(Grant(), "f1", ImmutableArray.Create(Jpeg(1)), lapsed, CancellationToken.None).Status);
                Assert.Equal(TemporaryStatus.Cancelled, _store.Write(Grant(), "f1", ImmutableArray.Create(Jpeg(1)), Cut(), withdrawn.Token).Status);
                Assert.Equal(TemporaryStatus.Expired, _store.Read(Grant(), "f1", lapsed, CancellationToken.None).Status);
                Assert.Equal(TemporaryStatus.Expired, _store.Delete(Grant(), "f1", lapsed, CancellationToken.None).Status);
                Assert.Equal(DirectoryRemovalStatus.Expired, _store.RemoveExecution(Grant(), lapsed, CancellationToken.None).Status);
                Assert.Equal(DirectoryRemovalStatus.Cancelled, _store.RemoveExecution(Grant(), Cut(), withdrawn.Token).Status);
            }
            Assert.Equal(0, _tails.Begins);
            Assert.Empty(_root.Snapshot());
        }

        [Fact]
        public void Delete_OfAFileHeldWithoutDeleteSharing_IsReportedFailed_AndRemovalIsIncomplete()
        {
            WriterGrant grant = Grant();
            Assert.Equal(TemporaryStatus.Done, _store.Write(grant, "f1", ImmutableArray.Create(Jpeg(1)), Cut(), CancellationToken.None).Status);
            Assert.Equal(TemporaryStatus.Done, _store.Write(grant, "f2", ImmutableArray.Create(Jpeg(2)), Cut(), CancellationToken.None).Status);
            _held = new FileStream(Path.Combine(_root.Path, Key(), "f1.jpg"), FileMode.Open, FileAccess.Read, FileShare.Read);

            Assert.Equal(TemporaryStatus.Failed, _store.Delete(grant, "f1", Cut(), CancellationToken.None).Status);
            DirectoryRemoval removal = _store.RemoveExecution(grant, Cut(), CancellationToken.None);

            Assert.Equal(DirectoryRemovalStatus.Incomplete, removal.Status);
            Assert.Equal(1, removal.RemainingFiles);
            Assert.Equal(0, removal.StillActing);
            Assert.Equal(new[] { "\\" + Key(), "\\" + Key() + "\\f1.jpg" }, _root.Snapshot());
            _held.Dispose();
            _held = null;
            Assert.Equal(DirectoryRemovalStatus.Removed, _store.RemoveExecution(grant, Cut(), CancellationToken.None).Status);
            Assert.Empty(_root.Snapshot());
        }

        [Fact]
        public void Calls_UnderAnUnreachableRoot_AreFailedOrUnavailable_NeverAbsence_AndNeverCreateTheRoot()
        {
            string missing = Path.Combine(_root.Path, "missing-root");
            var store = new TemporaryFrames(missing, _tails, TimeProvider.System, null);

            Assert.Equal(TemporaryStatus.Failed, store.Write(Grant(), "f1", ImmutableArray.Create(Jpeg(1)), Cut(), CancellationToken.None).Status);
            Assert.Equal(TemporaryStatus.Failed, store.Read(Grant(), "f1", Cut(), CancellationToken.None).Status);
            Assert.Equal(TemporaryStatus.Failed, store.Delete(Grant(), "f1", Cut(), CancellationToken.None).Status);
            Assert.Equal(DirectoryRemovalStatus.Unavailable, store.RemoveExecution(Grant(), Cut(), CancellationToken.None).Status);

            Assert.False(Directory.Exists(missing));
            Assert.Equal(0, _tails.Active);
        }

        [Fact]
        public void RemoveExecution_RemovesOnlyTheGrantsDirectory_NeverRecursing_ThenAnswersAlreadyAbsent()
        {
            Directory.CreateDirectory(Path.Combine(_root.Path, "exec-sibling"));
            File.WriteAllBytes(Path.Combine(_root.Path, "exec-sibling", "f1.jpg"), Jpeg(9));
            File.WriteAllBytes(Path.Combine(_root.Path, "beside.txt"), Jpeg(8));
            WriterGrant grant = Grant();
            _store.Write(grant, "f1", ImmutableArray.Create(Jpeg(1)), Cut(), CancellationToken.None);
            _store.Write(grant, "f2", ImmutableArray.Create(Jpeg(2)), Cut(), CancellationToken.None);
            Directory.CreateDirectory(Path.Combine(_root.Path, Key(), "nested"));

            DirectoryRemoval nested = _store.RemoveExecution(grant, Cut(), CancellationToken.None);
            Assert.Equal(DirectoryRemovalStatus.Incomplete, nested.Status);
            Assert.Equal(1, nested.RemainingFiles);
            Directory.Delete(Path.Combine(_root.Path, Key(), "nested"));

            DirectoryRemoval removed = _store.RemoveExecution(grant, Cut(), CancellationToken.None);

            Assert.Equal(DirectoryRemovalStatus.Removed, removed.Status);
            Assert.Equal(0, removed.StillActing);
            Assert.Equal(new[] { "\\beside.txt", "\\exec-sibling", "\\exec-sibling\\f1.jpg" }, _root.Snapshot());
            Assert.Equal(DirectoryRemovalStatus.AlreadyAbsent, _store.RemoveExecution(grant, Cut(), CancellationToken.None).Status);
            Assert.Equal(0, _tails.Active);
        }

        [Fact]
        public void Calls_WithUnusableIdsOrARelativeRoot_FailBeforeAnyTailOrNativeWork()
        {
            Assert.Equal(TemporaryStatus.Failed, _store.Write(Grant(), "..\\f1", ImmutableArray.Create(Jpeg(1)), Cut(), CancellationToken.None).Status);
            Assert.Equal(TemporaryStatus.Failed, _store.Write(Grant("CON"), "f1", ImmutableArray.Create(Jpeg(1)), Cut(), CancellationToken.None).Status);
            Assert.Equal(TemporaryStatus.Failed, _store.Read(Grant("exec.frames."), "f1", Cut(), CancellationToken.None).Status);
            var relative = new TemporaryFrames("frames-relative", _tails, TimeProvider.System, null);
            Assert.Equal(TemporaryStatus.Failed, relative.Write(Grant(), "f1", ImmutableArray.Create(Jpeg(1)), Cut(), CancellationToken.None).Status);
            Assert.Equal(DirectoryRemovalStatus.Unavailable, relative.RemoveExecution(Grant(), Cut(), CancellationToken.None).Status);

            Assert.Equal(0, _tails.Begins);
            Assert.Empty(_root.Snapshot());
        }

        // [Constraint] The worker's fourth admission step is the one after its open: the cut ends there, and the case
        //   opens the file without delete sharing at that moment, so the write's own cleanup deletion is refused.
        [Fact]
        public void Write_RefusedAfterItsOpen_WhoseCleanupDeletionFails_IsFailed_AndItsFileRemains()
        {
            string file = Path.Combine(_root.Path, Key(), "f1.jpg");
            var clock = new WorkerStepClock(step =>
            {
                if (step != 4) return false;
                _held = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                return true;
            });
            var store = new TemporaryFrames(_root.Path, _tails, clock, null);

            TemporaryOutcome written = store.Write(Grant(), "f1", ImmutableArray.Create(Jpeg(1)), new MonotonicCut(0, TimeSpan.FromSeconds(30)), CancellationToken.None);

            Assert.Equal(4, clock.WorkerReadings);
            Assert.Equal(TemporaryStatus.Failed, written.Status);
            Assert.True(File.Exists(file));
            Assert.Equal(0, _tails.Active);
        }

        // [Constraint] The root is removed at the worker's second admission step, after the root query and before the
        //   execution directory is created; creating that one segment then fails and nothing recreates the root.
        [Fact]
        public void Write_WhenTheRootVanishesBeforeItsDirectoryIsCreated_IsFailed_AndNeverRecreatesTheRoot()
        {
            string root = Path.Combine(_root.Path, "vanishing-root");
            Directory.CreateDirectory(root);
            var clock = new WorkerStepClock(step =>
            {
                if (step == 2) Directory.Delete(root);
                return false;
            });
            var store = new TemporaryFrames(root, _tails, clock, null);

            TemporaryOutcome written = store.Write(Grant(), "f1", ImmutableArray.Create(Jpeg(1)), new MonotonicCut(0, TimeSpan.FromSeconds(30)), CancellationToken.None);

            Assert.Equal(TemporaryStatus.Failed, written.Status);
            Assert.False(Directory.Exists(root));
            Assert.Empty(_root.Snapshot());
        }

        [Fact]
        public void Calls_ThroughAnExecutionDirectoryJunction_AreRefused_AndItsTargetIsUntouched()
        {
            string sibling = Path.Combine(_root.Path, "exec-sibling");
            Directory.CreateDirectory(sibling);
            File.WriteAllBytes(Path.Combine(sibling, "keep.jpg"), Jpeg(9));
            using (new DirectoryJunction(Path.Combine(_root.Path, Key()), sibling))
            {
                Assert.Equal(TemporaryStatus.Failed, _store.Write(Grant(), "f1", ImmutableArray.Create(Jpeg(1)), Cut(), CancellationToken.None).Status);
                Assert.Equal(TemporaryStatus.Failed, _store.Read(Grant(), "keep", Cut(), CancellationToken.None).Status);
                Assert.Equal(TemporaryStatus.Failed, _store.Delete(Grant(), "keep", Cut(), CancellationToken.None).Status);
                Assert.Equal(DirectoryRemovalStatus.Unavailable, _store.RemoveExecution(Grant(), Cut(), CancellationToken.None).Status);

                Assert.Equal(new[] { Path.Combine(sibling, "keep.jpg") }, Directory.GetFileSystemEntries(sibling));
                Assert.Equal(Jpeg(9), File.ReadAllBytes(Path.Combine(sibling, "keep.jpg")));
                Assert.Equal(0, _tails.Active);
            }
            Assert.Equal(new[] { "\\exec-sibling", "\\exec-sibling\\keep.jpg" }, _root.Snapshot());
        }

        // [Constraint] the directory is the whole binding's key: another storage root or activation with the same
        //   ExecutionId is another directory; an ExecutionId differing only in ASCII case is the same one.
        [Fact]
        public void Calls_UseTheWholeBindingsKey_SoBindingsSharingAnExecutionIdNeverTouchEachOther()
        {
            WriterGrant live = GrantFor(StorageIdentity, Execution, "activation-1");
            WriterGrant upper = GrantFor(StorageIdentity, Execution.ToUpperInvariant(), "activation-1");
            WriterGrant activation = GrantFor(StorageIdentity, Execution, "activation-2");
            WriterGrant root = GrantFor("storage-root-2", Execution, "activation-1");
            Assert.Equal(TemporaryStatus.Done, _store.Write(live, "f1", ImmutableArray.Create(Jpeg(1)), Cut(), CancellationToken.None).Status);
            Assert.Equal(TemporaryStatus.Done, _store.Write(activation, "f1", ImmutableArray.Create(Jpeg(2)), Cut(), CancellationToken.None).Status);
            Assert.Equal(TemporaryStatus.Done, _store.Write(root, "f1", ImmutableArray.Create(Jpeg(3)), Cut(), CancellationToken.None).Status);

            Assert.Equal(Jpeg(1), _store.Read(upper, "f1", Cut(), CancellationToken.None).Bytes);
            Assert.Equal(Jpeg(2), _store.Read(activation, "f1", Cut(), CancellationToken.None).Bytes);
            Assert.Equal(DirectoryRemovalStatus.Removed, _store.RemoveExecution(activation, Cut(), CancellationToken.None).Status);

            string[] expected = new[] { "\\" + Key(), "\\" + Key() + "\\f1.jpg", "\\" + Key(Execution, "activation-1", "storage-root-2"), "\\" + Key(Execution, "activation-1", "storage-root-2") + "\\f1.jpg" }.OrderBy(p => p, StringComparer.Ordinal).ToArray();
            Assert.Equal(expected, _root.Snapshot());
            Assert.Equal(Jpeg(3), File.ReadAllBytes(Path.Combine(_root.Path, Key(Execution, "activation-1", "storage-root-2"), "f1.jpg")));
        }

        // [Constraint] the worker is held after its admitted open while the caller's cut lapses, so the caller answers
        //   Unfinished and the write then genuinely completes: only the late worker's own deletion can remove the file.
        [Fact]
        public void Write_ThatCompletesAfterItsCallerGaveUp_IsDeletedByItsWorker_AndReleasesItsReservation()
        {
            var ledger = new FrameReservations();
            var clock = new CallerLapseClock(4);
            var store = new TemporaryFrames(_root.Path, _tails, clock, ledger);
            Assert.Equal(BufferBeginStatus.Begun, ledger.Begin(Scope(), 0, 1));
            FrameOffer offer = Fresh(1, 1 * Second);
            OfferPlan plan = ledger.Arrive(offer, FrameIdentity.Bind(offer.Jpeg), 0);
            string file = Path.Combine(_root.Path, Key(), plan.FrameId + ".jpg");
            try
            {
                TemporaryOutcome written = store.Write(plan.Grant, plan.FrameId, offer.Jpeg, new MonotonicCut(0, TimeSpan.FromMilliseconds(200)), CancellationToken.None);

                Assert.True(clock.WaitHeld(TimeSpan.Zero), "the worker never reached its post-open admission");
                Assert.Equal(TemporaryStatus.Unfinished, written.Status);
                Assert.True(File.Exists(file), "the held write had not opened its file");
                Assert.Equal(Retention.Unestablished, ledger.Written(plan.FrameId, written.Status));
                Assert.Equal(16, ledger.Occupancy().ReservedBytes);
            }
            finally
            {
                clock.Release();
            }
            Assert.True(_tails.WaitQuiet(TimeSpan.FromSeconds(15)), "the late write's tail was not disposed");
            Assert.False(clock.HoldTimedOut);
            Assert.Equal(0, ledger.Occupancy().ReservedBytes);
            Assert.False(File.Exists(file));
        }

        [Fact]
        public void HoldsTenure_BeginsAndDisposesOneTail_WithNoNativeWork()
        {
            Assert.Equal(TemporaryStatus.Done, _store.HoldsTenure(Grant()).Status);

            Assert.Equal(1, _tails.Begins);
            Assert.Equal(0, _tails.Active);
            Assert.Empty(_root.Snapshot());
        }

        [Fact]
        public void RemoveExecutionFrames_ARecoveryGrantOverTheRealStore_RemovesOnlyThatExecution()
        {
            WriterGrant live = Grant();
            _store.Write(live, "f1", ImmutableArray.Create(Jpeg(1)), Cut(), CancellationToken.None);
            _store.Write(Grant("exec-other"), "f1", ImmutableArray.Create(Jpeg(2)), Cut(), CancellationToken.None);
            var removal = new RecoveryGrantFrameRemoval(new TemporaryFrames(_root.Path, _tails, TimeProvider.System, null));
            WriterGrant recovery = Grant(Execution, GrantPurpose.Recovery, "fence-2");

            FrameCleanupAnswer refusedLive = removal.RemoveExecutionFrames(new RemoveFramesRequest(Binding(), live, Cut()), CancellationToken.None);
            FrameCleanupAnswer removed = removal.RemoveExecutionFrames(new RemoveFramesRequest(Binding(), recovery, Cut()), CancellationToken.None);

            Assert.Equal(FrameCleanupRefusal.LiveGrant, refusedLive.Refusal);
            Assert.Equal(FrameCleanupStatus.Removed, removed.Status);
            Assert.Same(recovery, _tails.LastPresented);
            Assert.Equal(new[] { "\\" + Key("exec-other"), "\\" + Key("exec-other") + "\\f1.jpg" }, _root.Snapshot());
        }

        private static MonotonicCut Cut()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30));
        }
    }
}
