//◆ Declares a global boundary cause's reference survives the actual producer, the durable v2 Record and Review.
//◆ Best-known arts: public-box composition; end-to-end attribution proof; controlled external ports.
//◇ Minimal sufficiency: the real Capture box plus the real Record and Review boxes; no fabricated video job.
using System;
using System.Threading;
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
            //◆  recorded cause, so expected and missing both count it exactly once.
            CoverageItem matched = RunScenario("global-capture-matched", "lc-global-coop-matched",
                "lc-global-coop-matched", out EvidenceCompleteness matchedOverall);
            Assert.Equal(1, matched.Expected);
            Assert.Equal(0, matched.Present);
            Assert.Equal(1, matched.Missing);
            Assert.Equal(CoverageStanding.Missing, matched.Standing);
            Assert.Equal(EvidenceCompleteness.Degraded, matchedOverall);

            //◆ The SAME shape, except the actual producer's own window references a DIFFERENT recorded cause:
            //◆  the recorded one stays its own absent footage (never borrowed by class or time) and the
            //◆  window naming the other event counts separately. Had the real Record/Review path dropped or
            //◆  blanked the window's own reference, both legs would read identically; they do not.
            CoverageItem foreign = RunScenario("global-capture-foreign", "lc-global-coop-recorded",
                "lc-global-coop-elsewhere", out EvidenceCompleteness foreignOverall);
            Assert.Equal(2, foreign.Expected);
            Assert.Equal(0, foreign.Present);
            Assert.Equal(2, foreign.Missing);
            Assert.Equal(CoverageStanding.Missing, foreign.Standing);
            Assert.Equal(EvidenceCompleteness.Degraded, foreignOverall);

            //◆ The honest differentiation this scope can make without processing: the actual causal match
            //◆  changes how many absent-footage events the read accounts for (1 against 2), because only a
            //◆  reader that actually matched the window's durable reference to its cause folds them into one.
            //◆  A completed-video verdict (Missing turning Complete) needs an actual qualified job output,
            //◆  which this scope never fakes and leaves an explicitly separate, still-owed proof.
            Assert.NotEqual(matched.Expected, foreign.Expected);
            Assert.NotEqual(matched.Missing, foreign.Missing);
        }

        //◆ One real execution: a frozen video promise for the timeout class, one recorded lifecycle cause, the
        //◆  real public CaptureBox over controlled outside ports, the actual producer's StopCaptureSources then
        //◆  RecordExecutionBoundary then RetireCapture (Lifecycle's own documented ordering, with a FRESH cut
        //◆  for the boundary rather than the already-spent execution cut), then the real public Review over
        //◆  the closed, durable record. Capture's own sources are always retired, even on a failed assertion,
        //◆  so no owned timer or folder is left behind.
        private static CoverageItem RunScenario(string caseName, string recordedCauseIdentity,
            string producedCauseIdentity, out EvidenceCompleteness overall)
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

                CaptureOptions options = new CaptureOptions(c.Root, c.Clock);
                CaptureOffer offer = CaptureBox.Create(options, facts.Capture, new LocalFrameStreamControl(),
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
            return video;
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
