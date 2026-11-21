//◆ Scope: Declares source selection across real Record and public Review reads.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Xunit;

namespace Mega.Tests.CooperationGuarantees
{
    public sealed class ReadSelectionRecordCooperationTest
    {
        private const int Samples = 1200;
        private const int Failures = 25;
        private const int OverviewPage = 20;
        private const long SmallPageBytes = 1024 * 1024;
        private const long CeilingPageBytes = 8 * 1024 * 1024;
        private const string Cause = "lc-deadline-coop-1";
        private const string SecondCause = "lc-deadline-coop-2";
        private const string BoundaryWindowId = "w-boundary";

        //◆ BoundInference:
        //◆   From:       Two accepted Record rows proposing different terminal outcomes and revisions.
        //◆   Warrants:   Public Review keeps Record's first accepted terminal and preserves both row proposals.
        [Fact]
        public void Reads_KeepsTheFirstAcceptedTerminal_WithoutReplacingLaterRowsOwnProposals()
        {
            new ReadSelectionRecordCourse("first-terminal").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                Assert.Equal(RecordOpenStatus.Opened, course.Open(facts).Status);
                Committed("activate", facts.Commands.Activate(course.Activation(), course.Cut(),
                    CancellationToken.None));
                FactWriteAnswer first = facts.Commands.RecordLifecycle(course.BoundaryCause(Cause),
                    course.Ending(Cause), course.Cut(), CancellationToken.None);
                Committed("first terminal", first);
                Assert.NotNull(first.Terminal);

                var laterFact = new LifecycleFact(SecondCause, LifecycleFactKind.Deadline, BoundaryKind.None,
                    BoundaryObservationKind.None, ObservedEffect.None, TerminalDeliveryStanding.None, null, null,
                    null, course.Observed(80000000L), null, null, OwnClosureScope.None, null, null, 7L);
                var laterProposal = new TerminalProposal(TerminalOutcome.Failed, 1L, course.Observed(81000000L),
                    new TerminalBasis(BasisKind.Lifecycle, SecondCause));
                FactWriteAnswer later = facts.Commands.RecordLifecycle(laterFact, laterProposal, course.Cut(),
                    CancellationToken.None);
                Committed("later proposal", later);
                Assert.Equal(first.Terminal.Identity, later.Terminal.Identity);
                Assert.Equal(first.Terminal.Revision, later.Terminal.Revision);
                RecordCloseAnswer closed = facts.Control.Close(course.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);

                ReviewReadsOffer review = course.Reviews(facts.Read);
                ReviewAnswer read = Overview(review, course);
                Assert.NotNull(read.Overview.Terminal);
                Assert.Equal(first.Terminal.Identity, read.Overview.Terminal.Identity);
                Assert.Equal(first.Terminal.Outcome, read.Overview.Terminal.Outcome);
                Assert.Equal(first.Terminal.Revision, read.Overview.Terminal.Revision);
                Assert.Equal(first.Terminal.Basis.FactId, read.Overview.Terminal.Basis.FactId);
                ReviewSlice rows = review.Review.ReadReview(course.Rows(), CancellationToken.None);
                Assert.Contains(rows.Timeline, row => row.Terminal != null
                    && row.Terminal.Identity == Cause && row.Terminal.Outcome == TerminalOutcome.Succeeded);
                Assert.Contains(rows.Timeline, row => row.Terminal != null
                    && row.Terminal.Identity == SecondCause && row.Terminal.Outcome == TerminalOutcome.Failed
                    && row.Terminal.Revision == 7L);
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Author selectors independently with equal raw text.
        //◇   Because:    Their typed selection kinds must remain distinct.
        [Fact]
        public void Records_PreserveDistinctTypedSelectionsWithIdenticalRawFieldsAndZeroObservations()
        {
            new ReadSelectionRecordCourse("typed-selections").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();

                RecordOpenAnswer opened = course.Open(facts);
                Assert.NotNull(opened);
                Assert.True(opened.Status == RecordOpenStatus.Opened,
                    "the public course open answered " + opened.Status + "/" + opened.Fault);
                Assert.NotNull(opened.Commands);
                Assert.Null(opened.Activation);

                MonotonicCut write = course.Cut();
                Committed("activate", facts.Commands.Activate(course.Activation(), write, CancellationToken.None));

                CommandAdmission text = course.Admission("adm-text", 1L, BrowserReadKind.TextContent);
                CommandAdmission control = course.Admission("adm-control", 2L, BrowserReadKind.ControlValue);
                Assert.Equal(text.Meaning.OriginalCommand, control.Meaning.OriginalCommand);
                Assert.Equal(text.Meaning.OriginalTarget, control.Meaning.OriginalTarget);
                Assert.Equal(text.Meaning.CollectionRowKey, control.Meaning.CollectionRowKey);
                Assert.Equal(text.Meaning.ReadSelection.KeyColumn, control.Meaning.ReadSelection.KeyColumn);
                Assert.Equal(text.Meaning.ReadSelection.RowKey, control.Meaning.ReadSelection.RowKey);
                Assert.Equal<string>(text.Meaning.ReadSelection.Columns, control.Meaning.ReadSelection.Columns);
                Assert.NotEqual(text.Meaning.ReadSelection.Kind, control.Meaning.ReadSelection.Kind);

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Admit both before recording either result.
                //◇   Because:    Each result must resolve its own admission identity.
                Committed("admit adm-text", facts.Commands.Admit(text, write, CancellationToken.None).Write);
                Committed("admit adm-control", facts.Commands.Admit(control, write, CancellationToken.None).Write);
                Committed("result adm-text", facts.Commands.RecordResult(text.Reference, null,
                    course.ZeroObservations(), ContinuationKind.Continue, 0, null, write,
                    CancellationToken.None).Write);
                Committed("result adm-control", facts.Commands.RecordResult(control.Reference, null,
                    course.ZeroObservations(), ContinuationKind.Continue, 0, null, write,
                    CancellationToken.None).Write);

                //◆ Precondition: Close both streams before Review reads the durable pair.
                RecordCloseAnswer closed = facts.Control.Close(course.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed, "the Commands stream was not closed: " + closed.Fault);
                Assert.True(closed.EvidenceClosed, "the Evidence stream was not closed: " + closed.Fault);
                ImmutableArray<string> durable = course.Bytes();

                ReviewReadsOffer review = course.Reviews(facts.Read);
                Assert.Equal(3, review.Retirements.Length);
                ReviewSlice slice = review.Review.ReadReview(course.Rows(), CancellationToken.None);
                Preserved(slice);

                //◆ BoundInference:
                //◆   From:       Matching file paths, lengths and SHA-256 before and after Review.
                //◆   Warrants:   No source path, length or content digest changed between snapshots.
                //◆   LeavesOpen: Transient writes between snapshots.
                Assert.Equal<string>(durable, course.Bytes());

                foreach (IReviewRetirement retirement in review.Retirements)
                {
                    ReaderCloseAnswer retired = retirement.Retire(course.Cut(), CancellationToken.None);
                    Assert.Equal(ReaderCloseStatus.Retired, retired.Status);
                }

                ReviewSlice next = course.Reviews(facts.Read).Review.ReadReview(course.Rows(), CancellationToken.None);
                Preserved(next);
                Assert.Equal<string>(durable, course.Bytes());
            });
        }

