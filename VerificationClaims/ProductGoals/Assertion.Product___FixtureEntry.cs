//◆ Checks real fixture refusal, forwarding and live-host facts through shipping review.
//◆ Best-known arts: public-entry acceptance; independent authored inputs.
//◇ Minimal sufficiency: Neutral refusal cases need no browser or evidence store.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    //◆ Composition: the public Mega type in a fresh process per run (FixtureEntryChild) over the shipped
    //◆  runner composition, fixture execution, private-host launch and owned processes. In those cases no runtime host
    //◆  serves: the image the fixture derives from its own package is the real host, which refuses its own startup
    //◆  and exits at once because none of its configuration is in that child's environment. The two
    //◆  ThroughTheLiveHost cases instead run the stock FitSharp 2022.11.13 runner over stdio Slim (StockRunnerCase)
    //◆  with the staged runtime package as the private host; only they prove a crossing.
    public sealed class FixtureEntryProductTest
    {
        private const string Refusal = "System.ArgumentException";
        private const string RowsStopped = "Mega row refused: an earlier row was refused, so the script stopped; nothing was sent.";
        private const string NotStarted = "Mega runtime did not start: ";

        //◆ The runtime Entry project's own package folder name, the name the shipping stage and this build's
        //◆  output both give it beside the fixture's package.
        private const string RuntimePackage = "Runs_RuntimeCommands.Entry";

        //◇ Refusal caching (one refused startup cached for the runner process) has no hermetic arrangement
        //◇  here: HostImage composes a path without probing it, so an absent file constructs fine and the
        //◇  absence surfaces at Begin, already proved by FixtureEntryBegin_FailsVisiblyAndLaunchesNoHost_...


        //◆ The root is created once and kept for the runner process. A retired setting name present in the
        //◆  environment changes nothing at all: it is ignored, never aliased, translated or honoured as a
        //◆  surviving override, so a stale deployment script cannot steer this fixture.
        //◇ Each planted value is one a reader would have REFUSED as Malformed or OutOfRange, so an ignored name
        //◇  is told apart from a tolerated one: were any of these still read, construction would throw.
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

        //◇ RETIRED with the capability, not re-pointed at another name (see D13's identity map):
        //◇   FixtureEntry_RefusesEachMalformedSettingByName_WithoutPrintingItsValue
        //◇   FixtureEntry_RefusesTheEarliestMissingSettingInDeclaredOrder_WhenALaterOneIsMissingToo
        //◇   FixtureEntry_ConstructsAtEachExactBound_AndRefusesOnePastTheBudgetBound
        //◇ This entry reads no setting, so there is no value to be Missing, Malformed or OutOfRange, no declared
        //◇ read order to refuse in, and no operator-supplied bound to sit at or pass. What those cases genuinely
        //◇ promised is kept elsewhere: the by-name refusal that never prints its value is now proved by the
        //◇ deployed-image Fact above; that a retired name cannot still steer this entry is proved by the
        //◇ ignored-names Fact above; and the one surviving numeric bound, the 65,536 wire frame, is the channel
        //◇ box's own published value, proved where both sides meet it rather than at a reader that is gone.

        //◆ The pinned stock runner maps the fixture assembly from the very package folder the fixture was
        //◆  deployed to, and from one path only: no shadow copy, cache or second closure stands between the loaded
        //◆  fixture and that folder, so that folder is a sound basis for locating anything beside it. The runtime
        //◆  Entry package staged as its sibling then carries a live private host: the image named relative to the
        //◆  fixture's own package folder is the exact image the host runs and exits 0 from.
        //◆ No name supplies that image: the fixture itself derives it from the package it was loaded from, and
        //◆  the path this case computes independently is the one the host actually runs. Stage-ShippingFolders owns
        //◆  the real stage layout and its manifest; this case stages the same sibling shape, so it proves the
        //◆  carriage of a deployment-relative image, not the manifest.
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

        //◆ A start that reaches a real host which cannot serve expires honestly: the parent's own connect
        //◆  attempt never observes a host that already refused its own startup and exited, one start is spent
        //◆  whatever the outcome, the fixture never claims an activation, and its abandonment exit still returns.
        //◆  The host child is created inside this run's own Job and is observed ended, so nothing of it outlives
        //◆  the case.
        //◇ This deployment's derived image is the real host package beside the child's own, and this child's
        //◇  environment is none of that host's own configuration, so the host refuses its own startup and exits
        //◇  at once, before the parent's own handshake notices. A deployment with no host package beside it at
        //◇  all is the separate staged case below.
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

        //◆ The live host records exact caller labels, runner birth and the effective default or override.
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

        //◆ A deployment with no host package beside its own fixture package: the derived image cannot exist, so
        //◆  the start fails visibly, one start is still spent, the fixture's abandonment exit returns, and no host
        //◆  process is created at all. Isolated in this case's own 1.3 MB fixture deployment; nothing of the
        //◆  105 MB host package is staged for it.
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

        //◆ Exact authored cells survive the real host, including empty cells and significant whitespace.
        //◆ A supported failure continues; the rejected row and its successor never enter the record.
        [Fact]
        public void FixtureEntryRow_CarriesCommandAndTabSeparatedFieldsExactly_ThroughTheLiveHost()
        {
            const string page = "Fixture rows";
            const string group = "Exact fields";
            const string value = "  different 𝄞  ";
            var runner = new StockRunnerCase();
            string[][] rows =
            {
                //◇ The normal product-owned AuthoredCommandRules.DefaultOperationTimeout (10 s), not a startup
                //◇ guarantee: this row's subject is exact cell carriage, never how fast a real browser starts.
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

        //◆ One near-bound authored row actually crosses both real processes; one past the bound is refused by
        //◆  the codec's own payload ceiling before any write - never a host-side oversize or reply-bound fact.
        //◆  The script then stops, End still runs, and a fresh fixture of the same runner makes healthy
        //◆  progress without the stop ever being reset.
        //◆ Size, from raw UTF-16 and the published framing alone: 32,000 code units give AT LEAST
        //◆  4 + 2 x 32,000 + 9 + 2 = 64,015 of the published 65,536 bytes - a conservative lower bound, never
        //◆  exactly the bound.
        //◇ Every row is a pure SetOperationTimeout inside the accepted range, so this needs no browser, no URL
        //◇  and no credential.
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
            Assert.Equal("Refused: the line cannot be encoded within the frame bound", Thrown(run.Answers[4]));
            Assert.Equal("Refused: an earlier row stopped the script; nothing was sent", Thrown(run.Answers[5]));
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
            foreach (string fixture in new[] { "vocabulary", "entry", "healthy" })
            {
                steps.Add(StockRunnerCase.Step("make-as", fixture));
                steps.Add(StockRunnerCase.Step("call-as", fixture, "BeginExecution", fixture + "-attempt", "",
                    fixture + "-invocation", "end-note-run", fixture + "-test", "", "", ""));
                steps.Add(StockRunnerCase.Step("call-as", fixture, "ExecuteAuthoredRow", "End page", "1", "Rows",
                    "SetOperationTimeout", "\t10000"));
                if (fixture != "healthy")
                {
                    steps.Add(StockRunnerCase.Step("call-as", fixture, "ExecuteAuthoredRow", "End page",
                        fixture == "entry" ? "bad-row" : "2", "Rows", "VerifyProperty", "#field\tvalue"));
                    steps.Add(StockRunnerCase.Step("call-as", fixture, "ExecuteAuthoredRow", "End page", "3", "Rows",
                        "SetOperationTimeout", "\t5000"));
                }
                steps.Add(StockRunnerCase.Step("call-as", fixture, "EndExecution"));
                steps.Add(StockRunnerCase.Step("call-as", fixture, "Dispose"));
            }

            SlimRun run = runner.Run(steps.ToArray());
            AssertSlimRan(run, 19);
            Assert.StartsWith("Passed: ", run.Answers[2]);
            Assert.Equal("Refused: missing field for VerifyProperty", Thrown(run.Answers[3]));
            Assert.Equal("Refused: an earlier row stopped the script; nothing was sent", Thrown(run.Answers[4]));
            Assert.Equal("Released: Succeeded: fixture rows stopped before End", run.Answers[5]);
            Assert.Equal(Void, run.Answers[6]);

            Assert.StartsWith("Passed: ", run.Answers[9]);
            Assert.Equal("Mega row refused: sourceRow is not a decimal row number", Thrown(run.Answers[10]));
            Assert.Equal(RowsStopped, Thrown(run.Answers[11]));
            Assert.Equal("Released: Succeeded: entry refused an authored row before dispatch", run.Answers[12]);
            Assert.Equal(Void, run.Answers[13]);

            Assert.StartsWith("Mega ", run.Answers[15]);
            Assert.NotEqual(run.Answers[1], run.Answers[15]);
            Assert.NotEqual(run.Answers[8], run.Answers[15]);
            Assert.StartsWith("Passed: ", run.Answers[16]);
            Assert.Equal("Released: Succeeded", run.Answers[17]);
            Assert.Equal(Void, run.Answers[18]);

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
        private const string IdleMs = "22000";

        //◆ Exactly this many UTF-16 code units, in groups of four: one ASCII, one non-ASCII BMP and one
        //◆  astral character, so the text's code-unit count is known exactly here while its character count is
        //◆  smaller and its UTF-8 byte count larger. Only multiples of four are asked for.
        private static string Units(int codeUnits)
        {
            const string group = "pé\U0001D11E";
            return string.Concat(Enumerable.Repeat(group, codeUnits / group.Length));
        }

        //◆ The row answer's leading LineStatus name: a returned Message, or the one an exception carries
        //◆  ("<status>: " follows the exception's type text).
        private static string Status(string answer)
        {
            string text = answer.StartsWith(SlimException, StringComparison.Ordinal) ? answer.Substring(answer.IndexOf("ArgumentException: ", StringComparison.Ordinal) + "ArgumentException: ".Length) : answer;
            return text.Substring(0, text.IndexOf(':'));
        }

        //◆ The whole message of the ArgumentException a Slim exception answer carries (FitSharp prints
        //◆  "<type>: <message>" then the stack on the next line); null for any other answer.
        private static string Thrown(string answer)
        {
            const string Marker = "System.ArgumentException: ";
            int at = answer.StartsWith(SlimException, StringComparison.Ordinal) ? answer.IndexOf(Marker, StringComparison.Ordinal) : -1;
            if (at < 0) return null;
            string text = answer.Substring(at + Marker.Length);
            int end = text.IndexOf("\r\n", StringComparison.Ordinal);
            return end < 0 ? text : text.Substring(0, end);
        }

        //◆ The stock run completed normally: the Slim child's owned Job ended with no live member, the
        //◆  child exited Completed, the handshake was Slim V0.5, no transport fault, the runner exited 0 after bye, the
        //◆  Job drained to the child alone, and there is exactly one answer per make or call step.
        private static void AssertSlimRan(SlimRun run, int answers)
        {
            Assert.True(run.Launch.NormalCompletion && run.Launch.ExitCode == FixtureEntryChild.Completed, run.Describe());
            Assert.True(run.Transport == null && run.Handshake == "Slim -- V0.5" && run.RunnerExit == "0" && run.Drained, run.Describe());
            Assert.True(run.Answers.Length == answers, run.Describe());
        }


        //◆ The four launch arguments after the image (endpoint, runner PID, runner creation ticks,
        //◆  digest); the image is quoted when it holds a space.
        private static string[] HostArguments(string commandLine)
        {
            string tail = commandLine.StartsWith("\"") ? commandLine.Substring(commandLine.IndexOf('"', 1) + 1) : commandLine.Substring(commandLine.IndexOf(' ') + 1);
            return tail.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        }

        //◆ The runtime Entry image named from the fixture's own deployed package folder: its parent holds one
        //◆  package folder per Entry project, exactly as the shipping stage lays them out beside each other.
        private static string SiblingPackageImage(string fixturePackage)
        {
            return System.IO.Path.GetFullPath(System.IO.Path.Combine(fixturePackage, "..", RuntimePackage,
                ShippingRuntimeCommand.Executable));
        }


        //◆ Every file the runner mapped whose name is a file of the deployed closure was mapped from the
        //◆  deployment folder and from one path only, the fixture assembly among them, so no second or conflicting copy
        //◆  (System.Runtime.CompilerServices.Unsafe 4.0.4.1 here, against the host's own 6.0.0.0) is in the runner
        //◆  process. Mapped paths are device paths, so the folder is matched without its drive.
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

        //◆ The run's one valid begin reached a real host child: at least that child joined this run's own Job,
        //◆  and no member of it was left live. The refused calls launch nothing, which their own messages establish.
        private static void AssertTheOneStartLaunchedAHostThatEnded(FixtureRun run)
        {
            Assert.True(run.Launch.TotalProcesses >= 2, run.Describe());
            Assert.Equal(0, run.Launch.LiveMembers);
        }

        //◆ The child ran every step to completion: its owned Job completed normally, it exited Completed,
        //◆  and it reported exactly one outcome per step.
        private static void AssertRan(FixtureRun run, int steps)
        {
            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(steps, run.Steps.Length);
        }

    }
}
