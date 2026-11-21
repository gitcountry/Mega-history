//◆ Scope: Checks cleanup standing carried from received Record facts into the review fold's readiness input.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    public sealed class CleanupReadinessFoldTest
    {
        [Fact]
        public void OpenReview_KeepsAbsentOrUnknownCleanupUnknown_AndCarriesFailedOrObservedCleanup()
        {
            foreach (ObservedEffect? cleanup in new ObservedEffect?[] { null, ObservedEffect.Unknown,
                ObservedEffect.Failed, ObservedEffect.Observed })
            {
                var binding = ReviewFacts.Binding();
                var basis = new TerminalBasis(BasisKind.Command, "adm-1");
                var rows = ImmutableArray.Create(ReviewFacts.Activation(0, 2),
                    ReviewFacts.FailedResultWithTerminal(1, "adm-1", TerminalOutcome.Failed),
                    new RecordedCommand(2, CommandFactKind.RecordingClosed, null, null, null, null,
                        new RecordingClosure("closure-1", basis, null), null, null, null));
                HandoffFact handoff = null;
                if (cleanup.HasValue)
                {
                    handoff = new HandoffFact("handoff-1", basis, cleanup.Value,
                        TerminalDeliveryStanding.Delivered, null, null, RecordFault.Missing, null, null);
                    rows = rows.Add(new RecordedCommand(3, CommandFactKind.Handoff, null, null, null, null,
                        null, handoff, null, null));
                }
                var source = CountedRecordSource.Healthy(ReviewFacts.Commands(binding, 4096, rows.Length - 1),
                    ReviewFacts.Evidence(binding, 0, 0), rows, ImmutableArray<RecordedEvidence>.Empty, 256);
                var assessments = new RecordedAssessments();
                UnitFactory.Create(ReviewFacts.Root(), source, assessments, assessments,
                    new ReviewReadLimits(2, 16, 64, 65536, 8, 4096), TimeProvider.System,
                    out IReviewRead read, out IReviewRetirement retirement);
                var cut = new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30));
                ReviewAnswer answer = read.OpenReview(new OpenReviewRequest(binding, cut), CancellationToken.None);
                Assert.Equal(ReviewStatus.Found, answer.Status);
                Assert.Equal(cleanup ?? ObservedEffect.Unknown, assessments.Derived.Cleanup);
                Assert.Same(handoff, assessments.Derived.Handoff);
                Assert.Equal(1, assessments.Derivations);
                Assert.Equal(ReaderCloseStatus.Retired, retirement.Retire(cut, CancellationToken.None).Status);
            }
        }
    }
}
