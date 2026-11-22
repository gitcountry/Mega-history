//◆ Scope: Prove policy-End cause ordering and honest footage applicability over real Record.
using System;
using System.Linq;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Xunit;

namespace Mega.Tests.CooperationGuarantees
{
    //◆ Scope:
    //◆   Covers:     Real Record, outcome, Capture, frame pool, readiness and public Review with controlled sources.
    //◆   Excludes:   Native denial, Live's prefilter, frame pixels, encoding and a published video. Pending is pending.
    public sealed class ResponsePolicyEvidenceCooperationTest
    {
        [Fact]
        public void FailedPolicyEnd_RecordsItsOwnBlockingWindow_AndReopenedReviewCountsItPending()
        {
            Scenario(ObservedEffect.Failed, true, FrameControlStatus.Started, (capture, overview, rows) =>
            {
                Assert.Equal(CaptureStanding.Recorded, capture.Standing);
                CoverageItem video = Video(overview);
                Assert.Equal(1, video.Expected);
                Assert.Equal(1, video.Pending);
                Assert.Equal(0, video.Missing);
                Assert.Equal(0, video.Present);
                TriggerFact trigger = Assert.Single(rows.Triggers);
                Assert.Equal(TriggerClass.BlockingFailure, trigger.Class);
                Assert.Equal("policy-end", trigger.LifecycleIdentity);
                Assert.Equal(TerminalOutcome.Failed, overview.Overview.Terminal.Outcome);
                FailureItem cause = Assert.Single(overview.FailureItems.Items);
                Assert.Equal("response-policy-fault", cause.Kind);
                Assert.Equal("policy-end", cause.LifecycleIdentity);
                Assert.Null(cause.Command);
                Assert.Equal("A response-profile request was denied in session policy-session.", cause.Reason);
                var original = Assert.Single(rows.Timeline, row => row.Lifecycle != null
                    && row.Lifecycle.Identity == "policy-end").Lifecycle.Observed;
                Assert.Equal(original.ClockDomain, cause.Observed.ClockDomain);
                Assert.Equal(original.ReceiptTick, cause.Observed.ReceiptTick);
            });
        }

        [Fact]
        public void FailedPolicyEnd_WithUnavailableFramesStaysMissing_AndNoVideoPolicyIsExplicitlyExcluded()
        {
            Scenario(ObservedEffect.Failed, true, FrameControlStatus.Refused, (capture, overview, rows) =>
            {
                Assert.Equal(CaptureStanding.Degraded, capture.Standing);
                CoverageItem video = Video(overview);
                Assert.Equal(1, video.Expected);
                Assert.Equal(1, video.Missing);
                Assert.Equal(0, video.Present);
                Assert.Equal(CoverageStanding.Missing, video.Standing);
                Assert.Equal("policy-end", Assert.Single(rows.Triggers).LifecycleIdentity);
            });
            Scenario(ObservedEffect.Failed, false, FrameControlStatus.Started, (capture, overview, rows) =>
            {
                Assert.Equal(CaptureStanding.Started, capture.Standing);
                Assert.Contains(TriggerClass.BlockingFailure, overview.Overview.Completeness.FailureVideoPolicyExclusions);
                Assert.Equal("policy-end", Assert.Single(rows.Triggers).LifecycleIdentity);
            });
        }

        [Fact]
        public void HealthyAndUnknownPolicyEnd_DoNotInventAFootageTrigger_AndKeepTheirActualOutcomes()
        {
            foreach (ObservedEffect effect in new[] { ObservedEffect.None, ObservedEffect.Unknown })
                Scenario(effect, true, FrameControlStatus.Started, (capture, overview, rows) =>
                {
                    Assert.Equal(CaptureStanding.Refused, capture.Standing);
                    Assert.Empty(rows.Triggers);
                    Assert.Empty(overview.FailureItems.Items);
                    Assert.DoesNotContain(overview.Overview.Completeness.Items,
                        item => item.Source == EvidenceSourceKind.FailureVideo
                            && item.TriggerClass == TriggerClass.BlockingFailure);
                    Assert.Equal(effect == ObservedEffect.None ? TerminalOutcome.Succeeded : TerminalOutcome.Interrupted,
                        overview.Overview.Terminal.Outcome);
                    Assert.Contains(rows.Timeline, row => row.Lifecycle != null && row.Lifecycle.Identity == "policy-end");
                });
        }

