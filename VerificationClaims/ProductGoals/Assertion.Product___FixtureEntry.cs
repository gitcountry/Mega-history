// ◆ The pinned FitSharp fixture entry in fresh child processes: startup configuration, the cached refusal, its member
//   answers before activation and the pinned-parameter refusals; the crossings through a live host are owed.
using System;
using System.Collections.Generic;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] Composition: the public Mega type in a fresh process per run (FixtureEntryChild) over the shipped
    //   runner composition, fixture execution, private-host launch and owned processes; no runtime host exists (the
    //   image is absent), so nothing here proves a crossing, a live runtime, Chrome or the stock FitSharp runner.
    public sealed class FixtureEntryProductTest
    {
        private const string Refusal = "System.ArgumentException";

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
                Assert.True(run.Launch.NormalCompletion, run.Describe());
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
                Assert.True(run.Launch.NormalCompletion, run.Describe());
                Assert.True(run.Steps[0].Returned, run.Describe());
                Assert.True(run.Steps[2].Returned, run.Describe());
                Assert.Equal("Mega (not activated)", run.Steps[3].Value);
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
                    Assert.True(run.Launch.NormalCompletion, run.Describe());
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
                    Assert.True(run.Launch.NormalCompletion, run.Describe());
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
                Assert.True(run.Launch.NormalCompletion, run.Describe());
                Assert.True(run.Steps[0].Returned, run.Describe());

                environment["MEGA_FIXTURE_RETIRE_TIMEOUT_MS"] = "922337203685478";
                FixtureRun past = entry.Run(environment, FixtureEntryCase.Step("new"));
                Assert.True(past.Launch.NormalCompletion, past.Describe());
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
                Assert.True(run.Launch.NormalCompletion, run.Describe());
                Assert.True(run.Launch.SingleProcess, run.Describe());
                Assert.Equal("false", run.Steps[1].Value);
                Assert.Equal("Mega (not activated)", run.Steps[2].Value);
                Assert.Equal(Refusal, run.Steps[3].ExceptionType);
                Assert.Equal("Mega has no activated execution on this fixture.", run.Steps[3].Message);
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
                Assert.True(run.Launch.NormalCompletion, run.Describe());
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
                    Assert.True(run.Launch.NormalCompletion, run.Describe());
                    Assert.Equal(Refusal, run.Steps[1].ExceptionType);
                    Assert.Equal("Mega begin refused: no contract carries " + names[i], run.Steps[1].Message);
                    Assert.Equal("false", run.Steps[2].Value);
                    Assert.Equal("Mega runtime did not start: Failed", run.Steps[3].Message);
                }
            }
            using (var entry = new FixtureEntryCase())
            {
                FixtureRun run = entry.Run(entry.CompleteEnvironment(),
                    FixtureEntryCase.Step("new"),
                    FixtureEntryCase.Step("begin", "request-1", "", "", "runner-1", "script-1", "", "", ""));
                Assert.Equal("Mega begin refused: scriptInvocationIdentity is empty", run.Steps[1].Message);
            }
        }

        [Fact]
        public void FixtureEntryBegin_ThrowsTheFailedStartAndRefusesASecondBegin_WhenTheHostImageDoesNotExist()
        {
            using (var entry = new FixtureEntryCase())
            {
                FixtureRun run = entry.Run(entry.CompleteEnvironment(),
                    FixtureEntryCase.Step("new"),
                    FixtureEntryCase.Step("begin", "request-1", "", "invocation-1", "runner-1", "script-1", "", "", ""),
                    FixtureEntryCase.Step("begin", "request-1", "", "invocation-1", "runner-1", "script-1", "", "", ""),
                    FixtureEntryCase.Step("acknowledged"),
                    FixtureEntryCase.Step("dispose"));
                Assert.True(run.Launch.NormalCompletion, run.Describe());
                Assert.True(run.Launch.SingleProcess, run.Describe());
                Assert.Equal("Mega runtime did not start: Failed", run.Steps[1].Message);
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
            foreach (string[] row in refused) steps.Add(FixtureEntryCase.Step("row", "Page 9", row[0], "Group 9", row[1], row[2]));
            using (var entry = new FixtureEntryCase())
            {
                FixtureRun run = entry.Run(entry.CompleteEnvironment(), steps.ToArray());
                Assert.True(run.Launch.NormalCompletion, run.Describe());
                for (int i = 0; i < forwarded.Length; i++)
                {
                    StepOutcome outcome = run.Steps[1 + i];
                    Assert.Equal(Refusal, outcome.ExceptionType);
                    Assert.Equal(Forwarded, outcome.Message);
                }
                for (int i = 0; i < refused.Length; i++)
                {
                    StepOutcome outcome = run.Steps[1 + forwarded.Length + i];
                    Assert.Equal(Refusal, outcome.ExceptionType);
                    Assert.Equal(i < 7 ? "Mega row refused: sourceRow is not a decimal row number" : "Mega row refused: originalCommand is empty", outcome.Message);
                }
            }
        }

        // [Constraint] Owed oracle, through the real live runtime host: Begin returns this fixture and Acknowledged is
        //   true; the host's RunActivationRequest carries InvocationId scriptInvocationIdentity and ExternalReferences
        //   Run runnerIdentity, Test scriptIdentity, Attempt requestIdentity, an empty label as null and other text
        //   exactly; DurationOverridden only for BeginExecutionWithDuration with its text's whole seconds; no soft
        //   maximum override; Runner equal to the fixture child's own pid and creation time (the launch's exact Self)
        //   and to the runner identity in the host's launch arguments; ExecutionIdentity is the host's execution id;
        //   End returns "Released" only after the host released.
        [Fact]
        public void FixtureEntryBegin_CarriesInvocationLabelsDurationAndTheExactRunner_ThroughTheLiveHost()
        {
            throw new NotImplementedException("owed: needs the shipping live runtime host (runtime-entry freeze)");
        }

        // [Constraint] Owed oracle, through the real live runtime host: each forwarded row's AuthoredLine carries Row,
        //   Command, Group and Page as supplied and OriginalFields exactly [originalCommand] followed by originalFields
        //   split on every TAB: empty fields give one empty Target cell, a trailing TAB an empty last cell, and
        //   untrimmed Unicode text (a supplementary character included) crosses code unit for code unit; a refused row
        //   sends nothing.
        [Fact]
        public void FixtureEntryRow_CarriesCommandAndTabSeparatedFieldsExactly_ThroughTheLiveHost()
        {
            throw new NotImplementedException("owed: needs the shipping live runtime host (runtime-entry freeze)");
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
