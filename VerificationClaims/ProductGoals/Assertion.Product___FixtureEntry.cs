// ◆ The pinned FitSharp fixture entry: startup configuration, the cached refusal, member answers before activation and
//   pinned-parameter refusals in fresh child processes, then its crossings through the stock runner and a live host.
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] Composition: the public Mega type in a fresh process per run (FixtureEntryChild) over the shipped
    //   runner composition, fixture execution, private-host launch and owned processes. In those cases no runtime host
    //   serves: the image is absent, or this executable, which exits at once on a launch vector. The two
    //   ThroughTheLiveHost cases instead run the stock FitSharp 2022.11.13 runner over stdio Slim (StockRunnerCase)
    //   with the shipping runtime EXE as the private host; only they prove a crossing.
    public sealed class FixtureEntryProductTest
    {
        private const string Refusal = "System.ArgumentException";
        private const string RowsStopped = "Mega row refused: an earlier row was refused, so the script stopped; nothing was sent.";
        private const string NotStarted = "Mega runtime did not start: ";

        [Fact]
        public void FixtureEntry_ThrowsTheCachedRefusalOnEveryConstructor_WhenTheRuntimeExecutableIsMissing()
        {
            using (var entry = new FixtureEntryCase())
            {
                Dictionary<string, string> environment = entry.CompleteEnvironment();
                environment.Remove("MEGA_RUNTIME_EXECUTABLE");
                FixtureRun run = entry.Run(environment,
                    FixtureEntryCase.Step("new"),
                    FixtureEntryCase.Step("set-env", "MEGA_RUNTIME_EXECUTABLE", entry.AbsentHostImage),
                    FixtureEntryCase.Step("new"),
                    FixtureEntryCase.Step("new"));
                AssertRan(run, 4);
                Assert.True(run.Launch.SingleProcess, run.Describe());
                AssertRefused(run.Steps[0], "MEGA_RUNTIME_EXECUTABLE", "Missing");
                Assert.True(run.Steps[1].Returned, run.Describe());
                AssertRefused(run.Steps[2], "MEGA_RUNTIME_EXECUTABLE", "Missing");
                AssertRefused(run.Steps[3], "MEGA_RUNTIME_EXECUTABLE", "Missing");
                Assert.Equal(run.Steps[0].Message, run.Steps[3].Message);
            }
        }

        [Fact]
        public void FixtureEntry_KeepsTheFirstRoot_WhenTheEnvironmentChangesAfterConstruction()
        {
            using (var entry = new FixtureEntryCase())
            {
                FixtureRun run = entry.Run(entry.CompleteEnvironment(),
                    FixtureEntryCase.Step("new"),
                    FixtureEntryCase.Step("set-env", "MEGA_CHANNEL_MAX_FRAME_BYTES", null),
                    FixtureEntryCase.Step("new"),
                    FixtureEntryCase.Step("text"));
                AssertRan(run, 4);
                Assert.True(run.Steps[0].Returned, run.Describe());
                Assert.True(run.Steps[2].Returned, run.Describe());
                Assert.Equal("Mega (no Activated answer)", run.Steps[3].Value);
            }
        }

        [Fact]
        public void FixtureEntry_RefusesEachMalformedSettingByName_WithoutPrintingItsValue()
        {
            var cases = new[]
            {
                new[] { "MEGA_RUNTIME_EXECUTABLE", "Mega.Runtime.exe", "Malformed" },
                new[] { "MEGA_RUNTIME_EXECUTABLE", "\\\\server\\share\\Mega.Runtime.exe", "Malformed" },
                new[] { "MEGA_RUNTIME_EXECUTABLE", "C:\\quoted\"Mega.Runtime.exe", "Malformed" },
                new[] { "MEGA_CHANNEL_MAX_FRAME_BYTES", "+512", "Malformed" },
                new[] { "MEGA_CHANNEL_MAX_FRAME_BYTES", "0", "OutOfRange" },
                new[] { "MEGA_CHANNEL_MAX_FRAME_BYTES", "65537", "OutOfRange" },
                new[] { "MEGA_FIXTURE_START_TIMEOUT_MS", "1 0", "Malformed" },
                new[] { "MEGA_FIXTURE_ACTIVATE_TIMEOUT_MS", "\uFF11\uFF10", "Malformed" },
                new[] { "MEGA_FIXTURE_RELEASE_TIMEOUT_MS", "1.5", "Malformed" },
                new[] { "MEGA_FIXTURE_ROW_TIMEOUT_MS", "999999999999999999999", "OutOfRange" },
                new[] { "MEGA_FIXTURE_RETIRE_TIMEOUT_MS", "0", "OutOfRange" },
            };
            foreach (string[] setting in cases)
            {
                using (var entry = new FixtureEntryCase())
                {
                    Dictionary<string, string> environment = entry.CompleteEnvironment();
                    environment[setting[0]] = setting[1];
                    FixtureRun run = entry.Run(environment, FixtureEntryCase.Step("new"), FixtureEntryCase.Step("new"));
                    AssertRan(run, 2);
                    AssertRefused(run.Steps[0], setting[0], setting[2]);
                    AssertRefused(run.Steps[1], setting[0], setting[2]);
                    Assert.DoesNotContain(setting[1], run.Steps[0].Message);
                }
            }
        }

        [Fact]
        public void FixtureEntry_RefusesTheEarliestMissingSettingInDeclaredOrder_WhenALaterOneIsMissingToo()
        {
            foreach (string name in new[] { "MEGA_CHANNEL_MAX_FRAME_BYTES", "MEGA_FIXTURE_START_TIMEOUT_MS", "MEGA_FIXTURE_ACTIVATE_TIMEOUT_MS", "MEGA_FIXTURE_RELEASE_TIMEOUT_MS", "MEGA_FIXTURE_ROW_TIMEOUT_MS", "MEGA_FIXTURE_RETIRE_TIMEOUT_MS" })
            {
                using (var entry = new FixtureEntryCase())
                {
                    Dictionary<string, string> environment = entry.CompleteEnvironment();
                    environment.Remove(name);
                    if (name != "MEGA_FIXTURE_RETIRE_TIMEOUT_MS") environment.Remove("MEGA_FIXTURE_RETIRE_TIMEOUT_MS");
                    FixtureRun run = entry.Run(environment, FixtureEntryCase.Step("new"));
                    AssertRan(run, 1);
                    AssertRefused(run.Steps[0], name, "Missing");
                }
            }
        }

        [Fact]
        public void FixtureEntry_ConstructsAtEachExactBound_AndRefusesOnePastTheBudgetBound()
        {
            using (var entry = new FixtureEntryCase())
            {
                Dictionary<string, string> environment = entry.CompleteEnvironment();
                environment["MEGA_CHANNEL_MAX_FRAME_BYTES"] = "1";
                environment["MEGA_FIXTURE_ROW_TIMEOUT_MS"] = "1";
                environment["MEGA_FIXTURE_RETIRE_TIMEOUT_MS"] = "922337203685477";
                environment["MEGA_FIXTURE_START_TIMEOUT_MS"] = "0010";
                FixtureRun run = entry.Run(environment, FixtureEntryCase.Step("new"));
                AssertRan(run, 1);
                Assert.True(run.Steps[0].Returned, run.Describe());

                environment["MEGA_FIXTURE_RETIRE_TIMEOUT_MS"] = "922337203685478";
                FixtureRun past = entry.Run(environment, FixtureEntryCase.Step("new"));
                AssertRan(past, 1);
                AssertRefused(past.Steps[0], "MEGA_FIXTURE_RETIRE_TIMEOUT_MS", "OutOfRange");
            }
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
                    Assert.True(run.Launch.SingleProcess, run.Describe());
                    Assert.Equal(Refusal, run.Steps[1].ExceptionType);
                    Assert.Equal("Mega begin refused: no contract carries " + names[i], run.Steps[1].Message);
                    Assert.Equal("false", run.Steps[2].Value);
                    Assert.Equal(NotStarted + "Failed", run.Steps[3].Message);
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
                Assert.True(run.Launch.SingleProcess, run.Describe());
                Assert.Equal("Mega begin refused: no contract carries decisionProvenance", run.Steps[1].Message);
                Assert.Equal(NotStarted + "Failed", run.Steps[2].Message);
                Assert.Equal("Mega already started a runtime for this fixture; one start per fixture.", run.Steps[3].Message);
                Assert.Equal("Mega already started a runtime for this fixture; one start per fixture.", run.Steps[4].Message);
                Assert.Equal("false", run.Steps[5].Value);
            }
        }

        [Fact]
        public void FixtureEntryBegin_ThrowsTheFailedStartAndRefusesASecondBegin_WhenTheHostImageDoesNotExist()
        {
            using (var entry = new FixtureEntryCase())
            {
                Dictionary<string, string> environment = entry.CompleteEnvironment();
                environment["MEGA_FIXTURE_START_TIMEOUT_MS"] = "10000";
                environment["MEGA_RUNTIME_EXECUTABLE"] = FixtureEntryCase.ExecutablePath;
                FixtureRun present = entry.Run(environment,
                    FixtureEntryCase.Step("new"),
                    FixtureEntryCase.Step("begin", "request-1", "", "invocation-1", "runner-1", "script-1", "", "", ""));
                AssertRan(present, 2);
                Assert.True(present.Launch.TotalProcesses >= 2, present.Describe());
                Assert.StartsWith(NotStarted, present.Steps[1].Message);

                environment["MEGA_RUNTIME_EXECUTABLE"] = entry.AbsentHostImage;
                FixtureRun absent = entry.Run(environment,
                    FixtureEntryCase.Step("new"),
                    FixtureEntryCase.Step("begin", "request-1", "", "invocation-1", "runner-1", "script-1", "", "", ""),
                    FixtureEntryCase.Step("begin", "request-1", "", "invocation-1", "runner-1", "script-1", "", "", ""),
                    FixtureEntryCase.Step("acknowledged"),
                    FixtureEntryCase.Step("dispose"));
                AssertRan(absent, 5);
                Assert.True(absent.Launch.SingleProcess, absent.Describe());
                Assert.Equal(NotStarted + "Failed", absent.Steps[1].Message);
                Assert.Equal("Mega already started a runtime for this fixture; one start per fixture.", absent.Steps[2].Message);
                Assert.Equal("false", absent.Steps[3].Value);
                Assert.True(absent.Steps[4].Returned, absent.Describe());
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

        // [Constraint] Oracle, observed only through Slim answers, the owned Job and the shipping reads, three fixtures
        //   in one stock FitSharp runner process over the real live host: Begin and BeginExecutionWithDuration return
        //   this fixture ("Mega <located execution id>") and Acknowledged is true; ExecutionIdentity is the located id;
        //   the located references are Run runnerIdentity, Test scriptIdentity, Attempt requestIdentity, an empty
        //   label shown as none; a Passed row returns its Message; End returns Released with the outcome only after
        //   the host released, and Dispose then returns; the duration's whole seconds act as the execution deadline (a
        //   20 s override ends Failed where the default ends Succeeded after the same idle), and its malformed text is
        //   refused visibly ("Mega activation Failed: malformed DurationOverride") with nothing located; every private
        //   host's launch arguments name the runner's exact pid and creation ticks; each outcome is published and final
        //   in the shipping overview; the runner loads the fixture's closure once, from its own folder.
        // [Constraint] Bound: the recorded fields no shipping read exposes are proved at their owners:
        //   InvocationId, Runner and DurationOverridden in the sent request by Serves_FitSharpFixture FixtureEndpoint
        //   Activate_SendsTheLaunchRunnerAndAnOpenGateAsNoPredecessor_AndLatchesTheAcknowledgementOnActivated, and
        //   on the wire by Carries_AuthenticatedRequests PayloadCodec
        //   Activate_RoundsEveryPopulatedField_IncludingNestedProcessScopeAndBinding. The Entry's own mapping of
        //   scriptInvocationIdentity to InvocationId has source proof only, and a Dispose whose release is owed (a
        //   host that cannot release within the budget) is not exercised.
        [Fact]
        public void FixtureEntryBegin_CarriesInvocationLabelsDurationAndTheExactRunner_ThroughTheLiveHost()
        {
            using (var live = new StockRunnerCase())
            {
                SlimRun run = live.Run(
                    StockRunnerCase.Step("make"),
                    StockRunnerCase.Step("call", "BeginExecution", "attempt-A", "", "invocation-A", "runner-A", "script-A", "", "", ""),
                    StockRunnerCase.Step("observe"),
                    StockRunnerCase.Step("call", "Acknowledged"),
                    StockRunnerCase.Step("call", "ExecutionIdentity"),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Page A", "1", "Group A", "SetOperationTimeout", "\t5000"),
                    StockRunnerCase.Step("pause", IdleMs),
                    StockRunnerCase.Step("call", "EndExecution"),
                    StockRunnerCase.Step("call", "Dispose"),
                    StockRunnerCase.Step("make"),
                    StockRunnerCase.Step("call", "BeginExecutionWithDuration", "attempt-B", "", "invocation-B", "", "script-B", "", "", "", "20"),
                    StockRunnerCase.Step("observe"),
                    StockRunnerCase.Step("call", "Acknowledged"),
                    StockRunnerCase.Step("pause", IdleMs),
                    StockRunnerCase.Step("call", "EndExecution"),
                    StockRunnerCase.Step("call", "Dispose"),
                    StockRunnerCase.Step("make"),
                    StockRunnerCase.Step("call", "BeginExecutionWithDuration", "attempt-C", "", "invocation-C", "runner-C", "script-C", "", "", "", "12x"),
                    StockRunnerCase.Step("call", "Acknowledged"),
                    StockRunnerCase.Step("call", "Dispose"));
                AssertSlimRan(run, 16);
                Located located = live.Locate();
                string described = run.Describe() + " locate: " + located.Run.Describe();
                LocatedExecution a = located.ByReferences("run runner-A, test script-A, attempt attempt-A");
                LocatedExecution b = located.ByReferences("run none, test script-B, attempt attempt-B");
                Assert.True(located.Run.Launch.NormalCompletion && located.Run.Launch.ExitCode == 0 && located.Executions.Count == 2 && a != null && b != null, described);

                Assert.Equal("OK", run.Answers[0]);
                Assert.Equal("Mega " + a.ExecutionId, run.Answers[1]);
                Assert.Equal("true", run.Answers[2], true);
                Assert.Equal(a.ExecutionId, run.Answers[3]);
                Assert.StartsWith("Passed: ", run.Answers[4]);
                Assert.StartsWith("Released: Succeeded", run.Answers[5]);
                Assert.Equal(Void, run.Answers[6]);
                Assert.Equal("Mega " + b.ExecutionId, run.Answers[8]);
                Assert.Equal("true", run.Answers[9], true);
                Assert.StartsWith("Released: Failed", run.Answers[10]);
                Assert.Equal(Void, run.Answers[11]);
                Assert.StartsWith(SlimException, run.Answers[13]);
                Assert.Equal("Mega activation Failed: malformed DurationOverride", Thrown(run.Answers[13]));
                Assert.Equal("false", run.Answers[14], true);
                Assert.Equal(Void, run.Answers[15]);
                AssertPublishedOutcome(live, a, "Succeeded");
                AssertPublishedOutcome(live, b, "Failed");

                var hosts = new HashSet<int>();
                foreach (SlimObservation observed in run.Observations)
                    foreach (SlimMember host in observed.Members.Where(m => string.Equals(m.Image, ShippingRuntimeCommand.ExecutablePath, StringComparison.OrdinalIgnoreCase)))
                    {
                        string[] arguments = HostArguments(host.CommandLine);
                        Assert.True(arguments.Length == 4 && arguments[1] == Number(run.RunnerPid) && arguments[2] == Number(run.RunnerCreatedTicks), host.CommandLine + " " + described);
                        hosts.Add(host.Pid);
                    }
                Assert.True(hosts.Count >= 2, described);
                string runner = System.IO.Path.Combine(live.Deployment, "Runner.exe");
                Assert.Contains(run.Observations[0].Members, m => m.Pid == run.RunnerPid && m.CreatedTicks == run.RunnerCreatedTicks && string.Equals(m.Image, runner, StringComparison.OrdinalIgnoreCase));
                AssertClosureLoadedOnce(run.Observations[0], live.Deployment);
            }
        }

        // [Constraint] Oracle, observed through Slim answers, the owned Chrome page and the shipping timeline, one
        //   fixture in the stock FitSharp runner over the real live host: a leading TAB gives the empty Target before
        //   a setting; an untrimmed value with a supplementary character typed into #field reads back code unit for
        //   code unit (Passed), and the same value one code unit shorter fails and the script continues; a trailing
        //   TAB's empty last cell is the Expected "" that #empty satisfies (without it the row is refused for a
        //   missing field); empty fields give EndSession its one empty Target; a row the entry refuses sends nothing,
        //   so the timeline holds exactly the forwarded rows' commands; End returns Released with outcome Failed.
        // [Constraint] Bound: Row, Command, Group, Page and OriginalFields as recorded are read back through the
        //   shipping rows view by ReviewTimelineProductTest, and proved at their owners by Serves_FitSharpFixture
        //   FitSharpVocabulary (the typed line), Executes_AuthoredLines CommandSemantics (the recorded meaning) and
        //   Carries_AuthenticatedRequests PayloadCodec
        //   Execute_CarriesTheTypedLine_WithOperationTimeoutPresentOrNull_AndTheFramesRequestId (on the wire).
        [Fact]
        public void FixtureEntryRow_CarriesCommandAndTabSeparatedFieldsExactly_ThroughTheLiveHost()
        {
            const string Value = "  Hello Mega 𝄞 ";
            using (var live = new StockRunnerCase())
            {
                var rows = new[]
                {
                    new[] { "0", "SetOperationTimeout", "\t60000" },
                    new[] { "7", "EstablishSession", live.Page },
                    new[] { "8", "EnterText", "#field\t" + Value },
                    new[] { "9", "VerifyProperty", "#field\tvalue\t" + Value },
                    new[] { "10", "SetOperationTimeout", "\t1500" },
                    new[] { "11", "VerifyProperty", "#field\tvalue\t" + Value.Substring(0, Value.Length - 1) },
                    new[] { "12", "VerifyProperty", "#empty\ttext\t" },
                    new[] { "2147483647", "EndSession", "" },
                };
                var steps = new List<string>
                {
                    StockRunnerCase.Step("make"),
                    StockRunnerCase.Step("call", "BeginExecution", "attempt-R", "", "invocation-R", "runner-R", "script-R", "", "", ""),
                };
                foreach (string[] row in rows) steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", " Page Ω ", row[0], " Group 𝄞 ", row[1], row[2]));
                steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", " Page Ω ", "x", " Group 𝄞 ", "EstablishSession", live.Page));
                steps.Add(StockRunnerCase.Step("call", "EndExecution"));
                steps.Add(StockRunnerCase.Step("call", "Dispose"));
                SlimRun run = live.Run(steps.ToArray());
                AssertSlimRan(run, steps.Count);

                Assert.Equal(new[] { "Passed", "Passed", "Passed", "Passed", "Passed", "FailedContinue", "Passed", "Passed" }, run.Answers.Skip(2).Take(rows.Length).Select(Status).ToArray());
                Assert.Contains("Mega row refused: sourceRow is not a decimal row number", run.Answers[2 + rows.Length]);
                Assert.StartsWith("Released: Failed", run.Answers[3 + rows.Length]);
                Assert.Equal(Void, run.Answers[4 + rows.Length]);

                Located located = live.Locate();
                LocatedExecution execution = located.ByReferences("run runner-R, test script-R, attempt attempt-R");
                Assert.True(located.Executions.Count == 1 && execution != null, run.Describe() + " locate: " + located.Run.Describe());
                CommandRun timeline = live.Command("--mega-review", "rows", "--execution", execution.ExecutionId, execution.ActivationId, "--max-items", "100");
                Assert.True(timeline.Launch.NormalCompletion && timeline.Launch.ExitCode == 0, timeline.Describe());
                Assert.Equal(rows.Length, timeline.Output.Split(new[] { "\r\n" }, StringSplitOptions.None).Count(l => l.StartsWith("timeline command ", StringComparison.Ordinal)));
            }
        }

        private const string Void = "/__VOID__/";
        private const string SlimException = "__EXCEPTION__:";
        private const string IdleMs = "22000";

        // [Constraint] The row answer's leading LineStatus name: a returned Message, or the one an exception carries
        //   ("<status>: " follows the exception's type text).
        private static string Status(string answer)
        {
            string text = answer.StartsWith(SlimException, StringComparison.Ordinal) ? answer.Substring(answer.IndexOf("ArgumentException: ", StringComparison.Ordinal) + "ArgumentException: ".Length) : answer;
            return text.Substring(0, text.IndexOf(':'));
        }

        // [Constraint] The whole message of the ArgumentException a Slim exception answer carries (FitSharp prints
        //   "<type>: <message>" then the stack on the next line); null for any other answer.
        private static string Thrown(string answer)
        {
            const string Marker = "System.ArgumentException: ";
            int at = answer.StartsWith(SlimException, StringComparison.Ordinal) ? answer.IndexOf(Marker, StringComparison.Ordinal) : -1;
            if (at < 0) return null;
            string text = answer.Substring(at + Marker.Length);
            int end = text.IndexOf("\r\n", StringComparison.Ordinal);
            return end < 0 ? text : text.Substring(0, end);
        }

        // [Constraint] The stock run completed normally: the Slim child's owned Job ended with no live member, the
        //   child exited Completed, the handshake was Slim V0.5, no transport fault, the runner exited 0 after bye, the
        //   Job drained to the child alone, and there is exactly one answer per make or call step.
        private static void AssertSlimRan(SlimRun run, int answers)
        {
            Assert.True(run.Launch.NormalCompletion && run.Launch.ExitCode == FixtureEntryChild.Completed, run.Describe());
            Assert.True(run.Transport == null && run.Handshake == "Slim -- V0.5" && run.RunnerExit == "0" && run.Drained, run.Describe());
            Assert.True(run.Answers.Length == answers, run.Describe());
        }

        // [Constraint] The shipping final wait reports the execution Published (exit 0), and the shipping overview
        //   then shows its final spine with these references and this terminal outcome.
        private static void AssertPublishedOutcome(StockRunnerCase live, LocatedExecution execution, string outcome)
        {
            string report = live.NewFile("final-wait-" + execution.ExecutionId + ".txt");
            CommandRun wait = live.Command("--mega-final-wait", "--report-file", report, "--execution", execution.ExecutionId, execution.ActivationId, "--timeout-seconds", "45", "--poll-ms", "500");
            string waited = System.IO.File.Exists(report) ? System.IO.File.ReadAllText(report) : "(no report)";
            Assert.True(wait.Launch.NormalCompletion && wait.Launch.ExitCode == 0 && waited.Contains("readiness: Published"), wait.Describe() + " report: " + waited);
            CommandRun overview = live.Command("--mega-review", "overview", "--execution", execution.ExecutionId, execution.ActivationId);
            Assert.True(overview.Launch.NormalCompletion && overview.Launch.ExitCode == 0, overview.Describe());
            Assert.Contains("overview: Found", overview.Output);
            Assert.Contains("final: true", overview.Output);
            Assert.Contains("spine: execution " + execution.ExecutionId + ", references " + execution.References + ", terminal ", overview.Output);
            Assert.Contains(" " + outcome + ", completeness ", overview.Output);
        }

        private static string Number(long value)
        {
            return value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        // [Constraint] The four launch arguments after the image (endpoint, runner PID, runner creation ticks,
        //   digest); the image is quoted when it holds a space.
        private static string[] HostArguments(string commandLine)
        {
            string tail = commandLine.StartsWith("\"") ? commandLine.Substring(commandLine.IndexOf('"', 1) + 1) : commandLine.Substring(commandLine.IndexOf(' ') + 1);
            return tail.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        }

        // [Constraint] Every file the runner mapped whose name is a file of the deployed closure was mapped from the
        //   deployment folder and from one path only, the fixture assembly among them, so no second or conflicting copy
        //   (System.Runtime.CompilerServices.Unsafe 4.0.4.1 here, against the host's own 6.0.0.0) is in the runner
        //   process. Mapped paths are device paths, so the folder is matched without its drive.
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

        // [Constraint] The child ran every step to completion: its owned Job completed normally, it exited Completed,
        //   and it reported exactly one outcome per step.
        private static void AssertRan(FixtureRun run, int steps)
        {
            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(steps, run.Steps.Length);
        }

        private static void AssertRefused(StepOutcome outcome, string setting, string problem)
        {
            Assert.False(outcome.Returned, outcome.ToString());
            Assert.Equal(Refusal, outcome.ExceptionType);
            Assert.Equal(setting, outcome.Parameter);
            Assert.Contains(setting + " is " + problem, outcome.Message);
        }
    }
}
