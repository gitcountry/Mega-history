//◆ Scope: Checks stock-runner browser reads, patterns, table meaning and Neutral wait expiry.
//◆ Best-known arts: real-path acceptance testing; independent expected values and reached-phase witnesses.
//◇ Minimal sufficiency: One local page needs no external application-server dependency.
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
        public void StockRunner_UsesTheLiteralCompanyIdAndTheGridPageIdForABlankIdentifier()
        {
            var fixture = new StockRunnerCase();
            string page = fixture.NewFile("company-identifiers.html");
            File.WriteAllText(page, "<!doctype html><div id='clicked'>none</div>"
                + "<button id='raw/save' onclick=\"document.querySelector('#clicked').textContent='literal'\">Save</button>"
                + "<button id='*raw/save-Button-save' onclick=\"document.querySelector('#clicked').textContent='decoy'\">Wrong</button>"
                + "<table id='PayrollGrid'><tbody><tr><td>Payroll</td></tr></tbody></table>",
                new UTF8Encoding(false));
            SlimRun run = fixture.Run(
                StockRunnerCase.Step("make", "chromenogui", "company-identifiers"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "CompanyIdentifiers", "1", "Session",
                    "EstablishSession", new Uri(page).AbsoluteUri),
                StockRunnerCase.Step("call", "HWidgetClickOnElementIdentifiedBy", "*raw/save", "Button", "save"),
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#clicked", "textContent"),
                StockRunnerCase.Step("call", "HWidgetElementIsDisplayingByIdentifiers", "PayrollGrid", "Grid", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());
            Assert.Equal(7, run.Answers.Length);
            Assert.Equal(PassedRow, run.Answers[1]);
            Assert.Equal(Void, run.Answers[2]);
            Assert.Equal("literal", run.Answers[3]);
            Assert.Equal("true", run.Answers[4], ignoreCase: true);
            Assert.Equal("Released: Succeeded", run.Answers[5]);
            Assert.Equal(Void, run.Answers[6]);
        }

        [Fact]
        public void StockRunner_RequiresAUniqueReadyGridBeforeItsRowCountCanPass()
        {
            var fixture = new StockRunnerCase();
            string page = fixture.NewFile("ready-grid-count.html");
            File.WriteAllText(page, "<!doctype html><table id='Empty-Grid-Rows'><tbody></tbody></table>"
                + "<table id='Rows-Grid-Data'><tbody><tr class='placeholder'><td></td></tr>"
                + "<tr><td><table><tbody><tr><td>nested</td></tr></tbody></table></td></tr>"
                + "<tr><td>second</td></tr></tbody></table>"
                + "<table id='Loading-Grid-Rows'><tbody><tr class='placeholder'><td class='loading-cell'>Wait</td></tr></tbody></table>"
                + "<table id='Tie-Grid-Rows'><tbody></tbody></table><table data-testid='Tie-Grid-Rows'><tbody></tbody></table>"
                + "<button id='prepare' onclick=\"setTimeout(()=>document.querySelector('#marker').remove(),1200)\">Load</button>"
                + "<table id='Later-Grid-Rows'><tbody><tr id='marker' class='placeholder'><td class='loading-cell'>Wait</td></tr>"
                + "<tr><td>one</td></tr></tbody></table>", new UTF8Encoding(false));
            const string count = "HWidgetGridRowCountIs";
            SlimRun run = fixture.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "grid-attempt", "", "grid-invocation",
                    "grid-runner", "grid-script", "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "GridCount", "1", "Session",
                    "EstablishSession", new Uri(page).AbsoluteUri),
                StockRunnerCase.Step("call", "HSetPollingTimeout", "0"),
                StockRunnerCase.Step("call", count, "Empty", "Rows", "0"),
                StockRunnerCase.Step("call", count, "Rows", "Data", "2"),
                StockRunnerCase.Step("call", count, "Rows", "Data", "3"),
                StockRunnerCase.Step("call", count, "Missing", "Rows", "0"),
                StockRunnerCase.Step("call", count, "Loading", "Rows", "0"),
                StockRunnerCase.Step("call", count, "Tie", "Rows", "0"),
                StockRunnerCase.Step("call", "HSetPollingTimeout", "3"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "GridCount", "2", "Session",
                    "ActivateTarget", "#prepare"),
                StockRunnerCase.Step("call", count, "Later", "Rows", "1"),
                StockRunnerCase.Step("call", "HSetPollingTimeout", "0"),
                StockRunnerCase.Step("call", "HResetPollingTimeout"),
                StockRunnerCase.Step("call", count, "Later", "Rows", "1"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());
            Assert.Equal(18, run.Answers.Length);
            Assert.Equal(PassedRow, run.Answers[2]);
            Assert.Equal("true", run.Answers[4], ignoreCase: true);
            Assert.Equal("true", run.Answers[5], ignoreCase: true);
            for (int at = 6; at <= 9; at++) Assert.Equal("false", run.Answers[at], ignoreCase: true);
            Assert.Equal(PassedRow, run.Answers[11]);
            Assert.Equal("true", run.Answers[12], ignoreCase: true);
            Assert.Equal(PassedRow, run.Answers[13]);
            Assert.Equal(PassedRow, run.Answers[14]);
            Assert.Equal("true", run.Answers[15], ignoreCase: true);
            Assert.Equal("Released: Failed", run.Answers[16]);
            Assert.Equal(Void, run.Answers[17]);

            Dictionary<string, string> environment = fixture.CompleteEnvironment();
            Locate(fixture, environment, "grid-runner", "grid-script", "grid-attempt",
                out string executionId, out string activationId);
            FinalWait(fixture, environment, "grid-count", executionId, activationId);
            var observed = new List<string>();
            var laterTimeouts = new List<string>();
            string resetSource = null;
            foreach (JsonElement entry in ReadTimeline(fixture, environment, executionId, activationId))
            {
                if (!entry.TryGetProperty("command", out JsonElement command) || command.ValueKind == JsonValueKind.Null
                    || command.GetProperty("result").ValueKind == JsonValueKind.Null) continue;
                JsonElement meaning = command.GetProperty("admission").GetProperty("meaning");
                JsonElement result = command.GetProperty("result");
                string commandName = meaning.GetProperty("originalCommand").GetString();
                if (commandName == "HResetPollingTimeout")
                {
                    Assert.Null(resetSource);
                    Assert.Equal("Succeeded", result.GetProperty("kind").GetString());
                    resetSource = meaning.GetProperty("authoredId").GetString();
                }
                if (commandName != count) continue;
                JsonElement fields = meaning.GetProperty("originalFields");
                JsonElement cell = Cell(command);
                Assert.Equal("selectorMatchCount", cell.GetProperty("column").GetString());
                bool later = fields[1].GetString() == "Later";
                Assert.Equal(!later, meaning.GetProperty("singleObservation").GetBoolean());
                if (later)
                {
                    if (laterTimeouts.Count == 0)
                        Assert.True(result.GetProperty("observations").GetProperty("polls").GetArrayLength() > 1);
                    else
                    {
                        Assert.NotNull(resetSource);
                        Assert.Equal(resetSource, meaning.GetProperty("timeoutSource").GetString());
                    }
                    laterTimeouts.Add(meaning.GetProperty("effectiveTimeoutTicks").GetString());
                }
                observed.Add(fields[1].GetString() + "/" + fields[3].GetString() + "/"
                    + result.GetProperty("kind").GetString() + "/" + cell.GetProperty("protectedObserved").GetString());
            }
            Assert.Equal(new[] { "Empty/0/Succeeded/1", "Rows/2/Succeeded/1", "Rows/3/Failed/0",
                "Missing/0/Failed/0", "Loading/0/Failed/0", "Tie/0/Failed/0", "Later/1/Succeeded/1",
                "Later/1/Succeeded/1" }, observed);
            Assert.Equal(new[] { "30000000", "100000000" }, laterTimeouts);
            AssertPublished(fixture, environment, executionId, activationId, "Failed");
        }

        [Fact]
        public void StockRunner_AnswersCompanyPresenceAndAbsenceFromTheObservedMatchCount()
        {
            var fixture = new StockRunnerCase();
            string page = fixture.NewFile("company-count.html");
            File.WriteAllText(page, "<!doctype html><div id='Roster-Row-present'>first</div>"
                + "<div data-testid='Roster-Row-present'>second</div>"
                + "<section hidden><div id='Roster-Row-hidden'>hidden by ancestor</div></section>",
                new UTF8Encoding(false));
            const string presence = "HWidgetElementIsDisplayingByIdentifiers";
            const string absence = "HWidgetElementIsNotDisplayingByIdentifiers";
            SlimRun run = fixture.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "count-attempt", "", "count-invocation",
                    "count-runner", "count-script", "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "CompanyCount", "1", "Verification",
                    "EstablishSession", new Uri(page).AbsoluteUri),
                StockRunnerCase.Step("call", presence, "Roster", "Row", "present"),
                StockRunnerCase.Step("call", absence, "Roster", "Row", "hidden"),
                StockRunnerCase.Step("call", "HSetPollingTimeout", "0"),
                StockRunnerCase.Step("call", absence, "Roster", "Row", "present"),
                StockRunnerCase.Step("call", "HSetPollingTimeout", "1"),
                StockRunnerCase.Step("call", presence, "Roster", "Row", "present"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());
            Assert.Equal(11, run.Answers.Length);
            Assert.Equal(PassedRow, run.Answers[2]);
            Assert.Equal("true", run.Answers[3], ignoreCase: true);
            Assert.Equal("true", run.Answers[4], ignoreCase: true);
            Assert.Equal(PassedRow, run.Answers[5]);
            Assert.Equal("false", run.Answers[6], ignoreCase: true);
            Assert.Equal(PassedRow, run.Answers[7]);
            Assert.Equal("true", run.Answers[8], ignoreCase: true);
            Assert.Equal("Released: Failed", run.Answers[9]);
            Assert.Equal(Void, run.Answers[10]);

            Dictionary<string, string> environment = fixture.CompleteEnvironment();
            Locate(fixture, environment, "count-runner", "count-script", "count-attempt",
                out string executionId, out string activationId);
            FinalWait(fixture, environment, "company-count", executionId, activationId);
            List<JsonElement> timeline = ReadTimeline(fixture, environment, executionId, activationId);
            var counts = new Dictionary<string, string> { ["hidden"] = "0", ["present"] = "2" };
            var settled = new List<string>();
            foreach (JsonElement entry in timeline)
            {
                if (!entry.TryGetProperty("command", out JsonElement command) || command.ValueKind == JsonValueKind.Null
                    || command.GetProperty("result").ValueKind == JsonValueKind.Null)
                    continue;
                JsonElement meaning = command.GetProperty("admission").GetProperty("meaning");
                string name = meaning.GetProperty("originalCommand").GetString();
                if (name != presence && name != absence) continue;
                string id = meaning.GetProperty("originalFields")[3].GetString();
                Assert.Equal(name == absence && id == "present", meaning.GetProperty("singleObservation").GetBoolean());
                Assert.Equal(name == presence, meaning.GetProperty("negated").GetBoolean());
                Assert.Equal(counts[id], Cell(command).GetProperty("protectedObserved").GetString());
                settled.Add(name + "/" + id + "/" + command.GetProperty("result").GetProperty("kind").GetString());
            }
            Assert.Equal(new[] { presence + "/present/Succeeded", absence + "/hidden/Succeeded",
                absence + "/present/Failed", presence + "/present/Succeeded" }, settled);
            AssertPublished(fixture, environment, executionId, activationId, "Failed");
        }

        [Fact]
        public void StockRunner_ThrowsForCompanyAbsenceBeforeSession_AndReleasesTheFailedExecution()
        {
            var fixture = new StockRunnerCase();
            SlimRun run = fixture.Run(
                StockRunnerCase.Step("make", "chromenogui", "company-absence-before-session"),
                StockRunnerCase.Step("call", "HWidgetElementIsNotDisplayingByIdentifiers", "Roster", "Row", "missing"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());
            Assert.Equal(4, run.Answers.Length);
            Assert.StartsWith(SlimException, run.Answers[1], StringComparison.Ordinal);
            Assert.Contains("Unestablished", run.Answers[1]);
            Assert.Equal("Released: Failed", run.Answers[2]);
            Assert.Equal(Void, run.Answers[3]);
        }

        [Fact]
        public void StockRunner_PollsCompanyAbsenceUntilThePreviouslyPresentWidgetIsGone()
        {
            var fixture = new StockRunnerCase();
            string page = fixture.NewFile("delayed-absence.html");
            File.WriteAllText(page, "<!doctype html><div id='Roster-Row-pending'>Pending</div>"
                + "<button id='remove' onclick=\"setTimeout(()=>document.querySelector('#Roster-Row-pending').remove(),1500)\">Remove</button>",
                new UTF8Encoding(false));
            const string absence = "HWidgetElementIsNotDisplayingByIdentifiers";
            SlimRun run = fixture.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "abs-attempt", "", "abs-invocation",
                    "abs-runner", "abs-script", "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "DelayedAbsence", "1", "Session",
                    "EstablishSession", new Uri(page).AbsoluteUri),
                StockRunnerCase.Step("call", "HSetPollingTimeout", "4"),
                StockRunnerCase.Step("call", "HWidgetElementIsDisplayingByIdentifiers", "Roster", "Row", "pending"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "DelayedAbsence", "2", "Session",
                    "ActivateTarget", "#remove"),
                StockRunnerCase.Step("call", absence, "Roster", "Row", "pending"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());
            Assert.Equal(9, run.Answers.Length);
            Assert.Equal(PassedRow, run.Answers[2]);
            Assert.Equal("true", run.Answers[4], ignoreCase: true);
            Assert.Equal(PassedRow, run.Answers[5]);
            Assert.Equal("true", run.Answers[6], ignoreCase: true);
            Assert.Equal("Released: Succeeded", run.Answers[7]);
            Assert.Equal(Void, run.Answers[8]);

            Dictionary<string, string> environment = fixture.CompleteEnvironment();
            Locate(fixture, environment, "abs-runner", "abs-script", "abs-attempt",
                out string executionId, out string activationId);
            FinalWait(fixture, environment, "delayed-absence", executionId, activationId);
            var settled = new List<JsonElement>();
            foreach (JsonElement entry in ReadTimeline(fixture, environment, executionId, activationId))
            {
                if (!entry.TryGetProperty("command", out JsonElement command) || command.ValueKind == JsonValueKind.Null
                    || command.GetProperty("result").ValueKind == JsonValueKind.Null) continue;
                JsonElement meaning = command.GetProperty("admission").GetProperty("meaning");
                if (meaning.GetProperty("originalCommand").GetString() != absence) continue;
                Assert.False(meaning.GetProperty("singleObservation").GetBoolean());
                settled.Add(command);
            }
            JsonElement verified = Assert.Single(settled);
            Assert.Equal("Succeeded", verified.GetProperty("result").GetProperty("kind").GetString());
            Assert.Equal("0", Cell(verified).GetProperty("protectedObserved").GetString());
            Assert.True(verified.GetProperty("result").GetProperty("observations").GetProperty("polls")
                .GetArrayLength() > 1);
            AssertPublished(fixture, environment, executionId, activationId);
        }

        [Fact]
        public void StockRunner_VerifiesCompanyTextAcrossEligibleBases_KeepingPatternShapedInputLiteral()
        {
            var fixture = new StockRunnerCase();
            string page = fixture.NewFile("company-text.html");
            File.WriteAllText(page, "<!doctype html><section data-testid='Roster-Row-name'><span>unrelated</span></section>"
                + "<section data-testid='Roster-Row-name'><input value=' ADA '><span>Hello   Ada!</span></section>"
                + "<section hidden data-testid='Roster-Row-name'><span>Hidden witness</span></section>"
                + "<section id='Roster-Row-pattern'><span>REGEX(^Ada$)</span></section>"
                + "<section id='Roster-Row-quote'><span>Ada's &quot;team&quot;</span></section>",
                new UTF8Encoding(false));
            const string full = "HWidgetElementIsDisplayingTextByIdentifiers";
            const string partial = "HWidgetElementIsDisplayingPartialTextByIdentifiers";
            const string notFull = "HWidgetElementIsNotDisplayingTextByIdentifiers";
            const string notPartial = "HWidgetElementIsNotDisplayingPartialTextByIdentifiers";
            SlimRun run = fixture.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "tx-attempt", "", "tx-invocation",
                    "tx-runner", "tx-script", "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "CompanyText", "1", "Verification",
                    "EstablishSession", new Uri(page).AbsoluteUri),
                StockRunnerCase.Step("call", full, "Roster", "Row", "aDa", "name"),
                StockRunnerCase.Step("call", partial, "Roster", "Row", "no-value::o ADA", "name"),
                StockRunnerCase.Step("call", notFull, "Roster", "Row", "Hidden witness", "name"),
                StockRunnerCase.Step("call", full, "Roster", "Row", "REGEX(^Ada$)", "pattern"),
                StockRunnerCase.Step("call", full, "Roster", "Row", "Ada's \"team\"", "quote"),
                StockRunnerCase.Step("call", "HSetPollingTimeout", "0"),
                StockRunnerCase.Step("call", notPartial, "Roster", "Row", "aDa!", "name"),
                StockRunnerCase.Step("call", "HSetPollingTimeout", "1"),
                StockRunnerCase.Step("call", full, "Roster", "Row", "no-value::hello ada!", "name"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());
            Assert.Equal(14, run.Answers.Length);
            Assert.Equal(PassedRow, run.Answers[2]);
            for (int at = 3; at <= 7; at++) Assert.Equal("true", run.Answers[at], ignoreCase: true);
            Assert.Equal(PassedRow, run.Answers[8]);
            Assert.Equal("false", run.Answers[9], ignoreCase: true);
            Assert.Equal(PassedRow, run.Answers[10]);
            Assert.Equal("true", run.Answers[11], ignoreCase: true);
            Assert.Equal("Released: Failed", run.Answers[12]);
            Assert.Equal(Void, run.Answers[13]);

            Dictionary<string, string> environment = fixture.CompleteEnvironment();
            Locate(fixture, environment, "tx-runner", "tx-script", "tx-attempt",
                out string executionId, out string activationId);
            FinalWait(fixture, environment, "company-text", executionId, activationId);
            var recorded = new List<string>();
            foreach (JsonElement entry in ReadTimeline(fixture, environment, executionId, activationId))
            {
                if (!entry.TryGetProperty("command", out JsonElement command) || command.ValueKind == JsonValueKind.Null
                    || command.GetProperty("result").ValueKind == JsonValueKind.Null) continue;
                JsonElement meaning = command.GetProperty("admission").GetProperty("meaning");
                string member = meaning.GetProperty("originalCommand").GetString();
                if (member != full && member != partial && member != notFull && member != notPartial) continue;
                JsonElement fields = meaning.GetProperty("originalFields");
                recorded.Add(fields[3].GetString());
                Assert.Equal(member == notPartial, meaning.GetProperty("singleObservation").GetBoolean());
                Assert.False(meaning.TryGetProperty("expectedPatternFlags", out _));
            }
            Assert.Equal(new[] { "aDa", "no-value::o ADA", "Hidden witness", "REGEX(^Ada$)",
                "Ada's \"team\"", "aDa!", "no-value::hello ada!" }, recorded);
            AssertPublished(fixture, environment, executionId, activationId, "Failed");
        }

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
        public void StockRunner_NeutralWaitExpiresNormally_AndLaterProgressEndsSucceeded()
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
                    "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(10, run.Answers.Length);
            Assert.Equal(PassedRow, run.Answers[2]);
            Assert.Equal(PassedRow, run.Answers[3]);
            Assert.StartsWith("Neutral: ", run.Answers[4]);
            Assert.Equal(PassedRow, run.Answers[5]);
            Assert.Equal(PassedRow, run.Answers[6]);
            Assert.Equal(PassedRow, run.Answers[7]);
            Assert.Contains(run.Answers[8], new[] { "Released: Succeeded", "Released: outcome unknown" });
            Assert.Equal(Void, run.Answers[9]);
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

            AssertPublished(runnerCase, environment, executionId, activationId);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Render two actual Appear matches and leave the independent Gone target in place.
        //◇   Because:    The record must distinguish a positive observed count of two from a Gone wait that expires.
        [Fact]
        public void StockRunner_WaitsForAppearWithMultipleMatches_ThenExpiresOnGoneForAPersistentTarget_WithHealthyRelease()
        {
            var runnerCase = new StockRunnerCase();
            string page = WriteWaitPage(runnerCase);
            const string appear = "HWaitForWidgetElementIdentifiedByAppearWithTimeout";
            const string gone = "HWaitForWidgetElementIdentifiedByGoneWithTimeout";

            SlimRun run = runnerCase.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "ww-attempt-1", "", "ww-invocation-1",
                    "ww-runner-1", "ww-script-1", "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "WidgetWait", "1", "Session",
                    "EstablishSession", page),
                StockRunnerCase.Step("call", appear, "Roster", "Row", "present", "1"),
                StockRunnerCase.Step("call", gone, "Roster", "Row", "persistent", "1"),
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#status", "textContent"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(8, run.Answers.Length);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            Assert.Equal(PassedRow, run.Answers[2]);
            //◆ Scope:
            //◆   Covers:     Normal void returns for actual Appear success and Neutral Gone expiry.
            //◆   Excludes:   Interpreting the two distinct observations as the same verdict.
            Assert.Equal(Void, run.Answers[3]);
            Assert.Equal(Void, run.Answers[4]);
            Assert.Equal("Ready", run.Answers[5]);
            Assert.Contains(run.Answers[6], new[] { "Released: Succeeded", "Released: outcome unknown" });
            Assert.Equal(Void, run.Answers[7]);

            Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
            Locate(runnerCase, environment, "ww-runner-1", "ww-script-1", "ww-attempt-1",
                out string executionId, out string activationId);
            FinalWait(runnerCase, environment, "widget-wait", executionId, activationId);
            List<JsonElement> timeline = ReadTimeline(runnerCase, environment, executionId, activationId);

            JsonElement appearRow = SettledRowNamed(timeline, appear);
            JsonElement goneRow = SettledRowNamed(timeline, gone);
            JsonElement readRow = SettledRowNamed(timeline, "HGetElementAttributeAndAttributeName");

            JsonElement appearMeaning = appearRow.GetProperty("admission").GetProperty("meaning");
            AssertOriginalFields(appearMeaning, appear, "Roster", "Row", "present", "1");
            Assert.Equal("Neutral", appearMeaning.GetProperty("waitIntent").GetString());
            Assert.Equal("10000000", appearMeaning.GetProperty("effectiveTimeoutTicks").GetString());
            Assert.Equal(appearMeaning.GetProperty("authoredId").GetString(),
                appearMeaning.GetProperty("timeoutSource").GetString());
            Assert.Equal("Succeeded", appearRow.GetProperty("result").GetProperty("kind").GetString());
            Assert.Equal("2", Cell(appearRow).GetProperty("protectedObserved").GetString());
            Assert.Equal(0, appearRow.GetProperty("softFailureCount").GetInt32());

            JsonElement goneMeaning = goneRow.GetProperty("admission").GetProperty("meaning");
            AssertOriginalFields(goneMeaning, gone, "Roster", "Row", "persistent", "1");
            Assert.Equal("Neutral", goneMeaning.GetProperty("waitIntent").GetString());
            Assert.Equal("10000000", goneMeaning.GetProperty("effectiveTimeoutTicks").GetString());
            Assert.Equal(goneMeaning.GetProperty("authoredId").GetString(),
                goneMeaning.GetProperty("timeoutSource").GetString());
            Assert.Equal("WaitExpired", goneRow.GetProperty("result").GetProperty("kind").GetString());
            Assert.Equal("None", goneRow.GetProperty("uncertainty").GetString());
            Assert.Equal("Continue", goneRow.GetProperty("continuation").GetString());
            Assert.Equal(0, goneRow.GetProperty("softFailureCount").GetInt32());

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Read an ordinary command after both waits.
            //◇   Because:    It must still carry the unmodified default ambient budget, independent of either wait's
            //◇               own duration.
            JsonElement readMeaning = readRow.GetProperty("admission").GetProperty("meaning");
            Assert.Equal("100000000", readMeaning.GetProperty("effectiveTimeoutTicks").GetString());
            Assert.Equal("product-default", readMeaning.GetProperty("timeoutSource").GetString());

            AssertPublished(runnerCase, environment, executionId, activationId);
        }

        private static void AssertOriginalFields(JsonElement meaning, params string[] expected)
        {
            var fields = new List<string>();
            foreach (JsonElement cell in meaning.GetProperty("originalFields").EnumerateArray())
                fields.Add(cell.GetString());
            Assert.Equal(expected, fields.ToArray());
        }

        private static JsonElement SettledRowNamed(List<JsonElement> timeline, string originalCommand)
        {
            JsonElement found = default(JsonElement);
            int matches = 0;
            foreach (JsonElement entry in timeline)
            {
                JsonElement command;
                if (!entry.TryGetProperty("command", out command) || command.ValueKind == JsonValueKind.Null
                    || command.GetProperty("result").ValueKind == JsonValueKind.Null) continue;
                string name = command.GetProperty("admission").GetProperty("meaning")
                    .GetProperty("originalCommand").GetString();
                if (name != originalCommand) continue;
                found = command.Clone();
                matches++;
            }
            Assert.Equal(1, matches);
            return found;
        }

        [Fact]
        public void StockRunner_VerifiesBothCompanyStateConditions_AndContinuesAfterSettledMismatches()
        {
            var runnerCase = new StockRunnerCase();
            string page = WriteStatePage(runnerCase);
            const string stateIs = "HWidgetElementIdentifiedByStateIs";
            const string states = "Enabled::Unchecked";

            SlimRun run = runnerCase.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "cs-attempt-1", "", "cs-invocation-1",
                    "cs-runner-1", "cs-script-1", "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "WidgetState", "1", "Session",
                    "EstablishSession", page),
                StockRunnerCase.Step("call", stateIs, "Roster", "Row", "enabledUnchecked", states),
                StockRunnerCase.Step("call", stateIs, "Roster", "Row", "enabledChecked", states),
                StockRunnerCase.Step("call", stateIs, "Roster", "Row", "disabledUnchecked", states),
                StockRunnerCase.Step("call", stateIs, "Roster", "Row", "missingWidget", states),
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#status", "textContent"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(10, run.Answers.Length);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            Assert.Equal(PassedRow, run.Answers[2]);
            Assert.Equal("true", run.Answers[3], ignoreCase: true);
            Assert.Equal("false", run.Answers[4], ignoreCase: true);
            Assert.Equal("false", run.Answers[5], ignoreCase: true);
            Assert.Equal("false", run.Answers[6], ignoreCase: true);
            Assert.Equal("Ready", run.Answers[7]);
            Assert.Contains(run.Answers[8], new[] { "Released: Failed", "Released: outcome unknown" });
            Assert.Equal(Void, run.Answers[9]);

            Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
            Locate(runnerCase, environment, "cs-runner-1", "cs-script-1", "cs-attempt-1",
                out string executionId, out string activationId);
            FinalWait(runnerCase, environment, "widget-state", executionId, activationId);
            List<JsonElement> timeline = ReadTimeline(runnerCase, environment, executionId, activationId);

            AssertSettledStateRow(timeline, stateIs, states, "enabledUnchecked", "Succeeded", "1");
            AssertSettledStateRow(timeline, stateIs, states, "enabledChecked", "Failed", "0");
            AssertSettledStateRow(timeline, stateIs, states, "disabledUnchecked", "Failed", "0");
            AssertSettledStateRow(timeline, stateIs, states, "missingWidget", "Failed", "0");
            AssertPublished(runnerCase, environment, executionId, activationId, "Failed");
        }

        private static void AssertSettledStateRow(List<JsonElement> timeline, string originalCommand, string states,
            string identifier, string expectedResult, string expectedCount)
        {
            JsonElement found = default(JsonElement);
            int matches = 0;
            foreach (JsonElement entry in timeline)
            {
                JsonElement command;
                if (!entry.TryGetProperty("command", out command) || command.ValueKind == JsonValueKind.Null
                    || command.GetProperty("result").ValueKind == JsonValueKind.Null) continue;
                JsonElement meaning = command.GetProperty("admission").GetProperty("meaning");
                if (meaning.GetProperty("originalCommand").GetString() != originalCommand) continue;
                JsonElement fields = meaning.GetProperty("originalFields");
                if (fields.GetArrayLength() < 4 || fields[3].GetString() != identifier) continue;
                found = command;
                matches++;
            }
            Assert.Equal(1, matches);
            AssertOriginalFields(found.GetProperty("admission").GetProperty("meaning"),
                originalCommand, "Roster", "Row", identifier, states);
            Assert.Equal(expectedResult, found.GetProperty("result").GetProperty("kind").GetString());
            Assert.Equal(expectedCount, Cell(found).GetProperty("protectedObserved").GetString());
        }

        private static string WriteStatePage(StockRunnerCase runnerCase)
        {
            string path = runnerCase.NewFile("widget-state.html");
            File.WriteAllText(path,
                "<!doctype html><html><head><meta charset=\"utf-8\"><title>Mega widget state</title></head><body>"
                + "<div id=\"Roster-Row-enabledUnchecked\"><input type=\"checkbox\" aria-checked=\"false\"></div>"
                + "<div id=\"Roster-Row-enabledChecked\"><input type=\"checkbox\" aria-checked=\"true\" checked></div>"
                + "<div id=\"Roster-Row-disabledUnchecked\"><input type=\"checkbox\" aria-checked=\"false\" disabled></div>"
                + "<div id=\"status\">Ready</div>"
                + "</body></html>",
                new UTF8Encoding(false));
            return new Uri(path).AbsoluteUri;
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
                    "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(8, run.Answers.Length);
            Assert.Equal(PassedRow, run.Answers[2]);
            Assert.Equal(PassedRow, run.Answers[3]);
            Assert.Equal(PassedRow, run.Answers[4]);
            Assert.Equal(PassedRow, run.Answers[5]);
            Assert.Contains(run.Answers[6], new[] { "Released: Succeeded", "Released: outcome unknown" });
            Assert.Equal(Void, run.Answers[7]);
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

            AssertPublished(runnerCase, environment, executionId, activationId);
        }

        //◆ Scope:        The real runner, browser and record for Full and Partial text probes, one mismatch and
        //◆               replacement after the failure.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use authored company-shaped XPath and a descendant-only value twin.
        //◇   Because:    The live path must read both recorded probe sides. A self-only implementation fails the
        //◇               Partial case and a text nobody carries makes the mismatch independent of the fixture's reply.
        [Fact]
        public void StockRunner_ProbesACompanyShapedTargetThroughRealRows_ThenSettlesOneMismatchAndGoesOn()
        {
            var runnerCase = new StockRunnerCase();
            string page = WriteCompanyPage(runnerCase);
            const string coursePage = "TextProbe";
            const string courseGroup = "Session";
            //◇ CiteReliedOnFact:
            //◇   Source:     The company locator builder's base shape.
            //◇   Fact:       Any one of testId, data-testid, data-automation-id or id can match, with the not-hidden
            //◇               guard.
            const string baseTarget = "xpath=//*[@testId='payCode' or @data-testid='payCode'"
                + " or @data-automation-id='payCode' or @id='payCode']"
                + "[not(contains(@class,'hidden'))]";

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
                    "VerifyProperty", "#entry\tvalue\tEquals\tOT-3"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "8", courseGroup,
                    "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(12, run.Answers.Length);
            Assert.Equal(PassedRow, run.Answers[2]);
            Assert.Equal(PassedRow, run.Answers[3]);
            Assert.Equal(PassedRow, run.Answers[4]);
            Assert.Equal(PassedRow, run.Answers[5]);
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Assert the exact ArgumentException cell and then observe later successful rows.
            //◇   Because:    A continuing runtime failure must keep its own status and message through Slim without
            //◇               stopping the remaining steps.
            Assert.Equal("FailedContinue: ", Thrown(run.Answers[6]));
            Assert.Equal(PassedRow, run.Answers[7]);
            Assert.Equal(PassedRow, run.Answers[8]);
            Assert.Equal(PassedRow, run.Answers[9]);
            Assert.Equal("Released: Failed", run.Answers[10]);
            Assert.Equal(Void, run.Answers[11]);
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
            Assert.Equal("Succeeded", FindCommand(timeline, coursePage, courseGroup, "7")
                .GetProperty("result").GetProperty("kind").GetString());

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
        //◇   Source:     The independent local company-shaped page.
        //◇   Fact:       The base has whitespace-rich REGULAR hours text and a descendant input with value OT-2 absent
        //◇               from the base's text. A hidden same-ID decoy checks the visibility guard. The replacement uses
        //◇               a separate field.
        private static string WriteCompanyPage(StockRunnerCase runnerCase)
        {
            string path = runnerCase.NewFile("browser-text-probe.html");
            File.WriteAllText(path,
                "<!doctype html><html><head><meta charset=\"utf-8\"><title>Mega text probe</title></head><body>"
                + "<div data-automation-id=\"payCode\" class=\"field live\">REGULAR   hours"
                + "<input data-automation-id=\"payCodeInner\" value=\"OT-2\">"
                + "</div>"
                + "<div data-automation-id=\"payCode\" class=\"field hidden\">REGULAR hours</div>"
                + "<input id=\"entry\" value=\"seed\">"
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
                + "<table id=\"roster\">"
                + "<tr><th>id</th><th>name</th><th>score</th></tr>"
                + "<tr><td>r1</td><td>Ada Lovelace</td><td>92</td></tr>"
                + "<tr><td>r2</td><td>Grace Hopper</td><td>88</td></tr>"
                + "<tr><td>r3</td><td>Linus Torvalds</td><td>77</td></tr>"
                + "</table>"
                + "</body></html>",
                new UTF8Encoding(false));
            return new Uri(path).AbsoluteUri;
        }

        private static string WriteWaitPage(StockRunnerCase runnerCase)
        {
            string path = runnerCase.NewFile("widget-wait.html");
            File.WriteAllText(path,
                "<!doctype html><html><head><meta charset=\"utf-8\"><title>Mega widget wait</title></head><body>"
                + "<div id=\"Roster-Row-present\">first</div>"
                + "<div data-testid=\"Roster-Row-present\">second</div>"
                + "<div id=\"Roster-Row-persistent\">stays</div>"
                + "<div id=\"status\">Ready</div>"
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
