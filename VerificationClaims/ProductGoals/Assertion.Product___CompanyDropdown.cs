//◆ Proves the first three I3 company dropdown calls through stock Slim, real Chrome, and the DOM oracle.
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

        //◆ One local role=listbox widget with several distinct li options: mixed case plus interior/edge
        //◆  whitespace (opt-regular), a contains-match decoy (opt-partial), one option carrying a real
        //◆  apostrophe and one carrying a real double quote (both preserved as data, never stripped), a
        //◆  genuine duplicated label under the SAME widget (opt-dup-a/b), and two further unique options
        //◆  for the no-pause variant and the healthy follow-up after the duplicate's refusal. Each li's own
        //◆  click handler records its own exact text in #chosen -- the independent DOM oracle this file reads
        //◆  back, never computed from the subject under test.
        [Fact]
        public void CompanyDropdown_ClicksFullPartialAndNoPauseValues_RefusesAGenuineDuplicate_AndRecoversAfter()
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
                //◆ A real double quote in the authored value, same proof the other way round.
                StockRunnerCase.Step("call", "HDropDownClickOnValue", "say \"hi\" rate"),
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#chosen", "textContent"),
                //◆ NoBuiltInPause shares the exact full-value mapping.
                StockRunnerCase.Step("call", "HDropDownClickOnValueNoBuiltInPause", "totally unique option"),
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#chosen", "textContent"),
                //◆ The genuine duplicate: two real li's fold to the same text under one widget. Strict live
                //◆  uniqueness must refuse BEFORE any click, never silently take the first of the two.
                StockRunnerCase.Step("call", "HDropDownClickOnValue", "duplicate option"),
                //◆ The independent getter: #chosen must still hold the PRIOR value, proving no click fired.
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#chosen", "textContent"),
                //◆ Healthy follow-up after the settled failure, on a distinct unique option.
                StockRunnerCase.Step("call", "HDropDownClickOnValue", "final unique choice"),
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#chosen", "textContent"),
                StockRunnerCase.Step("call", "Close"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Completed(run);
            Assert.Equal(19, run.Answers.Length);
            Assert.Equal(PassedRow, run.Answers[1]);
            foreach (int at in new[] { 2, 4, 6, 8, 10, 14, 16, 18 }) Assert.Equal(Void, run.Answers[at]);
            Assert.Equal("  Regular   HOURS  ", run.Answers[3]);
            Assert.Equal("Prefix OVERTIME-9 Suffix", run.Answers[5]);
            Assert.Equal("O'Brien Rate", run.Answers[7]);
            Assert.Equal("Say \"Hi\" Rate", run.Answers[9]);
            Assert.Equal("Totally Unique Option", run.Answers[11]);
            //◆ The refusal itself: a thrown row, not a false pass and not a quietly-chosen first match.
            Assert.StartsWith("__EXCEPTION__:", run.Answers[12], StringComparison.Ordinal);
            //◆ Unchanged from the prior successful click: the duplicate attempt selected nothing.
            Assert.Equal("Totally Unique Option", run.Answers[13]);
            Assert.Equal("Final Unique Choice", run.Answers[15]);
            //◆ One real row really failed, so this execution's own terminal is Failed, even though every row
            //◆  after it (including the healthy follow-up and the explicit Close) ran and passed.
            Assert.Equal("Released: Failed", run.Answers[17]);

            //◆ The public record's own raw cells for the refused row: the exact command/value this test
            //◆  authored, Intent still ActivateTarget (the ordinary single-line mapping, no course wrapping),
            //◆  and a dispatched-but-failed result -- never silently dropped as if never sent.
            JsonElement duplicate = Commands(fixture, testName).Single(command =>
                Meaning(command).GetProperty("originalCommand").GetString() == "HDropDownClickOnValue"
                && Meaning(command).GetProperty("originalFields")[1].GetString() == "duplicate option");
            Assert.Equal("ActivateTarget", Meaning(duplicate).GetProperty("intent").GetString());
            Assert.Equal(new[] { "HDropDownClickOnValue", "duplicate option" },
                Meaning(duplicate).GetProperty("originalFields").EnumerateArray()
                    .Select(cell => cell.GetString()).ToArray());
            Assert.NotEqual("Succeeded", duplicate.GetProperty("result").GetProperty("kind").GetString());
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
                + "<li id='opt-quote'>Say \"Hi\" Rate</li>"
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
