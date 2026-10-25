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
    public sealed class Samples_MachineAndOwnProcessResourcesUnitTest : IDisposable
    {
        private static readonly TimeSpan Cadence = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(30);
        private const string Root = @"C:\mega temp\frames";
        private readonly ArmCountingClock _clock = new ArmCountingClock(new DateTimeOffset(2026, 10, 25, 10, 0, 0, TimeSpan.Zero));
        private readonly ScriptedHostReadings _host = new ScriptedHostReadings();
        private readonly ScriptedOwnedMembers _owned = new ScriptedOwnedMembers();
        private readonly RecordingSubmission _submission = new RecordingSubmission();
        private readonly CadenceSamplingLoop _loop;

        public Samples_MachineAndOwnProcessResourcesUnitTest()
        {
            _loop = new CadenceSamplingLoop(_host, _submission, _owned, _clock);
        }

        public void Dispose()
        {
            _host.Release();
            _host.Release();
            _loop.Stop();
            _host.Dispose();
        }

        private MonotonicCut ExecutionCut(TimeSpan bound) { return new MonotonicCut(_clock.GetTimestamp(), bound); }

        private void Start(MonotonicCut cut) { _loop.Start(Cadence, Root, ScriptedOwnedMembers.Scope, cut); }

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
            _loop.Dispose();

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
            _loop.Dispose();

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
            _loop.Dispose();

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
            _loop.Dispose();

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
            _loop.Dispose();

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

        // [Constraint] a Stop before Start leaves nothing to join (Stopped), and the later Start starts no series.
        [Fact]
        public void StopBeforeStart_AnswersStopped_AndStartStartsNothing()
        {
            Assert.Equal(SeriesStopAnswer.Stopped, _loop.Stop());
            Start(ExecutionCut(TimeSpan.FromMinutes(1)));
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
            bool ended = false;
            for (int i = 0; i < 3000 && !ended; i++)
            {
                ended = _loop.Stop() == SeriesStopAnswer.Stopped;
                if (!ended) Thread.Sleep(10);
            }
            Assert.True(ended, "the loop did not end at its execution cut's lapse");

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
