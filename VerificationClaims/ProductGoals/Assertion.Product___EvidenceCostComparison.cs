//◆ Scope: Measures workload cost with and without video, and checks execution deadline behavior.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Text.Json;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class EvidenceCostComparisonProductTest
    {
        private const string CoursePage = "EvidenceCostComparison";
        private const string CourseGroup = "Cost";
        private const string PassedRow = "Passed: ";
        private const string SlimException = "__EXCEPTION__:";

        //◆ Invariant:    The frozen product default is 20 minutes. The 20-second calibration uses
        //◆               ExecutionLifecycle.ShortestExecutionDuration. Other bounds are test-owned driver or cleanup
        //◆               limits.
        private const long DefaultExecutionDurationTicks = 12000000000;
        private const long ShortOverrideDurationSeconds = 20;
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Run the cadence arms in off/on/on/off order.
        //◇   Because:    Between-run host drift can show as disagreement within an arm instead of being read as an
        //◇               effect of the obligation.
        private static readonly string[] CadenceArms = { "off-1", "on-1", "on-2", "off-2" };
        private const int ConcurrentRunners = 4;
        //◇ CiteReliedOnFact:
        //◇   Source:     The authored motion page and the continued-failure window profile.
        //◇   Fact:       Half-second paint passes last about six seconds after load; the verification's default budget
        //◇               is ten seconds. Video uses up to ten seconds of available lead-in through observed failure,
        //◇               while the page supplies motion followed by stillness without a driver pause.
        private const int MotionPasses = 12;

        //◆ Scope:
        //◆   Covers:     Compare the same real failure and normal release in two fresh independent hosts. Both have
        //◆               public resource readings and preserve reported misses. The video arm checks one qualified
        //◆               output and reclamation. The off arm checks no requested job. Each release kick drains
        //◆               through its own Job.
        //◆   Excludes:   A performance threshold, overlap, dense-prefix or 4096-frame behavior and the full 20-minute
        //◆               profile.
        [Fact]
        public void RequiredFailureVideo_AndNoVideo_RunTheSameRows_WithPublicResourcesAndNormalOwnedCompletion()
        {
            ArmResult video = RunArm("video", course => RequiredFailureVideoSettings(course));
            ArmResult none = RunArm("none", null);

            AssertVideoArm(video);
            AssertNoVideoArm(none);

            WriteCostSummary(video, none);
            video.Case.RemovePrivateStage();
            none.Case.RemovePrivateStage();
        }

        //◆ Scope:
        //◆   Covers:     Compare the same changing-then-still workload in four off/on/on/off runs. Validate the policy
        //◆               each actually resolved and the structural capture evidence before recording numbers.
        //◆   Excludes:   A performance threshold or vacuous acceptance based on host speed.
        //◆ Precondition: The operator supplies and names the competing load and holds it constant across the four runs.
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
                using (CommonRead common = ReadCommon(arm))
                    measured.Add(MeasureSelection(label, 1, framesOn, arm.Case.DataRoot, arm.Execution,
                        common, arm.ElapsedMs, arm.SettingsDigest));
                arm.Case.RemovePrivateStage();
            }
            WriteCadenceSummary(summaryPath, measured,
                "one runner per arm, each arm a fresh case run to completion before the next; this course"
                + " makes no concurrency claim and the competing load is the operator's own");
        }

        //◆ Scope:
        //◆   Covers:     Run the same four arms at the chosen four-runner scale with separate settings, TEMP, Job and
        //◆               browser profile per runner on one data root. Report each runner's record and cleanup
        //◆               separately.
        //◆   Excludes:   Proof of actual overlap. Four staggered runs can leave the same evidence, and record ticks
        //◆               from distinct runner domains are never compared.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Join all dedicated runner threads before reading records.
        //◇   Because:    The report can preserve each runner's evidence independently. Actual overlap needs the
        //◇               operator's live observation of the owned processes.
        [Fact]
        public void FourRunnersStartedTogether_OverTheSameChangingThenStillPage_EachRecordTheSameCourse()
        {
            var measured = new List<FrameSelection>();
            string summaryPath = null;
            foreach (string label in CadenceArms)
            {
                bool framesOn = label.StartsWith("on", StringComparison.Ordinal);
                var campaign = ConcurrentRunnerIsolationCase.OwnStages(ConcurrentRunners, false);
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
                    using (CommonRead common = ReadCommon(arm))
                        measured.Add(MeasureSelection(arm.Label, ConcurrentRunners, framesOn,
                            campaign.SharedDataRoot, execution, common, arm.ElapsedMs, digests[index]));
                }
                campaign.RemovePrivateStages();
            }
            WriteCadenceSummary(summaryPath, measured,
                "four runners of one campaign were started together on dedicated threads and all four were"
                + " joined before any record was read; this record carries NO overlap witness, so read these"
                + " numbers as four runners started together, never as four runners overlapping for any"
                + " measured span. Each runner is its own process with its own clock domain, so their record"
                + " ticks are not comparable and are never compared here; a witness would have to come from"
                + " the operator observing the four owned runner processes live during the course");
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use the same deliberate wrong VerifyProperty expectation in every arm.
        //◇   Because:    It reaches the ordinary continued-failure class after the default operation budget, with a
        //◇               normal session end and release.
        private static ArmResult RunArm(string label, Func<StockRunnerCase, string> settingsFactory)
        {
            var runnerCase = StockRunnerCase.OwnStage();
            Dictionary<string, string> live = runnerCase.CompleteEnvironment();
            if (settingsFactory != null) Assert.True(File.Exists(settingsFactory(runnerCase)), "the owned stage policy was not written");

            var budget = System.Diagnostics.Stopwatch.StartNew();
            SlimRun run = runnerCase.Run(live,
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "ec-" + label + "-attempt-1",
                    "ec-" + label + "-invocation-1", "ec-" + label + "-runner-1", "ec-" + label + "-script-1"),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", runnerCase.Page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tGoodbye Mega"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "3", CourseGroup,
                    "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));
            budget.Stop();

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(8, run.Answers.Length);
            string execution = run.Answers[2];
            Assert.False(string.IsNullOrEmpty(execution), run.Describe());
            AuthoredResults(run);
            Assert.Equal("Released: Failed", run.Answers[6]);
            Assert.Equal("0", run.RunnerExit);
            //◆ BoundInference:
            //◆   From:       The release runner exits and the driver reports its Job drained.
            //◆   Warrants:   The Job reached the driver alone without a separate worker-exit wait.
            //◆   LeavesOpen: An independent worker identity or cause of its exit.
            Assert.True(run.Drained, run.Describe());

            Dictionary<string, string> read = runnerCase.CompleteEnvironment();
            string activation = Activation(runnerCase, read, execution);
            return new ArmResult(label, runnerCase, read, execution, activation, budget.ElapsedMilliseconds);
        }

        //◆ Scope:
        //◆   Covers:     Exercise the unmodified default execution deadline in a real browser with two widely separated
        //◆               continued failures. The pre-Dispose observer reads the accepted Failed deadline and exact
        //◆               duration settings through a healthy connection.
        //◆   Excludes:   Background completion or spontaneous closure of the live connection at the deadline.
        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Keep the observer's read before Dispose. Use shipping final-wait after Dispose to establish
        //◆               readiness, both qualified jobs, reclamation and the resource series. Join the observer on
        //◆               every exit.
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
                                AssertPreDisposeAcceptedDeadline(caseArg, readArg, execution, activation,
                                    false, DefaultExecutionDurationTicks);
                                capturedExecution = execution;
                                capturedActivation = activation;
                            });
                    },
                    LongCaptureJobBoundMs, LongCaptureStepsBudgetMs,
                    StockRunnerCase.Step("make"),
                    StockRunnerCase.Step("observe-clock", "activating"),
                    StockRunnerCase.Step("call", "BeginExecution", "lc-attempt-1", "lc-invocation-1",
                        "lc-runner-1", "lc-script-1"),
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
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "4", CourseGroup,
                        "VerifyProperty", "#greeting\ttext\tGoodbye Mega"),
                    StockRunnerCase.Step("observe-clock", "failure-one"),
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Use a real SlimSteps pause between the failures and independently time it on the
                    //◇               driver.
                    //◇   Because:    The separated windows are observed rather than inferred from provider or sample
                    //◇               clocks.
                    StockRunnerCase.Step("pause",
                        LongCaptureSeparationPauseMs.ToString(CultureInfo.InvariantCulture)),
                    StockRunnerCase.Step("observe-clock", "before-failure-two"),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "5", CourseGroup,
                        "VerifyProperty", "#greeting\ttext\tFarewell Mega"),
                    StockRunnerCase.Step("observe-clock", "failure-two"),
                    StockRunnerCase.Step("pause",
                        LongCaptureSecondPauseMs.ToString(CultureInfo.InvariantCulture)),
                    StockRunnerCase.Step("observe-clock", "after-deadline"),
                    StockRunnerCase.Step("observe"),
                    StockRunnerCase.Step("await-marker", markerPath, nonce,
                        LongCaptureMarkerBoundMs.ToString(CultureInfo.InvariantCulture)),
                    StockRunnerCase.Step("observe-clock", "released"),
                    StockRunnerCase.Step("call", "Dispose"),
                    StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage,
                        LongCaptureHostExitBoundMs.ToString(CultureInfo.InvariantCulture)),
                    StockRunnerCase.Step("observe-clock", "host-exited"));
                budget.Stop();

                Assert.NotNull(observer);
                observer.Stop();
                observer.Join(LongCaptureObserverJoinBoundMs);

                Assert.True(run.Launch.NormalCompletion, run.Describe());
                Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
                Assert.Null(run.Transport);
                Assert.Equal(9, run.Answers.Length);
                Assert.False(string.IsNullOrEmpty(run.Answers[2]), run.Describe());
                Assert.StartsWith(PassedRow, run.Answers[3]);
                Assert.StartsWith(PassedRow, run.Answers[4]);
                Assert.StartsWith(PassedRow, run.Answers[5]);
                Assert.StartsWith(SlimException, run.Answers[6]);
                Assert.Contains("Failed", run.Answers[6]);
                Assert.StartsWith(SlimException, run.Answers[7]);
                Assert.Contains("Failed", run.Answers[7]);
                //◆ Scope:
                //◆   Covers:     Check transport, runner exit and drain for owned cleanup.
                //◆   Excludes:   The exact idempotent Dispose answer.
                Assert.Equal("0", run.RunnerExit);
                Assert.True(run.Drained, run.Describe());

                //◆ BoundInference:
                //◆   From:       The live post-deadline sample and later pinned exit share the same PID and birth.
                //◆   Warrants:   That same host was observed alive before Dispose and exited after it.
                //◆   LeavesOpen: Cause of exit.
                SlimMember hostSeen = OnlyHost(run, runnerCase.RuntimeImage);
                string[] hostExit = HostExit(run);
                Assert.Equal("exited", hostExit[3]);
                Assert.Equal(hostSeen.Pid.ToString(CultureInfo.InvariantCulture), hostExit[0]);
                Assert.Equal(hostSeen.CreatedTicks.ToString(CultureInfo.InvariantCulture), hostExit[1]);
                Assert.NotNull(hostExit[4]);
                Assert.Null(hostExit[5]);

                double observedSeparationMs = DriverClockObservation.MillisecondsBetween(
                    DriverClockObservation.Read(run.Report, "failure-one"),
                    DriverClockObservation.Read(run.Report, "before-failure-two"));
                Assert.True(observedSeparationMs >= LongCaptureSeparationPauseMs, "the observed driver span"
                    + " between the two failures was only " + observedSeparationMs + " ms: " + run.Describe());

                //◆ Invariant:    Compare driver Stopwatch marks only to other marks from that driver. At the record
                //◆               read, their elapsed time exceeds the default duration.
                double toAfterDeadline = DriverClockObservation.MillisecondsBetween(
                    DriverClockObservation.Read(run.Report, "activating"),
                    DriverClockObservation.Read(run.Report, "after-deadline"));
                Assert.True(toAfterDeadline >= DefaultExecutionDurationTicks / TimeSpan.TicksPerMillisecond,
                    "only " + toAfterDeadline + " ms had actually elapsed before the pre-Dispose read: "
                        + run.Describe());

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
                //◆ Duty:
                //◆   Actor:      The case.
                //◆   Do:         Stop and join the observer even if launch threw before its callback. No late observer
                //◆               may open another child under the root during cleanup.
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
            runnerCase.RemovePrivateStage();
        }

        //◆ Scope:
        //◆   Covers:     Calibrate the same pre-Dispose deadline mechanism with the accepted 20-second override,
        //◆               without Chrome, a failed command or a video job.
        //◆   Excludes:   The default duration or long capture. This isolates a disabled timer or a Deadline elected
        //◆               only by Dispose.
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
                    StockRunnerCase.Step("call", "BeginExecutionWithDuration", "cal-attempt-1",
                        "cal-invocation-1", "cal-runner-1", "cal-script-1",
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

        //◆ Scope:        Hold one live navigation at its original execution cut. Observe one uncertain delivery, one
        //◆               timeout window and one completed qualified job, with no navigation replay or separately
        //◆               invented blocking failure.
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
                                //◇ CiteReliedOnFact:
                                //◇   Source:     The owned responder socket.
                                //◇   Fact:       Retirement may close it before the late response write.
                            }),
                        CalibrationJobBoundMs, CalibrationStepsBudgetMs,
                        StockRunnerCase.Step("make"),
                        StockRunnerCase.Step("observe-clock", "before-held-activation"),
                        StockRunnerCase.Step("call", "BeginExecutionWithDuration", "held-attempt",
                            "held-invocation", "held-runner", "held-script",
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
                    Assert.Equal(VideoRules.Mp4V2RuleId, artifact.GetProperty("qualificationRule").GetString());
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
                    //◇ CiteReliedOnFact:
                    //◇   Source:     The clipped Playwright call and Mega's wait.
                    //◇   Fact:       Either may report the same elapsed cut first.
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
            runnerCase.RemovePrivateStage();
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


        //◆ BoundInference:
        //◆   From:       Accepted Failed on the exact recorded Deadline's Lifecycle basis and duration settings,
        //◆               read before Dispose.
        //◆   Warrants:   The deadline mechanism elected the terminal before cleanup. A disabled timer or Dispose-only
        //◆               election cannot supply that witness.
        private static void AssertAcceptedDeadlineTerminal(JsonElement overviewAnswer, JsonElement rowsAnswer,
            bool expectedOverridden, long expectedDurationTicks)
        {
            Assert.Equal("Found", overviewAnswer.GetProperty("status").GetString());
            JsonElement body = overviewAnswer.GetProperty("overview");
            JsonElement terminal = body.GetProperty("terminal");
            Assert.Equal("Failed", terminal.GetProperty("outcome").GetString());
            Assert.Equal("Lifecycle", terminal.GetProperty("basis").GetProperty("kind").GetString());
            string basis = terminal.GetProperty("basis").GetProperty("factId").GetString();
            Assert.False(string.IsNullOrEmpty(basis), "the accepted Lifecycle terminal names no fact");
            JsonElement settings = body.GetProperty("activation").GetProperty("settings");
            Assert.Equal(expectedOverridden, settings.GetProperty("durationOverridden").GetBoolean());
            Assert.Equal(expectedDurationTicks, long.Parse(
                settings.GetProperty("executionDurationTicks").GetString(), CultureInfo.InvariantCulture));
            JsonElement timeline = rowsAnswer.GetProperty("timeline");
            Assert.NotEqual(JsonValueKind.Null, timeline.ValueKind);
            bool basisNamesDeadline = false;
            foreach (JsonElement entry in timeline.EnumerateArray())
            {
                JsonElement lifecycle = entry.GetProperty("lifecycle");
                if (lifecycle.ValueKind != JsonValueKind.Null
                    && lifecycle.GetProperty("kind").GetString() == "Deadline"
                    && lifecycle.GetProperty("identity").GetString() == basis)
                    basisNamesDeadline = true;
            }
            Assert.True(basisNamesDeadline, "the accepted terminal's basis names no recorded Deadline");
        }

        //◆ Scope:
        //◆   Covers:     Read the accepted terminal, duration settings and raw Deadline fact before Dispose.
        //◆   Excludes:   Timeline completeness or any background effect. The item-bounded page carries the timeline
        //◆               before the index.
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

        //◆ Scope:        After shipping final-wait, check readiness, both disjoint windows and jobs, their qualified
        //◆               MP4s, stills, reclamation and the published resource series, including reported misses.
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
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Give the long record a 2048-item rows budget.
            //◇   Because:    Two roughly 400-frame windows plus timeline, trigger and job rows exceed the short pair's
            //◇               500-item budget.
            CommandRun rows = runnerCase.Command(read, "--mega-review", "rows", "--execution", execution,
                "--activation", activation, "--format", "json", "--max-items", "2048", "--max-bytes", "33554432");
            Assert.True(rows.Launch.NormalCompletion && rows.Launch.SingleProcess, rows.Describe());
            Assert.Equal(0, rows.Launch.ExitCode);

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
                JsonElement videoItem = CompletenessItem(completeness, "FailureVideo");
                Assert.Equal("ContinuedFailure", videoItem.GetProperty("triggerClass").GetString());
                Assert.Equal("Complete", videoItem.GetProperty("standing").GetString());
                JsonElement host = overviewAnswer.GetProperty("overview").GetProperty("activation").GetProperty("host");

                //◆ BoundInference:
                //◆   From:       The two separated real failures.
                //◆   Warrants:   Two disjoint windows and separately closed jobs. The case exercises no overlap.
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
                    Assert.Equal(VideoRules.Mp4V2RuleId,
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

                //◆ Invariant:    Each indexed source frame names exactly one of the two windows, so a shared frame
                //◆               fails independently of the set-intersection check.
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

                string frames = Path.Combine(runnerCase.DataRoot, execution.ToLowerInvariant(), "frames");
                Assert.Empty(Directory.Exists(frames) ? Directory.GetFiles(frames, "frame-*.jpg")
                    : new string[0]);
                samples = ReadAllSamples(runnerCase, read, execution, activation, host, out pageCount);
                AssertResourceSeriesDisclosure(overviewAnswer, samples);
            }

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Require a genuinely multi-page series in the long case.
            //◇   Because:    A helper that reads only the first page cannot establish the long-capture observation.
            Assert.True(pageCount > 1, "the long course's own series stayed on one page (" + pageCount
                + "); expected a genuine multi-page walk");
        }

        private static void AuthoredResults(SlimRun run)
        {
            Assert.Equal(PassedRow, run.Answers[3]);
            Assert.StartsWith(SlimException, run.Answers[4]);
            Assert.Contains("Failed", run.Answers[4]);
            Assert.Equal(PassedRow, run.Answers[5]);
        }

        //◆ Invariant:    Only the Required FailureVideo obligation for the actual ContinuedFailure is added. The rest
        //◆               of the owned-stage profile, including worker idle terms, stays fixed.
        private static string RequiredFailureVideoSettings(StockRunnerCase runnerCase, string trigger = "ContinuedFailure")
        {
            var lines = new List<string>(StockRunnerCase.EvidenceSettings);
            lines.Insert(lines.Count - 1, "obligation=FailureVideo,Required," + trigger);
            string path = runnerCase.SettingsFile;
            File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            return path;
        }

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
            bool ownsOverview = true;
            try
            {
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

                JsonDocument rowGroupsDocument;
                JsonElement rowGroups = ReadRowGroups(arm.Case, arm.Read, arm.Execution, arm.Activation,
                    out rowGroupsDocument);
                bool ownsRowGroups = true;
                try
                {
                    int pageCount;
                    SampleSummary samples = ReadAllSamples(arm.Case, arm.Read, arm.Execution, arm.Activation,
                        host, out pageCount);
                    //◆ Invariant:    The short pair still requires its complete series to fit one page.
                    Assert.Equal(1, pageCount);
                    CommonRead result = new CommonRead(overviewDocument, overviewAnswer, rowGroupsDocument,
                        rowGroups, samples);
                    ownsRowGroups = false;
                    ownsOverview = false;
                    return result;
                }
                finally
                {
                    if (ownsRowGroups) rowGroupsDocument.Dispose();
                }
            }
            finally
            {
                if (ownsOverview) overviewDocument.Dispose();
            }
        }

        //◆ Invariant:    Follow each rows continuation with identical bound source. An intermediate Partial/None may
        //◆               leave a group unestablished; terminal Found/None establishes all five. Validate uniqueness
        //◆               across all groups and retain only the assembled index and jobs.
        //◆ Scope:
        //◆   Covers:     Bound this test's page walk with MaxRowsPages.
        //◆   Excludes:   A production page-count guarantee or an actual page response in the materialized RowGroups.
        private static JsonElement ReadRowGroups(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string execution, string activation, out JsonDocument document)
        {
            const int MaxRowsPages = 50;
            var pages = new List<JsonDocument>();
            try
            {
                var index = new List<JsonElement>();
                var jobs = new List<JsonElement>();
                var seen = new HashSet<string>();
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
                    string pageSourceText = answer.GetProperty("source").GetRawText();
                    if (sourceText == null) sourceText = pageSourceText;
                    else Assert.Equal(sourceText, pageSourceText);

                    int unestablished = MergeGroup(answer, "timeline", null, seen, TimelinePositionKey)
                        + MergeGroup(answer, "index", index, seen, IndexKey)
                        + MergeGroup(answer, "jobs", jobs, seen, JobIdKey)
                        + MergeGroup(answer, "triggers", null, seen, IdentityKey)
                        + MergeGroup(answer, "gaps", null, seen, IdentityKey);
                    if (status == "Found") Assert.Equal(0, unestablished);
                    else { Assert.Equal("Partial", status); Assert.True(unestablished > 0, answer.GetRawText()); }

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
                        writer.WriteStartObject();
                        WriteGroup(writer, "index", index);
                        WriteGroup(writer, "jobs", jobs);
                        writer.WriteEndObject();
                    }
                    document = JsonDocument.Parse(stream.ToArray());
                }
                return document.RootElement;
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
                if (into != null) into.Add(entry);
            }
            return 0;
        }

        private static string IdentityKey(JsonElement entry) { return entry.GetProperty("identity").GetString(); }
        //◆ Invariant:    Index uniqueness is role-qualified. VideoInput, AdmittedStill and VideoOutput do not share a
        //◆               declared cross-role identity.
        private static string IndexKey(JsonElement entry)
        {
            return entry.GetProperty("role").GetString() + ":" + entry.GetProperty("identity").GetString();
        }
        private static string JobIdKey(JsonElement entry)
        {
            return entry.GetProperty("job").GetProperty("jobId").GetString();
        }
        private static string TimelinePositionKey(JsonElement entry)
        {
            return entry.GetProperty("stream").GetString() + "#" + entry.GetProperty("position").GetString();
        }

        //◆ Invariant:    Follow published series continuation to null. Terminal Found/None is required; an intermediate
        //◆               page can be Found/None at the item bound or Partial/Capacity at the byte bound. Other
        //◆               standings fail.
        //◆ Scope:
        //◆   Covers:     Count actual pages under this test's MaxSeriesPages runaway guard.
        //◆   Excludes:   A production page-count bound.
        private static SampleSummary ReadAllSamples(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string execution, string activation, JsonElement host, out int pageCount)
        {
            const int MaxSeriesPages = 50;
            var pages = new List<JsonDocument>();
            try
            {
                var all = new List<JsonElement>();
                int gapCount = 0;
                JsonElement resourceGap = default;
                string after = null;
                string sourcePin = null;
                var continuations = new HashSet<string>(StringComparer.Ordinal);
                var ticks = new HashSet<string>(StringComparer.Ordinal);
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
                    string observedPin = BoundSourcePin(answer.GetProperty("source"), read["MEGA_DATA_ROOT"],
                        execution, activation);
                    if (sourcePin == null) sourcePin = observedPin;
                    else Assert.Equal(sourcePin, observedPin);
                    string status = answer.GetProperty("status").GetString();
                    string fault = answer.GetProperty("fault").GetString();
                    foreach (JsonElement sample in answer.GetProperty("samples").EnumerateArray())
                    {
                        string tick = sample.GetProperty("tickId").GetString();
                        Assert.True(!string.IsNullOrEmpty(tick) && ticks.Add(tick), "a series tick was repeated or unnamed");
                        all.Add(sample);
                    }
                    foreach (JsonElement gap in answer.GetProperty("gaps").EnumerateArray())
                    {
                        gapCount++;
                        if (gap.GetProperty("origin").GetString() != "ResourceSeries") continue;
                        Assert.Equal(JsonValueKind.Undefined, resourceGap.ValueKind);
                        resourceGap = gap.Clone();
                    }
                    JsonElement afterElement = answer.GetProperty("after");
                    after = afterElement.ValueKind == JsonValueKind.Null ? null : afterElement.GetString();
                    if (after == null) Assert.True(status == "Found" && fault == "None",
                        "the terminal series page was status=" + status + " fault=" + fault);
                    else Assert.True((status == "Found" && fault == "None")
                        || (status == "Partial" && fault == "Capacity"),
                        "an intermediate series page was status=" + status + " fault=" + fault);
                    if (after == null) break;
                    Assert.True(after.Length > 0 && continuations.Add(after), "the series cursor did not advance");
                }
                pageCount = page;
                return AssertMeaningfulResourceSamples(all, host, gapCount, resourceGap);
            }
            finally
            {
                foreach (JsonDocument document in pages) document.Dispose();
            }
        }

        //◆ Scope:
        //◆   Covers:     The pinned command/evidence prefixes and binding of one paged series selection.
        //◆   Excludes:   The operational-command tail, which may advance while these pages are read.
        private static string BoundSourcePin(JsonElement source, string root, string execution, string activation)
        {
            var parts = new List<string>();
            foreach (string stream in new[] { "commands", "evidence" })
            {
                JsonElement prefix = source.GetProperty(stream);
                if (stream == "evidence" && prefix.ValueKind == JsonValueKind.Null)
                { parts.Add("evidence:null"); continue; }
                JsonElement binding = prefix.GetProperty("binding");
                Assert.Equal(root, binding.GetProperty("root").GetProperty("identity").GetString());
                Assert.Equal(execution, binding.GetProperty("executionId").GetString());
                Assert.Equal(activation, binding.GetProperty("activationId").GetString());
                parts.Add(prefix.GetProperty("sourceId").GetString() + "/" + prefix.GetProperty("end").GetString()
                    + "/" + prefix.GetProperty("lastSequence").GetString() + "/"
                    + prefix.GetProperty("chainDigest").GetString());
            }
            return string.Join("|", parts) + "|" + source.GetProperty("final").GetBoolean();
        }

        //◆ Scope:
        //◆   Covers:     Record driver separation and span, run wall time, sample counts, ranges and disclosed gaps for
        //◆               the operator.
        //◆   Excludes:   A performance threshold.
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

        //◆ Precondition: A whole page requires a null continuation. Found alone does not establish completeness.
        private static void CompletePage(JsonElement answer)
        {
            Assert.Equal("Found", answer.GetProperty("status").GetString());
            Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
        }

        private static void AssertVideoArm(ArmResult video)
        {
            using (CommonRead read = ReadCommon(video))
            {
                JsonElement body = read.OverviewAnswer.GetProperty("overview");
                JsonElement completeness = read.OverviewAnswer.GetProperty("readiness").GetProperty("completeness");
                AssertResourceSeriesDisclosure(read.OverviewAnswer, read.Samples);
                JsonElement videoItem = CompletenessItem(completeness, "FailureVideo");
                Assert.Equal("ContinuedFailure", videoItem.GetProperty("triggerClass").GetString());
                Assert.Equal("Complete", videoItem.GetProperty("standing").GetString());

                JsonElement jobs = read.RowGroups.GetProperty("jobs");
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

                //◆ BoundInference:
                //◆   From:       The indexed video output's Unknown availability.
                //◆   Warrants:   The rows read did not stat or fetch the file. Its worker-authored artifact carries no
                //◆               command.
                List<JsonElement> outputs = Roles(read.RowGroups, "VideoOutput");
                Assert.Equal(1, outputs.Count);
                JsonElement indexed = outputs[0];
                Assert.Equal("Unknown", indexed.GetProperty("availability").GetString());
                JsonElement artifact = indexed.GetProperty("artifact");
                Assert.NotEqual(JsonValueKind.Null, artifact.ValueKind);
                Assert.Equal(JsonValueKind.Null, artifact.GetProperty("command").ValueKind);
                Assert.Equal(jobId, artifact.GetProperty("jobId").GetString());
                Assert.Equal(VideoRules.Mp4V2RuleId, artifact.GetProperty("qualificationRule").GetString());
                Assert.Equal(output.GetProperty("artifactId").GetString(), artifact.GetProperty("artifactId").GetString());
                Assert.Equal(0, Roles(read.RowGroups, "AdmittedStill").Count);

                //◆ Invariant:    Each source frame names a window accepted by this job. The case uses record membership
                //◆               rather than guessing from paths.
                JsonElement jobWindows = entry.GetProperty("job").GetProperty("windowIds");
                Assert.NotEqual(JsonValueKind.Null, jobWindows.ValueKind);
                var ownedWindows = new List<string>();
                foreach (JsonElement windowId in jobWindows.EnumerateArray()) ownedWindows.Add(windowId.GetString());
                List<JsonElement> inputs = Roles(read.RowGroups, "VideoInput");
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
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Check the actual MP4 container signature.
                //◇   Because:    The filename alone does not establish the produced representation.
                Assert.True(bytes.Length > 12, "the encoded output is too small to carry a container: " + produced);
                Assert.Equal("ftyp", Encoding.ASCII.GetString(bytes, 4, 4));

                string frames = Path.Combine(video.Case.DataRoot, video.Execution.ToLowerInvariant(), "frames");
                Assert.Empty(Directory.Exists(frames) ? Directory.GetFiles(frames, "frame-*.jpg") : new string[0]);

                video.Samples = read.Samples;
                video.ArtifactBytes = bytes.Length;
                video.JobCount = 1;
            }
        }

        private static void AssertNoVideoArm(ArmResult none)
        {
            using (CommonRead read = ReadCommon(none))
            {
                AssertResourceSeriesDisclosure(read.OverviewAnswer, read.Samples);

                Assert.Equal(0, read.RowGroups.GetProperty("jobs").GetArrayLength());
                Assert.Equal(0, Roles(read.RowGroups, "VideoOutput").Count);
                Assert.Equal(0, Roles(read.RowGroups, "VideoInput").Count);
                Assert.Equal(0, Roles(read.RowGroups, "AdmittedStill").Count);

                //◆ Scope:        Use the absent frame directory together with absent jobs and rows as the off-arm
                //◆               witness.
                string frames = Path.Combine(none.Case.DataRoot, none.Execution.ToLowerInvariant(), "frames");
                Assert.False(Directory.Exists(frames), "a no-video arm produced a frames folder: " + frames);

                none.Samples = read.Samples;
                none.ArtifactBytes = 0;
                none.JobCount = 0;
            }
        }

        //◆ BoundInference:
        //◆   From:       Published samples, the required resource standing and its failure item.
        //◆   Warrants:   Observed samples remain available and a missed interval stays visible with its reason.
        private static void AssertResourceSeriesDisclosure(JsonElement overviewAnswer, SampleSummary samples)
        {
            JsonElement completeness = overviewAnswer.GetProperty("readiness").GetProperty("completeness");
            JsonElement series = CompletenessItem(completeness, "ResourceSeries");
            Assert.Equal("Required", series.GetProperty("requirement").GetString());
            Assert.Equal(samples.SampleCount.ToString(CultureInfo.InvariantCulture),
                series.GetProperty("present").GetString());
            JsonElement gap = samples.ResourceGap;
            bool resourceMiss = gap.ValueKind != JsonValueKind.Undefined;
            Assert.Equal(resourceMiss ? "Missing" : "Complete", series.GetProperty("standing").GetString());
            if (!resourceMiss) return;

            Assert.Equal("Missing", gap.GetProperty("kind").GetString());
            Assert.Equal("Required", gap.GetProperty("obligation").GetProperty("requirement").GetString());
            string reason = gap.GetProperty("reason").GetString();
            Assert.False(string.IsNullOrWhiteSpace(reason));
            Assert.Equal(reason, series.GetProperty("reason").GetString());
            Assert.Contains(overviewAnswer.GetProperty("failureItems").GetProperty("items").EnumerateArray(),
                item => item.GetProperty("kind").GetString() == "required-evidence-gap"
                    && item.GetProperty("reason").GetString() == reason);
        }

        private static JsonElement CompletenessItem(JsonElement completeness, string source)
        {
            foreach (JsonElement item in completeness.GetProperty("items").EnumerateArray())
                if (item.GetProperty("source").GetString() == source) return item;
            Assert.True(false, "no completeness item named " + source + ": " + completeness);
            return default;
        }

        private static List<JsonElement> Roles(JsonElement answer, string role)
        {
            var found = new List<JsonElement>();
            foreach (JsonElement entry in answer.GetProperty("index").EnumerateArray())
                if (entry.GetProperty("role").GetString() == role) found.Add(entry);
            return found;
        }

        //◆ Precondition: Resolve a produced artifact's execution-relative path only under this execution's folder in
        //◆               the actual data root.
        private static string Produced(string root, string execution, string relativePath)
        {
            Assert.False(string.IsNullOrEmpty(relativePath));
            Assert.False(Path.IsPathRooted(relativePath), "an artifact path is relative: " + relativePath);
            string resolved = Path.Combine(root, execution.ToLowerInvariant(), relativePath.Replace('/', '\\'));
            Assert.True(File.Exists(resolved), "the execution-relative artifact names no file: " + resolved);
            return resolved;
        }

        //◆ Scope:
        //◆   Covers:     Check units, observed zero, same-domain receipt order and exact runtime-host custody. Require
        //◆               each machine counter, a derived machine CPU share, an own CPU share and at least one own
        //◆               processor, memory or I/O counter to be observed.
        //◆   Excludes:   A causal command link or a role assigned to the other owned processes beyond their published
        //◆               custody category.
        //◆ Precondition: For a machine CPU share, the adjacent pair must both carry Observed busy and capacity
        //◆               counters, with nonnegative busy delta and positive capacity delta. The first row lacks a
        //◆               predecessor and may be Unavailable.
        private static SampleSummary AssertMeaningfulResourceSamples(List<JsonElement> samples, JsonElement host,
            int gapCount, JsonElement resourceGap)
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
                    //◆ BoundInference:
                    //◆   From:       The process private-byte metric.
                    //◆   Warrants:   Process footprint including native memory.
                    //◆   LeavesOpen: Managed retained bytes and cumulative allocations.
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
                minMemory == long.MaxValue ? 0 : minMemory, maxMemory == long.MinValue ? 0 : maxMemory, gapCount, resourceGap);
        }

        //◆ Invariant:    Every measured field accepts Observed or Unavailable in its declared unit. Zero is a valid
        //◆               Observed value.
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

        //◆ Scope:
        //◆   Covers:     Write the paired run measurements beside its logs.
        //◆   Excludes:   An asserted ratio or performance verdict.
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

        private static ArmResult RunCadenceArm(string label, bool framesOn)
        {
            var runnerCase = StockRunnerCase.OwnStage();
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

        //◆ Scope:        Check normal call and row completion, exact release, runner exit and owned kick drain for
        //◆               every cadence arm. The public record supplies the durable Failed terminal.
        private static void AssertCadenceRun(SlimRun run)
        {
            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(8, run.Answers.Length);
            Assert.False(string.IsNullOrEmpty(run.Answers[2]), run.Describe());
            AuthoredResults(run);
            Assert.Equal("Released: Failed", run.Answers[6]);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());
        }

        private static string[] CadenceSteps(string label, string page)
        {
            return new[]
            {
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "fc-" + label + "-attempt-1",
                    "fc-" + label + "-invocation-1", "fc-" + label + "-runner-1", "fc-" + label + "-script-1"),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tGoodbye Mega"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "3", CourseGroup,
                    "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose")
            };
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give the authored page a fixed paint count and leave the command targets untouched.
        //◇   Because:    It repaints for about six seconds, then stays still while running the same authored rows as
        //◇               the ordinary page.
        private static void PrepareMotionPage(StockRunnerCase runnerCase)
        {
            File.AppendAllText(new Uri(runnerCase.Page).LocalPath,
                "<style>@keyframes capture-motion{from{transform:translateX(0)}to{transform:translateX(24px)}}"
                + "#capture-motion{width:16px;height:16px;background:#a40;animation:capture-motion .5s linear "
                + MotionPasses.ToString(CultureInfo.InvariantCulture)
                + " alternate}</style><div id=\"capture-motion\"></div>",
                new UTF8Encoding(false));
        }

        //◆ Invariant:    Only the ON arm's Required FailureVideo obligation differs. The case computes a digest of the
        //◆               exact deployed bytes.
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

        private static Dictionary<string, string> SharedReviewEnvironment(StockRunnerCase runnerCase,
            string sharedDataRoot)
        {
            Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
            environment["MEGA_DATA_ROOT"] = sharedDataRoot;
            return environment;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Require Resolved and an exact durable settings digest, including BOM and line endings.
        //◇   Because:    A missing, unreadable or malformed setting can mimic no frames. The OFF arm needs this
        //◇               positive policy witness, and the resolved cadence supplies the quiet-tail floor.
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

        //◆ Scope:
        //◆   Covers:     Measure observed selected frames, same-domain receipt differences and the tail to the job
        //◆               end. The ON arm requires positive frame bytes, named windows and Complete. The OFF arm
        //◆               requires no frames, files or jobs in the real data root.
        //◆   Excludes:   Independent decoding, decode latency, per-window timing in a merged job, frame age,
        //◆               managed allocation, per-frame cost and oversampling inferred from Discarded or Losses.
        private static FrameSelection MeasureSelection(string label, int runners, bool framesOn,
            string dataRoot, string execution, CommonRead common, long elapsedMs,
            string settingsDigest)
        {
            long cadenceTicks = ResolvedCadenceTicks(common, settingsDigest);
            List<JsonElement> inputs = Roles(common.RowGroups, "VideoInput");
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
                Assert.Equal(0, common.RowGroups.GetProperty("jobs").GetArrayLength());
                return new FrameSelection(label, runners, false, elapsedMs, settingsDigest, execution,
                    common.Samples, 0, 0, 0, 0, 0, null);
            }

            Assert.True(inputs.Count >= 2,
                "the changing page selected fewer than two frames (" + inputs.Count + "): " + execution);
            Assert.Equal(1, common.RowGroups.GetProperty("jobs").GetArrayLength());
            JsonElement video = CompletenessItem(completeness, "FailureVideo");
            Assert.Equal("ContinuedFailure", video.GetProperty("triggerClass").GetString());
            Assert.Equal("Complete", video.GetProperty("standing").GetString());

            var frames = new List<SelectedFrame>();
            string domain = null;
            long totalBytes = 0;
            foreach (JsonElement entry in inputs)
            {
                JsonElement raw = entry.GetProperty("rawFrame");
                Assert.NotEqual(JsonValueKind.Null, raw.ValueKind);
                Assert.Equal("Observed", raw.GetProperty("representation").GetString());
                long bytes = Int64Of(raw.GetProperty("content").GetProperty("length"));
                Assert.True(bytes > 0, "a selected frame carried no bytes: " + raw.GetRawText());
                totalBytes += bytes;
                JsonElement source = raw.GetProperty("source");
                string frameDomain = source.GetProperty("clockDomain").GetString();
                Assert.False(string.IsNullOrEmpty(frameDomain), raw.GetRawText());
                if (domain == null) domain = frameDomain;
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

            //◆ Invariant:    Each selected frame names a window listed by an accepted job in the producing domain.
            //◆               Only its first image may precede the job; its next member must be consecutive.
            var extents = new Dictionary<string, long[]>();
            foreach (JsonElement entry in common.RowGroups.GetProperty("jobs").EnumerateArray())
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
                long[] extent = extents[frame.WindowId];
                Assert.True(frame.ReceiptTick <= extent[1], "a selected image follows its job's end");
                if (frame.ReceiptTick < extent[0])
                {
                    SelectedFrame[] members = frames.Where(member => member.WindowId == frame.WindowId).ToArray();
                    Assert.Same(members[0], frame);
                    Assert.Single(members.Where(member => member.ReceiptTick < extent[0]));
                    if (members.Length > 1) Assert.Equal(1L, members[1].Sequence - frame.Sequence);
                }
            }
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Require the tail to the accepted job end to exceed one resolved cadence.
            //◇   Because:    The controlled page stills and the record shows a quiet tail without imposing a
            //◇               speed threshold or comparing instants across domains.
            SelectedFrame lastFrame = frames[frames.Count - 1];
            long tailTicks = extents[lastFrame.WindowId][1] - lastFrame.ReceiptTick;
            Assert.True(tailTicks > cadenceTicks, "the last selected frame sits within one resolved cadence ("
                + cadenceTicks + " ticks) of the end of its own window, so no still tail was observed: "
                + tailTicks + " ticks");

            return new FrameSelection(label, runners, true, elapsedMs, settingsDigest, execution,
                common.Samples, frames.Count, totalBytes, Smallest(steps), Largest(steps),
                tailTicks / TimeSpan.TicksPerMillisecond, domain);
        }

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

        //◆ Scope:
        //◆   Covers:     Write each arm's measurements and overlap note for the operator alongside the named competing
        //◆               load.
        //◆   Excludes:   An acceptance verdict, company-VM generalization, browser-tree casting cost, oversampling,
        //◆               per-frame cost and managed allocation.
        //◆ BoundInference:
        //◆   From:       Published machine cpuPercent.
        //◆   Warrants:   The observed whole-host share, including competing load and Chrome. Per-process
        //◆               cpuPercentOfMachine remains available in the underlying record and is not summarized here.
        //◆   LeavesOpen: The runtime process's own CPU share or browser-side capture cost.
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

        //◆ BoundInference:
        //◆   From:       Zero selected frames in this course's completed summary.
        //◆   Warrants:   A measured OFF arm. An ON arm must establish at least two selected frames.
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
            internal string SettingsDigest { get; }
            internal SampleSummary Samples { get; set; }
            internal long ArtifactBytes { get; set; }
            internal int JobCount { get; set; }
        }

        //◆ Invariant:    Overview and materialized RowGroups JsonElements remain borrowed from their two documents
        //◆               until the caller disposes them. Series pages are disposed inside ReadAllSamples.
        private sealed class CommonRead : IDisposable
        {
            internal CommonRead(JsonDocument overviewDocument, JsonElement overviewAnswer,
                JsonDocument rowGroupsDocument, JsonElement rowGroups, SampleSummary samples)
            {
                OverviewDocument = overviewDocument;
                OverviewAnswer = overviewAnswer;
                RowGroupsDocument = rowGroupsDocument;
                RowGroups = rowGroups;
                Samples = samples;
            }
            internal JsonDocument OverviewDocument { get; }
            internal JsonElement OverviewAnswer { get; }
            internal JsonDocument RowGroupsDocument { get; }
            internal JsonElement RowGroups { get; }
            internal SampleSummary Samples { get; }
            public void Dispose()
            {
                OverviewDocument.Dispose();
                RowGroupsDocument.Dispose();
            }
        }

        private sealed class SampleSummary
        {
            internal SampleSummary(int sampleCount, int cpuObservations, double minCpuSharePercent,
                double maxCpuSharePercent, double meanCpuSharePercent, long minMemoryInUseBytes,
                long maxMemoryInUseBytes, int gapCount, JsonElement resourceGap)
            {
                SampleCount = sampleCount;
                CpuObservations = cpuObservations;
                MinCpuSharePercent = minCpuSharePercent;
                MaxCpuSharePercent = maxCpuSharePercent;
                MeanCpuSharePercent = meanCpuSharePercent;
                MinMemoryInUseBytes = minMemoryInUseBytes;
                MaxMemoryInUseBytes = maxMemoryInUseBytes;
                GapCount = gapCount;
                ResourceGap = resourceGap;
            }
            internal int SampleCount { get; }
            internal int CpuObservations { get; }
            internal double MinCpuSharePercent { get; }
            internal double MaxCpuSharePercent { get; }
            internal double MeanCpuSharePercent { get; }
            internal long MinMemoryInUseBytes { get; }
            internal long MaxMemoryInUseBytes { get; }
            //◆ BoundInference:
            //◆   From:       A disclosed resource gap.
            //◆   Warrants:   A missed sampling interval remains visible in the evidence. The case does not require an
            //◆               empty gap list.
            internal int GapCount { get; }
            internal JsonElement ResourceGap { get; }
        }
    }
}