        //◆ Scope:        Exercises a supported authored volume through real Record and the public Review reader.
        [Fact]
        public void Reads_PublicOverviewAndAdvancingFailurePagesOverASupportedRecordedVolume()
        {
            new ReadSelectionRecordCourse("supported-volume").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                RecordOpenAnswer opened = course.Open(facts);
                Assert.True(opened.Status == RecordOpenStatus.Opened,
                    "the public course open answered " + opened.Status + "/" + opened.Fault);
                Committed("activate", facts.Commands.Activate(course.Activation(), course.Cut(), CancellationToken.None));

                List<CommandAdmission> admitted = new List<CommandAdmission>();
                for (int i = 1; i <= Failures; i++)
                {
                    CommandAdmission admission = course.Admission(
                        "adm-" + i.ToString("D2", CultureInfo.InvariantCulture), i, BrowserReadKind.TextContent);
                    Committed("admit " + admission.Reference.AdmissionId,
                        facts.Commands.Admit(admission, course.Cut(), CancellationToken.None).Write);
                    admitted.Add(admission);
                }
                for (int i = 0; i < admitted.Count; i++)
                    Committed("result " + admitted[i].Reference.AdmissionId, facts.Commands.RecordResult(
                        admitted[i].Reference, null, course.FailedRead(i + 1), ContinuationKind.Continue, 0, null,
                        course.Cut(), CancellationToken.None).Write);

                Committed("window w-1", facts.Capture.RecordWindow(course.Window("w-1", admitted[0].Reference),
                    course.Cut(), CancellationToken.None));
                Committed("window w-2", facts.Capture.RecordWindow(course.Window("w-2", null),
                    course.Cut(), CancellationToken.None));
                for (int i = 1; i <= Samples; i++)
                    Committed("sample " + i.ToString(CultureInfo.InvariantCulture),
                        facts.Capture.RecordSample(course.Sample(i), course.Cut(), CancellationToken.None));

                RecordCloseAnswer closed = facts.Control.Close(course.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed, "the Commands stream was not closed: " + closed.Fault);
                Assert.True(closed.EvidenceClosed, "the Evidence stream was not closed: " + closed.Fault);
                ImmutableArray<string> durable = course.Bytes();

                long recorded = course.OwnedByteLength();
                Assert.InRange(recorded, 50L * 1024, CeilingPageBytes);

                ReviewReadsOffer review = course.Reviews(facts.Read, course.ScaleLimits());
                ReviewAnswer answer = review.Review.OpenReview(
                    new OpenReviewRequest(course.Binding, course.Cut()), CancellationToken.None);
                Assert.True(answer.Status == ReviewStatus.Found,
                    "the public overview answered " + answer.Status + "/" + answer.Fault + ": " + answer.Reason);
                ReviewSource original = answer.Overview.Source;
                Assert.NotNull(original.Commands);
                Assert.NotNull(original.Evidence);

                //◆ BoundInference:
                //◆   From:       The public counts over the fixed pair.
                //◆   Warrants:   Timeline counts admissions and results, excluding activation and resource samples.
                Assert.Equal((long)(Failures * 2), answer.Overview.Counts.Timeline);
                Assert.Equal((long)Failures, answer.Overview.Counts.FailureItems);
                Assert.Equal((long)Failures, answer.Overview.Counts.Triggers);
                Assert.Equal(0L, answer.Overview.Counts.Gaps);
                Assert.Equal(0L, answer.Overview.Counts.Index);
                Assert.NotNull(answer.Overview.Activation);
                Assert.Equal("invocation-coop-1", answer.Overview.Activation.InvocationId);

                //◆ Scope:
                //◆   Covers:     Checks the required resource item against the authored sample count.
                //◆   Excludes:   The overall completeness verdict.
                CoverageItem resources = null;
                foreach (CoverageItem item in answer.Overview.Completeness.Items)
                    if (item.Source == EvidenceSourceKind.ResourceSeries) resources = item;
                Assert.NotNull(resources);
                Assert.Equal((long?)Samples, resources.Present);
                Assert.Equal(EvidenceRequirement.Required, resources.Requirement);

                //◆ BoundInference:
                //◆   From:       The same pair with a smaller fact batch and unchanged reservation ceiling.
                //◆   Warrants:   Review returns Capacity without a partial overview. Each source ask reserves a page
                //◆               regardless of delivery.
                ReviewAnswer unfitted = course.Reviews(facts.Read, course.Limits()).Review.OpenReview(
                    new OpenReviewRequest(course.Binding, course.Cut()), CancellationToken.None);
                Assert.Equal(ReviewStatus.Unavailable, unfitted.Status);
                Assert.Equal(ReviewFault.Capacity, unfitted.Fault);
                Assert.Null(unfitted.Overview);
                Assert.Null(unfitted.FailureItems);

                Assert.Equal(ReviewStatus.Found, answer.FailureItems.Status);
                Assert.Equal(OverviewPage, answer.FailureItems.Items.Length);
                Assert.Equal((long)Failures, answer.FailureItems.Total);
                Assert.NotNull(answer.FailureItems.After);

                List<string> wide = Pages(review, course, original, answer.FailureItems, CeilingPageBytes, 2, 0);
                Exactly(wide);

                List<string> narrow = Pages(review, course, original, answer.FailureItems, SmallPageBytes, 16, 1);
                Exactly(narrow);

                Assert.Equal<string>(durable, course.Bytes());
                Assert.Equal(recorded, course.OwnedByteLength());

                foreach (IReviewRetirement retirement in review.Retirements)
                    Assert.Equal(ReaderCloseStatus.Retired,
                        retirement.Retire(course.Cut(), CancellationToken.None).Status);
            });
        }

        //◆ Scope:        Exercises durable causal matching, mismatching and canonical append retry through real Record
        //◆               and Review.
        //◆ Scope:        Seeds accepted footage facts for attribution. No native capture or media qualification is
        //◆               exercised.
        [Fact]
        public void Reads_CompletesAGlobalBoundaryCauseOnlyThroughItsOwnRecordedWindowReference()
        {
            new ReadSelectionRecordCourse("causal-matched").Run(course =>
            {
                CoverageItem video = BoundaryVideo(course, Cause, false, out EvidenceCompleteness overall);
                Assert.Equal(1, video.Expected);
                Assert.Equal(1, video.Present);
                Assert.Equal(0, video.Unknown);
                Assert.Equal(CoverageStanding.Complete, video.Standing);
                Assert.Equal(EvidenceCompleteness.Complete, overall);
                Assert.Null(video.Reason);
            });

            new ReadSelectionRecordCourse("causal-gap-only").Run(course =>
            {
                CoverageItem video = BoundaryVideo(course, Cause, false, out EvidenceCompleteness overall,
                    hasFootage: false);
                Assert.Equal(0, video.Present);
                Assert.Equal(1, video.Missing);
                Assert.Equal(CoverageStanding.Missing, video.Standing);
                Assert.Equal(EvidenceCompleteness.Degraded, overall);
            });

            new ReadSelectionRecordCourse("causal-mismatched").Run(course =>
            {
                CoverageItem video = BoundaryVideo(course, "lc-another-boundary", false, out EvidenceCompleteness overall);
                Assert.Equal(2, video.Expected);
                Assert.Equal(1, video.Present);
                Assert.Equal(1, video.Missing);
                Assert.Equal(CoverageStanding.Missing, video.Standing);
                Assert.Equal(EvidenceCompleteness.Degraded, overall);
            });

            new ReadSelectionRecordCourse("causal-retried").Run(course =>
            {
                CoverageItem video = BoundaryVideo(course, Cause, true, out EvidenceCompleteness overall);
                Assert.Equal(CoverageStanding.Complete, video.Standing);
                Assert.Equal(EvidenceCompleteness.Complete, overall);
            });
        }

        [Fact]
        public void Reads_ReportsRequestedFootageShortageSeparatelyFromProducedVideo()
        {
            new ReadSelectionRecordCourse("footage-shortage").Run(course =>
            {
                var missing = ImmutableArray.Create(new MissingExtent(course.Observed(71000000L),
                    course.Observed(71500000L), "no borrowable frame covers the lead-in"));

                CoverageItem video = BoundaryVideo(course, Cause, false, out EvidenceCompleteness overall,
                    missing: missing);

                Assert.Equal(1, video.Expected);
                Assert.Equal(1, video.Present);
                Assert.Equal(0, video.Missing);
                Assert.Equal(CoverageStanding.Complete, video.Standing);
                Assert.Equal(EvidenceCompleteness.Complete, overall);
                Assert.Equal("Requested footage incomplete (1 of 1 produced windows with recorded uncovered intervals). "
                    + "Requested interval example: no borrowable frame covers the lead-in",
                    video.Reason);
            });
        }

        //◆ Invariant:    Origin publication reports advance the operational bound and readiness while the finalized
        //◆               selection and rows continuation stay fixed.
        [Fact]
        public void Reads_SeeTheOperationalPublicationTailWithoutMovingTheStableRowSelection()
        {
            new ReadSelectionRecordCourse("publication-tail").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();
                RecordOpenAnswer opened = course.Open(facts);
                Assert.True(opened.Status == RecordOpenStatus.Opened,
                    "the public course open answered " + opened.Status + "/" + opened.Fault);

                Committed("activate", facts.Commands.Activate(course.Activation(), course.Cut(),
                    CancellationToken.None));
                Committed("lifecycle " + Cause, facts.Commands.RecordLifecycle(course.BoundaryCause(Cause),
                    course.Ending(Cause), course.Cut(), CancellationToken.None));
                Committed("lifecycle " + SecondCause, facts.Commands.RecordLifecycle(
                    course.BoundaryCause(SecondCause), null, course.Cut(), CancellationToken.None));
                Committed("sample", facts.Capture.RecordSample(course.Sample(1), course.Cut(),
                    CancellationToken.None));
                FactWriteAnswer capture = facts.Capture.CloseCapture(course.ClosureNamingNothing("cc-tail"),
                    course.Cut(), CancellationToken.None);
                Committed("close capture", capture);
                Committed("close recording", facts.Commands.CloseRecording(
                    course.RecordingClosed("rc-tail", Cause), course.Cut(), CancellationToken.None));
                Committed("bind handoff", facts.Commands.BindHandoff(
                    course.Handover("ho-tail", Cause), course.Cut(), CancellationToken.None));

                FactWriteAnswer finalized = facts.Work.Finalize(
                    course.Finalized("fin-tail", Cause, capture.Prefix), course.Cut(), CancellationToken.None);
                Committed("finalize", finalized);

                ReviewReadsOffer review = course.Reviews(facts.Read);
                ReviewAnswer owedAnswer = Overview(review, course);
                Assert.Null(owedAnswer.Overview.LocalPublication);
                Assert.Null(owedAnswer.Overview.ConfiguredPublication);
                Assert.Contains(PendingWorkReason.PublishOwed, owedAnswer.Readiness.Pending);
                ReviewSource stable = owedAnswer.Overview.Source;
                Assert.True(stable.Final, "a finalized record selected a nonfinal source");
                Assert.NotNull(stable.OperationalCommands);
                Assert.Equal(stable.Commands.End, stable.OperationalCommands.End);

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Mint a continuation before any operational append.
                //◇   Because:    The later read must exercise replay against the same finalized selection.
                //◆ BoundInference:
                //◆   From:       A one-item read truncated by the first Deadline’s derived trigger.
                //◆   Warrants:   Partial can carry a continuation with no timeline rows until a stream fold completes.
                ReviewSlice owedRows = review.Review.ReadReview(course.RowsPage(1, null), CancellationToken.None);
                Assert.True(owedRows.Status == ReviewStatus.Partial,
                    "the public rows read answered " + owedRows.Status + "/" + owedRows.Fault);
                Assert.NotNull(owedRows.After);
                //◆ Invariant:    The rows projection excludes publication facts, so an operational append leaves its
                //◆               continuation valid.
                int owedTimeline = owedRows.Timeline.IsDefault ? 0 : owedRows.Timeline.Length;
                string pretailToken = owedRows.After;
                ReviewSlice owedSecond = review.Review.ReadReview(course.RowsPage(1, pretailToken),
                    CancellationToken.None);
                Assert.True(owedSecond.Status == ReviewStatus.Partial,
                    "the pre-tail continuation answered " + owedSecond.Status + "/" + owedSecond.Fault);
                int owedSecondTimeline = owedSecond.Timeline.IsDefault ? 0 : owedSecond.Timeline.Length;

                Committed("publish local", facts.Work.RecordPublication(
                    course.Published("pub-local", PublicationScope.Local, finalized.Prefix, capture.Prefix,
                        PublicationStanding.Verified), course.Cut(), CancellationToken.None));

                ReviewAnswer localAnswer = Overview(review, course);
                Assert.NotNull(localAnswer.Overview.LocalPublication);
                Assert.Equal(PublicationStanding.Verified, localAnswer.Overview.LocalPublication.Standing);
                Assert.DoesNotContain(PendingWorkReason.PublishOwed, localAnswer.Readiness.Pending);
                Assert.Equal(stable.Commands.End, localAnswer.Overview.Source.Commands.End);
                Assert.Equal(stable.Commands.LastSequence, localAnswer.Overview.Source.Commands.LastSequence);
                Assert.True(localAnswer.Overview.Source.OperationalCommands.End > stable.Commands.End,
                    "the operational bound did not reach past the stable boundary after a publication append");

                Committed("publish configured", facts.Work.RecordPublication(
                    course.Published("pub-configured", PublicationScope.Configured, finalized.Prefix,
                        capture.Prefix, PublicationStanding.Verified), course.Cut(), CancellationToken.None));

                ReviewAnswer bothAnswer = Overview(review, course);
                Assert.NotNull(bothAnswer.Overview.ConfiguredPublication);
                Assert.Equal(PublicationStanding.Verified, bothAnswer.Overview.ConfiguredPublication.Standing);
                Assert.Equal(PublicationStanding.Verified, bothAnswer.Overview.LocalPublication.Standing);
                Assert.DoesNotContain(PendingWorkReason.PublishOwed, bothAnswer.Readiness.Pending);
                Assert.Equal(stable.Commands.End, bothAnswer.Overview.Source.Commands.End);

                ReviewSlice tailRows = review.Review.ReadReview(course.RowsPage(1, null), CancellationToken.None);
                Assert.True(tailRows.Status == owedRows.Status,
                    "the public rows read answered " + tailRows.Status + "/" + tailRows.Fault);
                Assert.Equal(owedTimeline, tailRows.Timeline.IsDefault ? 0 : tailRows.Timeline.Length);
                Assert.Equal(pretailToken, tailRows.After);
                Assert.Equal(stable.Commands.End, tailRows.Source.Commands.End);

                ReviewSlice resumed = review.Review.ReadReview(course.RowsPage(1, pretailToken),
                    CancellationToken.None);
                Assert.True(resumed.Status == owedSecond.Status,
                    "a continuation minted before the operational tail answered " + resumed.Status
                        + "/" + resumed.Fault);
                Assert.Equal(owedSecondTimeline, resumed.Timeline.IsDefault ? 0 : resumed.Timeline.Length);
                Assert.Equal(stable.Commands.End, resumed.Source.Commands.End);

                //◆ Invariant:    The portable copy carries only the stable finalized pair, excluding the origin’s
                //◆               operational tail.
                StorageRoot stage = course.OwnedPublicationStage();
                SourceRead copied = facts.Work.CopyStablePrefixes(finalized.Prefix, capture.Prefix, stage,
                    course.Cut(), CancellationToken.None);
                Assert.True(copied != null && copied.Status == RecordReadStatus.Read,
                    "the stable pair copy answered " + (copied == null ? "no result"
                        : copied.Status + "/" + copied.Fault));

                ReviewReadsOffer receiving = course.ReviewsAt(stage, facts.Read);
                ReviewAnswer received = Overview(receiving, course);
                Assert.NotNull(received.Overview.Activation);
                Assert.NotNull(received.Overview.Terminal);
                ReviewSlice receivedRows = receiving.Review.ReadReview(course.RowsPage(1, null),
                    CancellationToken.None);
                Assert.True(receivedRows.Status == owedRows.Status,
                    "the receiving rows read answered " + receivedRows.Status + "/" + receivedRows.Fault);
                Assert.Equal(owedTimeline, receivedRows.Timeline.IsDefault ? 0 : receivedRows.Timeline.Length);
                Assert.NotNull(receivedRows.After);

                //◆ BoundInference:
                //◆   From:       A portable copy without the origin’s publication reports.
                //◆   Warrants:   Origin publication acceptance is unestablished. The copy neither owes origin
                //◆               publication nor verifies it.
                Assert.Null(received.Overview.LocalPublication);
                Assert.Null(received.Overview.ConfiguredPublication);
                Assert.Equal(ReadinessKind.Unavailable, received.Readiness.Kind);
                Assert.Equal(ReadinessUnavailable.AcceptanceUnknown, received.Readiness.Unavailable);
                Assert.DoesNotContain(PendingWorkReason.PublishOwed, received.Readiness.Pending);
                Assert.NotEqual(ReadinessKind.Published, received.Readiness.Kind);
            });
        }


        private static ReviewAnswer Overview(ReviewReadsOffer review, ReadSelectionRecordCourse course)
        {
            ReviewAnswer answer = review.Review.OpenReview(
                new OpenReviewRequest(course.Binding, course.Cut()), CancellationToken.None);
            Assert.True(answer != null && answer.Status == ReviewStatus.Found,
                "the public overview answered " + (answer == null ? "no result"
                    : answer.Status + "/" + answer.Fault + ": " + answer.Reason));
            Assert.NotNull(answer.Overview);
            Assert.NotNull(answer.Readiness);
            Assert.False(answer.Readiness.Pending.IsDefault, "readiness established no pending-reason set");
            return answer;
        }

        private static CoverageItem BoundaryVideo(ReadSelectionRecordCourse course, string windowReference,
            bool retryTheWindow, out EvidenceCompleteness overall, bool hasFootage = true,
            ImmutableArray<MissingExtent>? missing = null)
        {
            ExecutionFactsOffer facts = course.Records();
            RecordOpenAnswer opened = course.Open(facts);
            Assert.True(opened.Status == RecordOpenStatus.Opened,
                "the public course open answered " + opened.Status + "/" + opened.Fault);
            Committed("activate", facts.Commands.Activate(
                course.Activation(course.VideoObligation(TriggerClass.ExecutionTimeout)), course.Cut(),
                CancellationToken.None));
            Committed("lifecycle " + Cause, facts.Commands.RecordLifecycle(course.BoundaryCause(Cause), null,
                course.Cut(), CancellationToken.None));

            WindowFact window = course.BoundaryWindow(BoundaryWindowId, TriggerClass.ExecutionTimeout,
                windowReference, hasFootage, missing);
            Committed("window", facts.Capture.RecordWindow(window, course.Cut(), CancellationToken.None));
            if (retryTheWindow)
                Converged("window retry", facts.Capture.RecordWindow(window, course.Cut(), CancellationToken.None));
            Committed("sample", facts.Capture.RecordSample(course.Sample(1), course.Cut(), CancellationToken.None));
            Committed("close capture", facts.Capture.CloseCapture(course.Closure("cc-1", BoundaryWindowId),
                course.Cut(), CancellationToken.None));
            RecordCloseAnswer liveClosed = facts.Control.Close(course.Cut(), CancellationToken.None);
            Assert.True(liveClosed.CommandsClosed && liveClosed.EvidenceClosed);
            facts = course.Records();
            Assert.Equal(RecordOpenStatus.Opened, facts.Control.Open(course.Binding, RecordOpenPurpose.Recovery,
                course.Cut(), CancellationToken.None).Status);
            Committed("define job", facts.Work.DefineRecoveredJob(course.VideoJobOver("job-boundary", BoundaryWindowId),
                course.Cut(), CancellationToken.None));
            Committed("job progress", facts.Work.RecordProgress(course.AcceptedProgress("job-boundary"),
                course.Cut(), CancellationToken.None));

            RecordCloseAnswer closed = facts.Control.Close(course.Cut(), CancellationToken.None);
            Assert.True(closed.CommandsClosed, "the Commands stream was not closed: " + closed.Fault);
            Assert.True(closed.EvidenceClosed, "the Evidence stream was not closed: " + closed.Fault);

            ReviewReadsOffer review = course.Reviews(facts.Read);
            ReviewAnswer answer = review.Review.OpenReview(
                new OpenReviewRequest(course.Binding, course.Cut()), CancellationToken.None);
            Assert.True(answer.Status == ReviewStatus.Found,
                "the public overview answered " + answer.Status + "/" + answer.Fault + ": " + answer.Reason);
            overall = answer.Overview.Completeness.Completeness;
            CoverageItem video = null;
            foreach (CoverageItem item in answer.Overview.Completeness.Items)
                if (item.Source == EvidenceSourceKind.FailureVideo) video = item;
            Assert.NotNull(video);
            Assert.Equal(TriggerClass.ExecutionTimeout, video.TriggerClass);
            CoverageItem resources = null;
            foreach (CoverageItem item in answer.Overview.Completeness.Items)
                if (item.Source == EvidenceSourceKind.ResourceSeries) resources = item;
            Assert.NotNull(resources);
            Assert.Equal(CoverageStanding.Complete, resources.Standing);
            return video;
        }

        //◆ Duty:
        //◆   Actor:      The page driver
        //◆   Do:         Follow tokens within the case bound. Reject a repeated token or a nonterminating course.
        private static List<string> Pages(ReviewReadsOffer review, ReadSelectionRecordCourse course,
            ReviewSource original, ReviewFailureItemsPage first, long pageBytes, int maximumPages,
            int minimumEmptyRounds)
        {
            List<string> collected = new List<string>();
            for (int i = 0; i < first.Items.Length; i++)
                collected.Add(first.Items[i].Command.AdmissionId);
            string token = first.After;
            int pages = 1;
            int emptyRounds = 0;
            long? total = first.Total;
            while (token != null)
            {
                Assert.True(pages < maximumPages, "the failure course did not terminate within " + maximumPages
                    + " pages at a " + pageBytes + " byte allowance");
                ReviewFailureItemsPage next = review.Review.ReadFailureItems(new ReadReviewFailureItemsRequest(
                    course.Binding, original, 64, pageBytes, token, course.Cut()), CancellationToken.None);
                Assert.True(next.Status == ReviewStatus.Found || next.Status == ReviewStatus.Partial,
                    "a fed-back failure page answered " + next.Status + "/" + next.Fault + ": " + next.Reason);
                //◆ Invariant:    Every page binds the exact selected prefixes and physical root reported by the
                //◆               overview.
                Same(original, next.Source);
                Assert.True(next.Items.Length <= 64, "a page returned more items than it was allowed");
                int before = collected.Count;
                for (int i = 0; i < next.Items.Length; i++)
                    collected.Add(next.Items[i].Command.AdmissionId);
                //◆ Invariant:    An empty page must advance or end the pair.
                if (collected.Count == before)
                {
                    emptyRounds++;
                    Assert.NotEqual(token, next.After);
                }
                //◆ Invariant:    The failure total is established at the end of the pair.
                if (next.Total != null) total = next.Total;
                pages++;
                token = next.After;
            }
            Assert.Equal((long)Failures, total);
            Assert.True(emptyRounds >= minimumEmptyRounds, "the course took " + emptyRounds
                + " empty rounds at a " + pageBytes + " byte allowance, expected at least " + minimumEmptyRounds);
            return collected;
        }

        private static void Exactly(List<string> collected)
        {
            Assert.Equal(Failures, collected.Count);
            collected.Sort(StringComparer.Ordinal);
            for (int i = 0; i < collected.Count; i++)
                Assert.Equal("adm-" + (i + 1).ToString("D2", CultureInfo.InvariantCulture), collected[i]);
        }

        private static void Same(ReviewSource original, ReviewSource page)
        {
            Assert.NotNull(page);
            Assert.Equal(original.Final, page.Final);
            Assert.Equal(original.Commands.SourceId, page.Commands.SourceId);
            Assert.Equal(original.Commands.Stream, page.Commands.Stream);
            Assert.Equal(original.Commands.End, page.Commands.End);
            Assert.Equal(original.Commands.LastSequence, page.Commands.LastSequence);
            Assert.Equal(original.Commands.ChainDigest, page.Commands.ChainDigest);
            Assert.Equal(original.Evidence.SourceId, page.Evidence.SourceId);
            Assert.Equal(original.Evidence.Stream, page.Evidence.Stream);
            Assert.Equal(original.Evidence.End, page.Evidence.End);
            Assert.Equal(original.Evidence.LastSequence, page.Evidence.LastSequence);
            Assert.Equal(original.Evidence.ChainDigest, page.Evidence.ChainDigest);
        }

        //◆ Invariant:    A canonical retry keeps the accepted identity and relation without appending a second fact.
        private static void Converged(string operation, FactWriteAnswer write)
        {
            Assert.True(write != null && write.Status == FactWriteStatus.Existing,
                operation + " answered " + (write == null ? "no result" : write.Status + "/" + write.Fault)
                    + " instead of converging on the row it already held");
        }

        private static void Committed(string operation, FactWriteAnswer write)
        {
            Assert.True(write != null && write.Status == FactWriteStatus.Committed,
                operation + " answered " + (write == null ? "no result" : write.Status + "/" + write.Fault));
        }

        private static void Preserved(ReviewSlice slice)
        {
            Assert.True(slice.Status == ReviewStatus.Found,
                "the rows read answered " + slice.Status + "/" + slice.Fault + ": " + slice.Reason);
            Assert.False(slice.Timeline.IsDefault);
            Assert.Equal(4, slice.Timeline.Length);

            BrowserReadSelection text = null;
            BrowserReadSelection control = null;
            ObjectiveResult textResult = null;
            int textSoftFailures = -1;
            for (int i = 0; i < slice.Timeline.Length; i++)
            {
                CommandFact command = slice.Timeline[i].Command;
                Assert.NotNull(command);
                Assert.NotNull(command.Admission);
                Assert.NotNull(command.Admission.Meaning);
                string admissionId = command.Admission.Reference.AdmissionId;
                if (admissionId == "adm-text")
                {
                    text = command.Admission.Meaning.ReadSelection;
                    if (command.Result != null) { textResult = command.Result; textSoftFailures = command.SoftFailureCount; }
                }
                else if (admissionId == "adm-control") control = command.Admission.Meaning.ReadSelection;
                else Assert.True(false, "an unexpected admission reached the timeline: " + admissionId);
            }

            Assert.NotNull(text);
            Assert.NotNull(control);
            Assert.Equal(BrowserReadKind.TextContent, text.Kind);
            Assert.Equal(BrowserReadKind.ControlValue, control.Kind);
            Assert.Equal("Id", text.KeyColumn);
            Assert.Equal("row-7", text.RowKey);
            Assert.Equal(text.KeyColumn, control.KeyColumn);
            Assert.Equal(text.RowKey, control.RowKey);
            Assert.Equal<string>(new[] { "Id", "Name", "Total" }, text.Columns);
            Assert.Equal<string>(text.Columns, control.Columns);

            //◆ BoundInference:
            //◆   From:       A present result with nondefault, zero-length Details, Diagnostics and Polls.
            //◆   Warrants:   Those observation collections are established empty.
            Assert.NotNull(textResult);
            Assert.Equal(ObjectiveResultKind.Succeeded, textResult.Kind);
            CommandObservations observations = textResult.Observations;
            Assert.NotNull(observations);
            Assert.Null(observations.ProviderCode);
            Assert.Null(observations.Session);
            Assert.Null(observations.Elapsed);
            Assert.False(observations.EffectObserved);
            Assert.False(observations.CompletionObserved);
            Assert.False(observations.Details.IsDefault);
            Assert.False(observations.Diagnostics.IsDefault);
            Assert.False(observations.Polls.IsDefault);
            Assert.Equal(0, observations.Details.Length);
            Assert.Equal(0, observations.Diagnostics.Length);
            Assert.Equal(0, observations.Polls.Length);
            Assert.Equal(DiagnosticsCollection.NotApplicable, observations.DiagnosticsCollection);
            Assert.Equal(0, textSoftFailures);
        }
    }
}
