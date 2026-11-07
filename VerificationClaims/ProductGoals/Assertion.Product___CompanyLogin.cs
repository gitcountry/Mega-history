//◆ Proves the company Login facade through stock Slim, real Chrome, and the public command record.
//◆ Best-known arts: real producer-consumer testing; independent application success and failure oracles.
//◇ Minimal sufficiency: one local three-stage page and the existing owned stock-runner mechanics.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class CompanyLoginProductTest
    {
        private const string Login = "LoginWithWebAddressClientNameUserNamePassword";
        private const string Void = "/__VOID__/";
        private const string SyntheticPassword = "synthetic-qa-password";

        [Fact]
        public void CompanyLogin_RecordsItsOriginalCalls_UsesThe60SecondWait_AndCanCloseThenLoginAgain()
        {
            const string testName = "company-login-two-sessions";
            var fixture = new StockRunnerCase();
            string first = Page(fixture, "both-visible", false);
            string second = Page(fixture, "first-hidden", true);
            SlimRun run = fixture.Run(
                StockRunnerCase.Step("make", "chromenogui", testName),
                StockRunnerCase.Step("call", Login, first, "company", "qa-user", SyntheticPassword),
                StockRunnerCase.Step("call", "HWidgetElementIdentifiedBySetText", "Editor", "Field", "name", "Ada"),
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#Editor-Field-name", "value"),
                StockRunnerCase.Step("call", "HWidgetClickOnElementIdentifiedBy", "Editor", "Button", "verify"),
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#status", "textContent"),
                StockRunnerCase.Step("call", "Close"),
                StockRunnerCase.Step("call", Login, second, "company", "qa-user", SyntheticPassword),
                StockRunnerCase.Step("call", "Close"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Completed(run);
            Assert.Equal(11, run.Answers.Length);
            foreach (int at in new[] { 1, 2, 4, 6, 7, 8, 10 }) Assert.Equal(Void, run.Answers[at]);
            Assert.Equal("Ada", run.Answers[3]);
            Assert.Equal("clicked", run.Answers[5]);
            Assert.Equal("Released: Succeeded", run.Answers[9]);

            List<JsonElement> commands = Commands(fixture, testName);
            JsonElement[] login = commands.Where(command =>
                Meaning(command).GetProperty("originalCommand").GetString() == Login).ToArray();
            Assert.Equal(16, login.Length);
            AssertLogin(login.Take(8).ToArray(), first, SyntheticPassword);
            AssertLogin(login.Skip(8).ToArray(), second, SyntheticPassword);
            Assert.Equal(2, commands.Count(command =>
                Meaning(command).GetProperty("originalCommand").GetString() == "Close"));
            Assert.Contains(commands, command => Meaning(command).GetProperty("originalCommand").GetString()
                == "HWidgetClickOnElementIdentifiedBy");
            Assert.Contains(commands, command => Meaning(command).GetProperty("originalCommand").GetString()
                == "HWidgetElementIdentifiedBySetText");
        }

        [Fact]
        public void CompanyLogin_RefusesWrongCredentials_WhenNoSuccessToolbarAppears_AndStillEndsAndCleansUp()
        {
            const string testName = "company-login-wrong-password";
            const string wrong = "wrong-synthetic-password";
            var fixture = new StockRunnerCase();
            string page = Page(fixture, "wrong-password", false);
            SlimRun run = fixture.Run(
                StockRunnerCase.Step("make", "chromenogui", testName),
                StockRunnerCase.Step("call", Login, page, "company", "qa-user", wrong),
                StockRunnerCase.Step("call", "Close"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Completed(run);
            Assert.Equal(5, run.Answers.Length);
            Assert.StartsWith("__EXCEPTION__:", run.Answers[1], StringComparison.Ordinal);
            Assert.Contains("WaitCondition(feature toolbar visible): FailedContinue", run.Answers[1]);
            Assert.Equal(Void, run.Answers[2]);
            Assert.Equal("Released: Failed", run.Answers[3]);
            Assert.Equal(Void, run.Answers[4]);

            JsonElement[] login = Commands(fixture, testName).Where(command =>
                Meaning(command).GetProperty("originalCommand").GetString() == Login).ToArray();
            Assert.Equal(8, login.Length);
            AssertLogin(login, page, wrong);
            Assert.Equal("WaitExpired", login[7].GetProperty("result").GetProperty("kind").GetString());
            Assert.Equal("None", login[7].GetProperty("uncertainty").GetString());
            Assert.True(long.Parse(login[7].GetProperty("result").GetProperty("observations")
                .GetProperty("elapsedTicks").GetString(), CultureInfo.InvariantCulture) >= TimeSpan.FromSeconds(30).Ticks);
        }

        //◆ RequireVisibleWithin's own WaitCondition/Verification/visible/v1 crossing, with its own line-local
        //◆ OperationTimeout (REQ-021's existing range), ahead of the rest of CompanyLogin's shared helpers.
        [Fact]
        public void RequireVisibleWithin_PassesOnAnAlreadyVisibleTarget_AndStopsOnlyWhenItsOwnWaitGenuinelyExpires()
        {
            const string testName = "company-require-visible-within";
            const string sourcePage = "require-visible-page";
            const string sourceGroup = "require-visible-group";
            var fixture = new StockRunnerCase();
            string page = Page(fixture, "require-visible", false);
            SlimRun run = fixture.Run(
                StockRunnerCase.Step("make", "chromenogui", testName),
                StockRunnerCase.Step("call", Login, page, "company", "qa-user", SyntheticPassword),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", sourcePage, "1", sourceGroup,
                    "RequireVisibleWithin", "#Client_FeatureToolbar_0\t2000"),
                StockRunnerCase.Step("call", "HWidgetElementIdentifiedBySetText", "Editor", "Field", "name", "Ada"),
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#Editor-Field-name", "value"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", sourcePage, "2", sourceGroup,
                    "RequireVisibleWithin", "#does-not-exist-element\t100"),
                StockRunnerCase.Step("call", "HWidgetClickOnElementIdentifiedBy", "Editor", "Button", "verify"),
                StockRunnerCase.Step("call", "Close"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Completed(run);
            Assert.Equal(10, run.Answers.Length);
            Assert.Equal(Void, run.Answers[1]);
            //◆ Already visible, so this one passes immediately; the next row runs under the ambient 10 s
            //◆ default, never under this line's own 2000 ms setting.
            Assert.StartsWith("Passed: ", run.Answers[2]);
            Assert.Equal(Void, run.Answers[3]);
            Assert.Equal("Ada", run.Answers[4]);
            //◆ A real missing target and a real, economical 100 ms cutoff: a genuine WaitExpired, never
            //◆ simulated, and this one spelling's own non-Passed reply now stops the script.
            Assert.StartsWith(SlimException, run.Answers[5]);
            Assert.Contains("FailedContinue", run.Answers[5]);
            //◆ The dependent click is never sent: the row latch refused it before dispatch.
            Assert.StartsWith(SlimException, run.Answers[6]);
            Assert.Contains("an earlier row stopped the script; nothing was sent", run.Answers[6]);
            Assert.StartsWith(SlimException, run.Answers[7]);
            Assert.Contains("an earlier row stopped the script; nothing was sent", run.Answers[7]);
            //◆ End and Dispose still run normally despite the stop (Status, not ContinueScript, is what
            //◆ _supportedCompletionFailed tracked, so the stop itself adds no second failure here).
            Assert.Equal("Released: Failed", run.Answers[8]);
            Assert.Equal(Void, run.Answers[9]);

            List<JsonElement> commands = Commands(fixture, testName);
            JsonElement[] waits = commands.Where(command =>
                Meaning(command).GetProperty("originalCommand").GetString() == "RequireVisibleWithin").ToArray();
            Assert.Equal(2, waits.Length);
            Assert.Equal("WaitCondition", Meaning(waits[0]).GetProperty("intent").GetString());
            Assert.Equal("Verification", Meaning(waits[0]).GetProperty("waitIntent").GetString());
            Assert.Equal(new[] { "RequireVisibleWithin", "#Client_FeatureToolbar_0", "2000" },
                Meaning(waits[0]).GetProperty("originalFields").EnumerateArray().Select(c => c.GetString()).ToArray());
            Assert.Equal(TimeSpan.FromMilliseconds(2000).Ticks.ToString(CultureInfo.InvariantCulture),
                Meaning(waits[0]).GetProperty("effectiveTimeoutTicks").GetString());
            Assert.Equal("Succeeded", waits[0].GetProperty("result").GetProperty("kind").GetString());

            Assert.Equal(new[] { "RequireVisibleWithin", "#does-not-exist-element", "100" },
                Meaning(waits[1]).GetProperty("originalFields").EnumerateArray().Select(c => c.GetString()).ToArray());
            Assert.Equal(TimeSpan.FromMilliseconds(100).Ticks.ToString(CultureInfo.InvariantCulture),
                Meaning(waits[1]).GetProperty("effectiveTimeoutTicks").GetString());
            Assert.Equal("WaitExpired", waits[1].GetProperty("result").GetProperty("kind").GetString());
            Assert.Equal("None", waits[1].GetProperty("uncertainty").GetString());
            Assert.True(long.Parse(waits[1].GetProperty("result").GetProperty("observations")
                .GetProperty("elapsedTicks").GetString(), CultureInfo.InvariantCulture)
                >= TimeSpan.FromMilliseconds(50).Ticks);

            //◆ An ordinary (non-prerequisite) Verification mismatch is unaffected: the Login toolbar wait's own
            //◆ FailedContinue in the wrong-credentials Fact above still continues to its own Close row, proving
            //◆ this change touches only the one RequireVisibleWithin spelling.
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

        private static void AssertLogin(JsonElement[] commands, string page, string password)
        {
            string[] intents =
            {
                "EstablishSession", "ReplaceText", "ActivateTarget", "ReplaceText",
                "ActivateTarget", "ReplaceText", "ActivateTarget", "WaitCondition"
            };
            for (int at = 0; at < commands.Length; at++)
            {
                JsonElement meaning = Meaning(commands[at]);
                Assert.Equal(intents[at], meaning.GetProperty("intent").GetString());
                Assert.Equal(new[] { Login, page, "company", "qa-user", password },
                    meaning.GetProperty("originalFields").EnumerateArray().Select(cell => cell.GetString()).ToArray());
            }
            Assert.Equal("600000000", Meaning(commands[7]).GetProperty("effectiveTimeoutTicks").GetString());
            Assert.Equal("Verification", Meaning(commands[7]).GetProperty("waitIntent").GetString());
            JsonElement observed = commands[7].GetProperty("result").GetProperty("observations");
            Assert.True(long.Parse(observed.GetProperty("elapsedTicks").GetString(),
                CultureInfo.InvariantCulture) > 0);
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
                fixture.NewFile("company-final-wait.txt"), "--execution", execution, activation,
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

        private static string Page(StockRunnerCase fixture, string name, bool firstHidden)
        {
            string path = fixture.NewFile(name + ".html");
            string html = "<!doctype html><html><head><meta charset='utf-8'></head><body><div id='form'></div>"
                + "<div id='error'></div><script>"
                + "var stage=0,ids=['txtCompanyId','txtNewUserName','txtNewUserPass'],"
                + "values=['company','qa-user','" + SyntheticPassword + "'];"
                + "function form(){document.getElementById('form').innerHTML='<input id=\"'+ids[stage]"
                + "+'\" value=\"seed\"><button id=\"MainContent_loginUI_cmdLogin\" onclick=\"next()\">Next</button>';}"
                + "function next(){if(document.getElementById(ids[stage]).value!==values[stage])"
                + "{document.getElementById('error').textContent='bad credentials';return;}"
                + "stage++;if(stage<3){form();return;}"
                + "document.getElementById('form').innerHTML='<div id=\"Client_FeatureToolbar_0\""
                + (firstHidden ? " style=\"display:none\"" : "")
                + ">Toolbar</div><div id=\"DAYFORCE_GLOBAL_HEADER\">Ready</div>"
                + "<input id=\"Editor-Field-name\" value=\"seed\"><button id=\"Editor-Button-verify\" "
                + "onclick=\"document.getElementById(&quot;status&quot;).textContent=&quot;clicked&quot;\">Verify</button>"
                + "<div id=\"status\"></div>';}"
                + "form();</script></body></html>";
            File.WriteAllText(path, html, new UTF8Encoding(false));
            return new Uri(path).AbsoluteUri;
        }
    }
}
