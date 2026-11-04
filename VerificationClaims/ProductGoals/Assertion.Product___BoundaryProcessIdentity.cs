//◆ Checks published browser-loss identity, terminal basis and resource readings.
//◆ Best-known arts: real-path acceptance testing; independent expected values and reached-phase witnesses.
//◇ Minimal sufficiency: One exact owned member avoids machine-wide process inference.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class BoundaryProcessIdentityProductTest
    {
        private const string CoursePage = "BoundaryProcessIdentity";
        private const string CourseGroup = "Boundary";
        private const string SlimException = "__EXCEPTION__:";
        private const string Void = "/__VOID__/";
        //◆ A successful EstablishSession/VerifyProperty carries no detail text, so its status-plus-message
        //◆  wire answer is exactly "Passed: ".
        private const string PassedRow = "Passed: ";
        //◆ This stimulus's own chosen termination code, so the observed exit code is a value this case
        //◆  supplied rather than one read back from the product.
        private const int KilledExitCode = 9;
        //◆ The subjects the loss producer names per kind: a member exit names the exited process, and a
        //◆  control-connection loss names the connection and never a process.
        private const string MemberSubject = "chrome-member";
        private const string ControlSubject = "chrome-control";
        //◆ The authored row this case issues after the death, so the reached provider-loss trace is selected by
        //◆  that authored row's own identity rather than by a position in the published timeline.
        private const int AfterDeathRow = 3;

        //◆ Use preobserved birth/image/owned identity; retain boundary/cause, unknown tails and
        //◆ auxiliary-vs-provider loss.
        //◆ One real shipping course terminates exactly one owned browser root (selected by pid, birth,
        //◆ image and a root command line, never "--type="); published rows must carry that same identity,
        //◆ a control-connection loss stays a connection fact naming no process, and the accepted terminal
        //◆ is elected from this execution's own ending fact, so the death stays evidence instead of a
        //◆ proclaimed cause (the two lawful producer paths are distinguished at their own site below).
        //◇ Integration dependency, not weakened here: the Reader33 copy/publication fix is absent from this root,
        //◇ so the final-wait and publication gate below can fail for that reason until it lands.
        [Fact]
        public void ControlledLiveMemberExit_KeepsItsExactIdentity_InThePublishedShippingRows()
        {
            var runnerCase = new StockRunnerCase();
            SlimRun run = runnerCase.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "bp-attempt-1", "", "bp-invocation-1",
                    "bp-runner-1", "bp-script-1", "", "", ""),
                //◆ The private host is pinned alive while the course is active, so its own independent
                //◆  progress across the member death below is this case's own observation.
                StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage, "200"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", runnerCase.Page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tHello Mega"),
                //◇ Keep the browser live over several sample intervals. Only the recorded samples prove coverage.
                StockRunnerCase.Step("pause", "3500"),
                //◆ Membership is read first and the kill selects only from it, so the terminated process is
                //◆  an exact owned member of this run, never a machine-wide name match.
                StockRunnerCase.Step("observe"),
                StockRunnerCase.Step("kill-observed-browser", PinnedBrowserImage.Image),
                //◆ One further real provider operation after the death, so the loss is recorded by the
                //◆  product's own command course rather than by this case asserting it.
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "3", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tHello Mega"),
                //◇ Keep the host live after the browser loss so its series can witness the membership change.
                StockRunnerCase.Step("pause", "3500"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"),
                StockRunnerCase.Step("await-host-exit", runnerCase.RuntimeImage, "20000"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(7, run.Answers.Length);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            //◆ The exact terminated identity, established by the stimulus itself: a refusal is a failure
            //◆  here, never a silently tolerated no-kill.
            Assert.NotNull(run.Killed);
            Assert.Null(run.Killed.Refusal);
            Assert.True(run.Killed.Pid > 0, run.Describe());
            Assert.True(run.Killed.CreatedTicks > 0, run.Describe());
            Assert.Equal(KilledExitCode, run.Killed.ExitCode);
            SlimMember terminated = OwnedBrowserRoot(run, run.Killed.Pid);
            Assert.Equal(run.Killed.CreatedTicks, terminated.CreatedTicks);

            //◆ Real provider work succeeded before the death, and the operation after it is a real recorded
            //◆  loss (the fixture throws for any status that is not Passed or Neutral).
            Assert.Equal(PassedRow, run.Answers[2]);
            Assert.Equal(PassedRow, run.Answers[3]);
            Assert.StartsWith(SlimException, run.Answers[4]);
            //◆ The separate runtime still establishes a truthful terminal, and that terminal is interrupted:
            //◆  the lost owned browser is this session's required execution boundary, the operation after the
            //◆  death establishes neither an observed supported failure nor a success, and the surviving facts
            //◆  therefore support neither ordinary outcome (REQ-042). Its optional trailing message is not
            //◆  part of this claim.
            Assert.StartsWith("Released: Interrupted", run.Answers[5]);
            Assert.Equal(Void, run.Answers[6]);

            //◆ The host kept its own identity across the member death and then ended by itself with 0:
            //◆  independent progress and owned cleanup, not an inferred teardown.
            List<HostExit> hostExits = ReadHostExits(run);
            Assert.Equal(2, hostExits.Count);
            Assert.Equal("running", hostExits[0].Standing);
            Assert.NotNull(hostExits[0].Pid);
            Assert.Equal("exited", hostExits[1].Standing);
            Assert.Equal("0", hostExits[1].ExitCode);
            Assert.Equal(hostExits[0].Pid, hostExits[1].Pid);
            Assert.Equal(hostExits[0].Created, hostExits[1].Created);

            Dictionary<string, string> environment = ReviewEnvironment(runnerCase);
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

            //◆ Final wait selects one execution as a single "--execution EXECUTION ACTIVATION" pair and accepts
            //◆  no "--activation" flag of its own (COMMAND-LINE.md, Final wait); the Review views below are the
            //◆  grammar that takes the two separate flags.
            string report = runnerCase.NewFile("boundary-final-wait-report.txt");
            CommandRun finalWait = runnerCase.Command(environment, "--mega-final-wait", "--report-file", report,
                "--execution", executionId, activationId,
                "--timeout-seconds", "20", "--poll-ms", "500");
            Assert.True(finalWait.Launch.NormalCompletion && finalWait.Launch.SingleProcess, finalWait.Describe());
            Assert.Equal(0, finalWait.Launch.ExitCode);
            Assert.True(File.Exists(report), "the final-wait report was never written");

            CommandRun rows = runnerCase.Command(environment, "--mega-review", "rows", "--execution", executionId,
                "--activation", activationId, "--format", "json", "--max-items", "200", "--max-bytes", "1048576");
            Assert.True(rows.Launch.NormalCompletion && rows.Launch.SingleProcess, rows.Describe());
            Assert.Equal(0, rows.Launch.ExitCode);
            string normalEndIdentity;
            DateTimeOffset exitBefore;
            DateTimeOffset exitAfter;
            using (JsonDocument document = JsonDocument.Parse(rows.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                //◆ One complete page: a still-Partial read would leave the claimed rows unread rather than
                //◆  absent, so it is refused instead of accepted. Found alone does not prove completeness;
                //◆  a null after is the actual claim that no further page remains.
                Assert.Equal("Found", answer.GetProperty("status").GetString());
                Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
                JsonElement commandsPrefix = answer.GetProperty("source").GetProperty("commands")
                    .GetProperty("binding");
                Assert.Equal(executionId, commandsPrefix.GetProperty("executionId").GetString());
                Assert.Equal(activationId, commandsPrefix.GetProperty("activationId").GetString());
                normalEndIdentity = AssertLossEvidenceAndElectedEnding(answer.GetProperty("timeline"), run.Killed,
                    out exitBefore, out exitAfter);
            }

            CommandRun overview = runnerCase.Command(environment, "--mega-review", "overview", "--execution",
                executionId, "--activation", activationId, "--format", "json");
            Assert.True(overview.Launch.NormalCompletion && overview.Launch.SingleProcess, overview.Describe());
            Assert.Equal(0, overview.Launch.ExitCode);
            string overviewCommands;
            string overviewEvidence;
            using (JsonDocument document = JsonDocument.Parse(overview.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Found", answer.GetProperty("status").GetString());
                Assert.Equal("Published", answer.GetProperty("readiness").GetProperty("kind").GetString());
                JsonElement body = answer.GetProperty("overview");
                JsonElement terminal = body.GetProperty("terminal");
                //◆ The death is evidence, not the cause: the accepted terminal is the interrupted outcome
                //◆  elected from this execution's own published normal end, never from the boundary
                //◆  observation that named the dead process and never from timing.
                Assert.Equal("Interrupted", terminal.GetProperty("outcome").GetString());
                JsonElement basis = terminal.GetProperty("basis");
                Assert.Equal("Lifecycle", basis.GetProperty("kind").GetString());
                Assert.Equal(normalEndIdentity, basis.GetProperty("factId").GetString());
                JsonElement local = body.GetProperty("localPublication");
                Assert.NotEqual(JsonValueKind.Null, local.ValueKind);
                Assert.Equal("Verified", local.GetProperty("standing").GetString());
                JsonElement source = body.GetProperty("source");
                overviewCommands = source.GetProperty("commands").GetRawText();
                overviewEvidence = source.GetProperty("evidence").GetRawText();
            }

            //◆ The resource series is read from this execution's own established source and stays a separate
            //◆  fact: a time-indexed sample set beside the loss never becomes its attribution.
            CommandRun series = runnerCase.Command(environment, "--mega-review", "series", "--execution",
                executionId, "--activation", activationId, "--format", "json", "--max-items", "200",
                "--max-bytes", "1048576");
            Assert.True(series.Launch.NormalCompletion && series.Launch.SingleProcess, series.Describe());
            Assert.Equal(0, series.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(series.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                string status = answer.GetProperty("status").GetString();
                Assert.True(status == "Found" || status == "Partial", "series status: " + status);
                Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
                JsonElement source = answer.GetProperty("source");
                Assert.Equal(overviewCommands, source.GetProperty("commands").GetRawText());
                Assert.Equal(overviewEvidence, source.GetProperty("evidence").GetRawText());

                JsonElement samples = answer.GetProperty("samples");
                Assert.True(samples.GetArrayLength() >= 2, "CPU interval coverage needs successive actual readings");
                bool cpuObserved = false;
                bool memoryObserved = false;
                bool browserMeasuredBeforeExit = false;
                bool hostMeasuredAfterExit = false;
                long? exitedBrowserProcessorTime = null;
                int hostPid = int.Parse(hostExits[0].Pid, CultureInfo.InvariantCulture);
                long hostBirth = long.Parse(hostExits[0].Created, CultureInfo.InvariantCulture);
                foreach (JsonElement sample in samples.EnumerateArray())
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
                            if (afterExit && processorTime.GetProperty("disposition").GetString() == "Observed")
                            {
                                //◇ A retained handle can still expose the dead browser's final CPU total.
                                long ticks = long.Parse(processorTime.GetProperty("recordedValue").GetString(),
                                    CultureInfo.InvariantCulture);
                                if (exitedBrowserProcessorTime.HasValue) Assert.Equal(exitedBrowserProcessorTime.Value, ticks);
                                exitedBrowserProcessorTime = ticks;
                            }
                        }
                        if (pid == hostPid && birth == hostBirth && measured) hostMeasured = true;
                    }
                    if (hostMeasured && afterExit) hostMeasuredAfterExit = true;
                }
                Assert.True(cpuObserved && memoryObserved, "the published series must contain observed CPU and memory");
                Assert.True(browserMeasuredBeforeExit, "no pre-exit sample measured the exact killed browser");
                Assert.True(hostMeasuredAfterExit, "no post-exit sample measured the exact surviving host");
            }
        }

        //◆ The one observed member of this run's own Job that carries the terminated pid; its image is the
        //◆ pinned browser and its command line is a browser root, never an auxiliary "--type=" child.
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

        //◆ Walks the published timeline once: the terminated member must appear as a Chrome
        //◆ ProcessExitObserved boundary row carrying that exact pid and birth, every Chrome Disconnected row must
        //◆ name no process whichever lawful producer wrote it, and no boundary row may claim an observed effect
        //◆ or a delivered terminal. An auxiliary member's own exit row is lawful evidence and is left untouched.
        //◆ The same walk reads the reached outcome trace the accepted terminal rests on: no published command
        //◆ result is an observed supported failure, the authored row issued after the death stays an
        //◆ unestablished provider loss, and exactly one normal end is published. Its identity is returned, so
        //◆ the caller can require the terminal to name that ending fact and nothing else.
        private static string AssertLossEvidenceAndElectedEnding(JsonElement timeline, SlimKill killed,
            out DateTimeOffset exitBefore, out DateTimeOffset exitAfter)
        {
            exitBefore = default(DateTimeOffset);
            exitAfter = default(DateTimeOffset);
            bool exactExit = false;
            bool sawAnyProcessExitObserved = false;
            int lostAfterDeath = 0;
            int normalEnds = 0;
            string normalEnd = null;
            foreach (JsonElement entry in timeline.EnumerateArray())
            {
                JsonElement command;
                if (entry.TryGetProperty("command", out command) && command.ValueKind != JsonValueKind.Null)
                {
                    JsonElement result = command.GetProperty("result");
                    int row = command.GetProperty("admission").GetProperty("meaning").GetProperty("row")
                        .GetInt32();
                    if (row == AfterDeathRow)
                    {
                        //◆ Neither ordinary outcome is established for it: an objective result of any kind
                        //◆  would be the product's own answer about an operation the loss ended.
                        Assert.Equal(JsonValueKind.Null, result.ValueKind);
                        if (command.GetProperty("uncertainty").GetString() == "ProviderLost") lostAfterDeath++;
                    }
                    //◆ Every other authored row concluded before the death, so an observed failure here would
                    //◆  make the failed outcome the correct one and this interruption claim wrong.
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
                //◆ The two lawful producers pair exactly: a command-named cause (AuthoredLineExecution's
                //◆  ObservedCause) always carries that command with effect None, and a drained observation
                //◆  (ExecutionLifecycle's ObservedLossFact) always carries no command with effect Unknown.
                //◆  Neither producer may claim an observed effect, and neither is inferred from timing.
                Assert.Equal(attributed ? "None" : "Unknown", effect);
                Assert.Equal("None", lifecycle.GetProperty("delivery").GetString());
                JsonElement participant = lifecycle.GetProperty("participant");
                //◆ ObservedCause always passes a null participantId literal, whichever kind it names, so a
                //◆  command-named cause never carries this fixture's subject ids; only a drained, unattributed
                //◆  observation carries them.
                if (attributed) Assert.Equal(JsonValueKind.Null, lifecycle.GetProperty("participantId").ValueKind);
                if (observation == "Disconnected")
                {
                    //◆ BoundaryLosses.RecordDisconnect never records a participant for a control-connection
                    //◆  loss, so neither producer may fabricate one here for either attribution.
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
            }
            //◆ Triage, not a weaker claim: no row at all (membership never observed Found/Exited) differs
            //◆  from a row present for a different identity, so a RED names which one happened.
            Assert.True(exactExit, sawAnyProcessExitObserved
                ? "a Chrome ProcessExitObserved row was published but none carried pid " + killed.Pid + "/" + killed.CreatedTicks
                : "no Chrome ProcessExitObserved row was published at all");
            Assert.True(exitBefore != default(DateTimeOffset) && exitAfter >= exitBefore,
                "the killed browser's exit needs an observed UTC occurrence for the resource comparison");
            Assert.True(lostAfterDeath > 0,
                "no provider-loss uncertainty was published for the authored row issued after the death");
            //◆ One ending fact per execution, so the returned identity is the only fact the accepted terminal
            //◆  may name and a second ending could not be mistaken for it.
            Assert.Equal(1, normalEnds);
            return normalEnd;
        }

        //◆ StockRunnerCase.CompleteEnvironment() does not carry the seven Review-mode page/fold budgets
        //◆  (COMMAND-LINE.md); these are the values Arrangement.Setup___ShippingRuntimeCommand.cs already uses.
        private static Dictionary<string, string> ReviewEnvironment(StockRunnerCase runnerCase)
        {
            Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
            environment["MEGA_REVIEW_MAX_CONCURRENT_READS"] = "4";
            environment["MEGA_REVIEW_PAGE_ITEMS"] = "100";
            environment["MEGA_REVIEW_PAGE_BYTES"] = "1048576";
            environment["MEGA_REVIEW_SOURCE_PAGE_FACTS"] = "2048";
            environment["MEGA_REVIEW_SOURCE_PAGE_BYTES"] = "65536";
            environment["MEGA_REVIEW_OUTPUT_BUFFER_BYTES"] = "8192";
            environment["MEGA_REVIEW_MAX_OUTPUT_BYTES"] = "16777216";
            return environment;
        }

        //◆ One parsed "host-exit <pid> <created> <waited> <standing> <exitCode> <reason>" SlimSteps report
        //◆  line; SlimRun's own constructor does not parse this kind. A "~" field decodes to null like any other.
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
