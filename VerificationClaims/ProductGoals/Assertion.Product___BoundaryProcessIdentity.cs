//◆ Scope: Checks published browser-loss identity, terminal basis and resource readings.
//◆ Best-known arts: real-path acceptance testing; independent expected values and reached-phase witnesses.
//◇ Minimal sufficiency: One exact owned member avoids machine-wide process inference.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.ProductGoals
{
    public sealed class BoundaryProcessIdentityProductTest
    {
        private readonly ITestOutputHelper _output;

        public BoundaryProcessIdentityProductTest(ITestOutputHelper output)
        {
            _output = output;
        }

        private const string CoursePage = "BoundaryProcessIdentity";
        private const string CourseGroup = "Boundary";
        private const string SlimException = "__EXCEPTION__:";
        private const string Void = "/__VOID__/";
        private const string PassedRow = "Passed: ";
        private const int KilledExitCode = 9;
        //◇ CiteReliedOnFact:
        //◇   Source:     Boundary producer identities.
        //◇   Fact:       A member exit may name the exited process. A control-connection loss names the connection.
        private const string MemberSubject = "chrome-member";
        private const string ControlSubject = "chrome-control";
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Locate the reached provider-loss command by its authored identity.
        //◇   Because:    Timeline order alone cannot identify the command after browser death.
        private const int AfterDeathRow = 3;

        //◆ Scope:
        //◆   Covers:     Terminate one exact observed browser root of the owned Job. Match the published loss to that
        //◆               PID and birth and tie terminal election to the execution's ending fact.
        //◆   Excludes:   An auxiliary member as the browser root, a process named for a connection loss, or death
        //◆               itself as an elected cause.
        [Fact]
        public void ControlledLiveMemberExit_KeepsItsExactIdentity_InThePublishedShippingRows()
        {
            var runnerCase = StockRunnerCase.OwnStage();
            var policy = new List<string>(StockRunnerCase.EvidenceSettings);
            policy.Insert(policy.Count - 1, "obligation=BrowserDiagnostics,Required,run");
            File.WriteAllText(runnerCase.SettingsFile, string.Join("\n", policy) + "\n", new UTF8Encoding(false));
            SlimRun run = runnerCase.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "bp-attempt-1", "", "bp-invocation-1",
                    "bp-runner-1", "bp-script-1", "", "", ""),
                StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage, "200"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", runnerCase.Page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tHello Mega"),
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Keep the browser live across several sample intervals.
                //◇   Because:    The actual samples, not the pause, establish coverage.
                StockRunnerCase.Step("pause", "3500"),
                StockRunnerCase.Step("observe"),
                StockRunnerCase.Step("kill-observed-browser", PinnedBrowserImage.Image),
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Issue one real provider operation after the observed death.
                //◇   Because:    The runtime's own command course supplies the resulting loss evidence.
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "3", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tHello Mega"),
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Keep the same host live after browser loss.
                //◇   Because:    Later resource samples can witness the membership change.
                StockRunnerCase.Step("pause", "3500"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"),
                StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage, "20000"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(7, run.Answers.Length);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            Assert.NotNull(run.Killed);
            Assert.Null(run.Killed.Refusal);
            Assert.True(run.Killed.Pid > 0, run.Describe());
            Assert.True(run.Killed.CreatedTicks > 0, run.Describe());
            Assert.Equal(KilledExitCode, run.Killed.ExitCode);
            SlimMember terminated = OwnedBrowserRoot(run, run.Killed.Pid);
            Assert.Equal(run.Killed.CreatedTicks, terminated.CreatedTicks);

            Assert.Equal(PassedRow, run.Answers[2]);
            Assert.Equal(PassedRow, run.Answers[3]);
            Assert.StartsWith(SlimException, run.Answers[4]);
            //◆ Scope:
            //◆   Covers:     Normal End releases Failed for the unestablished authored operation (REQ-042).
            //◆   Excludes:   An established command result for the lost operation.
            Assert.StartsWith("Released: Failed", run.Answers[5]);
            Assert.Equal(Void, run.Answers[6]);

            List<HostExit> hostExits = ReadHostExits(run);
            Assert.Equal(2, hostExits.Count);
            Assert.Equal("running", hostExits[0].Standing);
            Assert.NotNull(hostExits[0].Pid);
            Assert.Equal("exited", hostExits[1].Standing);
            Assert.Equal("0", hostExits[1].ExitCode);
            Assert.Equal(hostExits[0].Pid, hostExits[1].Pid);
            Assert.Equal(hostExits[0].Created, hostExits[1].Created);

            Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
            CommandRun locate = runnerCase.Command(environment, "--mega-review", "locate", "--run", "bp-runner-1",
                "--test", "bp-script-1", "--attempt", "bp-attempt-1", "--format", "json");
            Assert.True(locate.Launch.NormalCompletion && locate.Launch.SingleProcess, locate.Describe());
            Assert.Equal(0, locate.Launch.ExitCode);
            string executionId = null, activationId = null;
            using (JsonDocument document = JsonDocument.Parse(locate.Output))
            {
                JsonElement items = document.RootElement.GetProperty("answer").GetProperty("items");
                Assert.Equal(1, items.GetArrayLength());
                foreach (JsonElement item in items.EnumerateArray())
                {
                    JsonElement binding = item.GetProperty("binding");
                    executionId = binding.GetProperty("executionId").GetString();
                    activationId = binding.GetProperty("activationId").GetString();
                }
            }
            Assert.False(string.IsNullOrEmpty(executionId));
            Assert.False(string.IsNullOrEmpty(activationId));

            //◇ CiteReliedOnFact:
            //◇   Source:     Shipping final-wait and review grammar.
            //◇   Fact:       FinalWait takes execution and activation as one --execution pair. Review uses separate
            //◇               flags.
            string report = runnerCase.NewFile("boundary-final-wait-report.txt");
            CommandRun finalWait = runnerCase.Command(environment, "--mega-final-wait", "--report-file", report,
                "--execution", executionId, activationId,
                "--timeout-seconds", "20", "--poll-ms", "500");
            Assert.True(finalWait.Launch.NormalCompletion && finalWait.Launch.SingleProcess, finalWait.Describe());
            Assert.Equal(0, finalWait.Launch.ExitCode);
            Assert.True(File.Exists(report), "the final-wait report was never written");

            CommandRun overview = runnerCase.Command(environment, "--mega-review", "overview", "--execution",
                executionId, "--activation", activationId, "--format", "json");
            Assert.True(overview.Launch.NormalCompletion && overview.Launch.SingleProcess, overview.Describe());
            Assert.Equal(0, overview.Launch.ExitCode);
            string overviewCommands;
            string overviewEvidence;
            string terminalBasis;
            using (JsonDocument document = JsonDocument.Parse(overview.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Found", answer.GetProperty("status").GetString());
                Assert.Equal("Published", answer.GetProperty("readiness").GetProperty("kind").GetString());
                JsonElement body = answer.GetProperty("overview");
                JsonElement diagnostics = Assert.Single(body.GetProperty("completeness").GetProperty("items").EnumerateArray(),
                    item => item.GetProperty("source").GetString() == "BrowserDiagnostics");
                Assert.Equal("Required", diagnostics.GetProperty("requirement").GetString());
                Assert.Equal("Missing", diagnostics.GetProperty("standing").GetString());
                Assert.True(long.Parse(diagnostics.GetProperty("missing").GetString(), CultureInfo.InvariantCulture) > 0);
                JsonElement terminal = body.GetProperty("terminal");
                Assert.Equal("Failed", terminal.GetProperty("outcome").GetString());
                JsonElement basis = terminal.GetProperty("basis");
                Assert.Equal("Lifecycle", basis.GetProperty("kind").GetString());
                terminalBasis = basis.GetProperty("factId").GetString();
                JsonElement local = body.GetProperty("localPublication");
                Assert.NotEqual(JsonValueKind.Null, local.ValueKind);
                Assert.Equal("Verified", local.GetProperty("standing").GetString());
                JsonElement source = body.GetProperty("source");
                JsonElement binding = source.GetProperty("commands").GetProperty("binding");
                Assert.Equal(executionId, binding.GetProperty("executionId").GetString());
                Assert.Equal(activationId, binding.GetProperty("activationId").GetString());
                overviewCommands = source.GetProperty("commands").GetRawText();
                overviewEvidence = source.GetProperty("evidence").GetRawText();
            }

            IEnumerable<JsonElement> timeline = ReadLossPages(runnerCase, environment, executionId, activationId,
                overviewCommands, overviewEvidence, series: false);
            string normalEndIdentity = AssertLossEvidenceAndElectedEnding(timeline, run.Killed,
                out DateTimeOffset exitBefore, out DateTimeOffset exitAfter, out DateTimeOffset findingAfter);
            Assert.Equal(normalEndIdentity, terminalBasis);

            //◆ Scope:
            //◆   Covers:     Time-indexed resource samples from the exact execution source.
            //◆   Excludes:   Attributing the loss from the sample series.
            var samples = new List<JsonElement>(ReadLossPages(runnerCase, environment, executionId, activationId,
                overviewCommands, overviewEvidence, series: true));
            Assert.True(samples.Count >= 2, "CPU interval coverage needs successive actual readings");
            bool cpuObserved = false;
            bool memoryObserved = false;
            bool browserMeasuredBeforeExit = false;
            bool hostMeasuredAfterExit = false;
            long? exitedBrowserProcessorTime = null;
            bool findingObserved = findingAfter != default(DateTimeOffset);
            int qualifyingProcessorTotals = 0;
            int hostPid = int.Parse(hostExits[0].Pid, CultureInfo.InvariantCulture);
            long hostBirth = long.Parse(hostExits[0].Created, CultureInfo.InvariantCulture);
            foreach (JsonElement sample in samples)
            {
                JsonElement cpu = sample.GetProperty("cpuPercent");
                if (cpu.GetProperty("disposition").GetString() == "Observed")
                {
                    Assert.Equal("percent-of-machine", cpu.GetProperty("unit").GetString());
                    double value = double.Parse(cpu.GetProperty("recordedValue").GetString(), CultureInfo.InvariantCulture);
                    Assert.InRange(value, 0.0, 100.0);
                    cpuObserved = true;
                }
                JsonElement memory = sample.GetProperty("memoryInUseBytes");
                if (memory.GetProperty("disposition").GetString() == "Observed")
                {
                    Assert.Equal("byte", memory.GetProperty("unit").GetString());
                    Assert.True(long.Parse(memory.GetProperty("recordedValue").GetString(), CultureInfo.InvariantCulture) > 0);
                    memoryObserved = true;
                }
                JsonElement time = sample.GetProperty("observed");
                if (time.GetProperty("utcDisposition").GetString() != "Observed") continue;
                bool beforeExit = time.GetProperty("utcAfter").GetDateTimeOffset() < exitBefore;
                bool afterExit = time.GetProperty("utcBefore").GetDateTimeOffset() > exitAfter;
                bool afterFinding = findingObserved
                    && time.GetProperty("utcBefore").GetDateTimeOffset() > findingAfter;
                bool hostMeasured = false;
                foreach (JsonElement own in sample.GetProperty("own").EnumerateArray())
                {
                    JsonElement process = own.GetProperty("process");
                    int pid = process.GetProperty("pid").GetInt32();
                    long birth = process.GetProperty("startTime").GetDateTimeOffset().UtcTicks;
                    bool measured = own.GetProperty("privateBytes").GetProperty("disposition").GetString()
                        == "Observed";
                    if (pid == run.Killed.Pid && birth == run.Killed.CreatedTicks)
                    {
                        if (measured && beforeExit) browserMeasuredBeforeExit = true;
                        JsonElement processorTime = own.GetProperty("processorTime");
                        if (afterFinding && processorTime.GetProperty("disposition").GetString() == "Observed")
                        {
                            //◇ JustifyNonobviousChoice:
                            //◇   Choice:     Compare only samples after the signaled exit finding.
                            //◇   Because:    The producer's source timestamp bracket and the later native finding are
                            //◇               separate observations.
                            long ticks = long.Parse(processorTime.GetProperty("recordedValue").GetString(),
                                CultureInfo.InvariantCulture);
                            if (exitedBrowserProcessorTime.HasValue) Assert.Equal(exitedBrowserProcessorTime.Value, ticks);
                            exitedBrowserProcessorTime = ticks;
                            qualifyingProcessorTotals++;
                        }
                    }
                    if (pid == hostPid && birth == hostBirth && measured) hostMeasured = true;
                }
                if (hostMeasured && afterExit) hostMeasuredAfterExit = true;
            }
            _output.WriteLine("BPI qualifying post-finding CPU totals: " + qualifyingProcessorTotals);
            Assert.True(cpuObserved && memoryObserved, "the published series must contain observed CPU and memory");
            Assert.True(browserMeasuredBeforeExit, "no pre-exit sample measured the exact killed browser");
            Assert.True(hostMeasuredAfterExit, "no post-exit sample measured the exact surviving host");
        }

        //◆ Scope:        Complete resource paging over the fixed source with advancing cursors.
        private static IEnumerable<JsonElement> ReadLossPages(StockRunnerCase runnerCase,
            Dictionary<string, string> environment, string executionId, string activationId,
            string commands, string evidence, bool series)
        {
            string view = series ? "series" : "rows";
            string after = null;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int page = 0; page < 10; page++)
            {
                var arguments = new List<string> { "--mega-review", view, "--execution", executionId,
                    "--activation", activationId, "--format", "json", "--max-items", "200", "--max-bytes", "1048576" };
                if (after != null) { arguments.Add("--after"); arguments.Add(after); }
                CommandRun run = runnerCase.Command(environment, arguments.ToArray());
                Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                Assert.Equal(0, run.Launch.ExitCode);
                using (JsonDocument document = JsonDocument.Parse(run.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    JsonElement source = answer.GetProperty("source");
                    Assert.Equal(commands, source.GetProperty("commands").GetRawText());
                    Assert.Equal(evidence, source.GetProperty("evidence").GetRawText());
                    if (!series) Assert.Equal("0", answer.GetProperty("unknownExcluded").GetString());
                    string status = answer.GetProperty("status").GetString();
                    string fault = answer.GetProperty("fault").GetString();
                    after = answer.GetProperty("after").GetString();
                    bool found = status == "Found" && fault == "None";
                    bool continued = status == "Partial" && fault == (series ? "Capacity" : "None");
                    Assert.True(found || (after != null && continued), run.Describe());
                    if (after != null) Assert.True(after.Length > 0 && seen.Add(after), run.Describe());
                    foreach (JsonElement item in answer.GetProperty(series ? "samples" : "timeline").EnumerateArray())
                        yield return item.Clone();
                }
                if (after == null) yield break;
            }
            Assert.True(false, view + " did not reach its terminal page within 10 requests");
        }

        private static SlimMember OwnedBrowserRoot(SlimRun run, int pid)
        {
            foreach (SlimObservation observation in run.Observations)
                foreach (SlimMember member in observation.Members)
                {
                    if (member.Pid != pid) continue;
                    Assert.Equal(PinnedBrowserImage.Image, member.Image);
                    Assert.NotNull(member.CommandLine);
                    Assert.DoesNotContain("--type=", member.CommandLine);
                    return member;
                }
            Assert.True(false, "the terminated pid was not an observed owned member: " + run.Describe());
            return null;
        }

        //◆ Scope:
        //◆   Covers:     One exact ProcessExitObserved browser-root fact and connection losses without process
        //◆               attribution, alongside the post-death command's unestablished outcome and exactly one
        //◆               NormalEnd. Compare the terminal basis to that ending identity.
        //◆   Excludes:   A delivered terminal or observed effect inferred from a loss row. Other observed auxiliary
        //◆               exits remain lawful.
        private static string AssertLossEvidenceAndElectedEnding(IEnumerable<JsonElement> timeline, SlimKill killed,
            out DateTimeOffset exitBefore, out DateTimeOffset exitAfter, out DateTimeOffset findingAfter)
        {
            exitBefore = default(DateTimeOffset);
            exitAfter = default(DateTimeOffset);
            findingAfter = default(DateTimeOffset);
            bool exactExit = false;
            bool sawAnyProcessExitObserved = false;
            int lostAfterDeath = 0;
            int normalEnds = 0;
            string normalEnd = null;
            foreach (JsonElement entry in timeline)
            {
                JsonElement command;
                if (entry.TryGetProperty("command", out command) && command.ValueKind != JsonValueKind.Null)
                {
                    JsonElement result = command.GetProperty("result");
                    int row = command.GetProperty("admission").GetProperty("meaning").GetProperty("row")
                        .GetInt32();
                    if (row == AfterDeathRow)
                    {
                        Assert.Equal(JsonValueKind.Null, result.ValueKind);
                        if (command.GetProperty("uncertainty").GetString() == "ProviderLost") lostAfterDeath++;
                    }
                    else if (result.ValueKind != JsonValueKind.Null)
                        Assert.Equal("Succeeded", result.GetProperty("kind").GetString());
                }
                JsonElement lifecycle;
                if (!entry.TryGetProperty("lifecycle", out lifecycle) || lifecycle.ValueKind == JsonValueKind.Null)
                    continue;
                string kind = lifecycle.GetProperty("kind").GetString();
                if (kind == "NormalEnd")
                {
                    normalEnds++;
                    normalEnd = lifecycle.GetProperty("identity").GetString();
                }
                if (kind != "BoundaryObservation") continue;
                if (lifecycle.GetProperty("boundary").GetString() != "Chrome") continue;
                string observation = lifecycle.GetProperty("observation").GetString();
                string effect = lifecycle.GetProperty("effect").GetString();
                JsonElement lossCommand = lifecycle.GetProperty("command");
                bool attributed = lossCommand.ValueKind != JsonValueKind.Null;
                //◇ CiteReliedOnFact:
                //◇   Source:     AuthoredLineExecution.ObservedCause and ExecutionLifecycle.ObservedLossFact.
                //◇   Fact:       The command-named cause carries that command and effect None. A drained observation
                //◇               carries no command and effect Unknown. Timing alone cannot assign either.
                Assert.Equal(attributed ? "None" : "Unknown", effect);
                Assert.Equal("None", lifecycle.GetProperty("delivery").GetString());
                JsonElement participant = lifecycle.GetProperty("participant");
                //◆ Invariant:    The command-named cause has no participant ID. A drained observation can name its own
                //◆               subject.
                if (attributed) Assert.Equal(JsonValueKind.Null, lifecycle.GetProperty("participantId").ValueKind);
                if (observation == "Disconnected")
                {
                    //◆ Invariant:    A control-connection loss carries no participant for either producer route.
                    Assert.Equal(JsonValueKind.Null, participant.ValueKind);
                    if (!attributed) Assert.Equal(ControlSubject, lifecycle.GetProperty("participantId").GetString());
                    continue;
                }
                if (observation != "ProcessExitObserved") continue;
                sawAnyProcessExitObserved = true;
                if (!attributed) Assert.Equal(MemberSubject, lifecycle.GetProperty("participantId").GetString());
                Assert.NotEqual(JsonValueKind.Null, participant.ValueKind);
                if (participant.GetProperty("pid").GetInt32() != killed.Pid) continue;
                DateTimeOffset birth = DateTimeOffset.Parse(participant.GetProperty("startTime").GetString(),
                    CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
                Assert.Equal(killed.CreatedTicks, birth.UtcTicks);
                Assert.Equal(MemberSubject, participant.GetProperty("role").GetString());
                exactExit = true;
                JsonElement occurrence = lifecycle.GetProperty("source");
                if (occurrence.ValueKind == JsonValueKind.Object &&
                    occurrence.GetProperty("utcDisposition").GetString() == "Observed")
                {
                    exitBefore = occurrence.GetProperty("utcBefore").GetDateTimeOffset();
                    exitAfter = occurrence.GetProperty("utcAfter").GetDateTimeOffset();
                }
                JsonElement finding = lifecycle.GetProperty("observed");
                if (finding.ValueKind == JsonValueKind.Object &&
                    finding.GetProperty("utcDisposition").GetString() == "Observed")
                {
                    findingAfter = finding.GetProperty("utcAfter").GetDateTimeOffset();
                }
            }
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Distinguish a missing observation from a different observed identity in diagnostics.
            //◇   Because:    Neither can satisfy the exact-match oracle.
            Assert.True(exactExit, sawAnyProcessExitObserved
                ? "a Chrome ProcessExitObserved row was published but none carried pid " + killed.Pid + "/" + killed.CreatedTicks
                : "no Chrome ProcessExitObserved row was published at all");
            Assert.True(exitBefore != default(DateTimeOffset) && exitAfter >= exitBefore,
                "the killed browser's exit needs an observed UTC occurrence for the resource comparison");
            Assert.True(lostAfterDeath > 0,
                "no provider-loss uncertainty was published for the authored row issued after the death");
            Assert.Equal(1, normalEnds);
            return normalEnd;
        }


        private sealed class HostExit
        {
            internal string Pid;
            internal string Created;
            internal string Standing;
            internal string ExitCode;
        }

        private static List<HostExit> ReadHostExits(SlimRun run)
        {
            var found = new List<HostExit>();
            foreach (string line in run.Report)
            {
                if (!line.StartsWith("host-exit ", StringComparison.Ordinal)) continue;
                string[] parts = line.Split(' ');
                Assert.Equal(7, parts.Length);
                found.Add(new HostExit
                {
                    Pid = ChildText.Decode(parts[1]),
                    Created = ChildText.Decode(parts[2]),
                    Standing = ChildText.Decode(parts[4]),
                    ExitCode = ChildText.Decode(parts[5]),
                });
            }
            return found;
        }
    }
}
