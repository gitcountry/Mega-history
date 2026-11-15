//◆ Scope: Checks stock-runner scalar and table reads, comparisons, and wait outcomes.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class BrowserReadSelectionProductTest
    {
        private const string PassedRow = "Passed: ";
        private const string Void = "/__VOID__/";
        private const string SlimException = "__EXCEPTION__:";

        [Fact]
        public void StockRunner_RecordsScalarWaitAndMixedTablePatterns_WhilePlainCellsStayLiteral()
        {
            var fixture = new StockRunnerCase();
            string page = fixture.NewFile("raw-patterns.html");
            File.WriteAllText(page, "<!doctype html><div id='status'>Ready</div><table id='roster'>"
                + "<tr><th>id</th><th>name</th><th>note</th><th>label</th><th>text</th></tr>"
                + "<tr><td>r2</td><td>Ada</td><td></td><td>stable</td><td>REGEX(z)</td></tr></table>",
                new UTF8Encoding(false));
            const string coursePage = "RawPatterns";
            const string group = "Verification";
            SlimRun run = fixture.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "rp-attempt", "", "rp-invocation",
                    "rp-runner", "rp-script", "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "1", group,
                    "EstablishSession", new Uri(page).AbsoluteUri),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "2", group,
                    "VerifyProperty", "#status\ttextContent\tMatches\t^R.ady$"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "3", group,
                    "VerifyProperty", "#status\ttextContent\tNotMatches\t^Busy$"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "4", group,
                    "WaitCondition", "#status\tVerification\ttext_matches/v1\t^Re.dy$"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "5", group,
                    "SetOperationTimeout", "\t300"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "6", group,
                    "WaitCondition", "#status\tNeutral\ttext_matches/v1\t^Busy$"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "7", group,
                    "ResetOperationTimeout", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "8", group,
                    "VerifyCollectionMatches", "#roster\tid\tr2\tname\tREGEX(^A.a$)\tnote\t\tlabel\tstable"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "9", group,
                    "VerifyCollection", "#roster\tid\tr2\ttext\tREGEX(z)"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "10", group, "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());
            Assert.Equal(14, run.Answers.Length);
            for (int at = 2; at <= 11; at++)
                if (at == 7) Assert.StartsWith("Neutral: ", run.Answers[at]);
                else Assert.Equal(PassedRow, run.Answers[at]);
            Assert.Equal("Released: Succeeded", run.Answers[12]);
            Assert.Equal(Void, run.Answers[13]);

            Dictionary<string, string> environment = fixture.CompleteEnvironment();
            Locate(fixture, environment, "rp-runner", "rp-script", "rp-attempt",
                out string executionId, out string activationId);
            FinalWait(fixture, environment, "raw-patterns", executionId, activationId);
            List<JsonElement> timeline = ReadTimeline(fixture, environment, executionId, activationId);
            foreach (string id in new[] { "2", "3", "4", "6" })
            {
                JsonElement command = FindCommand(timeline, coursePage, group, id);
                JsonElement meaning = command.GetProperty("admission").GetProperty("meaning");
                JsonElement flags = meaning.GetProperty("expectedPatternFlags");
                Assert.Equal(1, flags.GetArrayLength());
                Assert.True(flags[0].GetBoolean());
                Assert.Equal(id == "3", meaning.GetProperty("negated").GetBoolean());
                Assert.Equal(id == "6" ? "WaitExpired" : "Succeeded",
                    command.GetProperty("result").GetProperty("kind").GetString());
                Assert.Equal(0, command.GetProperty("softFailureCount").GetInt32());
            }

            JsonElement mixed = FindCommand(timeline, coursePage, group, "8");
            JsonElement mixedMeaning = mixed.GetProperty("admission").GetProperty("meaning");
            Assert.Equal("VerifyCollectionMatches", mixedMeaning.GetProperty("originalCommand").GetString());
            Assert.Equal("REGEX(^A.a$)", mixedMeaning.GetProperty("originalFields")[5].GetString());
            JsonElement mixedFlags = mixedMeaning.GetProperty("expectedPatternFlags");
            Assert.Equal(3, mixedFlags.GetArrayLength());
            Assert.True(mixedFlags[0].GetBoolean());
            Assert.False(mixedFlags[1].GetBoolean());
            Assert.False(mixedFlags[2].GetBoolean());
            JsonElement blank = mixed.GetProperty("result").GetProperty("observations")
                .GetProperty("details")[0].GetProperty("cells")[1];
            Assert.Equal("note", blank.GetProperty("column").GetString());
            Assert.Equal("", blank.GetProperty("protectedObserved").GetString());
            Assert.True(blank.GetProperty("matched").GetBoolean());
            JsonElement literal = FindCommand(timeline, coursePage, group, "9");
            Assert.False(literal.GetProperty("admission").GetProperty("meaning").TryGetProperty("expectedPatternFlags", out _));
            Assert.Equal("REGEX(z)", Cell(literal).GetProperty("protectedObserved").GetString());
            AssertPublished(fixture, environment, executionId, activationId);
        }

        [Fact]
        public void StockRunner_NeutralWaitExpires_ThenAuthoredRowsObserveAppearanceAndDisappearance()
        {
            var runnerCase = new StockRunnerCase();
            string page = WritePage(runnerCase);
            const string coursePage = "NeutralWait";
            const string courseGroup = "Session";

            SlimRun run = runnerCase.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "nw-attempt-1", "", "nw-invocation-1",
                    "nw-runner-1", "nw-script-1", "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "1", courseGroup,
                    "EstablishSession", page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "2", courseGroup,
                    "SetOperationTimeout", "\t300"),
                //◇ CiteReliedOnFact:
                //◇   Source:     The local page's permanently hidden element.
                //◇   Fact:       The Neutral wait cannot succeed by visibility and must reach its own expiry.
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "3", courseGroup,
                    "WaitCondition", "#neverVisible\tNeutral\tvisible/v1"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "4", courseGroup,
                    "ResetOperationTimeout", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "5", courseGroup,
                    "VerifyProperty", "#status\ttext\tReady"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "6", courseGroup,
                    "ActivateTarget", "#show"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "7", courseGroup,
                    "RequireVisibleWithin", "#transient\t4000"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "8", courseGroup,
                    "ActivateTarget", "#hide"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "9", courseGroup,
                    "RequireVisibleWithin", "#gone\t4000"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "10", courseGroup,
                    "SetOperationTimeout", "\t300"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "11", courseGroup,
                    "WaitCondition", "#transient\tNeutral\tvisible/v1"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "12", courseGroup,
                    "ResetOperationTimeout", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "13", courseGroup,
                    "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(17, run.Answers.Length);
            Assert.Equal(PassedRow, run.Answers[2]);
            Assert.Equal(PassedRow, run.Answers[3]);
            Assert.StartsWith("Neutral: ", run.Answers[4]);
            for (int at = 5; at <= 11; at++) Assert.Equal(PassedRow, run.Answers[at]);
            Assert.StartsWith("Neutral: ", run.Answers[12]);
            Assert.Equal(PassedRow, run.Answers[13]);
            Assert.Equal(PassedRow, run.Answers[14]);
            Assert.Contains(run.Answers[15], new[] { "Released: Succeeded", "Released: outcome unknown" });
            Assert.Equal(Void, run.Answers[16]);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
            string executionId, activationId;
            Locate(runnerCase, environment, "nw-runner-1", "nw-script-1", "nw-attempt-1",
                out executionId, out activationId);
            FinalWait(runnerCase, environment, "neutral-wait", executionId, activationId);

            List<JsonElement> timeline = ReadTimeline(runnerCase, environment, executionId, activationId);

            JsonElement waitCommand = FindCommand(timeline, coursePage, courseGroup, "3");
            JsonElement waitMeaning = waitCommand.GetProperty("admission").GetProperty("meaning");
            Assert.Equal("WaitCondition", waitMeaning.GetProperty("intent").GetString());
            Assert.Equal("Neutral", waitMeaning.GetProperty("waitIntent").GetString());
            Assert.Equal("Neutral", waitCommand.GetProperty("admission").GetProperty("classification").GetString());
            Assert.Equal("WaitExpired", waitCommand.GetProperty("result").GetProperty("kind").GetString());
            Assert.Equal("None", waitCommand.GetProperty("uncertainty").GetString());
            Assert.Equal("Continue", waitCommand.GetProperty("continuation").GetString());
            Assert.Equal(0, waitCommand.GetProperty("softFailureCount").GetInt32());

            JsonElement readCommand = FindCommand(timeline, coursePage, courseGroup, "5");
            Assert.Equal("Succeeded", readCommand.GetProperty("result").GetProperty("kind").GetString());
            JsonElement readCell = readCommand.GetProperty("result").GetProperty("observations")
                .GetProperty("details")[0].GetProperty("cells")[0];
            Assert.Equal("Ready", readCell.GetProperty("protectedObserved").GetString());
            Assert.True(readCell.GetProperty("matched").GetBoolean());
            AssertVisibilityWaitUsesItsOwnBudget(timeline, coursePage, courseGroup, "7", "40000000", "Succeeded");
            AssertVisibilityWaitUsesItsOwnBudget(timeline, coursePage, courseGroup, "9", "40000000", "Succeeded");

            JsonElement disappearance = FindCommand(timeline, coursePage, courseGroup, "11");
            JsonElement disappearanceResult = disappearance.GetProperty("result");
            Assert.Equal("WaitExpired", disappearanceResult.GetProperty("kind").GetString());
            Assert.Equal("None", disappearance.GetProperty("uncertainty").GetString());
            Assert.Equal("Continue", disappearance.GetProperty("continuation").GetString());

            AssertPublished(runnerCase, environment, executionId, activationId);
        }

        [Fact]
        public void StockRunnerScript_RequiresVisibilityBeforeContinuing_AndStopsOnItsOwnWaitExpiry()
        {
            var fixture = new StockRunnerCase();
            const string coursePage = "RequiredVisibility";
            const string courseGroup = "Session";
            SlimRun run = fixture.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "required-visibility-attempt", "", "required-visibility-invocation",
                    "required-visibility-run", "required-visibility-test", "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "1", courseGroup,
                    "EstablishSession", fixture.Page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "2", courseGroup,
                    "RequireVisibleWithin", "#greeting\t5000"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "3", courseGroup,
                    "VerifyProperty", "#greeting\ttext\tHello Mega"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "4", courseGroup,
                    "RequireVisibleWithin", "#absent\t1000"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "5", courseGroup,
                    "ObserveValue", "#greeting\ttextContent"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion && run.Drained, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal("0", run.RunnerExit);
            Assert.Equal(9, run.Answers.Length);
            Assert.StartsWith(PassedRow, run.Answers[3]);
            Assert.StartsWith(PassedRow, run.Answers[4]);
            Assert.Contains("FailedContinue", Thrown(run.Answers[5]));
            Assert.Contains("an earlier row stopped the script; nothing was sent", Thrown(run.Answers[6]));
            Assert.Equal("Released: Failed", run.Answers[7]);
            Assert.Equal(Void, run.Answers[8]);

            Dictionary<string, string> environment = fixture.CompleteEnvironment();
            Locate(fixture, environment, "required-visibility-run", "required-visibility-test", "required-visibility-attempt",
                out string execution, out string activation);
            FinalWait(fixture, environment, "required-visibility", execution, activation);
            List<JsonElement> timeline = ReadTimeline(fixture, environment, execution, activation);
            AssertVisibilityWaitUsesItsOwnBudget(timeline, coursePage, courseGroup, "2", "50000000", "Succeeded");
            JsonElement ordinary = FindCommand(timeline, coursePage, courseGroup, "3")
                .GetProperty("admission").GetProperty("meaning");
            Assert.Equal("100000000", ordinary.GetProperty("effectiveTimeoutTicks").GetString());
            Assert.Equal("product-default", ordinary.GetProperty("timeoutSource").GetString());
            AssertVisibilityWaitUsesItsOwnBudget(timeline, coursePage, courseGroup, "4", "10000000", "WaitExpired");
            JsonElement expired = FindCommand(timeline, coursePage, courseGroup, "4");
            Assert.Equal("None", expired.GetProperty("uncertainty").GetString());
            Assert.True(long.Parse(expired.GetProperty("result").GetProperty("observations").GetProperty("elapsedTicks")
                .GetString(), System.Globalization.CultureInfo.InvariantCulture) >= TimeSpan.FromMilliseconds(500).Ticks);
        }

        private static void AssertVisibilityWaitUsesItsOwnBudget(List<JsonElement> timeline, string page, string group,
            string row, string ticks, string outcome)
        {
            JsonElement wait = FindCommand(timeline, page, group, row);
            JsonElement meaning = wait.GetProperty("admission").GetProperty("meaning");
            Assert.Equal(ticks, meaning.GetProperty("effectiveTimeoutTicks").GetString());
            Assert.Equal(row, meaning.GetProperty("timeoutSource").GetString());
            Assert.Equal(outcome, wait.GetProperty("result").GetProperty("kind").GetString());
        }

        [Fact]
        public void StockRunner_ReadsTheRequestedFieldsAndNamedRow_AndKeepsWaitClassificationAndLaterProgress()
        {
            var runnerCase = new StockRunnerCase();
            string page = WritePage(runnerCase);
            const string coursePage = "TableRead";
            const string courseGroup = "Session";

            SlimRun run = runnerCase.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "tr-attempt-1", "", "tr-invocation-1",
                    "tr-runner-1", "tr-script-1", "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "1", courseGroup,
                    "EstablishSession", page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "2", courseGroup,
                    "WaitCondition", "#roster\tVerification\tvisible/v1"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "3", courseGroup,
                    "VerifyCollection", "#roster\tid\tr2\tname\tGrace Hopper\tscore\t88"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "4", courseGroup,
                    "VerifyProperty", "#roster tbody\tchildElementCount\tEquals\t3"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "5", courseGroup,
                    "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(9, run.Answers.Length);
            for (int at = 2; at <= 6; at++) Assert.Equal(PassedRow, run.Answers[at]);
            Assert.Contains(run.Answers[7], new[] { "Released: Succeeded", "Released: outcome unknown" });
            Assert.Equal(Void, run.Answers[8]);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
            string executionId, activationId;
            Locate(runnerCase, environment, "tr-runner-1", "tr-script-1", "tr-attempt-1",
                out executionId, out activationId);
            FinalWait(runnerCase, environment, "table-read", executionId, activationId);

            List<JsonElement> timeline = ReadTimeline(runnerCase, environment, executionId, activationId);

            JsonElement waitCommand = FindCommand(timeline, coursePage, courseGroup, "2");
            Assert.Equal("Verification", waitCommand.GetProperty("admission").GetProperty("meaning")
                .GetProperty("waitIntent").GetString());
            Assert.Equal("ContinuationPermitted",
                waitCommand.GetProperty("admission").GetProperty("classification").GetString());
            Assert.Equal("Succeeded", waitCommand.GetProperty("result").GetProperty("kind").GetString());

            JsonElement tableCommand = FindCommand(timeline, coursePage, courseGroup, "3");
            JsonElement readSelection = tableCommand.GetProperty("admission").GetProperty("meaning")
                .GetProperty("readSelection");
            Assert.Equal("TableRow", readSelection.GetProperty("kind").GetString());
            Assert.Equal("id", readSelection.GetProperty("keyColumn").GetString());
            Assert.Equal("r2", readSelection.GetProperty("rowKey").GetString());
            JsonElement columns = readSelection.GetProperty("columns");
            Assert.Equal(2, columns.GetArrayLength());
            Assert.Equal("name", columns[0].GetString());
            Assert.Equal("score", columns[1].GetString());

            Assert.Equal("Succeeded", tableCommand.GetProperty("result").GetProperty("kind").GetString());
            Assert.Equal("None", tableCommand.GetProperty("uncertainty").GetString());
            JsonElement details = tableCommand.GetProperty("result").GetProperty("observations")
                .GetProperty("details");
            Assert.Equal(1, details.GetArrayLength());
            JsonElement detail = details[0];
            Assert.Equal("r2", detail.GetProperty("identity").GetString());
            JsonElement cells = detail.GetProperty("cells");
            Assert.Equal(2, cells.GetArrayLength());
            Assert.Equal("name", cells[0].GetProperty("column").GetString());
            Assert.Equal("Grace Hopper", cells[0].GetProperty("protectedObserved").GetString());
            Assert.True(cells[0].GetProperty("matched").GetBoolean());
            Assert.Equal("score", cells[1].GetProperty("column").GetString());
            Assert.Equal("88", cells[1].GetProperty("protectedObserved").GetString());
            Assert.True(cells[1].GetProperty("matched").GetBoolean());

            JsonElement count = Cell(FindCommand(timeline, coursePage, courseGroup, "4"));
            Assert.Equal("childElementCount", count.GetProperty("column").GetString());
            Assert.Equal("3", count.GetProperty("protectedObserved").GetString());
            Assert.True(count.GetProperty("matched").GetBoolean());

            AssertPublished(runnerCase, environment, executionId, activationId);
        }

        //◆ Scope:        The real runner, browser and record for Full and Partial text probes, one mismatch and
        //◆               replacement after the failure.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give the authored selector a hidden decoy and a descendant-only value.
        //◇   Because:    The partial probe must inspect the selected descendant without treating the decoy as a match.
        [Fact]
        public void StockRunner_ProbesTextAndDescendantValue_ThenContinuesAfterAMismatch()
        {
            var runnerCase = new StockRunnerCase();
            string page = WriteTextProbePage(runnerCase);
            const string coursePage = "TextProbe";
            const string courseGroup = "Session";
            const string baseTarget = ".probe:not([hidden])";

            SlimRun run = runnerCase.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "tp-attempt-1", "", "tp-invocation-1",
                    "tp-runner-1", "tp-script-1", "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "1", courseGroup,
                    "EstablishSession", page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "2", courseGroup,
                    "SetOperationTimeout", "\t4000"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "3", courseGroup,
                    "VerifyProperty", baseTarget + "\tselfOrChildValueOrTextFull/v1\tREGULAR hours\tREGULAR hours"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "4", courseGroup,
                    "VerifyProperty", baseTarget + "\tselfOrChildValueOrTextPartial/v1\tOT-2\tOT-2"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "5", courseGroup,
                    "VerifyProperty", baseTarget + "\tselfOrChildValueOrTextFull/v1\tnot on this page"
                        + "\tnot on this page"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "6", courseGroup,
                    "ReplaceText", "#entry\tOT-3"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "7", courseGroup,
                    "ObserveValue", "#entry\tvalue"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "8", courseGroup,
                    "VerifyProperty", "#entry\tvalue\tEquals\tOT-3"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "9", courseGroup,
                    "ReplaceText", "#entry\t"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "10", courseGroup,
                    "VerifyProperty", "#entry\tvalue\tEquals\t"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "11", courseGroup,
                    "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(15, run.Answers.Length);
            Assert.Equal(PassedRow, run.Answers[2]);
            Assert.Equal(PassedRow, run.Answers[3]);
            Assert.Equal(PassedRow, run.Answers[4]);
            Assert.Equal(PassedRow, run.Answers[5]);
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Assert the exact ArgumentException cell and then observe later successful rows.
            //◇   Because:    A continuing runtime failure must keep its own status and message through Slim without
            //◇               stopping the remaining steps.
            Assert.Equal("FailedContinue: verification failed; see the recorded row for details", Thrown(run.Answers[6]));
            for (int at = 7; at <= 12; at++) Assert.StartsWith(PassedRow, run.Answers[at]);
            Assert.Equal("Released: Failed", run.Answers[13]);
            Assert.Equal(Void, run.Answers[14]);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
            string executionId, activationId;
            Locate(runnerCase, environment, "tp-runner-1", "tp-script-1", "tp-attempt-1",
                out executionId, out activationId);
            FinalWait(runnerCase, environment, "text-probe", executionId, activationId);

            List<JsonElement> timeline = ReadTimeline(runnerCase, environment, executionId, activationId);

            JsonElement full = FindCommand(timeline, coursePage, courseGroup, "3");
            JsonElement fullSelection = full.GetProperty("admission").GetProperty("meaning")
                .GetProperty("readSelection");
            Assert.Equal("TextProbeFull", fullSelection.GetProperty("kind").GetString());
            Assert.Equal("REGULAR hours", fullSelection.GetProperty("probeValue").GetString());
            Assert.Equal("REGULAR hours", fullSelection.GetProperty("probeText").GetString());
            Assert.Equal(JsonValueKind.Null, fullSelection.GetProperty("attributeName").ValueKind);
            Assert.Equal("ContinuationPermitted",
                full.GetProperty("admission").GetProperty("classification").GetString());
            JsonElement fullMeaning = full.GetProperty("admission").GetProperty("meaning");
            Assert.False(fullMeaning.GetProperty("singleObservation").GetBoolean());
            Assert.Equal("OrdinalEquals", fullMeaning.GetProperty("match").GetString());
            Assert.False(fullMeaning.GetProperty("negated").GetBoolean());
            Assert.Equal("Succeeded", full.GetProperty("result").GetProperty("kind").GetString());
            JsonElement passedCell = Cell(full);
            Assert.Equal("selfOrChildValueOrTextFull", passedCell.GetProperty("column").GetString());
            Assert.Equal("true", passedCell.GetProperty("protectedObserved").GetString());
            Assert.Equal("true", passedCell.GetProperty("protectedExpected").GetString());
            Assert.True(passedCell.GetProperty("matched").GetBoolean());

            JsonElement partial = FindCommand(timeline, coursePage, courseGroup, "4");
            Assert.Equal("TextProbePartial", partial.GetProperty("admission").GetProperty("meaning")
                .GetProperty("readSelection").GetProperty("kind").GetString());
            Assert.Equal("Succeeded", partial.GetProperty("result").GetProperty("kind").GetString());
            Assert.Equal("selfOrChildValueOrTextPartial", Cell(partial).GetProperty("column").GetString());
            Assert.Equal("true", Cell(partial).GetProperty("protectedObserved").GetString());

            //◆ BoundInference:
            //◆   From:       The mismatch row's observed false.
            //◆   Warrants:   The typed predicate settled false without uncertainty. The observation is a boolean.
            JsonElement mismatch = FindCommand(timeline, coursePage, courseGroup, "5");
            Assert.Equal("Failed", mismatch.GetProperty("result").GetProperty("kind").GetString());
            Assert.Equal("None", mismatch.GetProperty("uncertainty").GetString());
            Assert.Equal("not on this page", mismatch.GetProperty("admission").GetProperty("meaning")
                .GetProperty("readSelection").GetProperty("probeText").GetString());
            JsonElement failedCell = Cell(mismatch);
            Assert.Equal("false", failedCell.GetProperty("protectedObserved").GetString());
            Assert.Equal("true", failedCell.GetProperty("protectedExpected").GetString());
            Assert.False(failedCell.GetProperty("matched").GetBoolean());
            Assert.Equal("Observed", failedCell.GetProperty("observation").GetString());

            JsonElement replaced = FindCommand(timeline, coursePage, courseGroup, "6");
            JsonElement replacedMeaning = replaced.GetProperty("admission").GetProperty("meaning");
            Assert.Equal("ReplaceText", replacedMeaning.GetProperty("intent").GetString());
            Assert.Equal("None", replacedMeaning.GetProperty("readSelection").GetProperty("kind").GetString());
            Assert.Equal("Blocking", replaced.GetProperty("admission").GetProperty("classification").GetString());
            Assert.Equal("Succeeded", replaced.GetProperty("result").GetProperty("kind").GetString());
            Assert.Equal("OT-3", Cell(FindCommand(timeline, coursePage, courseGroup, "7"))
                .GetProperty("protectedObserved").GetString());
            Assert.True(Cell(FindCommand(timeline, coursePage, courseGroup, "8")).GetProperty("matched").GetBoolean());
            JsonElement cleared = Cell(FindCommand(timeline, coursePage, courseGroup, "10"));
            Assert.Equal("", cleared.GetProperty("protectedObserved").GetString());
            Assert.True(cleared.GetProperty("matched").GetBoolean());

            AssertPublished(runnerCase, environment, executionId, activationId, "Failed");
        }

        //◆ Scope:        The real runner, browser and record for the live disabled state of native, fieldset and
        //◆               ARIA-disabled controls, across one scripted enable.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Wait for visibility before and after the enable, and expire a Neutral state wait before it.
        //◇   Because:    Visibility passes either way, so it cannot tell the states apart. The expired wait shows the
        //◇               state wait does not settle while the control stays disabled.
        [Fact]
        public void StockRunner_ReadsTheLiveDisabledState_WhereVisibilityAndTheAttributeCannotTellIt()
        {
            var runnerCase = new StockRunnerCase();
            string page = WriteDisabledStatePage(runnerCase);
            const string coursePage = "DisabledState";
            const string courseGroup = "Session";

            SlimRun run = runnerCase.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "ds-attempt-1", "", "ds-invocation-1",
                    "ds-runner-1", "ds-script-1", "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "1", courseGroup,
                    "EstablishSession", page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "2", courseGroup,
                    "WaitCondition", "#submit\tVerification\tvisible/v1"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "3", courseGroup,
                    "VerifyProperty", "#submit\tdisabledState/v1\tEquals\ttrue"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "4", courseGroup,
                    "VerifyProperty", "#inFieldset\tdisabledState/v1\tEquals\ttrue"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "5", courseGroup,
                    "VerifyProperty", "#inAria\tdisabledState/v1\tEquals\ttrue"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "6", courseGroup,
                    "VerifyProperty", "#plain\tdisabledState/v1\tEquals\tfalse"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "7", courseGroup,
                    "VerifyProperty", "#plain\tdisabledState/v1\tNotEquals\ttrue"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "8", courseGroup,
                    "VerifyProperty", "#submit\tdisabled\tEquals\t"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "9", courseGroup,
                    "SetOperationTimeout", "\t300"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "10", courseGroup,
                    "WaitCondition", "#submit\tNeutral\tdisabled_state_equals/v1\tfalse"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "11", courseGroup,
                    "ResetOperationTimeout", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "12", courseGroup,
                    "ActivateTarget", "#arm"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "13", courseGroup,
                    "WaitCondition", "#submit\tVerification\tdisabled_state_equals/v1\tfalse"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "14", courseGroup,
                    "WaitCondition", "#submit\tVerification\tvisible/v1"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "15", courseGroup,
                    "VerifyProperty", "#submit\tdisabledState/v1\tEquals\ttrue"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "16", courseGroup,
                    "VerifyProperty", "#submit\tdisabledState/v1\tEquals\tfalse"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "17", courseGroup,
                    "VerifyProperty", "#absent\tdisabledState/v1\tNotEquals\ttrue"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "18", courseGroup,
                    "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(22, run.Answers.Length);
            for (int at = 2; at <= 19; at++)
                if (at == 11) Assert.StartsWith("Neutral: ", run.Answers[at]);
                else if (at == 16) Assert.Equal("FailedContinue: verification did not match: expected \"true\", observed \"false\"",
                    Thrown(run.Answers[at]));
                else if (at == 18) Assert.StartsWith("FailedContinue: ", Thrown(run.Answers[at]));
                else Assert.Equal(PassedRow, run.Answers[at]);
            Assert.Equal("Released: Failed", run.Answers[20]);
            Assert.Equal(Void, run.Answers[21]);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
            string executionId, activationId;
            Locate(runnerCase, environment, "ds-runner-1", "ds-script-1", "ds-attempt-1",
                out executionId, out activationId);
            FinalWait(runnerCase, environment, "disabled-state", executionId, activationId);
            List<JsonElement> timeline = ReadTimeline(runnerCase, environment, executionId, activationId);

            JsonElement native = FindCommand(timeline, coursePage, courseGroup, "3");
            JsonElement nativeMeaning = native.GetProperty("admission").GetProperty("meaning");
            Assert.Equal("DisabledState", nativeMeaning.GetProperty("readSelection").GetProperty("kind").GetString());
            Assert.Equal(JsonValueKind.Null,
                nativeMeaning.GetProperty("readSelection").GetProperty("attributeName").ValueKind);
            Assert.True(nativeMeaning.GetProperty("singleObservation").GetBoolean());
            foreach (string id in new[] { "3", "4", "5", "6", "7", "16" })
            {
                JsonElement read = FindCommand(timeline, coursePage, courseGroup, id);
                Assert.Equal("Succeeded", read.GetProperty("result").GetProperty("kind").GetString());
                JsonElement cell = Cell(read);
                Assert.Equal("disabledState", cell.GetProperty("column").GetString());
                Assert.Equal(id == "6" || id == "7" || id == "16" ? "false" : "true",
                    cell.GetProperty("protectedObserved").GetString());
                Assert.True(cell.GetProperty("matched").GetBoolean());
            }
            Assert.True(FindCommand(timeline, coursePage, courseGroup, "7").GetProperty("admission")
                .GetProperty("meaning").GetProperty("negated").GetBoolean());

            JsonElement attribute = Cell(FindCommand(timeline, coursePage, courseGroup, "8"));
            Assert.Equal("disabled", attribute.GetProperty("column").GetString());
            Assert.Equal("", attribute.GetProperty("protectedObserved").GetString());

            JsonElement before = FindCommand(timeline, coursePage, courseGroup, "10");
            Assert.Equal("Neutral", before.GetProperty("admission").GetProperty("classification").GetString());
            Assert.Equal("WaitExpired", before.GetProperty("result").GetProperty("kind").GetString());
            Assert.Equal("None", before.GetProperty("uncertainty").GetString());

            JsonElement enabled = FindCommand(timeline, coursePage, courseGroup, "13");
            Assert.Equal("Succeeded", enabled.GetProperty("result").GetProperty("kind").GetString());
            Assert.Equal("false", Cell(enabled).GetProperty("protectedObserved").GetString());
            foreach (string id in new[] { "2", "14" })
                Assert.Equal("Succeeded", FindCommand(timeline, coursePage, courseGroup, id)
                    .GetProperty("result").GetProperty("kind").GetString());

            JsonElement stale = FindCommand(timeline, coursePage, courseGroup, "15");
            Assert.Equal("Failed", stale.GetProperty("result").GetProperty("kind").GetString());
            Assert.Equal("None", stale.GetProperty("uncertainty").GetString());
            JsonElement staleCell = Cell(stale);
            Assert.Equal("false", staleCell.GetProperty("protectedObserved").GetString());
            Assert.Equal("true", staleCell.GetProperty("protectedExpected").GetString());
            Assert.False(staleCell.GetProperty("matched").GetBoolean());

            JsonElement missing = FindCommand(timeline, coursePage, courseGroup, "17");
            Assert.Equal("Failed", missing.GetProperty("result").GetProperty("kind").GetString());
            Assert.Equal("None", missing.GetProperty("uncertainty").GetString());
            JsonElement missingDetail = missing.GetProperty("result").GetProperty("observations")
                .GetProperty("details")[0];
            Assert.Equal("target-missing", missingDetail.GetProperty("stage").GetString());
            Assert.Equal("Absent", missingDetail.GetProperty("observation").GetString());
            Assert.Equal(0, missingDetail.GetProperty("cells").GetArrayLength());

            AssertPublished(runnerCase, environment, executionId, activationId, "Failed");
        }

        //◆ Scope:        The real runner, browser and record for a row keyed by one named element in its key cell,
        //◆               beside the whole-cell key over the same table.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Put a longer lookalike name first with a conflicting result, and give a duplicated name a
        //◇               passing first row.
        //◇   Because:    A substring or first-match read would then pass the wrong-value and duplicate rows.
        [Fact]
        public void StockRunner_ReadsTheRowWhoseKeyCellHoldsTheNamedElement_AndCannotPassOnALookalikeOrADuplicate()
        {
            var runnerCase = new StockRunnerCase();
            string page = WriteKeyElementPage(runnerCase);
            const string coursePage = "KeyElement";
            const string courseGroup = "Session";
            const string ada = "text=\"Ada Lovelace\"";

            SlimRun run = runnerCase.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "ke-attempt-1", "", "ke-invocation-1",
                    "ke-runner-1", "ke-script-1", "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "1", courseGroup,
                    "EstablishSession", page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "2", courseGroup,
                    "WaitCondition", "#pay\tVerification\tvisible/v1"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "3", courseGroup,
                    "VerifyCollectionByKeyElement", "#pay\tEmployee\t" + ada + "\tResult\tApproved\tHours\t40"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "4", courseGroup,
                    "VerifyCollection", "#pay\tEmployee\tAda Lovelace EMP-1\tResult\tApproved"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "5", courseGroup,
                    "SetOperationTimeout", "\t300"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "6", courseGroup,
                    "VerifyCollectionByKeyElement", "#pay\tEmployee\t" + ada + "\tResult\tRejected"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "7", courseGroup,
                    "VerifyCollectionByKeyElement", "#pay\tEmployee\ttext=\"Grace Hopper\"\tResult\tApproved"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "8", courseGroup,
                    "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(12, run.Answers.Length);
            for (int at = 2; at <= 9; at++)
                if (at == 7 || at == 8) Assert.StartsWith("FailedContinue: ", Thrown(run.Answers[at]));
                else Assert.Equal(PassedRow, run.Answers[at]);
            Assert.Equal("Released: Failed", run.Answers[10]);
            Assert.Equal(Void, run.Answers[11]);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
            string executionId, activationId;
            Locate(runnerCase, environment, "ke-runner-1", "ke-script-1", "ke-attempt-1",
                out executionId, out activationId);
            FinalWait(runnerCase, environment, "key-element", executionId, activationId);
            List<JsonElement> timeline = ReadTimeline(runnerCase, environment, executionId, activationId);

            JsonElement named = FindCommand(timeline, coursePage, courseGroup, "3");
            JsonElement namedSelection = named.GetProperty("admission").GetProperty("meaning")
                .GetProperty("readSelection");
            Assert.Equal("TableRow", namedSelection.GetProperty("kind").GetString());
            Assert.Equal("Employee", namedSelection.GetProperty("keyColumn").GetString());
            Assert.Equal(JsonValueKind.Null, namedSelection.GetProperty("rowKey").ValueKind);
            Assert.Equal(ada, namedSelection.GetProperty("keyElement").GetString());
            Assert.Equal("Succeeded", named.GetProperty("result").GetProperty("kind").GetString());
            Assert.Equal("None", named.GetProperty("uncertainty").GetString());
            JsonElement namedDetails = named.GetProperty("result").GetProperty("observations").GetProperty("details");
            Assert.Equal(1, namedDetails.GetArrayLength());
            Assert.Equal(ada, namedDetails[0].GetProperty("identity").GetString());
            JsonElement namedCells = namedDetails[0].GetProperty("cells");
            Assert.Equal(2, namedCells.GetArrayLength());
            Assert.Equal("Result", namedCells[0].GetProperty("column").GetString());
            Assert.Equal("Approved", namedCells[0].GetProperty("protectedObserved").GetString());
            Assert.True(namedCells[0].GetProperty("matched").GetBoolean());
            Assert.Equal("Hours", namedCells[1].GetProperty("column").GetString());
            Assert.Equal("40", namedCells[1].GetProperty("protectedObserved").GetString());
            Assert.True(namedCells[1].GetProperty("matched").GetBoolean());

            JsonElement whole = FindCommand(timeline, coursePage, courseGroup, "4");
            JsonElement wholeSelection = whole.GetProperty("admission").GetProperty("meaning")
                .GetProperty("readSelection");
            Assert.Equal("Ada Lovelace EMP-1", wholeSelection.GetProperty("rowKey").GetString());
            Assert.Equal(JsonValueKind.Null, wholeSelection.GetProperty("keyElement").ValueKind);
            Assert.Equal("Succeeded", whole.GetProperty("result").GetProperty("kind").GetString());

            JsonElement wrong = FindCommand(timeline, coursePage, courseGroup, "6");
            Assert.Equal("Failed", wrong.GetProperty("result").GetProperty("kind").GetString());
            Assert.Equal("None", wrong.GetProperty("uncertainty").GetString());
            JsonElement wrongCell = Cell(wrong);
            Assert.Equal("Approved", wrongCell.GetProperty("protectedObserved").GetString());
            Assert.Equal("Rejected", wrongCell.GetProperty("protectedExpected").GetString());
            Assert.False(wrongCell.GetProperty("matched").GetBoolean());

            JsonElement twice = FindCommand(timeline, coursePage, courseGroup, "7");
            Assert.Equal("Failed", twice.GetProperty("result").GetProperty("kind").GetString());
            Assert.Equal("None", twice.GetProperty("uncertainty").GetString());
            JsonElement twiceDetails = twice.GetProperty("result").GetProperty("observations").GetProperty("details");
            Assert.Equal(1, twiceDetails.GetArrayLength());
            Assert.Equal("row-duplicate", twiceDetails[0].GetProperty("stage").GetString());
            Assert.Equal(0, twiceDetails[0].GetProperty("cells").GetArrayLength());

            AssertPublished(runnerCase, environment, executionId, activationId, "Failed");
        }

        //◆ Scope:        The real runner, browser and record for both authored count forms over a plain named table
        //◆               with a header group and one body row.
        [Fact]
        public void StockRunner_CountsTheOneBodyRowOfANamedTable_ThroughBothAuthoredSelectorForms()
        {
            var runnerCase = new StockRunnerCase();
            string page = WriteCountPage(runnerCase);
            const string coursePage = "CountForms";
            const string courseGroup = "Session";
            const string table = "role=table[name=\"Overview Grid\" s]";

            SlimRun run = runnerCase.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "cf-attempt-1", "", "cf-invocation-1",
                    "cf-runner-1", "cf-script-1", "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "1", courseGroup,
                    "EstablishSession", page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "2", courseGroup,
                    "WaitCondition", table + "\tVerification\tvisible/v1"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "3", courseGroup,
                    "VerifyProperty", table + " >> tbody\tchildElementCount\tEquals\t1"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "4", courseGroup,
                    "VerifyProperty", table + " >> role=rowgroup >> nth=1\tchildElementCount\tEquals\t1"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "5", courseGroup,
                    "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(9, run.Answers.Length);
            for (int at = 2; at <= 6; at++) Assert.Equal(PassedRow, run.Answers[at]);
            Assert.Contains(run.Answers[7], new[] { "Released: Succeeded", "Released: outcome unknown" });
            Assert.Equal(Void, run.Answers[8]);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
            string executionId, activationId;
            Locate(runnerCase, environment, "cf-runner-1", "cf-script-1", "cf-attempt-1",
                out executionId, out activationId);
            FinalWait(runnerCase, environment, "count-forms", executionId, activationId);
            List<JsonElement> timeline = ReadTimeline(runnerCase, environment, executionId, activationId);
            foreach (string id in new[] { "3", "4" })
            {
                JsonElement read = FindCommand(timeline, coursePage, courseGroup, id);
                Assert.Equal("Succeeded", read.GetProperty("result").GetProperty("kind").GetString());
                JsonElement cell = Cell(read);
                Assert.Equal("childElementCount", cell.GetProperty("column").GetString());
                Assert.Equal("1", cell.GetProperty("protectedObserved").GetString());
                Assert.True(cell.GetProperty("matched").GetBoolean());
            }

            AssertPublished(runnerCase, environment, executionId, activationId);
        }

        //◆ Scope:        The real runner, browser and record for the match-count alias and its wait over rows a
        //◆               click adds later.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Count an absent target, then wait for the two rows a click adds 300 ms later.
        //◇   Because:    Zero is a count rather than a missing target, and the wait must settle on the awaited count,
        //◇               not on its first read.
        [Fact]
        public void StockRunner_CountsMatchesWithZeroForNone_AndWaitsUntilTheAwaitedCountIsReached()
        {
            var runnerCase = new StockRunnerCase();
            string page = WriteMatchCountPage(runnerCase);
            const string coursePage = "MatchCount";
            const string courseGroup = "Session";

            SlimRun run = runnerCase.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "mc-attempt-1", "", "mc-invocation-1",
                    "mc-runner-1", "mc-script-1", "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "1", courseGroup,
                    "EstablishSession", page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "2", courseGroup,
                    "VerifyProperty", "#absent\tmatchCount/v1\tEquals\t0"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "3", courseGroup,
                    "VerifyProperty", "#rows tr\tmatchCount/v1\tEquals\t0"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "4", courseGroup,
                    "ActivateTarget", "#fill"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "5", courseGroup,
                    "WaitCondition", "#rows tr\tVerification\tmatch_count_equals/v1\t2"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "6", courseGroup,
                    "VerifyProperty", "#rows tr\tmatchCount/v1\tEquals\t10"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "7", courseGroup,
                    "VerifyProperty", "#rows tr\tmatchCount/v1\tNotEquals\t0"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "8", courseGroup,
                    "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(12, run.Answers.Length);
            for (int at = 2; at <= 9; at++)
                if (at == 7) Assert.Equal("FailedContinue: verification did not match: expected \"10\", observed \"2\"",
                    Thrown(run.Answers[at]));
                else Assert.Equal(PassedRow, run.Answers[at]);
            Assert.Equal("Released: Failed", run.Answers[10]);
            Assert.Equal(Void, run.Answers[11]);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
            string executionId, activationId;
            Locate(runnerCase, environment, "mc-runner-1", "mc-script-1", "mc-attempt-1",
                out executionId, out activationId);
            FinalWait(runnerCase, environment, "match-count", executionId, activationId);
            List<JsonElement> timeline = ReadTimeline(runnerCase, environment, executionId, activationId);

            JsonElement none = FindCommand(timeline, coursePage, courseGroup, "2");
            JsonElement noneMeaning = none.GetProperty("admission").GetProperty("meaning");
            Assert.Equal("SelectorMatchCount", noneMeaning.GetProperty("readSelection").GetProperty("kind").GetString());
            Assert.Equal(JsonValueKind.Null,
                noneMeaning.GetProperty("readSelection").GetProperty("attributeName").ValueKind);
            Assert.True(noneMeaning.GetProperty("singleObservation").GetBoolean());
            foreach (string id in new[] { "2", "3", "5", "7" })
            {
                JsonElement read = FindCommand(timeline, coursePage, courseGroup, id);
                Assert.Equal("Succeeded", read.GetProperty("result").GetProperty("kind").GetString());
                JsonElement cell = Cell(read);
                Assert.Equal("selectorMatchCount", cell.GetProperty("column").GetString());
                Assert.Equal(id == "5" || id == "7" ? "2" : "0", cell.GetProperty("protectedObserved").GetString());
                Assert.True(cell.GetProperty("matched").GetBoolean());
            }
            Assert.True(FindCommand(timeline, coursePage, courseGroup, "7").GetProperty("admission")
                .GetProperty("meaning").GetProperty("negated").GetBoolean());
            Assert.Equal("Verification", FindCommand(timeline, coursePage, courseGroup, "5").GetProperty("admission")
                .GetProperty("meaning").GetProperty("waitIntent").GetString());

            AssertPublished(runnerCase, environment, executionId, activationId, "Failed");
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     Pinned Slim reflection exception rendering.
        //◇   Fact:       The wrapped ArgumentException's type and message are present after the exception marker,
        //◇               ending before the stack's first line break.
        private static string Thrown(string answer)
        {
            const string Marker = "System.ArgumentException: ";
            int at = answer != null && answer.StartsWith(SlimException, StringComparison.Ordinal)
                ? answer.IndexOf(Marker, StringComparison.Ordinal) : -1;
            if (at < 0) return null;
            string text = answer.Substring(at + Marker.Length);
            int end = text.IndexOf("\r\n", StringComparison.Ordinal);
            return end < 0 ? text : text.Substring(0, end);
        }

        private static JsonElement Cell(JsonElement command)
        {
            JsonElement details = command.GetProperty("result").GetProperty("observations")
                .GetProperty("details");
            Assert.Equal(1, details.GetArrayLength());
            JsonElement cells = details[0].GetProperty("cells");
            Assert.Equal(1, cells.GetArrayLength());
            return cells[0];
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     The local text-probe page.
        //◇   Fact:       OT-2 occurs only in the descendant input. Another input holds the value to replace.
        private static string WriteTextProbePage(StockRunnerCase runnerCase)
        {
            string path = runnerCase.NewFile("browser-text-probe.html");
            File.WriteAllText(path,
                "<!doctype html><html><head><meta charset=\"utf-8\"><title>Mega text probe</title></head><body>"
                + "<div class=\"probe\">REGULAR   hours<input value=\"OT-2\"></div>"
                + "<div class=\"probe\" hidden>REGULAR hours</div>"
                + "<input id=\"entry\" value=\"seed\">"
                + "</body></html>",
                new UTF8Encoding(false));
            return new Uri(path).AbsoluteUri;
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     The local disabled-state page.
        //◇   Fact:       Only #submit carries the disabled attribute. The fieldset and ARIA controls carry none, #plain
        //◇               is enabled, and #arm enables #submit 300 ms after its click.
        private static string WriteDisabledStatePage(StockRunnerCase runnerCase)
        {
            string path = runnerCase.NewFile("browser-disabled-state.html");
            File.WriteAllText(path,
                "<!doctype html><html><head><meta charset=\"utf-8\"><title>Mega disabled state</title></head><body>"
                + "<button id=\"submit\" disabled>Submit</button>"
                + "<button id=\"arm\" onclick=\"setTimeout(() => document.querySelector('#submit').disabled = false,"
                + " 300)\">Arm</button>"
                + "<fieldset disabled><legend>Pay</legend><button id=\"inFieldset\">Inner</button></fieldset>"
                + "<div aria-disabled=\"true\"><button id=\"inAria\">Aria</button></div>"
                + "<button id=\"plain\">Plain</button>"
                + "</body></html>",
                new UTF8Encoding(false));
            return new Uri(path).AbsoluteUri;
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     The local key-element page.
        //◇   Fact:       Each Employee cell holds a name element and a separate suffix. The lookalike name comes first
        //◇               and is rejected; Grace Hopper names two rows, the first approved. Result precedes Employee.
        private static string WriteKeyElementPage(StockRunnerCase runnerCase)
        {
            string path = runnerCase.NewFile("browser-key-element.html");
            File.WriteAllText(path,
                "<!doctype html><html><head><meta charset=\"utf-8\"><title>Mega key element</title></head><body>"
                + "<table id=\"pay\"><thead><tr><th>Result</th><th>Employee</th><th>Hours</th></tr></thead><tbody>"
                + "<tr><td>Rejected</td><td><span>Ada Lovelace Jr</span> <span>EMP-2</span></td><td>38</td></tr>"
                + "<tr><td>Approved</td><td><span>Ada Lovelace</span> <span>EMP-1</span></td><td>40</td></tr>"
                + "<tr><td>Approved</td><td><span>Grace Hopper</span> <span>EMP-3</span></td><td>20</td></tr>"
                + "<tr><td>Pending</td><td><span>Grace Hopper</span> <span>EMP-4</span></td><td>21</td></tr>"
                + "</tbody></table>"
                + "</body></html>",
                new UTF8Encoding(false));
            return new Uri(path).AbsoluteUri;
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     The local count page.
        //◇   Fact:       The table named Overview Grid has one header group and one body with exactly one row.
        private static string WriteCountPage(StockRunnerCase runnerCase)
        {
            string path = runnerCase.NewFile("browser-count-forms.html");
            File.WriteAllText(path,
                "<!doctype html><html><head><meta charset=\"utf-8\"><title>Mega count forms</title></head><body>"
                + "<table aria-label=\"Overview Grid\"><thead><tr><th>Pay run</th></tr></thead>"
                + "<tbody><tr><td>Run 1</td></tr></tbody></table>"
                + "</body></html>",
                new UTF8Encoding(false));
            return new Uri(path).AbsoluteUri;
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     The local match-count page.
        //◇   Fact:       #rows starts empty, nothing matches #absent, and #fill adds two rows 300 ms after its click.
        private static string WriteMatchCountPage(StockRunnerCase runnerCase)
        {
            string path = runnerCase.NewFile("browser-match-count.html");
            File.WriteAllText(path,
                "<!doctype html><html><head><meta charset=\"utf-8\"><title>Mega match count</title></head><body>"
                + "<table><tbody id=\"rows\"></tbody></table>"
                + "<button id=\"fill\" onclick=\"setTimeout(() => document.getElementById('rows')"
                + ".insertAdjacentHTML('beforeend', '<tr><td>a</td></tr><tr><td>b</td></tr>'), 300)\">Fill</button>"
                + "</body></html>",
                new UTF8Encoding(false));
            return new Uri(path).AbsoluteUri;
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     The authored local roster page.
        //◇   Fact:       The three stable row values and permanently hidden target are literal expectations independent
        //◇               of the browser read.
        private static string WritePage(StockRunnerCase runnerCase)
        {
            string path = runnerCase.NewFile("browser-read-selection.html");
            File.WriteAllText(path,
                "<!doctype html><html><head><meta charset=\"utf-8\"><title>Mega browser read</title></head><body>"
                + "<div id=\"status\">Ready</div>"
                + "<div id=\"neverVisible\" style=\"display:none\">hidden</div>"
                + "<div id='transient' hidden>Temporary</div><div id='gone' hidden>Removed from view</div>"
                + "<button id='show' onclick=\"setTimeout(() => document.querySelector('#transient').hidden=false,300)\">Show</button>"
                + "<button id='hide' onclick=\"setTimeout(() => {const item=document.querySelector('#transient');"
                + "item.hidden=true;document.querySelector('#gone').hidden=false;},300)\">Hide</button>"
                + "<table id=\"roster\">"
                + "<thead><tr><th>id</th><th>name</th><th>score</th></tr></thead><tbody>"
                + "<tr><td>r1</td><td>Ada Lovelace</td><td>92</td></tr>"
                + "<tr><td>r2</td><td>Grace Hopper</td><td>88</td></tr>"
                + "<tr><td>r3</td><td>Linus Torvalds</td><td>77</td></tr>"
                + "</tbody></table>"
                + "</body></html>",
                new UTF8Encoding(false));
            return new Uri(path).AbsoluteUri;
        }


        private static void Locate(StockRunnerCase runnerCase, Dictionary<string, string> environment,
            string runId, string scriptId, string attemptId, out string executionId, out string activationId)
        {
            CommandRun locate = runnerCase.Command(environment, "--mega-review", "locate", "--run", runId,
                "--test", scriptId, "--attempt", attemptId, "--format", "json");
            Assert.True(locate.Launch.NormalCompletion && locate.Launch.SingleProcess, locate.Describe());
            Assert.Equal(0, locate.Launch.ExitCode);
            string foundExecution = null, foundActivation = null;
            using (JsonDocument document = JsonDocument.Parse(locate.Output))
            {
                JsonElement items = document.RootElement.GetProperty("answer").GetProperty("items");
                Assert.Equal(1, items.GetArrayLength());
                foreach (JsonElement item in items.EnumerateArray())
                {
                    JsonElement binding = item.GetProperty("binding");
                    foundExecution = binding.GetProperty("executionId").GetString();
                    foundActivation = binding.GetProperty("activationId").GetString();
                }
            }
            Assert.False(string.IsNullOrEmpty(foundExecution));
            Assert.False(string.IsNullOrEmpty(foundActivation));
            executionId = foundExecution;
            activationId = foundActivation;
        }

        //◆ Scope:        Final-wait exit 0 over the exact binding before review, establishing accepted source and
        //◆               verified local review.
        private static void FinalWait(StockRunnerCase runnerCase, Dictionary<string, string> environment,
            string label, string executionId, string activationId)
        {
            string report = runnerCase.NewFile(label + "-final-wait-report.txt");
            CommandRun finalWait = runnerCase.Command(environment, "--mega-final-wait", "--report-file", report,
                "--execution", executionId, activationId, "--timeout-seconds", "20", "--poll-ms", "500");
            Assert.True(finalWait.Launch.NormalCompletion && finalWait.Launch.SingleProcess, finalWait.Describe());
            Assert.Equal(0, finalWait.Launch.ExitCode);
            Assert.True(File.Exists(report), "the final-wait report was never written");
        }

        //◆ Scope:        Follow the actual cursor over one fixed source. Partial/None can return established rows
        //◆               beside unknown groups.
        private static List<JsonElement> ReadTimeline(StockRunnerCase runnerCase,
            Dictionary<string, string> environment, string executionId, string activationId)
        {
            var timeline = new List<JsonElement>();
            string after = null;
            string boundKey = null;
            int page = 0;
            do
            {
                page++;
                Assert.True(page <= 40, "rows pagination did not reach a complete page within 40 requests");
                var arguments = new List<string> { "--mega-review", "rows", "--execution", executionId,
                    "--activation", activationId, "--format", "json", "--max-items", "5",
                    "--max-bytes", "1048576" };
                if (after != null) { arguments.Add("--after"); arguments.Add(after); }
                CommandRun run = runnerCase.Command(environment, arguments.ToArray());
                Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                Assert.Equal(0, run.Launch.ExitCode);
                using (JsonDocument document = JsonDocument.Parse(run.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    string status = answer.GetProperty("status").GetString();
                    Assert.True(status == "Found" || status == "Partial", "an unhealthy rows page: " + status);
                    Assert.Equal("None", answer.GetProperty("fault").GetString());
                    string key = BoundSourceKey(answer.GetProperty("source"), executionId, activationId);
                    if (boundKey == null) boundKey = key;
                    else Assert.Equal(boundKey, key);
                    Assert.Equal("0", answer.GetProperty("unknownExcluded").GetString());
                    JsonElement timelineElement = answer.GetProperty("timeline");
                    if (timelineElement.ValueKind != JsonValueKind.Null)
                        foreach (JsonElement entry in timelineElement.EnumerateArray())
                            timeline.Add(entry.Clone());
                    JsonElement afterElement = answer.GetProperty("after");
                    after = afterElement.ValueKind == JsonValueKind.Null ? null : afterElement.GetString();
                }
            } while (after != null);
            Assert.True(page > 1, "pagination was never exercised: the whole timeline fit in one page");
            return timeline;
        }

        //◆ Scope:
        //◆   Covers:     One fixed bound source.
        //◆   Excludes:   The independently advancing operationalCommands tail.
        private static string BoundSourceKey(JsonElement source, string executionId, string activationId)
        {
            JsonElement commands = source.GetProperty("commands");
            JsonElement binding = commands.GetProperty("binding");
            Assert.Equal(executionId, binding.GetProperty("executionId").GetString());
            Assert.Equal(activationId, binding.GetProperty("activationId").GetString());
            JsonElement evidence = source.GetProperty("evidence");
            return PrefixKey(commands) + "|final:" + source.GetProperty("final").GetBoolean()
                + "|evidence:" + (evidence.ValueKind == JsonValueKind.Null ? "null" : PrefixKey(evidence));
        }

        private static string PrefixKey(JsonElement prefix)
        {
            return prefix.GetProperty("sourceId").GetString() + "/" + prefix.GetProperty("end").GetString()
                + "/" + prefix.GetProperty("lastSequence").GetString() + "/"
                + prefix.GetProperty("chainDigest").GetString();
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Match a settled Result by the exact authored page, group and row-derived AuthoredId.
        //◇   Because:    A generated identity or earlier admission is not that observation.
        private static JsonElement FindCommand(List<JsonElement> timeline, string page, string group,
            string authoredId)
        {
            foreach (JsonElement entry in timeline)
            {
                JsonElement command;
                if (!entry.TryGetProperty("command", out command) || command.ValueKind == JsonValueKind.Null)
                    continue;
                JsonElement meaning = command.GetProperty("admission").GetProperty("meaning");
                if (meaning.GetProperty("page").GetString() != page
                    || meaning.GetProperty("group").GetString() != group
                    || meaning.GetProperty("authoredId").GetString() != authoredId) continue;
                JsonElement result;
                if (command.TryGetProperty("result", out result) && result.ValueKind != JsonValueKind.Null)
                    return command;
            }
            Assert.True(false, "no settled command row named page " + page + " group " + group
                + " authoredId " + authoredId);
            return default(JsonElement);
        }

        //◆ Scope:
        //◆   Covers:     Readiness and verified local publication for this binding under the selected profile,
        //◆               independent of the real failed command's terminal verdict.
        //◆   Excludes:   Any expected MP4 or still under a policy with no such obligations.
        private static void AssertPublished(StockRunnerCase runnerCase, Dictionary<string, string> environment,
            string executionId, string activationId, string outcome = "Succeeded")
        {
            CommandRun overview = runnerCase.Command(environment, "--mega-review", "overview", "--execution",
                executionId, "--activation", activationId, "--format", "json");
            Assert.True(overview.Launch.NormalCompletion && overview.Launch.SingleProcess, overview.Describe());
            Assert.Equal(0, overview.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(overview.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Found", answer.GetProperty("status").GetString());
                Assert.Equal("Published", answer.GetProperty("readiness").GetProperty("kind").GetString());
                JsonElement overviewBody = answer.GetProperty("overview");
                Assert.Equal(outcome, overviewBody.GetProperty("terminal").GetProperty("outcome").GetString());
                JsonElement local = overviewBody.GetProperty("localPublication");
                Assert.NotEqual(JsonValueKind.Null, local.ValueKind);
                Assert.Equal("Verified", local.GetProperty("standing").GetString());
                JsonElement binding = local.GetProperty("commands").GetProperty("binding");
                Assert.Equal(executionId, binding.GetProperty("executionId").GetString());
                Assert.Equal(activationId, binding.GetProperty("activationId").GetString());
            }
        }
    }
}
