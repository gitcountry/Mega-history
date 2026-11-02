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

        //◆ The product's own frozen default execution duration, TimeSpan.FromMinutes(20).Ticks; a 20s
        //◆  override is the accepted minimum (ExecutionLifecycle.ShortestExecutionDuration), used only by
        //◆  the calibration Fact below.
        private const long DefaultExecutionDurationTicks = 12000000000;
        private const long ShortOverrideDurationSeconds = 20;
        //◆ The cold EstablishSession bound, the real separation between the two ContinuedFailure windows,
        //◆  a further pause past the default deadline, and the bounds for the after-deadline marker wait
        //◆  and the post-Dispose host-exit join. The harness bounds (inner steps/outer Job) sit above all
        //◆  of that with cleanup headroom; they bound this test's own driver, never the product's deadline.
        //◆ The label wait covers the scripted prefix. The marker bounds its read barrier; the join covers
        //◆  unfinished reads after the runner returns or fails, with the label wait explicitly stopped.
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
        private const int CalibrationJobBoundMs = 270000;

        //◆ Compare the same real session/failure/release workload in two fresh independent owned hosts: one
        //◆ frozen profile declares a Required FailureVideo obligation for the ContinuedFailure a failing
        //◆ VerifyProperty actually makes, the other declares none. Resource sampling is unconditional in
        //◆ both (O75), so every public counter claim below is read from both arms, never only the video one.
        //◆ The video arm proves one original job completed once with a qualified native MediaFoundation
        //◆ output, exact source-frame membership and reclamation after that output; the no-video arm proves
        //◆ no video job was ever requested. Both read their own real workload's own release kick, drained
        //◆ by its own Job; this case issues no rescue request and manufactures no completion.
        //◇ Small corpora do not prove4096-frame/dense-prefix cost or a 20-minute profile: this establishes
        //◇ that the real counters are actually produced and bound to this exact workload, nothing larger.
        [Fact]
        public void RequiredFailureVideo_AndNoVideo_RunTheSameRows_WithPublicResourcesAndNormalOwnedCompletion()
        {
            ArmResult video = RunArm("video", RequiredFailureVideoSettings);
            ArmResult none = RunArm("none", null);

            AssertVideoArm(video);
            AssertNoVideoArm(none);

            WriteCostSummary(video, none);
        }

        //◆ One real course: establish a session, fail one authored VerifyProperty on purpose so it elapses its
        //◆ own default operation budget, end the session, release normally. settingsFactory null selects this
        //◆ case's own default profile (no obligation line at all); non-null writes one extra obligation line
        //◆ over that same default, exactly as the existing worker-loss case already does for its own file.
        private static ArmResult RunArm(string label, Func<StockRunnerCase, string> settingsFactory)
        {
            var runnerCase = new StockRunnerCase();
            Dictionary<string, string> live = runnerCase.CompleteEnvironment();
            if (settingsFactory != null) live["MEGA_EVIDENCE_SETTINGS"] = settingsFactory(runnerCase);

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

            Dictionary<string, string> read = ReviewEnvironment(runnerCase);
            string activation = Activation(runnerCase, read, execution);
            return new ArmResult(label, runnerCase, read, execution, activation, budget.ElapsedMilliseconds);
        }

        //◆ No BeginExecutionWithDuration override is ever sent, so the host arms the product's own
        //◆  unmodified default deadline. After two real disjoint ContinuedFailure windows and a further
        //◆  pause past that deadline, an observer (started from the reportReady callback, before launch)
        //◆  reads the public record from a healthy connection -- before Dispose -- and asserts only what
        //◆  must precede Dispose: the already accepted Failed/Deadline terminal and its own duration
        //◆  settings. The blocked script then proceeds to Dispose, which is what actually ends the host.
        //◆  The host's own earlier running connection is not promised to close itself (PRODUCT.md:383/O74).
        //◆ Readiness, the two closed jobs, their qualified MP4s, reclamation and the resource series are
        //◆  background work no fixed pause can establish, so they are read only after Dispose, through the
        //◆  existing shipping --mega-final-wait course; the observer is joined on every path.
        //◇ A static page would repeat one frame for the whole span, so this case's own page gets a small
        //◇  moving rectangle (the already-reviewed footage-motion pattern), never touching #greeting.
        [Fact]
        public void LongPhysicalCapture_EndsAtTheDefault20MinuteDeadlineAcrossSeparatedContinuedFailureWindows()
        {
            var runnerCase = new StockRunnerCase();
            File.AppendAllText(new Uri(runnerCase.Page).LocalPath,
                "<style>@keyframes capture-motion{from{transform:translateX(0)}to{transform:translateX(24px)}}"
                + "#capture-motion{width:16px;height:16px;background:#a40;animation:capture-motion .5s linear infinite alternate}"
                + "</style><div id=\"capture-motion\"></div>", new UTF8Encoding(false));
            Dictionary<string, string> live = runnerCase.CompleteEnvironment();
            live["MEGA_EVIDENCE_SETTINGS"] = RequiredFailureVideoSettings(runnerCase);
            Dictionary<string, string> read = LongCourseReadEnvironment(runnerCase);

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
            Dictionary<string, string> read = ReviewEnvironment(runnerCase);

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
                    Assert.Equal(RepresentationRules.Mp4V1RuleId,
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
        private static string RequiredFailureVideoSettings(StockRunnerCase runnerCase)
        {
            var lines = new List<string>(StockRunnerCase.EvidenceSettings);
            lines.Insert(lines.Count - 1, "obligation=FailureVideo,Required,ContinuedFailure");
            string path = runnerCase.NewFile("evidence-settings-failure-video.txt");
            File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            return path;
        }

        //◆ The live profile plus the read-root allowances a review or final-wait mode requires.
        private static Dictionary<string, string> ReviewEnvironment(StockRunnerCase runnerCase)
        {
            Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
            environment["MEGA_REVIEW_MAX_CONCURRENT_READS"] = "4";
            environment["MEGA_REVIEW_PAGE_ITEMS"] = "200";
            environment["MEGA_REVIEW_PAGE_BYTES"] = "1048576";
            environment["MEGA_REVIEW_SOURCE_PAGE_FACTS"] = "2048";
            environment["MEGA_REVIEW_SOURCE_PAGE_BYTES"] = "65536";
            environment["MEGA_REVIEW_OUTPUT_BUFFER_BYTES"] = "8192";
            environment["MEGA_REVIEW_MAX_OUTPUT_BYTES"] = "16777216";
            return environment;
        }

        //◆ As ReviewEnvironment, with the 1MiB source page the record frame-row cap already admits: a 64KiB
        //◆  source page can leave readiness Pending (Capacity) once the source grows past the small pair
        //◆  workload, while this coherent 1MiB inner ask reaches Published. The outer page allowance is
        //◆  raised to several asks wide (32MiB): equal to the inner ask, the first charged offer would zero
        //◆  the whole outer budget before End ever arrives (Sweep.OfferBudget charges the offered allowance,
        //◆  not bytes read), leaving every page Partial/Capacity forever. The item ceiling is raised with it
        //◆  for this course's own doubled index (two windows' VideoInput entries).
        private static Dictionary<string, string> LongCourseReadEnvironment(StockRunnerCase runnerCase)
        {
            Dictionary<string, string> environment = ReviewEnvironment(runnerCase);
            environment["MEGA_REVIEW_SOURCE_PAGE_BYTES"] = "1048576";
            environment["MEGA_REVIEW_PAGE_BYTES"] = "33554432";
            environment["MEGA_REVIEW_PAGE_ITEMS"] = "2048";
            return environment;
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

            CommandRun rows = arm.Case.Command(arm.Read, "--mega-review", "rows", "--execution", arm.Execution,
                "--activation", arm.Activation, "--format", "json", "--max-items", "200",
                "--max-bytes", "1048576");
            Assert.True(rows.Launch.NormalCompletion && rows.Launch.SingleProcess, rows.Describe());
            Assert.Equal(0, rows.Launch.ExitCode);
            JsonDocument rowsDocument = JsonDocument.Parse(rows.Output);
            JsonElement rowsAnswer = rowsDocument.RootElement.GetProperty("answer");
            CompletePage(rowsAnswer);

            int pageCount;
            SampleSummary samples = ReadAllSamples(arm.Case, arm.Read, arm.Execution, arm.Activation, host,
                out pageCount);
            //◆ This short pair's own series still fits its original single-page completeness claim; the
            //◆  generic multi-page walk a long course needs must not narrow this discriminating oracle.
            Assert.Equal(1, pageCount);
            return new CommonRead(overviewDocument, overviewAnswer, rowsDocument, rowsAnswer, samples);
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
            Assert.Equal(RepresentationRules.Mp4V1RuleId, artifact.GetProperty("qualificationRule").GetString());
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

        //◆ One small plain JSON summary beside this case's own run/command logs, for human review: elapsed
        //◆  wall time, published sample/observation counts, the observed CPU share range and mean, the
        //◆  observed memory range and the produced artifact's own byte total. No ratio between the two arms
        //◆  is asserted; this is a record of what was measured, not a performance verdict. Written through
        //◆  the same System.Text.Json namespace already used to read, rather than hand-escaped text.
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

        //◆ One run arm's own case, binding and timing; mutable only to carry the resource/artifact summary
        //◆  from its own assertion pass to the shared cost-summary writer.
        private sealed class ArmResult
        {
            internal ArmResult(string label, StockRunnerCase runnerCase, Dictionary<string, string> read,
                string execution, string activation, long elapsedMs)
            {
                Label = label;
                Case = runnerCase;
                Read = read;
                Execution = execution;
                Activation = activation;
                ElapsedMs = elapsedMs;
            }
            internal string Label { get; }
            internal StockRunnerCase Case { get; }
            internal Dictionary<string, string> Read { get; }
            internal string Execution { get; }
            internal string Activation { get; }
            internal long ElapsedMs { get; }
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
