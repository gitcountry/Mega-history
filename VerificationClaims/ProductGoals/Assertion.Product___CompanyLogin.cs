//◆ Scope: Proves the company Login facade through stock Slim, real Chrome, and the public command record.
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
        private const string SlimException = "__EXCEPTION__:";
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
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Attempt Close immediately after the failed login course.
            //◇   Because:    Its refusal distinguishes the shared stop latch from a course that allows another
            //◇               operation.
            Assert.StartsWith(SlimException, run.Answers[2], StringComparison.Ordinal);
            Assert.Contains("an earlier row stopped the script; nothing was sent", run.Answers[2]);
            Assert.Equal("Released: Failed", run.Answers[3]);
            Assert.Equal(Void, run.Answers[4]);

            List<JsonElement> commands = Commands(fixture, testName);
            Assert.Equal(8, commands.Count);
            Assert.All(commands, command => Assert.Equal(Login, Meaning(command).GetProperty("originalCommand").GetString()));
            AssertLogin(commands.ToArray(), page, wrong);
            Assert.Equal("WaitExpired", commands[7].GetProperty("result").GetProperty("kind").GetString());
            Assert.Equal("None", commands[7].GetProperty("uncertainty").GetString());
            Assert.True(long.Parse(commands[7].GetProperty("result").GetProperty("observations")
                .GetProperty("elapsedTicks").GetString(), CultureInfo.InvariantCulture) >= TimeSpan.FromSeconds(30).Ticks);
        }

        [Fact]
        public void CompanyLogin_UsesTheStageStepTimeoutOnTheNextBegin_AndLeavesOrdinaryRowsAmbient()
        {
            const string runName = "company-login-settings";
            const string firstTest = "company-login-slow-ambient";
            const string secondTest = "company-login-slow-configured";
            const string firstAttempt = "settings-attempt-1";
            const string firstBegan = "first-began";
            const int markerBoundMs = 60000;
            StockRunnerCase fixture = StockRunnerCase.OwnStage();
            string settings = Path.GetDirectoryName(fixture.Deployment) + ".fixture.settings";
            Assert.False(File.Exists(settings));
            string first = Page(fixture, firstTest, false, firstClickDelayMs: 15000);
            string second = Page(fixture, secondTest, false, firstClickDelayMs: 15000);
            string marker = fixture.NewFile("fixture-settings-edited.txt");
            string nonce = Guid.NewGuid().ToString("N");
            StockRunnerAfterLabelObserver observer = null;
            SlimRun run;
            try
            {
                run = fixture.Run(fixture.CompleteEnvironment(),
                    report => observer = new StockRunnerAfterLabelObserver(fixture, fixture.CompleteEnvironment(),
                        report, firstBegan, markerBoundMs, marker, nonce, runName, firstTest, firstAttempt,
                        (runner, read, execution, activation) => File.WriteAllText(settings,
                            "MEGA-FIXTURE-SETTINGS-V1\r\nlogin-step-timeout-ms=30000\r\nend\r\n",
                            new UTF8Encoding(true))),
                    StockRunnerCase.Step("make-as", "first"),
                    StockRunnerCase.Step("call-as", "first", "BeginExecution", firstAttempt, "",
                        "settings-invocation-1", runName, firstTest, "", "", ""),
                    StockRunnerCase.Step("observe-clock", firstBegan),
                    StockRunnerCase.Step("await-marker", marker, nonce,
                        markerBoundMs.ToString(CultureInfo.InvariantCulture)),
                    StockRunnerCase.Step("call-as", "first", Login, first, "company", "qa-user", SyntheticPassword),
                    StockRunnerCase.Step("call-as", "first", "HGetElementAttributeAndAttributeName",
                        "#DAYFORCE_GLOBAL_HEADER", "textContent"),
                    StockRunnerCase.Step("call-as", "first", "EndExecution"),
                    StockRunnerCase.Step("call-as", "first", "Dispose"),
                    StockRunnerCase.Step("make-as", "second"),
                    StockRunnerCase.Step("call-as", "second", "BeginExecution", "settings-attempt-2", "",
                        "settings-invocation-2", runName, secondTest, "", "", ""),
                    StockRunnerCase.Step("call-as", "second", Login, second, "company", "qa-user", SyntheticPassword),
                    StockRunnerCase.Step("call-as", "second", "HGetElementAttributeAndAttributeName",
                        "#DAYFORCE_GLOBAL_HEADER", "textContent"),
                    StockRunnerCase.Step("call-as", "second", "EndExecution"),
                    StockRunnerCase.Step("call-as", "second", "Dispose"));
            }
            finally
            {
                if (observer != null)
                {
                    observer.Stop();
                    observer.Join(30000);
                }
                File.Delete(settings);
            }

            Completed(run);
            Assert.Equal(12, run.Answers.Length);
            Assert.StartsWith(SlimException, run.Answers[2]);
            Assert.Contains("ActivateTarget(cmdLogin after client)", run.Answers[2]);
            Assert.StartsWith(SlimException, run.Answers[3]);
            Assert.Contains("an earlier row stopped the script; nothing was sent", run.Answers[3]);
            Assert.Equal("Released: Failed", run.Answers[4]);
            Assert.Equal(Void, run.Answers[5]);
            Assert.Equal(Void, run.Answers[8]);
            Assert.Equal("Ready", run.Answers[9]);
            Assert.Equal("Released: Succeeded", run.Answers[10]);
            Assert.Equal(Void, run.Answers[11]);

            List<JsonElement> ambient = Commands(fixture, firstTest, includeUncertain: true);
            Assert.Equal(3, ambient.Count);
            JsonElement expired = ambient[2];
            Assert.Equal("ActivateTarget", Meaning(expired).GetProperty("intent").GetString());
            Assert.Equal("100000000", Meaning(expired).GetProperty("effectiveTimeoutTicks").GetString());
            JsonElement result = expired.GetProperty("result");
            JsonElement observations = (result.ValueKind == JsonValueKind.Null ? expired : result)
                .GetProperty("observations");
            Assert.Contains(observations.GetProperty("providerCode").GetString(),
                new[] { "call:Expired", "call:timeout" });
            Assert.False(observations.GetProperty("effectObserved").GetBoolean());

            List<JsonElement> configured = Commands(fixture, secondTest);
            Assert.Equal(9, configured.Count);
            AssertLogin(configured.Take(8).ToArray(), second, SyntheticPassword);
            Assert.All(configured.Take(7), command =>
            {
                JsonElement meaning = Meaning(command);
                Assert.Equal("300000000", meaning.GetProperty("effectiveTimeoutTicks").GetString());
                Assert.Equal(meaning.GetProperty("authoredId").GetString(),
                    meaning.GetProperty("timeoutSource").GetString());
            });
            JsonElement slow = configured[2].GetProperty("result").GetProperty("observations");
            Assert.True(long.Parse(slow.GetProperty("elapsedTicks").GetString(), CultureInfo.InvariantCulture)
                > TimeSpan.FromSeconds(10).Ticks);
            Assert.Equal("ObserveValue", Meaning(configured[8]).GetProperty("intent").GetString());
            Assert.Equal("100000000", Meaning(configured[8]).GetProperty("effectiveTimeoutTicks").GetString());
            Assert.Equal("product-default", Meaning(configured[8]).GetProperty("timeoutSource").GetString());
        }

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
                    "RequireVisibleWithin", "#Client_FeatureToolbar_0\t60000"),
                StockRunnerCase.Step("call", "HWidgetElementIdentifiedBySetText", "Editor", "Field", "name", "Ada"),
                StockRunnerCase.Step("call", "HGetElementAttributeAndAttributeName", "#Editor-Field-name", "value"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", sourcePage, "2", sourceGroup,
                    "RequireVisibleWithin", "#does-not-exist-element\t1000"),
                StockRunnerCase.Step("call", "HWidgetClickOnElementIdentifiedBy", "Editor", "Button", "verify"),
                StockRunnerCase.Step("call", "Close"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Completed(run);
            Assert.Equal(10, run.Answers.Length);
            Assert.Equal(Void, run.Answers[1]);
            Assert.StartsWith("Passed: ", run.Answers[2]);
            Assert.Equal(Void, run.Answers[3]);
            Assert.Equal("Ada", run.Answers[4]);
            Assert.StartsWith(SlimException, run.Answers[5]);
            Assert.Contains("FailedContinue", run.Answers[5]);
            Assert.StartsWith(SlimException, run.Answers[6]);
            Assert.Contains("an earlier row stopped the script; nothing was sent", run.Answers[6]);
            Assert.StartsWith(SlimException, run.Answers[7]);
            Assert.Contains("an earlier row stopped the script; nothing was sent", run.Answers[7]);
            Assert.Equal("Released: Failed", run.Answers[8]);
            Assert.Equal(Void, run.Answers[9]);

            List<JsonElement> commands = Commands(fixture, testName);
            Assert.Equal(Enumerable.Repeat(Login, 8).Concat(new[] { "RequireVisibleWithin",
                "HWidgetElementIdentifiedBySetText", "HGetElementAttributeAndAttributeName", "RequireVisibleWithin" }),
                commands.Select(command => Meaning(command).GetProperty("originalCommand").GetString()));

            JsonElement passed = commands[8];
            JsonElement ambient = Meaning(commands[9]);
            JsonElement failed = commands[11];
            Assert.Equal("WaitCondition", Meaning(passed).GetProperty("intent").GetString());
            Assert.Equal("Verification", Meaning(passed).GetProperty("waitIntent").GetString());
            Assert.Equal(new[] { "RequireVisibleWithin", "#Client_FeatureToolbar_0", "60000" },
                Meaning(passed).GetProperty("originalFields").EnumerateArray().Select(c => c.GetString()).ToArray());
            Assert.Equal("600000000", Meaning(passed).GetProperty("effectiveTimeoutTicks").GetString());
            Assert.Equal("1", Meaning(passed).GetProperty("timeoutSource").GetString());
            Assert.Equal("Succeeded", passed.GetProperty("result").GetProperty("kind").GetString());
            Assert.Equal("100000000", ambient.GetProperty("effectiveTimeoutTicks").GetString());
            Assert.Equal("product-default", ambient.GetProperty("timeoutSource").GetString());

            Assert.Equal(new[] { "RequireVisibleWithin", "#does-not-exist-element", "1000" },
                Meaning(failed).GetProperty("originalFields").EnumerateArray().Select(c => c.GetString()).ToArray());
            Assert.Equal(sourcePage, Meaning(failed).GetProperty("page").GetString());
            Assert.Equal(sourceGroup, Meaning(failed).GetProperty("group").GetString());
            Assert.Equal(2, Meaning(failed).GetProperty("row").GetInt32());
            Assert.Equal("10000000", Meaning(failed).GetProperty("effectiveTimeoutTicks").GetString());
            Assert.Equal("WaitExpired", failed.GetProperty("result").GetProperty("kind").GetString());
            Assert.Equal("None", failed.GetProperty("uncertainty").GetString());
            Assert.True(long.Parse(failed.GetProperty("result").GetProperty("observations")
                .GetProperty("elapsedTicks").GetString(), CultureInfo.InvariantCulture)
                >= TimeSpan.FromMilliseconds(500).Ticks);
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

        private static List<JsonElement> Commands(StockRunnerCase fixture, string testName,
            bool includeUncertain = false)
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
                fixture.NewFile(testName + "-final-wait.txt"), "--execution", execution, activation,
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
                        && (command.GetProperty("result").ValueKind != JsonValueKind.Null
                            || (includeUncertain && command.GetProperty("stage").GetString() == "Uncertain")))
                        commands.Add(command.Clone());
                }
            }
            return commands;
        }

        private static string Page(StockRunnerCase fixture, string name, bool firstHidden, int firstClickDelayMs = 0)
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
                + "form();"
                + (firstClickDelayMs == 0 ? "" : "var button=document.getElementById('MainContent_loginUI_cmdLogin');"
                    + "var company=document.getElementById(ids[0]);button.disabled=true;"
                    + "company.addEventListener('input',enableAfterCompany);"
                    + "function enableAfterCompany(){if(company.value!==values[0])return;"
                    + "company.removeEventListener('input',enableAfterCompany);"
                    + "setTimeout(function(){button.disabled=false;},"
                    + firstClickDelayMs.ToString(CultureInfo.InvariantCulture) + ");}")
                + "</script></body></html>";
            File.WriteAllText(path, html, new UTF8Encoding(false));
            return new Uri(path).AbsoluteUri;
        }
    }
}
