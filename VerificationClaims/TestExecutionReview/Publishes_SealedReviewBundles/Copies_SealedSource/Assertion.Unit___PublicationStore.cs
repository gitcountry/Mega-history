// ◆ Cases for PublicationStore on real files under a scratch root: stage, verify and rename, failure records, reads
//   and file pages, with lapses, withdrawal, competing and vanished namespaces placed at its admission checks.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    public sealed class PublicationStoreUnitTest
    {
        private static readonly byte[] Foundation = Encoding.ASCII.GetBytes("foundation bytes");
        private static readonly byte[] Payload = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 };

        // [Constraint] Every runtime root builds the store while composing its records, so construction touches
        //   neither the publication root nor the write authority.
        [Fact]
        public void Construct_CreatesNoRootAndBeginsNoTail_WhenTheRootDoesNotExist()
        {
            string root = Path.Combine(Path.GetTempPath(), "ssc-ctor-" + Guid.NewGuid().ToString("N"));
            var tail = new ScriptedExecutionWriteTail();

            var store = new PublicationStore(root, tail, TimeProvider.System);

            Assert.NotNull(store);
            Assert.False(Directory.Exists(root));
            Assert.False(File.Exists(root));
            Assert.Empty(tail.Begun);
        }

        // [Constraint] The namespace holds exactly the staged files and the literal index; the tail is open during
        //   every admission check of the native work and disposed once after it. One check precedes each native
        //   submission: admission and the namespace and root queries (3), the root check and staging directory (2),
        //   per file its open, write and flush (9) and the items directory (1), each read-back open and its two reads
        //   (9), and the rename (1): 25 for these two files and the index.
        [Fact]
        public void StageVerifyRename_PublishesTheWholeNamespace_UnderOneTail_AndReadFindsItWithTheFoundation()
        {
            using (var root = new PublicationRoot())
            {
                var tail = new ScriptedExecutionWriteTail();
                var clock = new SteppingClock();
                int checksWithoutTail = 0;
                clock.OnRead = n => { if (n > 1 && tail.Open != 1) checksWithoutTail++; };
                var store = new PublicationStore(root.Path, tail, clock);

                PublishOutcome outcome = store.StageVerifyRename(Grant("Exec-1"), "exec-1", TwoFiles(), Cut(clock), CancellationToken.None);

                Assert.Equal(PublishOutcomeStatus.Published, outcome.Status);
                AssertTwoFiles(outcome.Files);
                Assert.Equal(new[] { "exec-1", "exec-1/.bundle-index", "exec-1/foundation.bin", "exec-1/items", "exec-1/items/a.bin" }, root.Entries());
                Assert.Equal(Foundation, File.ReadAllBytes(Path.Combine(root.Namespace("exec-1"), "foundation.bin")));
                Assert.Equal(Payload, File.ReadAllBytes(Path.Combine(root.Namespace("exec-1"), "items", "a.bin")));
                string index = "mega-bundle-index/1\n" + Sha(Foundation) + " 16 foundation.bin\n" + Sha(Payload) + " 10 items/a.bin\nend 2\n";
                Assert.Equal(Encoding.ASCII.GetBytes(index), File.ReadAllBytes(Path.Combine(root.Namespace("exec-1"), ".bundle-index")));
                Assert.Single(tail.Begun);
                Assert.Equal(1, tail.Disposed);
                Assert.Equal(0, tail.Open);
                Assert.Equal(0, checksWithoutTail);
                Assert.Equal(25, clock.Reads);

                PublishedRead read = store.Read("EXEC-1", Cut(clock), CancellationToken.None);
                Assert.Equal(PublishedReadStatus.Found, read.Status);
                AssertTwoFiles(read.Files);
                Assert.Equal(Foundation, read.Foundation);
                Assert.Null(read.FailureRecord);
            }
        }

        // [Constraint] A lapse at each admission check of a publication, from the first to the last before the rename,
        //   publishes nothing, leaves no staging behind and disposes an admitted tail exactly once.
        [Fact]
        public void StageVerifyRename_AnswersExpiredAndLeavesNothing_WhenTheCutLapsesAtAnyCheck()
        {
            int healthyReads;
            using (var root = new PublicationRoot())
            {
                var clock = new SteppingClock();
                new PublicationStore(root.Path, new ScriptedExecutionWriteTail(), clock).StageVerifyRename(Grant("exec-1"), "exec-1", TwoFiles(), Cut(clock), CancellationToken.None);
                healthyReads = clock.Reads;
            }
            for (int lapse = 1; lapse <= healthyReads; lapse++)
            {
                using (var root = new PublicationRoot())
                {
                    var tail = new ScriptedExecutionWriteTail();
                    var clock = new SteppingClock { LapseAtRead = lapse };
                    var store = new PublicationStore(root.Path, tail, clock);

                    PublishOutcome outcome = store.StageVerifyRename(Grant("exec-1"), "exec-1", TwoFiles(), Cut(clock), CancellationToken.None);

                    Assert.Equal(PublishOutcomeStatus.Expired, outcome.Status);
                    Assert.True(outcome.Files.IsEmpty);
                    Assert.Empty(root.Entries());
                    Assert.Equal(lapse == 1 ? 0 : 1, tail.Begun.Count);
                    Assert.Equal(tail.Begun.Count, tail.Disposed);
                    Assert.Equal(PublishedReadStatus.Absent, store.Read("exec-1", Cut(clock), CancellationToken.None).Status);
                }
            }
        }

        [Fact]
        public void StageVerifyRename_AnswersUnavailableAndLeavesNothing_WhenWithdrawnWhileStaging()
        {
            using (var root = new PublicationRoot())
            using (var withdraw = new CancellationTokenSource())
            {
                var tail = new ScriptedExecutionWriteTail();
                var clock = new SteppingClock();
                clock.OnRead = read => { if (Directory.GetDirectories(root.Path).Length > 0) withdraw.Cancel(); };
                var store = new PublicationStore(root.Path, tail, clock);

                PublishOutcome outcome = store.StageVerifyRename(Grant("exec-1"), "exec-1", TwoFiles(), Cut(clock), withdraw.Token);

                Assert.Equal(PublishOutcomeStatus.Unavailable, outcome.Status);
                Assert.True(withdraw.IsCancellationRequested);
                Assert.Empty(root.Entries());
                Assert.Equal(1, tail.Disposed);
            }
        }

        // [Constraint] An equal retry finds its bundle and writes nothing; a different bundle never replaces it.
        [Fact]
        public void StageVerifyRename_AnswersAlreadyPublishedForAnEqualRetry_AndVerifyFailedForOtherFiles()
        {
            using (var root = new PublicationRoot())
            {
                var clock = new SteppingClock();
                var store = new PublicationStore(root.Path, new ScriptedExecutionWriteTail(), clock);
                Assert.Equal(PublishOutcomeStatus.Published, store.StageVerifyRename(Grant("exec-1"), "exec-1", TwoFiles(), Cut(clock), CancellationToken.None).Status);
                string[] published = root.Entries();

                PublishOutcome retry = store.StageVerifyRename(Grant("exec-1"), "exec-1", TwoFiles(), Cut(clock), CancellationToken.None);
                byte[] changed = { 9, 9 };
                PublishOutcome other = store.StageVerifyRename(Grant("exec-1"), "exec-1", ImmutableArray.Create(Staged("foundation.bin", Foundation), Staged("items/a.bin", changed)), Cut(clock), CancellationToken.None);

                Assert.Equal(PublishOutcomeStatus.AlreadyPublished, retry.Status);
                AssertTwoFiles(retry.Files);
                Assert.Equal(PublishOutcomeStatus.VerifyFailed, other.Status);
                Assert.True(other.Files.IsEmpty);
                Assert.Equal(published, root.Entries());
                Assert.Equal(Payload, File.ReadAllBytes(Path.Combine(root.Namespace("exec-1"), "items", "a.bin")));
            }
        }

        // [Constraint] A namespace that appears between the absence check and the rename is settled, not replaced:
        //   an equal competitor is AlreadyPublished, a different one VerifyFailed, and the own staging is removed.
        [Fact]
        public void StageVerifyRename_SettlesANamespaceThatAppearedBeforeItsRename()
        {
            foreach (bool equal in new[] { true, false })
            {
                using (var root = new PublicationRoot())
                {
                    var clock = new SteppingClock();
                    var competitor = new PublicationStore(root.Path, new ScriptedExecutionWriteTail(), new SteppingClock());
                    ImmutableArray<StagedFile> competing = equal ? TwoFiles() : ImmutableArray.Create(Staged("foundation.bin", Foundation));
                    PublishOutcome competed = null;
                    clock.OnRead = read =>
                    {
                        if (competed == null && Directory.GetDirectories(root.Path, ".staging-*").Length > 0)
                            competed = competitor.StageVerifyRename(Grant("exec-1"), "exec-1", competing, new MonotonicCut(0, TimeSpan.FromMinutes(1)), CancellationToken.None);
                    };
                    var tail = new ScriptedExecutionWriteTail();
                    var store = new PublicationStore(root.Path, tail, clock);

                    PublishOutcome outcome = store.StageVerifyRename(Grant("exec-1"), "exec-1", TwoFiles(), Cut(clock), CancellationToken.None);

                    Assert.NotNull(competed);
                    Assert.Equal(PublishOutcomeStatus.Published, competed.Status);
                    Assert.Equal(equal ? PublishOutcomeStatus.AlreadyPublished : PublishOutcomeStatus.VerifyFailed, outcome.Status);
                    Assert.Empty(Directory.GetDirectories(root.Path, ".staging-*"));
                    Assert.Equal(equal ? 2 : 1, store.Read("exec-1", Cut(clock), CancellationToken.None).Files.Length);
                    Assert.Equal(1, tail.Disposed);
                }
            }
        }

        // [Constraint] A rename whose staging is gone afterwards cannot be told from a completed one: the answer is
        //   EndedUnestablished, never Published or Unavailable.
        [Fact]
        public void StageVerifyRename_AnswersEndedUnestablished_WhenItsStagingVanishesBeforeTheRename()
        {
            int healthyReads;
            using (var root = new PublicationRoot())
            {
                var clock = new SteppingClock();
                new PublicationStore(root.Path, new ScriptedExecutionWriteTail(), clock).StageVerifyRename(Grant("exec-1"), "exec-1", TwoFiles(), Cut(clock), CancellationToken.None);
                healthyReads = clock.Reads;
            }
            using (var root = new PublicationRoot())
            {
                var clock = new SteppingClock();
                clock.OnRead = read =>
                {
                    if (read != healthyReads) return;
                    foreach (string staging in Directory.GetDirectories(root.Path, ".staging-*")) Directory.Delete(staging, true);
                };
                var tail = new ScriptedExecutionWriteTail();
                var store = new PublicationStore(root.Path, tail, clock);

                PublishOutcome outcome = store.StageVerifyRename(Grant("exec-1"), "exec-1", TwoFiles(), Cut(clock), CancellationToken.None);

                Assert.Equal(healthyReads, clock.Reads);
                Assert.Equal(PublishOutcomeStatus.EndedUnestablished, outcome.Status);
                Assert.Equal(1, tail.Disposed);
            }
        }

        // [Constraint] Each refusal submits nothing; the exactly-permitted twin (a grant of the same execution in
        //   another letter case, the longest usable segment, a dotted name) publishes.
        [Fact]
        public void StageVerifyRename_RefusesUnusableRequestsBeforeAnyNativeCall_AndAdmitsExactlyPermittedOnes()
        {
            using (var root = new PublicationRoot())
            {
                var tail = new ScriptedExecutionWriteTail();
                var clock = new SteppingClock();
                var store = new PublicationStore(root.Path, tail, clock);
                StagedFile wrongDigest = new StagedFile("a.bin", ImmutableArray.Create(Payload), Payload.Length, Sha(Foundation));
                StagedFile wrongLength = new StagedFile("a.bin", ImmutableArray.Create(Payload), Payload.Length + 1, Sha(Payload));
                StagedFile upperDigest = new StagedFile("a.bin", ImmutableArray.Create(Payload), Payload.Length, Sha(Payload).ToUpperInvariant());
                string longest = new string('s', 100);
                var refused = new[]
                {
                    store.StageVerifyRename(Grant("exec-2"), "exec-1", TwoFiles(), Cut(clock), CancellationToken.None),
                    store.StageVerifyRename(null, "exec-1", TwoFiles(), Cut(clock), CancellationToken.None),
                    store.StageVerifyRename(Grant("nul"), "nul", TwoFiles(), Cut(clock), CancellationToken.None),
                    store.StageVerifyRename(Grant("exec-1"), "exec-1", ImmutableArray.Create(wrongDigest), Cut(clock), CancellationToken.None),
                    store.StageVerifyRename(Grant("exec-1"), "exec-1", ImmutableArray.Create(wrongLength), Cut(clock), CancellationToken.None),
                    store.StageVerifyRename(Grant("exec-1"), "exec-1", ImmutableArray.Create(upperDigest), Cut(clock), CancellationToken.None),
                    store.StageVerifyRename(Grant("exec-1"), "exec-1", ImmutableArray.Create(Staged(".bundle-index", Payload)), Cut(clock), CancellationToken.None),
                    store.StageVerifyRename(Grant("exec-1"), "exec-1", ImmutableArray.Create(Staged("a/../b", Payload)), Cut(clock), CancellationToken.None),
                    store.StageVerifyRename(Grant("exec-1"), "exec-1", ImmutableArray.Create(Staged("a//b", Payload)), Cut(clock), CancellationToken.None),
                    store.StageVerifyRename(Grant("exec-1"), "exec-1", ImmutableArray.Create(Staged("a\\b", Payload)), Cut(clock), CancellationToken.None),
                    store.StageVerifyRename(Grant("exec-1"), "exec-1", ImmutableArray.Create(Staged(longest + "s", Payload)), Cut(clock), CancellationToken.None),
                    store.StageVerifyRename(Grant("exec-1"), "exec-1", ImmutableArray.Create(Staged("A.bin", Payload), Staged("a.BIN", Payload)), Cut(clock), CancellationToken.None),
                    store.StageVerifyRename(Grant("exec-1"), "exec-1", ImmutableArray<StagedFile>.Empty, Cut(clock), CancellationToken.None),
                    store.StageVerifyRename(Grant("exec-1"), "exec-1", default(ImmutableArray<StagedFile>), Cut(clock), CancellationToken.None),
                };

                foreach (PublishOutcome outcome in refused) Assert.Equal(PublishOutcomeStatus.VerifyFailed, outcome.Status);
                Assert.Empty(tail.Begun);
                Assert.Equal(0, clock.Reads);
                Assert.Empty(root.Entries());

                PublishOutcome admitted = store.StageVerifyRename(Grant("EXEC-1"), "exec-1", ImmutableArray.Create(Staged(longest + "/x.y-z_0", Payload)), Cut(clock), CancellationToken.None);
                Assert.Equal(PublishOutcomeStatus.Published, admitted.Status);
                Assert.Equal(longest + "/x.y-z_0", admitted.Files[0].RelativePath);
            }
        }

        [Fact]
        public void StageVerifyRename_AnswersTheAuthoritysRefusal_AndSubmitsNothing()
        {
            foreach (BeginTailStatus refusal in new[] { BeginTailStatus.Stale, BeginTailStatus.Closed })
            {
                using (var root = new PublicationRoot())
                {
                    var tail = new ScriptedExecutionWriteTail { Answer = refusal };
                    var clock = new SteppingClock();
                    var store = new PublicationStore(root.Path, tail, clock);

                    PublishOutcome outcome = store.StageVerifyRename(Grant("exec-1"), "exec-1", TwoFiles(), Cut(clock), CancellationToken.None);
                    PublishOutcome failure = store.RecordFailure(Grant("exec-1"), "exec-1", Payload, Cut(clock), CancellationToken.None);

                    PublishOutcomeStatus expected = refusal == BeginTailStatus.Stale ? PublishOutcomeStatus.Stale : PublishOutcomeStatus.Closed;
                    Assert.Equal(expected, outcome.Status);
                    Assert.Equal(expected, failure.Status);
                    Assert.Equal(2, tail.Begun.Count);
                    Assert.Equal(2, clock.Reads);
                    Assert.Empty(root.Entries());
                }
            }
        }

        // [Constraint] A missing root is never created and never read as an absent namespace.
        [Fact]
        public void Operations_AnswerUnavailable_AndCreateNothing_WhenTheRootIsMissing()
        {
            string missing = Path.Combine(Path.GetTempPath(), "ssc-missing-" + Guid.NewGuid().ToString("N"));
            var tail = new ScriptedExecutionWriteTail();
            var clock = new SteppingClock();
            var store = new PublicationStore(missing, tail, clock);

            Assert.Equal(PublishOutcomeStatus.Unavailable, store.StageVerifyRename(Grant("exec-1"), "exec-1", TwoFiles(), Cut(clock), CancellationToken.None).Status);
            Assert.Equal(PublishOutcomeStatus.Unavailable, store.RecordFailure(Grant("exec-1"), "exec-1", Payload, Cut(clock), CancellationToken.None).Status);
            Assert.Equal(PublishedReadStatus.Unavailable, store.Read("exec-1", Cut(clock), CancellationToken.None).Status);
            Assert.Null(store.ReadFile("exec-1", "items/a.bin", 0, 10, Cut(clock), CancellationToken.None));
            Assert.False(Directory.Exists(missing));
            Assert.Equal(tail.Begun.Count, tail.Disposed);
            Assert.Equal(PublishedReadStatus.Unavailable, new PublicationStore("relative\\root", tail, clock).Read("exec-1", Cut(clock), CancellationToken.None).Status);
        }

        // [Constraint] Read re-verifies the index and the foundation's content and every other file's presence and
        //   length: a changed foundation, a removed, shortened or unindexed file makes it Incomplete, never Found and
        //   never Absent. A same-length change of another file is left to that file's reader (IPublicationStore.Read).
        [Fact]
        public void Read_AnswersIncomplete_WhenAPublishedFileChangesOrDisappears()
        {
            var damages = new Action<string>[]
            {
                space => File.WriteAllBytes(Path.Combine(space, "foundation.bin"), Encoding.ASCII.GetBytes("foundation bytez")),
                space => File.WriteAllBytes(Path.Combine(space, "items", "a.bin"), new byte[] { 0, 1, 2 }),
                space => File.Delete(Path.Combine(space, "items", "a.bin")),
                space => File.Delete(Path.Combine(space, ".bundle-index")),
                space => File.WriteAllText(Path.Combine(space, ".bundle-index"), "mega-bundle-index/2\nend 0\n"),
            };
            foreach (Action<string> damage in damages)
            {
                using (var root = new PublicationRoot())
                {
                    var clock = new SteppingClock();
                    var store = new PublicationStore(root.Path, new ScriptedExecutionWriteTail(), clock);
                    store.StageVerifyRename(Grant("exec-1"), "exec-1", TwoFiles(), Cut(clock), CancellationToken.None);
                    damage(root.Namespace("exec-1"));

                    PublishedRead read = store.Read("exec-1", Cut(clock), CancellationToken.None);

                    Assert.Equal(PublishedReadStatus.Incomplete, read.Status);
                    Assert.True(read.Files.IsEmpty);
                    Assert.Null(read.Foundation);
                }
            }
            using (var root = new PublicationRoot())
            {
                var clock = new SteppingClock();
                var store = new PublicationStore(root.Path, new ScriptedExecutionWriteTail(), clock);
                store.StageVerifyRename(Grant("exec-1"), "exec-1", TwoFiles(), Cut(clock), CancellationToken.None);
                File.WriteAllBytes(Path.Combine(root.Namespace("exec-1"), "items", "a.bin"), new byte[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 8 });

                Assert.Equal(PublishedReadStatus.Found, store.Read("exec-1", Cut(clock), CancellationToken.None).Status);
                Assert.Equal(new byte[] { 8, 8 }, store.ReadFile("exec-1", "items/a.bin", 8, 2, Cut(clock), CancellationToken.None));
            }
        }

        [Fact]
        public void Read_AnswersAbsentOnlyBeneathAPresentRoot_AndExpiredWhenItsCutLapsesWhileVerifying()
        {
            using (var root = new PublicationRoot())
            {
                var clock = new SteppingClock();
                var store = new PublicationStore(root.Path, new ScriptedExecutionWriteTail(), clock);
                Assert.Equal(PublishedReadStatus.Absent, store.Read("exec-1", Cut(clock), CancellationToken.None).Status);
                Assert.Equal(PublishedReadStatus.Unavailable, store.Read("..", Cut(clock), CancellationToken.None).Status);
                store.StageVerifyRename(Grant("exec-1"), "exec-1", TwoFiles(), Cut(clock), CancellationToken.None);
                int before = clock.Reads;
                store.Read("exec-1", Cut(clock), CancellationToken.None);
                int readChecks = clock.Reads - before;

                clock.LapseAtRead = clock.Reads + readChecks;
                PublishedRead lapsed = store.Read("exec-1", Cut(clock), CancellationToken.None);

                Assert.True(readChecks > 4);
                Assert.Equal(PublishedReadStatus.Expired, lapsed.Status);
                Assert.Null(lapsed.Foundation);
            }
        }

        // [Constraint] The failure record is written once and read back exactly; an equal retry is FailureRecorded,
        //   a different one VerifyFailed and the first kept; no failure is ever written over a bundle, and no bundle
        //   over a failure.
        [Fact]
        public void RecordFailure_RecordsOnce_ReadsBackExactly_AndNeverMixesWithABundle()
        {
            using (var root = new PublicationRoot())
            {
                var tail = new ScriptedExecutionWriteTail();
                var clock = new SteppingClock();
                var store = new PublicationStore(root.Path, tail, clock);
                byte[] record = { 7, 7, 7 };

                PublishOutcome recorded = store.RecordFailure(Grant("exec-1"), "exec-1", record, Cut(clock), CancellationToken.None);
                PublishOutcome again = store.RecordFailure(Grant("exec-1"), "exec-1", new byte[] { 7, 7, 7 }, Cut(clock), CancellationToken.None);
                PublishOutcome different = store.RecordFailure(Grant("exec-1"), "exec-1", new byte[] { 8 }, Cut(clock), CancellationToken.None);
                PublishOutcome bundle = store.StageVerifyRename(Grant("exec-1"), "exec-1", TwoFiles(), Cut(clock), CancellationToken.None);
                PublishedRead read = store.Read("exec-1", Cut(clock), CancellationToken.None);

                Assert.Equal(PublishOutcomeStatus.FailureRecorded, recorded.Status);
                Assert.Equal(PublishOutcomeStatus.FailureRecorded, again.Status);
                Assert.Equal(PublishOutcomeStatus.VerifyFailed, different.Status);
                Assert.Equal(PublishOutcomeStatus.FailureRecorded, bundle.Status);
                Assert.Equal(PublishedReadStatus.Failed, read.Status);
                Assert.Equal(record, read.FailureRecord);
                Assert.Null(read.Foundation);
                Assert.Equal(new[] { "exec-1", "exec-1/.failure-record" }, root.Entries());
                Assert.Null(store.ReadFile("exec-1", ".failure-record", 0, 10, Cut(clock), CancellationToken.None));
                Assert.Equal(4, tail.Disposed);
                Assert.Equal(0, tail.Open);
            }
            using (var root = new PublicationRoot())
            {
                var clock = new SteppingClock();
                var store = new PublicationStore(root.Path, new ScriptedExecutionWriteTail(), clock);
                store.StageVerifyRename(Grant("exec-1"), "exec-1", TwoFiles(), Cut(clock), CancellationToken.None);

                PublishOutcome over = store.RecordFailure(Grant("exec-1"), "exec-1", new byte[] { 7 }, Cut(clock), CancellationToken.None);

                Assert.Equal(PublishOutcomeStatus.AlreadyPublished, over.Status);
                AssertTwoFiles(over.Files);
                Assert.Equal(PublishedReadStatus.Found, store.Read("exec-1", Cut(clock), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void RecordFailure_AnswersExpiredAndLeavesNothing_WhenTheCutLapsesWhileStaging()
        {
            using (var root = new PublicationRoot())
            {
                var tail = new ScriptedExecutionWriteTail();
                var clock = new SteppingClock();
                clock.OnRead = read => { if (Directory.GetDirectories(root.Path, ".staging-*").Length > 0 && clock.LapseAtRead == 0) clock.LapseAtRead = read; };
                var store = new PublicationStore(root.Path, tail, clock);

                PublishOutcome outcome = store.RecordFailure(Grant("exec-1"), "exec-1", new byte[] { 1 }, Cut(clock), CancellationToken.None);

                Assert.Equal(PublishOutcomeStatus.Expired, outcome.Status);
                Assert.Empty(root.Entries());
                Assert.Equal(1, tail.Disposed);
            }
        }

        // [Constraint] An equal index is not enough for AlreadyPublished: with a file removed, shortened or changed at
        //   the same length the namespace holds other files, so a retry and a failure write are both VerifyFailed and
        //   nothing is written; the whole twin is AlreadyPublished for both.
        [Fact]
        public void Settle_AnswersAlreadyPublishedOnlyForAWholeBundle()
        {
            var damages = new Action<string>[]
            {
                space => File.Delete(Path.Combine(space, "items", "a.bin")),
                space => File.WriteAllBytes(Path.Combine(space, "items", "a.bin"), new byte[] { 0, 1, 2 }),
                space => File.WriteAllBytes(Path.Combine(space, "items", "a.bin"), new byte[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 8 }),
                space => File.WriteAllBytes(Path.Combine(space, "foundation.bin"), Encoding.ASCII.GetBytes("foundation bytez")),
            };
            foreach (Action<string> damage in damages)
            {
                using (var root = new PublicationRoot())
                {
                    var clock = new SteppingClock();
                    var store = new PublicationStore(root.Path, new ScriptedExecutionWriteTail(), clock);
                    store.StageVerifyRename(Grant("exec-1"), "exec-1", TwoFiles(), Cut(clock), CancellationToken.None);
                    damage(root.Namespace("exec-1"));
                    string[] damaged = root.Entries();

                    PublishOutcome retry = store.StageVerifyRename(Grant("exec-1"), "exec-1", TwoFiles(), Cut(clock), CancellationToken.None);
                    PublishOutcome failure = store.RecordFailure(Grant("exec-1"), "exec-1", new byte[] { 7 }, Cut(clock), CancellationToken.None);

                    Assert.Equal(PublishOutcomeStatus.VerifyFailed, retry.Status);
                    Assert.True(retry.Files.IsEmpty);
                    Assert.Equal(PublishOutcomeStatus.VerifyFailed, failure.Status);
                    Assert.Equal(damaged, root.Entries());
                }
            }
            using (var root = new PublicationRoot())
            {
                var clock = new SteppingClock();
                var store = new PublicationStore(root.Path, new ScriptedExecutionWriteTail(), clock);
                store.StageVerifyRename(Grant("exec-1"), "exec-1", TwoFiles(), Cut(clock), CancellationToken.None);

                AssertTwoFiles(store.StageVerifyRename(Grant("exec-1"), "exec-1", TwoFiles(), Cut(clock), CancellationToken.None).Files);
                Assert.Equal(PublishOutcomeStatus.AlreadyPublished, store.RecordFailure(Grant("exec-1"), "exec-1", new byte[] { 7 }, Cut(clock), CancellationToken.None).Status);
            }
        }

        // [Constraint] The settlement's verification is admitted like every native step: a lapse at each of the
        //   retry's checks answers Expired, writes nothing and disposes the tail.
        [Fact]
        public void Settle_AnswersExpired_WhenTheCutLapsesAtAnyCheckOfItsVerification()
        {
            int retryReads;
            using (var root = new PublicationRoot())
            {
                var clock = new SteppingClock();
                var store = new PublicationStore(root.Path, new ScriptedExecutionWriteTail(), clock);
                store.StageVerifyRename(Grant("exec-1"), "exec-1", TwoFiles(), Cut(clock), CancellationToken.None);
                int before = clock.Reads;
                Assert.Equal(PublishOutcomeStatus.AlreadyPublished, store.StageVerifyRename(Grant("exec-1"), "exec-1", TwoFiles(), Cut(clock), CancellationToken.None).Status);
                retryReads = clock.Reads - before;
            }
            Assert.True(retryReads > 8);
            for (int lapse = 1; lapse <= retryReads; lapse++)
            {
                using (var root = new PublicationRoot())
                {
                    var clock = new SteppingClock();
                    var tail = new ScriptedExecutionWriteTail();
                    var store = new PublicationStore(root.Path, tail, clock);
                    store.StageVerifyRename(Grant("exec-1"), "exec-1", TwoFiles(), Cut(clock), CancellationToken.None);
                    string[] published = root.Entries();
                    clock.LapseAtRead = clock.Reads + lapse;

                    PublishOutcome retry = store.StageVerifyRename(Grant("exec-1"), "exec-1", TwoFiles(), Cut(clock), CancellationToken.None);

                    Assert.Equal(PublishOutcomeStatus.Expired, retry.Status);
                    Assert.Equal(published, root.Entries());
                    Assert.Equal(tail.Begun.Count, tail.Disposed);
                }
            }
        }

        // [Constraint] A file of several write chunks is staged from its immutable bytes chunk by chunk, read back
        //   whole and published exactly.
        [Fact]
        public void StageVerifyRename_WritesAFileOfSeveralChunksExactly()
        {
            var large = new byte[2 * 81920 + 7];
            for (int i = 0; i < large.Length; i++) large[i] = (byte)(i * 31 + i / 256);
            using (var root = new PublicationRoot())
            {
                var clock = new SteppingClock();
                var store = new PublicationStore(root.Path, new ScriptedExecutionWriteTail(), clock);

                PublishOutcome outcome = store.StageVerifyRename(Grant("exec-1"), "exec-1", ImmutableArray.Create(Staged("foundation.bin", Foundation), Staged("items/large.bin", large)), Cut(clock), CancellationToken.None);

                Assert.Equal(PublishOutcomeStatus.Published, outcome.Status);
                Assert.Equal(Sha(large), outcome.Files[1].Sha256);
                Assert.Equal(large, File.ReadAllBytes(Path.Combine(root.Namespace("exec-1"), "items", "large.bin")));
            }
        }

        // [Constraint] The directory limit binds on its own for a short nested file: with a 245-character staging
        //   directory (root 120, key 82, so the index file is exactly 259), "a/c" makes a 247-character directory and
        //   publishes, while "ab/c" makes a 248-character one and is VerifyFailed before any native call although its
        //   file (250) is within the file limit. The figures are literal, so a different store constant meets the
        //   platform's own answer here.
        [Fact]
        public void Writes_WhoseDirectoryExceedsTheLimit_AreRefusedEvenWhenTheFileFits()
        {
            const int RootLength = 120;
            const int KeyLength = 247 - 2 - 43 - RootLength;
            string key = "k" + new string('x', KeyLength - 1);
            foreach (string nested in new[] { "a/c", "ab/c" })
            {
                using (var outer = new PublicationRoot())
                {
                    string root = Deep(outer.Path, RootLength);
                    var clock = new SteppingClock();
                    var tail = new ScriptedExecutionWriteTail();
                    var store = new PublicationStore(root, tail, clock);

                    PublishOutcome outcome = store.StageVerifyRename(Grant(key), key, ImmutableArray.Create(Staged(nested, Payload)), Cut(clock), CancellationToken.None);

                    if (nested == "a/c")
                    {
                        Assert.Equal(PublishOutcomeStatus.Published, outcome.Status);
                        Assert.Equal(PublishedReadStatus.Found, store.Read(key, Cut(clock), CancellationToken.None).Status);
                        continue;
                    }
                    Assert.Equal(PublishOutcomeStatus.VerifyFailed, outcome.Status);
                    Assert.Equal(0, clock.Reads);
                    Assert.Empty(tail.Begun);
                    Assert.Empty(Directory.GetFileSystemEntries(root));
                }
            }
        }

        // [Constraint] The store's private layout honours the box's advertised budget: 259 - 44 - 96 - 73 is exactly
        //   PublicationRootBudget.MaxLength, and the longest relative path a bundle stages is ReviewBundleFormat's.
        [Fact]
        public void PrivateLayout_HonoursTheAdvertisedPublicationRootBudget()
        {
            Assert.Equal(46, PublicationRootBudget.MaxLength);
            Assert.Equal(PublicationRootBudget.MaxLength, PublicationStore.MaxFilePath - PublicationStore.StagingOverhead - PublicationStore.MaxKeyLength - ReviewBundleFormat.LongestPath);
            Assert.Equal(ReviewBundleFormat.LongestPath, ReviewBundleFormat.PayloadPath(new Mega.TestExecutionEvidence.Maintains_EvidenceInventory.EvidenceReference("e", "i", 1, "g", 1, "aa")).Length);
        }

        // [Constraint] The writer limit on the real store, with the maximum legal key (96 characters) and the longest
        //   payload-relative path (73): at a root of exactly PublicationRootBudget.MaxLength the bundle publishes, its
        //   longest staged file exactly 259 characters long; one character over, the write is VerifyFailed with no
        //   admission check, no tail and nothing written. A failure record (".failure-record") with the maximum key
        //   reaches the same file limit at a root of 104 characters: it is recorded there and refused at 105.
        [Fact]
        public void Writes_BeyondTheDeclaredPathBudget_AreRefusedBeforeAnyNativeCall_AndTheExactLimitPublishes()
        {
            string maxKey = "k" + new string('x', PublicationStore.MaxKeyLength - 1);
            ImmutableArray<StagedFile> files = ImmutableArray.Create(Staged("foundation", Foundation), Staged("payloads/" + new string('a', 64), Payload));
            foreach (int extra in new[] { 0, 1 })
            {
                using (var root = new ExactRoot(PublicationRootBudget.MaxLength + extra))
                {
                    var clock = new SteppingClock();
                    var tail = new ScriptedExecutionWriteTail();
                    var store = new PublicationStore(root.Path, tail, clock);

                    PublishOutcome bundle = store.StageVerifyRename(Grant(maxKey), maxKey, files, Cut(clock), CancellationToken.None);

                    if (extra == 0)
                    {
                        Assert.Equal(PublishOutcomeStatus.Published, bundle.Status);
                        Assert.Equal(PublishedReadStatus.Found, store.Read(maxKey, Cut(clock), CancellationToken.None).Status);
                        continue;
                    }
                    Assert.Equal(PublishOutcomeStatus.VerifyFailed, bundle.Status);
                    Assert.Equal(0, clock.Reads);
                    Assert.Empty(tail.Begun);
                    Assert.Empty(Directory.GetFileSystemEntries(root.Path));
                }
            }
            int recordRoot = PublicationStore.MaxFilePath - PublicationStore.StagingOverhead - PublicationStore.MaxKeyLength - ".failure-record".Length;
            Assert.Equal(104, recordRoot);
            foreach (int extra in new[] { 0, 1 })
            {
                using (var outer = new PublicationRoot())
                {
                    string deep = Deep(outer.Path, recordRoot + extra);
                    var clock = new SteppingClock();
                    var tail = new ScriptedExecutionWriteTail();
                    var store = new PublicationStore(deep, tail, clock);

                    PublishOutcome record = store.RecordFailure(Grant(maxKey), maxKey, new byte[] { 7 }, Cut(clock), CancellationToken.None);

                    Assert.Equal(extra == 0 ? PublishOutcomeStatus.FailureRecorded : PublishOutcomeStatus.VerifyFailed, record.Status);
                    Assert.Equal(extra == 0 ? PublishedReadStatus.Failed : PublishedReadStatus.Absent, store.Read(maxKey, Cut(clock), CancellationToken.None).Status);
                    if (extra == 1) Assert.Empty(tail.Begun);
                }
            }
        }

        // [Constraint] The budget binds writers only: a bundle published at a root of exactly the budget stays whole
        //   and readable after its root is renamed one character longer (the namespace's own paths stay well inside
        //   the limit), while a new write at that longer root is refused before any native call.
        [Fact]
        public void ARootAboveTheWriterBudget_ReadsAnExistingBundle_AndRefusesOnlyNewWrites()
        {
            string maxKey = "k" + new string('x', PublicationStore.MaxKeyLength - 1);
            string otherKey = "m" + new string('x', PublicationStore.MaxKeyLength - 1);
            using (var root = new ExactRoot(PublicationRootBudget.MaxLength))
            using (var longer = new ExactRoot(PublicationRootBudget.MaxLength + 1))
            {
                var clock = new SteppingClock();
                var store = new PublicationStore(root.Path, new ScriptedExecutionWriteTail(), clock);
                Assert.Equal(PublishOutcomeStatus.Published, store.StageVerifyRename(Grant(maxKey), maxKey, ImmutableArray.Create(Staged("foundation", Foundation), Staged("payloads/" + new string('a', 64), Payload)), Cut(clock), CancellationToken.None).Status);
                Directory.Delete(longer.Path);
                Directory.Move(root.Path, longer.Path);
                var tail = new ScriptedExecutionWriteTail();
                var reader = new PublicationStore(longer.Path, tail, clock);

                PublishedRead read = reader.Read(maxKey, Cut(clock), CancellationToken.None);
                byte[] page = reader.ReadFile(maxKey, "payloads/" + new string('a', 64), 0, 100, Cut(clock), CancellationToken.None);
                int before = clock.Reads;
                PublishOutcome write = reader.StageVerifyRename(Grant(otherKey), otherKey, ImmutableArray.Create(Staged("foundation", Foundation), Staged("payloads/" + new string('a', 64), Payload)), Cut(clock), CancellationToken.None);

                Assert.Equal(PublishedReadStatus.Found, read.Status);
                Assert.Equal(Foundation, read.Foundation);
                Assert.Equal(Payload, page);
                Assert.Equal(PublishOutcomeStatus.VerifyFailed, write.Status);
                Assert.Equal(before, clock.Reads);
                Assert.Empty(tail.Begun);
            }
        }

        // [Constraint] an existing directory beneath the case's own root whose full path is exactly the given length.
        private static string Deep(string root, int length)
        {
            Assert.True(root.Length + 2 <= length, "the case's temporary root is too long for a " + length + "-character publication root");
            string deep = Path.Combine(root, new string('d', length - root.Length - 1));
            Directory.CreateDirectory(deep);
            Assert.Equal(length, deep.Length);
            return deep;
        }

        // [Constraint] One case's own root directory whose full path is exactly the given length, made directly under
        //   the run's temporary path (a short budget root cannot sit beneath a further case folder) with a fresh name,
        //   and removed when the case ends.
        private sealed class ExactRoot : IDisposable
        {
            internal ExactRoot(int length)
            {
                string temp = System.IO.Path.GetTempPath().TrimEnd(System.IO.Path.DirectorySeparatorChar);
                int name = length - temp.Length - 1;
                Assert.True(name >= 8, "the run's temporary path is too long for a " + length + "-character publication root");
                Path = temp + System.IO.Path.DirectorySeparatorChar + "r" + (Guid.NewGuid().ToString("N") + new string('r', 64)).Substring(0, name - 1);
                Directory.CreateDirectory(Path);
                Assert.Equal(length, Path.Length);
            }

            internal string Path { get; }

            public void Dispose()
            {
                if (Directory.Exists(Path)) Directory.Delete(Path, true);
            }
        }

        [Fact]
        public void ReadFile_ReadsBoundedPagesOfAPublishedFile_AndNothingElse()
        {
            using (var root = new PublicationRoot())
            {
                var clock = new SteppingClock();
                var store = new PublicationStore(root.Path, new ScriptedExecutionWriteTail(), clock);
                Assert.Null(store.ReadFile("exec-1", "items/a.bin", 0, 4, Cut(clock), CancellationToken.None));
                store.StageVerifyRename(Grant("exec-1"), "exec-1", TwoFiles(), Cut(clock), CancellationToken.None);

                Assert.Equal(new byte[] { 0, 1, 2, 3 }, store.ReadFile("exec-1", "items/a.bin", 0, 4, Cut(clock), CancellationToken.None));
                Assert.Equal(new byte[] { 8, 9 }, store.ReadFile("Exec-1", "items/a.bin", 8, 4, Cut(clock), CancellationToken.None));
                Assert.Empty(store.ReadFile("exec-1", "items/a.bin", 10, 4, Cut(clock), CancellationToken.None));
                Assert.Empty(store.ReadFile("exec-1", "items/a.bin", 99, 4, Cut(clock), CancellationToken.None));
                Assert.Empty(store.ReadFile("exec-1", "items/a.bin", 3, 0, Cut(clock), CancellationToken.None));
                Assert.Null(store.ReadFile("exec-1", "items/a.bin", -1, 4, Cut(clock), CancellationToken.None));
                Assert.Null(store.ReadFile("exec-1", "items/a.bin", 0, -1, Cut(clock), CancellationToken.None));
                Assert.Null(store.ReadFile("exec-1", "items/../foundation.bin", 0, 4, Cut(clock), CancellationToken.None));
                Assert.Null(store.ReadFile("exec-1", ".bundle-index", 0, 4, Cut(clock), CancellationToken.None));
                Assert.Null(store.ReadFile("exec-1", "items/b.bin", 0, 4, Cut(clock), CancellationToken.None));
                clock.LapseAtRead = clock.Reads + 1;
                Assert.Null(store.ReadFile("exec-1", "items/a.bin", 0, 4, Cut(clock), CancellationToken.None));
            }
        }

        private static ImmutableArray<StagedFile> TwoFiles()
        {
            return ImmutableArray.Create(Staged("foundation.bin", Foundation), Staged("items/a.bin", Payload));
        }

        private static void AssertTwoFiles(ImmutableArray<PublishedFile> files)
        {
            Assert.Equal(2, files.Length);
            Assert.Equal("foundation.bin", files[0].RelativePath);
            Assert.Equal(16, files[0].Length);
            Assert.Equal(Sha(Foundation), files[0].Sha256);
            Assert.Equal("items/a.bin", files[1].RelativePath);
            Assert.Equal(10, files[1].Length);
            Assert.Equal(Sha(Payload), files[1].Sha256);
        }

        private static StagedFile Staged(string path, byte[] bytes)
        {
            return new StagedFile(path, ImmutableArray.Create(bytes), bytes.Length, Sha(bytes));
        }

        private static WriterGrant Grant(string executionId)
        {
            return new WriterGrant(new ExecutionBinding(new StorageRoot("data"), executionId, "activation-1"), "holder", 3, "fence", GrantPurpose.Live);
        }

        private static MonotonicCut Cut(SteppingClock clock)
        {
            return new MonotonicCut(clock.Now, TimeSpan.FromMinutes(1));
        }

        private static string Sha(byte[] bytes)
        {
            using (var sha = new SHA256Managed())
            {
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
            }
        }
    }
}