        //◆ Scope: The omitted window arranges a retained Record shape, not a simulated failed Capture append.
        [Fact]
        public void MissingEndWindow_DoesNotBorrowAnUncertainRowsOwnWindow_AndBothReferencesCountIndependently()
        {
            foreach (bool omitEnd in new[] { false, true })
                Scenario(ObservedEffect.Failed, true, FrameControlStatus.Started, (capture, overview, rows) =>
                {
                    if (omitEnd) Assert.Null(capture);
                    else Assert.Equal(CaptureStanding.Recorded, capture.Standing);
                    CoverageItem video = Video(overview);
                    Assert.Equal(2, video.Expected);
                    Assert.Equal(omitEnd ? 1 : 0, video.Missing);
                    Assert.Equal(omitEnd ? 1 : 2, video.Pending);
                    Assert.Equal(0, video.Unknown);
                    Assert.Equal("policy-end", Assert.Single(rows.Triggers).LifecycleIdentity);
                    Assert.Contains(rows.Timeline, row => row.Command != null
                        && row.Command.Admission.Reference.AdmissionId == "uncertain-row"
                        && row.Command.Stage == CommandStage.Uncertain);
                }, uncertainRow: true, omitEndWindow: omitEnd);
        }

        private static CoverageItem Video(ReviewAnswer review)
        { return Assert.Single(review.Overview.Completeness.Items, item => item.Source == EvidenceSourceKind.FailureVideo
            && item.TriggerClass == TriggerClass.BlockingFailure); }

        [Fact]
        public void FailedPolicyEnd_ExplainsItsCauseAfterAnEarlierFailedRow_WithoutNeedingDiagnosticText()
        {
            Scenario(ObservedEffect.Failed, false, FrameControlStatus.Started, (capture, overview, rows) =>
            {
                Assert.Equal(2, overview.FailureItems.Total);
                Assert.Equal(2, overview.FailureItems.Items.Length);
                FailureItem prior = overview.FailureItems.Items[0];
                Assert.Equal("command-failed", prior.Kind);
                Assert.Equal("failed-row", prior.Command.AdmissionId);
                Assert.Null(prior.LifecycleIdentity);
                FailureItem cause = overview.FailureItems.Items[1];
                Assert.Equal("response-policy-fault", cause.Kind);
                Assert.Equal("policy-end", cause.LifecycleIdentity);
                Assert.Null(cause.Command);
                Assert.DoesNotContain(rows.Timeline, row => row.Diagnostics != null);
            }, failedRow: true);
        }

