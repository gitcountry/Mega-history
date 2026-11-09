//◆ Scope: Checks that fixture cleanup releases Record and Review while preserving assertion failure.
//◆ Best-known arts: exception-safe teardown; independent native custody checks.
//◇ Minimal sufficiency: One activated Record and its Review use the ordinary arrangement and filesystem.
using System;
using System.IO;
using System.Threading;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Xunit;

namespace Mega.Tests.CooperationGuarantees
{
    public sealed class ReadSelectionRecordCourseToolTest
    {
        [Fact]
        public void Run_ClosesTheRecordAndRetiresReviewAfterTheAssertionFails()
        {
            var course = new ReadSelectionRecordCourse("failed-assertion-cleanup");
            var primary = new InvalidOperationException("authored assertion failure");
            ReviewReadsOffer review = null;
            string execution = Path.Combine(course.RootPath, course.Binding.ExecutionId.ToLowerInvariant());
            var streams = new[] { Path.Combine(execution, "commands.mrf"), Path.Combine(execution, "evidence.mrf") };

            InvalidOperationException reported = Assert.Throws<InvalidOperationException>(() => course.Run(active =>
            {
                ExecutionFactsOffer facts = active.Records();
                Assert.Equal(RecordOpenStatus.Opened, active.Open(facts).Status);
                Assert.Equal(FactWriteStatus.Committed,
                    facts.Commands.Activate(active.Activation(), active.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed,
                    facts.Capture.RecordSample(active.Sample(1), active.Cut(), CancellationToken.None).Status);
                review = active.Reviews(facts.Read);
                Assert.NotNull(review.Review.ReadReview(active.Rows(), CancellationToken.None).Source.Evidence);
                foreach (string path in streams)
                {
                    IOException held = Assert.Throws<IOException>(() =>
                    {
                        using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
                    });
                    Assert.Equal(32, held.HResult & 0xffff);
                }
                throw primary;
            }));

            Assert.Same(primary, reported.InnerException);
            Assert.Contains(course.OwnedRoot, reported.Message);
            Assert.True(Directory.Exists(course.OwnedRoot));
            foreach (string path in streams)
            {
                using (FileStream released = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    Assert.True(released.Length > 0);
            }
            ReviewSlice retired = review.Review.ReadReview(course.Rows(), CancellationToken.None);
            Assert.Equal(ReviewStatus.Refused, retired.Status);
            Assert.Equal(ReviewFault.Capacity, retired.Fault);

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Consume only this fixture’s retained diagnostic copy.
            //◇   Because:    The arrangement leaves diagnostics for its failure caller.
            string retained = Path.GetFullPath(course.OwnedRoot);
            string parent = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "mi31-coop-read"));
            Assert.Equal(parent, Path.GetDirectoryName(retained), ignoreCase: true);
            Assert.False(File.GetAttributes(retained).HasFlag(FileAttributes.ReparsePoint));
            Directory.Delete(retained, true);
        }
    }
}
