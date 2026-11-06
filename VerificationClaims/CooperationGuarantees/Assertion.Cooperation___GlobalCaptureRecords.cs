//◆ Declares a global boundary cause's reference survives the actual producer, the durable v2 Record and Review.
//◆ Best-known arts: public-box composition; end-to-end attribution proof; controlled external ports.
//◇ Minimal sufficiency: the real Capture box plus the real Record and Review boxes; no fabricated video job.
using System;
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
    //◆ Proof scope: this case composes the real public CaptureBox over controlled local stand-ins for the
    //◆  ports Capture receives from elsewhere (the browser frame stream, host observation, owned-process read
    //◆  and JPEG framing), so no browser, sampler or native media qualification is claimed. The pool, the
    //◆  resource series state, the pure window rules, the actual Capture lifecycle and the actual durable
    //◆  Record and Review boxes are all real.
    //◆ The real resource series arms a real background timer at its own frozen cadence; this scenario does
    //◆  not claim it cannot wake before StopCaptureSources runs, only that its own local host/owned-process
    //◆  stand-ins answer a legitimate wake truthfully (an honest Unavailable/null reading, never a fabricated
    //◆  one), so this case's own video-item assertions below are unaffected whichever way that race lands.
    //◇ Capture's own pending-state, protocol and pure-rule units already have their own proofs; this case
    //◇ proves only that the public CaptureBox wires them to one real producer whose appended reference a
    //◇ fresh public Review composition, reading durable bytes after a close, still retains.
    public sealed class GlobalCaptureRecordsCooperationTest
    {
        [Fact]
        public void RecordExecutionBoundary_ThroughTheActualCaptureBoxPersistsAndIsRetainedByReview()
        {
            //◆ The recorded cause and the window's own reference are the SAME identity: the one established
            //◆  link for footage belonging to no command. The actual producer's own window claims this single
            //◆  recorded cause, so it counts once as expected and pending until its video work settles.
            CoverageItem matched = RunScenario("global-capture-matched", "lc-global-coop-matched",
                "lc-global-coop-matched", out _, out _);
            Assert.Equal(1, matched.Expected);
            Assert.Equal(0, matched.Present);
            Assert.Equal(0, matched.Missing);
            Assert.Equal(1, matched.Pending);
            Assert.Equal(CoverageStanding.Pending, matched.Standing);

            //◆ The SAME shape, except the actual producer's own window references a DIFFERENT recorded cause:
            //◆  the recorded one stays its own absent footage (never borrowed by class or time) and the
            //◆  window naming the other event counts separately. Had the real Record/Review path dropped or
            //◆  blanked the window's own reference, both legs would read identically; they do not.
            CoverageItem foreign = RunScenario("global-capture-foreign", "lc-global-coop-recorded",
                "lc-global-coop-elsewhere", out EvidenceCompleteness foreignOverall, out _);
            Assert.Equal(2, foreign.Expected);
            Assert.Equal(0, foreign.Present);
            Assert.Equal(1, foreign.Missing);
            Assert.Equal(1, foreign.Pending);
            Assert.Equal(CoverageStanding.Missing, foreign.Standing);
            Assert.Equal(EvidenceCompleteness.Degraded, foreignOverall);

            //◆ The honest differentiation this scope can make without processing: the actual causal match
            //◆  changes the expected count (1 against 2) and the missing count (0 against 1), because only a
            //◆  reader that actually matched the window's durable reference to its cause folds them into one.
            //◆  A completed-video verdict (Missing turning Complete) needs an actual qualified job output,
            //◆  which this scope never fakes and leaves an explicitly separate, still-owed proof.
            Assert.NotEqual(matched.Expected, foreign.Expected);
            Assert.NotEqual(matched.Missing, foreign.Missing);
        }

        [Fact]
        public void RetireCapture_PersistsTheDisclosureWhenTheRealRecordRefusesTheOriginalGap()
        {
            RunScenario("global-capture-gap-conflict", "lc-global-gap-conflict", "lc-global-gap-conflict",
                out _, out _, true);
        }

        //◆ One real execution: a frozen video promise for the timeout class, one recorded lifecycle cause, the
        //◆  real public CaptureBox over controlled outside ports, the actual producer's StopCaptureSources then
        //◆  RecordExecutionBoundary then RetireCapture (Lifecycle's own documented ordering, with a FRESH cut
        //◆  for the boundary rather than the already-spent execution cut), then the real public Review over
        //◆  the closed, durable record. Capture's own sources are always retired, even on a failed assertion,
        //◆  so no owned timer or folder is left behind.
        //◆ unconfirmed: the exact FrameLoss shape the native provider emits for a capture attachment it
        //◆  could not establish, relayed through the existing frame-stream seam so that everything after it -
        //◆  the real capture producer's own gap mapping, the real record's bytes and the public review read - is
        //◆  the real thing. A live browser reaching this join in one process stays owed and separate.
        //◆ degradationTriggers: how many EvidenceDegradation triggers this execution's own public review
        //◆  derived, so a scenario can be compared with itself. It is the trigger a gap raises or does not, which
        //◆  is a different fact from the aggregate completeness this scenario's other mandatory evidence decides.
        private static CoverageItem RunScenario(string caseName, string recordedCauseIdentity,
            string producedCauseIdentity, out EvidenceCompleteness overall, out int degradationTriggers,
            bool conflict = false, FrameLoss unconfirmed = null)
        {
            int triggers = 0;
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
                FrameLoss loss = unconfirmed;
                if (conflict)
                {
                    var conflictingGap = new GapFact(gapId, "BrowserFrames", GapKind.Withdrawn,
                        "different content", null, null, null, null, c.Observed(2000L));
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
                    //◆ Lifecycle's own documented caller obligation for a deadline: the nonblocking stop
                    //◆  first, then this boundary, then retirement.
                    CaptureAnswer stopped = offer.Control.StopCaptureSources(cutoff);
                    Assert.Equal(CaptureStanding.StopRequested, stopped.Standing);

                    //◆ A fresh recording cut, never the execution cut StartCapture already spent.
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
                    //◆ A failed assertion above must not leave this execution's own real sources (its sample
                    //◆  timer, its pool) unretired: best-effort retirement here, swallowing its own failure so
                    //◆  the real primary assertion failure above still travels unobscured.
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

                //◆ Close before reading, so the review reads durable v2 bytes rather than a live writer's tail.
                RecordCloseAnswer closed = facts.Control.Close(c.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed, "the Commands stream was not closed: " + closed.Fault);
                Assert.True(closed.EvidenceClosed, "the Evidence stream was not closed: " + closed.Fault);

                ReviewReadsOffer review = c.Reviews(facts.Read);
                ReviewAnswer answer = review.Review.OpenReview(new OpenReviewRequest(c.Binding, c.Cut()),
                    CancellationToken.None);
                Assert.True(answer != null && answer.Status == ReviewStatus.Found,
                    "the public overview answered " + (answer == null ? "no result"
                        : answer.Status + "/" + answer.Fault + ": " + answer.Reason));
                //◆ one public slice read for every arm: its gaps are what a reviewer sees, and its triggers
                //◆  are counted here so a scenario can be compared against itself.
                ReviewSlice rows = c.Reviews(c.Records().Read).Review.ReadReview(c.Rows(), CancellationToken.None);
                Assert.Equal(ReviewStatus.Found, rows.Status);
                //◆ established before either is read: a default array is an unestablished answer, and reading
                //◆  it as no gaps or no triggers would turn unknown into zero.
                Assert.False(rows.Gaps.IsDefault, "the public slice established no gap array");
                Assert.False(rows.Triggers.IsDefault, "the public slice established no trigger array");
                foreach (TriggerFact trigger in rows.Triggers)
                    if (trigger.Class == TriggerClass.EvidenceDegradation) triggers++;
                //◆ only the conflict arm records a browser-frames gap of its own, and the report-bearing arm's
                //◆  is this report's, so the two arms of the comparison below differ by exactly that one gap.
                if (!conflict && unconfirmed == null)
                    Assert.DoesNotContain(rows.Gaps, item => item.Source == "BrowserFrames");
                if (conflict)
                {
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
                if (unconfirmed != null)
                {
                    //◆ the public read: that report's own typed reason survived the real producer's gap
                    //◆  mapping and the real record's bytes, and is what a reviewer sees. Unknown count and
                    //◆  source keep it Unknown rather than Missing, and the extent says its source extent is
                    //◆  unestablished - no lost frame and no missing interval is claimed anywhere.
                    GapFact frames = Assert.Single(rows.Gaps, item => item.Identity == gapId);
                    Assert.Equal("the Provider stage reported Provider, StartUnconfirmed", frames.Reason);
                    Assert.Equal(GapKind.Unknown, frames.Kind);
                    Assert.Equal("BrowserFrames", frames.Source);
                    //◆ the attribution this case needs, and it holds whatever this scenario's own trigger
                    //◆  total happens to be: EVERY browser-frames gap present is this report's and is Unknown,
                    //◆  which is exactly the kind that elects no evidence-degradation trigger - only Missing,
                    //◆  Unavailable and Truncated do. So no trigger here can be attributable to it.
                    Assert.All(rows.Gaps, item => Assert.True(item.Source != "BrowserFrames" || item.Kind == GapKind.Unknown,
                        "a browser-frames gap of kind " + item.Kind + " would elect an evidence-degradation trigger: " + item.Reason));
                }
                overallAnswer = answer.Overview.Completeness.Completeness;
                foreach (CoverageItem item in answer.Overview.Completeness.Items)
                    if (item.Source == EvidenceSourceKind.FailureVideo) video = item;
                Assert.NotNull(video);
                Assert.Equal(TriggerClass.ExecutionTimeout, video.TriggerClass);
                //◆ Qualified-media acceptance is explicitly owed, not exercised: no QualifiedArtifact and no
                //◆  JobProgress were ever recorded, so a Complete standing here would be a fabricated claim.
                Assert.Equal(0, video.Present);
            });
            overall = overallAnswer;
            degradationTriggers = triggers;
            return video;
        }

        //◆ The provider's own unconfirmed-start report, carried to the public review by the real capture
        //◆  producer and the real record: its TYPED reason is what survives as the gap's own reason, which the
        //◆  omitted provider stage text never could. The gap stays Unknown because its count and source are
        //◆  unknown, so no lost frame, missing interval or automation failure is created by it, and this
        //◆  execution's own video coverage is unaffected by its presence.
        //◆ Seam, stated rather than implied: the report is relayed at the existing frame-stream seam with the
        //◆  exact shape the native provider emits, which that provider's own unit proves it emits. Everything
        //◆  after that seam here is real; a live browser reaching this join in one process stays owed.
        [Fact]
        public void FrameLossGap_KeepsTheUnconfirmedStartReason_ThroughTheActualCaptureBoxAndReview()
        {
            var unconfirmed = new FrameLoss(FrameLossStage.Provider, FrameLossGroup.Ordinary,
                FrameLossReason.Provider | FrameLossReason.StartUnconfirmed, 0L, false, 1, 1, 0L, false,
                null, null, null, null, 0);

            //◆ The SAME scenario twice - same promise, same recorded cause, same ordering - differing only
            //◆  in whether that one report was relayed. Each course owns its own record root, so the case names
            //◆  differ and nothing else does. The aggregate is not this report's to move: the always-present
            //◆  REQUIRED resource-series item carries it here, because a closed capture with zero samples is
            //◆  Missing, and that alone makes the overall Degraded in both arms. A BrowserFrames gap cannot
            //◆  reach that item at all, since its gap fold is filtered by source kind. So the baseline arm is
            //◆  the only honest expectation, and this case requires the report to have moved it nowhere rather
            //◆  than naming an enum value in advance.
            CoverageItem baseline = RunScenario("global-capture-reason-baseline", "lc-global-coop-reason",
                "lc-global-coop-reason", out EvidenceCompleteness baselineOverall, out int baselineTriggers);
            CoverageItem reported = RunScenario("global-capture-reason-unconfirmed", "lc-global-coop-reason",
                "lc-global-coop-reason", out EvidenceCompleteness reportedOverall, out int reportedTriggers,
                false, unconfirmed);

            //◆ the promised video is untouched in every count and standing, so this report neither supplies
            //◆  nor withdraws footage.
            Assert.Equal(baseline.Expected, reported.Expected);
            Assert.Equal(baseline.Present, reported.Present);
            Assert.Equal(baseline.Missing, reported.Missing);
            Assert.Equal(baseline.Pending, reported.Pending);
            Assert.Equal(baseline.Standing, reported.Standing);
            Assert.Equal(1, reported.Expected);
            Assert.Equal(0, reported.Present);
            Assert.Equal(CoverageStanding.Pending, reported.Standing);

            //◆ and no evidence-degradation trigger is attributable to it: the arms differ by exactly that one
            //◆  gap, every browser-frames gap in the report-bearing arm is Unknown, and Unknown elects no such
            //◆  trigger - so the counts must match. That trigger is a different fact from the aggregate
            //◆  completeness below, which this scenario's other mandatory evidence decides either way.
            //◇ No absolute total is pinned here, deliberately: this scenario's local host stand-in answers
            //◇  every machine reading Unavailable, and the real series arms a real timer, so one wake before the
            //◇  stop composes an Unavailable series gap - which DOES elect a trigger. This case's own header
            //◇  states that wake is unclaimed either way, so a pinned zero would red on that race instead of on
            //◇  this report. The attribution above is what the requirement needs and it holds in both outcomes.
            Assert.Equal(baselineTriggers, reportedTriggers);
            Assert.Equal(baselineOverall, reportedOverall);
        }

        //◆ Same expectation as the existing read-selection coverage: the operation and the record's own answer
        //◆  named, so one of several committed writes failing says which it was.
        private static void Committed(string operation, FactWriteAnswer write)
        {
            Assert.True(write != null && write.Status == FactWriteStatus.Committed,
                operation + " answered " + (write == null ? "no result" : write.Status + "/" + write.Fault));
        }
    }
}
