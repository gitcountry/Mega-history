// ◆ TemporaryFrames real-effects cases under a real oplock-held open: a stalled native call answers Unfinished at
//   its cut and keeps its write tail until Windows returns it. The watchdog bounds the fixture, never the product cut.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.Tests.TestFacilities.Controls_FileOplocks;
using Xunit;
using static Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames.FrameFacts;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    // [Constraint] A stall is established positively: the oplock's break notification shows the call's open arrived,
    //   the call answered while that open is still held, and its tail is still registered. The product cut is a real
    //   one-second cut on the system clock; Watchdog only bounds the fixture. Disposal closes every oplock first, so
    //   every stalled native call returns before the root is removed.
    public sealed class TemporaryFramesStallUnitTest : IDisposable
    {
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(15);
        private readonly OwnedFrameRoot _root = new OwnedFrameRoot();
        private readonly RecordingWriteTail _tails = new RecordingWriteTail();
        private readonly List<FileOpenOplock> _oplocks = new List<FileOpenOplock>();
        private readonly TemporaryFrames _store;

        public TemporaryFramesStallUnitTest()
        {
            _store = new TemporaryFrames(_root.Path, _tails, TimeProvider.System, null);
        }

        public void Dispose()
        {
            foreach (FileOpenOplock oplock in _oplocks) oplock.Close();
            bool quiet = _tails.WaitQuiet(Watchdog);
            _root.Dispose();
            if (!quiet) throw new InvalidOperationException("a stalled native call did not return after its oplock closed");
        }

        [Fact]
        public void Read_StalledOpen_AnswersUnfinishedAtItsCut_WhileAnotherExecutionProgresses_AndKeepsItsTail()
        {
            FileOpenOplock oplock = Stored("f1");

            Task<TemporaryRead> read = Task.Factory.StartNew(() => _store.Read(Grant(), "f1", ShortCut(), CancellationToken.None), TaskCreationOptions.LongRunning);

            Assert.True(oplock.WaitBreak(Watchdog), "the read's open never reached the file");
            Assert.Equal(TemporaryStatus.Done, _store.Write(Grant("exec-other"), "f1", ImmutableArray.Create(Jpeg(3)), LongCut(), CancellationToken.None).Status);
            Assert.True(read.Wait(Watchdog), "the stalled read did not answer at its cut");
            Assert.Equal(TemporaryStatus.Unfinished, read.Result.Status);
            Assert.Null(read.Result.Bytes);
            Assert.Equal(1, _tails.Active);
            oplock.Close();
            Assert.True(_tails.WaitQuiet(Watchdog), "the read's tail was not disposed after its open returned");
        }

        // [Constraint] the cut is long; the caller withdraws while the open is held. The answer is prompt, and the tail
        //   stays registered until Windows returns the open.
        [Fact]
        public void Read_WithdrawnWhileItsOpenIsHeld_AnswersUnfinishedPromptly_AndKeepsItsTailUntilTheOpenReturns()
        {
            FileOpenOplock oplock = Stored("f7");
            using (var withdrawal = new CancellationTokenSource())
            {
                Task<TemporaryRead> read = Task.Factory.StartNew(() => _store.Read(Grant(), "f7", LongCut(), withdrawal.Token), TaskCreationOptions.LongRunning);
                Assert.True(oplock.WaitBreak(Watchdog), "the read's open never reached the file");
                Assert.False(read.IsCompleted, "the read answered before its withdrawal");

                withdrawal.Cancel();

                Assert.True(read.Wait(TimeSpan.FromSeconds(5)), "the withdrawn read did not answer promptly");
                Assert.Equal(TemporaryStatus.Unfinished, read.Result.Status);
                Assert.Equal(1, _tails.Active);
                oplock.Close();
                Assert.True(_tails.WaitQuiet(Watchdog), "the read's tail was not disposed after its open returned");
            }
        }

        // [Constraint] the late open returns after the cut, so the write is not submitted and its own file is deleted.
        [Fact]
        public void Write_StalledOpen_AnswersUnfinished_ThenSubmitsNothingFurther_AndDeletesItsOwnFile()
        {
            FileOpenOplock oplock = Stored("f2");

            TemporaryOutcome written = _store.Write(Grant(), "f2", ImmutableArray.Create(Jpeg(5)), ShortCut(), CancellationToken.None);

            Assert.True(oplock.WaitBreak(TimeSpan.Zero), "the write's open never reached the file");
            Assert.Equal(TemporaryStatus.Unfinished, written.Status);
            Assert.Equal(1, _tails.Active);
            oplock.Close();
            Assert.True(_tails.WaitQuiet(Watchdog), "the write's tail was not disposed after its open returned");
            Assert.False(File.Exists(FramePath("f2")));
        }

        [Fact]
        public void Delete_StalledNativeDeletion_AnswersUnfinished_AndCompletesWhenWindowsReturnsIt()
        {
            FileOpenOplock oplock = Stored("f3");

            TemporaryOutcome deleted = _store.Delete(Grant(), "f3", ShortCut(), CancellationToken.None);

            Assert.True(oplock.WaitBreak(TimeSpan.Zero), "the deletion never reached the file");
            Assert.Equal(TemporaryStatus.Unfinished, deleted.Status);
            Assert.Equal(1, _tails.Active);
            oplock.Close();
            Assert.True(_tails.WaitQuiet(Watchdog), "the deletion's tail was not disposed after it returned");
            Assert.False(File.Exists(FramePath("f3")));
        }

        [Fact]
        public void RemoveExecution_WhileAnotherCallStillActs_IsUnfinished_AndDeletesNothing()
        {
            FileOpenOplock oplock = Stored("f4");
            Assert.Equal(TemporaryStatus.Done, _store.Write(Grant(), "f5", ImmutableArray.Create(Jpeg(6)), LongCut(), CancellationToken.None).Status);
            Task<TemporaryRead> read = Task.Factory.StartNew(() => _store.Read(Grant(), "f4", LongCut(), CancellationToken.None), TaskCreationOptions.LongRunning);
            Assert.True(oplock.WaitBreak(Watchdog), "the read's open never reached the file");

            DirectoryRemoval removal = _store.RemoveExecution(Grant(), ShortCut(), CancellationToken.None);

            Assert.Equal(DirectoryRemovalStatus.Unfinished, removal.Status);
            Assert.Equal(1, removal.StillActing);
            Assert.True(File.Exists(FramePath("f4")) && File.Exists(FramePath("f5")));
            oplock.Close();
            Assert.True(read.Wait(Watchdog), "the held read did not return after its open was released");
            Assert.Equal(TemporaryStatus.Done, read.Result.Status);
            Assert.Equal(DirectoryRemovalStatus.Removed, _store.RemoveExecution(Grant(), LongCut(), CancellationToken.None).Status);
        }

        [Fact]
        public void RemoveExecution_StalledOwnDeletion_IsUnfinished_CountingItselfAsStillActing()
        {
            FileOpenOplock oplock = Stored("f6");

            DirectoryRemoval removal = _store.RemoveExecution(Grant(), ShortCut(), CancellationToken.None);

            Assert.True(oplock.WaitBreak(TimeSpan.Zero), "the removal's deletion never reached the file");
            Assert.Equal(DirectoryRemovalStatus.Unfinished, removal.Status);
            Assert.Equal(1, removal.StillActing);
            Assert.Equal(1, _tails.Active);
            oplock.Close();
            Assert.True(_tails.WaitQuiet(Watchdog), "the removal's tail was not disposed after it returned");
        }

        // [Constraint] eventual progress: the buffer's own ledger and the real store, with no later caller. The write
        //   answered Unfinished keeps its reservation; once Windows returns the held open, the worker deletes the
        //   write's own file under its still-admitted tail and the reservation is released.
        [Fact]
        public void Write_UnfinishedThenReturned_DeletesItsOwnFile_AndReleasesItsReservation_WithNoLaterCaller()
        {
            var ledger = new FrameReservations();
            var store = new TemporaryFrames(_root.Path, _tails, TimeProvider.System, ledger);
            Assert.Equal(BufferBeginStatus.Begun, ledger.Begin(Scope(), 0, 1));
            FrameOffer offer = Fresh(1, 1 * Second);
            OfferPlan plan = ledger.Arrive(offer, FrameIdentity.Bind(offer.Jpeg), 0);
            Assert.Equal(OfferStep.Write, plan.Step);
            string file = FramePath(plan.FrameId);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllBytes(file, Jpeg(9));
            FileOpenOplock oplock = FileOpenOplock.Open(file);
            _oplocks.Add(oplock);

            TemporaryOutcome written = store.Write(plan.Grant, plan.FrameId, offer.Jpeg, ShortCut(), CancellationToken.None);

            Assert.True(oplock.WaitBreak(TimeSpan.Zero), "the write's open never reached the file");
            Assert.Equal(TemporaryStatus.Unfinished, written.Status);
            Assert.Equal(Retention.Unestablished, ledger.Written(plan.FrameId, written.Status));
            Assert.Equal(16, ledger.Occupancy().ReservedBytes);
            oplock.Close();
            Assert.True(_tails.WaitQuiet(Watchdog), "the write's tail was not disposed after its open returned");
            Assert.Equal(0, ledger.Occupancy().ReservedBytes);
            Assert.False(File.Exists(file));
        }

        [Fact]
        public void Delete_UnfinishedThenReturned_ReleasesTheVictimsReservation_WithNoLaterCaller()
        {
            var ledger = new FrameReservations();
            var store = new TemporaryFrames(_root.Path, _tails, TimeProvider.System, ledger);
            Assert.Equal(BufferBeginStatus.Begun, ledger.Begin(Scope(Terms(1000000, 1)), 0, 1));
            FrameOffer first = Fresh(1, 1 * Second);
            OfferPlan stored = ledger.Arrive(first, FrameIdentity.Bind(first.Jpeg), 0);
            Assert.Equal(TemporaryStatus.Done, store.Write(stored.Grant, stored.FrameId, first.Jpeg, LongCut(), CancellationToken.None).Status);
            Assert.Equal(Retention.Retained, ledger.Written(stored.FrameId, TemporaryStatus.Done));
            FrameOffer second = Fresh(2, 2 * Second);
            OfferPlan evict = ledger.Arrive(second, FrameIdentity.Bind(second.Jpeg), 0);
            Assert.Equal(OfferStep.Evict, evict.Step);
            FileOpenOplock oplock = FileOpenOplock.Open(FramePath(evict.Victim));
            _oplocks.Add(oplock);

            TemporaryOutcome deleted = store.Delete(evict.Grant, evict.Victim, ShortCut(), CancellationToken.None);

            Assert.True(oplock.WaitBreak(TimeSpan.Zero), "the deletion never reached the file");
            Assert.Equal(TemporaryStatus.Unfinished, deleted.Status);
            Assert.Equal(Retention.Unestablished, ledger.Evicted(evict.FrameId, evict.Victim, deleted.Status).Answer);
            Assert.Equal(16, ledger.Occupancy().ReservedBytes);
            oplock.Close();
            Assert.True(_tails.WaitQuiet(Watchdog), "the deletion's tail was not disposed after it returned");
            Assert.Equal(0, ledger.Occupancy().ReservedBytes);
            Assert.False(File.Exists(FramePath(evict.Victim)));
        }

        // [Constraint] the buffer over the real store on the system clock: a still read answered Unfinished keeps its
        //   frame pinned (the read answers elapsed first: Expired, as its cut lapsed while the call acted); once
        //   Windows returns the read, the frame becomes evictable with no later caller.
        [Fact]
        public void Read_UnfinishedThenReturned_ReleasesItsPin_SoTheFrameIsEvictedNext()
        {
            var ledger = new FrameReservations();
            var store = new TemporaryFrames(_root.Path, _tails, TimeProvider.System, ledger);
            var buffer = new ProtectedFrameBuffer(store, ledger, TimeProvider.System);
            Assert.Equal(BufferBeginStatus.Begun, buffer.Begin(Scope(Terms(1000000, 1))).Status);
            FrameProtection protection = buffer.Protect(Request(1, 500 * Second, TimeSpan.FromSeconds(100))).Protection;
            Assert.Equal(SinkAnswer.Accepted, buffer.Offer(Fresh(1, 1 * Second)));
            FileOpenOplock oplock = FileOpenOplock.Open(FramePath(FrameIdentity.FrameId(1)));
            _oplocks.Add(oplock);

            FramesRead still = buffer.ReadStill(protection, Point(2 * Second), 1, ShortCut(), CancellationToken.None);

            Assert.True(oplock.WaitBreak(TimeSpan.Zero), "the read's open never reached the file");
            Assert.Equal(FramesReadStatus.Expired, still.Status);
            Assert.Equal(SinkAnswer.OverBound, buffer.Offer(Fresh(2, 2 * Second)));
            oplock.Close();
            Assert.True(_tails.WaitQuiet(Watchdog), "the read's tail was not disposed after its open returned");
            Assert.Equal(SinkAnswer.Accepted, buffer.Offer(Fresh(3, 3 * Second)));
            Assert.False(File.Exists(FramePath(FrameIdentity.FrameId(1))));
        }

        private FileOpenOplock Stored(string frameId)
        {
            Assert.Equal(TemporaryStatus.Done, _store.Write(Grant(), frameId, ImmutableArray.Create(Jpeg(1)), LongCut(), CancellationToken.None).Status);
            FileOpenOplock oplock = FileOpenOplock.Open(FramePath(frameId));
            _oplocks.Add(oplock);
            return oplock;
        }

        private string FramePath(string frameId)
        {
            return Path.Combine(_root.Path, Key(), frameId + ".jpg");
        }

        private static MonotonicCut ShortCut()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(1));
        }

        private static MonotonicCut LongCut()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30));
        }
    }
}
