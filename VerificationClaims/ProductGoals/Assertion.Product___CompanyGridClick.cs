//◆ Proves the one numeric I2 grid-click signature through stock Slim, real Chrome, and the DOM oracle.
//◆ Best-known arts: real producer-consumer testing; independent application success and failure oracles.
//◇ Minimal sufficiency: one local grid page and the existing owned stock-runner mechanics.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class CompanyGridClickProductTest
    {
        private const string Void = "/__VOID__/";
        private const string PassedRow = "Passed: ";
        private const string Command = "HWidgetGridClickCellByRowNumberColumnNumber";

        //◆ One local grid: a placeholder row excluded from row counting, a responsive (show-in-sm-cell)
        //◆  column excluded from column counting, a loading marker removed only after a delay, row 1's
        //◆  target cell holding exactly one real clickable descendant (strict unique click lands on IT, not
        //◆  the cell), row 2's target cell holding none (legacy fallback clicks the cell itself), and row 3's
        //◆  target cell holding two qualifying descendants (a genuine tie -- no click fires, strict refusal,
        //◆  never a guessed first). Each clickable element's own handler records its own id in #chosen,
        //◆  independently of the locator. Every step's own reply is accounted for, including Dispose's.
        [Fact]
        public void CompanyGridClick_ClicksStrictOrFallsBack_StopsOnATie_AndLetsAFreshExecutionProceed()
        {
            const string testName = "company-grid-click-first-slice";
            var fixture = new StockRunnerCase();
            string page = Page(fixture);

            SlimRun run = fixture.Run(
                StockRunnerCase.Step("make", "chromenogui", testName),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Grid", "1", "Session", "EstablishSession", page),
                //◆ Row 1, column 2: this case proves the strict unique click lands correctly once the page
                //◆  has settled. The loading-marker predicate itself (a loading-cell marker under the grid
                //◆  blocks resolution to zero candidates until it clears) is proved separately by local
                //◆  XPath control, not by this run's wall-clock timing.
                StockRunnerCase.Step("call", Command, "GridPage", "Cells", "1", "2"),
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#chosen", "textContent"),
                //◆ Row 2, column 2: no qualifying descendant -- the legacy plain-cell fallback fires.
                StockRunnerCase.Step("call", Command, "GridPage", "Cells", "2", "2"),
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#chosen", "textContent"),
                //◆ A short ambient timeout keeps the genuine-tie row's own poll-to-Expired fast.
                StockRunnerCase.Step("call", "HSetPollingTimeout", "1"),
                //◆ Row 3, column 2: two qualifying descendants -- a genuine tie. Strict refusal, not a [1].
                StockRunnerCase.Step("call", Command, "GridPage", "Cells", "3", "2"),
                //◆ After a blocking failure neither a read nor a further effect is admitted.
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#chosen", "textContent"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Completed(run);
            //◆ Every one of the 11 authored steps replies exactly once, Dispose included (its own reply is
            //◆  the Void sentinel, confirmed against the retained real run and the passing dropdown
            //◆  precedent's identical Dispose-reply check): make, EstablishSession, 2 healthy click/read
            //◆  pairs, HSetPollingTimeout, the tie click, the refused read, EndExecution, Dispose.
            Assert.Equal(11, run.Answers.Length);
            Assert.Equal(PassedRow, run.Answers[1]);
            foreach (int at in new[] { 2, 4 }) Assert.Equal(Void, run.Answers[at]);
            Assert.Equal("btn-r1", run.Answers[3]);
            Assert.Equal("fallback-r2", run.Answers[5]);
            Assert.Equal(PassedRow, run.Answers[6]);
            //◆ The tie itself: a thrown row, not a false pass and not a quietly-chosen first candidate.
            Assert.StartsWith("__EXCEPTION__:", run.Answers[7], StringComparison.Ordinal);
            Assert.StartsWith("__EXCEPTION__:", run.Answers[8], StringComparison.Ordinal);
            Assert.Contains("an earlier row stopped the script; nothing was sent", run.Answers[8]);
            Assert.Equal("Released: Failed", run.Answers[9]);
            //◆ Dispose's own reply, at its real ordinal: cleanup itself still answers, it is simply Void.
            Assert.Equal(Void, run.Answers[10]);

            List<JsonElement> commands = Commands(fixture, testName);
            JsonElement tie = commands.Single(command =>
                Meaning(command).GetProperty("originalCommand").GetString() == Command
                && Meaning(command).GetProperty("originalFields")[3].GetString() == "3");
            Assert.Equal("ActivateTarget", Meaning(tie).GetProperty("intent").GetString());
            Assert.Equal(new[] { Command, "GridPage", "Cells", "3", "2" },
                Meaning(tie).GetProperty("originalFields").EnumerateArray()
                    .Select(cell => cell.GetString()).ToArray());
            JsonElement result = tie.GetProperty("result");
            Assert.NotEqual("Succeeded", result.GetProperty("kind").GetString());
            Assert.False(result.GetProperty("observations").GetProperty("effectObserved").GetBoolean());
            //◆ Exactly the two #chosen reads BEFORE the tie reached the record: the row stop latch refuses
            //◆ the third attempt (run.Answers[8]) locally, so it is never dispatched and never recorded.
            Assert.Equal(2, commands.Count(command =>
                Meaning(command).GetProperty("originalCommand").GetString() == "HGetElementAttributeAndAttributeName"
                && Meaning(command).GetProperty("originalFields")[1].GetString() == "#chosen"));

            //◆ A fresh, separately owned execution still proceeds healthily after the earlier one stopped.
            var next = new StockRunnerCase();
            SlimRun fresh = next.Run(
                StockRunnerCase.Step("make", "chromenogui", "company-grid-click-after-stop"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Grid", "1", "Session", "EstablishSession", Page(next)),
                StockRunnerCase.Step("call", Command, "GridPage", "Cells", "1", "2"),
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#chosen", "textContent"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));
            Completed(fresh);
            //◆ All 6 authored steps reply, Dispose included.
            Assert.Equal(6, fresh.Answers.Length);
            Assert.Equal(PassedRow, fresh.Answers[1]);
            Assert.Equal(Void, fresh.Answers[2]);
            Assert.Equal("btn-r1", fresh.Answers[3]);
            Assert.Equal("Released: Succeeded", fresh.Answers[4]);
            //◆ Dispose's own reply, at its real ordinal.
            Assert.Equal(Void, fresh.Answers[5]);
        }

        //◆ Row 4, column 2: a would-be eligible outer button sits beside a nested table that itself carries
        //◆  one real clickable. A cell carrying ANY nested table never dispatches a click and never falls
        //◆  back to the bare cell -- a physical click on the containing cell could still land on nested
        //◆  content -- so it reaches the strict core's own zero-target refusal (a poll to Expired under a
        //◆  short ambient timeout, never a guess at either button) and stops the script, same as the
        //◆  separate genuine-tie proof above.
        [Fact]
        public void CompanyGridClick_RefusesACellWithAnyNestedTable_NoClickNoFallback_AndStopsTheScript()
        {
            const string testName = "company-grid-click-nested-table";
            var fixture = new StockRunnerCase();
            string page = Page(fixture);

            SlimRun run = fixture.Run(
                StockRunnerCase.Step("make", "chromenogui", testName),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Grid", "1", "Session", "EstablishSession", page),
                //◆ Baseline: neither button has fired before the attempted click.
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#chosen", "textContent"),
                //◆ A short ambient timeout keeps this row's own zero-target poll-to-Expired fast.
                StockRunnerCase.Step("call", "HSetPollingTimeout", "1"),
                StockRunnerCase.Step("call", Command, "GridPage", "Cells", "4", "2"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Completed(run);
            //◆ All 7 authored steps reply, Dispose included (its own reply is the Void sentinel).
            Assert.Equal(7, run.Answers.Length);
            Assert.Equal(PassedRow, run.Answers[1]);
            //◆ The baseline read: #chosen is still unset, no handler fired on page load.
            Assert.Equal("", run.Answers[2]);
            Assert.Equal(PassedRow, run.Answers[3]);
            //◆ The refusal itself: a thrown row, not a false pass and not a click on either button.
            Assert.StartsWith("__EXCEPTION__:", run.Answers[4], StringComparison.Ordinal);
            Assert.Equal("Released: Failed", run.Answers[5]);
            //◆ Dispose's own reply, at its real ordinal: cleanup itself still answers, it is simply Void.
            Assert.Equal(Void, run.Answers[6]);

            List<JsonElement> commands = Commands(fixture, testName);
            JsonElement refusal = commands.Single(command =>
                Meaning(command).GetProperty("originalCommand").GetString() == Command
                && Meaning(command).GetProperty("originalFields")[3].GetString() == "4");
            Assert.Equal("ActivateTarget", Meaning(refusal).GetProperty("intent").GetString());
            Assert.Equal(new[] { Command, "GridPage", "Cells", "4", "2" },
                Meaning(refusal).GetProperty("originalFields").EnumerateArray()
                    .Select(cell => cell.GetString()).ToArray());
            JsonElement result = refusal.GetProperty("result");
            Assert.NotEqual("Succeeded", result.GetProperty("kind").GetString());
            Assert.False(result.GetProperty("observations").GetProperty("effectObserved").GetBoolean());
        }

        private static void Completed(SlimRun run)
        {
            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());
        }

        private static JsonElement Meaning(JsonElement command)
        {
            return command.GetProperty("admission").GetProperty("meaning");
        }

        private static List<JsonElement> Commands(StockRunnerCase fixture, string testName)
        {
            CommandRun locate = fixture.Command("--mega-review", "locate", "--test", testName, "--format", "json");
            Assert.True(locate.Launch.NormalCompletion && locate.Launch.SingleProcess, locate.Describe());
            Assert.Equal(0, locate.Launch.ExitCode);
            string execution, activation;
            using (JsonDocument document = JsonDocument.Parse(locate.Output))
            {
                JsonElement items = document.RootElement.GetProperty("answer").GetProperty("items");
                Assert.Equal(1, items.GetArrayLength());
                JsonElement binding = items[0].GetProperty("binding");
                execution = binding.GetProperty("executionId").GetString();
                activation = binding.GetProperty("activationId").GetString();
            }
            CommandRun wait = fixture.Command("--mega-final-wait", "--report-file",
                fixture.NewFile("company-grid-click-final-wait.txt"), "--execution", execution, activation,
                "--timeout-seconds", "30", "--poll-ms", "500");
            Assert.True(wait.Launch.NormalCompletion && wait.Launch.SingleProcess, wait.Describe());
            Assert.Equal(0, wait.Launch.ExitCode);
            CommandRun rows = fixture.Command("--mega-review", "rows", "--execution", execution,
                "--activation", activation, "--format", "json", "--max-items", "500", "--max-bytes", "4194304");
            Assert.True(rows.Launch.NormalCompletion && rows.Launch.SingleProcess, rows.Describe());
            Assert.Equal(0, rows.Launch.ExitCode);
            var commands = new List<JsonElement>();
            using (JsonDocument document = JsonDocument.Parse(rows.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Found", answer.GetProperty("status").GetString());
                Assert.Equal("None", answer.GetProperty("fault").GetString());
                Assert.Equal("0", answer.GetProperty("unknownExcluded").GetString());
                Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
                foreach (JsonElement entry in answer.GetProperty("timeline").EnumerateArray())
                {
                    JsonElement command;
                    if (entry.TryGetProperty("command", out command) && command.ValueKind != JsonValueKind.Null
                        && command.GetProperty("result").ValueKind != JsonValueKind.Null) commands.Add(command.Clone());
                }
            }
            return commands;
        }

        private static string Page(StockRunnerCase fixture)
        {
            string path = fixture.NewFile("company-grid-click.html");
            string html = "<!doctype html><html><head><meta charset='utf-8'></head><body>"
                + "<div data-testid='GridPage-Grid-Cells'>"
                + "<div class='loading-cell' id='loader'>Loading...</div>"
                + "<table>"
                + "<thead><tr><th>Col1</th><th class='show-in-sm-cell'>Mobile</th><th>Col2</th></tr></thead>"
                + "<tbody>"
                + "<tr class='placeholder'><td>ph</td><td class='show-in-sm-cell'>ph</td><td>ph</td></tr>"
                + "<tr><td>plain1</td><td class='show-in-sm-cell'>skip1</td>"
                + "<td><button id='btn-r1' onclick=\"document.getElementById('chosen').textContent='btn-r1'\">Click Me</button></td></tr>"
                + "<tr><td>plain2</td><td class='show-in-sm-cell'>skip2</td>"
                + "<td id='fallback-r2' onclick=\"document.getElementById('chosen').textContent='fallback-r2'\">Fallback Target</td></tr>"
                + "<tr><td>plain3</td><td class='show-in-sm-cell'>skip3</td><td>"
                + "<button id='btn-r3a' onclick=\"document.getElementById('chosen').textContent='btn-r3a'\">A</button>"
                + "<button id='btn-r3b' onclick=\"document.getElementById('chosen').textContent='btn-r3b'\">B</button>"
                + "</td></tr>"
                //◆ Row 4's target cell carries a WOULD-BE eligible outer button alongside a nested table that
                //◆  itself carries one real clickable: the whole cell refuses (no click on either button, no
                //◆  bare-cell fallback) rather than filtering by nearest-table ownership.
                + "<tr><td>plain4</td><td class='show-in-sm-cell'>skip4</td><td id='nested-cell-r4'>"
                + "<button id='would-be-r4' onclick=\"document.getElementById('chosen').textContent='would-be-r4'\">Would-be</button>"
                + "<table><tbody><tr><td>"
                + "<button id='nested-btn-r4' onclick=\"document.getElementById('chosen').textContent='nested-btn-r4'\">Nested</button>"
                + "</td></tr></tbody></table>"
                + "</td></tr>"
                + "</tbody></table></div><div id='chosen'></div>"
                + "<script>setTimeout(function(){document.getElementById('loader').remove();}, 300);</script>"
                + "</body></html>";
            File.WriteAllText(path, html, new UTF8Encoding(false));
            return new Uri(path).AbsoluteUri;
        }
    }
}
