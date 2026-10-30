// ◆ Actual stock FitSharp → channel 2 → C → B → owned Chrome reads, recorded and read through the shipping rows view.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class BrowserReadSelectionProductTest
    {
        [Fact]
        public void StockRunner_NeutralWaitExpiresNormally_AndLaterProgressEndsSucceeded()
        {
            var live = new StockRunnerCase();
            Console.WriteLine("neutral-only-case-root: " + Path.GetDirectoryName(live.DataRoot));
            string page = live.NewFile("neutral-only.html");
            File.WriteAllText(page, "<!doctype html><meta charset=utf-8><div id=hidden style='display:none'>hidden</div><p id=healthy>ready</p>", new UTF8Encoding(false));
            var rows = new[]
            {
                new[] { "SetOperationTimeout", "\t60000" },
                new[] { "EstablishSession", new Uri(page).AbsoluteUri },
                new[] { "SetOperationTimeout", "\t1500" },
                new[] { "WaitCondition", "#hidden\tNeutral\tvisible/v1" },
                new[] { "SetOperationTimeout", "\t60000" },
                new[] { "VerifyProperty", "#healthy\ttext\tready" },
                new[] { "EndSession", "" },
            };
            var steps = new List<string>
            {
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "attempt-neutral", "", "invocation-neutral", "runner-neutral", "script-neutral", "", "", ""),
            };
            for (int i = 0; i < rows.Length; i++)
            {
                steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Neutral", (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), "group", rows[i][0], rows[i][1]));
                if (rows[i][0] == "EstablishSession") steps.Add(StockRunnerCase.Step("observe"));
            }
            steps.Add(StockRunnerCase.Step("call", "EndExecution"));
            steps.Add(StockRunnerCase.Step("call", "Dispose"));
            SlimRun run = live.Run(steps.ToArray());
            Assert.True(run.Launch.NormalCompletion && run.Transport == null && run.RunnerExit == "0" && run.Drained && run.Answers.Length == steps.Count - 1, run.Describe());
            Assert.All(run.Answers, answer => Assert.False(answer.StartsWith("__EXCEPTION__:", StringComparison.Ordinal), answer));
            for (int i = 0; i < rows.Length; i++)
                if (i == 3) Assert.Equal("Neutral: ", run.Answers[i + 2]);
                else Assert.StartsWith("Passed: ", run.Answers[i + 2]);
            Assert.StartsWith("Released: Succeeded", run.Answers[rows.Length + 2]);
            Assert.Equal("/__VOID__/", run.Answers[rows.Length + 3]);
            SlimObservation open = Assert.Single(run.Observations);
            Assert.Contains(open.Members, member => string.Equals(member.Image, PinnedBrowserImage.Image, StringComparison.OrdinalIgnoreCase));
            Assert.Contains(open.Members, member => string.Equals(member.Image, ShippingRuntimeCommand.ExecutablePath, StringComparison.OrdinalIgnoreCase));
            LocatedExecution execution = live.Locate().ByReferences("run runner-neutral, test script-neutral, attempt attempt-neutral");
            Assert.NotNull(execution);
            CommandRun view = live.Command("--mega-review", "rows", "--execution", execution.ExecutionId, execution.ActivationId, "--max-items", "100");
            Assert.True(view.Launch.NormalCompletion && view.Launch.ExitCode == 0, view.Describe());
            var commands = TimelineText.Commands(view.Output);
            Assert.Equal(rows.Length, commands.Count);
            Assert.All(commands, command => Assert.Equal("0", command.Fact["soft-failures"].Value));
            Assert.Equal("Neutral", commands[3].Fact["classification"].Value);
            Assert.Equal("WaitExpired", commands[3].Fact["result"]["kind"].Value);
            Assert.Equal("false", Cells(commands[3]).Single()["actual"].Value);
            Assert.Equal("Succeeded", commands[5].Fact["result"]["kind"].Value);
            Assert.Equal("ready", Cells(commands[5]).Single()["actual"].Value);
            CommandRun overview = live.Command("--mega-review", "overview", "--execution", execution.ExecutionId, execution.ActivationId);
            Assert.True(overview.Launch.NormalCompletion && overview.Launch.ExitCode == 0, overview.Describe());
            Assert.Contains("overview: Found", overview.Output);
            Assert.Contains(" Succeeded, completeness ", overview.Output);
        }

        [Fact]
        public void StockRunner_ReadsTheRequestedFieldsAndNamedRow_AndKeepsWaitClassificationAndLaterProgress()
        {
            var live = new StockRunnerCase();
            Console.WriteLine("mixed-read-case-root: " + Path.GetDirectoryName(live.DataRoot));
            string page = live.NewFile("read-selection.html");
            const string raw = " raw Ω 𝄞 \n ";
            File.WriteAllText(page, "<!doctype html><meta charset=utf-8><input id=field value=' Value Ω 𝄞 '><p id=raw>" + raw + "</p><div id=hidden style='display:none'>ready</div><button id=show onclick=\"document.getElementById('hidden').style.display='block'\">show</button><table id=t><tr><th>Name</th><th>Id</th><th>Total</th></tr><tr><td>Beta</td><td>99</td><td>9</td></tr><tr><td> Alpha Ω </td><td>42</td><td>7</td></tr><tr><td>Empty key</td><td></td><td>0</td></tr></table>", new UTF8Encoding(false));
            var rows = new[]
            {
                new[] { "SetOperationTimeout", "\t60000", "Passed" },
                new[] { "EstablishSession", new Uri(page).AbsoluteUri, "Passed" },
                new[] { "VerifyProperty", "#field\ttext\t", "Passed" },
                new[] { "VerifyProperty", "#field\tvalue\t Value Ω 𝄞 ", "Passed" },
                new[] { "VerifyProperty", "#raw\ttext\t" + raw, "Passed" },
                new[] { "VerifyCollection", "#t\tId\t42\tTotal\t7\tName\t Alpha Ω ", "Passed" },
                new[] { "VerifyCollection", "#t\tId\t\tName\tEmpty key", "Passed" },
                new[] { "SetOperationTimeout", "\t300", "Passed" },
                new[] { "WaitCondition", "#hidden\tNeutral\tvisible/v1", "Neutral" },
                new[] { "WaitCondition", "#hidden\tVerification\tvisible/v1", "FailedContinue" },
                new[] { "VerifyCollection", "#t\tId\t42\tTotal\twrong total\tName\twrong name", "FailedContinue" },
                new[] { "SetOperationTimeout", "\t60000", "Passed" },
                new[] { "ActivateTarget", "#show", "Passed" },
                new[] { "WaitCondition", "#hidden\tVerification\tvisible/v1", "Passed" },
                new[] { "WaitCondition", "#hidden\tVerification\ttext_equals/v1\tready", "Passed" },
                new[] { "EndSession", "", "Passed" },
            };
            var steps = new List<string>
            {
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "attempt-core", "", "invocation-core", "runner-core", "script-core", "", "", ""),
            };
            for (int i = 0; i < rows.Length; i++)
            {
                steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", " Core Ω ", (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), " group ", rows[i][0], rows[i][1]));
                if (rows[i][0] == "EstablishSession") steps.Add(StockRunnerCase.Step("observe"));
            }
            steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Core", "17", "group", "VerifyProperty", "#raw\tunsupported\tanything"));
            steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Core", "18", "group", "Navigate", ""));
            steps.Add(StockRunnerCase.Step("call", "EndExecution"));
            steps.Add(StockRunnerCase.Step("call", "Dispose"));
            SlimRun run = live.Run(steps.ToArray());
            Assert.True(run.Launch.NormalCompletion && run.Transport == null && run.RunnerExit == "0" && run.Drained && run.Answers.Length == steps.Count - 1, run.Describe());
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i][2] == "Passed" || rows[i][2] == "Neutral") Assert.StartsWith(rows[i][2] + ": ", run.Answers[i + 2]);
                else Assert.Equal(rows[i][2] + ": ", ArgumentMessage(run.Answers[i + 2]));
            }
            Assert.Equal("Refused: unsupported Property field", ArgumentMessage(run.Answers[rows.Length + 2]));
            Assert.Equal("Refused: an earlier row stopped the script; nothing was sent", ArgumentMessage(run.Answers[rows.Length + 3]));
            Assert.StartsWith("Released: Failed", run.Answers[rows.Length + 4]);
            SlimObservation open = Assert.Single(run.Observations);
            Assert.Contains(open.Members, member => string.Equals(member.Image, PinnedBrowserImage.Image, StringComparison.OrdinalIgnoreCase));
            Assert.Contains(open.Members, member => string.Equals(member.Image, ShippingRuntimeCommand.ExecutablePath, StringComparison.OrdinalIgnoreCase));
            LocatedExecution execution = live.Locate().ByReferences("run runner-core, test script-core, attempt attempt-core");
            Assert.NotNull(execution);
            CommandRun view = live.Command("--mega-review", "rows", "--execution", execution.ExecutionId, execution.ActivationId, "--max-items", "100");
            Assert.True(view.Launch.NormalCompletion && view.Launch.ExitCode == 0, view.Describe());
            var commands = TimelineText.Commands(view.Output);
            Assert.Equal(rows.Length, commands.Count);
            for (int i = 0; i < rows.Length; i++)
            {
                Assert.Equal((i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), commands[i].Fact["meaning"]["authored-id"].Value);
                Assert.Equal(new[] { rows[i][0] }.Concat(rows[i][1].Split('\t')).ToArray(), commands[i].Fact["meaning"]["fields"].Items.Select(field => field.Value).ToArray());
                Assert.Equal(" Core Ω ", commands[i].Fact["meaning"]["page"].Value);
                Assert.Equal(" group ", commands[i].Fact["meaning"]["group"].Value);
            }
            Assert.Equal("TextContent", commands[2].Fact["meaning"]["read-selection"]["kind"].Value);
            Assert.Equal("ControlValue", commands[3].Fact["meaning"]["read-selection"]["kind"].Value);
            Assert.Equal("", Cells(commands[2]).Single()["actual"].Value);
            Assert.Equal(" Value Ω 𝄞 ", Cells(commands[3]).Single()["actual"].Value);
            Assert.Equal(raw, Cells(commands[4]).Single()["actual"].Value);
            TimelineNode selection = commands[5].Fact["meaning"]["read-selection"];
            Assert.Equal("TableRow", selection["kind"].Value);
            Assert.Equal("Id", selection["key-column"].Value);
            Assert.Equal("42", selection["row-key"].Value);
            Assert.Equal(new[] { "Total", "Name" }, selection["columns"].Items.Select(column => column.Value).ToArray());
            Assert.Equal(new[] { "Total", "Name" }, Cells(commands[5]).Select(cell => cell["column"].Value).ToArray());
            Assert.Equal(new[] { "7", " Alpha Ω " }, Cells(commands[5]).Select(cell => cell["actual"].Value).ToArray());
            Assert.All(Cells(commands[5]), cell => Assert.Equal("1", cell["row"].Value));
            Assert.Equal("42", Details(commands[5]).Single()["id"].Value);
            Assert.Equal("#t", Details(commands[5]).Single()["parent"].Value);
            Assert.Equal("", Details(commands[6]).Single()["id"].Value);
            Assert.Equal("", commands[6].Fact["meaning"]["read-selection"]["row-key"].Value);
            Assert.Equal("Neutral", commands[8].Fact["classification"].Value);
            Assert.Equal("WaitExpired", commands[8].Fact["result"]["kind"].Value);
            Assert.Equal("0", commands[8].Fact["soft-failures"].Value);
            Assert.Equal("ContinuationPermitted", commands[9].Fact["classification"].Value);
            Assert.Equal("WaitExpired", commands[9].Fact["result"]["kind"].Value);
            Assert.Equal("1", commands[9].Fact["soft-failures"].Value);
            Assert.Equal("false", Cells(commands[8]).Single()["actual"].Value);
            Assert.Equal("false", Cells(commands[9]).Single()["actual"].Value);
            Assert.Equal("true", Cells(commands[13]).Single()["actual"].Value);
            Assert.Equal("2", commands[10].Fact["soft-failures"].Value);
            Assert.Equal(2, Cells(commands[10]).Count());
            Assert.All(Cells(commands[10]), cell => Assert.Equal("false", cell["matched"].Value));
            Assert.Equal("Succeeded", commands[14].Fact["result"]["kind"].Value);
            Assert.Equal("Succeeded", commands[15].Fact["result"]["kind"].Value);

            // [Constraint] The unsupported qualifier stopped its fixture. Reach the malformed required Target on a
            //   fresh one; it creates no command fact or invented objective failure, and still releases its owned host
            //   normally.
            SlimRun target = live.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "attempt-target", "", "invocation-target", "runner-target", "script-target", "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "Core", "1", "group", "Navigate", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));
            Assert.True(target.Launch.NormalCompletion && target.Transport == null && target.RunnerExit == "0" && target.Drained && target.Answers.Length == 5, target.Describe());
            Assert.Equal("Refused: missing Target field for Navigate", ArgumentMessage(target.Answers[2]));
            Assert.StartsWith("Released: Succeeded", target.Answers[3]);
            Assert.Equal("/__VOID__/", target.Answers[4]);
            LocatedExecution targetExecution = live.Locate().ByReferences("run runner-target, test script-target, attempt attempt-target");
            Assert.NotNull(targetExecution);
            CommandRun targetRows = live.Command("--mega-review", "rows", "--execution", targetExecution.ExecutionId, targetExecution.ActivationId, "--max-items", "100");
            Assert.True(targetRows.Launch.NormalCompletion && targetRows.Launch.ExitCode == 0, targetRows.Describe());
            Assert.Empty(TimelineText.Commands(targetRows.Output));
        }

        // [Constraint] The real entry throws ArgumentException unless the typed row status is Passed or Neutral. Stock
        //   Slim wraps that in its exception answer. Require both layers and preserve the exact message, including
        //   trailing spaces.
        private static string ArgumentMessage(string answer)
        {
            Assert.StartsWith("__EXCEPTION__:", answer);
            const string marker = "System.ArgumentException: ";
            int at = answer.IndexOf(marker, StringComparison.Ordinal);
            Assert.True(at >= 0, answer);
            string message = answer.Substring(at + marker.Length);
            return message.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None)[0];
        }

        private static IEnumerable<TimelineNode> Details(TimelineCommand command) { return command.Fact["result"]["observations"]["details"].Items; }
        private static IEnumerable<TimelineNode> Cells(TimelineCommand command) { return Details(command).SelectMany(detail => detail["cells"].Items); }
    }
}
