//◆ Measures resource cost of the same workload with and without video.
//◆ Best-known arts: real-path acceptance testing; independent expected values and reached-phase witnesses.
//◇ Minimal sufficiency: A fixed paired workload avoids a general benchmark framework.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Text.Json;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class EvidenceCostComparisonProductTest
    {
        private const string CoursePage = "EvidenceCostComparison";
        private const string CourseGroup = "Cost";
        private const string PassedRow = "Passed: ";
        private const string SlimException = "__EXCEPTION__:";

        //◆ The product's own frozen default execution duration, TimeSpan.FromMinutes(20).Ticks; the 20s
        //◆  override below is the accepted minimum (ExecutionLifecycle.ShortestExecutionDuration), used
        //◆  only by the calibration Fact.
        private const long DefaultExecutionDurationTicks = 12000000000;
        private const long ShortOverrideDurationSeconds = 20;
        //◆ Every other bound below is this test's own driver/harness timing, never the product's
        //◆  deadline; the label wait stops before the marker wait, and the join covers reads left
        //◆  unfinished after the runner returns or fails.
        private const string LongCaptureColdSessionBoundMs = "45000";
        private const int LongCaptureSeparationPauseMs = 1050000;
        private const int LongCaptureSecondPauseMs = 150000;
        private const int LongCaptureLabelBoundMs = LongCaptureStepsBudgetMs;
        private const int LongCaptureMarkerBoundMs = 240000;
        private const int LongCaptureObserverJoinBoundMs = 300000;
        private const int LongCaptureHostExitBoundMs = 60000;
        private const int LongCaptureStepsBudgetMs = 1800000;
        private const int LongCaptureJobBoundMs = 1950000;
        private const string FinalWaitTimeoutSeconds = "45";
        private const int CalibrationLabelBoundMs = CalibrationStepsBudgetMs;
        private const int CalibrationMarkerBoundMs = 30000;
        private const int CalibrationObserverJoinBoundMs = 240000;
        private const int CalibrationHostExitBoundMs = 30000;
        private const int CalibrationStepsBudgetMs = 150000;
        private static readonly TimeSpan HeldDeadlineObservationAllowance = TimeSpan.FromSeconds(2);
        private const int CalibrationJobBoundMs = 270000;

        //◆ The cadence course's own arms, run in this order so a host drift between the two passes of one arm
        //◆  is visible instead of being read as a difference between the arms.
        private static readonly string[] CadenceArms = { "off-1", "on-1", "on-2", "off-2" };
        //◆ The contention arm's runner count: this course's own scaling point, not a product bound.
        private const int ConcurrentRunners = 4;
        //◆ The page's own motion, as 0.5 s passes of this course's animation. The window the record keeps is
        //◆  the failing row's own: it begins one profile lead-in (lead-in-ms=10000) before that row starts and
        //◆  ends when the row elapses its default 10 s operation budget, so motion of about six seconds from
        //◆  the page's load sits inside that window and the rest of the failing row is a still page under live
        //◆  capture. Both halves are therefore measured from the kept footage itself, with no driver pause
        //◆  invented and no product deadline or cadence restated here.
        private const int MotionPasses = 12;

        //◆ Compare the same real session/failure/release workload in two fresh independent hosts: one
        //◆ frozen profile declares a Required FailureVideo for the ContinuedFailure a failing
        //◆ VerifyProperty makes, the other declares none. Resource sampling is unconditional in both
        //◆ (O75), so every public counter claim below is read from both arms, never only the video one.
        //◆ The video arm proves one job completed once with a qualified MediaFoundation output and
        //◆ reclamation after it; the no-video arm proves no video job was ever requested. Both read
        //◆ their own release kick, drained by its own Job.
        //◇ Small corpora do not prove 4096-frame/dense-prefix cost or a 20-minute profile: this
        //◇ establishes that the real counters are produced and bound to this exact workload, nothing larger.
        [Fact]
        public void RequiredFailureVideo_AndNoVideo_RunTheSameRows_WithPublicResourcesAndNormalOwnedCompletion()
        {
            ArmResult video = RunArm("video", course => RequiredFailureVideoSettings(course));
            ArmResult none = RunArm("none", null);

            AssertVideoArm(video);
            AssertNoVideoArm(none);

            WriteCostSummary(video, none);
        }

        //◆ The early capture measurement course: ONE changing-then-still page, the same profile in every arm
        //◆  except the single frame obligation - and each arm proves that from the policy it actually resolved,
        //◆  not from the file this test wrote - run off/on/on/off so host drift shows up as disagreement
        //◆  between the two passes of one arm rather than as an arm difference. The resource series is
        //◆  unconditional in all four. Every number is recorded for the operator and none of them is a
        //◆  performance threshold: the oracle is the structural truth each arm must hold whatever the host
        //◆  speed, so a slow or loaded host cannot fail this course and cannot make it pass vacuously either.
        //◇ The competing load this comparison needs is the operator's own, held constant across the four arms
        //◇  and named with the run; this course neither starts nor simulates one, so there is no load daemon,
        //◇  benchmark platform, profiler or new counter anywhere in it.
        [Fact]
        public void FrameEvidenceOffAndOn_OverAChangingThenStillPage_RecordCadenceSelectionAndTheQuietTail()
        {
            var measured = new List<FrameSelection>();
            string summaryPath = null;
            foreach (string label in CadenceArms)
            {
                bool framesOn = label.StartsWith("on", StringComparison.Ordinal);
                ArmResult arm = RunCadenceArm(label, framesOn);
                if (summaryPath == null) summaryPath = arm.Case.NewFile("frame-evidence-cadence-summary.json");
                measured.Add(MeasureSelection(label, 1, framesOn, arm.Case.DataRoot, arm.Execution,
                    ReadCommon(arm), arm.ElapsedMs, arm.SettingsDigest));
            }
            WriteCadenceSummary(summaryPath, measured,
                "one runner per arm, each arm a fresh case run to completion before the next; this course"
                + " makes no concurrency claim and the competing load is the operator's own");
        }

        //◆ The same course and the same four arms with four runners of one campaign at once, each with its own
        //◆  settings, TEMP, Job and browser profile on one shared data root: the contention arm of the same
        //◆  comparison. Each runner's own record is read and measured separately, so a slow runner is visible
        //◆  as its own numbers rather than averaged away, and every runner's own owned cleanup is asserted.
        //◇ Four is the scaling point that matters for the laptop and VM question and is also the only arm
        //◇  where several browsers and several capture pipelines compete for the same cores.
        //◇ What this Fact does NOT establish, recorded with its numbers rather than left to a reader: that the
        //◇  four runners actually overlapped. They are started together on dedicated threads and all are joined
        //◇  before any record is read, so overlap is structurally very likely, but each runner is its own
        //◇  process with its own clock domain and their record ticks are never compared, so four staggered runs
        //◇  would leave this same evidence. Witnessing it is the operator's live observation of the four owned
        //◇  runner processes, not a barrier, schema or framework added here.
        [Fact]
        public void FourConcurrentRunners_OverTheSameChangingThenStillPage_RecordTheSameCourseUnderContention()
        {
            var measured = new List<FrameSelection>();
            string summaryPath = null;
            foreach (string label in CadenceArms)
            {
                bool framesOn = label.StartsWith("on", StringComparison.Ordinal);
                var campaign = new ConcurrentRunnerIsolationCase(ConcurrentRunners);
                var digests = new string[ConcurrentRunners];
                for (int index = 0; index < ConcurrentRunners; index++)
                {
                    PrepareMotionPage(campaign.Runner(index));
                    digests[index] = WriteCadenceSettings(campaign.Runner(index), framesOn);
                }
                if (summaryPath == null)
                    summaryPath = campaign.Runner(0).NewFile("frame-evidence-cadence-concurrent-summary.json");

                var budget = System.Diagnostics.Stopwatch.StartNew();
                ConcurrentRun[] runs = campaign.RunAll(ConcurrentRunners, index =>
                    CadenceSteps(label + "-r" + index.ToString(CultureInfo.InvariantCulture),
                        campaign.Runner(index).Page));
                budget.Stop();

                for (int index = 0; index < ConcurrentRunners; index++)
                {
                    ConcurrentRun outcome = runs[index];
                    Assert.Null(outcome.Failure);
                    Assert.NotNull(outcome.Run);
                    AssertCadenceRun(outcome.Run);
                    StockRunnerCase runnerCase = campaign.Runner(index);
                    Dictionary<string, string> read = SharedReviewEnvironment(runnerCase, campaign.SharedDataRoot);
                    string execution = outcome.Run.Answers[2];
                    var arm = new ArmResult(label + "-r" + index.ToString(CultureInfo.InvariantCulture),
                        runnerCase, read, execution, Activation(runnerCase, read, execution),
                        budget.ElapsedMilliseconds, digests[index]);
                    measured.Add(MeasureSelection(arm.Label, ConcurrentRunners, framesOn,
                        campaign.SharedDataRoot, execution, ReadCommon(arm), arm.ElapsedMs, digests[index]));
                }
            }
            WriteCadenceSummary(summaryPath, measured,
                "four runners of one campaign were started together on dedicated threads and all four were"
                + " joined before any record was read; this record carries NO overlap witness, so read these"
                + " numbers as four runners started together, never as four runners overlapping for any"
                + " measured span. Each runner is its own process with its own clock domain, so their record"
                + " ticks are not comparable and are never compared here; a witness would have to come from"
                + " the operator observing the four owned runner processes live during the course");
        }

        //◆ One real course: establish a session, fail one authored VerifyProperty on purpose so it elapses its
        //◆ own default operation budget, end the session, release normally. settingsFactory null selects this
        //◆ case's own default profile (no obligation line at all); non-null writes one extra obligation line
        //◆ over that same default, exactly as the existing worker-loss case already does for its own file.
        private static ArmResult RunArm(string label, Func<StockRunnerCase, string> settingsFactory)
        {
            var runnerCase = StockRunnerCase.OwnStage();
            Dictionary<string, string> live = runnerCase.CompleteEnvironment();
            if (settingsFactory != null) Assert.True(File.Exists(settingsFactory(runnerCase)), "the owned stage policy was not written");

            var budget = System.Diagnostics.Stopwatch.StartNew();
            SlimRun run = runnerCase.Run(live,
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "ec-" + label + "-attempt-1", "",
                    "ec-" + label + "-invocation-1", "ec-" + label + "-runner-1", "ec-" + label + "-script-1",
                    "", "", ""),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", runnerCase.Page),
                //◆ A real continued failure: the page's own #greeting text is "Hello Mega", so this
                //◆  expectation is authored wrong on purpose and elapses the default operation budget.
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tGoodbye Mega"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "3", CourseGroup,
                    "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));
            budget.Stop();

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            //◆ Eight calls answer: make, BeginExecution, ExecutionIdentity, the three authored rows,
            //◆  EndExecution and Dispose; nothing here holds, kills or waits for a host exit.
            Assert.Equal(8, run.Answers.Length);
            string execution = run.Answers[2];
            Assert.False(string.IsNullOrEmpty(execution), run.Describe());
            AuthoredResults(run);
            Assert.StartsWith("Released: Failed", run.Answers[6]);
            Assert.Equal("0", run.RunnerExit);
            //◆ A true drain is also the observation that this run's own release kick's worker finished and
            //◆  exited by itself; nothing here waits for it a second way.
            Assert.True(run.Drained, run.Describe());

            Dictionary<string, string> read = runnerCase.CompleteEnvironment();
            string activation = Activation(runnerCase, read, execution);
            return new ArmResult(label, runnerCase, read, execution, activation, budget.ElapsedMilliseconds);
        }

        //◆ No BeginExecutionWithDuration override is sent, so the host arms the product's own unmodified
        //◆  default deadline. An observer (started from the reportReady callback, before launch) reads
        //◆  the public record from a healthy connection before Dispose, asserting only what must precede
        //◆  it: the already accepted Failed/Deadline terminal and its own duration settings. The host's
        //◆  own earlier running connection is not promised to close itself (PRODUCT.md:383/O74); Dispose
        //◆  is what actually ends it.
        //◆ Readiness, the two closed jobs, their qualified MP4s, reclamation and the resource series are
        //◆  background work no fixed pause can establish, so they are read only after Dispose, through
        //◆  the existing shipping --mega-final-wait course; the observer is joined on every path.
        //◇ A static page would repeat one frame for the whole span, so this page gets a small moving
        //◇  rectangle (the already-reviewed footage-motion pattern), never touching #greeting.
        [Fact]
        public void LongPhysicalCapture_EndsAtTheDefault20MinuteDeadlineAcrossSeparatedContinuedFailureWindows()
        {
            var runnerCase = StockRunnerCase.OwnStage();
            File.AppendAllText(new Uri(runnerCase.Page).LocalPath,
                "<style>@keyframes capture-motion{from{transform:translateX(0)}to{transform:translateX(24px)}}"
                + "#capture-motion{width:16px;height:16px;background:#a40;animation:capture-motion .5s linear infinite alternate}"
                + "</style><div id=\"capture-motion\"></div>", new UTF8Encoding(false));
            Dictionary<string, string> live = runnerCase.CompleteEnvironment();
            Assert.True(File.Exists(RequiredFailureVideoSettings(runnerCase)), "the owned stage policy was not written");
            Dictionary<string, string> read = runnerCase.CompleteEnvironment();

            string markerPath = runnerCase.NewFile("after-deadline-marker.txt");
            string nonce = Guid.NewGuid().ToString("N");
            string capturedExecution = null;
            string capturedActivation = null;
            StockRunnerAfterLabelObserver observer = null;
            Exception failure = null;

            var budget = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                SlimRun run = runnerCase.RunWithin(live,
                    reportPath =>
                    {
                        observer = new StockRunnerAfterLabelObserver(runnerCase, read, reportPath,
                            "after-deadline", LongCaptureLabelBoundMs, markerPath, nonce, "lc-runner-1",
                            "lc-script-1", "lc-attempt-1",
                            (caseArg, readArg, execution, activation) =>
                            {
                                //◆ Only the deadline witness may precede Dispose; everything background
                                //◆  waits for the post-Dispose final-wait course below.
                                AssertPreDisposeAcceptedDeadline(caseArg, readArg, execution, activation,
                                    false, DefaultExecutionDurationTicks);
                                capturedExecution = execution;
                                capturedActivation = activation;
                            });
                    },
                    LongCaptureJobBoundMs, LongCaptureStepsBudgetMs,
                    StockRunnerCase.Step("make"),
                    StockRunnerCase.Step("observe-clock", "activating"),
                    //◆ No duration override: the product's own default 20-minute deadline, unmodified.
                    StockRunnerCase.Step("call", "BeginExecution", "lc-attempt-1", "", "lc-invocation-1",
                        "lc-runner-1", "lc-script-1", "", "", ""),
                    StockRunnerCase.Step("observe-clock", "activated"),
                    StockRunnerCase.Step("call", "ExecutionIdentity"),
                    StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage, "1"),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                        "SetOperationTimeout", "\t" + LongCaptureColdSessionBoundMs),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                        "EstablishSession", runnerCase.Page),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "3", CourseGroup,
                        "ResetOperationTimeout", ""),
                    StockRunnerCase.Step("observe-clock", "established"),
                    //◆ The first real continued failure: wrong on purpose against the page's "Hello Mega".
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "4", CourseGroup,
                        "VerifyProperty", "#greeting\ttext\tGoodbye Mega"),
                    StockRunnerCase.Step("observe-clock", "failure-one"),
                    //◆ A real wide separation well inside the one 20-minute execution: a SlimSteps pause,
                    //◆  never an inferred or assumed interval.
                    StockRunnerCase.Step("pause",
                        LongCaptureSeparationPauseMs.ToString(CultureInfo.InvariantCulture)),
                    StockRunnerCase.Step("observe-clock", "before-failure-two"),
                    //◆ A different wrong value than the first, so neither row can be mistaken for a replay.
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "5", CourseGroup,
                        "VerifyProperty", "#greeting\ttext\tFarewell Mega"),
                    StockRunnerCase.Step("observe-clock", "failure-two"),
                    //◆ Past the default deadline: this pause reaches the deadline observation only, never
                    //◆  job readiness, which the post-Dispose final-wait course establishes instead.
                    StockRunnerCase.Step("pause",
                        LongCaptureSecondPauseMs.ToString(CultureInfo.InvariantCulture)),
                    StockRunnerCase.Step("observe-clock", "after-deadline"),
                    StockRunnerCase.Step("observe"),
                    StockRunnerCase.Step("await-marker", markerPath, nonce,
                        LongCaptureMarkerBoundMs.ToString(CultureInfo.InvariantCulture)),
                    StockRunnerCase.Step("observe-clock", "released"),
                    StockRunnerCase.Step("call", "Dispose"),
                    //◆ Only now: Dispose is what actually ends the host, never the deadline itself.
                    StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage,
                        LongCaptureHostExitBoundMs.ToString(CultureInfo.InvariantCulture)),
                    StockRunnerCase.Step("observe-clock", "host-exited"));
                budget.Stop();

                //◆ Joined here so the pre-Dispose oracle's own fault is the reported failure rather than
                //◆  a later null binding; the cleanup below joins again on every other path.
                Assert.NotNull(observer);
                observer.Stop();
                observer.Join(LongCaptureObserverJoinBoundMs);

                Assert.True(run.Launch.NormalCompletion, run.Describe());
                Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
                Assert.Null(run.Transport);
                //◆ Nine calls answer: make, BeginExecution, ExecutionIdentity, the five authored rows and
                //◆  Dispose.
                Assert.Equal(9, run.Answers.Length);
                Assert.False(string.IsNullOrEmpty(run.Answers[2]), run.Describe());
                Assert.StartsWith(PassedRow, run.Answers[3]);
                Assert.StartsWith(PassedRow, run.Answers[4]);
                Assert.StartsWith(PassedRow, run.Answers[5]);
                Assert.StartsWith(SlimException, run.Answers[6]);
                Assert.Contains("Failed", run.Answers[6]);
                Assert.StartsWith(SlimException, run.Answers[7]);
                Assert.Contains("Failed", run.Answers[7]);
                //◆ Answers[8] (Dispose) is deliberately unconstrained: the idempotent-retire contract's
                //◆  exact answer is not asserted; Transport/RunnerExit/Drained still bound owned cleanup.
                Assert.Equal("0", run.RunnerExit);
                Assert.True(run.Drained, run.Describe());

                //◆ The exact host observed live, just before Dispose, and its own later positively pinned
                //◆  exit: same pid and birth, never an absence read as one. Exit is attributed to Dispose's
                //◆  own retire frame, never to the deadline.
                SlimMember hostSeen = OnlyHost(run, runnerCase.RuntimeImage);
                string[] hostExit = HostExit(run);
                Assert.Equal("exited", hostExit[3]);
                Assert.Equal(hostSeen.Pid.ToString(CultureInfo.InvariantCulture), hostExit[0]);
                Assert.Equal(hostSeen.CreatedTicks.ToString(CultureInfo.InvariantCulture), hostExit[1]);
                Assert.NotNull(hostExit[4]);
                Assert.Null(hostExit[5]);

                //◆ The real separation: a Stopwatch-backed interval between two driver clock marks either
                //◆  side of the one pause, independent of any production clock or sample receipt.
                double observedSeparationMs = DriverClockObservation.MillisecondsBetween(
                    DriverClockObservation.Read(run.Report, "failure-one"),
                    DriverClockObservation.Read(run.Report, "before-failure-two"));
                Assert.True(observedSeparationMs >= LongCaptureSeparationPauseMs, "the observed driver span"
                    + " between the two failures was only " + observedSeparationMs + " ms: " + run.Describe());

                //◆ Same-domain driver floor only, no cross-domain arithmetic: real elapsed time since
                //◆  activation already exceeds the product's own 20-minute default by the time the public
                //◆  record was read.
                double toAfterDeadline = DriverClockObservation.MillisecondsBetween(
                    DriverClockObservation.Read(run.Report, "activating"),
                    DriverClockObservation.Read(run.Report, "after-deadline"));
                Assert.True(toAfterDeadline >= DefaultExecutionDurationTicks / TimeSpan.TicksPerMillisecond,
                    "only " + toAfterDeadline + " ms had actually elapsed before the pre-Dispose read: "
                        + run.Describe());

                //◆ The binding the observer's own Locate answered, reused rather than located again.
                Assert.False(string.IsNullOrEmpty(capturedExecution));
                Assert.False(string.IsNullOrEmpty(capturedActivation));
                SampleSummary samples;
                int pageCount;
                AssertPostDisposeLongCourseRecord(runnerCase, read, capturedExecution, capturedActivation,
                    out samples, out pageCount);
                WriteLongCaptureSummary(runnerCase, capturedExecution, observedSeparationMs, toAfterDeadline,
                    budget.ElapsedMilliseconds, samples, pageCount);
            }
            catch (Exception primary) { failure = primary; }
            finally
            {
                //◆ The owned Task is stopped and joined on every path, including a RunWithin that threw
                //◆  before the callback ever ran, so no observer outlives this Fact or launches a late
                //◆  review child into a case root the run owner is already inspecting.
                try
                {
                    if (observer != null)
                    {
                        observer.Stop();
                        observer.Join(LongCaptureObserverJoinBoundMs);
                    }
                }
                catch (Exception cleanup)
                {
                    failure = failure == null ? cleanup
                        : new AggregateException("this course failed and its observer was not fully confirmed",
                            failure, cleanup);
                }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        //◆ A 20-second BeginExecutionWithDuration override (the accepted minimum), not the default claim:
        //◆  it proves the same observer/pre-Dispose barrier mechanism in seconds, with no Chrome, failure
        //◆  or video job, so a disabled-timer or Dispose-elected-Deadline mutant REDs here cheaply before
        //◆  the expensive default course ever runs.
        [Fact]
        public void ShortOverrideDeadline_ElectsAcceptedFailedBeforeDisposeThenExitsNormally()
        {
            var runnerCase = new StockRunnerCase();
            Dictionary<string, string> live = runnerCase.CompleteEnvironment();
            Dictionary<string, string> read = runnerCase.CompleteEnvironment();

            string markerPath = runnerCase.NewFile("calibration-after-deadline-marker.txt");
            string nonce = Guid.NewGuid().ToString("N");
            StockRunnerAfterLabelObserver observer = null;
            Exception failure = null;

            try
            {
                SlimRun run = runnerCase.RunWithin(live,
                    reportPath =>
                    {
                        observer = new StockRunnerAfterLabelObserver(runnerCase, read, reportPath,
                            "after-deadline", CalibrationLabelBoundMs, markerPath, nonce, "cal-runner-1",
                            "cal-script-1", "cal-attempt-1",
                            (caseArg, readArg, execution, activation) =>
                                AssertPreDisposeAcceptedDeadline(caseArg, readArg, execution, activation, true,
                                    ShortOverrideDurationSeconds * TimeSpan.TicksPerSecond));
                    },
                    CalibrationJobBoundMs, CalibrationStepsBudgetMs,
                    StockRunnerCase.Step("make"),
                    StockRunnerCase.Step("call", "BeginExecutionWithDuration", "cal-attempt-1", "",
                        "cal-invocation-1", "cal-runner-1", "cal-script-1", "", "", "",
                        ShortOverrideDurationSeconds.ToString(CultureInfo.InvariantCulture)),
                    StockRunnerCase.Step("call", "ExecutionIdentity"),
                    StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage, "1"),
                    StockRunnerCase.Step("pause", "25000"),
                    StockRunnerCase.Step("observe-clock", "after-deadline"),
                    StockRunnerCase.Step("await-marker", markerPath, nonce,
                        CalibrationMarkerBoundMs.ToString(CultureInfo.InvariantCulture)),
                    StockRunnerCase.Step("call", "Dispose"),
                    StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage,
                        CalibrationHostExitBoundMs.ToString(CultureInfo.InvariantCulture)));

                Assert.NotNull(observer);
                observer.Stop();
                observer.Join(CalibrationObserverJoinBoundMs);

                Assert.True(run.Launch.NormalCompletion, run.Describe());
                Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
                Assert.Null(run.Transport);
                //◆ Four calls answer: make, BeginExecutionWithDuration, ExecutionIdentity, Dispose.
                Assert.Equal(4, run.Answers.Length);
                Assert.False(string.IsNullOrEmpty(run.Answers[2]), run.Describe());
                Assert.Equal("0", run.RunnerExit);
                Assert.True(run.Drained, run.Describe());
                string[] hostExit = HostExit(run);
                Assert.Equal("exited", hostExit[3]);
                Assert.NotNull(hostExit[4]);
                Assert.Null(hostExit[5]);
            }
            catch (Exception primary) { failure = primary; }
            finally
            {
                try
                {
                    if (observer != null)
                    {
                        observer.Stop();
                        observer.Join(CalibrationObserverJoinBoundMs);
                    }
                }
                catch (Exception cleanup)
                {
                    failure = failure == null ? cleanup
                        : new AggregateException("this course failed and its observer was not fully confirmed",
                            failure, cleanup);
                }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        //◆ The original execution cut ends a live request and owns its single timeout window.
        [Fact]
        public void ExecutionDeadline_CutsTheHeldNavigationAtItsOriginalCutoffWithOneTimeoutWindowAndNoReplay()
        {
            var runnerCase = StockRunnerCase.OwnStage();
            using (var navigation = new HeldLoopbackNavigation("<html><body>Held navigation</body></html>"))
            {
                Dictionary<string, string> live = runnerCase.CompleteEnvironment();
                Assert.True(File.Exists(RequiredFailureVideoSettings(runnerCase, "ExecutionTimeout")), "the owned stage policy was not written");
                Dictionary<string, string> read = runnerCase.CompleteEnvironment();
                string marker = runnerCase.NewFile("held-navigation-deadline-marker.txt");
                string nonce = Guid.NewGuid().ToString("N");
                StockRunnerAfterLabelObserver observer = null;
                Exception failure = null;
                string[] selection = null;
                string observedDeadline = null;

                try
                {
                    SlimRun run = runnerCase.RunWithin(live,
                        reportPath => observer = new StockRunnerAfterLabelObserver(runnerCase, read, reportPath,
                            "after-held-navigation", CalibrationLabelBoundMs, marker, nonce, "held-runner",
                            "held-script", "held-attempt", (owner, environment, execution, activation) =>
                            {
                                JsonElement observed;
                                try
                                {
                                    Assert.True(navigation.AwaitNavigationRequest(TimeSpan.Zero),
                                        "The authored navigation never reached the owned responder.");
                                    Assert.Equal("/" + navigation.NavigationNonce, navigation.RequestTarget);
                                    Assert.Null(navigation.AnswerAttemptedUtc);
                                    selection = new[] { "--execution", execution, "--activation", activation };
                                    var wait = System.Diagnostics.Stopwatch.StartNew();
                                    JsonElement overview;
                                    do
                                    {
                                        overview = ReadHeldNavigationReview(owner, environment, "overview", selection);
                                        if (overview.GetProperty("status").GetString() == "Found"
                                            && overview.GetProperty("overview").GetProperty("terminal").ValueKind
                                                != JsonValueKind.Null) break;
                                        Assert.True(wait.Elapsed < TimeSpan.FromSeconds(15),
                                            "The original deadline did not become durable before the response.");
                                        System.Threading.Thread.Sleep(50);
                                    } while (true);

                                    JsonElement beforeResponse = ReadHeldNavigationReview(owner, environment, "rows", selection);
                                    AssertAcceptedDeadlineTerminal(overview, beforeResponse, true,
                                        ShortOverrideDurationSeconds * TimeSpan.TicksPerSecond);
                                    JsonElement beforeResponseDeadline = HeldNavigationDeadline(beforeResponse);
                                    observedDeadline = beforeResponseDeadline.GetRawText();
                                    observed = beforeResponseDeadline.GetProperty("observed");
                                    JsonElement armed = overview.GetProperty("overview").GetProperty("activation")
                                        .GetProperty("deadline");
                                    Assert.Equal(armed.GetProperty("clockDomain").GetString(),
                                        observed.GetProperty("clockDomain").GetString());
                                    long elapsed = ReadTicks(observed, "receiptTick") - ReadTicks(armed, "armedMonotonicTick");
                                    long duration = ShortOverrideDurationSeconds * TimeSpan.TicksPerSecond;
                                    Assert.Equal(duration, ReadTicks(armed, "durationTicks"));
                                    Assert.InRange(elapsed, duration, duration + HeldDeadlineObservationAllowance.Ticks);
                                    Assert.True(navigation.RequestArrivedUtc.Value < observed.GetProperty("utcBefore").GetDateTimeOffset());
                                }
                                finally { navigation.AnswerNavigation(); }
                                Assert.True(navigation.AnswerAttemptedUtc.Value > observed.GetProperty("utcAfter").GetDateTimeOffset());
                                //◇ Retirement may close the socket before the late response can be written.
                            }),
                        CalibrationJobBoundMs, CalibrationStepsBudgetMs,
                        StockRunnerCase.Step("make"),
                        StockRunnerCase.Step("observe-clock", "before-held-activation"),
                        StockRunnerCase.Step("call", "BeginExecutionWithDuration", "held-attempt", "",
                            "held-invocation", "held-runner", "held-script", "", "", "",
                            ShortOverrideDurationSeconds.ToString(CultureInfo.InvariantCulture)),
                        StockRunnerCase.Step("call", "ExecutionIdentity"),
                        StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                            "SetOperationTimeout", "\t90000"),
                        StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                            "EstablishSession", runnerCase.Page),
                        StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "3", CourseGroup,
                            "Navigate", navigation.StartLocation),
                        StockRunnerCase.Step("observe-clock", "after-held-navigation"),
                        StockRunnerCase.Step("await-marker", marker, nonce,
                            CalibrationMarkerBoundMs.ToString(CultureInfo.InvariantCulture)),
                        StockRunnerCase.Step("call", "Dispose"),
                        StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage,
                            CalibrationHostExitBoundMs.ToString(CultureInfo.InvariantCulture)));

                    Assert.NotNull(observer);
                    observer.Stop();
                    observer.Join(CalibrationObserverJoinBoundMs);
                    Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
                    Assert.Null(run.Transport);
                    Assert.Equal(7, run.Answers.Length);
                    Assert.StartsWith(PassedRow, run.Answers[3]);
                    Assert.StartsWith(PassedRow, run.Answers[4]);
                    Assert.StartsWith(SlimException, run.Answers[5]);
                    Assert.Contains("the execution deadline ended this operation", run.Answers[5]);
                    Assert.Equal("0", run.RunnerExit);
                    Assert.True(run.Launch.NormalCompletion, run.Describe());
                    Assert.True(run.Drained, run.Describe());
                    Assert.InRange(DriverClockObservation.MillisecondsBetween(
                        DriverClockObservation.Read(run.Report, "before-held-activation"),
                        DriverClockObservation.Read(run.Report, "after-held-navigation")), 0, 60000);

                    CommandRun finalWait = runnerCase.Command(read, "--mega-final-wait", "--report-file",
                        runnerCase.NewFile("held-navigation-final-wait.txt"), "--execution", selection[1], selection[3],
                        "--timeout-seconds", FinalWaitTimeoutSeconds, "--poll-ms", "250");
                    Assert.True(finalWait.Launch.NormalCompletion && finalWait.Launch.SingleProcess, finalWait.Describe());
                    Assert.Equal(0, finalWait.Launch.ExitCode);

                    JsonElement rows = ReadHeldNavigationReview(runnerCase, read, "rows", selection);
                    CompletePage(rows);
                    JsonElement deadline = HeldNavigationDeadline(rows);
                    Assert.Equal(observedDeadline, deadline.GetRawText());
                    string deadlineId = deadline.GetProperty("identity").GetString();
                    JsonElement trigger = Assert.Single(rows.GetProperty("triggers").EnumerateArray()
                        .Where(item => item.GetProperty("class").GetString() == "ExecutionTimeout"));
                    Assert.Equal(deadlineId, trigger.GetProperty("lifecycleIdentity").GetString());
                    Assert.Equal(deadline.GetProperty("observed").GetRawText(),
                        trigger.GetProperty("observed").GetRawText());
                    string window = Assert.Single(rows.GetProperty("index").EnumerateArray()
                        .Where(item => item.GetProperty("role").GetString() == "VideoInput")
                        .SelectMany(item => item.GetProperty("windowIds").EnumerateArray())
                        .Select(id => id.GetString()).Distinct());
                    Assert.Equal("window-boundary-" + deadlineId + "-ExecutionTimeout", window);

                    JsonElement jobEntry = Assert.Single(rows.GetProperty("jobs").EnumerateArray());
                    JsonElement job = jobEntry.GetProperty("job");
                    Assert.Equal(window, Assert.Single(job.GetProperty("windowIds").EnumerateArray()).GetString());
                    JsonElement progress = jobEntry.GetProperty("progress");
                    Assert.Equal("Completed", progress.GetProperty("standing").GetString());
                    JsonElement artifact = Assert.Single(Roles(rows, "VideoOutput")).GetProperty("artifact");
                    Assert.Equal(job.GetProperty("jobId").GetString(), artifact.GetProperty("jobId").GetString());
                    Assert.Equal(progress.GetProperty("output").GetProperty("artifactId").GetString(),
                        artifact.GetProperty("artifactId").GetString());
                    Assert.Equal(VideoRules.Mp4V1RuleId, artifact.GetProperty("qualificationRule").GetString());
                    string outputPath = Produced(runnerCase.DataRoot, selection[1], artifact.GetProperty("relativePath").GetString());
                    using (FileStream output = File.OpenRead(outputPath))
                    {
                        Assert.Equal(artifact.GetProperty("content").GetProperty("length").GetString(),
                            output.Length.ToString(CultureInfo.InvariantCulture));
                        var signature = new byte[8];
                        Assert.Equal(signature.Length, output.Read(signature, 0, signature.Length));
                        Assert.Equal("ftyp", Encoding.ASCII.GetString(signature, 4, 4));
                    }

                    JsonElement[] navigationFacts = rows.GetProperty("timeline").EnumerateArray()
                        .Select(entry => entry.GetProperty("command"))
                        .Where(command => command.ValueKind != JsonValueKind.Null
                            && command.GetProperty("admission").GetProperty("meaning")
                                .GetProperty("originalCommand").GetString() == "Navigate").ToArray();
                    Assert.Single(navigationFacts.Select(command => command.GetProperty("admission")
                        .GetProperty("reference").GetProperty("admissionId").GetString()).Distinct());
                    Assert.Single(navigationFacts.Where(command => command.GetProperty("stage").GetString() == "Issued"));
                    Assert.DoesNotContain(navigationFacts, command => command.GetProperty("stage").GetString() == "Completed");
                    JsonElement uncertain = Assert.Single(navigationFacts.Where(command =>
                        command.GetProperty("stage").GetString() == "Uncertain"));
                    Assert.Equal("DeliveryUnconfirmed", uncertain.GetProperty("uncertainty").GetString());
                    JsonElement observation = uncertain.GetProperty("observations");
                    //◇ The clipped Playwright call and Mega's wait can report the same lapse in either order.
                    Assert.Contains(observation.GetProperty("providerCode").GetString(),
                        new[] { "call:Expired", "call:timeout" });
                    Assert.False(observation.GetProperty("effectObserved").GetBoolean());
                    Assert.False(observation.GetProperty("completionObserved").GetBoolean());
                    Assert.DoesNotContain(rows.GetProperty("triggers").EnumerateArray(),
                        item => item.GetProperty("class").GetString() == "BlockingFailure");
                    JsonElement finalOverview = ReadHeldNavigationReview(runnerCase, read, "overview", selection);
                    Assert.DoesNotContain(finalOverview.GetProperty("failureItems").GetProperty("items").EnumerateArray(),
                        item => item.GetProperty("kind").GetString() == "command-failed");
                    JsonElement readiness = finalOverview.GetProperty("readiness");
                    Assert.Equal("Published", readiness.GetProperty("kind").GetString());
                    JsonElement video = CompletenessItem(readiness.GetProperty("completeness"), "FailureVideo");
                    Assert.Equal("ExecutionTimeout", video.GetProperty("triggerClass").GetString());
                    Assert.Equal("Complete", video.GetProperty("standing").GetString());
                    Assert.Equal(0, navigation.RepeatedNonceRequests);
                }
                catch (Exception primary) { failure = primary; }
                finally
                {
                    try
                    {
                        if (observer != null)
                        {
                            observer.Stop();
                            observer.Join(CalibrationObserverJoinBoundMs);
                        }
                    }
                    catch (Exception cleanup)
                    {
                        failure = failure == null ? cleanup
                            : new AggregateException("The timeout course failed and its observer was not fully confirmed.",
                                failure, cleanup);
                    }
                }
                if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
            }
        }

        private static JsonElement ReadHeldNavigationReview(StockRunnerCase runnerCase,
            Dictionary<string, string> read, string view, string[] selection)
        {
            var arguments = new List<string> { "--mega-review", view, "--format", "json" };
            arguments.AddRange(selection);
            if (view == "rows") arguments.AddRange(new[] { "--max-items", "2048", "--max-bytes", "33554432" });
            CommandRun result = runnerCase.Command(read, arguments.ToArray());
            Assert.True(result.Launch.NormalCompletion && result.Launch.SingleProcess, result.Describe());
            Assert.Equal(0, result.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(result.Output))
                return document.RootElement.GetProperty("answer").Clone();
        }

        private static JsonElement HeldNavigationDeadline(JsonElement rows)
        {
            return Assert.Single(rows.GetProperty("timeline").EnumerateArray()
                .Select(entry => entry.GetProperty("lifecycle"))
                .Where(lifecycle => lifecycle.ValueKind != JsonValueKind.Null
                    && lifecycle.GetProperty("kind").GetString() == "Deadline"));
        }

        private static long ReadTicks(JsonElement element, string property)
        {
            return long.Parse(element.GetProperty(property).GetString(), CultureInfo.InvariantCulture);
        }


        //◆ The deadline-mechanism witness both Facts share: terminal Failed with a Lifecycle basis, the
        //◆  exact duration-override shape, and a raw Deadline lifecycle fact in the timeline -- read before
        //◆  Dispose. A disabled timer elects nothing here, so that mutant REDs on this assertion alone.
        private static void AssertAcceptedDeadlineTerminal(JsonElement overviewAnswer, JsonElement rowsAnswer,
            bool expectedOverridden, long expectedDurationTicks)
        {
            Assert.Equal("Found", overviewAnswer.GetProperty("status").GetString());
            JsonElement body = overviewAnswer.GetProperty("overview");
            JsonElement terminal = body.GetProperty("terminal");
            Assert.Equal("Failed", terminal.GetProperty("outcome").GetString());
            Assert.Equal("Lifecycle", terminal.GetProperty("basis").GetProperty("kind").GetString());
            JsonElement settings = body.GetProperty("activation").GetProperty("settings");
            Assert.Equal(expectedOverridden, settings.GetProperty("durationOverridden").GetBoolean());
            Assert.Equal(expectedDurationTicks, long.Parse(
                settings.GetProperty("executionDurationTicks").GetString(), CultureInfo.InvariantCulture));
            JsonElement timeline = rowsAnswer.GetProperty("timeline");
            Assert.NotEqual(JsonValueKind.Null, timeline.ValueKind);
            bool sawDeadlineFact = false;
            foreach (JsonElement entry in timeline.EnumerateArray())
            {
                JsonElement lifecycle = entry.GetProperty("lifecycle");
                if (lifecycle.ValueKind != JsonValueKind.Null
                    && lifecycle.GetProperty("kind").GetString() == "Deadline")
                    sawDeadlineFact = true;
            }
            Assert.True(sawDeadlineFact, "no Deadline lifecycle fact was found in the recorded timeline");
        }

        //◆ The one read that must precede Dispose, shared by both Facts: the accepted terminal and its own
        //◆  duration settings, plus the raw Deadline timeline fact. The rows page is item-bounded and
        //◆  claims no completeness -- the timeline is emitted before the index, so an item-bounded page
        //◆  still carries it, and nothing background is asserted here.
        private static void AssertPreDisposeAcceptedDeadline(StockRunnerCase runnerCase,
            Dictionary<string, string> read, string execution, string activation, bool expectedOverridden,
            long expectedDurationTicks)
        {
            CommandRun overview = runnerCase.Command(read, "--mega-review", "overview", "--execution", execution,
                "--activation", activation, "--format", "json");
            Assert.True(overview.Launch.NormalCompletion && overview.Launch.SingleProcess, overview.Describe());
            Assert.Equal(0, overview.Launch.ExitCode);
            CommandRun rows = runnerCase.Command(read, "--mega-review", "rows", "--execution", execution,
                "--activation", activation, "--format", "json", "--max-items", "200", "--max-bytes", "33554432");
            Assert.True(rows.Launch.NormalCompletion && rows.Launch.SingleProcess, rows.Describe());
            Assert.Equal(0, rows.Launch.ExitCode);
            using (JsonDocument overviewDocument = JsonDocument.Parse(overview.Output))
            using (JsonDocument rowsDocument = JsonDocument.Parse(rows.Output))
            {
                AssertAcceptedDeadlineTerminal(overviewDocument.RootElement.GetProperty("answer"),
                    rowsDocument.RootElement.GetProperty("answer"), expectedOverridden, expectedDurationTicks);
            }
        }

        //◆ The long course's own post-Dispose read, after the existing shipping --mega-final-wait course has
        //◆  actually resolved the background work: readiness, the two disjoint windows/jobs/qualified
        //◆  MP4s/stills/reclaim, and the full resource-series walk. No fixed pause stands in for any of it.
        private static void AssertPostDisposeLongCourseRecord(StockRunnerCase runnerCase,
            Dictionary<string, string> read, string execution, string activation, out SampleSummary samples,
            out int pageCount)
        {
            CommandRun wait = runnerCase.Command(read, "--mega-final-wait", "--report-file",
                runnerCase.NewFile("long-capture-final-wait.txt"), "--execution", execution, activation,
                "--timeout-seconds", FinalWaitTimeoutSeconds, "--poll-ms", "250");
            Assert.True(wait.Launch.NormalCompletion && wait.Launch.SingleProcess, wait.Describe());
            Assert.Equal(0, wait.Launch.ExitCode);

            CommandRun overview = runnerCase.Command(read, "--mega-review", "overview", "--execution", execution,
                "--activation", activation, "--format", "json");
            Assert.True(overview.Launch.NormalCompletion && overview.Launch.SingleProcess, overview.Describe());
            Assert.Equal(0, overview.Launch.ExitCode);
            //◆ Matches Root334's own count: two 400-frame windows plus timeline/triggers/jobs need well
            //◆  past the pair's 500-item budget; 2048 is sized to that actual known bound, not a guess.
            CommandRun rows = runnerCase.Command(read, "--mega-review", "rows", "--execution", execution,
                "--activation", activation, "--format", "json", "--max-items", "2048", "--max-bytes", "33554432");
            Assert.True(rows.Launch.NormalCompletion && rows.Launch.SingleProcess, rows.Describe());
            Assert.Equal(0, rows.Launch.ExitCode);

            JsonElement host;
            using (JsonDocument overviewDocument = JsonDocument.Parse(overview.Output))
            using (JsonDocument rowsDocument = JsonDocument.Parse(rows.Output))
            {
                JsonElement overviewAnswer = overviewDocument.RootElement.GetProperty("answer");
                JsonElement rowsAnswer = rowsDocument.RootElement.GetProperty("answer");
                Assert.Equal("Found", overviewAnswer.GetProperty("status").GetString());
                CompletePage(rowsAnswer);

                JsonElement readiness = overviewAnswer.GetProperty("readiness");
                Assert.Equal("Published", readiness.GetProperty("kind").GetString());
                Assert.Equal(0, readiness.GetProperty("pending").GetArrayLength());
                Assert.Equal(0, readiness.GetProperty("pendingJobs").GetArrayLength());
                Assert.Equal("None", readiness.GetProperty("unavailable").GetString());
                JsonElement completeness = readiness.GetProperty("completeness");
                Assert.Equal("Complete", CompletenessItem(completeness, "ResourceSeries")
                    .GetProperty("standing").GetString());
                JsonElement videoItem = CompletenessItem(completeness, "FailureVideo");
                Assert.Equal("ContinuedFailure", videoItem.GetProperty("triggerClass").GetString());
                Assert.Equal("Complete", videoItem.GetProperty("standing").GetString());
                host = overviewAnswer.GetProperty("overview").GetProperty("activation").GetProperty("host").Clone();

                //◆ Two real failures separated far beyond lead-in+budget stay two disjoint windows and
                //◆  two separately closed jobs, never a merged union (the overlap case is 277's own claim).
                JsonElement jobs = rowsAnswer.GetProperty("jobs");
                Assert.Equal(2, jobs.GetArrayLength());
                var jobIds = new List<string>();
                var ownedWindows = new List<string>();
                foreach (JsonElement entry in jobs.EnumerateArray())
                {
                    JsonElement job = entry.GetProperty("job");
                    string jobId = job.GetProperty("jobId").GetString();
                    Assert.False(string.IsNullOrEmpty(jobId));
                    Assert.DoesNotContain(jobId, jobIds);
                    jobIds.Add(jobId);
                    JsonElement progress = entry.GetProperty("progress");
                    Assert.NotEqual(JsonValueKind.Null, progress.ValueKind);
                    Assert.Equal("Completed", progress.GetProperty("standing").GetString());
                    JsonElement output = progress.GetProperty("output");
                    Assert.NotEqual(JsonValueKind.Null, output.ValueKind);
                    Assert.Equal(jobId, output.GetProperty("jobId").GetString());
                    JsonElement windowIds = job.GetProperty("windowIds");
                    Assert.NotEqual(JsonValueKind.Null, windowIds.ValueKind);
                    Assert.Equal(1, windowIds.GetArrayLength());
                    string windowId = windowIds[0].GetString();
                    Assert.DoesNotContain(windowId, ownedWindows);
                    ownedWindows.Add(windowId);
                }

                List<JsonElement> outputs = Roles(rowsAnswer, "VideoOutput");
                Assert.Equal(2, outputs.Count);
                var seenArtifacts = new List<string>();
                foreach (JsonElement indexed in outputs)
                {
                    Assert.Equal("Unknown", indexed.GetProperty("availability").GetString());
                    JsonElement artifact = indexed.GetProperty("artifact");
                    Assert.NotEqual(JsonValueKind.Null, artifact.ValueKind);
                    Assert.Contains(artifact.GetProperty("jobId").GetString(), jobIds);
                    Assert.Equal(VideoRules.Mp4V1RuleId,
                        artifact.GetProperty("qualificationRule").GetString());
                    string relativePath = artifact.GetProperty("relativePath").GetString();
                    Assert.DoesNotContain(relativePath, seenArtifacts);
                    seenArtifacts.Add(relativePath);
                    string length = artifact.GetProperty("content").GetProperty("length").GetString();
                    string produced = Produced(runnerCase.DataRoot, execution, relativePath);
                    byte[] bytes = File.ReadAllBytes(produced);
                    Assert.Equal(bytes.Length.ToString(CultureInfo.InvariantCulture), length);
                    Assert.True(bytes.Length > 12,
                        "the encoded output is too small to carry a container: " + produced);
                    Assert.Equal("ftyp", Encoding.ASCII.GetString(bytes, 4, 4));
                }
                Assert.Equal(0, Roles(rowsAnswer, "AdmittedStill").Count);

                //◆ No source frame identity is shared between the two windows: every indexed input names
                //◆  exactly one window, so a frame belonging to both would surface as a length-2 array
                //◆  rather than ever reaching the intersection below.
                List<JsonElement> inputs = Roles(rowsAnswer, "VideoInput");
                Assert.True(inputs.Count > 0,
                    "neither accepted job named a source frame among the indexed inputs");
                var framesByWindow = new Dictionary<string, List<string>>();
                foreach (string window in ownedWindows) framesByWindow[window] = new List<string>();
                foreach (JsonElement input in inputs)
                {
                    JsonElement windowIds = input.GetProperty("windowIds");
                    Assert.NotEqual(JsonValueKind.Null, windowIds.ValueKind);
                    Assert.Equal(1, windowIds.GetArrayLength());
                    string windowId = windowIds[0].GetString();
                    Assert.Contains(windowId, ownedWindows);
                    framesByWindow[windowId].Add(input.GetProperty("identity").GetString());
                }
                Assert.NotEmpty(framesByWindow[ownedWindows[0]]);
                Assert.NotEmpty(framesByWindow[ownedWindows[1]]);
                Assert.Empty(framesByWindow[ownedWindows[0]].Intersect(framesByWindow[ownedWindows[1]])
                    .ToArray());

                //◆ Reclamation follows both verified completions and nothing else.
                string frames = Path.Combine(runnerCase.DataRoot, execution.ToLowerInvariant(), "frames");
                Assert.Empty(Directory.Exists(frames) ? Directory.GetFiles(frames, "frame-*.jpg")
                    : new string[0]);
            }

            samples = ReadAllSamples(runnerCase, read, execution, activation, host, out pageCount);
            //◆ A genuine multi-page walk, not merely a present-but-unexercised helper: this long course's
            //◆  own series (~1199 samples) is expected to outgrow one 500-item page, unlike the short pair's.
            Assert.True(pageCount > 1, "the long course's own series stayed on one page (" + pageCount
                + "); expected a genuine multi-page walk");
        }

        //◆ The three authored rows exactly as every arm issues them: session established, verification
        //◆ failed, session ended (continuation permitted), with no fourth answered row.
        private static void AuthoredResults(SlimRun run)
        {
            Assert.Equal(PassedRow, run.Answers[3]);
            Assert.StartsWith(SlimException, run.Answers[4]);
            Assert.Contains("Failed", run.Answers[4]);
            Assert.Equal(PassedRow, run.Answers[5]);
        }

        //◆ This case's own default profile plus a Required FailureVideo for the class a failing
        //◆  VerifyProperty actually produces: AuthoredCommandRules classifies it ContinuationPermitted, whose
        //◆  own trigger class is ContinuedFailure. The obligation line precedes end; every other term,
        //◆  including the zero worker-idle bound, stays this profile's own.
        private static string RequiredFailureVideoSettings(StockRunnerCase runnerCase, string trigger = "ContinuedFailure")
        {
            var lines = new List<string>(StockRunnerCase.EvidenceSettings);
            lines.Insert(lines.Count - 1, "obligation=FailureVideo,Required," + trigger);
            string path = runnerCase.NewFile("evidence-settings-failure-video.txt");
            File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            return path;
        }

        //◆ The one owned member whose image is this case's own shipping runtime; a different count is this
        //◆  observation's own failure rather than a host identity.
        private static SlimMember OnlyHost(SlimRun run, string image)
        {
            SlimMember found = null;
            foreach (SlimMember member in run.Observations[0].Members)
            {
                if (!string.Equals(member.Image, image, StringComparison.OrdinalIgnoreCase)) continue;
                Assert.Null(found);
                found = member;
            }
            Assert.NotNull(found);
            return found;
        }

        //◆ The final exit observation's six fields, after proving it names the exact earlier live pin:
        //◆  pid, creation UTC ticks, waited milliseconds, standing, exit code and reason.
        private static string[] HostExit(SlimRun run)
        {
            string[] pinned = null;
            string[] found = null;
            foreach (string line in run.Report)
            {
                if (!line.StartsWith("host-exit ", StringComparison.Ordinal)) continue;
                string[] fields = line.Split(' ');
                Assert.Equal(7, fields.Length);
                var observed = new string[6];
                for (int at = 0; at < observed.Length; at++) observed[at] = ChildText.Decode(fields[at + 1]);
                if (pinned == null) pinned = observed;
                else { Assert.Null(found); found = observed; }
            }
            Assert.NotNull(pinned);
            Assert.NotNull(found);
            Assert.Equal("running", pinned[3]);
            Assert.Null(pinned[4]);
            Assert.Null(pinned[5]);
            Assert.Equal(pinned[0], found[0]);
            Assert.Equal(pinned[1], found[1]);
            return found;
        }

        //◆ The activation this execution actually recorded, located by its execution alone.
        private static string Activation(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string execution)
        {
            CommandRun locate = runnerCase.Command(read,
                "--mega-review", "locate", "--execution", execution, "--max-items", "2",
                "--max-bytes", "1048576", "--format", "json");
            Assert.True(locate.Launch.NormalCompletion && locate.Launch.SingleProcess, locate.Describe());
            Assert.Equal(0, locate.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(locate.Output))
            {
                JsonElement items = document.RootElement.GetProperty("answer").GetProperty("items");
                Assert.Equal(1, items.GetArrayLength());
                JsonElement binding = items[0].GetProperty("binding");
                Assert.Equal(execution, binding.GetProperty("executionId").GetString());
                string activation = binding.GetProperty("activationId").GetString();
                Assert.False(string.IsNullOrEmpty(activation), locate.Describe());
                return activation;
            }
        }

        //◆ Common command-outcome, readiness and resource-counter claims that hold for either arm: this
        //◆  read-only final-wait never starts work, and both reach the same accepted-source/outcome shape.
        private static CommonRead ReadCommon(ArmResult arm)
        {
            CommandRun wait = arm.Case.Command(arm.Read, "--mega-final-wait", "--report-file",
                arm.Case.NewFile("final-wait-" + arm.Label + ".txt"), "--execution", arm.Execution,
                arm.Activation, "--timeout-seconds", "45", "--poll-ms", "250");
            Assert.True(wait.Launch.NormalCompletion && wait.Launch.SingleProcess, wait.Describe());
            Assert.Equal(0, wait.Launch.ExitCode);

            CommandRun overview = arm.Case.Command(arm.Read, "--mega-review", "overview", "--execution",
                arm.Execution, "--activation", arm.Activation, "--format", "json");
            Assert.True(overview.Launch.NormalCompletion && overview.Launch.SingleProcess, overview.Describe());
            Assert.Equal(0, overview.Launch.ExitCode);
            JsonDocument overviewDocument = JsonDocument.Parse(overview.Output);
            JsonElement overviewAnswer = overviewDocument.RootElement.GetProperty("answer");
            Assert.Equal("Found", overviewAnswer.GetProperty("status").GetString());
            JsonElement readiness = overviewAnswer.GetProperty("readiness");
            Assert.Equal("Published", readiness.GetProperty("kind").GetString());
            Assert.Equal(0, readiness.GetProperty("pending").GetArrayLength());
            Assert.Equal(0, readiness.GetProperty("pendingJobs").GetArrayLength());
            Assert.Equal("None", readiness.GetProperty("unavailable").GetString());
            JsonElement body = overviewAnswer.GetProperty("overview");
            JsonElement terminal = body.GetProperty("terminal");
            Assert.Equal("Failed", terminal.GetProperty("outcome").GetString());
            Assert.Equal("Lifecycle", terminal.GetProperty("basis").GetProperty("kind").GetString());
            JsonElement local = body.GetProperty("localPublication");
            Assert.NotEqual(JsonValueKind.Null, local.ValueKind);
            Assert.Equal("Verified", local.GetProperty("standing").GetString());
            JsonElement host = body.GetProperty("activation").GetProperty("host");

            JsonDocument rowsDocument;
            JsonElement rowsAnswer = ReadAllRows(arm.Case, arm.Read, arm.Execution, arm.Activation,
                out rowsDocument);

            int pageCount;
            SampleSummary samples = ReadAllSamples(arm.Case, arm.Read, arm.Execution, arm.Activation, host,
                out pageCount);
            //◆ This short pair's own series still fits its original single-page completeness claim; the
            //◆  generic multi-page walk a long course needs must not narrow this discriminating oracle.
            Assert.Equal(1, pageCount);
            return new CommonRead(overviewDocument, overviewAnswer, rowsDocument, rowsAnswer, samples);
        }

        //◆ Walks the published Rows view across however many admitted pages a real course produces, following
        //◆  --after until it answers Found with fault None, so a dense corpus's full row set is read with no
        //◆  hidden truncation; a short arm's Rows view still completes in its own single page. Per the contract
        //◆  (ReviewRetrieval's own Build): status Partial with fault None, carrying a continuation, is a lawful
        //◆  intermediate page here -- at least one of the five row groups (timeline/index/jobs/triggers/gaps)
        //◆  is genuinely unestablished on that page (its own named reason: the Commands or Evidence source was
        //◆  not fully read within this page's bound), never a fault. The terminal page (after == null) must be
        //◆  Found with fault None and zero unestablished groups. No entry's own identity may repeat across pages
        //◆  and the one bound source must stay identical throughout; every established entry from every page is
        //◆  joined, in page order, into one merged answer so downstream jobs/index/timeline/trigger/gap readers
        //◆  see the whole course exactly as if it had fit in one page.
        //◇ MaxRowsPages is this test's own runaway guard, never a production page-count promise. Each per-page
        //◇  JsonDocument is disposed once its entries are copied into the merged writer; only the final merged
        //◇  document is returned, kept alive exactly as the prior single-page RowsDocument always was.
        private static JsonElement ReadAllRows(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string execution, string activation, out JsonDocument document)
        {
            const int MaxRowsPages = 50;
            var pages = new List<JsonDocument>();
            try
            {
                var timeline = new List<JsonElement>();
                var index = new List<JsonElement>();
                var jobs = new List<JsonElement>();
                var triggers = new List<JsonElement>();
                var gaps = new List<JsonElement>();
                var seen = new HashSet<string>();
                long unknownExcluded = 0;
                JsonElement source = default(JsonElement);
                JsonElement applied = default(JsonElement);
                string sourceText = null;
                string after = null;
                var cursors = new List<string>();
                int page = 0;
                while (true)
                {
                    page++;
                    Assert.True(page <= MaxRowsPages, "the rows view did not complete within " + MaxRowsPages
                        + " pages");
                    var arguments = new List<string> { "--mega-review", "rows", "--execution", execution,
                        "--activation", activation, "--format", "json", "--max-items", "200",
                        "--max-bytes", "1048576" };
                    if (after != null) { arguments.Add("--after"); arguments.Add(after); }
                    CommandRun run = runnerCase.Command(read, arguments.ToArray());
                    Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                    Assert.Equal(0, run.Launch.ExitCode);
                    JsonDocument pageDocument = JsonDocument.Parse(run.Output);
                    pages.Add(pageDocument);
                    JsonElement answer = pageDocument.RootElement.GetProperty("answer");

                    Assert.Equal("None", answer.GetProperty("fault").GetString());
                    string status = answer.GetProperty("status").GetString();
                    JsonElement pageSource = answer.GetProperty("source");
                    string pageSourceText = pageSource.GetRawText();
                    if (sourceText == null)
                    {
                        sourceText = pageSourceText;
                        source = pageSource;
                        applied = answer.GetProperty("applied");
                    }
                    else Assert.Equal(sourceText, pageSourceText);

                    int unestablished = MergeGroup(answer, "timeline", timeline, seen, TimelinePositionKey)
                        + MergeGroup(answer, "index", index, seen, IdentityKey)
                        + MergeGroup(answer, "jobs", jobs, seen, JobIdKey)
                        + MergeGroup(answer, "triggers", triggers, seen, IdentityKey)
                        + MergeGroup(answer, "gaps", gaps, seen, IdentityKey);
                    if (status == "Found") Assert.Equal(0, unestablished);
                    else { Assert.Equal("Partial", status); Assert.True(unestablished > 0, answer.GetRawText()); }
                    unknownExcluded += answer.GetProperty("unknownExcluded").GetInt64();

                    JsonElement continuation = answer.GetProperty("after");
                    if (continuation.ValueKind == JsonValueKind.Null)
                    {
                        Assert.Equal("Found", status);
                        break;
                    }
                    string next = continuation.GetString();
                    Assert.False(string.IsNullOrEmpty(next), answer.GetRawText());
                    Assert.DoesNotContain(next, cursors);
                    cursors.Add(next);
                    after = next;
                }

                using (var stream = new MemoryStream())
                {
                    using (var writer = new Utf8JsonWriter(stream))
                    {
                        //◆ Wrapped in the same "{"answer":...}" envelope every real page already carries, so
                        //◆  this merged document hands back a genuine top-level "answer" property exactly like
                        //◆  a real page's RootElement does, with no second parse and no second owned document.
                        writer.WriteStartObject();
                        writer.WritePropertyName("answer");
                        writer.WriteStartObject();
                        writer.WriteString("status", "Found");
                        writer.WriteString("fault", "None");
                        writer.WriteNull("reason");
                        writer.WritePropertyName("source"); source.WriteTo(writer);
                        writer.WritePropertyName("applied"); applied.WriteTo(writer);
                        WriteGroup(writer, "timeline", timeline);
                        WriteGroup(writer, "index", index);
                        WriteGroup(writer, "jobs", jobs);
                        WriteGroup(writer, "triggers", triggers);
                        WriteGroup(writer, "gaps", gaps);
                        writer.WriteString("unknownExcluded",
                            unknownExcluded.ToString(CultureInfo.InvariantCulture));
                        writer.WriteNull("after");
                        writer.WriteEndObject();
                        writer.WriteEndObject();
                    }
                    document = JsonDocument.Parse(stream.ToArray());
                }
                return document.RootElement.GetProperty("answer");
            }
            finally
            {
                foreach (JsonDocument pageDocument in pages) pageDocument.Dispose();
            }
        }

        private static void WriteGroup(Utf8JsonWriter writer, string name, List<JsonElement> entries)
        {
            writer.WritePropertyName(name);
            writer.WriteStartArray();
            foreach (JsonElement entry in entries) entry.WriteTo(writer);
            writer.WriteEndArray();
        }

        //◆ One row group, taken whole into the running merge when this page established it (an array), with
        //◆  no action when this page left it unestablished (null, counted by the caller instead); any other
        //◆  shape is a decode defect, never silently accepted. Returns 1 if this page left the group
        //◆  unestablished, 0 if it merged entries from it, so the caller's own Found/Partial check sums the
        //◆  same five calls the production reason text itself enumerates.
        private static int MergeGroup(JsonElement answer, string name, List<JsonElement> into,
            HashSet<string> seen, Func<JsonElement, string> keyOf)
        {
            JsonElement group = answer.GetProperty(name);
            if (group.ValueKind == JsonValueKind.Null) return 1;
            Assert.Equal(JsonValueKind.Array, group.ValueKind);
            foreach (JsonElement entry in group.EnumerateArray())
            {
                string key = name + ":" + keyOf(entry);
                Assert.True(seen.Add(key), "a duplicate " + name + " entry crossed pages: " + key);
                into.Add(entry);
            }
            return 0;
        }

        private static string IdentityKey(JsonElement entry) { return entry.GetProperty("identity").GetString(); }
        private static string JobIdKey(JsonElement entry)
        {
            return entry.GetProperty("job").GetProperty("jobId").GetString();
        }
        private static string TimelinePositionKey(JsonElement entry)
        {
            return entry.GetProperty("stream").GetString() + "#"
                + entry.GetProperty("position").GetInt64().ToString(CultureInfo.InvariantCulture);
        }

        //◆ Walks the published series across however many admitted pages a real course produces, following
        //◆  --after until it answers null, so a long capture's full sample set is read with no hidden
        //◆  truncation; a short course's series still fits in its own single page. Per the contract
        //◆  (ReviewRetrieval's own paging rule): the terminal page (after == null) must be Found with
        //◆  fault None. An intermediate page (after != null) is lawfully either Found with fault None --
        //◆  the sweep reached the end of the source while only the item bound filled the page, which the
        //◆  fold filling does not stop -- or Partial with fault Capacity, cut short by its byte bound. Any
        //◆  other status, on any page, still fails rather than being silently accepted. pageCount lets a
        //◆  caller assert its own completeness shape (one page, or genuinely more than one).
        //◇ MaxSeriesPages is this test's own runaway guard, never a production page-count promise.
        private static SampleSummary ReadAllSamples(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string execution, string activation, JsonElement host, out int pageCount)
        {
            const int MaxSeriesPages = 50;
            var pages = new List<JsonDocument>();
            try
            {
                var all = new List<JsonElement>();
                int gapCount = 0;
                string after = null;
                int page = 0;
                while (true)
                {
                    page++;
                    Assert.True(page <= MaxSeriesPages, "the series did not terminate within " + MaxSeriesPages
                        + " pages");
                    var arguments = new List<string>
                    {
                        "--mega-review", "series", "--execution", execution, "--activation", activation,
                        "--format", "json", "--max-items", "500", "--max-bytes", "4194304",
                    };
                    if (after != null) { arguments.Add("--after"); arguments.Add(after); }
                    CommandRun series = runnerCase.Command(read, arguments.ToArray());
                    Assert.True(series.Launch.NormalCompletion && series.Launch.SingleProcess, series.Describe());
                    Assert.Equal(0, series.Launch.ExitCode);
                    JsonDocument document = JsonDocument.Parse(series.Output);
                    pages.Add(document);
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    string status = answer.GetProperty("status").GetString();
                    string fault = answer.GetProperty("fault").GetString();
                    foreach (JsonElement sample in answer.GetProperty("samples").EnumerateArray()) all.Add(sample);
                    gapCount += answer.GetProperty("gaps").GetArrayLength();
                    JsonElement afterElement = answer.GetProperty("after");
                    after = afterElement.ValueKind == JsonValueKind.Null ? null : afterElement.GetString();
                    if (after == null) Assert.True(status == "Found" && fault == "None",
                        "the terminal series page was status=" + status + " fault=" + fault);
                    else Assert.True((status == "Found" && fault == "None")
                        || (status == "Partial" && fault == "Capacity"),
                        "an intermediate series page was status=" + status + " fault=" + fault);
                    if (after == null) break;
                }
                pageCount = page;
                return AssertMeaningfulResourceSamples(all, host, gapCount);
            }
            finally
            {
                foreach (JsonDocument document in pages) document.Dispose();
            }
        }

        //◆ One small plain JSON summary beside this case's own files: the actual observed separation and
        //◆  whole driver-clock span, the whole run's elapsed wall time, and the published sample/observation
        //◆  counts, ranges and any disclosed gaps. No bar is invented; this is a record of what was measured.
        private static void WriteLongCaptureSummary(StockRunnerCase runnerCase, string execution,
            double observedSeparationMs, double observedWholeSpanMs, long elapsedMs, SampleSummary samples,
            int pageCount)
        {
            string path = runnerCase.NewFile("long-capture-summary.json");
            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
            using (var writer = new Utf8JsonWriter(stream))
            {
                writer.WriteStartObject();
                writer.WriteString("execution", execution);
                writer.WriteNumber("observedSeparationMs", observedSeparationMs);
                writer.WriteNumber("observedWholeSpanMs", observedWholeSpanMs);
                writer.WriteNumber("elapsedMs", elapsedMs);
                writer.WriteNumber("sampleCount", samples.SampleCount);
                writer.WriteNumber("pageCount", pageCount);
                writer.WriteNumber("cpuShareObservations", samples.CpuObservations);
                writer.WriteNumber("cpuShareMinPercent", samples.MinCpuSharePercent);
                writer.WriteNumber("cpuShareMaxPercent", samples.MaxCpuSharePercent);
                writer.WriteNumber("cpuShareMeanPercent", samples.MeanCpuSharePercent);
                writer.WriteNumber("memoryInUseMinBytes", samples.MinMemoryInUseBytes);
                writer.WriteNumber("memoryInUseMaxBytes", samples.MaxMemoryInUseBytes);
                writer.WriteNumber("gapCount", samples.GapCount);
                writer.WriteEndObject();
            }
        }

        //◆ One whole page: Found alone does not establish completeness, so a null continuation is required.
        private static void CompletePage(JsonElement answer)
        {
            Assert.Equal("Found", answer.GetProperty("status").GetString());
            Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
        }

        private static void AssertVideoArm(ArmResult video)
        {
            CommonRead read = ReadCommon(video);
            JsonElement body = read.OverviewAnswer.GetProperty("overview");
            JsonElement completeness = read.OverviewAnswer.GetProperty("readiness").GetProperty("completeness");
            Assert.Equal("Complete", CompletenessItem(completeness, "ResourceSeries")
                .GetProperty("standing").GetString());
            JsonElement videoItem = CompletenessItem(completeness, "FailureVideo");
            Assert.Equal("ContinuedFailure", videoItem.GetProperty("triggerClass").GetString());
            //◆ The required footage was actually produced, never a weakened accept-zero-video expectation.
            Assert.Equal("Complete", videoItem.GetProperty("standing").GetString());

            JsonElement jobs = read.RowsAnswer.GetProperty("jobs");
            Assert.Equal(1, jobs.GetArrayLength());
            JsonElement entry = jobs[0];
            string jobId = entry.GetProperty("job").GetProperty("jobId").GetString();
            Assert.False(string.IsNullOrEmpty(jobId));
            JsonElement progress = entry.GetProperty("progress");
            Assert.NotEqual(JsonValueKind.Null, progress.ValueKind);
            Assert.Equal("Completed", progress.GetProperty("standing").GetString());
            JsonElement output = progress.GetProperty("output");
            Assert.NotEqual(JsonValueKind.Null, output.ValueKind);
            Assert.Equal(jobId, output.GetProperty("jobId").GetString());

            //◆ Exactly one indexed video output, availability Unknown because a rows read never stats or
            //◆  fetches a payload, and a worker-written artifact carries no command.
            List<JsonElement> outputs = Roles(read.RowsAnswer, "VideoOutput");
            Assert.Equal(1, outputs.Count);
            JsonElement indexed = outputs[0];
            Assert.Equal("Unknown", indexed.GetProperty("availability").GetString());
            JsonElement artifact = indexed.GetProperty("artifact");
            Assert.NotEqual(JsonValueKind.Null, artifact.ValueKind);
            Assert.Equal(JsonValueKind.Null, artifact.GetProperty("command").ValueKind);
            Assert.Equal(jobId, artifact.GetProperty("jobId").GetString());
            Assert.Equal(VideoRules.Mp4V1RuleId, artifact.GetProperty("qualificationRule").GetString());
            Assert.Equal(output.GetProperty("artifactId").GetString(), artifact.GetProperty("artifactId").GetString());
            //◆ No stills were requested for this case's own obligations, so none may be presented.
            Assert.Equal(0, Roles(read.RowsAnswer, "AdmittedStill").Count);

            //◆ The source frame(s) this job actually names, by the record's own window membership rather
            //◆  than by this case guessing a file: every VideoInput row's own windowIds must belong to this
            //◆  accepted job, never an unrelated or unbound window.
            JsonElement jobWindows = entry.GetProperty("job").GetProperty("windowIds");
            Assert.NotEqual(JsonValueKind.Null, jobWindows.ValueKind);
            var ownedWindows = new List<string>();
            foreach (JsonElement windowId in jobWindows.EnumerateArray()) ownedWindows.Add(windowId.GetString());
            List<JsonElement> inputs = Roles(read.RowsAnswer, "VideoInput");
            Assert.True(inputs.Count > 0, "the accepted job named no source frame among the indexed inputs");
            foreach (JsonElement input in inputs)
            {
                JsonElement windowIds = input.GetProperty("windowIds");
                Assert.NotEqual(JsonValueKind.Null, windowIds.ValueKind);
                Assert.Equal(1, windowIds.GetArrayLength());
                Assert.Contains(windowIds[0].GetString(), ownedWindows);
            }

            string relativePath = artifact.GetProperty("relativePath").GetString();
            string length = artifact.GetProperty("content").GetProperty("length").GetString();
            string sha256 = artifact.GetProperty("content").GetProperty("sha256").GetString();
            string produced = Produced(video.Case.DataRoot, video.Execution, relativePath);
            byte[] bytes = File.ReadAllBytes(produced);
            Assert.Equal(bytes.Length.ToString(CultureInfo.InvariantCulture), length);
            Assert.False(string.IsNullOrEmpty(sha256), produced);
            //◆ A supported MediaFoundation output, by its own container signature rather than its name.
            Assert.True(bytes.Length > 12, "the encoded output is too small to carry a container: " + produced);
            Assert.Equal("ftyp", Encoding.ASCII.GetString(bytes, 4, 4));

            //◆ Reclamation follows the verified completion and nothing else: this execution's own promised
            //◆  frames, once present, are gone once that output stands.
            string frames = Path.Combine(video.Case.DataRoot, video.Execution.ToLowerInvariant(), "frames");
            Assert.Empty(Directory.Exists(frames) ? Directory.GetFiles(frames, "frame-*.jpg") : new string[0]);

            video.Samples = read.Samples;
            video.ArtifactBytes = bytes.Length;
            video.JobCount = 1;
        }

        private static void AssertNoVideoArm(ArmResult none)
        {
            CommonRead read = ReadCommon(none);
            JsonElement completeness = read.OverviewAnswer.GetProperty("readiness").GetProperty("completeness");
            Assert.Equal("Complete", CompletenessItem(completeness, "ResourceSeries")
                .GetProperty("standing").GetString());

            Assert.Equal(0, read.RowsAnswer.GetProperty("jobs").GetArrayLength());
            Assert.Equal(0, Roles(read.RowsAnswer, "VideoOutput").Count);
            Assert.Equal(0, Roles(read.RowsAnswer, "VideoInput").Count);
            Assert.Equal(0, Roles(read.RowsAnswer, "AdmittedStill").Count);

            //◆ No obligation of any kind means no frame buffer ever begins, so this execution's own frame
            //◆  folder never exists at all.
            string frames = Path.Combine(none.Case.DataRoot, none.Execution.ToLowerInvariant(), "frames");
            Assert.False(Directory.Exists(frames), "a no-video arm produced a frames folder: " + frames);

            none.Samples = read.Samples;
            none.ArtifactBytes = 0;
            none.JobCount = 0;
        }

        //◆ The one named completeness item of this source; absent is a real failure, not a skip.
        private static JsonElement CompletenessItem(JsonElement completeness, string source)
        {
            foreach (JsonElement item in completeness.GetProperty("items").EnumerateArray())
                if (item.GetProperty("source").GetString() == source) return item;
            Assert.True(false, "no completeness item named " + source + ": " + completeness);
            return default;
        }

        //◆ The index entries of one role, in page order.
        private static List<JsonElement> Roles(JsonElement answer, string role)
        {
            var found = new List<JsonElement>();
            foreach (JsonElement entry in answer.GetProperty("index").EnumerateArray())
                if (entry.GetProperty("role").GetString() == role) found.Add(entry);
            return found;
        }

        //◆ An artifact's relative path is execution-relative by its producing contract, so it resolves under
        //◆  one root and that execution's own folder and nowhere else.
        private static string Produced(string root, string execution, string relativePath)
        {
            Assert.False(string.IsNullOrEmpty(relativePath));
            Assert.False(Path.IsPathRooted(relativePath), "an artifact path is relative: " + relativePath);
            string resolved = Path.Combine(root, execution.ToLowerInvariant(), relativePath.Replace('/', '\\'));
            Assert.True(File.Exists(resolved), "the execution-relative artifact names no file: " + resolved);
            return resolved;
        }

        //◆ Walks the published series' samples, already collected by the caller across however many pages
        //◆  were needed. Machine-level fields (cpuBusyTime/cpuCapacityTime/
        //◆ memoryInUseBytes/memoryAvailableBytes/freeDiskBytes) and every own-process counter never depend
        //◆ on a prior sample, so a run where every one of them answers Unavailable is a real regression; at
        //◆ least one Observed entry of each is required, and a zero measured value is accepted as a real
        //◆ reading (HostObservation.SampleMachine, Observed()/Unavailable*() helpers). Each field's own
        //◆ declared unit (ReviewOutput's JMeasuredLong/JMeasuredDouble call sites) is asserted, not assumed.
        //◆ cpuPercent is a derived share (ResourceInterval.Share): Unavailable is lawful whenever the two
        //◆ published rows i-1/i do not themselves carry the exact preconditions that method requires -
        //◆ Observed cpuBusyTime/cpuCapacityTime on both, a nonnegative busy delta and a positive capacity
        //◆ delta - never assumed from row adjacency alone; Observed is required only when this exact pair
        //◆ actually satisfies them, which also covers the very first row (no row i-1 at all). At least one
        //◆ real Observed share is still required so an all-Unavailable run cannot pass. Exactly one
        //◆ own-process entry per sample carries this execution's own runtime-host identity; every other
        //◆ owned process keeps its honest "owned-process" custody category rather than an invented role
        //◆ (ResourceSampling.IdentityOf). No causal command link is claimed for any sample: only its own
        //◆ clock domain and nondecreasing receipt order.
        private static SampleSummary AssertMeaningfulResourceSamples(List<JsonElement> samples, JsonElement host,
            int gapCount)
        {
            const string ByteUnit = "byte";
            const string TicksUnit = "tick100ns";
            const string PercentUnit = "percent-of-machine";

            int count = samples.Count;
            Assert.True(count >= 2,
                "fewer than two resource samples were published, so cpuPercent could never reach Observed: "
                    + count);
            int hostPid = host.GetProperty("pid").GetInt32();
            DateTimeOffset hostBirth = DateTimeOffset.Parse(host.GetProperty("startTime").GetString(),
                CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

            var machineObserved = new bool[5];
            bool sawHostOnEverySample = true;
            bool sawOwnObservedShare = false;
            bool sawOwnObservedCounter = false;
            string domain = null;
            long previousReceipt = long.MinValue;
            double minCpu = double.MaxValue, maxCpu = double.MinValue, sumCpu = 0;
            int cpuObservations = 0;
            long minMemory = long.MaxValue, maxMemory = long.MinValue;
            bool previousBusyObserved = false, previousCapacityObserved = false;
            long previousBusyValue = 0, previousCapacityValue = 0;

            for (int i = 0; i < count; i++)
            {
                JsonElement sample = samples[i];
                bool busyObserved, capacityObserved, memoryObserved, availableObserved, diskObserved;
                long busyValue = CollectMeasuredLong(sample.GetProperty("cpuBusyTime"), TicksUnit,
                    out busyObserved);
                long capacityValue = CollectMeasuredLong(sample.GetProperty("cpuCapacityTime"), TicksUnit,
                    out capacityObserved);
                long memory = CollectMeasuredLong(sample.GetProperty("memoryInUseBytes"), ByteUnit,
                    out memoryObserved);
                CollectMeasuredLong(sample.GetProperty("memoryAvailableBytes"), ByteUnit, out availableObserved);
                CollectMeasuredLong(sample.GetProperty("freeDiskBytes"), ByteUnit, out diskObserved);
                if (busyObserved) machineObserved[0] = true;
                if (capacityObserved) machineObserved[1] = true;
                if (memoryObserved) machineObserved[2] = true;
                if (availableObserved) machineObserved[3] = true;
                if (diskObserved) machineObserved[4] = true;
                if (memoryObserved)
                {
                    if (memory < minMemory) minMemory = memory;
                    if (memory > maxMemory) maxMemory = memory;
                }

                //◆ The exact precondition ResourceInterval.Share enforces over this published pair; i == 0
                //◆  has no row before it and the condition is simply unmet.
                bool sharePreconditionHeld = previousBusyObserved && previousCapacityObserved && busyObserved
                    && capacityObserved && (busyValue - previousBusyValue) >= 0
                    && (capacityValue - previousCapacityValue) > 0;
                JsonElement cpu = sample.GetProperty("cpuPercent");
                AssertUnit(cpu, PercentUnit);
                string cpuDisposition = cpu.GetProperty("disposition").GetString();
                if (sharePreconditionHeld)
                    Assert.Equal("Observed", cpuDisposition);
                else
                    Assert.True(cpuDisposition == "Observed" || cpuDisposition == "Unavailable",
                        "cpuPercent[" + i + "] disposition: " + cpuDisposition);
                if (cpuDisposition == "Observed")
                {
                    double share = double.Parse(cpu.GetProperty("recordedValue").GetString(),
                        CultureInfo.InvariantCulture);
                    AssertFiniteNonNegative(share, "cpuPercent[" + i + "]");
                    if (share < minCpu) minCpu = share;
                    if (share > maxCpu) maxCpu = share;
                    sumCpu += share;
                    cpuObservations++;
                }
                previousBusyObserved = busyObserved;
                previousBusyValue = busyValue;
                previousCapacityObserved = capacityObserved;
                previousCapacityValue = capacityValue;

                JsonElement observed = sample.GetProperty("observed");
                string thisDomain = observed.GetProperty("clockDomain").GetString();
                if (domain == null) domain = thisDomain;
                Assert.Equal(domain, thisDomain);
                long receipt = long.Parse(observed.GetProperty("receiptTick").GetString(),
                    CultureInfo.InvariantCulture);
                Assert.True(receipt >= previousReceipt, "sample " + i + " receiptTick regressed");
                previousReceipt = receipt;

                bool sawHostHere = false;
                foreach (JsonElement own in sample.GetProperty("own").EnumerateArray())
                {
                    JsonElement process = own.GetProperty("process");
                    int pid = process.GetProperty("pid").GetInt32();
                    DateTimeOffset birth = DateTimeOffset.Parse(process.GetProperty("startTime").GetString(),
                        CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
                    string role = process.GetProperty("role").GetString();
                    if (pid == hostPid && birth == hostBirth)
                    {
                        Assert.Equal("runtime-host", role);
                        sawHostHere = true;
                    }
                    else Assert.Equal("owned-process", role);

                    JsonElement ownShare = own.GetProperty("cpuPercentOfMachine");
                    AssertUnit(ownShare, PercentUnit);
                    string shareDisposition = ownShare.GetProperty("disposition").GetString();
                    Assert.True(shareDisposition == "Observed" || shareDisposition == "Unavailable",
                        "own cpuPercentOfMachine disposition: " + shareDisposition);
                    if (shareDisposition == "Observed") sawOwnObservedShare = true;
                    bool processorObserved, privateObserved, ioReadObserved, ioWriteObserved;
                    CollectMeasuredLong(own.GetProperty("processorTime"), TicksUnit, out processorObserved);
                    CollectMeasuredLong(own.GetProperty("privateBytes"), ByteUnit, out privateObserved);
                    CollectMeasuredLong(own.GetProperty("ioReadBytes"), ByteUnit, out ioReadObserved);
                    CollectMeasuredLong(own.GetProperty("ioWriteBytes"), ByteUnit, out ioWriteObserved);
                    if (processorObserved || privateObserved || ioReadObserved || ioWriteObserved)
                        sawOwnObservedCounter = true;
                }
                if (!sawHostHere) sawHostOnEverySample = false;
            }

            Assert.True(sawHostOnEverySample, "this execution's own runtime-host identity was missing from"
                + " at least one published sample");
            Assert.True(cpuObservations > 0, "cpuPercent never reached Observed across " + count + " samples");
            for (int i = 0; i < machineObserved.Length; i++)
                Assert.True(machineObserved[i], "a machine-level counter answered Unavailable on every sample"
                    + " (field index " + i + ")");
            Assert.True(sawOwnObservedShare, "no own-process cpuPercentOfMachine ever reached Observed");
            Assert.True(sawOwnObservedCounter, "no own-process processor/memory/IO counter ever reached Observed");

            return new SampleSummary(count, cpuObservations, minCpu, maxCpu,
                cpuObservations > 0 ? sumCpu / cpuObservations : 0.0,
                minMemory == long.MaxValue ? 0 : minMemory, maxMemory == long.MinValue ? 0 : maxMemory, gapCount);
        }

        //◆ Every call site's own field answers Observed or Unavailable only, zero is an accepted Observed
        //◆  value, its declared unit is checked, and any other disposition text fails loudly rather than
        //◆  being silently treated as absent.
        private static long CollectMeasuredLong(JsonElement measured, string unit, out bool observed)
        {
            AssertUnit(measured, unit);
            string disposition = measured.GetProperty("disposition").GetString();
            Assert.True(disposition == "Observed" || disposition == "Unavailable",
                "measured disposition: " + disposition);
            observed = disposition == "Observed";
            if (!observed) return -1;
            long value = long.Parse(measured.GetProperty("recordedValue").GetString(), CultureInfo.InvariantCulture);
            Assert.True(value >= 0, "measured value: " + value);
            return value;
        }

        private static void AssertUnit(JsonElement measured, string unit)
        {
            Assert.Equal(unit, measured.GetProperty("unit").GetString());
        }

        private static void AssertFiniteNonNegative(double value, string label)
        {
            Assert.False(double.IsNaN(value) || double.IsInfinity(value), label + " is not finite: " + value);
            Assert.True(value >= 0.0, label + " is negative: " + value);
        }

        //◆ One small plain JSON summary beside this case's own run/command logs, for human review. No
        //◆  ratio between the two arms is asserted; this is a record of what was measured, not a
        //◆  performance verdict.
        private static void WriteCostSummary(ArmResult video, ArmResult none)
        {
            string path = video.Case.NewFile("evidence-cost-comparison-summary.json");
            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
            using (var writer = new Utf8JsonWriter(stream))
            {
                writer.WriteStartObject();
                AppendArm(writer, "video", video);
                AppendArm(writer, "none", none);
                writer.WriteEndObject();
            }
        }

        private static void AppendArm(Utf8JsonWriter writer, string key, ArmResult arm)
        {
            writer.WriteStartObject(key);
            writer.WriteString("execution", arm.Execution);
            writer.WriteNumber("elapsedMs", arm.ElapsedMs);
            writer.WriteNumber("jobCount", arm.JobCount);
            writer.WriteNumber("artifactBytes", arm.ArtifactBytes);
            writer.WriteNumber("sampleCount", arm.Samples.SampleCount);
            writer.WriteNumber("cpuShareObservations", arm.Samples.CpuObservations);
            writer.WriteNumber("cpuShareMinPercent", arm.Samples.MinCpuSharePercent);
            writer.WriteNumber("cpuShareMaxPercent", arm.Samples.MaxCpuSharePercent);
            writer.WriteNumber("cpuShareMeanPercent", arm.Samples.MeanCpuSharePercent);
            writer.WriteNumber("memoryInUseMinBytes", arm.Samples.MinMemoryInUseBytes);
            writer.WriteNumber("memoryInUseMaxBytes", arm.Samples.MaxMemoryInUseBytes);
            writer.WriteNumber("gapCount", arm.Samples.GapCount);
            writer.WriteEndObject();
        }

        //◆ One arm of the cadence course: its own fresh case, the motion-then-still page, this arm's own
        //◆  settings file (the only term that differs between arms) and its own wall time.
        private static ArmResult RunCadenceArm(string label, bool framesOn)
        {
            var runnerCase = new StockRunnerCase();
            PrepareMotionPage(runnerCase);
            string digest = WriteCadenceSettings(runnerCase, framesOn);
            Dictionary<string, string> live = runnerCase.CompleteEnvironment();
            var budget = System.Diagnostics.Stopwatch.StartNew();
            SlimRun run = runnerCase.Run(live, CadenceSteps(label, runnerCase.Page));
            budget.Stop();
            AssertCadenceRun(run);
            Dictionary<string, string> read = runnerCase.CompleteEnvironment();
            string execution = run.Answers[2];
            return new ArmResult(label, runnerCase, read, execution, Activation(runnerCase, read, execution),
                budget.ElapsedMilliseconds, digest);
        }

        //◆ The outcome and owned-cleanup witnesses every arm of this course must show, whatever its numbers:
        //◆  a normally completed launch, the eight answered calls, the three authored rows in their known
        //◆  states, this execution's own release, a zero runner exit and a true drain of its own release kick.
        private static void AssertCadenceRun(SlimRun run)
        {
            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(8, run.Answers.Length);
            Assert.False(string.IsNullOrEmpty(run.Answers[2]), run.Describe());
            AuthoredResults(run);
            Assert.StartsWith("Released: Failed", run.Answers[6]);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());
        }

        //◆ The one workload every arm runs: establish the session on the motion page, then the real continued
        //◆  failure this profile may film, which elapses its own budget while the page's motion ends and the
        //◆  page goes still inside the very window the failure keeps; then end the session and release.
        //◆  Identical in every arm, so only the frame obligation differs.
        private static string[] CadenceSteps(string label, string page)
        {
            return new[]
            {
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "fc-" + label + "-attempt-1", "",
                    "fc-" + label + "-invocation-1", "fc-" + label + "-runner-1", "fc-" + label + "-script-1",
                    "", "", ""),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", page),
                //◆ A real continued failure on the same wrong expectation the cost arms use: it elapses its own
                //◆  operation budget, which is where this course's still page lives.
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tGoodbye Mega"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "3", CourseGroup,
                    "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose")
            };
        }

        //◆ This course's own changing-then-still page: the already reviewed footage-motion pattern with a
        //◆  FIXED pass count, so the page really repaints for about six seconds from its own load and then
        //◆  stops for good, with nothing left in the document that could drive a later paint. #greeting,
        //◆  #field and #empty are untouched, so every authored row behaves exactly as on the stock page.
        private static void PrepareMotionPage(StockRunnerCase runnerCase)
        {
            File.AppendAllText(new Uri(runnerCase.Page).LocalPath,
                "<style>@keyframes capture-motion{from{transform:translateX(0)}to{transform:translateX(24px)}}"
                + "#capture-motion{width:16px;height:16px;background:#a40;animation:capture-motion .5s linear "
                + MotionPasses.ToString(CultureInfo.InvariantCulture)
                + " alternate}</style><div id=\"capture-motion\"></div>",
                new UTF8Encoding(false));
        }

        //◆ The arm's own deployed settings file: this case's default profile, plus for an ON arm the one
        //◆  Required FailureVideo obligation for the ContinuedFailure this course really produces, which is
        //◆  what starts the frame source at all. No other term moves, so no fidelity, frame bound, queue size
        //◆  or timeout differs between arms. The returned digest freezes the exact bytes this arm resolved.
        private static string WriteCadenceSettings(StockRunnerCase runnerCase, bool framesOn)
        {
            var lines = new List<string>(StockRunnerCase.EvidenceSettings);
            if (framesOn) lines.Insert(lines.Count - 1, "obligation=FailureVideo,Required,ContinuedFailure");
            var encoding = new UTF8Encoding(false);
            string text = string.Join("\n", lines) + "\n";
            File.WriteAllText(runnerCase.SettingsFile, text, encoding);
            using (var sha = new System.Security.Cryptography.SHA256Managed())
            {
                byte[] hash = sha.ComputeHash(encoding.GetBytes(text));
                var digest = new StringBuilder(hash.Length * 2);
                foreach (byte value in hash) digest.Append(value.ToString("x2", CultureInfo.InvariantCulture));
                return digest.ToString();
            }
        }

        //◇ Read the campaign's shared data root with the same supported deployment environment.
        private static Dictionary<string, string> SharedReviewEnvironment(StockRunnerCase runnerCase,
            string sharedDataRoot)
        {
            Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
            environment["MEGA_DATA_ROOT"] = sharedDataRoot;
            return environment;
        }

        //◆ The arm's validity witness, which the comparison needs more than any number: the policy this run
        //◆  DURABLY RESOLVED must be exactly the file this arm wrote. The record publishes that resolution at
        //◆  overview.activation.policy, and PolicyTermsGrammar hashes the exact file bytes, BOM and line endings
        //◆  included, as lowercase hex - the same bytes and the same form this arm's own digest covers - so the
        //◆  comparison is exact rather than approximate. Only a Resolved policy carries terms at all, so an
        //◆  absent, malformed, retired-format or unreadable settings file fails here instead of passing as an
        //◆  arm that happened to produce no frames. That matters asymmetrically: an ON arm has an independent
        //◆  positive witness in its FailureVideo item, while an OFF arm's whole oracle is absence, and absence
        //◆  of frames alone never establishes that the OFF arm resolved the intended profile.
        //◆ The resolved cadence comes back from the same place for the still-tail floor below, so the floor is
        //◆  the term the run actually used and not a constant restated here.
        private static long ResolvedCadenceTicks(CommonRead common, string settingsDigest)
        {
            JsonElement policy = common.OverviewAnswer.GetProperty("overview").GetProperty("activation")
                .GetProperty("policy");
            Assert.Equal("Resolved", policy.GetProperty("kind").GetString());
            Assert.Equal(settingsDigest, policy.GetProperty("digest").GetString());
            long cadence = Int64Of(policy.GetProperty("terms").GetProperty("capture")
                .GetProperty("frameCadenceTicks"));
            Assert.True(cadence > 0, "the resolved capture terms carry no positive frame cadence");
            return cadence;
        }

        //◆ What this course measures, per arm, from the published record alone: how many frames the cadence
        //◆  really selected, the achieved interval between their OWN receipts in one clock domain, how far the
        //◆  last selected frame sits before the end of the window that owns it, and whether the still tail was
        //◆  published as missing footage. An ON arm must select real decoded frames of real bytes, keep them
        //◆  inside their own window's tick extent, and reach Complete; an OFF arm must have no frame source,
        //◆  no frame row, no frame file and no closed job at all. Every quantity is recorded rather than
        //◆  thresholded; the one bound asserted anywhere is the still tail's semantic floor of a single
        //◆  resolved cadence, which a slow or loaded host lengthens and cannot breach.
        //◆ Scope truth, so no reader can inflate these numbers: a step is the difference between two frames'
        //◆  own receipts, so it is the achieved sampling interval and never a decode duration; the quiet tail
        //◆  is window ticks, not a frame age; the resource rows carry process private bytes, which are the
        //◆  process footprint including native and are neither managed retained bytes nor cumulative
        //◆  allocations; and Discarded is never differenced against Losses to invent an oversampling count.
        //◆ dataRoot is the root this execution's own record was actually written under - the case's own root for
        //◆  one runner, the campaign's shared root under contention - so the OFF arm's frame-folder check looks
        //◆  where frames would really have landed rather than at an unused folder that is empty by construction.
        private static FrameSelection MeasureSelection(string label, int runners, bool framesOn,
            string dataRoot, string execution, CommonRead common, long elapsedMs,
            string settingsDigest)
        {
            long cadenceTicks = ResolvedCadenceTicks(common, settingsDigest);
            List<JsonElement> inputs = Roles(common.RowsAnswer, "VideoInput");
            JsonElement completeness = common.OverviewAnswer.GetProperty("readiness")
                .GetProperty("completeness");
            string frameFolder = Path.Combine(dataRoot, execution.ToLowerInvariant(), "frames");
            if (!framesOn)
            {
                Assert.Empty(inputs);
                Assert.DoesNotContain(completeness.GetProperty("items").EnumerateArray(),
                    item => item.GetProperty("source").GetString() == "FailureVideo");
                Assert.Empty(Directory.Exists(frameFolder)
                    ? Directory.GetFiles(frameFolder, "frame-*.jpg") : new string[0]);
                //◆ An arm with no frame obligation closes no encoding job at all, which is the same positive
                //◆  witness the accepted no-video arm of this file uses; absence of rows alone is not it.
                Assert.Equal(0, common.RowsAnswer.GetProperty("jobs").GetArrayLength());
                return new FrameSelection(label, runners, false, elapsedMs, settingsDigest, execution,
                    common.Samples, 0, 0, 0, 0, 0, null);
            }

            Assert.True(inputs.Count >= 2,
                "the changing page selected fewer than two frames (" + inputs.Count + "): " + execution);
            //◆ One continued failure films one window, so this arm closes exactly one encoding job - stated in
            //◆  the same idiom as the accepted arms of this file, which assert 1 for one failure and 2 for two.
            //◆  Asserting it is what makes the owning-job lookup below a complete oracle rather than a lucky one.
            Assert.Equal(1, common.RowsAnswer.GetProperty("jobs").GetArrayLength());
            JsonElement video = CompletenessItem(completeness, "FailureVideo");
            Assert.Equal("ContinuedFailure", video.GetProperty("triggerClass").GetString());
            //◆ The still tail must not be published as missing footage. A rule that charged a quiet page, or
            //◆  a selection that dropped the last repaint, surfaces here as something other than Complete.
            Assert.Equal("Complete", video.GetProperty("standing").GetString());

            var frames = new List<SelectedFrame>();
            string domain = null;
            long totalBytes = 0;
            foreach (JsonElement entry in inputs)
            {
                JsonElement raw = entry.GetProperty("rawFrame");
                Assert.NotEqual(JsonValueKind.Null, raw.ValueKind);
                //◆ A selected frame is a real decoded observation of real bytes, never a Held repeat of an
                //◆  older image and never an empty row.
                Assert.Equal("Observed", raw.GetProperty("representation").GetString());
                long bytes = Int64Of(raw.GetProperty("content").GetProperty("length"));
                Assert.True(bytes > 0, "a selected frame carried no bytes: " + raw.GetRawText());
                totalBytes += bytes;
                JsonElement source = raw.GetProperty("source");
                string frameDomain = source.GetProperty("clockDomain").GetString();
                Assert.False(string.IsNullOrEmpty(frameDomain), raw.GetRawText());
                if (domain == null) domain = frameDomain;
                //◆ One producing clock for every selected frame of one execution: ticks of two domains are
                //◆  never compared, here or anywhere.
                Assert.Equal(domain, frameDomain);
                JsonElement windowIds = entry.GetProperty("windowIds");
                Assert.NotEqual(JsonValueKind.Null, windowIds.ValueKind);
                Assert.Equal(1, windowIds.GetArrayLength());
                frames.Add(new SelectedFrame(Int64Of(raw.GetProperty("sequence")),
                    Int64Of(source.GetProperty("receiptTick")), windowIds[0].GetString()));
            }
            frames.Sort((left, right) => left.Sequence.CompareTo(right.Sequence));

            var steps = new List<long>();
            for (int at = 1; at < frames.Count; at++)
            {
                Assert.True(frames[at].Sequence > frames[at - 1].Sequence, "two frames share one sequence");
                long step = frames[at].ReceiptTick - frames[at - 1].ReceiptTick;
                Assert.True(step >= 0, "a later admitted frame carries an earlier receipt than its predecessor");
                steps.Add(step / TimeSpan.TicksPerMillisecond);
            }

            //◆ Each selected frame belongs to the tick extent of the window that names it, read from that
            //◆  window's own job in the same clock domain: a frame outside it would be evidence attributed to
            //◆  a span it never covered. Every frame's window must be named by some job, so a frame whose
            //◆  window no job owns fails here instead of silently skipping its own range check.
            var extents = new Dictionary<string, long[]>();
            foreach (JsonElement entry in common.RowsAnswer.GetProperty("jobs").EnumerateArray())
            {
                JsonElement job = entry.GetProperty("job");
                Assert.Equal(domain, job.GetProperty("clockDomain").GetString());
                long[] extent =
                {
                    Int64Of(job.GetProperty("firstTick")), Int64Of(job.GetProperty("lastTick")),
                };
                foreach (JsonElement id in job.GetProperty("windowIds").EnumerateArray())
                    extents[id.GetString()] = extent;
            }
            foreach (SelectedFrame frame in frames)
            {
                Assert.True(extents.ContainsKey(frame.WindowId),
                    "a selected frame names window " + frame.WindowId + ", which no accepted job owns");
                Assert.InRange(frame.ReceiptTick, extents[frame.WindowId][0], extents[frame.WindowId][1]);
            }
            //◆ The still tail really existed inside the kept window: the tail is measured against the end of
            //◆  the job that owns the LAST selected frame's own window, never the latest end of any job, so it
            //◆  cannot absorb whatever a later window took. It must exceed this arm's own resolved cadence:
            //◆  below one cadence no selection opportunity passed unserved, so no stillness was observed at
            //◆  all. That floor is the course's own configured term, not a performance bar and not a number
            //◆  anyone chose - a slow or loaded host makes this tail longer, never shorter.
            //◆ Both sides are durations in the same unit, so this is not a cross-domain comparison: a persisted
            //◆  coordinate counts 100 ns units from its own domain's origin, so a difference of two coordinates
            //◆  of THIS domain is a duration, and the resolved cadence is a TimeSpan's own ticks. No instant of
            //◆  one clock is ever measured against another's.
            SelectedFrame lastFrame = frames[frames.Count - 1];
            long tailTicks = extents[lastFrame.WindowId][1] - lastFrame.ReceiptTick;
            Assert.True(tailTicks > cadenceTicks, "the last selected frame sits within one resolved cadence ("
                + cadenceTicks + " ticks) of the end of its own window, so no still tail was observed: "
                + tailTicks + " ticks");

            return new FrameSelection(label, runners, true, elapsedMs, settingsDigest, execution,
                common.Samples, frames.Count, totalBytes, Smallest(steps), Largest(steps),
                tailTicks / TimeSpan.TicksPerMillisecond, domain);
        }

        //◆ The record writes every integral quantity as text; a number is read either way rather than
        //◆  assuming one encoding.
        private static long Int64Of(JsonElement value)
        {
            return value.ValueKind == JsonValueKind.String
                ? long.Parse(value.GetString(), CultureInfo.InvariantCulture) : value.GetInt64();
        }

        private static long Smallest(List<long> values)
        {
            long smallest = 0;
            for (int at = 0; at < values.Count; at++)
                if (at == 0 || values[at] < smallest) smallest = values[at];
            return smallest;
        }

        private static long Largest(List<long> values)
        {
            long largest = 0;
            for (int at = 0; at < values.Count; at++)
                if (values[at] > largest) largest = values[at];
            return largest;
        }

        //◆ One recorded line per arm, with each quantity's own scope in its name: lab evidence on this host
        //◆  for the operator to read beside the run's own competing-load note, never an acceptance verdict and
        //◆  never a company-VM claim. Nothing derived is invented here: there is no oversampling count, no
        //◆  managed-allocation figure and no per-frame cost.
        //◆ The CPU figures are MACHINE CPU, which is the scope the record's own sample-level cpuPercent carries
        //◆  (unit percent-of-machine), so under this course's required competing load they contain that load,
        //◆  Chrome and everything else on the host - they are not this process's share of it. The per-process
        //◆  share own[].cpuPercentOfMachine is deliberately left unsummarised here rather than restated under a
        //◆  friendlier name; it stays readable in the record itself. And Chrome is a separate process tree, so
        //◆  no own-process figure anywhere in this record carries the browser-side cost of casting: that cost
        //◆  is unmeasured by this course and must not be inferred from any number it writes.
        //◆ concurrencyNote carries what the record can and cannot witness about overlap, in the caller's own
        //◆  words, so a reader never has to infer contention from the arm label.
        private static void WriteCadenceSummary(string path, List<FrameSelection> measured,
            string concurrencyNote)
        {
            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
            using (var writer = new Utf8JsonWriter(stream))
            {
                writer.WriteStartObject();
                writer.WriteString("courseLimit",
                    "lab evidence on the host that ran it; the competing load is the operator's own and is"
                    + " named with the run; no company-VM behaviour is measured or implied");
                writer.WriteString("cpuScope",
                    "machineCpuPercent* is machine-wide CPU (the record's own percent-of-machine sample"
                    + " field): it includes the operator's competing load, Chrome and every other process."
                    + " No own-process CPU figure is published here, and Chrome's own process tree cost is"
                    + " unmeasured by this course");
                writer.WriteString("concurrency", concurrencyNote);
                writer.WriteStartArray("arms");
                foreach (FrameSelection arm in measured)
                {
                    writer.WriteStartObject();
                    writer.WriteString("arm", arm.Label);
                    writer.WriteNumber("concurrentRunners", arm.Runners);
                    writer.WriteBoolean("frameEvidence", arm.FramesOn);
                    writer.WriteString("execution", arm.Execution);
                    writer.WriteString("settingsSha256", arm.SettingsDigest);
                    writer.WriteNumber("armWallMs", arm.ElapsedMs);
                    writer.WriteNumber("selectedFrames", arm.FrameCount);
                    writer.WriteNumber("selectedFrameBytesTotal", arm.FrameBytes);
                    writer.WriteNumber("achievedSelectionStepMinMs", arm.SmallestStepMs);
                    writer.WriteNumber("achievedSelectionStepMaxMs", arm.LargestStepMs);
                    writer.WriteNumber("stillTailInsideWindowMs", arm.TailMs);
                    writer.WriteString("frameClockDomain", arm.ClockDomain);
                    writer.WriteNumber("resourceSamples", arm.Samples.SampleCount);
                    writer.WriteNumber("machineCpuPercentMin", arm.Samples.MinCpuSharePercent);
                    writer.WriteNumber("machineCpuPercentMax", arm.Samples.MaxCpuSharePercent);
                    writer.WriteNumber("machineCpuPercentMean", arm.Samples.MeanCpuSharePercent);
                    writer.WriteNumber("machineMemoryInUseBytesMin", arm.Samples.MinMemoryInUseBytes);
                    writer.WriteNumber("machineMemoryInUseBytesMax", arm.Samples.MaxMemoryInUseBytes);
                    writer.WriteNumber("resourceSampleGaps", arm.Samples.GapCount);
                    writer.WriteEndObject();
                }
                writer.WriteEndArray();
                writer.WriteEndObject();
            }
        }

        //◆ One selected frame's own admission mark, its own receipt and the window that names it.
        private sealed class SelectedFrame
        {
            internal SelectedFrame(long sequence, long receiptTick, string windowId)
            {
                Sequence = sequence;
                ReceiptTick = receiptTick;
                WindowId = windowId;
            }
            internal long Sequence { get; }
            internal long ReceiptTick { get; }
            internal string WindowId { get; }
        }

        //◆ One arm's recorded measurement. Zero frame quantities mean an OFF arm, never an unobserved ON one.
        private sealed class FrameSelection
        {
            internal FrameSelection(string label, int runners, bool framesOn, long elapsedMs,
                string settingsDigest, string execution, SampleSummary samples, int frameCount, long frameBytes,
                long smallestStepMs, long largestStepMs, long tailMs, string clockDomain)
            {
                Label = label;
                Runners = runners;
                FramesOn = framesOn;
                ElapsedMs = elapsedMs;
                SettingsDigest = settingsDigest;
                Execution = execution;
                Samples = samples;
                FrameCount = frameCount;
                FrameBytes = frameBytes;
                SmallestStepMs = smallestStepMs;
                LargestStepMs = largestStepMs;
                TailMs = tailMs;
                ClockDomain = clockDomain;
            }
            internal string Label { get; }
            internal int Runners { get; }
            internal bool FramesOn { get; }
            internal long ElapsedMs { get; }
            internal string SettingsDigest { get; }
            internal string Execution { get; }
            internal SampleSummary Samples { get; }
            internal int FrameCount { get; }
            internal long FrameBytes { get; }
            internal long SmallestStepMs { get; }
            internal long LargestStepMs { get; }
            internal long TailMs { get; }
            internal string ClockDomain { get; }
        }

        //◆ One run arm's own case, binding and timing; mutable only to carry the resource/artifact summary
        //◆  from its own assertion pass to the shared cost-summary writer.
        private sealed class ArmResult
        {
            internal ArmResult(string label, StockRunnerCase runnerCase, Dictionary<string, string> read,
                string execution, string activation, long elapsedMs, string settingsDigest = null)
            {
                Label = label;
                Case = runnerCase;
                Read = read;
                Execution = execution;
                Activation = activation;
                ElapsedMs = elapsedMs;
                SettingsDigest = settingsDigest;
            }
            internal string Label { get; }
            internal StockRunnerCase Case { get; }
            internal Dictionary<string, string> Read { get; }
            internal string Execution { get; }
            internal string Activation { get; }
            internal long ElapsedMs { get; }
            //◆ The exact settings bytes this arm resolved; null for an arm whose profile is not the subject.
            internal string SettingsDigest { get; }
            internal SampleSummary Samples { get; set; }
            internal long ArtifactBytes { get; set; }
            internal int JobCount { get; set; }
        }

        //◆ The documents and answers one shared common read produced, kept alive for the caller's own
        //◆  further per-arm reads: a JsonElement points into its own document's pooled buffer, so
        //◆  OverviewDocument/RowsDocument must outlive the OverviewAnswer/RowsAnswer the caller still reads.
        //◆  xunit tears the process down and nothing in this short-lived case reads either one afterward,
        //◆  so neither is explicitly disposed; every series page document has no such later reader and is
        //◆  disposed inside ReadAllSamples, which ReadCommon calls directly, rather than being retained here.
        private sealed class CommonRead
        {
            internal CommonRead(JsonDocument overviewDocument, JsonElement overviewAnswer,
                JsonDocument rowsDocument, JsonElement rowsAnswer, SampleSummary samples)
            {
                OverviewDocument = overviewDocument;
                OverviewAnswer = overviewAnswer;
                RowsDocument = rowsDocument;
                RowsAnswer = rowsAnswer;
                Samples = samples;
            }
            internal JsonDocument OverviewDocument { get; }
            internal JsonElement OverviewAnswer { get; }
            internal JsonDocument RowsDocument { get; }
            internal JsonElement RowsAnswer { get; }
            internal SampleSummary Samples { get; }
        }

        private sealed class SampleSummary
        {
            internal SampleSummary(int sampleCount, int cpuObservations, double minCpuSharePercent,
                double maxCpuSharePercent, double meanCpuSharePercent, long minMemoryInUseBytes,
                long maxMemoryInUseBytes, int gapCount)
            {
                SampleCount = sampleCount;
                CpuObservations = cpuObservations;
                MinCpuSharePercent = minCpuSharePercent;
                MaxCpuSharePercent = maxCpuSharePercent;
                MeanCpuSharePercent = meanCpuSharePercent;
                MinMemoryInUseBytes = minMemoryInUseBytes;
                MaxMemoryInUseBytes = maxMemoryInUseBytes;
                GapCount = gapCount;
            }
            internal int SampleCount { get; }
            internal int CpuObservations { get; }
            internal double MinCpuSharePercent { get; }
            internal double MaxCpuSharePercent { get; }
            internal double MeanCpuSharePercent { get; }
            internal long MinMemoryInUseBytes { get; }
            internal long MaxMemoryInUseBytes { get; }
            //◆ Disclosed, never asserted empty: a genuine missed sampling interval is honest, not hidden.
            internal int GapCount { get; }
        }
    }
}
