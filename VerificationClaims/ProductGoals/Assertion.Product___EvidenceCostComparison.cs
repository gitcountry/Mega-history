//◆ Declares owed measured resource cost of the same workload with and without video.
//◆ Best-known arts: real-path acceptance testing; independent expected values and reached-phase witnesses.
//◇ Minimal sufficiency: A fixed paired workload avoids a general benchmark framework.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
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
        //◇ Dependency, not weakened here: ROOT-CAPTURE-CUT-DECISION148 accepted that a failing verification's
        //◇ own capture boundary must use the execution's own persistence cut rather than its spent provider
        //◇ cut; that production correction is not authorized in this change and is not applied here, so the
        //◇ video arm's job/output claims below are the correct contract and can RED on the current base until
        //◇ it lands. They are not relaxed to accept a silently absent job.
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

            CommandRun series = arm.Case.Command(arm.Read, "--mega-review", "series", "--execution",
                arm.Execution, "--activation", arm.Activation, "--format", "json", "--max-items", "500",
                "--max-bytes", "4194304");
            Assert.True(series.Launch.NormalCompletion && series.Launch.SingleProcess, series.Describe());
            Assert.Equal(0, series.Launch.ExitCode);
            //◆ Nothing of this document survives past the samples it is walked for here: SampleSummary
            //◆  holds only primitives, so this one owned document is disposed before returning, unlike
            //◆  OverviewDocument/RowsDocument whose own JsonElements the caller still reads afterward.
            SampleSummary samples;
            using (JsonDocument seriesDocument = JsonDocument.Parse(series.Output))
            {
                JsonElement seriesAnswer = seriesDocument.RootElement.GetProperty("answer");
                CompletePage(seriesAnswer);
                samples = AssertMeaningfulResourceSamples(seriesAnswer.GetProperty("samples"), host);
            }

            return new CommonRead(overviewDocument, overviewAnswer, rowsDocument, rowsAnswer, samples);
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
            //◆ The correct end-state once ROOT-CAPTURE-CUT-DECISION148's accepted correction lands: the
            //◆  required footage was actually produced, never a weakened accept-zero-video expectation.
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

        //◆ Walks the published series once. Machine-level fields (cpuBusyTime/cpuCapacityTime/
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
        private static SampleSummary AssertMeaningfulResourceSamples(JsonElement samples, JsonElement host)
        {
            const string ByteUnit = "byte";
            const string TicksUnit = "tick100ns";
            const string PercentUnit = "percent-of-machine";

            int count = samples.GetArrayLength();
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
                minMemory == long.MaxValue ? 0 : minMemory, maxMemory == long.MinValue ? 0 : maxMemory);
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
        //◆  so neither is explicitly disposed; the series document has no such later reader and is disposed
        //◆  inside ReadCommon instead of being retained here at all.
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
                long maxMemoryInUseBytes)
            {
                SampleCount = sampleCount;
                CpuObservations = cpuObservations;
                MinCpuSharePercent = minCpuSharePercent;
                MaxCpuSharePercent = maxCpuSharePercent;
                MeanCpuSharePercent = meanCpuSharePercent;
                MinMemoryInUseBytes = minMemoryInUseBytes;
                MaxMemoryInUseBytes = maxMemoryInUseBytes;
            }
            internal int SampleCount { get; }
            internal int CpuObservations { get; }
            internal double MinCpuSharePercent { get; }
            internal double MaxCpuSharePercent { get; }
            internal double MeanCpuSharePercent { get; }
            internal long MinMemoryInUseBytes { get; }
            internal long MaxMemoryInUseBytes { get; }
        }
    }
}
