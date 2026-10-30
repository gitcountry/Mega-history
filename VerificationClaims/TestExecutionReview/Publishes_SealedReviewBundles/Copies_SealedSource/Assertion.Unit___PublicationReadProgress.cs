// ◆ Legacy whole-value progress when an earlier value leaves an insufficient residual quantum.
using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    public sealed class PublicationReadProgressUnitTest
    {
        // [Constraint] each original reference fits 4096 bytes, but two do not. A partial second reference must
        //   neither discard the first reference's qualification nor mutate the retained grammar/digest state.
        [Fact]
        public void LegacyFailure_RetainsWholeAtomProgress_AndQualifiesEveryOriginalItemBeforeReturningFacts()
        {
            using (var root = new PublicationRoot())
            {
                string space = root.Namespace("exec-1"); Directory.CreateDirectory(space);
                string record = Path.Combine(space, ".failure-record"); WriteLegacyFailure(record);
                var clock = new SteppingClock();
                var store = Store(root.Path, clock);
                var binding = new ExecutionBinding(new StorageRoot("reading-root"), "EXEC-1", "reading-activation");
                MonotonicCut cut = new MonotonicCut(clock.Now, TimeSpan.FromMinutes(1));
                PublicationReadCursor cursor = null;
                PublicationAnswer answer = null;
                long priorPass = -1, priorOffset = -1; int scans = 0;
                try
                {
                    for (int call = 0; call < 16; call++)
                    {
                        answer = store.ReadPublication(new ReadPublicationRequest(binding,
                            new PublicationReadWorkBudget(4096), cursor, cut), CancellationToken.None);
                        cursor = answer?.Progress?.Continuation ?? cursor;
                        if (answer.Status != PublicationReadStatus.Scanning) break;
                        Assert.Null(answer.Publication); Assert.Null(answer.Failure);
                        Assert.NotNull(answer.Progress); Assert.NotNull(answer.Progress.Continuation);
                        Assert.True(answer.Progress.CompletedPasses > priorPass
                            || answer.Progress.CompletedPasses == priorPass && answer.Progress.NextInputOffset > priorOffset);
                        priorPass = answer.Progress.CompletedPasses; priorOffset = answer.Progress.NextInputOffset;
                        scans++;
                    }
                }
                finally { store.ReleasePublicationRead(cursor); }
                Assert.True(scans >= 2);
                Assert.NotNull(answer); Assert.Equal(PublicationReadStatus.Failed, answer.Status);
                Assert.Equal(3, answer.Failure.ItemCount);
                Assert.Equal(Hash(record), answer.Failure.Record.Sha256);
                Assert.Equal(new FileInfo(record).Length, answer.Failure.Record.Length);

                PublicationPageAnswer page = null; cursor = null;
                try
                {
                    for (int call = 0; call < 16; call++)
                    {
                        page = store.ReadPublicationPage(new ReadPublicationPageRequest(binding, answer.Failure, 0,
                            new PublicationReadPageBudget(8, 32768), new PublicationReadWorkBudget(4096), cursor, cut),
                            CancellationToken.None);
                        cursor = page?.Progress?.Continuation ?? page?.Page?.Continuation ?? cursor;
                        if (page.Status != PublicationPageStatus.Scanning) break;
                        Assert.Null(page.Page);
                    }
                }
                finally { store.ReleasePublicationRead(cursor); }
                Assert.NotNull(page); Assert.Equal(PublicationPageStatus.Page, page.Status);
                Assert.Equal(PublicationPageEnd.Complete, page.Page.End);
                Assert.Equal(3, page.Page.FailureItems.Length);
                for (int item = 0; item < 3; item++)
                    Assert.Equal(new string((char)('a' + item), 1100), page.Page.FailureItems[item].ItemId);
            }
        }

        [Fact]
        public void LegacyFailure_TooSmallFreshQuantumIsUnavailable_ThenAnAdequateFreshReadStillCompletes()
        {
            using (var root = new PublicationRoot())
            {
                string space = root.Namespace("exec-1"); Directory.CreateDirectory(space);
                WriteLegacyFailure(Path.Combine(space, ".failure-record"));
                var clock = new SteppingClock(); var store = Store(root.Path, clock);
                var binding = new ExecutionBinding(new StorageRoot("reading-root"), "exec-1", "a");
                MonotonicCut cut = new MonotonicCut(clock.Now, TimeSpan.FromMinutes(1));
                PublicationAnswer first = store.ReadPublication(new ReadPublicationRequest(binding,
                    new PublicationReadWorkBudget(1), null, cut), CancellationToken.None);
                Assert.Equal(PublicationReadStatus.Unavailable, first.Status);
                Assert.Equal(PublicationReadIssue.WorkBudget, first.Issue);
                Assert.Null(first.Publication); Assert.Null(first.Failure);
                PublicationAnswer healthy = store.ReadPublication(new ReadPublicationRequest(binding,
                    new PublicationReadWorkBudget(32768), null, cut), CancellationToken.None);
                Assert.Equal(PublicationReadStatus.Failed, healthy.Status);
                Assert.Equal(3, healthy.Failure.ItemCount);
            }
        }

        private static PublicationStore Store(string root, SteppingClock clock)
        {
            return new PublicationStore(root, new ScriptedExecutionWriteTail(), clock, null,
                new PublicationReadAdmissionLimits(1, 16 * 1024 * 1024, 16 * 1024 * 1024,
                    1024 * 1024, TimeSpan.FromMinutes(2)), 1, 16 * 1024 * 1024, 16 * 1024 * 1024);
        }

        // [Constraint] independent original failure grammar (MBND/kind3/version1), not the new bundle writer.
        private static void WriteLegacyFailure(string path)
        {
            using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new BinaryWriter(file))
            {
                writer.Write(new byte[] { (byte)'M', (byte)'B', (byte)'N', (byte)'D', 3 }); writer.Write(1);
                writer.Write(true); writer.Write((int)PublicationFailureReason.SourcePayloadMismatch);
                writer.Write(true); writer.Write(3);
                for (int item = 0; item < 3; item++)
                {
                    writer.Write(true); Text(writer, "exec-1"); Text(writer, new string((char)('a' + item), 1100));
                    writer.Write((long)item + 1); Text(writer, "generation"); writer.Write((long)7); Text(writer, "hash");
                }
                Text(writer, "original-manifest");
            }
        }
        private static void Text(BinaryWriter writer, string value)
        {
            writer.Write(true); writer.Write(value.Length);
            foreach (char unit in value) writer.Write((ushort)unit);
        }
        private static string Hash(string file)
        {
            using (var input = File.OpenRead(file))
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
        }
    }
}
