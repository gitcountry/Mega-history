//◆ Scope: Checks real fixture refusal, forwarding and live-host facts through shipping review.
//◆ Best-known arts: public-entry acceptance; independent authored inputs.
//◇ Minimal sufficiency: Neutral refusal cases need no browser or evidence store.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    //◆ Scope:
    //◆   Covers:     The public fixture in a fresh neutral child, and separately the stock FitSharp 2022.11.13/Slim
    //◆               live-host crossings.
    //◆   Excludes:   A serving runtime on the neutral route. Its real sibling image can launch and then refuse startup
    //◆               on its own missing deployment inputs.
    public sealed class FixtureEntryProductTest
    {
        private const string Refusal = "System.ArgumentException";
        private const string RowsStopped = "Mega row refused: an earlier row was refused, so the script stopped; nothing was sent.";
        private const string NotStarted = "Mega runtime did not start: ";

        private const string RuntimePackage = "Runs_RuntimeCommands.Entry";

        //◆ Scope:
        //◆   Covers:     The deployed image's absent-file failure at Begin.
        //◆   Excludes:   Observing cached construction refusal. HostImage derives its path without checking file
        //◆               presence.


        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Plant retired variables with values a retained reader would reject.
        //◇   Because:    Successful construction distinguishes ignoring those names from tolerating those test values.
        //◇               It does not count private acquisitions.
        [Fact]
        public void FixtureEntry_KeepsTheFirstRootAndIgnoresEveryRetiredSettingName_WhenTheEnvironmentChangesAfterConstruction()
        {
            using (var entry = new FixtureEntryCase())
            {
                Dictionary<string, string> environment = entry.CompleteEnvironment();
                environment["MEGA_CHANNEL_MAX_FRAME_BYTES"] = "65537";
                environment["MEGA_FIXTURE_START_TIMEOUT_MS"] = "1 0";
                environment["MEGA_FIXTURE_ACTIVATE_TIMEOUT_MS"] = "0";
                environment["MEGA_FIXTURE_RELEASE_TIMEOUT_MS"] = "1.5";
                environment["MEGA_FIXTURE_ROW_TIMEOUT_MS"] = "999999999999999999999";
                environment["MEGA_FIXTURE_RETIRE_TIMEOUT_MS"] = "922337203685478";
                environment["MEGA_RUNTIME_EXECUTABLE"] = "C:\\no-such-stage\\no-such-host.exe";
                FixtureRun run = entry.Run(environment,
                    FixtureEntryCase.Step("new"),
                    FixtureEntryCase.Step("set-env", "MEGA_CHANNEL_MAX_FRAME_BYTES", null),
                    FixtureEntryCase.Step("new"),
                    FixtureEntryCase.Step("text"));
                AssertRan(run, 4);
                Assert.True(run.Launch.SingleProcess, run.Describe());
                Assert.True(run.Steps[0].Returned, run.Describe());
                Assert.True(run.Steps[2].Returned, run.Describe());
                Assert.Equal("Mega (no Activated answer)", run.Steps[3].Value);
            }
        }


        //◆ Scope:
        //◆   Covers:     One observed stock fixture assembly path in its deployed package and the independently derived
        //◆               sibling image launched by the real private host.
        //◆   Excludes:   The shipping manifest or a general claim that the binder never shadow copies.
        [Fact]
        public void FixtureEntry_MapsTheFixtureFromItsOwnPackageFolder_AndRunsTheSiblingDerivedHostImage()
        {
            var runner = new StockRunnerCase();
            string derived = SiblingPackageImage(runner.Deployment);
            Assert.Equal(derived, runner.RuntimeImage);

            string[] labels = { "derive-attempt", "", "derive-invocation", "derive-run", "derive-test", "", "", "" };
            SlimRun run = runner.Run(runner.CompleteEnvironment(),
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", new[] { "BeginExecution" }.Concat(labels).ToArray()),
                StockRunnerCase.Step("await-host-exit", derived, "200"),
                StockRunnerCase.Step("observe"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"),
                StockRunnerCase.Step("await-host-exit", derived, "20000"));
            AssertSlimRan(run, 4);
            Assert.Contains(run.Answers[2], new[] { "Released: Succeeded", "Released: outcome unknown" });

            SlimObservation observed = Assert.Single(run.Observations);
            AssertClosureLoadedOnce(observed, runner.Deployment);
            SlimMember host = Assert.Single(observed.Members
                .Where(m => string.Equals(m.Image, derived, StringComparison.OrdinalIgnoreCase)));
            Assert.True(host.CreatedTicks > 0 && host.CommandLine != null, run.Describe());
            Assert.Equal(4, HostArguments(host.CommandLine).Length);

            string[][] exits = run.Report.Where(line => line.StartsWith("host-exit ", StringComparison.Ordinal))
                .Select(line => line.Split(' ')).ToArray();
            Assert.Equal(2, exits.Length);
            Assert.Equal("running", ChildText.Decode(exits[0][4]));
            Assert.Equal(ChildText.Decode(exits[0][1]), ChildText.Decode(exits[1][1]));
            Assert.Equal(ChildText.Decode(exits[0][2]), ChildText.Decode(exits[1][2]));
            Assert.Equal("exited", ChildText.Decode(exits[1][4]));
            Assert.Equal("0", ChildText.Decode(exits[1][5]));
        }

        [Fact]
        public void FixtureEntry_AnswersItsMembersAndRetires_BeforeAnyBegin()
        {
            using (var entry = new FixtureEntryCase())
            {
                FixtureRun run = entry.Run(entry.CompleteEnvironment(),
                    FixtureEntryCase.Step("new"),
                    FixtureEntryCase.Step("acknowledged"),
                    FixtureEntryCase.Step("text"),
                    FixtureEntryCase.Step("execution"),
                    FixtureEntryCase.Step("end"),
                    FixtureEntryCase.Step("dispose"));
                AssertRan(run, 6);
                Assert.True(run.Launch.SingleProcess, run.Describe());
                Assert.Equal("false", run.Steps[1].Value);
                Assert.Equal("Mega (no Activated answer)", run.Steps[2].Value);
                Assert.Equal(Refusal, run.Steps[3].ExceptionType);
                Assert.Equal("Mega has no Activated answer on this fixture.", run.Steps[3].Message);
                Assert.Equal(Refusal, run.Steps[4].ExceptionType);
                Assert.StartsWith("Mega end did not release: ReleaseOwed", run.Steps[4].Message);
                Assert.True(run.Steps[5].Returned, run.Describe());
            }
        }

        //◆ Scope:        Check the timeout frozen at Begin through direct and table End on one stock runner.
        [Fact]
        public void FixtureEntryEnd_ReadsBackTheConfiguredTimeoutFrozenByEachBegin()
        {
            const string runName = "release-settings";
            const string firstTest = "release-first";
            const string firstAttempt = "release-attempt";
            const string began = "release-first-began";
            const int markerBoundMs = 30000;
            const string header = "MEGA-FIXTURE-SETTINGS-V1\nrelease-timeout-ms=";
            StockRunnerCase fixture = StockRunnerCase.OwnStage();
            Dictionary<string, string> environment = fixture.CompleteEnvironment();
            string settings = Path.GetDirectoryName(fixture.Deployment) + ".fixture.settings";
            string marker = fixture.NewFile("release-settings-edited.txt");
            string nonce = Guid.NewGuid().ToString("N");
            var steps = new List<string>
            {
                StockRunnerCase.Step("make-as", "first"),
                StockRunnerCase.Step("call-as", "first", "BeginExecution", firstAttempt, "",
                    "release-invocation", runName, firstTest, "", "", ""),
                StockRunnerCase.Step("observe-clock", began),
                StockRunnerCase.Step("await-marker", marker, nonce, markerBoundMs.ToString(CultureInfo.InvariantCulture)),
                StockRunnerCase.Step("call-as", "first", "EndExecution"),
                StockRunnerCase.Step("call-as", "first", "Dispose"),
                StockRunnerCase.Step("make-as", "next"),
            };
            steps.AddRange(SlimTableCarriage.Steps("next",
                SlimTableCarriage.BeginRow("next-attempt", "next-invocation", runName, "release-next"),
                SlimTableCarriage.EndRow()));
            StockRunnerAfterLabelObserver observer = null;
            SlimRun run;
            File.WriteAllText(settings, header + "5000\nend\n");
            try
            {
                run = fixture.Run(environment, report => observer = new StockRunnerAfterLabelObserver(
                    fixture, environment, report, began, markerBoundMs, marker, nonce, runName, firstTest, firstAttempt,
                    (runner, read, execution, activation) => File.WriteAllText(settings, header + "12000\nend\n")),
                    steps.ToArray());
            }
            finally
            {
                try
                {
                    if (observer != null)
                    {
                        observer.Stop();
                        observer.Join(markerBoundMs);
                    }
                }
                finally { File.Delete(settings); }
            }

            AssertSlimRan(run, 6);
            Assert.StartsWith("Released:", run.Answers[2]);
            Assert.Contains("release timeout 5000 ms (settings)", run.Answers[2], StringComparison.Ordinal);
            string[][] next = SlimTableCarriage.Rows(run.Answers[5]);
            Assert.NotNull(next);
            Assert.Equal("pass", SlimTableCarriage.Verdict(next[0][0]));
            Assert.StartsWith("report:Released:", next[1][0]);
            Assert.Contains("release timeout 12000 ms (settings)", next[1][0], StringComparison.Ordinal);
        }
        [Fact]
        public void FixtureEntryFinalizationIdentity_RefusesVisiblyAsUnsupported_OnEveryCall()
        {
            using (var entry = new FixtureEntryCase())
            {
                FixtureRun run = entry.Run(entry.CompleteEnvironment(),
                    FixtureEntryCase.Step("new"),
                    FixtureEntryCase.Step("finalization"),
                    FixtureEntryCase.Step("finalization"));
                AssertRan(run, 3);
                foreach (StepOutcome outcome in new[] { run.Steps[1], run.Steps[2] })
                {
                    Assert.Equal(Refusal, outcome.ExceptionType);
                    Assert.Null(outcome.Parameter);
                    Assert.Equal("FinalizationIdentity is not supported by this fixture; finalization runs separately from release.", outcome.Message);
                }
            }
        }

        [Fact]
        public void FixtureEntryBegin_RefusesEachUncarriedParameterByNameBeforeLaunch_WithoutPrintingItsValue()
        {
            string[] names = { "meaningFingerprint", "requiredEvidenceSchema", "evidenceCapabilityFingerprint", "decisionProvenance" };
            int[] positions = { 1, 5, 6, 7 };
            for (int i = 0; i < names.Length; i++)
            {
                using (var entry = new FixtureEntryCase())
                {
                    string[] refused = { "request-1", "", "invocation-1", "runner-1", "script-1", null, "", null };
                    refused[positions[i]] = "unsupported-value-" + i;
                    FixtureRun run = entry.Run(entry.CompleteEnvironment(),
                        FixtureEntryCase.Step("new"),
                        FixtureEntryCase.Step("begin", refused),
                        FixtureEntryCase.Step("acknowledged"),
                        FixtureEntryCase.Step("begin", "request-1", "", "invocation-1", "runner-1", "script-1", null, "", null));
                    AssertRan(run, 4);
                    AssertTheOneStartLaunchedAHostThatEnded(run);
                    Assert.Equal(Refusal, run.Steps[1].ExceptionType);
                    Assert.Equal("Mega begin refused: no contract carries " + names[i], run.Steps[1].Message);
                    Assert.Equal("false", run.Steps[2].Value);
                    Assert.Equal(NotStarted + "Expired", run.Steps[3].Message);
                }
            }
            using (var entry = new FixtureEntryCase())
            {
                FixtureRun run = entry.Run(entry.CompleteEnvironment(),
                    FixtureEntryCase.Step("new"),
                    FixtureEntryCase.Step("begin", "request-1", "", "", "runner-1", "script-1", "", "", ""));
                AssertRan(run, 2);
                Assert.True(run.Launch.SingleProcess, run.Describe());
                Assert.Equal("Mega begin refused: scriptInvocationIdentity is empty", run.Steps[1].Message);
            }
        }

        [Fact]
        public void FixtureEntryBeginWithDuration_RefusesUncarriedParametersAndKeepsOneStart_LikeBegin()
        {
            using (var entry = new FixtureEntryCase())
            {
                FixtureRun run = entry.Run(entry.CompleteEnvironment(),
                    FixtureEntryCase.Step("new"),
                    FixtureEntryCase.Step("begin-duration", "request-1", "", "invocation-1", "runner-1", "script-1", "", "", "unsupported-value", "120"),
                    FixtureEntryCase.Step("begin-duration", "request-1", "", "invocation-1", "runner-1", "script-1", "", "", "", "0120"),
                    FixtureEntryCase.Step("begin-duration", "request-1", "", "invocation-1", "runner-1", "script-1", "", "", "", "0120"),
                    FixtureEntryCase.Step("begin", "request-1", "", "invocation-1", "runner-1", "script-1", "", "", ""),
                    FixtureEntryCase.Step("acknowledged"));
                AssertRan(run, 6);
                AssertTheOneStartLaunchedAHostThatEnded(run);
                Assert.Equal("Mega begin refused: no contract carries decisionProvenance", run.Steps[1].Message);
                Assert.Equal(NotStarted + "Expired", run.Steps[2].Message);
                Assert.Equal("Mega already started a runtime for this fixture; one start per fixture.", run.Steps[3].Message);
                Assert.Equal("Mega already started a runtime for this fixture; one start per fixture.", run.Steps[4].Message);
                Assert.Equal("false", run.Steps[5].Value);
            }
        }

        //◆ Scope:
        //◆   Covers:     A real image starts inside the owned Job but refuses its own startup on the neutral
        //◆               environment, so connect expires and activation remains unacknowledged. The fixture cannot
        //◆               repeat Start and its abandonment returns.
        //◆   Excludes:   The separate absent host package condition.
        [Fact]
        public void FixtureEntryBegin_ThrowsTheExpiredStartAndRefusesASecondBegin_WhenTheDerivedHostCannotServe()
        {
            using (var entry = new FixtureEntryCase())
            {
                FixtureRun run = entry.Run(entry.CompleteEnvironment(),
                    FixtureEntryCase.Step("new"),
                    FixtureEntryCase.Step("begin", "request-1", "", "invocation-1", "runner-1", "script-1", "", "", ""),
                    FixtureEntryCase.Step("begin", "request-1", "", "invocation-1", "runner-1", "script-1", "", "", ""),
                    FixtureEntryCase.Step("acknowledged"),
                    FixtureEntryCase.Step("dispose"));
                AssertRan(run, 5);
                Assert.True(run.Launch.TotalProcesses >= 2, run.Describe());
                Assert.Equal(0, run.Launch.LiveMembers);
                Assert.Equal(NotStarted + "Expired", run.Steps[1].Message);
                Assert.Equal("Mega already started a runtime for this fixture; one start per fixture.", run.Steps[2].Message);
                Assert.Equal("false", run.Steps[3].Value);
                Assert.True(run.Steps[4].Returned, run.Describe());
            }
        }

        [Fact]
        public void FixtureEntryRow_RefusesMalformedRowNumbersAndMissingCommandsBeforeSending_AndForwardsEveryWellFormedRow()
        {
            const string Forwarded = "Refused: no activated execution";
            var forwarded = new[]
            {
                new[] { "0", "EstablishSession", "" },
                new[] { "2147483647", "EndSession", null },
                new[] { "7", "EnterText", "#name\t" },
                new[] { "8", "VerifyProperty", " #t \t text \t \u00DCn\u00EF \uD834\uDD1E " },
            };
            var refused = new[]
            {
                new[] { "2147483648", "EstablishSession", "" },
                new[] { "-1", "EstablishSession", "" },
                new[] { "+1", "EstablishSession", "" },
                new[] { " 4", "EstablishSession", "" },
                new[] { "", "EstablishSession", "" },
                new[] { null, "EstablishSession", "" },
                new[] { "\u0664", "EstablishSession", "" },
                new[] { "5", "", "x" },
                new[] { "6", null, "x" },
            };
            var steps = new List<string> { FixtureEntryCase.Step("new") };
            foreach (string[] row in forwarded) steps.Add(FixtureEntryCase.Step("row", "Page 9", row[0], "Group 9", row[1], row[2]));
            foreach (string[] row in refused)
            {
                steps.Add(FixtureEntryCase.Step("new"));
                steps.Add(FixtureEntryCase.Step("row", "Page 9", row[0], "Group 9", row[1], row[2]));
            }
            using (var entry = new FixtureEntryCase())
            {
                FixtureRun run = entry.Run(entry.CompleteEnvironment(), steps.ToArray());
                AssertRan(run, steps.Count);
                for (int i = 0; i < forwarded.Length; i++)
                {
                    StepOutcome outcome = run.Steps[1 + i];
                    Assert.Equal(Refusal, outcome.ExceptionType);
                    Assert.Equal(Forwarded, outcome.Message);
                }
                for (int i = 0; i < refused.Length; i++)
                {
                    StepOutcome outcome = run.Steps[1 + forwarded.Length + 2 * i + 1];
                    Assert.Equal(Refusal, outcome.ExceptionType);
                    Assert.Equal(i < 7 ? "Mega row refused: sourceRow is not a decimal row number" : "Mega row refused: originalCommand is empty", outcome.Message);
                }
            }
        }

        [Fact]
        public void FixtureEntryRow_StopsEveryLaterRowWithNothingSent_AfterTheEntryRefusesARow()
        {
            using (var entry = new FixtureEntryCase())
            {
                FixtureRun run = entry.Run(entry.CompleteEnvironment(),
                    FixtureEntryCase.Step("new"),
                    FixtureEntryCase.Step("row", "Page 1", "1", "Group 1", "EstablishSession", ""),
                    FixtureEntryCase.Step("new"),
                    FixtureEntryCase.Step("row", "Page 1", "x", "Group 1", "EstablishSession", ""),
                    FixtureEntryCase.Step("row", "Page 1", "2", "Group 1", "EstablishSession", ""),
                    FixtureEntryCase.Step("row", "Page 1", "3", "Group 1", "", "x"),
                    FixtureEntryCase.Step("new"),
                    FixtureEntryCase.Step("row", "Page 1", "4", "Group 1", null, ""),
                    FixtureEntryCase.Step("row", "Page 1", "5", "Group 1", "EstablishSession", ""));
                AssertRan(run, 9);
                Assert.Equal("Refused: no activated execution", run.Steps[1].Message);
                Assert.Equal("Mega row refused: sourceRow is not a decimal row number", run.Steps[3].Message);
                Assert.Equal(RowsStopped, run.Steps[4].Message);
                Assert.Equal(RowsStopped, run.Steps[5].Message);
                Assert.Equal("Mega row refused: originalCommand is empty", run.Steps[7].Message);
                Assert.Equal(RowsStopped, run.Steps[8].Message);
            }
        }

        //◆ Scope:        Exact caller labels, runner birth and the effective duration default or override in the live
        //◆               host record.
        [Fact]
        public void FixtureEntryBegin_CarriesInvocationLabelsDurationAndTheExactRunner_ThroughTheLiveHost()
        {
            const string invocation = "fixture-invocation";
            const string runLabel = "fixture-run";
            const string testLabel = "fixture-test";
            const string attempt = "fixture-attempt";
            string[] labels = { attempt, "", invocation, runLabel, testLabel, "", "", "" };

            foreach (bool overridden in new[] { false, true })
            {
                var runner = new StockRunnerCase();
                string[] begin = overridden
                    ? new[] { "BeginExecutionWithDuration" }.Concat(labels).Append("30").ToArray()
                    : new[] { "BeginExecution" }.Concat(labels).ToArray();
                SlimRun run = runner.Run(
                    StockRunnerCase.Step("make"),
                    StockRunnerCase.Step("call", begin),
                    StockRunnerCase.Step("await-host-exit", runner.RuntimeImage, "200"),
                    StockRunnerCase.Step("call", "ExecutionIdentity"),
                    StockRunnerCase.Step("call", "EndExecution"),
                    StockRunnerCase.Step("call", "Dispose"),
                    StockRunnerCase.Step("await-host-exit", runner.RuntimeImage, "20000"));
                AssertSlimRan(run, 5);
                string execution = run.Answers[2];
                Assert.Equal("Mega " + execution, run.Answers[1]);
                Assert.Contains(run.Answers[3], new[] { "Released: Succeeded", "Released: outcome unknown" });
                string[][] host = run.Report.Where(line => line.StartsWith("host-exit ", StringComparison.Ordinal))
                    .Select(line => line.Split(' ')).ToArray();
                Assert.Equal(2, host.Length);
                Assert.Equal("running", ChildText.Decode(host[0][4]));
                Assert.Equal(ChildText.Decode(host[0][1]), ChildText.Decode(host[1][1]));
                Assert.Equal(ChildText.Decode(host[0][2]), ChildText.Decode(host[1][2]));
                string[] exit = host[1];
                Assert.Equal("exited", ChildText.Decode(exit[4]));
                Assert.Equal("0", ChildText.Decode(exit[5]));

                Dictionary<string, string> read = runner.CompleteEnvironment();
                CommandRun located = runner.Command(read, "--mega-review", "locate", "--execution", execution, "--format", "json");
                Assert.True(located.Launch.NormalCompletion && located.Launch.SingleProcess, located.Describe());
                Assert.True(located.Launch.ExitCode == 0, located.Describe());
                using (JsonDocument document = JsonDocument.Parse(located.Output))
                {
                    JsonElement item = Assert.Single(document.RootElement.GetProperty("answer").GetProperty("items").EnumerateArray());
                    JsonElement binding = item.GetProperty("binding");
                    Assert.Equal(execution, binding.GetProperty("executionId").GetString());
                    string activation = binding.GetProperty("activationId").GetString();
                    CommandRun overview = runner.Command(read, "--mega-review", "overview", "--execution", execution,
                        "--activation", activation, "--format", "json");
                    Assert.True(overview.Launch.NormalCompletion && overview.Launch.SingleProcess, overview.Describe());
                    Assert.True(overview.Launch.ExitCode == 0, overview.Describe());
                    using (JsonDocument review = JsonDocument.Parse(overview.Output))
                    {
                        JsonElement recorded = review.RootElement.GetProperty("answer").GetProperty("overview");
                        JsonElement facts = recorded.GetProperty("activation");
                        Assert.Equal(invocation, facts.GetProperty("invocationId").GetString());
                        JsonElement references = facts.GetProperty("externalReferences");
                        Assert.Equal(runLabel, references.GetProperty("run").GetString());
                        Assert.Equal(testLabel, references.GetProperty("test").GetString());
                        Assert.Equal(attempt, references.GetProperty("attempt").GetString());
                        JsonElement settings = facts.GetProperty("settings");
                        Assert.Equal(overridden, settings.GetProperty("durationOverridden").GetBoolean());
                        Assert.Equal(TimeSpan.FromSeconds(overridden ? 30 : 1200).Ticks.ToString(CultureInfo.InvariantCulture),
                            settings.GetProperty("executionDurationTicks").GetString());
                        JsonElement owner = facts.GetProperty("runner");
                        Assert.Equal(run.RunnerPid, owner.GetProperty("pid").GetInt32());
                        Assert.Equal(run.RunnerCreatedTicks, owner.GetProperty("startTime").GetDateTimeOffset().UtcTicks);
                        Assert.Equal("Succeeded", recorded.GetProperty("terminal").GetProperty("outcome").GetString());
                    }
                }
            }

            var malformed = new StockRunnerCase();
            SlimRun refused = malformed.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", new[] { "BeginExecutionWithDuration" }.Concat(labels).Append("30.5").ToArray()),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                StockRunnerCase.Step("call", "Dispose"));
            AssertSlimRan(refused, 4);
            Assert.Contains("malformed DurationOverride", refused.Answers[1]);
            Assert.Contains("no Activated answer", refused.Answers[2]);
        }

        //◆ Scope:        A wholly absent sibling host package. Derived-image start visibly fails, consumes the
        //◆               fixture's attempt, and leaves no host process in the owned Job.
        [Fact]
        public void FixtureEntryBegin_FailsVisiblyAndLaunchesNoHost_WhenNoHostPackageIsDeployedBesideTheFixture()
        {
            StockRunnerCase runner = StockRunnerCase.WithoutHostPackage();
            string derived = SiblingPackageImage(runner.Deployment);
            Assert.Equal(derived, runner.RuntimeImage);
            Assert.False(System.IO.File.Exists(derived), derived);

            string[] labels = { "absent-attempt", "", "absent-invocation", "absent-run", "absent-test", "", "", "" };
            SlimRun run = runner.Run(runner.CompleteEnvironment(),
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", new[] { "BeginExecution" }.Concat(labels).ToArray()),
                StockRunnerCase.Step("call", new[] { "BeginExecution" }.Concat(labels).ToArray()),
                StockRunnerCase.Step("observe"),
                StockRunnerCase.Step("call", "Dispose"));
            AssertSlimRan(run, 4);
            Assert.Equal(NotStarted + "Failed", Thrown(run.Answers[1]));
            Assert.Equal("Mega already started a runtime for this fixture; one start per fixture.",
                Thrown(run.Answers[2]));
            Assert.True(run.Answers[3] != null && !run.Answers[3].StartsWith(SlimException, StringComparison.Ordinal),
                run.Describe());
            SlimObservation observed = Assert.Single(run.Observations);
            Assert.DoesNotContain(observed.Members,
                m => string.Equals(m.Image, derived, StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public void FixtureEntryBegin_RefusesMalformedOrUnreadableTimingSettingsBeforeConsumingTheStart()
        {
            StockRunnerCase runner = StockRunnerCase.WithoutHostPackage();
            string settings = System.IO.Path.GetDirectoryName(runner.Deployment) + ".fixture.settings";
            string begin = StockRunnerCase.Step("call", "BeginExecution", "settings-attempt", "",
                "settings-invocation", "settings-run", "settings-test", "", "", "");
            try
            {
                string[] invalid =
                {
                    "login-step-timeout-ms=30000\nlogin-step-timeout-ms=45000\n",
                    "release-timeout-ms=4999\n",
                    "release-timeout-ms=600001\n",
                    "release-timeout-ms=5000\nrelease-timeout-ms=60000\n",
                    "browser-exit-grace-ms=5000\n",
                    null,
                };
                foreach (string keys in invalid)
                {
                    bool unreadable = keys == null;
                    System.IO.File.WriteAllText(settings, "MEGA-FIXTURE-SETTINGS-V1\n"
                        + (keys ?? "login-step-timeout-ms=30000\n") + "end\n");
                    using (var held = unreadable
                        ? System.IO.File.Open(settings, System.IO.FileMode.Open, System.IO.FileAccess.Read,
                            System.IO.FileShare.None) : null)
                    {
                        SlimRun run = runner.Run(runner.CompleteEnvironment(),
                            StockRunnerCase.Step("make"), begin, begin, StockRunnerCase.Step("observe"),
                            StockRunnerCase.Step("call", "Dispose"));
                        AssertSlimRan(run, 4);
                        const string refused = "Mega begin refused: the deployed .fixture.settings is unreadable or malformed.";
                        Assert.Equal(refused, Thrown(run.Answers[1]));
                        Assert.Equal(refused, Thrown(run.Answers[2]));
                        Assert.DoesNotContain(Assert.Single(run.Observations).Members,
                            m => string.Equals(m.Image, runner.RuntimeImage, StringComparison.OrdinalIgnoreCase));
                    }
                }
            }
            finally { System.IO.File.Delete(settings); }
        }

        //◆ Scope:        Real-host carriage of exact authored cells including empty fields and significant whitespace.
        //◆               A supported failure continues. The rejected row and successor remain absent from the record.
        [Fact]
        public void FixtureEntryRow_CarriesCommandAndTabSeparatedFieldsExactly_ThroughTheLiveHost()
        {
            const string page = "Fixture rows";
            const string group = "Exact fields";
            const string value = "  different 𝄞  ";
            var runner = new StockRunnerCase();
            string[][] rows =
            {
                new[] { "SetOperationTimeout", "", "10000" },
                new[] { "EstablishSession", runner.Page },
                new[] { "VerifyProperty", "#greeting", "text", value },
                new[] { "VerifyProperty", "#field", "value", "" },
                new[] { "EndSession", "" },
            };
            var steps = new List<string>
            {
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "row-attempt", "", "row-invocation",
                    "row-run", "row-test", "", "", ""),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
            };
            for (int i = 0; i < rows.Length; i++)
                steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", page,
                    (i + 1).ToString(CultureInfo.InvariantCulture), group, rows[i][0], string.Join("	", rows[i].Skip(1))));
            steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", page, "bad", group, "EndSession", ""));
            steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", page, "7", group, "EndSession", ""));
            steps.Add(StockRunnerCase.Step("call", "EndExecution"));
            steps.Add(StockRunnerCase.Step("call", "Dispose"));

            SlimRun run = runner.Run(steps.ToArray());
            AssertSlimRan(run, steps.Count);
            Assert.StartsWith("Passed: ", run.Answers[3]);
            Assert.StartsWith("Passed: ", run.Answers[4]);
            Assert.Equal("FailedContinue", Status(run.Answers[5]));
            Assert.StartsWith("Passed: ", run.Answers[6]);
            Assert.StartsWith("Passed: ", run.Answers[7]);
            Assert.Contains("Mega row refused: sourceRow is not a decimal row number", run.Answers[8]);
            Assert.Contains(RowsStopped, run.Answers[9]);
            Assert.Contains(run.Answers[10], new[] { "Released: Failed", "Released: outcome unknown" });

            string execution = run.Answers[2];
            Dictionary<string, string> read = runner.CompleteEnvironment();
            CommandRun located = runner.Command(read, "--mega-review", "locate", "--execution", execution, "--format", "json");
            Assert.True(located.Launch.NormalCompletion && located.Launch.SingleProcess && located.Launch.ExitCode == 0, located.Describe());
            string activation;
            using (JsonDocument document = JsonDocument.Parse(located.Output))
            {
                JsonElement item = Assert.Single(document.RootElement.GetProperty("answer").GetProperty("items").EnumerateArray());
                JsonElement binding = item.GetProperty("binding");
                Assert.Equal(execution, binding.GetProperty("executionId").GetString());
                activation = binding.GetProperty("activationId").GetString();
            }

            CommandRun reviewed = runner.Command(read, "--mega-review", "rows", "--execution", execution,
                "--activation", activation, "--format", "json");
            Assert.True(reviewed.Launch.NormalCompletion && reviewed.Launch.SingleProcess && reviewed.Launch.ExitCode == 0, reviewed.Describe());
            using (JsonDocument document = JsonDocument.Parse(reviewed.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
                JsonElement[] meanings = answer.GetProperty("timeline").EnumerateArray()
                    .Select(entry => entry.GetProperty("command"))
                    .Where(command => command.ValueKind == JsonValueKind.Object && command.GetProperty("stage").GetString() == "Admitted")
                    .Select(command => command.GetProperty("admission").GetProperty("meaning"))
                    .OrderBy(meaning => meaning.GetProperty("row").GetInt32()).ToArray();
                Assert.Equal(rows.Length, meanings.Length);
                for (int i = 0; i < rows.Length; i++)
                {
                    JsonElement meaning = meanings[i];
                    Assert.Equal(i + 1, meaning.GetProperty("row").GetInt32());
                    Assert.Equal(rows[i][0], meaning.GetProperty("originalCommand").GetString());
                    Assert.Equal(rows[i][0], meaning.GetProperty("intent").GetString());
                    Assert.Equal(rows[i][1], meaning.GetProperty("originalTarget").GetString());
                    Assert.Equal(rows[i], meaning.GetProperty("originalFields").EnumerateArray()
                        .Select(field => field.GetString()).ToArray());
                    Assert.Equal(page, meaning.GetProperty("page").GetString());
                    Assert.Equal(group, meaning.GetProperty("group").GetString());
                    Assert.Equal("100000000", meaning.GetProperty("effectiveTimeoutTicks").GetString());
                    Assert.Equal("1", meaning.GetProperty("timeoutSource").GetString());
                }
                Assert.Equal("", meanings[1].GetProperty("sessionId").GetString());
                string session = meanings[2].GetProperty("sessionId").GetString();
                Assert.False(string.IsNullOrEmpty(session));
                Assert.Equal(session, meanings[3].GetProperty("sessionId").GetString());
                Assert.Equal(session, meanings[4].GetProperty("sessionId").GetString());
                Assert.Equal("TextContent", meanings[2].GetProperty("readSelection").GetProperty("kind").GetString());
                Assert.Equal("ControlValue", meanings[3].GetProperty("readSelection").GetProperty("kind").GetString());
            }

            CommandRun overview = runner.Command(read, "--mega-review", "overview", "--execution", execution,
                "--activation", activation, "--format", "json");
            Assert.True(overview.Launch.NormalCompletion && overview.Launch.SingleProcess && overview.Launch.ExitCode == 0, overview.Describe());
            using (JsonDocument document = JsonDocument.Parse(overview.Output))
                Assert.Equal("Failed", document.RootElement.GetProperty("answer").GetProperty("overview")
                    .GetProperty("terminal").GetProperty("outcome").GetString());
        }

        //◆ Scope:
        //◆   Covers:     One near-bound row crosses the real processes, one over-bound payload is refused before
        //◆               writing, and a fresh fixture progresses on the same runner after the stopped one ends.
        //◆   Excludes:   Host-side oversize or reply-bound behavior. The authored timeout rows require no browser.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use 32,000 UTF-16 units for the near-bound control.
        //◇   Because:    Field framing alone gives at least 64,015 bytes against the 65,536-byte limit. The case does
        //◇               not claim an exact-bound crossing.
        [Fact]
        public void FixtureEntryRow_CarriesANearBoundRequestFrameThroughTheLiveHost_AndRefusesOneBeyondTheBoundBeforeDispatch()
        {
            const string group = "Frame bound";
            const string small = "Bound rows";
            string near = Units(32000);
            string over = Units(33000);
            Assert.Equal(32000, near.Length);
            Assert.Equal(33000, over.Length);
            var runner = new StockRunnerCase();
            SlimRun run = runner.Run(
                StockRunnerCase.Step("make-as", "one"),
                StockRunnerCase.Step("call-as", "one", "BeginExecution", "bound-attempt-1", "",
                    "bound-invocation-1", "bound-run", "bound-test-1", "", "", ""),
                StockRunnerCase.Step("call-as", "one", "ExecuteAuthoredRow", small, "1", group,
                    "SetOperationTimeout", "\t10000"),
                StockRunnerCase.Step("call-as", "one", "ExecuteAuthoredRow", near, "2", group,
                    "SetOperationTimeout", "\t10000"),
                StockRunnerCase.Step("call-as", "one", "ExecuteAuthoredRow", over, "3", group,
                    "SetOperationTimeout", "\t10000"),
                StockRunnerCase.Step("call-as", "one", "ExecuteAuthoredRow", small, "4", group,
                    "SetOperationTimeout", "\t10000"),
                StockRunnerCase.Step("call-as", "one", "EndExecution"),
                StockRunnerCase.Step("call-as", "one", "Dispose"),
                StockRunnerCase.Step("make-as", "two"),
                StockRunnerCase.Step("call-as", "two", "BeginExecution", "bound-attempt-2", "",
                    "bound-invocation-2", "bound-run", "bound-test-2", "", "", ""),
                StockRunnerCase.Step("call-as", "two", "ExecuteAuthoredRow", small, "1", group,
                    "SetOperationTimeout", "\t10000"),
                StockRunnerCase.Step("call-as", "two", "EndExecution"),
                StockRunnerCase.Step("call-as", "two", "Dispose"));

            AssertSlimRan(run, 13);
            Assert.StartsWith("Passed: ", run.Answers[2]);
            Assert.StartsWith("Passed: ", run.Answers[3]);
            Assert.Equal("Refused: the line cannot be encoded within the frame bound; call #3; source row 3",
                Thrown(run.Answers[4]));
            Assert.Equal("Refused: an earlier row stopped the script; nothing was sent; call #4 stopped by call #3 (Refused); source row 4",
                Thrown(run.Answers[5]));
            Assert.Contains(run.Answers[6], new[] { "Released: Failed", "Released: outcome unknown" });
            Assert.Equal(Void, run.Answers[7]);
            Assert.StartsWith("Passed: ", run.Answers[10]);
            Assert.Contains(run.Answers[11], new[] { "Released: Succeeded", "Released: outcome unknown" });
            Assert.Equal(Void, run.Answers[12]);
        }

        [Fact]
        public void FixtureEntryEnd_DisclosesTheStoppedScript_WhileKeepingTheRuntimeOutcomeAndNextExecution()
        {
            var runner = new StockRunnerCase();
            var steps = new List<string>();
            foreach (string fixture in new[] { "vocabulary", "entry", "pfbn", "healthy" })
            {
                steps.Add(StockRunnerCase.Step("make-as", fixture));
                steps.Add(StockRunnerCase.Step("call-as", fixture, "BeginExecution", fixture + "-attempt", "",
                    fixture + "-invocation", "end-note-run", fixture + "-test", "", "", ""));
                steps.Add(StockRunnerCase.Step("call-as", fixture, "ExecuteAuthoredRow", "End page", "1", "Rows",
                    "SetOperationTimeout", "\t10000"));
                if (fixture == "pfbn")
                {
                    steps.Add(StockRunnerCase.Step("call-as", fixture, "HSetPollingTimeout", "1.5"));
                    steps.Add(StockRunnerCase.Step("call-as", fixture, "HSetPollingTimeout", "invalid"));
                }
                else if (fixture != "healthy")
                {
                    steps.Add(StockRunnerCase.Step("call-as", fixture, "ExecuteAuthoredRow", "End page",
                        fixture == "entry" ? "bad-row" : "2", "Rows", "VerifyProperty", "#field\tvalue"));
                    steps.Add(fixture == "entry"
                        ? StockRunnerCase.Step("call-as", fixture, "ExecuteAuthoredRow", "End page", "3", "Rows",
                            "SetOperationTimeout", "\t5000")
                        : StockRunnerCase.Step("call-as", fixture, "HSetPollingTimeout", "invalid"));
                }
                steps.Add(StockRunnerCase.Step("call-as", fixture, "EndExecution"));
                steps.Add(StockRunnerCase.Step("call-as", fixture, "Dispose"));
            }

            SlimRun run = runner.Run(steps.ToArray());
            AssertSlimRan(run, 26);
            Assert.StartsWith("Passed: ", run.Answers[2]);
            Assert.Equal("Refused: missing field for VerifyProperty; call #2; source row 2", Thrown(run.Answers[3]));
            Assert.Equal("Mega PFBN row refused: seconds is not a decimal number of whole seconds; call #3 stopped by call #2 (Refused)",
                Thrown(run.Answers[4]));
            Assert.Equal("Released: Succeeded: fixture rows stopped before End", run.Answers[5]);
            Assert.Equal(Void, run.Answers[6]);

            Assert.StartsWith("Passed: ", run.Answers[9]);
            Assert.Equal("Mega row refused: sourceRow is not a decimal row number; call #2", Thrown(run.Answers[10]));
            Assert.Equal(RowsStopped + "; call #3 stopped by call #2 (Refused); source row 3", Thrown(run.Answers[11]));
            Assert.Equal("Released: Succeeded: entry refused an authored row before dispatch", run.Answers[12]);
            Assert.Equal(Void, run.Answers[13]);

            Assert.StartsWith("Passed: ", run.Answers[16]);
            Assert.Equal("Mega PFBN row refused: seconds is not a decimal number of whole seconds; call #2",
                Thrown(run.Answers[17]));
            Assert.Equal(RowsStopped + "; call #3 stopped by call #2 (Refused)", Thrown(run.Answers[18]));
            Assert.Equal("Released: Succeeded: entry refused an authored row before dispatch", run.Answers[19]);
            Assert.Equal(Void, run.Answers[20]);

            Assert.StartsWith("Mega ", run.Answers[22]);
            Assert.NotEqual(run.Answers[1], run.Answers[22]);
            Assert.NotEqual(run.Answers[8], run.Answers[22]);
            Assert.NotEqual(run.Answers[15], run.Answers[22]);
            Assert.StartsWith("Passed: ", run.Answers[23]);
            Assert.Equal("Released: Succeeded", run.Answers[24]);
            Assert.Equal(Void, run.Answers[25]);

            string execution = run.Answers[1].Substring("Mega ".Length);
            Dictionary<string, string> read = runner.CompleteEnvironment();
            CommandRun located = runner.Command(read, "--mega-review", "locate", "--execution", execution, "--format", "json");
            Assert.True(located.Launch.NormalCompletion && located.Launch.SingleProcess && located.Launch.ExitCode == 0, located.Describe());
            using (JsonDocument index = JsonDocument.Parse(located.Output))
            {
                JsonElement item = Assert.Single(index.RootElement.GetProperty("answer").GetProperty("items").EnumerateArray());
                string activation = item.GetProperty("binding").GetProperty("activationId").GetString();
                CommandRun overview = runner.Command(read, "--mega-review", "overview", "--execution", execution,
                    "--activation", activation, "--format", "json");
                Assert.True(overview.Launch.NormalCompletion && overview.Launch.SingleProcess && overview.Launch.ExitCode == 0, overview.Describe());
                using (JsonDocument recorded = JsonDocument.Parse(overview.Output))
                {
                    JsonElement terminal = recorded.RootElement.GetProperty("answer").GetProperty("overview").GetProperty("terminal");
                    Assert.Equal("Succeeded", terminal.GetProperty("outcome").GetString());
                }
            }
        }

        private const string Void = "/__VOID__/";
        private const string SlimException = "__EXCEPTION__:";

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Build the mixed text in groups of four UTF-16 units.
        //◇   Because:    ASCII, BMP and an astral pair give independent code-unit, character and UTF-8 byte counts.
        private static string Units(int codeUnits)
        {
            const string group = "pé\U0001D11E";
            return string.Concat(Enumerable.Repeat(group, codeUnits / group.Length));
        }

        private static string Status(string answer)
        {
            string text = answer.StartsWith(SlimException, StringComparison.Ordinal) ? answer.Substring(answer.IndexOf("ArgumentException: ", StringComparison.Ordinal) + "ArgumentException: ".Length) : answer;
            return text.Substring(0, text.IndexOf(':'));
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     Pinned Slim exception shape.
        //◇   Fact:       The first matching line contains ArgumentException's own message before the stack.
        private static string Thrown(string answer)
        {
            const string Marker = "System.ArgumentException: ";
            int at = answer.StartsWith(SlimException, StringComparison.Ordinal) ? answer.IndexOf(Marker, StringComparison.Ordinal) : -1;
            if (at < 0) return null;
            string text = answer.Substring(at + Marker.Length);
            int end = text.IndexOf("\r\n", StringComparison.Ordinal);
            return end < 0 ? text : text.Substring(0, end);
        }

        private static void AssertSlimRan(SlimRun run, int answers)
        {
            Assert.True(run.Launch.NormalCompletion && run.Launch.ExitCode == FixtureEntryChild.Completed, run.Describe());
            Assert.True(run.Transport == null && run.Handshake == "Slim -- V0.5" && run.RunnerExit == "0" && run.Drained, run.Describe());
            Assert.True(run.Answers.Length == answers, run.Describe());
        }


        //◇ CiteReliedOnFact:
        //◇   Source:     The live launch command line.
        //◇   Fact:       Expect four positional values after the image, which may be quoted.
        private static string[] HostArguments(string commandLine)
        {
            string tail = commandLine.StartsWith("\"") ? commandLine.Substring(commandLine.IndexOf('"', 1) + 1) : commandLine.Substring(commandLine.IndexOf(' ') + 1);
            return tail.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        }

        private static string SiblingPackageImage(string fixturePackage)
        {
            return System.IO.Path.GetFullPath(System.IO.Path.Combine(fixturePackage, "..", RuntimePackage,
                ShippingRuntimeCommand.Executable));
        }


        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Check the observed device paths for each mapped deployed assembly name.
        //◇   Because:    One deployment path per name distinguishes the pinned runner closure from a conflicting copy
        //◇               without conflating the host's dependency versions.
        private static void AssertClosureLoadedOnce(SlimObservation observed, string deployment)
        {
            Assert.DoesNotContain(null, observed.Mapped);
            string folder = deployment.Substring(2) + "\\";
            var closure = new HashSet<string>(System.IO.Directory.GetFiles(deployment).Select(System.IO.Path.GetFileName), StringComparer.OrdinalIgnoreCase);
            var loaded = observed.Mapped.Where(m => closure.Contains(System.IO.Path.GetFileName(m))).ToList();
            Assert.Contains(loaded, m => string.Equals(System.IO.Path.GetFileName(m), StockRunnerCase.FixtureAssembly, StringComparison.OrdinalIgnoreCase));
            foreach (string mapped in loaded)
                Assert.True(mapped.EndsWith(folder + System.IO.Path.GetFileName(mapped), StringComparison.OrdinalIgnoreCase), mapped);
            Assert.Equal(loaded.Count, loaded.Select(m => System.IO.Path.GetFileName(m).ToUpperInvariant()).Distinct().Count());
        }

        private static void AssertTheOneStartLaunchedAHostThatEnded(FixtureRun run)
        {
            Assert.True(run.Launch.TotalProcesses >= 2, run.Describe());
            Assert.Equal(0, run.Launch.LiveMembers);
        }

        private static void AssertRan(FixtureRun run, int steps)
        {
            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(steps, run.Steps.Length);
        }

    }
}
