//◆ Proves company option selection, strict duplicate stop, and clean progress in a fresh execution.
//◆ Best-known arts: real producer-consumer testing; independent application success and failure oracles.
//◇ Minimal sufficiency: one local listbox page and the existing owned stock-runner mechanics.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class CompanyDropdownProductTest
    {
        private const string Void = "/__VOID__/";
        private const string PassedRow = "Passed: ";

        //◆ Each actual click handler records its own option text in #chosen, independently of the locator.
        //◆ A duplicate stops the current execution; progress is proved through a separately owned runner.
        [Fact]
        public void CompanyDropdown_ClicksFullPartialAndNoPauseValues_StopsOnDuplicate_AndLetsANewExecutionProceed()
        {
            const string testName = "company-dropdown-first-slice";
            var fixture = new StockRunnerCase();
            string page = Page(fixture);

            SlimRun run = fixture.Run(
                StockRunnerCase.Step("make", "chromenogui", testName),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Dropdown", "1", "Session", "EstablishSession", page),
                //◆ Full value: mixed case, and the DOM side carries extra/edge whitespace normalize-space
                //◆  must collapse; the authored value itself carries none, so this also proves the fold is
                //◆  symmetric rather than one side being pre-normalized by this unit.
                StockRunnerCase.Step("call", "HDropDownClickOnValue", "ReGULar HOurs"),
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#chosen", "textContent"),
                //◆ Partial value: a case-insensitive substring of a longer DOM text.
                StockRunnerCase.Step("call", "HDropDownClickOnPartialValue", "overtime-9"),
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#chosen", "textContent"),
                //◆ A real apostrophe in the authored value, reaching the live DOM unescaped and unstripped.
                StockRunnerCase.Step("call", "HDropDownClickOnValue", "o'brien rate"),
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#chosen", "textContent"),
                //◆ Both quote characters in one value require the literal-concatenation path.
                StockRunnerCase.Step("call", "HDropDownClickOnValue", "say \"hi\" o'brien rate"),
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#chosen", "textContent"),
                //◆ NoBuiltInPause shares the exact full-value mapping.
                StockRunnerCase.Step("call", "HDropDownClickOnValueNoBuiltInPause", "totally unique option"),
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#chosen", "textContent"),
                //◆ The genuine duplicate: two real li's fold to the same text under one widget. Strict live
                //◆  uniqueness must refuse BEFORE any click, never silently take the first of the two.
                StockRunnerCase.Step("call", "HDropDownClickOnValue", "duplicate option"),
                //◆ After a blocking failure neither a read nor a further effect is admitted.
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#chosen", "textContent"),
                StockRunnerCase.Step("call", "HDropDownClickOnValue", "final unique choice"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Completed(run);
            Assert.Equal(17, run.Answers.Length);
            Assert.Equal(PassedRow, run.Answers[1]);
            foreach (int at in new[] { 2, 4, 6, 8, 10, 16 }) Assert.Equal(Void, run.Answers[at]);
            Assert.Equal("  Regular   HOURS  ", run.Answers[3]);
            Assert.Equal("Prefix OVERTIME-9 Suffix", run.Answers[5]);
            Assert.Equal("O'Brien Rate", run.Answers[7]);
            Assert.Equal("Say \"Hi\" O'Brien Rate", run.Answers[9]);
            Assert.Equal("Totally Unique Option", run.Answers[11]);
            Assert.StartsWith("__EXCEPTION__:", run.Answers[12], StringComparison.Ordinal);
            Assert.Contains("FailedStop:", run.Answers[12]);
            foreach (int at in new[] { 13, 14 })
            {
                Assert.StartsWith("__EXCEPTION__:", run.Answers[at], StringComparison.Ordinal);
                Assert.Contains("an earlier row stopped the script; nothing was sent", run.Answers[at]);
            }
            Assert.Equal("Released: Failed", run.Answers[15]);

            List<JsonElement> commands = Commands(fixture, testName);
            JsonElement duplicate = commands.Single(command =>
                Meaning(command).GetProperty("originalCommand").GetString() == "HDropDownClickOnValue"
                && Meaning(command).GetProperty("originalFields")[1].GetString() == "duplicate option");
            Assert.Equal("ActivateTarget", Meaning(duplicate).GetProperty("intent").GetString());
            Assert.Equal(new[] { "HDropDownClickOnValue", "duplicate option" },
                Meaning(duplicate).GetProperty("originalFields").EnumerateArray()
                    .Select(cell => cell.GetString()).ToArray());
            JsonElement failed = duplicate.GetProperty("result");
            Assert.Equal("Failed", failed.GetProperty("kind").GetString());
            Assert.False(failed.GetProperty("observations").GetProperty("effectObserved").GetBoolean());
            Assert.DoesNotContain(commands, command =>
                Meaning(command).GetProperty("originalCommand").GetString() == "HDropDownClickOnValue"
                && Meaning(command).GetProperty("originalFields")[1].GetString() == "final unique choice");

            var next = new StockRunnerCase();
            SlimRun fresh = next.Run(
                StockRunnerCase.Step("make", "chromenogui", "company-dropdown-after-stop"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Dropdown", "1", "Session", "EstablishSession", Page(next)),
                StockRunnerCase.Step("call", "HDropDownClickOnValue", "final unique choice"),
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#chosen", "textContent"),
                StockRunnerCase.Step("call", "Close"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));
            Completed(fresh);
            Assert.Equal(7, fresh.Answers.Length);
            Assert.Equal(PassedRow, fresh.Answers[1]);
            foreach (int at in new[] { 2, 4, 6 }) Assert.Equal(Void, fresh.Answers[at]);
            Assert.Equal("Final Unique Choice", fresh.Answers[3]);
            Assert.Equal("Released: Succeeded", fresh.Answers[5]);
        }

        //◆ Exact and partial check the open menu. The negative checks observe once; the final read detects a click.
        [Fact]
        public void CompanyDropdownPresence_DistinguishesExactFromPartialAndRealZero_WithNoClickEffectAndNormalDrain()
        {
            const string testName = "company-dropdown-presence";
            var fixture = new StockRunnerCase();
            string page = Page(fixture);

            SlimRun run = fixture.Run(
                StockRunnerCase.Step("make", "chromenogui", testName),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Dropdown", "1", "Session", "EstablishSession", page),
                StockRunnerCase.Step("call", "HDropDownElementIsDisplayingByValue", "ReGULar HOurs"),
                StockRunnerCase.Step("call", "HDropDownElementIsDisplayingByPartialValue", "overtime-9"),
                StockRunnerCase.Step("call", "HSetPollingTimeout", "0"),
                StockRunnerCase.Step("call", "HDropDownElementIsDisplayingByValue", "overtime-9"),
                StockRunnerCase.Step("call", "HDropDownElementIsDisplayingByPartialValue", "nonexistent-xyz"),
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#chosen", "textContent"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Completed(run);
            Assert.Equal(10, run.Answers.Length);
            Assert.Equal(PassedRow, run.Answers[1]);
            Assert.Equal("true", run.Answers[2], ignoreCase: true);
            Assert.Equal("true", run.Answers[3], ignoreCase: true);
            Assert.Equal(PassedRow, run.Answers[4]);
            Assert.Equal("false", run.Answers[5], ignoreCase: true);
            Assert.Equal("false", run.Answers[6], ignoreCase: true);
            Assert.Equal("", run.Answers[7]);
            Assert.Equal("Released: Failed", run.Answers[8]);
            Assert.Equal(Void, run.Answers[9]);

            List<JsonElement> commands = Commands(fixture, testName);
            AssertPresenceRow(commands, "HDropDownElementIsDisplayingByValue", "ReGULar HOurs", true, singleObservation: false);
            AssertPresenceRow(commands, "HDropDownElementIsDisplayingByPartialValue", "overtime-9", true, singleObservation: false);
            AssertPresenceRow(commands, "HDropDownElementIsDisplayingByValue", "overtime-9", false, singleObservation: true);
            AssertPresenceRow(commands, "HDropDownElementIsDisplayingByPartialValue", "nonexistent-xyz", false, singleObservation: true);
        }

        //◆ The one settled row naming this exact command and value (its own second raw cell).
        private static void AssertPresenceRow(List<JsonElement> commands, string command, string value, bool matched,
            bool singleObservation)
        {
            JsonElement row = commands.Single(c =>
                Meaning(c).GetProperty("originalCommand").GetString() == command
                && Meaning(c).GetProperty("originalFields")[1].GetString() == value);
            Assert.Equal("VerifyProperty", Meaning(row).GetProperty("intent").GetString());
            Assert.Equal(new[] { command, value }, Meaning(row).GetProperty("originalFields")
                .EnumerateArray().Select(cell => cell.GetString()).ToArray());
            Assert.Equal(singleObservation, Meaning(row).GetProperty("singleObservation").GetBoolean());
            JsonElement result = row.GetProperty("result");
            Assert.Equal(matched ? "Succeeded" : "Failed", result.GetProperty("kind").GetString());
            JsonElement observations = result.GetProperty("observations");
            if (singleObservation) Assert.Single(observations.GetProperty("polls").EnumerateArray());
            JsonElement observedCell = observations.GetProperty("details")[0].GetProperty("cells")[0];
            Assert.Equal(matched ? "1" : "0", observedCell.GetProperty("protectedObserved").GetString());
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
                fixture.NewFile("company-dropdown-final-wait.txt"), "--execution", execution, activation,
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
            string path = fixture.NewFile("company-dropdown.html");
            string html = "<!doctype html><html><head><meta charset='utf-8'></head><body>"
                + "<ul id='menu1' role='listbox'>"
                + "<li id='opt-regular'>  Regular   HOURS  </li>"
                + "<li id='opt-partial'>Prefix OVERTIME-9 Suffix</li>"
                + "<li id='opt-apostrophe'>O'Brien Rate</li>"
                + "<li id='opt-quote'>Say \"Hi\" O'Brien Rate</li>"
                + "<li id='opt-dup-a'>Duplicate Option</li>"
                + "<li id='opt-dup-b'>Duplicate Option</li>"
                + "<li id='opt-unique'>Totally Unique Option</li>"
                + "<li id='opt-final'>Final Unique Choice</li>"
                + "</ul><div id='chosen'></div><script>"
                + "document.querySelectorAll('#menu1 li').forEach(function(li){"
                + "li.onclick=function(){document.getElementById('chosen').textContent=li.textContent;};});"
                + "</script></body></html>";
            File.WriteAllText(path, html, new UTF8Encoding(false));
            return new Uri(path).AbsoluteUri;
        }
    }
}
