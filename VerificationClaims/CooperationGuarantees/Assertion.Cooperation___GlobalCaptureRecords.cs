//◆ Scope:        Checks durable attribution from real Capture through Record to public Review.
//◆ Best-known arts: public-box composition; end-to-end attribution proof; controlled external ports.
//◇ Minimal sufficiency: the real Capture box plus the real Record and Review boxes; no fabricated video job.
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Xunit;

namespace Mega.Tests.CooperationGuarantees
{
    //◆ Scope:
    //◆   Owns:       Exercises real Capture, frame pool, resource-series state and window rules, with real Record and
    //◆               Review.
    //◆   Excludes:   Controls external frame, host, process and framing ports. No native browser, resource measurement
    //◆               or qualified media is claimed.
    public sealed class GlobalCaptureRecordsCooperationTest
    {
        [Fact]
        public void RecordExecutionBoundary_ThroughTheActualCaptureBoxPersistsAndIsRetainedByReview()
        {
            //◆ Meaning:
            //◆   From:       A window naming the same recorded global cause.
            //◆   Warrants:   The cause and window count once, pending video work.
            CoverageItem matched = RunScenario("global-capture-matched", "lc-global-coop-matched",
                "lc-global-coop-matched", out _);
            Assert.Equal(1, matched.Expected);
            Assert.Equal(0, matched.Present);
            Assert.Equal(0, matched.Missing);
            Assert.Equal(1, matched.Pending);
            Assert.Equal(CoverageStanding.Pending, matched.Standing);

            //◆ Meaning:
            //◆   From:       A window naming a different cause.
            //◆   Warrants:   The original cause stays missing and the other window counts separately.
            CoverageItem foreign = RunScenario("global-capture-foreign", "lc-global-coop-recorded",
                "lc-global-coop-elsewhere", out EvidenceCompleteness foreignOverall);
            Assert.Equal(2, foreign.Expected);
            Assert.Equal(0, foreign.Present);
            Assert.Equal(1, foreign.Missing);
            Assert.Equal(1, foreign.Pending);
            Assert.Equal(CoverageStanding.Missing, foreign.Standing);
            Assert.Equal(EvidenceCompleteness.Degraded, foreignOverall);

            //◆ Meaning:
            //◆   From:       Matched and mismatched references reread through public Review.
            //◆   Warrants:   The expected count changes from one to two and the missing count from zero to one.
            //◆   Excludes:   A qualified-media verdict needs a separate completed-job witness.
            Assert.NotEqual(matched.Expected, foreign.Expected);
            Assert.NotEqual(matched.Missing, foreign.Missing);
        }

        [Fact]
        public void RetireCapture_PersistsTheDisclosureWhenTheRealRecordRefusesTheOriginalGap()
        {
            RunScenario("global-capture-gap-conflict", "lc-global-gap-conflict", "lc-global-gap-conflict",
                out _, true);
        }

