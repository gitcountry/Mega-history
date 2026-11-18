//◆ Scope: Checks failure-preserving Capture, Record and Review cleanup and retained custody before a source joins.
using System;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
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

            RemoveDiagnostics(course);
        }

        [Fact]
        public void Run_PreservesTheFailureAndUnjoinedCapture_ThenClosesRecordAfterTheSourceRetires()
        {
            var course = new ReadSelectionRecordCourse("failed-capture-cleanup");
            var stream = new LocalFrameStreamControl { WithholdRetirement = true };
            var primary = new InvalidOperationException("authored capture assertion failure");
            ICaptureControl capture = null;
            ExecutionFactsOffer facts = null;
            string commands = Path.Combine(course.RootPath, course.Binding.ExecutionId.ToLowerInvariant(),
                "commands.mrf");
            Exception failure = null;
            try
            {
                AggregateException reported = Assert.Throws<AggregateException>(() => course.Run(active =>
                {
                    facts = active.Records();
                    Assert.Equal(RecordOpenStatus.Opened, active.Open(facts).Status);
                    ActivationSnapshot activation = active.Activation(
                        active.VideoObligation(TriggerClass.ExecutionTimeout));
                    Assert.Equal(FactWriteStatus.Committed,
                        facts.Commands.Activate(activation, active.Cut(), CancellationToken.None).Status);
                    var cutoff = active.Observed(80000000L);
                    capture = CaptureBox.Create(new CaptureOptions(active.Root, active.Clock), facts.Capture,
                        stream, new LocalHostObservation(), new LocalOwnedProcessRead(),
                        new FailLoudJpegFramingRules()).Control;
                    active.OwnCapture(capture, null, cutoff);
                    Assert.Equal(CaptureStanding.Started,
                        capture.StartCapture(activation, active.Cut(), active.Cut(), CancellationToken.None).Standing);
                    throw primary;
                }));

                Assert.Same(primary, reported.InnerExceptions[0]);
                Assert.Contains("capture retirement answered Refused", reported.InnerExceptions[1].ToString());
                Assert.Contains(course.OwnedRoot, reported.Message);
                Assert.True(Directory.Exists(course.OwnedRoot));
                IOException held = Assert.Throws<IOException>(() =>
                {
                    using (File.Open(commands, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
                });
                Assert.Equal(32, held.HResult & 0xffff);

                var observed = course.Observed(80000000L);
                var ending = new LifecycleFact("capture-cleanup-ending", LifecycleFactKind.NormalEnd,
                    BoundaryKind.None, BoundaryObservationKind.None, ObservedEffect.None,
                    TerminalDeliveryStanding.None, null, null, null, observed, null, null,
                    OwnClosureScope.None, null, null, 1L);
                ExecutionDecision decision = facts.Outcome.Propose(new OutcomeFacts(
                    new CommandOutcomeSummary(0, false, 0), null, null, null, 0L, 3), null, ending);
                FactWriteAnswer accepted = facts.Commands.RecordLifecycle(ending, decision.Terminal,
                    course.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, accepted.Status);
                Assert.NotNull(accepted.Terminal);
                course.CompleteCaptureOwnership(capture, accepted.Terminal, observed);
                InvalidOperationException owed = Assert.Throws<InvalidOperationException>(() => course.Dispose());
                Assert.Contains("capture retirement answered Owed", owed.Message);
                Assert.Throws<IOException>(() =>
                {
                    using (File.Open(commands, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
                });

                stream.WithholdRetirement = false;
                course.Dispose();
                Assert.Equal(CaptureStanding.Refused, capture.RecordExecutionBoundary(
                    course.BoundaryCause("after-retirement"), course.Cut(), CancellationToken.None).Standing);
                using (FileStream released = File.Open(commands, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    Assert.True(released.Length > 0);
            }
            catch (Exception thrown) { failure = thrown; }
            finally
            {
                stream.WithholdRetirement = false;
                try { course.Dispose(); }
                catch (Exception cleanup)
                {
                    failure = failure == null ? cleanup
                        : new AggregateException("cleanup calibration failed and its source did not retire",
                            failure, cleanup);
                }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
            RemoveDiagnostics(course);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Consume only this fixture's retained diagnostic copy after the calibration passes.
        //◇   Because:    Its deliberately raised assertion made Run retain the original inputs.
        private static void RemoveDiagnostics(ReadSelectionRecordCourse course)
        {
            string retained = Path.GetFullPath(course.OwnedRoot);
            string parent = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "mi31-coop-read"));
            Assert.Equal(parent, Path.GetDirectoryName(retained), ignoreCase: true);
            Assert.False(File.GetAttributes(retained).HasFlag(FileAttributes.ReparsePoint));
            Directory.Delete(retained, true);
        }
    }
}
