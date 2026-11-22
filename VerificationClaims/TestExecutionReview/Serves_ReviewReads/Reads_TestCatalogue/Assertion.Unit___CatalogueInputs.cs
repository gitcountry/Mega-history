//◆ Scope: Check actual input bounds, strict decoding, open-handle source admission and read retirement.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    //◇ CiteReliedOnFact:
    //◇   Source: MEGA.CatalogueInputs@1
    //◇   Fact: Byte and traversal bounds refuse a whole input; a source handle must remain inside its declared home.
    public sealed class CatalogueInputsUnitTest
    {
        [Fact]
        public void Read_KeepsTheActualUtf8BytesAndHash_RefusesOverflowAndBadUtf8_AndClosesTheFile()
        {
            using (var files = new CatalogueInputFiles())
            {
                var input = new CatalogueFiles(TimeProvider.System);
                MonotonicCut cut = Cut();
                string path = files.Bytes("source.txt", new byte[] { 0xef, 0xbb, 0xbf, 0x63, 0x61, 0x66, 0xc3, 0xa9 });
                CatalogueFile answer = input.Read(path, files.Root, 8, cut, CancellationToken.None);
                Assert.Equal(CatalogueReadStatus.Established, answer.Status);
                Assert.Equal("caf\u00e9", answer.Text);
                Assert.Equal(8, answer.Length);
                Assert.Equal("8236b2d43f17df6d2b0756436e79b8f602f7b1126b6d3a9ab23f991ca0ae76c0", answer.Sha256);
                Assert.True(files.ExclusiveOpen(path));
                CatalogueFile overflow = input.Read(path, null, 7, cut, CancellationToken.None);
                Assert.Equal(CatalogueReadStatus.Refused, overflow.Status);
                Assert.Null(overflow.Text);
                string invalid = files.Bytes("invalid.txt", new byte[] { 0xc3, 0x28 });
                CatalogueFile malformed = input.Read(invalid, null, 8, cut, CancellationToken.None);
                Assert.Equal(CatalogueReadStatus.Unavailable, malformed.Status);
                Assert.Equal(2, malformed.Length);
                Assert.Equal(ReaderCloseStatus.Retired, input.Retire(cut, CancellationToken.None).Status);
            }
        }

        [Fact]
        public void SourceAdmission_RejectsSiblingPrefixAndAnOutsideOpenHandle_WhileAnExplicitInputMayReadIt()
        {
            using (var files = new CatalogueInputFiles())
            {
                var input = new CatalogueFiles(TimeProvider.System);
                string outside = files.Outside();
                Assert.Null(input.Resolve(files.Root, "../outside.txt", true, Cut(), CancellationToken.None).Path);
                Assert.Null(input.Resolve(files.Root, "../home-other/source.txt", true, Cut(), CancellationToken.None).Path);
                CatalogueFile refused = input.Read(outside, files.Root, 256, Cut(), CancellationToken.None);
                Assert.Equal(CatalogueReadStatus.Unavailable, refused.Status);
                Assert.Null(refused.Text);
                Assert.True(files.ExclusiveOpen(outside));
                Assert.Equal(CatalogueReadStatus.Established, input.Read(outside, null, 256, Cut(), CancellationToken.None).Status);
                Assert.Equal(ReaderCloseStatus.Retired, input.Retire(Cut(), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void Enumeration_CountsNonTestEntries_AndEndedOrRetiredAdmissionReturnsNoFiles()
        {
            using (var files = new CatalogueInputFiles())
            {
                var input = new CatalogueFiles(TimeProvider.System);
                files.Bytes("not-a-test-one", new byte[] { 1 });
                files.Bytes("not-a-test-two", new byte[] { 2 });
                CatalogueDirectory overflow = input.Enumerate(files.Root, 1, Cut(), CancellationToken.None);
                Assert.Equal(CatalogueReadStatus.Refused, overflow.Status);
                Assert.Empty(overflow.Entries);
                Assert.Equal(2, input.Enumerate(files.Root, 2, Cut(), CancellationToken.None).Entries.Length);
                using (var cancellation = new CancellationTokenSource())
                {
                    cancellation.Cancel();
                    Assert.Equal(CatalogueReadStatus.Cancelled, input.Read("not a location", null, 1, Cut(), cancellation.Token).Status);
                    var ended = new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.Zero);
                    Assert.Equal(CatalogueReadStatus.Expired, input.Read("not a location", null, 1, ended, cancellation.Token).Status);
                }
                Assert.Equal(ReaderCloseStatus.Retired, input.Retire(Cut(), CancellationToken.None).Status);
                Assert.Equal(CatalogueReadStatus.Refused, input.Enumerate(files.Root, 3, Cut(), CancellationToken.None).Status);
            }
        }

        private static MonotonicCut Cut()
        { return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(10)); }
    }
}
