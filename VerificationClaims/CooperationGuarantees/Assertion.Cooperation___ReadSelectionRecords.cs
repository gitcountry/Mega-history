//◆ Declares source selection across real Record and public Review reads.
//◆ Best-known arts: independent typed fixtures; adversarial resource cleanup.
//◇ Minimal sufficiency: Typed facts replace grant reconciliation and a parallel selection store.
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
        //◆ The recorded volume this case appends and the page shape the read law fixes, as literals so a boundary
        //◆ expectation below is a stated number rather than a restatement of the code.
        private const int Samples = 1200;
        private const int Failures = 25;
        private const int OverviewPage = 20;
        private const long SmallPageBytes = 1024 * 1024;
        private const long CeilingPageBytes = 8 * 1024 * 1024;
        //◆ The one recorded lifecycle fact a boundary window may reference, and the window that carries it.
        private const string Cause = "lc-deadline-coop-1";
        //◆ A second recorded ending, so a legal execution has more than one timeline row and a small page bound
        //◆ actually mints a continuation instead of fitting everything in one page.
        private const string SecondCause = "lc-deadline-coop-2";
        private const string BoundaryWindowId = "w-boundary";

        //◆ Use independently authored selector values; equal raw text must not collapse distinct typed selections.
        //◆ Actual zero observations remain zero through the real Record and public Review read.
        [Fact]
        public void Records_PreserveDistinctTypedSelectionsWithIdenticalRawFieldsAndZeroObservations()
        {
            new ReadSelectionRecordCourse("typed-selections").Run(course =>
            {
                ExecutionFactsOffer facts = course.Records();

                //◆ The course must actually be acquired before any append: the real record refuses a write to an
                //◆ unopened course and creates no durable bytes. A live open of a fresh course binds the Commands
                //◆ prefix and has no activation row to report yet.
                RecordOpenAnswer opened = course.Open(facts);
                Assert.NotNull(opened);
                Assert.True(opened.Status == RecordOpenStatus.Opened,
                    "the public course open answered " + opened.Status + "/" + opened.Fault);
                Assert.NotNull(opened.Commands);
                Assert.Null(opened.Activation);

                MonotonicCut write = course.Cut();
                Committed("activate", facts.Commands.Activate(course.Activation(), write, CancellationToken.None));

                //◆ Two independently authored selectors whose every raw field is the same text, differing in exactly
                //◆ one leaf: the typed kind. If the record or the read collapsed them, nothing else could tell them
                //◆ apart afterwards.
                CommandAdmission text = course.Admission("adm-text", 1L, BrowserReadKind.TextContent);
                CommandAdmission control = course.Admission("adm-control", 2L, BrowserReadKind.ControlValue);
                Assert.Equal(text.Meaning.OriginalCommand, control.Meaning.OriginalCommand);
                Assert.Equal(text.Meaning.OriginalTarget, control.Meaning.OriginalTarget);
                Assert.Equal(text.Meaning.CollectionRowKey, control.Meaning.CollectionRowKey);
                Assert.Equal(text.Meaning.ReadSelection.KeyColumn, control.Meaning.ReadSelection.KeyColumn);
                Assert.Equal(text.Meaning.ReadSelection.RowKey, control.Meaning.ReadSelection.RowKey);
                Assert.Equal<string>(text.Meaning.ReadSelection.Columns, control.Meaning.ReadSelection.Columns);
                Assert.NotEqual(text.Meaning.ReadSelection.Kind, control.Meaning.ReadSelection.Kind);

                //◆ Each result names its own admission by id, so admitting both before resulting either is what a
                //◆ single-execution producer accepts; no issuance was recorded, so no attempt is named.
                Committed("admit adm-text", facts.Commands.Admit(text, write, CancellationToken.None).Write);
                Committed("admit adm-control", facts.Commands.Admit(control, write, CancellationToken.None).Write);
                Committed("result adm-text", facts.Commands.RecordResult(text.Reference, null,
                    course.ZeroObservations(), ContinuationKind.Continue, 0, null, write,
                    CancellationToken.None).Write);
                Committed("result adm-control", facts.Commands.RecordResult(control.Reference, null,
                    course.ZeroObservations(), ContinuationKind.Continue, 0, null, write,
                    CancellationToken.None).Write);

                //◆ Both append streams close before any read, so the review reads durable bytes rather than a live
                //◆ writer's unflushed tail.
                RecordCloseAnswer closed = facts.Control.Close(course.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed, "the Commands stream was not closed: " + closed.Fault);
                Assert.True(closed.EvidenceClosed, "the Evidence stream was not closed: " + closed.Fault);
                ImmutableArray<string> durable = course.Bytes();

                //◆ The public review composition, over the same root and the record's own reader.
                ReviewReadsOffer review = course.Reviews(facts.Read);
                Assert.Equal(3, review.Retirements.Length);
                ReviewSlice slice = review.Review.ReadReview(course.Rows(), CancellationToken.None);
                Preserved(slice);

                //◆ Read-only authority: that composition changed no byte of the root it read, by path, exact length
                //◆ and content digest, so an equal-length overwrite could not pass here.
                Assert.Equal<string>(durable, course.Bytes());

                //◆ Every owner of this consumer is joined, and each answers for its own custody. For the review
                //◆ reader that is a real join; for the folder and pause owners it is structural until their own
                //◆ enumeration and pausing land, since neither holds anything yet.
                foreach (IReviewRetirement retirement in review.Retirements)
                {
                    ReaderCloseAnswer retired = retirement.Retire(course.Cut(), CancellationToken.None);
                    Assert.Equal(ReaderCloseStatus.Retired, retired.Status);
                }

                //◆ Healthy next use: a fresh public composition over the same durable bytes answers the same, so the
                //◆ first consumer's retirement released its reads without consuming the source.
                ReviewSlice next = course.Reviews(facts.Read).Review.ReadReview(course.Rows(), CancellationToken.None);
                Preserved(next);
                Assert.Equal<string>(durable, course.Bytes());
            });
        }

        //◆ A supported recorded volume written through the real Record and read through the public Review box: the
        //◆ overview's own total with its first bounded failure page, then fed-back pages that reach the end of the
        //◆ fixed pair without a duplicate, a lost identity or a position that cannot advance.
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

                //◆ Every append takes its own cut, so a long volume cannot be refused for a cut this case took once
                //◆ and then outlived. Admissions first, because each result resolves its own admission by id.
                List<CommandAdmission> admitted = new List<CommandAdmission>();
                for (int i = 1; i <= Failures; i++)
                {
                    CommandAdmission admission = course.Admission(
                        "adm-" + i.ToString("D2", CultureInfo.InvariantCulture), i, BrowserReadKind.TextContent);
                    Committed("admit " + admission.Reference.AdmissionId,
                        facts.Commands.Admit(admission, course.Cut(), CancellationToken.None).Write);
                    admitted.Add(admission);
                }
                //◆ Twenty-five conclusive failures, so the overview's own twenty-item first page cannot be the whole
                //◆ set and a fed-back page must exist to reach the rest.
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

                //◆ Both append streams close before any read, so the review reads durable bytes rather than a live
                //◆ writer's unflushed tail.
                RecordCloseAnswer closed = facts.Control.Close(course.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed, "the Commands stream was not closed: " + closed.Fault);
                Assert.True(closed.EvidenceClosed, "the Evidence stream was not closed: " + closed.Fault);
                ImmutableArray<string> durable = course.Bytes();

                //◆ Measured bytes, not a reservation: the whole recorded pair of this volume is a few hundred
                //◆ kilobytes of actual file content, far under the page ceiling that bounds what asks may reserve.
                long recorded = course.OwnedByteLength();
                Assert.InRange(recorded, 50L * 1024, CeilingPageBytes);

                //◆ The public review composition at the named supported profile, over the record's own reader.
                ReviewReadsOffer review = course.Reviews(facts.Read, course.ScaleLimits());
                ReviewAnswer answer = review.Review.OpenReview(
                    new OpenReviewRequest(course.Binding, course.Cut()), CancellationToken.None);
                Assert.True(answer.Status == ReviewStatus.Found,
                    "the public overview answered " + answer.Status + "/" + answer.Fault + ": " + answer.Reason);
                ReviewSource original = answer.Overview.Source;
                Assert.NotNull(original.Commands);
                Assert.NotNull(original.Evidence);

                //◆ The whole fixed pair was folded once, so each of these is the source's own count: the admissions
                //◆ and results are the timeline, the activation and the samples are not, and no gap was recorded.
                Assert.Equal((long)(Failures * 2), answer.Overview.Counts.Timeline);
                Assert.Equal((long)Failures, answer.Overview.Counts.FailureItems);
                Assert.Equal((long)Failures, answer.Overview.Counts.Triggers);
                Assert.Equal(0L, answer.Overview.Counts.Gaps);
                Assert.Equal(0L, answer.Overview.Counts.Index);
                Assert.NotNull(answer.Overview.Activation);
                Assert.Equal("invocation-coop-1", answer.Overview.Activation.InvocationId);

                //◆ The whole synthetic volume actually reached the pure assessment through the real record and the
                //◆ public read: the per-run resource coverage names this execution's own sample count. The overall
                //◆ completeness verdict is deliberately not asserted here — the expected-video policy input is being
                //◆ corrected by its own owner, and no gap or window was fabricated to force a verdict either way.
                CoverageItem resources = null;
                foreach (CoverageItem item in answer.Overview.Completeness.Items)
                    if (item.Source == EvidenceSourceKind.ResourceSeries) resources = item;
                Assert.NotNull(resources);
                Assert.Equal((long?)Samples, resources.Present);
                Assert.Equal(EvidenceRequirement.Required, resources.Requirement);

                //◆ The concrete fit, from the failing side. The same durable bytes under the small case's own
                //◆ sixteen-fact batch cap cannot be folded inside this same eight-mebibyte ceiling, because reach is
                //◆ asks times batch and each ask reserves one source page whatever it delivers. So the batch cap is
                //◆ what the named profile had to choose, and the existing ceiling needed no new bound. It refuses
                //◆ with nothing partial rather than offering a short overview or an untruthful total.
                ReviewAnswer unfitted = course.Reviews(facts.Read, course.Limits()).Review.OpenReview(
                    new OpenReviewRequest(course.Binding, course.Cut()), CancellationToken.None);
                Assert.Equal(ReviewStatus.Unavailable, unfitted.Status);
                Assert.Equal(ReviewFault.Capacity, unfitted.Fault);
                Assert.Null(unfitted.Overview);
                Assert.Null(unfitted.FailureItems);

                //◆ Twenty is the overview's own fixed first page, never the complete case: the total beside it is
                //◆ the whole pair's and a continuation is offered.
                Assert.Equal(ReviewStatus.Found, answer.FailureItems.Status);
                Assert.Equal(OverviewPage, answer.FailureItems.Items.Length);
                Assert.Equal((long)Failures, answer.FailureItems.Total);
                Assert.NotNull(answer.FailureItems.After);

                //◆ A caller that supplies the server ceiling finishes the remainder in one page with the real total.
                List<string> wide = Pages(review, course, original, answer.FailureItems, CeilingPageBytes, 2, 0);
                Exactly(wide);

                //◆ A caller that supplies a page allowance an eighth of that ceiling still reaches the end. Each
                //◆ call charges one source ask of new ground, so walking the failure-free sample tail takes several
                //◆ rounds that carry no item at all. Those are end-of-pair discovery, not a stall: each advanced the
                //◆ position it was given, which is what the loop below refuses to let pass unchecked.
                List<string> narrow = Pages(review, course, original, answer.FailureItems, SmallPageBytes, 16, 1);
                Exactly(narrow);

                //◆ Read-only authority over the volume it just read: no path, length or content digest changed.
                Assert.Equal<string>(durable, course.Bytes());
                Assert.Equal(recorded, course.OwnedByteLength());

                //◆ Every owner of this consumer is joined and answers for its own custody.
                foreach (IReviewRetirement retirement in review.Retirements)
                    Assert.Equal(ReaderCloseStatus.Retired,
                        retirement.Retire(course.Cut(), CancellationToken.None).Status);
            });
        }

        //◆ A global boundary cause and its footage, through the real Record, the real reader and the real pure
        //◆ assessment: only a window actually recording that cause's own lifecycle identity completes it, another
        //◆ event's reference leaves it Missing, and a lost-reply retry of the identical append keeps the original
        //◆ reference rather than dropping the relation back to unestablished.
        //◇ Proof scope is the accepted-facts relationship end to end. No frame was captured and no byte was
        //◇ natively qualified here, so this certifies attribution and propagation, never real video.
        [Fact]
        public void Reads_CompletesAGlobalBoundaryCauseOnlyThroughItsOwnRecordedWindowReference()
        {
            //◆ The deadline's own footage, referenced by its own already-owned identity: a genuine causal match,
            //◆ so this execution's promised video is actually covered and the whole answer may complete.
            new ReadSelectionRecordCourse("causal-matched").Run(course =>
            {
                CoverageItem video = BoundaryVideo(course, Cause, false, out EvidenceCompleteness overall);
                Assert.Equal(1, video.Expected);
                Assert.Equal(1, video.Present);
                Assert.Equal(0, video.Unknown);
                Assert.Equal(CoverageStanding.Complete, video.Standing);
                Assert.Equal(EvidenceCompleteness.Complete, overall);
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

            //◆ The same shape with the window recording a different event's reference. That window still counts on
            //◆ its own, but it may not cover this deadline, whose own footage is honestly Missing.
            new ReadSelectionRecordCourse("causal-mismatched").Run(course =>
            {
                CoverageItem video = BoundaryVideo(course, "lc-another-boundary", false, out EvidenceCompleteness overall);
                Assert.Equal(2, video.Expected);
                Assert.Equal(1, video.Present);
                Assert.Equal(1, video.Missing);
                Assert.Equal(CoverageStanding.Missing, video.Standing);
                Assert.Equal(EvidenceCompleteness.Degraded, overall);
            });

            //◆ A producer whose first reply was lost retries the identical append. The record converges and the
            //◆ read still establishes the same match: had the retry dropped or blanked the reference, this would
            //◆ answer Unknown instead of Complete.
            new ReadSelectionRecordCourse("causal-retried").Run(course =>
            {
                CoverageItem video = BoundaryVideo(course, Cause, true, out EvidenceCompleteness overall);
                Assert.Equal(CoverageStanding.Complete, video.Standing);
                Assert.Equal(EvidenceCompleteness.Complete, overall);
            });
        }

        //◆ The operational tail a finalized record exists to produce is appended PAST the stable boundary, so a
        //◆ reader bound only to that boundary reports publication owed for ever. One real execution, read through
        //◆ the public box three times: finalized with no tail, then after the local report, then after the
        //◆ configured one. The publication facts and the readiness reason must actually change, while the stable
        //◆ selection and the rows page a continuation binds must not move at all.
        //◇ The rows projection returns no publication fact of any kind, which is exactly why its continuation may
        //◇ ignore an operational append: that is asserted here rather than assumed.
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
                //◆ One recorded ending, and the terminal it proposes: the basis a finalization must name.
                Committed("lifecycle " + Cause, facts.Commands.RecordLifecycle(course.BoundaryCause(Cause),
                    course.Ending(Cause), course.Cut(), CancellationToken.None));
                //◆ A second recorded ending, proposing no terminal of its own. Two legal timeline rows are what
                //◆ let the small page bound below actually hand back a continuation, so the stable-paging
                //◆ guarantee is exercised rather than skipped for want of a second row.
                Committed("lifecycle " + SecondCause, facts.Commands.RecordLifecycle(
                    course.BoundaryCause(SecondCause), null, course.Cut(), CancellationToken.None));
                Committed("sample", facts.Capture.RecordSample(course.Sample(1), course.Cut(),
                    CancellationToken.None));
                //◆ The sealed Evidence extent, taken from the record's own answer: the finalization below must
                //◆ name this exact prefix, so it is never restated as a literal here.
                //◇ The closure promises nothing, because this execution recorded a resource series and no window.
                //◇ Record refuses a closure naming any identity its own course never appended, so naming a window
                //◇ here to make the seal succeed would be stating a promise this execution never made.
                FactWriteAnswer capture = facts.Capture.CloseCapture(course.ClosureNamingNothing("cc-tail"),
                    course.Cut(), CancellationToken.None);
                Committed("close capture", capture);
                Committed("close recording", facts.Commands.CloseRecording(
                    course.RecordingClosed("rc-tail", Cause), course.Cut(), CancellationToken.None));
                //◆ The handover, naming the Evidence extent just sealed. With it accepted, every duty except the
                //◆ publication acknowledgement is satisfied, which is what makes the receiving branch below
                //◆ actually turn on that one unknown rather than on some other outstanding work.
                Committed("bind handoff", facts.Commands.BindHandoff(
                    course.Handover("ho-tail", Cause, capture.Prefix), course.Cut(), CancellationToken.None));

                FactWriteAnswer finalized = facts.Work.Finalize(
                    course.Finalized("fin-tail", Cause, capture.Prefix), course.Cut(), CancellationToken.None);
                Committed("finalize", finalized);

                //◆ Finalized, no operational tail yet. The stable boundary is also the current prefix here, so
                //◆ this read is the before state every later comparison is measured against.
                ReviewReadsOffer review = course.Reviews(facts.Read);
                ReviewAnswer owedAnswer = Overview(review, course);
                Assert.Null(owedAnswer.Overview.LocalPublication);
                Assert.Null(owedAnswer.Overview.ConfiguredPublication);
                Assert.Contains(PendingWorkReason.PublishOwed, owedAnswer.Readiness.Pending);
                ReviewSource stable = owedAnswer.Overview.Source;
                Assert.True(stable.Final, "a finalized record selected a nonfinal source");
                //◆ The operational bound is stated even when it has nothing extra to reach, so a consumer never
                //◆ has to infer which prefix the publication facts came from.
                Assert.NotNull(stable.OperationalCommands);
                Assert.Equal(stable.Commands.End, stable.OperationalCommands.End);

                //◆ One deliberately small page over a legal multi-row execution, so this read MUST hand back a
                //◆ continuation. That continuation is established here, before any operational append exists, so
                //◆ the guarantee below is exercised unconditionally rather than skipped when none was minted.
                //◇ A one-item bound over two lifecycle rows truncates on the FIRST row's own derived trigger
                //◇  (a recorded Deadline always yields one), before this fold ever reaches a stream's own End.
                //◇  Neither stream's own fold completes within this one call, so the law at Build() -- requiring
                //◇  a stream's OWN completed fold before exposing any of its rows -- honestly answers Partial
                //◇  with no exposed Timeline row yet, never Found. That is the real, lawful answer; this case
                //◇  does not force Found and does not hand-build the cursor it then asserts non-null.
                ReviewSlice owedRows = review.Review.ReadReview(course.RowsPage(1, null), CancellationToken.None);
                Assert.True(owedRows.Status == ReviewStatus.Partial,
                    "the public rows read answered " + owedRows.Status + "/" + owedRows.Fault);
                Assert.NotNull(owedRows.After);
                //◆ The rows projection carries no publication fact at all, in any of its five groups. That is the
                //◆ whole reason an operational append cannot invalidate a rows continuation. The exact Timeline
                //◆ length this one call honestly exposes is captured, not guessed, and is the baseline the
                //◆ post-tail comparison below must reproduce byte for byte.
                int owedTimeline = owedRows.Timeline.IsDefault ? 0 : owedRows.Timeline.Length;
                string pretailToken = owedRows.After;
                ReviewSlice owedSecond = review.Review.ReadReview(course.RowsPage(1, pretailToken),
                    CancellationToken.None);
                Assert.True(owedSecond.Status == ReviewStatus.Partial,
                    "the pre-tail continuation answered " + owedSecond.Status + "/" + owedSecond.Fault);
                int owedSecondTimeline = owedSecond.Timeline.IsDefault ? 0 : owedSecond.Timeline.Length;

                //◆ The local report, appended after the finalized frame exactly as the record requires.
                Committed("publish local", facts.Work.RecordPublication(
                    course.Published("pub-local", PublicationScope.Local, finalized.Prefix, capture.Prefix,
                        PublicationStanding.Verified), course.Cut(), CancellationToken.None));

                ReviewAnswer localAnswer = Overview(review, course);
                Assert.NotNull(localAnswer.Overview.LocalPublication);
                Assert.Equal(PublicationStanding.Verified, localAnswer.Overview.LocalPublication.Standing);
                //◆ The readiness reason this tail answers is gone, and it went away because the fact was read,
                //◆ not because the reason was dropped: the remaining owed reasons are untouched.
                Assert.DoesNotContain(PendingWorkReason.PublishOwed, localAnswer.Readiness.Pending);
                //◆ The stable selection has not moved, and the operational bound now reaches past it.
                Assert.Equal(stable.Commands.End, localAnswer.Overview.Source.Commands.End);
                Assert.Equal(stable.Commands.LastSequence, localAnswer.Overview.Source.Commands.LastSequence);
                Assert.True(localAnswer.Overview.Source.OperationalCommands.End > stable.Commands.End,
                    "the operational bound did not reach past the stable boundary after a publication append");

                //◆ The configured report, the second and last row of this tail.
                Committed("publish configured", facts.Work.RecordPublication(
                    course.Published("pub-configured", PublicationScope.Configured, finalized.Prefix,
                        capture.Prefix, PublicationStanding.Verified), course.Cut(), CancellationToken.None));

                ReviewAnswer bothAnswer = Overview(review, course);
                Assert.NotNull(bothAnswer.Overview.ConfiguredPublication);
                Assert.Equal(PublicationStanding.Verified, bothAnswer.Overview.ConfiguredPublication.Standing);
                Assert.Equal(PublicationStanding.Verified, bothAnswer.Overview.LocalPublication.Standing);
                Assert.DoesNotContain(PendingWorkReason.PublishOwed, bothAnswer.Readiness.Pending);
                Assert.Equal(stable.Commands.End, bothAnswer.Overview.Source.Commands.End);

                //◆ The same small page over a source whose operational tail has grown twice: the identical page
                //◆ and the identical continuation, because not one of those appended rows is a rows-view fact.
                ReviewSlice tailRows = review.Review.ReadReview(course.RowsPage(1, null), CancellationToken.None);
                Assert.True(tailRows.Status == owedRows.Status,
                    "the public rows read answered " + tailRows.Status + "/" + tailRows.Fault);
                Assert.Equal(owedTimeline, tailRows.Timeline.IsDefault ? 0 : tailRows.Timeline.Length);
                Assert.Equal(pretailToken, tailRows.After);
                Assert.Equal(stable.Commands.End, tailRows.Source.Commands.End);

                //◆ The continuation minted BEFORE the tail existed, replayed after it: accepted, and delivering
                //◆ the same page it delivered then. This is the promise a reader holding a page token depends on,
                //◆ and it is asserted unconditionally because the token above is already established nonnull.
                ReviewSlice resumed = review.Review.ReadReview(course.RowsPage(1, pretailToken),
                    CancellationToken.None);
                Assert.True(resumed.Status == owedSecond.Status,
                    "a continuation minted before the operational tail answered " + resumed.Status
                        + "/" + resumed.Fault);
                Assert.Equal(owedSecondTimeline, resumed.Timeline.IsDefault ? 0 : resumed.Timeline.Length);
                Assert.Equal(stable.Commands.End, resumed.Source.Commands.End);

                //◆ The receiving side. The stable finalized pair is copied, byte for byte, to a different
                //◆ physical root. The copy is taken from the FINALIZED prefix, so it carries no operational tail
                //◆ -- which is exactly the published namespace's own shape, sealed at the boundary before the
                //◆ origin reports anything about publishing it.
                StorageRoot stage = course.OwnedPublicationStage();
                SourceRead copied = facts.Work.CopyStablePrefixes(finalized.Prefix, capture.Prefix, stage,
                    course.Cut(), CancellationToken.None);
                Assert.True(copied != null && copied.Status == RecordReadStatus.Read,
                    "the stable pair copy answered " + (copied == null ? "no result"
                        : copied.Status + "/" + copied.Fault));

                //◆ A receiving reader at that root, binding the ORIGINAL execution identity, with no access to
                //◆ the origin's own tail. Its data is genuinely there and genuinely readable.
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

                //◆ And the one thing it cannot know: whether the origin ever acknowledged publication. The copy
                //◆ holds no publication fact, so that acceptance is UNESTABLISHED -- never a promise that this
                //◆ copy still owes publishing work, and never a fabricated Verified.
                Assert.Null(received.Overview.LocalPublication);
                Assert.Null(received.Overview.ConfiguredPublication);
                Assert.Equal(ReadinessKind.Unavailable, received.Readiness.Kind);
                Assert.Equal(ReadinessUnavailable.AcceptanceUnknown, received.Readiness.Unavailable);
                Assert.DoesNotContain(PendingWorkReason.PublishOwed, received.Readiness.Pending);
                Assert.NotEqual(ReadinessKind.Published, received.Readiness.Kind);
            });
        }


        //◆ One public overview read, established or named: a case comparing two of these must fail on the read
        //◆ that did not establish rather than on a null dereference below it.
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

        //◆ One real execution: a frozen video promise for the timeout class, one recorded deadline owning no
        //◆ command, one boundary window carrying the supplied reference, capture closed over it, an accepted
        //◆ completed encode and one resource sample. Read back through the public review box only.
        private static CoverageItem BoundaryVideo(ReadSelectionRecordCourse course, string windowReference,
            bool retryTheWindow, out EvidenceCompleteness overall, bool hasFootage = true)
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

            WindowFact window = course.BoundaryWindow(BoundaryWindowId, TriggerClass.ExecutionTimeout, windowReference, hasFootage);
            Committed("window", facts.Capture.RecordWindow(window, course.Cut(), CancellationToken.None));
            //◆ The exact same canonical fact appended again, as a producer that never saw its own reply must. The
            //◆ record converges on the row it already holds and says so: Existing, never a second Committed row.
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
            //◆ The resource promise every run owes is independently covered, so the video item is the only thing
            //◆ the overall answer below can be turning on.
            CoverageItem resources = null;
            foreach (CoverageItem item in answer.Overview.Completeness.Items)
                if (item.Source == EvidenceSourceKind.ResourceSeries) resources = item;
            Assert.NotNull(resources);
            Assert.Equal(CoverageStanding.Complete, resources.Standing);
            return video;
        }

        //◆ Feed every continuation back until the read reports none, collecting each page's failure identities. The
        //◆ page bound and the stall check are this case's own: a token that repeats, a page that neither advances nor
        //◆ ends, or a course that does not terminate inside its bound fails here before any total is compared.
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
                //◆ The selected source and copy root never move: every page binds the exact prefixes the overview
                //◆ reported, so no page can float forward onto newer bytes.
                Same(original, next.Source);
                Assert.True(next.Items.Length <= 64, "a page returned more items than it was allowed");
                int before = collected.Count;
                for (int i = 0; i < next.Items.Length; i++)
                    collected.Add(next.Items[i].Command.AdmissionId);
                //◆ A round that carried nothing is lawful only as one that advanced or ended the pair.
                if (collected.Count == before)
                {
                    emptyRounds++;
                    Assert.NotEqual(token, next.After);
                }
                //◆ A total is stated only by a page that reached the end of the pair; the last one must.
                if (next.Total != null) total = next.Total;
                pages++;
                token = next.After;
            }
            Assert.Equal((long)Failures, total);
            Assert.True(emptyRounds >= minimumEmptyRounds, "the course took " + emptyRounds
                + " empty rounds at a " + pageBytes + " byte allowance, expected at least " + minimumEmptyRounds);
            return collected;
        }

        //◆ Every recorded failure exactly once, by its own recorded admission identity. A duplicate, a missing one or
        //◆ an invented one all fail here; order across pages is source order, so the comparison is on the set.
        private static void Exactly(List<string> collected)
        {
            Assert.Equal(Failures, collected.Count);
            collected.Sort(StringComparer.Ordinal);
            for (int i = 0; i < collected.Count; i++)
                Assert.Equal("adm-" + (i + 1).ToString("D2", CultureInfo.InvariantCulture), collected[i]);
        }

        //◆ The exact fixed pair, field by field, as the overview first reported it.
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

        //◆ A canonical retry of an already accepted fact is not a second append: the record recognizes the exact
        //◆ row it already holds and answers Existing, which is the actual evidence the original was retained. A
        //◆ Committed here would mean a duplicate row, and a Conflict that the retry was not canonical, so this
        //◆ oracle names the one convergent answer rather than accepting either.
        private static void Converged(string operation, FactWriteAnswer write)
        {
            Assert.True(write != null && write.Status == FactWriteStatus.Existing,
                operation + " answered " + (write == null ? "no result" : write.Status + "/" + write.Fault)
                    + " instead of converging on the row it already held");
        }

        //◆ Same expectation as before, with the operation and the record's own answer named: one of several
        //◆ committed writes failing must say which it was and what the record actually answered.
        private static void Committed(string operation, FactWriteAnswer write)
        {
            Assert.True(write != null && write.Status == FactWriteStatus.Committed,
                operation + " answered " + (write == null ? "no result" : write.Status + "/" + write.Fault));
        }

        //◆ What the read must still hold: two distinct typed selections over identical raw text, and observations
        //◆ that are actually zero rather than unknown or invented. The two admissions and two results are timeline
        //◆ rows; the activation row belongs to the overview and is not one.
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

            //◆ Both typed selections survived, each as its own kind, over raw fields that are still equal.
            Assert.NotNull(text);
            Assert.NotNull(control);
            Assert.Equal(BrowserReadKind.TextContent, text.Kind);
            Assert.Equal(BrowserReadKind.ControlValue, control.Kind);
            Assert.Equal("Id", text.KeyColumn);
            Assert.Equal("row-7", text.RowKey);
            Assert.Equal(text.KeyColumn, control.KeyColumn);
            Assert.Equal(text.RowKey, control.RowKey);
            //◆ Column order is part of the authored selection, not a set.
            Assert.Equal<string>(new[] { "Id", "Name", "Total" }, text.Columns);
            Assert.Equal<string>(text.Columns, control.Columns);

            //◆ Zero observations are established empty, not unknown and not fabricated.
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
