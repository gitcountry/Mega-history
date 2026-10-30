//◆ Unit cases for the cadence sampling loop over controlled time, scripted host and owned-process readers and a
//◆  recording submission: schedule, missed-tick and missing-observation facts, cut bounds and the stop/join course.
using System;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    public sealed class CadenceSamplingLoopUnitTest : IDisposable
    {
        private static readonly TimeSpan Cadence = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(30);
        //◇ a joined loop returns from Dispose at once here (no held read); the bound only turns a loop that
        //◇  never joins into a failed case instead of a hung host.
        private static readonly TimeSpan JoinBound = TimeSpan.FromSeconds(10);
        private const string Root = @"C:\mega temp\frames";
        private readonly ArmCountingClock _clock = new ArmCountingClock(new DateTimeOffset(2026, 10, 25, 10, 0, 0, TimeSpan.Zero));
        private readonly ScriptedHostReadings _host = new ScriptedHostReadings();
        private readonly ScriptedOwnedMembers _owned = new ScriptedOwnedMembers();
        private readonly RecordingSubmission _submission = new RecordingSubmission();
        private readonly CadenceSamplingLoop _loop;

        public CadenceSamplingLoopUnitTest()
        {
            _loop = new CadenceSamplingLoop(_host, _submission, _owned, _clock);
        }

        //◇ cleanup releases any held read, then joins the loop (bounded) before the readers go, so a case
        //◇  ends only with its loop quiescent; a loop that does not join fails the case.
        public void Dispose()
        {
            _clock.ThrowBeforeTimerDispose = false;
            _clock.ThrowOnTimerDispose = false;
            _clock.ReleaseDisposal();
            _host.Release();
            _host.Release();
            var joined = new ManualResetEventSlim(false);
            var joiner = new Thread(() => { _loop.Dispose(); joined.Set(); }) { IsBackground = true };
            joiner.Start();
            bool quiescent = joined.Wait(JoinBound);
            if (quiescent) _host.Dispose();
            Assert.True(quiescent, "the sampling loop did not join at cleanup");
        }

        //◇ the loop's Dispose, bounded: it must have joined, or the case fails.
        private void Join()
        {
            var joined = new ManualResetEventSlim(false);
            var joiner = new Thread(() => { _loop.Dispose(); joined.Set(); }) { IsBackground = true };
            joiner.Start();
            Assert.True(joined.Wait(JoinBound), "the sampling loop did not join");
        }

        private MonotonicCut ExecutionCut(TimeSpan bound) { return new MonotonicCut(_clock.GetTimestamp(), bound); }

        private SeriesStartAnswer Start(MonotonicCut cut) { return _loop.Start(Cadence, Root, ScriptedOwnedMembers.Scope, cut); }

        private void AwaitWaiting(int arms) { Assert.True(_clock.AwaitArms(arms), "the loop never waited for due time " + arms); }

        private void Tick(int arms)
        {
            _clock.AdvanceAndDeliver(Cadence);
            AwaitWaiting(arms);
        }

        private static ObservationTime ObservedOf(MachineSample sample) { return sample == null ? null : sample.Observed; }

        [Fact]
        public void HealthyCadence_HandsOverEachSampleInOrder_WithNoGap()
        {
            Start(ExecutionCut(TimeSpan.FromMinutes(1)));
            AwaitWaiting(1);
            Tick(2);
            Tick(3);
            Join();

            var requests = _host.Requests;
            var answered = _host.Answered;
            Assert.Equal(3, requests.Count);
            Assert.Null(requests[0].Previous);
            Assert.Same(answered[0], requests[1].Previous);
            Assert.Same(answered[1], requests[2].Previous);
            Assert.All(requests, r => Assert.Equal(new[] { ScriptedOwnedMembers.Self, ScriptedOwnedMembers.Member }, r.OwnProcesses.ToArray()));
            Assert.All(requests, r => Assert.Equal(Root, r.StorageRoot));
            Assert.Equal(answered.ToArray(), _submission.Samples.ToArray());
            Assert.Empty(_submission.Gaps);
            Assert.Equal(Disposition.Unavailable, _submission.Samples[0].CpuPercent.Disposition);
            Assert.Equal(Disposition.Unavailable, _submission.Samples[1].Own[1].PrivateBytes.Disposition);
            Assert.Equal(SeriesStopAnswer.Stopped, _loop.Stop());
        }

        [Fact]
        public void LateWakeAcrossTwoDueTimes_HandsOverOneIntervalCoveringBoth()
        {
            Start(ExecutionCut(TimeSpan.FromMinutes(1)));
            AwaitWaiting(1);
            _clock.AdvanceAndDeliver(TimeSpan.FromSeconds(3));
            AwaitWaiting(2);
            Join();

            ResourceSamplingGap gap = Assert.Single(_submission.Gaps);
            Assert.True(gap.Cause == SamplingGapCause.MissedScheduledInterval && gap.FirstDue == 1 && gap.DueCount == 2, gap.Cause + " " + gap.FirstDue + "+" + gap.DueCount);
            Assert.Equal(2, _submission.Samples.Count);
        }

        [Fact]
        public void LateTickWithAFailedMembersRead_KeepsTheMachineSample_AndDisclosesSelfUnestablished()
        {
            _owned.ThrowAt(1);
            Start(ExecutionCut(TimeSpan.FromMinutes(1)));
            AwaitWaiting(1);
            _clock.AdvanceAndDeliver(TimeSpan.FromSeconds(2));
            AwaitWaiting(2);
            Tick(3);
            Join();

            var answered = _host.Answered;
            Assert.Equal(new[] { "sample", "sample", "MissedScheduledInterval", "SelfUnestablished", "sample" }, _submission.Order.ToArray());
            Assert.Empty(_host.Requests[1].OwnProcesses);
            Assert.Same(answered[1], _submission.Samples[1]);
            ResourceSamplingGap missed = _submission.Gaps[0], self = _submission.Gaps[1];
            Assert.True(missed.FirstDue == 1 && missed.DueCount == 1 && missed.Finding == answered[1].Observed, "missed " + missed.FirstDue);
            Assert.True(self.Cause == SamplingGapCause.SelfUnestablished && self.FirstDue == 2 && self.Finding == answered[1].Observed, "self " + self.FirstDue);
            Assert.Same(answered[1], _host.Requests[2].Previous);
        }

        [Fact]
        public void PresentSelfWithUnavailableCounters_KeepsThemInTheSample_WithNoGap()
        {
            _host.SelfCountersUnavailable(1);
            Start(ExecutionCut(TimeSpan.FromMinutes(1)));
            AwaitWaiting(1);
            Tick(2);
            Join();

            OwnProcessSample self = _submission.Samples[1].Own[0];
            Assert.Same(ScriptedOwnedMembers.Self, self.Process);
            Assert.True(self.ProcessorTime.Disposition == Disposition.Unavailable && self.PrivateBytes.Disposition == Disposition.Unavailable, "Self counters");
            Assert.Empty(_submission.Gaps);
        }

        [Fact]
        public void StopWhileWaiting_EndsTheLoop_WithNoFurtherReadOrGap()
        {
            Start(ExecutionCut(TimeSpan.FromMinutes(1)));
            AwaitWaiting(1);
            _loop.Stop();
            Assert.True(_clock.AwaitNoTimers(), "the waiting loop did not end at Stop");
            Assert.True(_clock.DisposingThread.Join(JoinBound), "the sampling Thread did not end after its timer was removed");
            _clock.AdvanceAndDeliver(TimeSpan.FromSeconds(3));
            Assert.Equal(SeriesStopAnswer.Stopped, _loop.Stop());
            Assert.Single(_host.Requests);
            Assert.Empty(_submission.Gaps);
        }

        [Fact]
        public void ExitAfterAHeldTick_HandsOverTheDueTimesThatArrivedBeforeStop()
        {
            _host.Hold(1);
            Start(ExecutionCut(TimeSpan.FromMinutes(1)));
            AwaitWaiting(1);
            _clock.AdvanceAndDeliver(Cadence);
            Assert.True(_host.AwaitHeld(), "tick 1 never read");
            _clock.Advance(TimeSpan.FromMilliseconds(1500));
            Assert.Equal(SeriesStopAnswer.Owed, _loop.Stop());
            _clock.Advance(TimeSpan.FromSeconds(4));
            _host.Release();
            Join();

            var answered = _host.Answered;
            Assert.Equal(2, _host.Requests.Count);
            ResourceSamplingGap gap = Assert.Single(_submission.Gaps);
            Assert.True(gap.Cause == SamplingGapCause.MissedScheduledInterval && gap.FirstDue == 2 && gap.DueCount == 1, gap.Cause + " " + gap.FirstDue + "+" + gap.DueCount);
            Assert.Same(answered[1].Observed, gap.From);
            Assert.Null(gap.Finding);
            Assert.Equal(SeriesStopAnswer.Stopped, _loop.Stop());
        }

        [Fact]
        public void HandOffFault_EndsTicking_AndTheLoopHandsOverTheMissedIntervalToTheClose()
        {
            _submission.ThrowOnSamples(1);
            Start(ExecutionCut(TimeSpan.FromMinutes(1)));
            AwaitWaiting(1);
            _clock.AdvanceAndDeliver(Cadence);
            AwaitWaiting(2);
            _clock.AdvanceAndDeliver(Cadence);
            AwaitWaiting(3);
            _clock.Advance(TimeSpan.FromSeconds(2));
            Assert.Equal(SeriesStopAnswer.Owed, _loop.Stop());
            Join();

            Assert.Equal(2, _host.Requests.Count);
            Assert.Same(_host.Answered[0], Assert.Single(_submission.Samples));
            ResourceSamplingGap gap = Assert.Single(_submission.Gaps);
            Assert.True(gap.Cause == SamplingGapCause.MissedScheduledInterval && gap.FirstDue == 1 && gap.DueCount == 3, gap.Cause + " " + gap.FirstDue + "+" + gap.DueCount);
            Assert.Same(_host.Answered[0].Observed, gap.From);
            Assert.Null(gap.Finding);
            Assert.Equal(SeriesStopAnswer.Faulted, _loop.Stop());
        }

        [Fact]
        public void TimerArmingFault_AfterAHealthyTick_StillHandsOverTheMissedIntervalToTheClose()
        {
            _clock.ThrowOnArm = true;
            Start(ExecutionCut(TimeSpan.FromMinutes(1)));
            for (int i = 0; i < 3000 && _submission.Samples.Count == 0; i++) Thread.Sleep(10);
            Assert.Single(_submission.Samples);
            _clock.Advance(TimeSpan.FromMilliseconds(2500));
            Assert.Equal(SeriesStopAnswer.Owed, _loop.Stop());
            Join();

            ResourceSamplingGap gap = Assert.Single(_submission.Gaps);
            Assert.True(gap.Cause == SamplingGapCause.MissedScheduledInterval && gap.FirstDue == 1 && gap.DueCount == 2, gap.Cause + " " + gap.FirstDue + "+" + gap.DueCount);
            Assert.Equal(SeriesStopAnswer.Faulted, _loop.Stop());
            Assert.Single(_host.Requests);
        }

        [Fact]
        public void TimerDisposalFault_AfterANormalEnd_StillAnswersStopped()
        {
            _clock.ThrowOnTimerDispose = true;
            Start(ExecutionCut(TimeSpan.FromMinutes(1)));
            AwaitWaiting(1);
            _loop.Stop();
            Assert.True(_clock.AwaitDisposalFaults(1), "the after-removal disposal fault did not occur");
            Assert.Equal(0, _clock.LiveTimers);
            _clock.ThrowOnTimerDispose = false;
            Join();
            Assert.Equal(SeriesStopAnswer.Stopped, _loop.Stop());
            Assert.Empty(_submission.Gaps);
        }

        [Fact]
        public void Stop_KeepsTheLiveTimerOwedUntilALaterCleanupSignal_AndThenJoinsTheExactThread()
        {
            _clock.ThrowBeforeTimerDispose = true;
            Start(ExecutionCut(TimeSpan.FromMinutes(1)));
            AwaitWaiting(1);
            Assert.Equal(SeriesStopAnswer.Owed, _loop.Stop());
            Assert.True(_clock.AwaitDisposalFaults(1), "the pre-disposal fault did not occur");
            Assert.Equal(1, _clock.LiveTimers);
            Assert.True(_clock.DisposingThread.IsAlive);

            Assert.Equal(SeriesStopAnswer.Owed, _loop.Stop());
            Assert.True(_clock.AwaitDisposalFaults(2), "a Stop after closure did not admit the cleanup retry");
            Assert.Equal(2, _clock.DisposalAttempts);
            _clock.AdvanceAndDeliver(TimeSpan.FromSeconds(5));
            Assert.Single(_submission.Samples);
            Assert.Equal(1, _clock.LiveTimers);

            _clock.ThrowBeforeTimerDispose = false;
            _loop.Stop();
            Join();
            Assert.Equal(0, _clock.LiveTimers);
            Assert.False(_clock.DisposingThread.IsAlive);
            Assert.True(_clock.DisposingThread.Join(0));
            Assert.Equal(SeriesStopAnswer.Stopped, _loop.Stop());
            Assert.Empty(_submission.Gaps);
        }

        [Fact]
        public void Stop_DoesNotLoseTheCleanupSignal_WhenItArrivesDuringAFailingDisposal()
        {
            _clock.ThrowBeforeTimerDispose = true;
            _clock.HoldNextDisposal();
            Start(ExecutionCut(TimeSpan.FromMinutes(1)));
            AwaitWaiting(1);
            _loop.Stop();
            Assert.True(_clock.AwaitDisposalHeld(), "the disposal attempt was not held");
            var returned = new ManualResetEventSlim(false);
            SeriesStopAnswer reply = SeriesStopAnswer.Stopped;
            Exception stopFailure = null;
            var caller = new Thread(() =>
            {
                try { reply = _loop.Stop(); }
                catch (Exception failure) { stopFailure = failure; }
                finally { returned.Set(); }
            }) { IsBackground = true };
            bool returnedBeforeRelease;
            try
            {
                caller.Start();
                returnedBeforeRelease = returned.Wait(JoinBound);
            }
            finally
            {
                _clock.ThrowBeforeTimerDispose = false;
                _clock.ReleaseDisposal();
            }
            bool callerEnded = caller.Join(JoinBound);
            if (callerEnded) returned.Dispose();
            Assert.True(callerEnded, "the Stop caller did not end");
            Assert.Null(stopFailure);
            Assert.True(returnedBeforeRelease, "Stop waited for timer disposal");
            Assert.Equal(SeriesStopAnswer.Owed, reply);
            Join();
            Assert.Equal(2, _clock.DisposalAttempts);
            Assert.Equal(0, _clock.LiveTimers);
            Assert.False(_clock.DisposingThread.IsAlive);
            Assert.Equal(SeriesStopAnswer.Stopped, _loop.Stop());
        }

        [Fact]
        public void Start_AnswersClosedWithoutActivity_WhenTheOriginalCutLapsesAfterAFailedStart()
        {
            MonotonicCut original = ExecutionCut(TimeSpan.FromSeconds(1));
            _clock.ThrowOnNextTimestamp = true;
            Assert.Throws<InvalidOperationException>(() => Start(original));
            _clock.Advance(TimeSpan.FromSeconds(2));

            Assert.Equal(SeriesStartAnswer.Closed, Start(original));
            Assert.Equal(SeriesStopAnswer.Stopped, _loop.Stop());
            Assert.Equal(SeriesStartAnswer.Closed, Start(ExecutionCut(TimeSpan.FromMinutes(1))));
            Assert.Empty(_host.Requests);
            Assert.Empty(_submission.Samples);
            Assert.Empty(_submission.Gaps);
            Assert.Equal(0, _clock.LiveTimers);
        }

        [Fact]
        public void MembersReadWithNoList_KeepsTheMachineSample_AndDisclosesSelfUnestablished()
        {
            _owned.NoMemberListAt(1);
            Start(ExecutionCut(TimeSpan.FromMinutes(1)));
            AwaitWaiting(1);
            Tick(2);
            Join();

            Assert.Empty(_host.Requests[1].OwnProcesses);
            Assert.Same(_host.Answered[1], _submission.Samples[1]);
            ResourceSamplingGap gap = Assert.Single(_submission.Gaps);
            Assert.True(gap.Cause == SamplingGapCause.SelfUnestablished && gap.FirstDue == 1 && gap.Finding == _host.Answered[1].Observed, gap.Cause + " " + gap.FirstDue);
        }

        [Fact]
        public void LateWake_HandsOverOneMissedInterval_AndKeepsTheLateSample()
        {
            Start(ExecutionCut(TimeSpan.FromMinutes(1)));
            AwaitWaiting(1);
            _clock.AdvanceAndDeliver(Cadence + Cadence);
            AwaitWaiting(2);
            Join();

            var answered = _host.Answered;
            Assert.Equal(2, _host.Requests.Count);
            Assert.Equal(answered.ToArray(), _submission.Samples.ToArray());
            ResourceSamplingGap gap = Assert.Single(_submission.Gaps);
            Assert.True(gap.Cause == SamplingGapCause.MissedScheduledInterval && gap.FirstDue == 1 && gap.DueCount == 1, gap.Cause + " " + gap.FirstDue + "+" + gap.DueCount);
            Assert.Same(answered[0].Observed, gap.From);
            Assert.Same(answered[1].Observed, gap.Finding);
            Assert.Equal(new[] { "sample", "sample", "MissedScheduledInterval" }, _submission.Order.ToArray());
        }

        [Fact]
        public void HeldTick_TurnsTheDueTimeThatArrivedMeanwhileIntoAGap()
        {
            _host.Hold(1);
            Start(ExecutionCut(TimeSpan.FromMinutes(1)));
            AwaitWaiting(1);
            _clock.AdvanceAndDeliver(Cadence);
            Assert.True(_host.AwaitHeld(), "tick 1 never read");
            _clock.Advance(TimeSpan.FromMilliseconds(1500));
            _host.Release();
            AwaitWaiting(2);
            _clock.AdvanceAndDeliver(TimeSpan.FromMilliseconds(500));
            AwaitWaiting(3);
            Join();

            var answered = _host.Answered;
            Assert.Equal(3, _host.Requests.Count);
            ResourceSamplingGap gap = Assert.Single(_submission.Gaps);
            Assert.True(gap.Cause == SamplingGapCause.MissedScheduledInterval && gap.FirstDue == 2 && gap.DueCount == 1, gap.Cause + " " + gap.FirstDue + "+" + gap.DueCount);
            Assert.Same(answered[1].Observed, gap.From);
            Assert.Same(answered[2].Observed, gap.Finding);
            Assert.Equal(3, _submission.Samples.Count);
        }

        [Fact]
        public void UnreadableSample_HandsOverSampleReadUnestablished_AndKeepsThePreviousSample()
        {
            _host.Unreadable(1);
            Start(ExecutionCut(TimeSpan.FromMinutes(1)));
            AwaitWaiting(1);
            Tick(2);
            Tick(3);
            Join();

            var answered = _host.Answered;
            Assert.Null(answered[1]);
            Assert.Same(answered[0], _host.Requests[2].Previous);
            Assert.Equal(new[] { answered[0], answered[2] }, _submission.Samples.ToArray());
            ResourceSamplingGap gap = Assert.Single(_submission.Gaps);
            Assert.True(gap.Cause == SamplingGapCause.SampleReadUnestablished && gap.FirstDue == 1 && gap.DueCount == 1, gap.Cause + " " + gap.FirstDue);
            Assert.Same(answered[0].Observed, gap.From);
            Assert.Null(gap.Finding);
        }

        [Fact]
        public void AbsentSelf_HandsOverTheMemberSampleAndSelfUnestablished_WithoutFabricatingSelf()
        {
            _owned.SelfUnreadable(1);
            Start(ExecutionCut(TimeSpan.FromMinutes(1)));
            AwaitWaiting(1);
            Tick(2);
            Join();

            var answered = _host.Answered;
            Assert.Equal(new[] { ScriptedOwnedMembers.Member }, _host.Requests[1].OwnProcesses.ToArray());
            Assert.Same(answered[1], _submission.Samples[1]);
            Assert.Single(_submission.Samples[1].Own);
            ResourceSamplingGap gap = Assert.Single(_submission.Gaps);
            Assert.True(gap.Cause == SamplingGapCause.SelfUnestablished && gap.FirstDue == 1 && gap.DueCount == 1, gap.Cause + " " + gap.FirstDue);
            Assert.Same(answered[0].Observed, gap.From);
            Assert.Same(answered[1].Observed, gap.Finding);
        }

        [Fact]
        public void StopAndDispose_JoinTheActingTick_AndAdmitNoTickAfterStop()
        {
            _host.Hold(1);
            Start(ExecutionCut(TimeSpan.FromMinutes(1)));
            AwaitWaiting(1);
            _clock.AdvanceAndDeliver(Cadence);
            Assert.True(_host.AwaitHeld(), "tick 1 never read");
            Assert.Equal(SeriesStopAnswer.Owed, _loop.Stop());
            _clock.Advance(TimeSpan.FromSeconds(5));

            var disposed = new ManualResetEventSlim(false);
            int returnedAtDispose = -1, samplesAtDispose = -1;
            var disposer = new Thread(() => { _loop.Dispose(); returnedAtDispose = _host.Returned; samplesAtDispose = _submission.Samples.Count; disposed.Set(); }) { IsBackground = true };
            disposer.Start();
            Assert.False(disposed.Wait(TimeSpan.FromMilliseconds(200)), "Dispose returned while the tick's read was still held");
            Assert.Equal(SeriesStopAnswer.Owed, _loop.Stop());
            _host.Release();
            Assert.True(disposed.Wait(Watchdog), "Dispose never returned");

            Assert.Equal(2, returnedAtDispose);
            Assert.Equal(2, samplesAtDispose);
            Assert.Equal(SeriesStopAnswer.Stopped, _loop.Stop());
            _clock.AdvanceAndDeliver(TimeSpan.FromSeconds(5));
            Assert.Equal(2, _host.Requests.Count);
            Assert.Empty(_submission.Gaps);
        }

        [Fact]
        public void Start_ThatThrowsBeforeItsLoopRuns_StartsTheOneSeriesOnItsRetry()
        {
            MonotonicCut cut = ExecutionCut(TimeSpan.FromMinutes(1));
            _clock.ThrowOnNextTimestamp = true;

            Assert.Throws<InvalidOperationException>(() => Start(cut));
            Assert.Empty(_host.Requests);
            Assert.Equal(SeriesStartAnswer.Started, Start(cut));
            AwaitWaiting(1);
            Join();

            Assert.Single(_host.Requests);
            Assert.Same(_host.Answered[0], Assert.Single(_submission.Samples));
            Assert.Empty(_submission.Gaps);
            Assert.Equal(SeriesStopAnswer.Stopped, _loop.Stop());
            Assert.Equal(SeriesStartAnswer.Started, Start(cut));
            Assert.Single(_host.Requests);
        }

        [Fact]
        public void Stop_AfterAStartThatThrewBeforeItsLoopRan_AnswersStopped_AndALaterStartStartsNothing()
        {
            MonotonicCut cut = ExecutionCut(TimeSpan.FromMinutes(1));
            _clock.ThrowOnNextTimestamp = true;
            Assert.Throws<InvalidOperationException>(() => Start(cut));

            Assert.Equal(SeriesStopAnswer.Stopped, _loop.Stop());
            Join();
            Assert.Equal(SeriesStartAnswer.Closed, Start(cut));
            _clock.AdvanceAndDeliver(TimeSpan.FromSeconds(3));

            Assert.Equal(SeriesStopAnswer.Stopped, _loop.Stop());
            Assert.Empty(_host.Requests);
            Assert.Equal(0, _clock.Arms);
        }

        [Fact]
        public void StopBeforeStart_AnswersStopped_AndStartStartsNothing()
        {
            Assert.Equal(SeriesStopAnswer.Stopped, _loop.Stop());
            Assert.Equal(SeriesStartAnswer.Closed, Start(ExecutionCut(TimeSpan.FromMinutes(1))));
            _clock.AdvanceAndDeliver(TimeSpan.FromSeconds(3));
            Assert.Equal(SeriesStopAnswer.Stopped, _loop.Stop());
            Assert.Empty(_host.Requests);
            Assert.Equal(0, _clock.Arms);
        }

        [Fact]
        public void TickCut_KeepsItsAdmissionReading_AndAdmissionClosesAtTheExecutionCut()
        {
            MonotonicCut execution = ExecutionCut(TimeSpan.FromMilliseconds(2500));
            long executionEnd = execution.EntryTimestamp + (long)(execution.Bound.Ticks * (double)_clock.TimestampFrequency / TimeSpan.TicksPerSecond);
            _owned.ActInside(1, () => _clock.Advance(TimeSpan.FromMilliseconds(750)));
            Start(execution);
            AwaitWaiting(1);
            long admitted1 = _clock.GetTimestamp() + (long)(Cadence.Ticks * (double)_clock.TimestampFrequency / TimeSpan.TicksPerSecond);
            _clock.AdvanceAndDeliver(Cadence);
            AwaitWaiting(2);
            _clock.AdvanceAndDeliver(TimeSpan.FromMilliseconds(250));
            AwaitWaiting(3);
            _clock.AdvanceAndDeliver(TimeSpan.FromSeconds(10));
            Assert.True(_clock.AwaitNoTimers(), "the loop did not end by itself at its execution cut's lapse");
            Assert.Equal(SeriesStopAnswer.Stopped, _loop.Stop());

            var requests = _host.Requests;
            Assert.Equal(3, requests.Count);
            Assert.Equal(admitted1, requests[1].Cut.EntryTimestamp);
            Assert.Equal(Cadence, requests[1].Cut.Bound);
            Assert.Equal(TimeSpan.FromMilliseconds(500), requests[2].Cut.Bound);
            Assert.True(requests[2].Cut.EntryTimestamp + (long)(requests[2].Cut.Bound.Ticks * (double)_clock.TimestampFrequency / TimeSpan.TicksPerSecond) <= executionEnd, "a tick cut outlived the execution cut");
            Assert.Empty(_submission.Gaps);
        }
    }
}
