// ◆ Real-file unit cases for HistoryStore on an owned root: chunked commits published by the head, restart reads,
//   unpublished and damaged bytes, genesis states, absence pairs, the failed-rename re-read and native stalls.
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] the history folder's file names (log, head, head.tmp) are this unit's private layout, named only
    //   here, in the unit's own cases, to place damage and crash leftovers; they change with the format. The write
    //   tail is a scripted admission (the real authority join is M1). Fixture watchdogs bound waits; only the
    //   controlled clock moves the cut. Commits are bounded by an explicit test value.
    // [Constraint] restart states that recover automatically: a head temporary file without a head (crash before
    //   head(0) was published) and head(0) without a log. Refused and preserved, never repaired: a log without a head,
    //   a log shorter than the published end, and damaged committed chunks.
    public sealed class HistoryStoreUnitTest : IDisposable
    {
        private const long TestCommitBytes = 1024 * 1024;
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(20);
        private readonly OwnedHistoryRoot _root = new OwnedHistoryRoot();
        private readonly UndeliveredTimerClock _clock = new UndeliveredTimerClock();
        private readonly ScriptedWriteTail _tail = new ScriptedWriteTail();

        public void Dispose() { _root.Dispose(); }

        private HistoryStore NewStore(long bound = TestCommitBytes) { return new HistoryStore(_root.Root, _tail, _clock, bound); }
        private MonotonicCut Cut(double seconds = 30) { return new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(seconds)); }
        private ExecutionBinding Binding(string id) { return HistorySpecimen.Binding(_root.Path, id); }
        private string Folder(ExecutionBinding binding) { return Path.Combine(_root.Path, binding.ExecutionId, "history"); }
        private string LogPath(ExecutionBinding binding) { return Path.Combine(Folder(binding), "log"); }
        private string HeadPath(ExecutionBinding binding) { return Path.Combine(Folder(binding), "head"); }

        private HistoryCommit Commit(HistoryStore store, ExecutionBinding binding, HistoryHead expected, HistoryDelta delta, MonotonicCut? cut = null)
        {
            long revision = expected == null ? 1 : expected.Revision + 1;
            byte[] chunks = HistoryFormat.EncodeRevision(binding, revision, delta, expected == null ? HistoryFormat.GenesisDigest : expected.TailDigest);
            return store.Commit(HistorySpecimen.Grant(binding, 3), binding, expected, chunks, cut ?? Cut(), CancellationToken.None);
        }

        private HistoryHead CommitAll(HistoryStore store, ExecutionBinding binding, params HistoryDelta[] deltas)
        {
            HistoryHead head = null;
            foreach (HistoryDelta delta in deltas)
            {
                HistoryCommit commit = Commit(store, binding, head, delta);
                Assert.Equal(HistoryCommitStatus.Committed, commit.Status);
                head = commit.Head;
            }
            return head;
        }

        private HistoryFold ReadAll(HistoryStore store, ExecutionBinding binding, HistoryHead head)
        {
            HistoryRecord record = null;
            long revision = 0;
            string digest = HistoryFormat.GenesisDigest;
            long offset = 0;
            using (var encodedRevision = new MemoryStream())
            {
                while (offset < head.EndOffset)
                {
                    HistoryChunks frame = store.ReadFrames(binding, head, offset, HistoryFormat.ChunkHeaderBytes + HistoryFormat.ChunkPayloadMax, Cut(), CancellationToken.None);
                    if (frame.Status != HistoryChunksStatus.Found) return new HistoryFold(HistoryFrameStatus.Corrupt, null, 0, null);
                    byte[] header = new byte[HistoryFormat.ChunkHeaderBytes];
                    Array.Copy(frame.Content, header, header.Length);
                    ChunkHeader parsed = HistoryFormat.ReadChunkHeader(header);
                    encodedRevision.Write(frame.Content, 0, frame.Content.Length);
                    offset = frame.NextOffset;
                    if (parsed.Index + 1 != parsed.Count) continue;
                    HistoryFold fold = HistoryFormat.Fold(record, revision, digest, encodedRevision.ToArray(), binding);
                    if (fold.Status != HistoryFrameStatus.Valid) return fold;
                    record = fold.Record; revision = fold.Revision; digest = fold.TailDigest;
                    encodedRevision.SetLength(0);
                }
            }
            return new HistoryFold(HistoryFrameStatus.Valid, record, revision, digest);
        }

        [Fact]
        public void Commit_ThenRestartRead_FoldsEveryFieldUnchanged()
        {
            ExecutionBinding binding = Binding("exec-round-trip");
            HistoryHead head = CommitAll(NewStore(), binding, HistorySpecimen.FullDeltas(binding));
            HistoryStore fresh = NewStore();
            HistoryHeadRead read = fresh.ReadHead(binding, Cut(), CancellationToken.None);
            Assert.Equal(HistoryHeadStatus.Found, read.Status);
            Assert.True(HistoryFormat.SameHead(head, read.Head));
            HistoryFold fold = ReadAll(fresh, binding, read.Head);
            Assert.Equal(HistoryFrameStatus.Valid, fold.Status);
            Assert.Equal(HistoryFieldView.Of(HistorySpecimen.Full(binding, HistorySpecimen.FullRevision)), HistoryFieldView.Of(fold.Record));
            Assert.Equal(new[] { "head", "log" }, Array.ConvertAll(Directory.GetFiles(Folder(binding)), Path.GetFileName).OrderBy());
            Assert.Equal(head.EndOffset, new FileInfo(LogPath(binding)).Length);
            Assert.Equal(0, _tail.Held);
            Assert.Equal(HistorySpecimen.FullRevision, _tail.Disposals);
        }

        [Fact]
        public void ReadFrames_NeverExceedsBudget_AndResumesInsideARevision()
        {
            ExecutionBinding binding = Binding("exec-pages");
            HistoryStore store = NewStore();
            HistoryHead first = CommitAll(store, binding, HistorySpecimen.ActivationDelta(binding, "m"));
            string identity = new string('x', HistoryFormat.ChunkPayloadMax) + "\uDC00";
            HistoryHead head = Commit(store, binding, first, HistorySpecimen.FactDelta(identity, 2)).Head;
            long limit = HistoryFormat.ChunkHeaderBytes + HistoryFormat.ChunkPayloadMax;
            HistoryChunks initial = store.ReadFrames(binding, head, 0, first.EndOffset, Cut(), CancellationToken.None);
            Assert.Equal(HistoryChunksStatus.Found, initial.Status);
            Assert.Equal(first.EndOffset, initial.Content.Length);
            Assert.Equal(first.EndOffset, initial.NextOffset);
            Assert.Equal(HistoryFrameStatus.Valid, HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, initial.Content, binding).Status);
            foreach (long insufficient in new[] { 1L, limit - 1 })
            {
                HistoryChunks refused = store.ReadFrames(binding, head, initial.NextOffset, insufficient, Cut(), CancellationToken.None);
                Assert.Equal(HistoryChunksStatus.Budget, refused.Status);
                Assert.Null(refused.Content);
                Assert.Equal(initial.NextOffset, refused.NextOffset);
            }
            HistoryChunks firstFrame = store.ReadFrames(binding, head, initial.NextOffset, limit, Cut(), CancellationToken.None);
            Assert.Equal(HistoryChunksStatus.Found, firstFrame.Status);
            Assert.Equal(limit, firstFrame.Content.Length);
            Assert.True(firstFrame.NextOffset < head.EndOffset);
            Assert.Equal(HistoryChunksStatus.Expired, store.ReadFrames(binding, head, firstFrame.NextOffset, limit, Cut(0), CancellationToken.None).Status);
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                Assert.Equal(HistoryChunksStatus.Unavailable, store.ReadFrames(binding, head, firstFrame.NextOffset, limit, Cut(), withdrawn.Token).Status);
            }
            long offset = firstFrame.NextOffset;
            int followingFrames = 0;
            while (offset < head.EndOffset)
            {
                HistoryChunks rest = store.ReadFrames(binding, head, offset, limit, Cut(), CancellationToken.None);
                Assert.Equal(HistoryChunksStatus.Found, rest.Status);
                Assert.InRange((long)rest.Content.Length, 1L, limit);
                Assert.Equal(offset + rest.Content.Length, rest.NextOffset);
                offset = rest.NextOffset;
                followingFrames++;
            }
            Assert.True(followingFrames > 0);
            Assert.Equal(head.EndOffset, offset);
            Assert.Empty(store.ReadFrames(binding, head, head.EndOffset, limit, Cut(), CancellationToken.None).Content);
            HistoryFold all = ReadAll(NewStore(), binding, head);
            Assert.Equal(HistoryFrameStatus.Valid, all.Status);
            Assert.Equal(identity, all.Record.Events[0].Identity);
            Assert.Equal(0, _tail.Held);
        }

        [Fact]
        public void Commit_AnswersConflict_AndChangesNothing_WhenExpectedIsNotThePublishedHead()
        {
            ExecutionBinding binding = Binding("exec-conflict");
            HistoryStore store = NewStore();
            HistoryHead head = CommitAll(store, binding, HistorySpecimen.ActivationDelta(binding, "m"));
            byte[] log = File.ReadAllBytes(LogPath(binding));
            byte[] published = File.ReadAllBytes(HeadPath(binding));
            Assert.Equal(HistoryCommitStatus.Conflict, Commit(store, binding, null, HistorySpecimen.ActivationDelta(binding, "n")).Status);
            Assert.Equal(HistoryCommitStatus.Conflict, Commit(store, binding, new HistoryHead(head.Revision, head.EndOffset, new string('e', 64)), HistorySpecimen.FactDelta("f", 2)).Status);
            Assert.Equal(log, File.ReadAllBytes(LogPath(binding)));
            Assert.Equal(published, File.ReadAllBytes(HeadPath(binding)));
        }

        [Fact]
        public void Commit_SubmitsNothing_ForInadmissibleRequests_AndRefusesOversizeBeforeAdmission()
        {
            ExecutionBinding binding = Binding("exec-shape");
            HistoryStore store = NewStore();
            byte[] misChained = HistoryFormat.EncodeRevision(binding, 1, HistorySpecimen.ActivationDelta(binding, "m"), new string('a', 64));
            Assert.Equal(HistoryCommitStatus.NotSubmitted, store.Commit(HistorySpecimen.Grant(binding, 3), binding, null, misChained, Cut(), CancellationToken.None).Status);
            byte[] good = HistoryFormat.EncodeRevision(binding, 1, HistorySpecimen.ActivationDelta(binding, "m"), HistoryFormat.GenesisDigest);
            Assert.Equal(HistoryCommitStatus.NotSubmitted, store.Commit(HistorySpecimen.Grant(Binding("exec-other"), 3), binding, null, good, Cut(), CancellationToken.None).Status);
            HistoryStore tight = NewStore(512);
            Assert.Equal(HistoryCommitStatus.Oversize, Commit(tight, binding, null, HistorySpecimen.FactDelta(new string('x', 2000), 1)).Status);
            Assert.Equal(0, _tail.Begun);
            Assert.Empty(_root.Files());
        }

        // [Constraint] bytes past the published end are not history: reads ignore and keep them; only the next admitted
        //   commit retires them before appending.
        [Fact]
        public void UnpublishedBytesPastTheHead_AreIgnoredByReads_AndRetiredOnlyByTheNextCommit()
        {
            ExecutionBinding binding = Binding("exec-unpublished");
            HistoryStore store = NewStore();
            HistoryHead head = CommitAll(store, binding, HistorySpecimen.ActivationDelta(binding, "m"));
            using (var log = new FileStream(LogPath(binding), FileMode.Append)) log.Write(new byte[100], 0, 100);
            Assert.True(HistoryFormat.SameHead(head, store.ReadHead(binding, Cut(), CancellationToken.None).Head));
            Assert.Equal(HistoryFrameStatus.Valid, ReadAll(NewStore(), binding, head).Status);
            Assert.Equal(head.EndOffset + 100, new FileInfo(LogPath(binding)).Length);
            HistoryCommit next = Commit(store, binding, head, HistorySpecimen.FactDelta("f", 2));
            Assert.Equal(HistoryCommitStatus.Committed, next.Status);
            Assert.Equal(next.Head.EndOffset, new FileInfo(LogPath(binding)).Length);
            Assert.Equal(HistoryFrameStatus.Valid, ReadAll(NewStore(), binding, next.Head).Status);
        }

        // [Constraint] a damaged committed final chunk is Corrupt for readers, never truncated or rewritten; a log
        //   shorter than the published end is refused by the commit with nothing changed, never extended.
        [Fact]
        public void DamagedOrLostCommittedBytes_AreCorrupt_AndNeverRepaired()
        {
            ExecutionBinding binding = Binding("exec-damage");
            HistoryStore store = NewStore();
            HistoryHead head = CommitAll(store, binding, HistorySpecimen.ActivationDelta(binding, "m"), HistorySpecimen.FactDelta("f2", 2));
            byte[] log = File.ReadAllBytes(LogPath(binding));
            log[log.Length - 5] ^= 0x10;
            File.WriteAllBytes(LogPath(binding), log);
            Assert.Equal(HistoryFrameStatus.Corrupt, ReadAll(NewStore(), binding, head).Status);
            Assert.Equal(log, File.ReadAllBytes(LogPath(binding)));

            byte[] shorter = new byte[log.Length - 10];
            Array.Copy(log, shorter, shorter.Length);
            File.WriteAllBytes(LogPath(binding), shorter);
            Assert.Equal(HistoryChunksStatus.Corrupt, store.ReadFrames(binding, head, 0, 1 << 20, Cut(), CancellationToken.None).Status);
            Assert.Equal(HistoryCommitStatus.Corrupt, Commit(store, binding, head, HistorySpecimen.FactDelta("f3", 3)).Status);
            Assert.Equal(shorter, File.ReadAllBytes(LogPath(binding)));
            Assert.Equal(0, _tail.Held);
        }

        // [Constraint] genesis: a head temporary file left before head(0) was published is not history (Absent, and the
        //   next commit starts over); head(0) without a log is Absent to readers and committed on; a log without a head
        //   is Corrupt, refused and kept.
        [Fact]
        public void GenesisCrashStates_RecoverOrAreRefused_NeverBecomingAnOlderExecution()
        {
            HistoryStore store = NewStore();
            ExecutionBinding temporaryOnly = Binding("exec-temp-only");
            Directory.CreateDirectory(Folder(temporaryOnly));
            File.WriteAllBytes(Path.Combine(Folder(temporaryOnly), "head.tmp"), new byte[] { 1, 2, 3 });
            Assert.Equal(HistoryHeadStatus.Absent, store.ReadHead(temporaryOnly, Cut(), CancellationToken.None).Status);
            Assert.Equal(HistoryCommitStatus.Committed, Commit(store, temporaryOnly, null, HistorySpecimen.ActivationDelta(temporaryOnly, "m")).Status);

            ExecutionBinding genesisOnly = Binding("exec-genesis-only");
            Directory.CreateDirectory(Folder(genesisOnly));
            var genesis = new HistoryHead(0, 0, HistoryFormat.GenesisDigest);
            File.WriteAllBytes(HeadPath(genesisOnly), HistoryFormat.EncodeHead(genesisOnly, genesis));
            HistoryHeadRead zero = store.ReadHead(genesisOnly, Cut(), CancellationToken.None);
            Assert.Equal(HistoryHeadStatus.Found, zero.Status);
            Assert.Equal(0, zero.Head.Revision);
            Assert.Equal(HistoryCommitStatus.Committed, Commit(store, genesisOnly, zero.Head, HistorySpecimen.ActivationDelta(genesisOnly, "m")).Status);

            ExecutionBinding logOnly = Binding("exec-log-only");
            Directory.CreateDirectory(Folder(logOnly));
            HistoryHead orphan;
            byte[] committed = HistorySpecimen.Chain(logOnly, new[] { HistorySpecimen.ActivationDelta(logOnly, "m") }, out orphan);
            File.WriteAllBytes(LogPath(logOnly), committed);
            Assert.Equal(HistoryHeadStatus.Corrupt, store.ReadHead(logOnly, Cut(), CancellationToken.None).Status);
            Assert.Equal(HistoryCommitStatus.Corrupt, Commit(store, logOnly, null, HistorySpecimen.ActivationDelta(logOnly, "n")).Status);
            Assert.Equal(committed, File.ReadAllBytes(LogPath(logOnly)));
            Assert.False(File.Exists(HeadPath(logOnly)));
        }

        // [Constraint] absence pair: an execution never written under a reachable root is Absent; under a root that is
        //   missing the answer is Unavailable, and a commit never creates that root.
        [Fact]
        public void ReadHead_AnswersAbsentUnderReachableRoot_AndUnavailableUnderMissingRoot()
        {
            Assert.Equal(HistoryHeadStatus.Absent, NewStore().ReadHead(Binding("exec-never"), Cut(), CancellationToken.None).Status);
            string missing = Path.Combine(_root.Path, "no-such-root");
            var root = new StorageRoot(missing);
            var store = new HistoryStore(root, _tail, _clock, TestCommitBytes);
            var binding = new ExecutionBinding(root, "exec-1", "act-exec-1");
            Assert.Equal(HistoryHeadStatus.Unavailable, store.ReadHead(binding, Cut(), CancellationToken.None).Status);
            Assert.Equal(HistoryCommitStatus.Unavailable, Commit(store, binding, null, HistorySpecimen.ActivationDelta(binding, "m")).Status);
            Assert.False(Directory.Exists(missing));
        }

        [Fact]
        public void Commit_PublishesNothing_AndBeginsNoTail_WhenCutAlreadyLapsed()
        {
            ExecutionBinding binding = Binding("exec-lapsed");
            MonotonicCut cut = Cut(1);
            _clock.Advance(TimeSpan.FromSeconds(2));
            Assert.Equal(HistoryCommitStatus.NotPublished, Commit(NewStore(), binding, null, HistorySpecimen.ActivationDelta(binding, "m"), cut).Status);
            Assert.Equal(HistoryHeadStatus.Expired, NewStore().ReadHead(binding, cut, CancellationToken.None).Status);
            Assert.Equal(0, _tail.Begun);
            Assert.Empty(_root.Files());
        }

        // [Constraint] a refused rename is decided by re-reading the published head: still the prior head, so
        //   NotPublished, with the head unchanged; the unpublished chunks are retired by the next commit.
        [Fact]
        public void FailedRename_IsDecidedByReReadingTheHead_NotByTemporaryFiles()
        {
            ExecutionBinding binding = Binding("exec-rename");
            HistoryStore store = NewStore();
            HistoryHead head = CommitAll(store, binding, HistorySpecimen.ActivationDelta(binding, "m"));
            byte[] published = File.ReadAllBytes(HeadPath(binding));
            HistoryCommit refused;
            using (new FileStream(HeadPath(binding), FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                refused = Commit(store, binding, head, HistorySpecimen.FactDelta("f", 2));
            }
            Assert.Equal(HistoryCommitStatus.NotPublished, refused.Status);
            Assert.Equal(published, File.ReadAllBytes(HeadPath(binding)));
            Assert.True(new FileInfo(LogPath(binding)).Length > head.EndOffset);
            Assert.True(HistoryFormat.SameHead(head, store.ReadHead(binding, Cut(), CancellationToken.None).Head));
            HistoryCommit retry = Commit(store, binding, head, HistorySpecimen.FactDelta("f", 2));
            Assert.Equal(HistoryCommitStatus.Committed, retry.Status);
            Assert.Equal(retry.Head.EndOffset, new FileInfo(LogPath(binding)).Length);
            Assert.Equal(0, _tail.Held);
        }

        // [Constraint] A32: a read held in its native open by an unacknowledged oplock break returns only after the
        //   break ends, answering Expired, while another execution progresses on the same store.
        [Fact]
        public void ReadHead_ReturnsOnlyAfterStalledOpenReturns_AnsweringExpired_WhileOtherExecutionProgresses()
        {
            ExecutionBinding stalled = Binding("exec-stalled");
            ExecutionBinding other = Binding("exec-progress");
            HistoryStore store = NewStore();
            CommitAll(store, stalled, HistorySpecimen.ActivationDelta(stalled, "m"));
            using (HistoryFileOplock oplock = HistoryFileOplock.Hold(HeadPath(stalled)))
            {
                MonotonicCut cut = Cut(5);
                Task<HistoryHeadRead> read = Task.Run(() => store.ReadHead(stalled, cut, CancellationToken.None));
                Assert.True(oplock.BreakStarted(Watchdog), "the store's open never reached the held file");
                _clock.Advance(TimeSpan.FromSeconds(10));
                CommitAll(store, other, HistorySpecimen.ActivationDelta(other, "o"));
                Assert.Equal(HistoryHeadStatus.Found, store.ReadHead(other, Cut(), CancellationToken.None).Status);
                Assert.False(read.IsCompleted, "the stalled read returned before its native open did");
                oplock.Release();
                Assert.True(read.Wait(Watchdog), "the read did not return after the break ended");
                Assert.Equal(HistoryHeadStatus.Expired, read.Result.Status);
            }
        }

        // [Constraint] the admitted tail is held through a stalled native call; then the lapsed cut stops the
        //   commit before any further native submission: NotPublished, head unchanged, tail given back.
        [Fact]
        public void Commit_HoldsTailThroughStalledNativeCall_ThenStopsUnpublishedAtTheLapsedCut()
        {
            ExecutionBinding binding = Binding("exec-stalled-commit");
            HistoryStore store = NewStore();
            HistoryHead head = CommitAll(store, binding, HistorySpecimen.ActivationDelta(binding, "m"));
            long logLength = new FileInfo(LogPath(binding)).Length;
            Task<HistoryCommit> commit;
            using (HistoryFileOplock oplock = HistoryFileOplock.Hold(HeadPath(binding)))
            {
                MonotonicCut cut = Cut(5);
                commit = Task.Run(() => Commit(store, binding, head, HistorySpecimen.FactDelta("f", 2), cut));
                Assert.True(oplock.BreakStarted(Watchdog), "the store's open never reached the held file");
                _clock.Advance(TimeSpan.FromSeconds(10));
                Assert.Equal(1, _tail.Held);
                Assert.False(commit.IsCompleted);
                oplock.Release();
                Assert.True(commit.Wait(Watchdog));
            }
            Assert.Equal(HistoryCommitStatus.NotPublished, commit.Result.Status);
            Assert.Equal(0, _tail.Held);
            Assert.True(HistoryFormat.SameHead(head, store.ReadHead(binding, Cut(), CancellationToken.None).Head));
            Assert.Equal(logLength, new FileInfo(LogPath(binding)).Length);
        }

        private HistoryCommit CommitWithClock(ExecutionBinding binding, HistoryHead expected, byte[] chunks, long lapseAfter)
        {
            var store = new HistoryStore(_root.Root, _tail, new LapsingClock(lapseAfter), TestCommitBytes);
            return store.Commit(HistorySpecimen.Grant(binding, 3), binding, expected, chunks, new MonotonicCut(0, TimeSpan.FromSeconds(30)), CancellationToken.None);
        }

        // [Constraint] the store reads the clock once per elapsed check, in this order for a 3-chunk revision at a
        //   published head: 1 entry, 2 under the tail, 3 head probe, 4 log open, 5-7 each chunk, 8 flush, 9 temporary
        //   head, 10 its flush, 11 rename. A lapse at reading k+1 stops before that step, after exactly k+1 readings;
        //   at k = 11 nothing lapses and the commit publishes after 11 readings. Each row pins what exists at that stop.
        [Fact]
        public void Commit_StopsBeforeTheNextNativeStep_AtEachPinnedReading()
        {
            for (long k = 0; k <= 11; k++)
            {
                ExecutionBinding binding = Binding("exec-sweep-" + k);
                HistoryHead head = CommitAll(NewStore(), binding, HistorySpecimen.ActivationDelta(binding, "m"));
                byte[] chunks = HistoryFormat.EncodeRevision(binding, 2, HistorySpecimen.FactDelta(new string('x', 300 * 1024), 2), head.TailDigest);
                long[] frames = FrameEnds(chunks);
                Assert.Equal(3, frames.Length);
                var clock = new LapsingClock(k);
                HistoryCommit commit = new HistoryStore(_root.Root, _tail, clock, TestCommitBytes).Commit(HistorySpecimen.Grant(binding, 3), binding, head, chunks, new MonotonicCut(0, TimeSpan.FromSeconds(30)), CancellationToken.None);
                HistoryHead now = NewStore().ReadHead(binding, Cut(), CancellationToken.None).Head;
                long written = new FileInfo(LogPath(binding)).Length - head.EndOffset;
                bool temporary = File.Exists(Path.Combine(Folder(binding), "head.tmp"));
                string at = "k=" + k;
                Assert.Equal(0, _tail.Held);
                if (k == 11)
                {
                    Assert.Equal(HistoryCommitStatus.Committed, commit.Status);
                    Assert.Equal(11, clock.Readings);
                    Assert.Equal(2, now.Revision);
                    Assert.True(HistoryFormat.SameHead(commit.Head, now), at);
                    Assert.Equal(chunks.Length, written);
                    Assert.False(temporary, at);
                    continue;
                }
                Assert.True(commit.Status == HistoryCommitStatus.NotPublished, at + " answered " + commit.Status);
                Assert.True(clock.Readings == k + 1, at + " read the clock " + clock.Readings + " times");
                Assert.True(HistoryFormat.SameHead(head, now), at);
                long expectedWritten = k <= 4 ? 0 : k <= 7 ? frames[k - 5] : chunks.Length;
                Assert.True(expectedWritten == written, at + " wrote " + written + " bytes, expected " + expectedWritten);
                Assert.True(temporary == (k == 9 || k == 10), at + " temporary head present: " + temporary);
            }
        }

        // [Constraint] genesis reads the clock: 1 entry, 2 under the tail, 3-6 the head probes (head, log, head
        //   temporary file, root), 7 history folder, 8-10 head(0) temporary head, flush and rename, 11 log open,
        //   12 the chunk, 13 flush, 14-16 revision 1's temporary head, flush and rename. A lapse at reading k+1 leaves
        //   exactly the pinned state: no history folder before step 7; head(0) published only from k = 10; no
        //   revision 1 before k = 16.
        [Fact]
        public void Genesis_StopsBeforeEachStep_AtEachPinnedReading()
        {
            for (long k = 0; k <= 16; k++)
            {
                ExecutionBinding binding = Binding("exec-genesis-" + k);
                byte[] chunks = HistoryFormat.EncodeRevision(binding, 1, HistorySpecimen.ActivationDelta(binding, "m"), HistoryFormat.GenesisDigest);
                var clock = new LapsingClock(k);
                HistoryCommit commit = new HistoryStore(_root.Root, _tail, clock, TestCommitBytes).Commit(HistorySpecimen.Grant(binding, 3), binding, null, chunks, new MonotonicCut(0, TimeSpan.FromSeconds(30)), CancellationToken.None);
                string at = "k=" + k;
                bool folder = Directory.Exists(Folder(binding));
                bool temporary = File.Exists(Path.Combine(Folder(binding), "head.tmp"));
                bool log = File.Exists(LogPath(binding));
                HistoryHeadRead head = NewStore().ReadHead(binding, Cut(), CancellationToken.None);
                Assert.Equal(0, _tail.Held);
                if (k == 16)
                {
                    Assert.Equal(HistoryCommitStatus.Committed, commit.Status);
                    Assert.Equal(16, clock.Readings);
                    Assert.Equal(1, head.Head.Revision);
                    continue;
                }
                Assert.True(commit.Status == HistoryCommitStatus.NotPublished, at + " answered " + commit.Status);
                Assert.True(clock.Readings == k + 1, at + " read the clock " + clock.Readings + " times");
                Assert.True(folder == k >= 7, at + " history folder present: " + folder);
                Assert.True(temporary == (k == 8 || k == 9 || k == 14 || k == 15), at + " temporary head present: " + temporary);
                Assert.True(log == k >= 11, at + " log present: " + log);
                if (k < 10) Assert.True(head.Status == HistoryHeadStatus.Absent, at + " head " + head.Status);
                else Assert.True(head.Status == HistoryHeadStatus.Found && head.Head.Revision == 0, at + " head " + head.Status);
            }
        }

        private static long[] FrameEnds(byte[] chunks)
        {
            var ends = new System.Collections.Generic.List<long>();
            int offset = 0;
            while (offset < chunks.Length)
            {
                byte[] header = new byte[HistoryFormat.ChunkHeaderBytes];
                Array.Copy(chunks, offset, header, 0, header.Length);
                offset += HistoryFormat.ChunkHeaderBytes + HistoryFormat.ReadChunkHeader(header).PayloadLength;
                ends.Add(offset);
            }
            return ends.ToArray();
        }

        // [Constraint] correction 1: a lapse found right after a refused rename starts no re-read; the outcome stays
        //   EndedUnestablished; with the cut still open the re-read decides NotPublished; never Committed.
        [Fact]
        public void FailedRename_StaysUnestablished_WhenTheCutLapsesBeforeTheReRead()
        {
            var statuses = new System.Collections.Generic.List<HistoryCommitStatus>();
            for (long k = 8; k < 20; k++)
            {
                ExecutionBinding binding = Binding("exec-rename-lapse-" + k);
                HistoryHead head = CommitAll(NewStore(), binding, HistorySpecimen.ActivationDelta(binding, "m"));
                byte[] chunks = HistoryFormat.EncodeRevision(binding, 2, HistorySpecimen.FactDelta("f", 2), head.TailDigest);
                HistoryCommit commit;
                using (new FileStream(HeadPath(binding), FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    commit = CommitWithClock(binding, head, chunks, k);
                }
                Assert.NotEqual(HistoryCommitStatus.Committed, commit.Status);
                Assert.True(HistoryFormat.SameHead(head, NewStore().ReadHead(binding, Cut(), CancellationToken.None).Head));
                statuses.Add(commit.Status);
            }
            Assert.Contains(HistoryCommitStatus.EndedUnestablished, statuses);
            Assert.Equal(HistoryCommitStatus.NotPublished, statuses[statuses.Count - 1]);
        }

        [Fact]
        public void Commit_WritesNothing_WhenTailIsStaleOrClosed()
        {
            ExecutionBinding binding = Binding("exec-refused");
            HistoryStore store = NewStore();
            _tail.Answer = BeginTailStatus.Stale;
            Assert.Equal(HistoryCommitStatus.Stale, Commit(store, binding, null, HistorySpecimen.ActivationDelta(binding, "m")).Status);
            _tail.Answer = BeginTailStatus.Closed;
            Assert.Equal(HistoryCommitStatus.Closed, Commit(store, binding, null, HistorySpecimen.ActivationDelta(binding, "m")).Status);
            Assert.Equal(2, _tail.Begun);
            Assert.Empty(_root.Files());
        }

        // [Constraint] format-private: a whole head of another format version (its version field changed and its own
        //   digest recomputed) is Incompatible, not Corrupt.
        [Fact]
        public void ReadHead_AnswersIncompatible_ForAWholeHeadOfAnotherVersion()
        {
            ExecutionBinding binding = Binding("exec-version");
            CommitAll(NewStore(), binding, HistorySpecimen.ActivationDelta(binding, "m"));
            byte[] head = File.ReadAllBytes(HeadPath(binding));
            Array.Copy(BitConverter.GetBytes(HistoryFormat.Version + 1), 0, head, 8, 4);
            byte[] digest;
            using (var sha = System.Security.Cryptography.SHA256.Create()) { digest = sha.ComputeHash(head, 0, head.Length - 32); }
            Array.Copy(digest, 0, head, head.Length - 32, 32);
            File.WriteAllBytes(HeadPath(binding), head);
            Assert.Equal(HistoryHeadStatus.Incompatible, NewStore().ReadHead(binding, Cut(), CancellationToken.None).Status);
        }

        // [Constraint] ruling: a leftover head temporary file that validates as a head of revision 1 or more, with head
        //   and log missing, is evidence that history existed: Corrupt, refused and kept, never Absent.
        [Fact]
        public void LeftoverTemporaryHeadOfACommittedRevision_IsCorrupt_AndKept()
        {
            ExecutionBinding binding = Binding("exec-lost-history");
            HistoryHead head = CommitAll(NewStore(), binding, HistorySpecimen.ActivationDelta(binding, "m"));
            string temporary = Path.Combine(Folder(binding), "head.tmp");
            File.WriteAllBytes(temporary, HistoryFormat.EncodeHead(binding, head));
            File.Delete(HeadPath(binding));
            File.Delete(LogPath(binding));
            HistoryStore store = NewStore();
            Assert.Equal(HistoryHeadStatus.Corrupt, store.ReadHead(binding, Cut(), CancellationToken.None).Status);
            Assert.Equal(HistoryCommitStatus.Corrupt, Commit(store, binding, null, HistorySpecimen.ActivationDelta(binding, "n")).Status);
            Assert.True(File.Exists(temporary));
            Assert.False(File.Exists(HeadPath(binding)));
        }

        // [Constraint] ExecutionBinding declares ids that differ only in ASCII letter case to be one execution: an
        //   alias binding reads, folds and extends the one real history directory named by the lower spelling, and the
        //   stored bytes keep the committed spelling. The activation id stays exact.
        [Fact]
        public void ReadAndCommit_UnderAnAliasSpelling_UseTheSameRealDirectory_AndKeepTheStoredSpelling()
        {
            ExecutionBinding lower = Binding("exec-alias");
            HistoryStore store = NewStore();
            HistoryHead head = CommitAll(store, lower, HistorySpecimen.ActivationDelta(lower, "m"));
            var alias = new ExecutionBinding(lower.Root, "EXEC-Alias", lower.ActivationId);

            HistoryHeadRead read = NewStore().ReadHead(alias, Cut(), CancellationToken.None);
            Assert.Equal(HistoryHeadStatus.Found, read.Status);
            Assert.True(HistoryFormat.SameHead(head, read.Head));
            HistoryFold fold = ReadAll(NewStore(), alias, read.Head);
            Assert.Equal(HistoryFrameStatus.Valid, fold.Status);
            Assert.Equal("exec-alias", fold.Record.Binding.ExecutionId);
            HistoryCommit second = Commit(store, alias, head, HistorySpecimen.FactDelta("f2", 2));
            Assert.Equal(HistoryCommitStatus.Committed, second.Status);
            Assert.Equal(new[] { "exec-alias" }, Array.ConvertAll(Directory.GetDirectories(_root.Path), Path.GetFileName));
            Assert.Equal(2, ReadAll(NewStore(), lower, second.Head).Revision);
            Assert.Equal(new[] { "head", "log" }, Array.ConvertAll(Directory.GetFiles(Folder(lower)), Path.GetFileName).OrderBy());
        }

        [Fact]
        public void Commit_ACapitalizedExecutionId_UsesTheLowerSpellingDirectory_AndReadsBackUnderEverySpelling()
        {
            ExecutionBinding capitalized = Binding("Exec-Upper");
            HistoryStore store = NewStore();

            HistoryHead head = CommitAll(store, capitalized, HistorySpecimen.ActivationDelta(capitalized, "m"));

            Assert.Equal(new[] { "exec-upper" }, Array.ConvertAll(Directory.GetDirectories(_root.Path), Path.GetFileName));
            foreach (string spelling in new[] { "Exec-Upper", "exec-upper", "EXEC-UPPER" })
            {
                var binding = new ExecutionBinding(capitalized.Root, spelling, capitalized.ActivationId);
                HistoryHeadRead read = NewStore().ReadHead(binding, Cut(), CancellationToken.None);
                Assert.True(read.Status == HistoryHeadStatus.Found, spelling + " names the same execution");
                Assert.True(HistoryFormat.SameHead(head, read.Head));
                Assert.Equal(HistoryFrameStatus.Valid, ReadAll(NewStore(), binding, read.Head).Status);
            }
        }

        [Fact]
        public void ReadHead_KeepsADistinctExecutionAnotherActivationAndANonAsciiLookalikeApart()
        {
            ExecutionBinding lower = Binding("exec-alias");
            CommitAll(NewStore(), lower, HistorySpecimen.ActivationDelta(lower, "m"));

            Assert.Equal(HistoryHeadStatus.Foreign, NewStore().ReadHead(new ExecutionBinding(lower.Root, "EXEC-ALIAS", lower.ActivationId.ToUpperInvariant()), Cut(), CancellationToken.None).Status);
            Assert.Equal(HistoryHeadStatus.Absent, NewStore().ReadHead(new ExecutionBinding(lower.Root, "EXEC-OTHER", lower.ActivationId), Cut(), CancellationToken.None).Status);
            Assert.Equal(HistoryHeadStatus.Foreign, NewStore().ReadHead(new ExecutionBinding(lower.Root, "exec-\u0131lias", lower.ActivationId), Cut(), CancellationToken.None).Status);
            Assert.Equal(new[] { "exec-alias" }, Array.ConvertAll(Directory.GetDirectories(_root.Path), Path.GetFileName));
        }

        // [Constraint] the fold's edge letters: 'A' and 'Z' are folded, so every spelling of one id names one directory
        //   and reads the same head.
        [Fact]
        public void ReadHead_FoldsTheEdgeLettersAAndZ_ToOneDirectoryPerExecution()
        {
            ExecutionBinding first = Binding("AZ-hist");
            HistoryHead head = Commit(NewStore(), first, null, HistorySpecimen.ActivationDelta(first, "m")).Head;
            Assert.Equal(new[] { "az-hist" }, Array.ConvertAll(Directory.GetDirectories(_root.Path), Path.GetFileName));
            foreach (string spelling in new[] { "az-hist", "aZ-HIST", "Az-Hist", "AZ-HIST" })
            {
                HistoryHeadRead read = NewStore().ReadHead(new ExecutionBinding(first.Root, spelling, first.ActivationId), Cut(), CancellationToken.None);
                Assert.Equal(HistoryHeadStatus.Found, read.Status);
                Assert.True(HistoryFormat.SameHead(head, read.Head));
            }
            ExecutionBinding z = Binding("ZZ-z");
            Commit(NewStore(), z, null, HistorySpecimen.ActivationDelta(z, "m"));
            Assert.Equal(HistoryHeadStatus.Found, NewStore().ReadHead(new ExecutionBinding(z.Root, "zz-Z", z.ActivationId), Cut(), CancellationToken.None).Status);
            Assert.Equal(2, Directory.GetDirectories(_root.Path).Length);
        }

        // [Constraint] a grant for another activation id that differs only in case submits nothing and creates no
        //   directory; a record for a root that differs only in case is Foreign, the exact root is Valid.
        [Fact]
        public void Commit_AndFold_KeepActivationIdAndRootCaseExact()
        {
            ExecutionBinding binding = Binding("exec-g");
            var otherActivation = new ExecutionBinding(binding.Root, "exec-g", binding.ActivationId.ToUpperInvariant());
            byte[] chunks = HistoryFormat.EncodeRevision(binding, 1, HistorySpecimen.ActivationDelta(binding, "m"), HistoryFormat.GenesisDigest);
            Assert.Equal(HistoryCommitStatus.NotSubmitted, NewStore().Commit(HistorySpecimen.Grant(otherActivation, 3), binding, null, chunks, Cut(), CancellationToken.None).Status);
            Assert.Empty(Directory.GetDirectories(_root.Path));
            var otherRoot = new ExecutionBinding(new StorageRoot(binding.Root.Identity.ToUpperInvariant()), binding.ExecutionId, binding.ActivationId);
            Assert.NotEqual(binding.Root.Identity, otherRoot.Root.Identity);
            Assert.Equal(HistoryFrameStatus.Foreign, HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, chunks, otherRoot).Status);
            Assert.Equal(HistoryFrameStatus.Valid, HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, chunks, binding).Status);
        }

        // [Constraint] LifecycleFact.Session survives real storage: committed through the store as a current-version
        //   revision and read back by a fresh store and fold with its exact id and occurrence, distinct from the
        //   closure target; a fact with no Session stays null. The log's frames and head carry the written Version.
        [Fact]
        public void ReadAll_KeepsAFactsSession_ThroughRealStorageAndAFreshStore()
        {
            ExecutionBinding binding = Binding("exec-session");
            var withSession = new LifecycleFact("loss-1", LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome, BoundaryObservationKind.StopObserved, ObservedEffect.Unknown, TerminalDeliveryStanding.None, null, null, null,
                HistorySpecimen.Time(5), HistorySpecimen.Time(6), HistorySpecimen.Time(7), OwnClosureScope.Session, new ObservedSession("main", 1), new ObservedSession("other", 2), null, 2);
            var without = new LifecycleFact("loss-2", LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome, BoundaryObservationKind.Disconnected, ObservedEffect.Unknown, TerminalDeliveryStanding.None, null, null, null,
                HistorySpecimen.Time(8), null, null, OwnClosureScope.None, null, null, null, 3);
            HistoryHead head = CommitAll(NewStore(), binding, HistorySpecimen.ActivationDelta(binding, "m"), new HistoryDelta(null, null, 0, withSession, null, null), new HistoryDelta(null, null, 0, without, null, null));

            HistoryHeadRead read = NewStore().ReadHead(binding, Cut(), CancellationToken.None);
            HistoryFold fold = ReadAll(NewStore(), binding, read.Head);

            Assert.Equal(HistoryHeadStatus.Found, read.Status);
            Assert.Equal(HistoryFrameStatus.Valid, fold.Status);
            Assert.Equal(2, fold.Record.Events.Length);
            Assert.Equal("other", fold.Record.Events[0].Session.SessionId);
            Assert.Equal(2, fold.Record.Events[0].Session.Occurrence);
            Assert.Equal("main", fold.Record.Events[0].ClosureTarget.SessionId);
            Assert.Null(fold.Record.Events[1].Session);
            Assert.Equal(HistoryFormat.Version, BitConverter.ToInt32(File.ReadAllBytes(LogPath(binding)), 8));
            Assert.Equal(HistoryFormat.Version, BitConverter.ToInt32(File.ReadAllBytes(HeadPath(binding)), 8));
            Assert.True(HistoryFormat.SameHead(head, read.Head));
        }
    }

    internal static class OrderedNames
    {
        internal static string[] OrderBy(this string[] names)
        {
            string[] sorted = (string[])names.Clone();
            Array.Sort(sorted, StringComparer.Ordinal);
            return sorted;
        }
    }
}
