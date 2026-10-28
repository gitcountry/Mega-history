// ◆ Unit cases for CaptureLifecycle's resource-series start over controlled neighbours: a failed series Start that a
//   later attempt starts is disclosed once by its late-start ResourceSeries gap, never twice or under a new id, stays
//   owed here until handed to submission (through retirement), and is never recorded for a series that never started.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;
using static Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle.LifecycleValues;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    // [Constraint] no media is requested (the terms hold only the per-run ResourceSeries obligation), so only the
    //   submission, the series and the read-only neighbours act; every collaborator answer is controlled.
    public sealed class CaptureSeriesStartUnitTest
    {
        private static readonly PolicyTerms SeriesOnly = Terms(Obligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null));
        private readonly MonotonicCut _executionCut = new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromMinutes(10));
        private readonly RecordingGapSubmission _submission = new RecordingGapSubmission();

        private CaptureLifecycle Lifecycle(ScriptedSeriesStart series)
        {
            return new CaptureLifecycle(null, null, null, null, _submission, series, new JoinedFrameStream(), new FrozenActivation(Activation(SeriesOnly)), new ValidAuthority(), "sample-root", TimeProvider.System);
        }

        private CaptureAnswer Start(CaptureLifecycle lifecycle, MonotonicCut? executionCut = null)
        {
            return lifecycle.StartCapture(new StartCaptureRequest(Grant, new OwnedScope("scope-life", OwnedScopeKind.Execution), executionCut ?? _executionCut, Cut()), CancellationToken.None);
        }

        private static RetireCaptureAnswer Retire(CaptureLifecycle lifecycle)
        {
            return lifecycle.RetireCapture(new RetireCaptureRequest(Grant, At(30), null, null, Cut()), CancellationToken.None);
        }

        private static MonotonicCut Cut() { return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30)); }

        // [Constraint] the late-start gap's declared identity, recomputed here: ValueDigest.Of([the execution id with
        //   ASCII letters lowered, "capture-series", "start-late"]).
        private static readonly string LateStartId = ValueDigest.Of(ImmutableArray.Create("exec-life-1", "capture-series", "start-late"));

        private ImmutableArray<KeyValuePair<ProducerRef, EvidenceGap>> LateStartCalls()
        {
            return ImmutableArray.CreateRange(_submission.Gaps.Where(g => g.Value.GapId == LateStartId));
        }

        // [Constraint] the series' first Start throws (its loop never ran), so StartCapture answers Degraded with no
        //   gap yet; the retried StartCapture starts it with the same held execution cut and hands one late-start gap
        //   to RecordGap under ResourceProducer: Degraded, of the per-run ResourceSeries obligation at its frozen
        //   requirement, stage series-start-late, its extent unestablished (From and To null, never an observed
        //   interval).
        [Fact]
        public void StartCapture_HandsOneLateStartGap_WhenTheSeriesStartsOnARetryAfterAFailedStart()
        {
            var series = new ScriptedSeriesStart(1);
            CaptureLifecycle lifecycle = Lifecycle(series);

            Assert.Equal(CaptureStatus.Degraded, Start(lifecycle).Status);
            Assert.Empty(_submission.Gaps);
            Start(lifecycle);

            Assert.Equal(2, series.Attempts);
            Assert.Equal(1, series.Started);
            Assert.Equal(series.AttemptCut(0).EntryTimestamp, series.AttemptCut(1).EntryTimestamp);
            Assert.Equal(_executionCut.EntryTimestamp, series.AttemptCut(1).EntryTimestamp);
            KeyValuePair<ProducerRef, EvidenceGap> handed = Assert.Single(_submission.Gaps);
            Assert.Equal(EvidenceSourceKind.ResourceSeries, handed.Key.Source);
            Assert.Equal(ExecutionId, handed.Key.ExecutionId);
            EvidenceGap gap = handed.Value;
            Assert.Equal(LateStartId, gap.GapId);
            Assert.Equal(GapKind.Degraded, gap.Kind);
            Assert.Equal("series-start-late", gap.Stage);
            Assert.Equal(EvidenceSourceKind.ResourceSeries, gap.Obligation.Source);
            Assert.Null(gap.Obligation.TriggerClass);
            Assert.Equal(EvidenceRequirement.Required, gap.Requirement);
            Assert.Null(gap.From);
            Assert.Null(gap.To);
        }

        // [Constraint] repeated failed attempts, then a start, then further StartCapture calls and retirement: the
        //   late-start gap is handed exactly once, with its one id.
        [Fact]
        public void StartCapture_NeverHandsTheLateStartGapAgain_WhenRetriedAfterItWasHanded()
        {
            var series = new ScriptedSeriesStart(3);
            CaptureLifecycle lifecycle = Lifecycle(series);

            for (int i = 0; i < 6; i++) Start(lifecycle);
            Retire(lifecycle);

            Assert.Equal(4, series.Attempts);
            Assert.Equal(1, series.Started);
            Assert.Equal(LateStartId, Assert.Single(_submission.Gaps).Value.GapId);
        }

        // [Constraint] a hand-off that throws leaves the gap owed by capture: each later StartCapture tries again with
        //   the same frozen gap, and retirement's delivery hands it on before Flush; once a call returns it is never
        //   handed again.
        [Fact]
        public void RetireCapture_HandsTheLateStartGapOnBeforeFlush_WhenEveryEarlierHandOffThrew()
        {
            var series = new ScriptedSeriesStart(1);
            CaptureLifecycle lifecycle = Lifecycle(series);
            _submission.ThrowOnRecordGap = 2;

            Start(lifecycle);
            Start(lifecycle);
            Start(lifecycle);
            Assert.Equal(2, LateStartCalls().Length);
            Assert.Equal(0, _submission.Flushes);
            Retire(lifecycle);
            Retire(lifecycle);

            ImmutableArray<KeyValuePair<ProducerRef, EvidenceGap>> calls = LateStartCalls();
            Assert.Equal(3, calls.Length);
            Assert.All(calls, c => Assert.Same(calls[0].Value, c.Value));
            Assert.True(_submission.Flushes >= 1);
        }

        // [Constraint] retirement's own hand-off can fail before submission owns the gap. No producer is fenced and
        //   no Flush runs until a later retirement hands over that same frozen gap; after hand-off, further
        //   retirements never submit it again. The controlled producer's uncertain fence remains owed separately.
        [Fact]
        public void RetireCapture_RetriesTheSameLateStartGapBeforeFencing_WhenRetirementsOwnHandOffThrew()
        {
            var series = new ScriptedSeriesStart(1);
            CaptureLifecycle lifecycle = Lifecycle(series);
            _submission.ThrowOnRecordGap = 3;

            Start(lifecycle);
            Start(lifecycle);
            Start(lifecycle);
            Assert.Equal(2, LateStartCalls().Length);

            RetireCaptureAnswer failed = Retire(lifecycle);
            Assert.Equal(RetireCaptureStatus.Owed, failed.Status);
            Assert.Equal(CaptureOwedStage.Producer, failed.Owed);
            Assert.Equal(3, LateStartCalls().Length);
            Assert.Equal(0, _submission.Flushes);
            Assert.Equal(0, _submission.Retirements);

            Retire(lifecycle);
            ImmutableArray<KeyValuePair<ProducerRef, EvidenceGap>> calls = LateStartCalls();
            Assert.Equal(4, calls.Length);
            Assert.All(calls, c => Assert.Same(calls[0].Value, c.Value));
            Assert.Equal(1, _submission.Flushes);
            Assert.Equal(1, _submission.Retirements);

            Retire(lifecycle);
            Assert.Equal(4, LateStartCalls().Length);
        }

        // [Constraint] definitive producer closure after a failed start resolves that step without claiming activity:
        //   no late-start gap is formed and no later call retries it. Producer fencing remains deliberately uncertain.
        [Fact]
        public void StartCapture_ResolvesClosedAdmissionWithoutALateStartGap_AndNeverRetriesThatStep()
        {
            var series = new ScriptedSeriesStart(1, SeriesStartAnswer.Closed);
            CaptureLifecycle lifecycle = Lifecycle(series);
            var original = new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.Zero);

            Assert.Equal(CaptureStatus.Degraded, Start(lifecycle, original).Status);
            CaptureAnswer closed = Start(lifecycle, original);
            Assert.Equal(CaptureStatus.Degraded, closed.Status);
            Assert.Equal("series-closed", closed.DegradedStage);
            Assert.Equal("series-closed", Start(lifecycle, original).DegradedStage);
            Retire(lifecycle);
            Assert.Equal(2, series.Attempts);
            Assert.Equal(0, series.Started);
            Assert.Empty(_submission.Gaps);
        }

        // [Constraint] an unestablished/in-flight answer is not closure or a failed-start fact. The later admitted
        //   answer makes healthy startup progress, and no missing-start gap is invented for a mere pending reply.
        [Fact]
        public void StartCapture_RetriesOwedAdmissionToStarted_WithoutInventingAFailedStartGap()
        {
            var series = new ScriptedSeriesStart(0, SeriesStartAnswer.Owed);
            CaptureLifecycle lifecycle = Lifecycle(series);
            Assert.Equal(CaptureStatus.Degraded, Start(lifecycle).Status);
            series.Answer = SeriesStartAnswer.Started;
            Assert.Equal(CaptureStatus.Started, Start(lifecycle).Status);
            Assert.Equal(CaptureStatus.Started, Start(lifecycle).Status);
            Assert.Equal(2, series.Attempts);
            Assert.Equal(1, series.Started);
            Assert.Empty(_submission.Gaps);
        }

        // [Constraint] activity was admitted but its successful return is still held while Stop latches cutoff. All
        //   other startup steps genuinely answer Done, so Degraded(cutoff) cannot be hidden by an unrelated owed step.
        [Fact]
        public void StartCapture_NeverPublishesStarted_WhenItsAdmittedSeriesReturnCrossesTheSourceCutoff()
        {
            var series = new ScriptedSeriesStart(0);
            series.HoldSuccessfulReturn();
            CaptureLifecycle lifecycle = Lifecycle(series);
            CaptureAnswer answer = null;
            Exception startFailure = null;
            var caller = new Thread(() =>
            {
                try { answer = Start(lifecycle); }
                catch (Exception failure) { startFailure = failure; }
            }) { IsBackground = true };
            caller.Start();
            bool held = false, joined = false;
            CaptureStopAnswer stopped = null;
            Exception stopFailure = null;
            try
            {
                held = series.AwaitHeldReturn();
                if (held) stopped = lifecycle.StopCaptureSources(new StopCaptureSourcesRequest(Binding, At(20)));
            }
            catch (Exception failure) { stopFailure = failure; }
            finally
            {
                series.ReleaseReturn();
                joined = caller.Join(TimeSpan.FromSeconds(30));
            }
            var failures = new List<Exception>();
            if (startFailure != null) failures.Add(startFailure);
            if (stopFailure != null) failures.Add(stopFailure);
            if (!joined) failures.Add(new TimeoutException("the held Start caller did not end"));
            if (failures.Count > 0) throw new AggregateException(failures);
            Assert.True(held, "the admitted series return was not held");
            Assert.Equal(CaptureStopStatus.Stopped, stopped.Status);
            Assert.Equal(CaptureStatus.Degraded, answer.Status);
            Assert.Equal("cutoff", answer.DegradedStage);
            Assert.Equal(CaptureStatus.Degraded, Start(lifecycle).Status);
            Assert.Equal(1, series.Started);
            Assert.Equal(1, series.Attempts);
            Retire(lifecycle);
        }

        // [Constraint] a Stop before any retry: the cutoff is latched, so no later attempt starts the series and no
        //   late-start gap is ever handed (the never-started series is the seal's SourceNeverStarted, not this gap).
        [Fact]
        public void StopCaptureSources_BeforeARetry_LeavesTheSeriesUnstarted_AndHandsNoLateStartGap()
        {
            var series = new ScriptedSeriesStart(1);
            CaptureLifecycle lifecycle = Lifecycle(series);

            Assert.Equal(CaptureStatus.Degraded, Start(lifecycle).Status);
            lifecycle.StopCaptureSources(new StopCaptureSourcesRequest(Binding, At(20)));
            Start(lifecycle);
            Retire(lifecycle);

            Assert.Equal(1, series.Attempts);
            Assert.Equal(0, series.Started);
            Assert.Empty(_submission.Gaps);
        }

        // [Constraint] the healthy neighbour: a series started by its first attempt never has a late-start gap.
        [Fact]
        public void StartCapture_HandsNoLateStartGap_WhenTheFirstSeriesStartSucceeds()
        {
            var series = new ScriptedSeriesStart(0);
            CaptureLifecycle lifecycle = Lifecycle(series);

            Start(lifecycle);
            Start(lifecycle);
            Retire(lifecycle);

            Assert.Equal(1, series.Attempts);
            Assert.Equal(1, series.Started);
            Assert.Empty(_submission.Gaps);
        }
    }
}