        private static CoverageItem RunScenario(string caseName, string recordedCauseIdentity,
            string producedCauseIdentity, out EvidenceCompleteness overall, bool conflict = false)
        {
            var course = new ReadSelectionRecordCourse(caseName);
            CoverageItem video = null;
            EvidenceCompleteness overallAnswer = EvidenceCompleteness.Owed;
            course.Run(c =>
            {
                ExecutionFactsOffer facts = c.Records();
                RecordOpenAnswer opened = c.Open(facts);
                Assert.True(opened != null && opened.Status == RecordOpenStatus.Opened,
                    "the public course open answered " + (opened == null ? "no result"
                        : opened.Status + "/" + opened.Fault));
                ActivationSnapshot activation = c.Activation(c.VideoObligation(TriggerClass.ExecutionTimeout));
                Committed("activate", facts.Commands.Activate(activation, c.Cut(), CancellationToken.None));

                LifecycleFact recordedCause = c.BoundaryCause(recordedCauseIdentity);
                Committed("lifecycle " + recordedCauseIdentity, facts.Commands.RecordLifecycle(recordedCause,
                    null, c.Cut(), CancellationToken.None));
                LifecycleFact producedCause = producedCauseIdentity == recordedCauseIdentity
                    ? recordedCause : c.BoundaryCause(producedCauseIdentity);

                const string gapId = "gap-frames-Provider-Ordinary";
                FrameLoss loss = null;
                if (conflict)
                {
                    var conflictingGap = new GapFact(gapId, "BrowserFrames", EvidenceSourceKind.BrowserFrames,
                        GapKind.Withdrawn, "different content", null, null, null, null, c.Observed(2000L));
                    Committed("conflicting gap", facts.Capture.RecordGap(conflictingGap, c.Cut(), CancellationToken.None));
                    loss = new FrameLoss(FrameLossStage.Provider, FrameLossGroup.Ordinary, FrameLossReason.Provider,
                        1L, true, 1, 0, 1L, true, c.Observed(3000L), c.Observed(4000L), null, null, 0);
                }
                CaptureOptions options = new CaptureOptions(c.Root, c.Clock);
                CaptureOffer offer = CaptureBox.Create(options, facts.Capture, new LocalFrameStreamControl(loss),
                    new LocalHostObservation(), new LocalOwnedProcessRead(),
                    new FailLoudJpegFramingRules());

                MonotonicCut executionCut = c.Cut();
                CaptureAnswer started = offer.Control.StartCapture(activation, executionCut, c.Cut(),
                    CancellationToken.None);
                Assert.True(started != null && started.Standing == CaptureStanding.Started,
                    "the actual producer's StartCapture answered " + (started == null ? "no result"
                        : started.Standing + "/" + started.Fault));

                bool retired = false;
                try
                {
                    ObservationTime cutoff = c.Observed(80000000L);
                    //◆ Duty:
                    //◆   Actor:      The lifecycle caller
                    //◆   Do:         Request nonblocking stop, record the boundary, then retire Capture.
                    CaptureAnswer stopped = offer.Control.StopCaptureSources(cutoff);
                    Assert.Equal(CaptureStanding.StopRequested, stopped.Standing);

                    //◆ Precondition: Use a fresh boundary-recording cut after the execution cut is spent.
                    CaptureAnswer boundary = offer.Control.RecordExecutionBoundary(producedCause, c.Cut(),
                        CancellationToken.None);
                    Assert.True(boundary != null && boundary.Standing == CaptureStanding.Recorded,
                        "the actual producer's RecordExecutionBoundary answered " + (boundary == null
                            ? "no result" : boundary.Standing + "/" + boundary.Fault));

                    TerminalSnapshot terminal = new TerminalSnapshot("term-" + caseName, TerminalOutcome.Failed,
                        0L, 1L, c.Observed(81000000L), new TerminalBasis(BasisKind.Lifecycle, recordedCause.Identity));
                    CaptureAnswer closedCapture = offer.Control.RetireCapture(terminal, cutoff, c.Cut(),
                        CancellationToken.None);
                    Assert.True(closedCapture != null && closedCapture.Standing == CaptureStanding.Retired,
                        "the actual producer's RetireCapture answered " + (closedCapture == null ? "no result"
                            : closedCapture.Standing + "/" + closedCapture.Fault));
                    if (conflict)
                    {
                        Assert.DoesNotContain(gapId, closedCapture.Closure.GapIds);
                        Assert.Contains("capture-gap-disclosure:" + gapId, closedCapture.Closure.GapIds);
                    }
                    retired = true;
                }
                finally
                {
                    //◆ Duty:
                    //◆   Actor:      The case
                    //◆   Do:         Attempt source retirement on assertion failure without obscuring the original
                    //◆               failure.
                    if (!retired)
                    {
                        try { offer.Control.StopCaptureSources(c.Observed(89999999L)); } catch { }
                        try
                        {
                            TerminalSnapshot cleanupTerminal = new TerminalSnapshot("term-cleanup-" + caseName,
                                TerminalOutcome.Failed, 0L, 1L, c.Observed(89999998L),
                                new TerminalBasis(BasisKind.Lifecycle, "cleanup"));
                            offer.Control.RetireCapture(cleanupTerminal, c.Observed(89999999L), c.Cut(),
                                CancellationToken.None);
                        }
                        catch { }
                    }
                }

                //◆ Precondition: Close the fresh V7 Commands and Evidence streams before Review reads the durable pair.
                RecordCloseAnswer closed = facts.Control.Close(c.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed, "the Commands stream was not closed: " + closed.Fault);
                Assert.True(closed.EvidenceClosed, "the Evidence stream was not closed: " + closed.Fault);

                ReviewReadsOffer review = c.Reviews(facts.Read);
                ReviewAnswer answer = review.Review.OpenReview(new OpenReviewRequest(c.Binding, c.Cut()),
                    CancellationToken.None);
                Assert.True(answer != null && answer.Status == ReviewStatus.Found,
                    "the public overview answered " + (answer == null ? "no result"
                        : answer.Status + "/" + answer.Fault + ": " + answer.Reason));
                if (conflict)
                {
                    ReviewSlice rows = c.Reviews(c.Records().Read).Review.ReadReview(c.Rows(), CancellationToken.None);
                    Assert.Equal(ReviewStatus.Found, rows.Status);
                    GapFact disclosed = Assert.Single(rows.Gaps, item => item.Identity == "capture-gap-disclosure:" + gapId);
                    Assert.Equal(GapKind.Missing, disclosed.Kind);
                    Assert.Equal("capture gap not recordable: Conflict/Invalid", disclosed.Reason);
                    Assert.Equal("BrowserFrames", disclosed.Source);
                    Assert.Equal(EvidenceSourceKind.FailureVideo, disclosed.Obligation.Source);
                    Assert.Equal(TriggerClass.ExecutionTimeout, disclosed.Obligation.TriggerClass);
                    Assert.NotNull(answer.FailureItems);
                    Assert.Single(answer.FailureItems.Items, item =>
                        item.Kind == "required-evidence-gap" && item.Reason == disclosed.Reason);
                }
                overallAnswer = answer.Overview.Completeness.Completeness;
                foreach (CoverageItem item in answer.Overview.Completeness.Items)
                    if (item.Source == EvidenceSourceKind.FailureVideo) video = item;
                Assert.NotNull(video);
                Assert.Equal(TriggerClass.ExecutionTimeout, video.TriggerClass);
                Assert.Equal(0, video.Present);
            });
            overall = overallAnswer;
            return video;
        }

        private static void Committed(string operation, FactWriteAnswer write)
        {
            Assert.True(write != null && write.Status == FactWriteStatus.Committed,
                operation + " answered " + (write == null ? "no result" : write.Status + "/" + write.Fault));
        }
    }
}
