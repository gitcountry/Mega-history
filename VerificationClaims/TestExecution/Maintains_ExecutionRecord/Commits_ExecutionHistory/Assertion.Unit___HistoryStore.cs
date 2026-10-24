// ◆ Real-file unit cases for HistoryStore on an owned root: lossless round trip and restart, conditional replacement,
//   torn and interrupted writes, tail lifetime and the native tail under an oplock stall. Logical time is controlled.
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] the store's files are found by listing the owned root, never by a private name; only the record
    //   bytes' corruption (truncation, a changed byte) is applied to the one discovered file. The write tail is a
    //   scripted admission (the real authority join is M1). Fixture watchdogs bound waits; they never stand in for the
    //   cut, which only the controlled clock moves.
    public sealed class HistoryStoreUnitTest : IDisposable
    {
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(20);
        private readonly OwnedHistoryRoot _root = new OwnedHistoryRoot();
        private readonly UndeliveredTimerClock _clock = new UndeliveredTimerClock();
        private readonly ScriptedWriteTail _tail = new ScriptedWriteTail();

        public void Dispose() { _root.Dispose(); }

        private HistoryStore NewStore() { return new HistoryStore(_root.Root, _tail, _clock); }
        private MonotonicCut Cut(double seconds) { return new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(seconds)); }
        private ExecutionBinding Binding(string id) { return HistorySpecimen.Binding(_root.Path, id); }

        private HistoryCommitStatus Commit(HistoryStore store, ExecutionBinding binding, HistoryRecord record)
        {
            return store.Replace(HistorySpecimen.Grant(binding, 3), binding, record.Revision - 1, HistoryFormat.Encode(record), Cut(30), CancellationToken.None).Status;
        }

        [Fact]
        public void Replace_ThenRead_ReturnsEveryFieldUnchanged_AfterRestart()
        {
            ExecutionBinding binding = Binding("exec-round-trip");
            HistoryRecord first = HistorySpecimen.Full(binding, 1);
            Assert.Equal(HistoryCommitStatus.Committed, Commit(NewStore(), binding, first));
            HistoryRecord second = HistorySpecimen.Full(binding, 2);
            HistoryStore writer = NewStore();
            Assert.Equal(HistoryCommitStatus.Committed, Commit(writer, binding, second));

            StoredHistory stored = NewStore().Read(binding, Cut(30), CancellationToken.None);
            Assert.Equal(StoredHistoryStatus.Found, stored.Status);
            HistoryDecoding decoded = HistoryFormat.Decode(stored.Content, binding);
            Assert.Equal(2, decoded.Revision);
            HistoryFormatUnitTest.AssertSameFields(HistoryFieldView.Of(second), HistoryFieldView.Of(decoded.Record));
            // [Constraint] owned cleanup: one record file remains and no admitted tail is still held.
            _root.OnlyFile();
            Assert.Equal(0, _tail.Held);
            Assert.Equal(2, _tail.Disposals);
            Assert.Same(binding, _tail.LastPresented.Binding);
        }

        [Fact]
        public void Read_AnswersAbsent_WhenNothingWasCommitted()
        {
            Assert.Equal(StoredHistoryStatus.Absent, NewStore().Read(Binding("exec-none"), Cut(30), CancellationToken.None).Status);
            Assert.Empty(_root.Files());
        }

        [Fact]
        public void Replace_AnswersConflict_AndKeepsRecord_WhenExpectedRevisionIsNotCurrent()
        {
            ExecutionBinding binding = Binding("exec-conflict");
            HistoryStore store = NewStore();
            Assert.Equal(HistoryCommitStatus.Committed, Commit(store, binding, HistorySpecimen.Plain(binding, 1, "first")));
            byte[] before = File.ReadAllBytes(_root.OnlyFile());
            Assert.Equal(HistoryCommitStatus.Conflict, Commit(store, binding, HistorySpecimen.Plain(binding, 1, "again")));
            Assert.Equal(HistoryCommitStatus.Conflict, store.Replace(HistorySpecimen.Grant(binding, 3), binding, 2, HistoryFormat.Encode(HistorySpecimen.Plain(binding, 3, "ahead")), Cut(30), CancellationToken.None).Status);
            Assert.Equal(before, File.ReadAllBytes(_root.OnlyFile()));
            Assert.Equal(0, _tail.Held);
        }

        [Fact]
        public void Replace_SubmitsNothing_WhenContentIsNotTheNextRevisionOfTheBinding()
        {
            ExecutionBinding binding = Binding("exec-shape");
            HistoryStore store = NewStore();
            Assert.Equal(HistoryCommitStatus.NotSubmitted, store.Replace(HistorySpecimen.Grant(binding, 3), binding, 0, HistoryFormat.Encode(HistorySpecimen.Plain(binding, 2, "skip")), Cut(30), CancellationToken.None).Status);
            Assert.Equal(HistoryCommitStatus.NotSubmitted, store.Replace(HistorySpecimen.Grant(binding, 3), binding, 0, HistoryFormat.Encode(HistorySpecimen.Plain(Binding("exec-other"), 1, "x")), Cut(30), CancellationToken.None).Status);
            Assert.Equal(HistoryCommitStatus.NotSubmitted, store.Replace(HistorySpecimen.Grant(Binding("exec-other"), 3), binding, 0, HistoryFormat.Encode(HistorySpecimen.Plain(binding, 1, "x")), Cut(30), CancellationToken.None).Status);
            Assert.Equal(0, _tail.Begun);
            Assert.Empty(_root.Files());
        }

        [Fact]
        public void Read_AnswersForeign_WhenBindingIsOutsideRootOrAnotherActivation()
        {
            ExecutionBinding binding = Binding("exec-foreign");
            HistoryStore store = NewStore();
            Assert.Equal(HistoryCommitStatus.Committed, Commit(store, binding, HistorySpecimen.Plain(binding, 1, "m")));
            Assert.Equal(StoredHistoryStatus.Foreign, store.Read(new ExecutionBinding(binding.Root, binding.ExecutionId, "act-other"), Cut(30), CancellationToken.None).Status);
            Assert.Equal(StoredHistoryStatus.Foreign, store.Read(new ExecutionBinding(new StorageRoot(_root.Path + "-elsewhere"), binding.ExecutionId, binding.ActivationId), Cut(30), CancellationToken.None).Status);
            Assert.Equal(StoredHistoryStatus.Foreign, store.Read(new ExecutionBinding(binding.Root, "..", binding.ActivationId), Cut(30), CancellationToken.None).Status);
            Assert.Equal(StoredHistoryStatus.Found, store.Read(binding, Cut(30), CancellationToken.None).Status);
        }

        // [Constraint] torn frame: the discovered record is cut short or a byte changes. The store reports Corrupt and
        //   never repairs or overwrites it, even for a replacement that expects the last good revision.
        [Fact]
        public void Read_AnswersCorrupt_AndReplaceNeverRepairs_WhenRecordIsTorn()
        {
            ExecutionBinding binding = Binding("exec-torn");
            HistoryStore store = NewStore();
            Assert.Equal(HistoryCommitStatus.Committed, Commit(store, binding, HistorySpecimen.Full(binding, 1)));
            string record = _root.OnlyFile();
            byte[] good = File.ReadAllBytes(record);
            byte[] torn = new byte[good.Length / 2];
            Array.Copy(good, torn, torn.Length);
            File.WriteAllBytes(record, torn);
            Assert.Equal(StoredHistoryStatus.Corrupt, store.Read(binding, Cut(30), CancellationToken.None).Status);
            Assert.Equal(HistoryCommitStatus.Conflict, Commit(store, binding, HistorySpecimen.Full(binding, 2)));
            Assert.Equal(torn, File.ReadAllBytes(record));
            byte[] flipped = (byte[])good.Clone();
            flipped[flipped.Length - 3] ^= 0x01;
            File.WriteAllBytes(record, flipped);
            Assert.Equal(StoredHistoryStatus.Corrupt, NewStore().Read(binding, Cut(30), CancellationToken.None).Status);
            Assert.Equal(record, _root.OnlyFile());
        }

        // [Constraint] interrupted write: a reader in another handle holds the record without sharing Delete, so the
        //   rename over it is refused after the new frame was written and flushed. The old revision stays readable and
        //   the store leaves no file of its own behind.
        [Fact]
        public void Replace_KeepsOldRevisionAndNoLeftover_WhenRenameIsRefused()
        {
            ExecutionBinding binding = Binding("exec-interrupted");
            HistoryStore store = NewStore();
            Assert.Equal(HistoryCommitStatus.Committed, Commit(store, binding, HistorySpecimen.Plain(binding, 1, "old")));
            string record = _root.OnlyFile();
            HistoryCommitStatus status;
            using (new FileStream(record, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                status = Commit(store, binding, HistorySpecimen.Plain(binding, 2, "new"));
            }
            Assert.Equal(HistoryCommitStatus.Unavailable, status);
            Assert.Equal(0, _tail.Held);
            StoredHistory stored = NewStore().Read(binding, Cut(30), CancellationToken.None);
            Assert.Equal(StoredHistoryStatus.Found, stored.Status);
            Assert.Equal("old", HistoryFormat.Decode(stored.Content, binding).Record.Activation.MeaningDigest);
            Assert.Equal(record, _root.OnlyFile());
            Assert.Equal(HistoryCommitStatus.Committed, Commit(store, binding, HistorySpecimen.Plain(binding, 2, "new")));
        }

        // [Constraint] the frame bound is inclusive on both paths: a record of exactly the bound is written and read
        //   whole; a larger frame is refused before admission, and a larger record file is reported Oversize unread.
        [Fact]
        public void ReplaceAndRead_AcceptFrameAtBound_AndRefuseOversizeExplicitly()
        {
            ExecutionBinding binding = Binding("exec-bound");
            HistoryStore store = NewStore();
            byte[] over = HistoryFormat.Encode(HistorySpecimen.OfFrameSize(binding, 1, HistoryFormat.MaxRecordBytes + 2));
            Assert.Equal(HistoryCommitStatus.Oversize, store.Replace(HistorySpecimen.Grant(binding, 3), binding, 0, over, Cut(30), CancellationToken.None).Status);
            Assert.Equal(0, _tail.Begun);
            Assert.Empty(_root.Files());

            HistoryRecord largest = HistorySpecimen.OfFrameSize(binding, 1, HistoryFormat.MaxRecordBytes);
            Assert.Equal(HistoryCommitStatus.Committed, Commit(store, binding, largest));
            StoredHistory stored = NewStore().Read(binding, Cut(30), CancellationToken.None);
            Assert.Equal(StoredHistoryStatus.Found, stored.Status);
            Assert.Equal(HistoryFormat.MaxRecordBytes, stored.Content.Length);

            string record = _root.OnlyFile();
            using (var file = new FileStream(record, FileMode.Open, FileAccess.Write)) { file.SetLength(HistoryFormat.MaxRecordBytes + 1L); }
            Assert.Equal(StoredHistoryStatus.Oversize, NewStore().Read(binding, Cut(30), CancellationToken.None).Status);
            Assert.Equal(HistoryCommitStatus.Conflict, Commit(store, binding, HistorySpecimen.Plain(binding, 2, "m")));
            Assert.Equal(HistoryFormat.MaxRecordBytes + 1L, new FileInfo(record).Length);
        }

        [Fact]
        public void Replace_WritesNothing_WhenTailIsStaleOrClosed()
        {
            ExecutionBinding binding = Binding("exec-refused");
            HistoryStore store = NewStore();
            _tail.Answer = BeginTailStatus.Stale;
            Assert.Equal(HistoryCommitStatus.Stale, Commit(store, binding, HistorySpecimen.Plain(binding, 1, "m")));
            _tail.Answer = BeginTailStatus.Closed;
            Assert.Equal(HistoryCommitStatus.Closed, Commit(store, binding, HistorySpecimen.Plain(binding, 1, "m")));
            Assert.Equal(2, _tail.Begun);
            Assert.Empty(_root.Files());
        }

        [Fact]
        public void Replace_AnswersExpiredBeforeAnyNativeWork_WhenCutAlreadyLapsed()
        {
            ExecutionBinding binding = Binding("exec-lapsed");
            MonotonicCut cut = Cut(1);
            _clock.Advance(TimeSpan.FromSeconds(2));
            Assert.Equal(HistoryCommitStatus.Expired, NewStore().Replace(HistorySpecimen.Grant(binding, 3), binding, 0, HistoryFormat.Encode(HistorySpecimen.Plain(binding, 1, "m")), cut, CancellationToken.None).Status);
            Assert.Equal(StoredHistoryStatus.Expired, NewStore().Read(binding, cut, CancellationToken.None).Status);
            Assert.Equal(0, _tail.Begun);
            Assert.Empty(_root.Files());
        }

        // [Constraint] A32: the read is held inside its native open by an unacknowledged oplock break while the cut
        //   lapses; it returns only after the break ends, answering Expired, and another execution's store work
        //   progresses meanwhile on the same store instance.
        [Fact]
        public void Read_ReturnsOnlyAfterStalledOpenReturns_AnsweringExpired_WhileOtherExecutionProgresses()
        {
            ExecutionBinding stalled = Binding("exec-stalled");
            ExecutionBinding other = Binding("exec-progress");
            HistoryStore store = NewStore();
            Assert.Equal(HistoryCommitStatus.Committed, Commit(store, stalled, HistorySpecimen.Plain(stalled, 1, "m")));
            using (HistoryFileOplock oplock = HistoryFileOplock.Hold(_root.OnlyFile()))
            {
                MonotonicCut cut = Cut(5);
                Task<StoredHistory> read = Task.Run(() => store.Read(stalled, cut, CancellationToken.None));
                Assert.True(oplock.BreakStarted(Watchdog), "the store's open never reached the held file");
                _clock.Advance(TimeSpan.FromSeconds(10));
                Assert.Equal(HistoryCommitStatus.Committed, Commit(store, other, HistorySpecimen.Plain(other, 1, "o")));
                Assert.Equal(StoredHistoryStatus.Found, store.Read(other, Cut(5), CancellationToken.None).Status);
                Assert.False(read.IsCompleted, "the stalled read returned before its native open did");
                oplock.Release();
                Assert.True(read.Wait(Watchdog), "the read did not return after the break ended");
                Assert.Equal(StoredHistoryStatus.Expired, read.Result.Status);
            }
            Assert.Equal(StoredHistoryStatus.Found, store.Read(stalled, Cut(5), CancellationToken.None).Status);
        }

        // [Constraint] the admitted tail is held for the whole stalled native operation and given back only after it
        //   returned; a replacement that completes after the cut lapsed is still reported Committed, its truth.
        [Fact]
        public void Replace_HoldsTailUntilStalledNativeWorkReturns_ThenAnswersCommitted()
        {
            ExecutionBinding binding = Binding("exec-stalled-write");
            HistoryStore store = NewStore();
            Assert.Equal(HistoryCommitStatus.Committed, Commit(store, binding, HistorySpecimen.Plain(binding, 1, "old")));
            Task<HistoryCommit> replace;
            using (HistoryFileOplock oplock = HistoryFileOplock.Hold(_root.OnlyFile()))
            {
                MonotonicCut cut = Cut(5);
                byte[] content = HistoryFormat.Encode(HistorySpecimen.Plain(binding, 2, "new"));
                replace = Task.Run(() => store.Replace(HistorySpecimen.Grant(binding, 3), binding, 1, content, cut, CancellationToken.None));
                Assert.True(oplock.BreakStarted(Watchdog), "the store's open never reached the held file");
                _clock.Advance(TimeSpan.FromSeconds(10));
                Assert.Equal(1, _tail.Held);
                Assert.False(replace.IsCompleted, "the stalled replacement returned before its native work did");
                oplock.Release();
                Assert.True(replace.Wait(Watchdog), "the replacement did not return after the break ended");
            }
            Assert.Equal(HistoryCommitStatus.Committed, replace.Result.Status);
            Assert.Equal(0, _tail.Held);
            StoredHistory stored = store.Read(binding, Cut(5), CancellationToken.None);
            Assert.Equal("new", HistoryFormat.Decode(stored.Content, binding).Record.Activation.MeaningDigest);
            _root.OnlyFile();
        }
    }
}