        private static void Scenario(ObservedEffect effect, bool requireVideo, FrameControlStatus sourceAnswer,
            Action<CaptureAnswer, ReviewAnswer, ReviewSlice> check, bool uncertainRow = false, bool omitEndWindow = false,
            bool failedRow = false)
        {
            new ReadSelectionRecordCourse("policy-end-evidence").Run(c =>
            {
                ExecutionFactsOffer record = c.Records();
                Assert.Equal(RecordOpenStatus.Opened, c.Open(record).Status);
                ActivationSnapshot activation = requireVideo
                    ? c.Activation(c.VideoObligation(TriggerClass.BlockingFailure)) : c.Activation();
                Assert.Equal(FactWriteStatus.Committed,
                    record.Commands.Activate(activation, c.Cut(), CancellationToken.None).Status);
                var stream = new OfferingFrameStream { StartAnswer = sourceAnswer };
                CaptureOffer capture = CaptureBox.Create(new CaptureOptions(c.Root, c.Clock), record.Capture,
                    stream, new LocalHostObservation(), new LocalOwnedProcessRead(), new FailLoudJpegFramingRules());
                var observed = c.Observed(220000000L);
                c.OwnCapture(capture.Control, null, observed);
                CaptureAnswer started = capture.Control.StartCapture(activation, c.Cut(), c.Cut(), CancellationToken.None);
                Assert.True(started.Standing == CaptureStanding.Started || started.Standing == CaptureStanding.Degraded);
                if (uncertainRow)
                {
                    CommandAdmission seed = c.Admission("uncertain-row", 1, BrowserReadKind.TextContent);
                    var row = new CommandAdmission(seed.Reference, seed.Meaning, EffectiveClassification.Blocking,
                        seed.Started, seed.Revision);
                    Assert.Equal(FactWriteStatus.Committed,
                        record.Commands.Admit(row, c.Cut(), CancellationToken.None).Write.Status);
                    Assert.Equal(FactWriteStatus.Committed, record.Commands.RecordUncertainty(row.Reference, null,
                        UncertaintyKind.CompletionUnobserved, c.FailedRead(1).Observations, ContinuationKind.Continue,
                        0, null, c.Cut(), CancellationToken.None).Write.Status);
                    Assert.Equal(CaptureStanding.Protected, capture.Control.RecordCommandBoundary(row.Reference,
                        BoundaryPhase.Start, null, false, c.Observed(150000000L), c.Cut(), CancellationToken.None).Standing);
                    Assert.Equal(CaptureStanding.Recorded, capture.Control.RecordCommandBoundary(row.Reference,
                        BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, false, c.Observed(170000000L), c.Cut(),
                        CancellationToken.None).Standing);
                }
                if (failedRow)
                {
                    CommandAdmission row = c.Admission("failed-row", 1, BrowserReadKind.TextContent);
                    Assert.Equal(FactWriteStatus.Committed,
                        record.Commands.Admit(row, c.Cut(), CancellationToken.None).Write.Status);
                    Assert.Equal(FactWriteStatus.Committed, record.Commands.RecordResult(row.Reference, null,
                        c.FailedRead(1), ContinuationKind.Continue, 1, null, c.Cut(), CancellationToken.None).Write.Status);
                }
                var cause = new LifecycleFact("policy-end", LifecycleFactKind.NormalEnd, BoundaryKind.None,
                    BoundaryObservationKind.None, effect, TerminalDeliveryStanding.None, null, activation.Host, null,
                    observed, observed, observed, OwnClosureScope.Execution, null,
                    effect == ObservedEffect.Failed ? new ObservedSession("policy-session", 1) : null, 0);
                TerminalProposal proposed = record.Outcome.Propose(new OutcomeFacts(
                    new CommandOutcomeSummary(failedRow ? 1 : 0, failedRow, uncertainRow ? 1 : 0), null, null, null,
                    uncertainRow || failedRow ? 1 : 0,
                    activation.Settings.SoftFailureMaximum), null, cause).Terminal;
                FactWriteAnswer written = record.Commands.RecordLifecycle(cause, proposed, c.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, written.Status);
                SourceRead source = record.Read.ReadSources(c.Root, c.Binding, c.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, source.Status);
                Assert.NotNull(written.Terminal);
                c.CompleteCaptureOwnership(capture.Control, written.Terminal, observed);
                Assert.Equal(CaptureStanding.StopRequested, capture.Control.StopCaptureSources(observed).Standing);
                CaptureAnswer recorded = omitEndWindow ? null
                    : capture.Control.RecordExecutionBoundary(cause, c.Cut(), CancellationToken.None);
                CaptureAnswer retired = capture.Control.RetireCapture(written.Terminal, observed, c.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                RecordCloseAnswer closed = record.Control.Close(c.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);
                ReviewReadsOffer review = c.Reviews(c.Records().Read);
                ReviewAnswer overview = review.Review.OpenReview(new OpenReviewRequest(c.Binding, c.Cut()), CancellationToken.None);
                Assert.Equal(ReviewStatus.Found, overview.Status);
                ReviewSlice rows = review.Review.ReadReview(c.Rows(), CancellationToken.None);
                Assert.Equal(ReviewStatus.Found, rows.Status);
                check(recorded, overview, rows);
            });
        }
    }
}
