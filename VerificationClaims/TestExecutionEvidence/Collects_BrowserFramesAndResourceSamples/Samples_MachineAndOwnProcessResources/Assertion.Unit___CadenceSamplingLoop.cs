// ◆ Unit cases for the cadence sampling loop over controlled time, scripted host and owned-process readers and a
//   recording submission: schedule, missed-tick and missing-observation facts, cut bounds and the stop/join course.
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
        // [Constraint] a joined loop returns from Dispose at once here (no held read); the bound only turns a loop that
        //   never joins into a failed case instead of a hung host.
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

        // [Constraint] cleanup releases any held read, then joins the loop (bounded) before the readers go, so a case
        //   ends only with its loop quiescent; a loop that does not join fails the case.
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

        // [Constraint] the loop's Dispose, bounded: it must have joined, or the case fails.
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

        // [Constraint] a healthy cadence: tick k at t0 + k x cadence hands over each sample in order, each read gets
        //   the previous sample as Previous (none first) and Self then the member; the first sample's CPU Unavailable
        //   and a member counter Unavailable inside a sample are no gap, and the counter stays Unavailable.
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

        // [Constraint] a late wake that passes two due times hands over exactly one missed interval covering both
        //   (FirstDue 1, DueCount 2), never one gap per due time.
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

        // [Constraint] a late tick whose owned-process read throws still takes the machine sample with no claimed
        //   process and hands it over, then the missed interval and SelfUnestablished (both with that sample as
        //   finding), never SampleReadUnestablished; that sample is the next read's Previous.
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

        // [Constraint] a present Self whose counters are Unavailable keeps them Unavailable inside the handed-over
        //   sample and is no gap: Self's identity was established.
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

        // [Constraint] Stop while the loop waits for its next due time ends the loop by itself: no read follows even
        //   when time passes that due time and the timer is delivered, and no gap is handed over.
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

        // [Constraint] due time 2 arrives while tick 1 is held and before Stop: the loop's exit hands it over as one
        //   final missed interval (FirstDue 2, no finding) once the held tick returned; due times after Stop are none.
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

        // [Constraint] a hand-off that throws (an intake fault the submission propagates) never leaves the sampling
        //   thread: ticking ends at that tick and nothing more is read, even when due times pass and the timer is
        //   delivered; once Stop closes admission the loop itself hands over one MissedScheduledInterval from the
        //   faulted tick's due time to the close (no finding), joins, and answers Faulted.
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

        // [Constraint] a timer that cannot be armed after the healthy first tick ends the ticking: the loop then waits
        //   for Stop alone and still hands over the missed interval from the first unhandled due time to the close,
        //   then answers Faulted; the healthy tick's sample stands.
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

        // [Constraint] a timer disposal that removed its timer before throwing is still unestablished to its owner:
        //   a later disposal must return normally before the completed normal sampling can answer Stopped.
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

        // [Constraint] a genuine failure before disposal leaves a live timer and an unended sampling Thread. A later
        //   Stop is one cleanup progress signal; it never waits for disposal, and the same activity retries once.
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

        // [Constraint] a Stop arriving inside an admitted disposal attempt returns while that disposal is held. Its
        //   progress signal survives the ensuing failure and admits exactly one successful retry on the same thread.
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

        // [Constraint] the actual first start fails before admission, then the same original cut lapses. The retry
        //   answers Closed rather than certifying a thread, admits no work, and never reopens under a later cut.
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

        // [Constraint] a members read answering no member list (not a throw) also keeps the machine sample with no
        //   claimed process and discloses SelfUnestablished for that due time.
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

        // [Constraint] a late wake that reaches due time 2 after due time 1 passed: due time 1 is one
        //   MissedScheduledInterval gap (FirstDue 1, DueCount 1) from the last sample to the late one, and that late
        //   sample is still handed over, before its gap; due time 1 is never sampled late.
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

        // [Constraint] a due time that arrives while the previous tick is still held is a gap, never a late sample:
        //   tick 1 held across due time 2 is followed by tick 3, and due time 2 is one missed interval.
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

        // [Constraint] an unreadable sample hands over SampleReadUnestablished for its own due time with no sample and
        //   no finding; it changes nothing, so the next read still gets the last successful sample as Previous.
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

        // [Constraint] an absent Self samples the member alone (no fabricated Self entry), hands that sample over with
        //   its machine facts and one SelfUnestablished gap for that due time.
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

        // [Constraint] Stop closes admission at once and answers Owed while the tick's read is held; Dispose returns
        //   only after that read returned and its late sample was handed over; afterwards Stop answers Stopped, no
        //   tick runs after Stop and the due times after Stop are no gap.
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

        // [Constraint] a Start that throws before its loop runs (here its t0 reading fails) has started nothing: it is
        //   never reported as started, and the retry with the same execution cut starts the one series, whose first
        //   tick hands over its sample; the joined series then answers Stopped.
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

        // [Constraint] a Start that threw before its loop ran leaves nothing acting: a Stop then answers Stopped at
        //   once (never Owed for an activity that does not exist), Dispose returns, and a Start after that Stop starts
        //   no series.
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

        // [Constraint] a Stop before Start leaves nothing to join (Stopped), and the later Start starts no series.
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

        // [Constraint] preemption between admission and the read does not move a cut: the tick's cut keeps its
        //   admission timestamp, is bounded by one cadence and by what remains of executionCut; ticks stop at the
        //   cut's lapse, the loop then ends by itself (Stopped) and the never-admitted due times are no gap.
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
