// ◆ Real-file unit cases for HistoryStore on an owned root: chunked commits published by the head, restart reads,
//   unpublished and damaged bytes, genesis states, absence pairs, the failed-rename re-read and native stalls.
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
            while (offset < head.EndOffset)
            {
                HistoryChunks page = store.ReadChunks(binding, head, offset, 1 << 20, Cut(), CancellationToken.None);
                if (page.Status != HistoryChunksStatus.Found) return new HistoryFold(HistoryFrameStatus.Corrupt, null, 0, null);
                HistoryFold fold = HistoryFormat.Fold(record, revision, digest, page.Content, binding);
                if (fold.Status != HistoryFrameStatus.Valid) return fold;
                record = fold.Record;
                revision = fold.Revision;
                digest = fold.TailDigest;
                offset = page.NextOffset;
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
            HistoryFormatUnitTest.AssertSameFields(HistoryFieldView.Of(HistorySpecimen.Full(binding, 7)), HistoryFieldView.Of(fold.Record));
            Assert.Equal(new[] { "head", "log" }, Array.ConvertAll(Directory.GetFiles(Folder(binding)), Path.GetFileName).OrderBy());
            Assert.Equal(head.EndOffset, new FileInfo(LogPath(binding)).Length);
            Assert.Equal(0, _tail.Held);
            Assert.Equal(7, _tail.Disposals);
        }

        [Fact]
        public void ReadChunks_ReturnsWholeRevisionsOnly_AndResumesAtNextOffset()
        {
            ExecutionBinding binding = Binding("exec-pages");
            HistoryStore store = NewStore();
            HistoryHead first = CommitAll(store, binding, HistorySpecimen.ActivationDelta(binding, "m"));
            HistoryHead head = Commit(store, binding, first, HistorySpecimen.FactDelta("f2", 2)).Head;
            head = Commit(store, binding, head, HistorySpecimen.FactDelta("f3", 3)).Head;
            HistoryChunks page = store.ReadChunks(binding, head, 0, first.EndOffset, Cut(), CancellationToken.None);
            Assert.Equal(HistoryChunksStatus.Found, page.Status);
            Assert.Equal(first.EndOffset, page.Content.Length);
            Assert.Equal(first.EndOffset, page.NextOffset);
            HistoryChunks rest = store.ReadChunks(binding, head, page.NextOffset, 1 << 20, Cut(), CancellationToken.None);
            Assert.Equal(head.EndOffset, rest.NextOffset);
            Assert.Equal(HistoryFrameStatus.Valid, HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, page.Content, binding).Status);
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
            ExecutionBinding upper = HistorySpecimen.Binding(_root.Path, "Exec-Upper");
            Assert.Equal(HistoryCommitStatus.NotSubmitted, store.Commit(HistorySpecimen.Grant(upper, 3), upper, null, good, Cut(), CancellationToken.None).Status);
            Assert.Equal(HistoryHeadStatus.Foreign, store.ReadHead(upper, Cut(), CancellationToken.None).Status);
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
            Assert.Equal(HistoryChunksStatus.Corrupt, store.ReadChunks(binding, head, 0, 1 << 20, Cut(), CancellationToken.None).Status);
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

        // [Constraint] a lapse placed before each successive native step stops the commit there: every outcome is
        //   NotPublished with the head unchanged, or Committed with exactly the proposed head; the log never goes below
        //   the published end; the tail is always given back; and progress never runs past the step after the lapse,
        //   so each chunk write, the flush, the temporary head and the rename has an observed case where it never
        //   started.
        [Fact]
        public void Commit_StopsBeforeTheNextNativeStep_WhereverTheCutLapses()
        {
            var observed = new System.Collections.Generic.List<string>();
            long previousLength = -1;
            bool committed = false;
            for (long k = 0; k < 40 && !committed; k++)
            {
                ExecutionBinding binding = Binding("exec-sweep-" + k);
                HistoryHead head = CommitAll(NewStore(), binding, HistorySpecimen.ActivationDelta(binding, "m"));
                byte[] chunks = HistoryFormat.EncodeRevision(binding, 2, HistorySpecimen.FactDelta(new string('x', 300 * 1024), 2), head.TailDigest);
                HistoryCommit commit = CommitWithClock(binding, head, chunks, k);
                HistoryHead now = NewStore().ReadHead(binding, Cut(), CancellationToken.None).Head;
                long length = new FileInfo(LogPath(binding)).Length;
                bool temporary = File.Exists(Path.Combine(Folder(binding), "head.tmp"));
                Assert.Equal(0, _tail.Held);
                Assert.True(length >= now.EndOffset);
                Assert.True(length >= previousLength, "progress went backwards at k=" + k);
                if (commit.Status == HistoryCommitStatus.Committed)
                {
                    Assert.Equal(2, now.Revision);
                    Assert.True(HistoryFormat.SameHead(commit.Head, now));
                    committed = true;
                }
                else
                {
                    Assert.Equal(HistoryCommitStatus.NotPublished, commit.Status);
                    Assert.True(HistoryFormat.SameHead(head, now));
                }
                string state = commit.Status + "|" + (length - head.EndOffset) + "|" + temporary;
                if (!observed.Contains(state)) observed.Add(state);
                previousLength = length;
            }
            Assert.True(committed, "no lapse point let the commit finish");
            // [Constraint] distinct stops: nothing written; after the first, second and third chunk; written but no
            //   temporary head; temporary head but not renamed; then committed.
            Assert.True(observed.Count >= 6, "observed only: " + string.Join(", ", observed));
            Assert.Contains("NotPublished|0|False", observed);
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
