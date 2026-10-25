// ◆ TemporaryFrames real-effects cases under a real oplock-held open: a stalled native call answers Unfinished at
//   its cut and keeps its write tail until Windows returns it. The watchdog bounds the fixture, never the product cut.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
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
            _store = new TemporaryFrames(_root.Path, _tails, TimeProvider.System);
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

        private FileOpenOplock Stored(string frameId)
        {
            Assert.Equal(TemporaryStatus.Done, _store.Write(Grant(), frameId, ImmutableArray.Create(Jpeg(1)), LongCut(), CancellationToken.None).Status);
            FileOpenOplock oplock = FileOpenOplock.Open(FramePath(frameId));
            _oplocks.Add(oplock);
            return oplock;
        }

        private string FramePath(string frameId)
        {
            return Path.Combine(_root.Path, Execution, frameId + ".jpg");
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
