//◆ Scope: Checks durable attribution from real Capture through Record to public Review.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.Tests.TestFacilities.Controls_FileOplocks;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.CooperationGuarantees
{
    //◆ Scope:
    //◆   Covers:     Real Capture, frame pool, resource-series state, window rules, Record and Review, with
    //◆               controlled external frame, host, process and framing ports.
    //◆   Excludes:   A native browser, native resource measurements and qualified media.
    public sealed class GlobalCaptureRecordsCooperationTest
    {
        [Fact]
        public void RecordExecutionBoundary_ThroughTheActualCaptureBoxPersistsAndIsRetainedByReview()
        {
            //◆ BoundInference:
            //◆   From:       A window naming the same recorded global cause.
            //◆   Warrants:   The cause and window count once, pending video work.
            CoverageItem matched = RunScenario("global-capture-matched", "lc-global-coop-matched",
                "lc-global-coop-matched", out _);
            Assert.Equal(1, matched.Expected);
            Assert.Equal(0, matched.Present);
            Assert.Equal(0, matched.Missing);
            Assert.Equal(1, matched.Pending);
            Assert.Equal(CoverageStanding.Pending, matched.Standing);

            //◆ BoundInference:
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

            //◆ BoundInference:
            //◆   From:       Matched and mismatched references reread through public Review.
            //◆   Warrants:   The expected count changes from one to two and the missing count from zero to one.
            //◆   LeavesOpen: Whether a completed job produced qualified media.
            Assert.NotEqual(matched.Expected, foreign.Expected);
            Assert.NotEqual(matched.Missing, foreign.Missing);
        }

        [Fact]
        public void RetireCapture_PersistsTheDisclosureWhenTheRealRecordRefusesTheOriginalGap()
        {
            RunScenario("global-capture-gap-conflict", "lc-global-gap-conflict", "lc-global-gap-conflict",
                out _, true);
        }

        //◆ Scope:
        //◆   Covers:     Real native lazy-open cancellation, Capture's original window and cut, durable membership
        //◆               and actual Evidence writer release.
        //◆   Excludes:   Cancellation inside Record's subsequent scan, frame bytes and qualified video.
        [Fact]
        public void RecordExecutionBoundary_KeepsTheOriginalWindowAndCut_WhenRealLazyEvidenceAcquisitionIsCancelled()
        {
            var clock = new UndeliveredTimerClock();
            new ReadSelectionRecordCourse("capture-cancelled-acquisition", clock).Run(c =>
            {
                ExecutionFactsOffer author = c.Records();
                Assert.Equal(RecordOpenStatus.Opened, c.Open(author).Status);
                ActivationSnapshot activation = c.Activation(c.VideoObligation(TriggerClass.ExecutionTimeout));
                Committed("activate", author.Commands.Activate(activation, c.Cut(), CancellationToken.None));
                Committed("seed Evidence", author.Capture.RecordSample(c.Sample(1), c.Cut(),
                    CancellationToken.None));
                RecordCloseAnswer authorClosed = author.Control.Close(c.Cut(), CancellationToken.None);
                Assert.True(authorClosed.CommandsClosed && authorClosed.EvidenceClosed);
                Assert.Equal(RecordFault.None, authorClosed.Fault);
                string evidencePath = Assert.Single(Directory.GetFiles(c.RootPath, "evidence.mrf",
                    SearchOption.AllDirectories));
                byte[] before = File.ReadAllBytes(evidencePath);

                ExecutionFactsOffer facts = c.Records();
                RecordOpenAnswer opened = c.Open(facts);
                Assert.Equal(RecordOpenStatus.Opened, opened.Status);
                Assert.Null(opened.Evidence);
                LifecycleFact cause = c.BoundaryCause("deadline-cancelled-acquisition");
                TerminalProposal proposal = facts.Outcome.Propose(new OutcomeFacts(
                    new CommandOutcomeSummary(0, false, 0), null, null, null, 0L,
                    activation.Settings.SoftFailureMaximum), null, cause).Terminal;
                FactWriteAnswer ending = facts.Commands.RecordLifecycle(cause, proposal, c.Cut(),
                    CancellationToken.None);
                Committed("deadline", ending);
                Assert.NotNull(ending.Terminal);

                var observed = new ObservedWindowWrites(facts.Capture);
                CaptureOffer capture = CaptureBox.Create(new CaptureOptions(c.Root, clock), observed,
                    new LocalFrameStreamControl(), new LocalHostObservation(), new LocalOwnedProcessRead(),
                    new FailLoudJpegFramingRules());
                ObservationTime cutoff = c.Observed(80000000L);
                c.OwnCapture(capture.Control, ending.Terminal, cutoff);
                Assert.Equal(CaptureStanding.Started,
                    capture.Control.StartCapture(activation, c.Cut(), c.Cut(), CancellationToken.None).Standing);
                Assert.Equal(CaptureStanding.StopRequested, capture.Control.StopCaptureSources(cutoff).Standing);
                MonotonicCut originalCut = c.Cut();
                Task<CaptureAnswer> pending = null;
                Exception primary = null;
                var cleanup = new List<Exception>();
                FileOpenOplock hold = null;
                using (var withdrawn = new CancellationTokenSource())
                {
                    try
                    {
                        hold = FileOpenOplock.Open(evidencePath);
                        pending = Task.Factory.StartNew(() => capture.Control.RecordExecutionBoundary(cause,
                            originalCut, withdrawn.Token), TaskCreationOptions.LongRunning);
                        Assert.True(hold.WaitBreak(TimeSpan.FromSeconds(10)), "no native Evidence open broke the oplock");
                        Assert.False(pending.IsCompleted, "the held Evidence acquisition already returned");
                        withdrawn.Cancel();
                    }
                    catch (Exception failure) { primary = failure; }
                    //◆ Duty:
                    //◆   Actor:      The case.
                    //◆   Do:         Release the held native open and join its caller before any producer cleanup,
                    //◆               preserving a failed observation and any cleanup failure together.
                    try { if (hold != null) hold.Close(); }
                    catch (Exception failure) { cleanup.Add(failure); }
                    try
                    {
                        if (pending != null && !pending.Wait(TimeSpan.FromSeconds(120)))
                            throw new InvalidOperationException("the released Evidence acquisition did not join");
                    }
                    catch (Exception failure) { cleanup.Add(failure); }
                }
                if (cleanup.Count != 0)
                {
                    if (primary != null) cleanup.Insert(0, primary);
                    throw new AggregateException("held Evidence acquisition did not finish cleanly", cleanup);
                }
                if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();

                FactWriteAnswer cancelled = Assert.Single(observed.Answers);
                Assert.Equal(FactWriteStatus.Cancelled, cancelled.Status);
                Assert.Equal(RecordFault.None, cancelled.Fault);
                Assert.Equal(CaptureStanding.Owed, pending.Result.Standing);
                Assert.Equal(RecordFault.Unestablished, pending.Result.Fault);
                Assert.Equal(before, File.ReadAllBytes(evidencePath));
                Assert.False(facts.Capture.IsEvidenceEndUnestablished());
                WindowFact original = Assert.Single(observed.Windows);
                Assert.Equal(cause.Identity, original.LifecycleFactIdentity);
                AssertObservation(cause.Observed, original.Mark);
                Assert.Empty(original.Frames);
                Assert.NotEmpty(original.Missing);

                //◆ Invariant:    This explicit advance distinguishes the retirement cut from the still-live original;
                //◆               no clock-read ordinal or timer delivery selects the cancellation boundary.
                clock.Advance(TimeSpan.FromSeconds(1));
                MonotonicCut retirementCut = c.Cut();
                Assert.NotEqual(originalCut.EntryTimestamp, retirementCut.EntryTimestamp);
                Assert.False(originalCut.Lapsed(clock.GetElapsedTime(originalCut.EntryTimestamp)));
                CaptureAnswer retired = capture.Control.RetireCapture(ending.Terminal, cutoff, retirementCut,
                    CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                Assert.Equal(RecordFault.None, retired.Fault);
                Assert.Equal(2, observed.Windows.Count);
                AssertWindow(original, observed.Windows[1]);
                Assert.All(observed.Cuts, cut =>
                {
                    Assert.Equal(originalCut.EntryTimestamp, cut.EntryTimestamp);
                    Assert.Equal(originalCut.Bound, cut.Bound);
                });
                Assert.Equal(FactWriteStatus.Committed, observed.Answers[1].Status);
                Assert.Equal(RecordFault.None, observed.Answers[1].Fault);
                Assert.Equal(original.WindowId, Assert.Single(retired.Closure.WindowIds));
                RecordCloseAnswer closed = facts.Control.Close(c.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);
                Assert.Equal(RecordFault.None, closed.Fault);

                SourceRead source = facts.Read.ReadSources(c.Root, c.Binding, c.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, source.Status);
                RecordReadStatus reading = facts.Read.OpenEvidence(c.Root, source.Evidence,
                    out IEvidenceFactReader reader, out RecordFault readFault, out ReaderCloseAnswer openingClose,
                    c.Cut(), CancellationToken.None);
                EvidencePage page = null;
                EvidencePage end = null;
                ReaderCloseAnswer readerClosed = null;
                Exception readFailure = null;
                Exception readerCleanup = null;
                try
                {
                    if (reading == RecordReadStatus.Read)
                    {
                        page = reader.ReadNext(32, source.Evidence.End, c.Cut(), CancellationToken.None);
                        end = reader.ReadNext(32, source.Evidence.End, c.Cut(), CancellationToken.None);
                    }
                }
                catch (Exception failure) { readFailure = failure; }
                try
                {
                    if (reader != null)
                    {
                        readerClosed = reader.Close(c.Cut(), CancellationToken.None);
                        if (readerClosed == null || readerClosed.Status != ReaderCloseStatus.Retired)
                            throw new InvalidOperationException("the Evidence reader did not retire");
                    }
                }
                catch (Exception failure)
                { readerCleanup = failure; }
                if (readFailure != null && readerCleanup != null)
                    throw new AggregateException("Evidence read and reader cleanup failed", readFailure, readerCleanup);
                if (readerCleanup != null) ExceptionDispatchInfo.Capture(readerCleanup).Throw();
                if (readFailure != null) ExceptionDispatchInfo.Capture(readFailure).Throw();
                Assert.Equal(RecordReadStatus.Read, reading);
                Assert.Equal(RecordFault.None, readFault);
                Assert.Equal(ReaderCloseStatus.Retired, openingClose.Status);
                Assert.Equal(ReaderCloseStatus.Retired, readerClosed.Status);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Equal(RecordReadStatus.End, end.Status);
                WindowFact persisted = Assert.Single(page.Facts.Where(row => row.Window != null)
                    .Select(row => row.Window));
                AssertWindow(original, persisted);
                CaptureClosure persistedClosure = Assert.Single(page.Facts.Where(row => row.CaptureClosed != null)
                    .Select(row => row.CaptureClosed));
                Assert.Equal(retired.Closure.Identity, persistedClosure.Identity);
                Assert.Equal(original.WindowId, Assert.Single(persistedClosure.WindowIds));
                AssertObservation(cutoff, persistedClosure.SourceCutoff);

                ReviewReadsOffer review = c.Reviews(facts.Read);
                ReviewSlice rows = review.Review.ReadReview(c.Rows(), CancellationToken.None);
                Assert.Equal(ReviewStatus.Found, rows.Status);
                Assert.DoesNotContain(rows.Gaps, gap => gap.WindowId == original.WindowId
                    || gap.Kind == GapKind.Unknown);
                ReviewAnswer overview = review.Review.OpenReview(new OpenReviewRequest(c.Binding, c.Cut()),
                    CancellationToken.None);
                Assert.Equal(ReviewStatus.Found, overview.Status);
                CoverageItem video = Assert.Single(overview.Overview.Completeness.Items,
                    item => item.Source == EvidenceSourceKind.FailureVideo);
                Assert.Equal(1, video.Expected);
                Assert.Equal(0, video.Present);
                Assert.Equal(0, video.Missing);
                Assert.Equal(1, video.Pending);

                //◆ BoundInference:
                //◆   From:       A separate recovery course actually acquiring both writer streams.
                //◆   Warrants:   Neither the cancelled open nor the later owner left Evidence exclusion held.
                //◆   LeavesOpen: Whether cancellation inside a scan has the same release course.
                ExecutionFactsOffer contender = c.Records();
                Assert.Equal(RecordOpenStatus.Opened, contender.Control.Open(c.Binding, RecordOpenPurpose.Recovery,
                    c.Cut(), CancellationToken.None).Status);
                Assert.Equal(RecordOpenStatus.Opened, contender.Work.EstablishExistingEvidence(c.Cut(),
                    CancellationToken.None, out RecordFault acquiredFault));
                Assert.Equal(RecordFault.None, acquiredFault);
                RecordCloseAnswer contenderClosed = contender.Control.Close(c.Cut(), CancellationToken.None);
                Assert.True(contenderClosed.CommandsClosed && contenderClosed.EvidenceClosed);
                Assert.Equal(RecordFault.None, contenderClosed.Fault);
            });
        }

        private static void AssertWindow(WindowFact expected, WindowFact actual)
        {
            Assert.Null(actual.Command);
            Assert.Equal(expected.WindowId, actual.WindowId);
            Assert.Equal(expected.LifecycleFactIdentity, actual.LifecycleFactIdentity);
            Assert.Equal(expected.TriggerClass, actual.TriggerClass);
            Assert.Equal(expected.ProfileDigest, actual.ProfileDigest);
            Assert.Equal(expected.Obligation.Source, actual.Obligation.Source);
            Assert.Equal(expected.Obligation.Requirement, actual.Obligation.Requirement);
            Assert.Equal(expected.Obligation.TriggerClass, actual.Obligation.TriggerClass);
            Assert.Equal(expected.Clamped, actual.Clamped);
            AssertObservation(expected.From, actual.From);
            AssertObservation(expected.To, actual.To);
            AssertObservation(expected.Mark, actual.Mark);
            Assert.Empty(actual.Frames);
            Assert.Equal(expected.Missing.Length, actual.Missing.Length);
            for (int at = 0; at < expected.Missing.Length; at++)
            {
                AssertObservation(expected.Missing[at].From, actual.Missing[at].From);
                AssertObservation(expected.Missing[at].To, actual.Missing[at].To);
                Assert.Equal(expected.Missing[at].Reason, actual.Missing[at].Reason);
            }
        }

        private static void AssertObservation(ObservationTime expected, ObservationTime actual)
        {
            Assert.NotNull(actual);
            Assert.Equal(expected.ClockDomain, actual.ClockDomain);
            Assert.Equal(expected.SourceKnown, actual.SourceKnown);
            Assert.Equal(expected.SourceTick, actual.SourceTick);
            Assert.Equal(expected.ReceiptTick, actual.ReceiptTick);
            Assert.Equal(expected.UtcDisposition, actual.UtcDisposition);
            Assert.Equal(expected.UtcBefore, actual.UtcBefore);
            Assert.Equal(expected.UtcAfter, actual.UtcAfter);
            Assert.Equal(expected.Shape, actual.Shape);
            Assert.Equal(expected.Precision, actual.Precision);
        }

        //◆ Scope: Observes actual public Capture writes without replacing a result, exception or Record operation.
        private sealed class ObservedWindowWrites : IRecordCapture
        {
            private readonly IRecordCapture _record;
            internal readonly List<WindowFact> Windows = new List<WindowFact>();
            internal readonly List<MonotonicCut> Cuts = new List<MonotonicCut>();
            internal readonly List<FactWriteAnswer> Answers = new List<FactWriteAnswer>();
            internal ObservedWindowWrites(IRecordCapture record) { _record = record; }
            public bool IsEvidenceEndUnestablished() { return _record.IsEvidenceEndUnestablished(); }
            public FactWriteAnswer RecordWindow(WindowFact window, MonotonicCut cut, CancellationToken cancellation)
            {
                Windows.Add(window);
                Cuts.Add(cut);
                FactWriteAnswer answer = _record.RecordWindow(window, cut, cancellation);
                Answers.Add(answer);
                return answer;
            }
            public FactWriteAnswer RecordStill(StillFact still, MonotonicCut cut, CancellationToken cancellation)
            { return _record.RecordStill(still, cut, cancellation); }
            public FactWriteAnswer RecordSample(ResourceSample sample, MonotonicCut cut, CancellationToken cancellation)
            { return _record.RecordSample(sample, cut, cancellation); }
            public FactWriteAnswer RecordGap(GapFact gap, MonotonicCut cut, CancellationToken cancellation)
            { return _record.RecordGap(gap, cut, cancellation); }
            public FactWriteAnswer RecordSessionDiagnostics(UnassignedDiagnostics diagnostics, MonotonicCut cut,
                CancellationToken cancellation)
            { return _record.RecordSessionDiagnostics(diagnostics, cut, cancellation); }
            public FactWriteAnswer CloseCapture(CaptureClosure closure, MonotonicCut cut, CancellationToken cancellation)
            { return _record.CloseCapture(closure, cut, cancellation); }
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

                ObservationTime cutoff = c.Observed(80000000L);
                TerminalSnapshot terminal = new TerminalSnapshot("term-" + caseName, TerminalOutcome.Failed,
                    0L, 1L, c.Observed(81000000L), new TerminalBasis(BasisKind.Lifecycle, recordedCause.Identity));
                c.OwnCapture(offer.Control, terminal, cutoff);
                MonotonicCut executionCut = c.Cut();
                CaptureAnswer started = offer.Control.StartCapture(activation, executionCut, c.Cut(),
                    CancellationToken.None);
                Assert.True(started != null && started.Standing == CaptureStanding.Started,
                    "the actual producer's StartCapture answered " + (started == null ? "no result"
                        : started.Standing + "/" + started.Fault));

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

                //◆ Precondition: Close Commands and Evidence before Review reads the durable pair.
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
