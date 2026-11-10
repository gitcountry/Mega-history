//◆ Scope: Proves one merged failure video from real authored rows with the optional capture tail off and on.
//◆ Best-known arts: paired real-path acceptance; independent time and artifact assertions.
//◇ Minimal sufficiency: stock runner, one local page and public review replace a separate browser or media harness.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class FailureVideoTailProductTest
    {
        private const int TailMilliseconds = 1500;

        [Fact]
        public void StockRunner_ContinuesPastAFailure_AndPublishesOneMergedVideoThroughTheBlockingTail()
        {
            var omitted = RunArm(enabled: false);
            var enabled = RunArm(enabled: true);
            Exception omittedFailure = Xunit.Record.Exception(() => ProveTail(omitted, enabled: false));
            Exception enabledFailure = Xunit.Record.Exception(() => ProveTail(enabled, enabled: true));
            Assert.True(omittedFailure == null && enabledFailure == null,
                "Omitted arm: " + omittedFailure + "\nEnabled arm: " + enabledFailure);
        }

        private static (StockRunnerCase Runner, Dictionary<string, string> Environment, SlimRun Run) RunArm(bool enabled)
        {
            StockRunnerCase runner = StockRunnerCase.OwnStage();
            var settings = new List<string>(StockRunnerCase.EvidenceSettings);
            settings.Insert(settings.Count - 1, "obligation=FailureVideo,Required,ContinuedFailure");
            settings.Insert(settings.Count - 1, "obligation=FailureVideo,Required,BlockingFailure");
            if (enabled) settings.Insert(settings.Count - 1, "failure-tail-ms=1500");
            File.WriteAllText(runner.SettingsFile, string.Join("\n", settings) + "\n", new UTF8Encoding(false));
            File.AppendAllText(new Uri(runner.Page).LocalPath,
                "<style>#panel{background:#0060a0;color:white;font:48px sans-serif;padding:1em}"
                + ".painted{animation:paint .7s linear infinite alternate}"
                + "@keyframes paint{from{transform:translateX(0);background:#a80000}"
                + "to{transform:translateX(120px);background:#008000}}</style>"
                + "<div id=panel>Before failure</div><button id=paint onclick=\""
                + "const p=document.getElementById('panel');p.textContent='AFTER FAILURE';"
                + "p.className='painted'\">Paint</button>"
                + "<button class=ambiguous>One</button><button class=ambiguous>Two</button>"
                + "<p id=ready hidden>Ready</p><script>setTimeout(() => "
                + "document.getElementById('ready').hidden = false, 750);</script>",
                new UTF8Encoding(false));
            Dictionary<string, string> environment = runner.CompleteEnvironment();

            SlimRun run = runner.Run(environment,
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "tail-attempt", "", "tail-invocation",
                    "tail-runner", "tail-script", "", "", ""),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                Row("1", "EstablishSession", runner.Page),
                Row("2", "WaitCondition", "#ready\tNeutral\tvisible/v1"),
                Row("3", "SetOperationTimeout", "\t2000"),
                Row("4", "SetVerificationPoint", ""),
                Row("5", "VerifyProperty", "#greeting\ttext\tNever on this page"),
                Row("6", "ActivateTarget", "#paint"),
                Row("7", "ActivateTarget", ".ambiguous"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));
            return (runner, environment, run);
        }

        private static void ProveTail((StockRunnerCase Runner, Dictionary<string, string> Environment, SlimRun Run) arm,
            bool enabled)
        {
            StockRunnerCase runner = arm.Runner;
            Dictionary<string, string> environment = arm.Environment;
            SlimRun run = arm.Run;
            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            Assert.Equal(12, run.Answers.Length);
            Assert.Equal("Passed: ", run.Answers[3]);
            Assert.Equal("Passed: ", run.Answers[4]);
            Assert.Equal("Passed: ", run.Answers[6]);
            Assert.Contains("FailedContinue:", run.Answers[7]);
            Assert.Equal("Passed: ", run.Answers[8]);
            Assert.Contains("FailedStop:", run.Answers[9]);
            Assert.Equal("Released: Failed", run.Answers[10]);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            string execution = run.Answers[2];
            JsonElement located = Read(runner, environment, "--mega-review", "locate", "--execution", execution,
                "--max-items", "2", "--max-bytes", "1048576", "--format", "json");
            JsonElement item = Assert.Single(located.GetProperty("items").EnumerateArray());
            JsonElement binding = item.GetProperty("binding");
            Assert.Equal(execution, binding.GetProperty("executionId").GetString());
            string activation = binding.GetProperty("activationId").GetString();
            JsonElement capture = item.GetProperty("activation").GetProperty("policy").GetProperty("terms")
                .GetProperty("capture");
            Assert.Equal(enabled, capture.TryGetProperty("failureTailTicks", out JsonElement persistedTail));
            long tailTicks = TimeSpan.FromMilliseconds(TailMilliseconds).Ticks;
            if (enabled) Assert.Equal(tailTicks, Tick(persistedTail));

            CommandRun wait = runner.Command(environment, "--mega-final-wait", "--report-file",
                runner.NewFile("failure-tail-final-wait.txt"), "--execution", execution, activation,
                "--timeout-seconds", "45", "--poll-ms", "250");
            Assert.True(wait.Launch.NormalCompletion && wait.Launch.SingleProcess, wait.Describe());
            Assert.Equal(0, wait.Launch.ExitCode);
            List<JsonElement> rows = ReadRows(runner, environment, execution, activation);
            JsonElement[] triggers = Group(rows, "triggers");
            JsonElement continued = Assert.Single(triggers.Where(IsContinued));
            long soft = Receipt(continued.GetProperty("observed"));
            JsonElement blocking = Assert.Single(triggers.Where(item_ => item_.GetProperty("class").GetString()
                == "BlockingFailure"));
            long hard = Receipt(blocking.GetProperty("observed"));

            JsonElement[] timeline = Group(rows, "timeline");
            Assert.DoesNotContain(timeline, entry => entry.GetProperty("lifecycle").ValueKind != JsonValueKind.Null
                && entry.GetProperty("lifecycle").GetProperty("kind").GetString() == "Deadline");
            Assert.Contains(timeline.Select(entry => entry.GetProperty("command")), command =>
                command.ValueKind != JsonValueKind.Null && command.GetProperty("result").ValueKind != JsonValueKind.Null
                && command.GetProperty("admission").GetProperty("meaning").GetProperty("originalTarget").GetString()
                    == "#ready"
                && command.GetProperty("result").GetProperty("kind").GetString() == "Succeeded");
            Assert.Contains(timeline.Select(entry => entry.GetProperty("command")), command =>
                command.ValueKind != JsonValueKind.Null && command.GetProperty("result").ValueKind != JsonValueKind.Null
                && command.GetProperty("admission").GetProperty("meaning").GetProperty("originalTarget").GetString()
                    == ".ambiguous"
                && command.GetProperty("result").GetProperty("observations").GetProperty("providerCode").GetString()
                    == "target-duplicate");
            JsonElement[] admissions = timeline.Select(entry => entry.GetProperty("command"))
                .Where(command => command.ValueKind != JsonValueKind.Null).Select(command => command.GetProperty("admission"))
                .Where(admission => admission.GetProperty("meaning").GetProperty("originalTarget").GetString() == "#paint")
                .ToArray();
            Assert.NotEmpty(admissions);
            long paint = Receipt(admissions[0].GetProperty("started"));
            Assert.True(soft <= paint && paint < soft + tailTicks);

            JsonElement jobEntry = Assert.Single(Group(rows, "jobs"));
            JsonElement job = jobEntry.GetProperty("job");
            Assert.Equal(hard + (enabled ? tailTicks : 0), Tick(job.GetProperty("lastTick")));
            JsonElement[] index = Group(rows, "index");
            JsonElement[] inputs = index.Where(entry => entry.GetProperty("role").GetString() == "VideoInput").ToArray();
            string[] memberships = inputs.SelectMany(input => input.GetProperty("windowIds").EnumerateArray()
                .Select(window => input.GetProperty("identity").GetString() + "/" + window.GetString())).ToArray();
            Assert.NotEmpty(memberships);
            Assert.Equal(memberships.Length, memberships.Distinct().Count());
            Assert.Contains(inputs.GroupBy(input => input.GetProperty("rawFrame").GetProperty("identity").GetString()),
                membership => membership.SelectMany(input => input.GetProperty("windowIds").EnumerateArray())
                    .Select(window => window.GetString()).Distinct().Count() == 2);
            string continuedWindow = WindowForTrigger(continued, inputs);
            string blockingWindow = WindowForTrigger(blocking, inputs);
            Assert.NotEqual(continuedWindow, blockingWindow);
            Assert.Equal(new[] { blockingWindow, continuedWindow }.OrderBy(id => id, StringComparer.Ordinal),
                job.GetProperty("windowIds").EnumerateArray().Select(id => id.GetString())
                    .OrderBy(id => id, StringComparer.Ordinal));
            JsonElement[] frames = inputs.Select(entry => entry.GetProperty("rawFrame")).ToArray();
            Assert.NotEmpty(frames);
            JsonElement[] after = inputs.Where(input => NamesWindow(input, blockingWindow))
                .Select(input => input.GetProperty("rawFrame"))
                .Where(frame => Receipt(frame.GetProperty("represented")) > hard).ToArray();
            if (enabled)
            {
                Assert.NotEmpty(after);
                JsonElement[] beforePaint = frames.Where(frame => Receipt(frame.GetProperty("represented")) < paint).ToArray();
                Assert.NotEmpty(beforePaint);
                string beforeDigest = beforePaint[0].GetProperty("content").GetProperty("sha256").GetString();
                Assert.Contains(after, frame => frame.GetProperty("representation").GetString() == "Observed"
                    && frame.GetProperty("content").GetProperty("sha256").GetString() != beforeDigest);
            }
            else Assert.DoesNotContain(frames, frame => Receipt(frame.GetProperty("represented")) > hard);
            Assert.Equal("Completed", jobEntry.GetProperty("progress").GetProperty("standing").GetString());
            JsonElement artifact = Assert.Single(index.Where(entry => entry.GetProperty("role").GetString()
                == "VideoOutput")).GetProperty("artifact");
            string path = Path.Combine(runner.DataRoot, execution.ToLowerInvariant(),
                artifact.GetProperty("relativePath").GetString());
            byte[] bytes = File.ReadAllBytes(path);
            Assert.True(bytes.Length > 12);
            Assert.Equal("ftyp", Encoding.ASCII.GetString(bytes, 4, 4));
            using (SHA256 hash = SHA256.Create())
                Assert.Equal(artifact.GetProperty("content").GetProperty("sha256").GetString(),
                    BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant());
            File.WriteAllLines(runner.NewFile("failure-tail-proof.txt"), new[] {
                enabled ? "tail: 1500ms" : "tail: omitted", "video: " + path, "continued: " + soft,
                "paint admission: " + paint, "blocking: " + hard, "job first: " + job.GetProperty("firstTick").GetString(),
                "job last: " + job.GetProperty("lastTick").GetString(), "blocking window: " + blockingWindow,
                "post-blocking frame ticks: " + string.Join(",", after.Select(frame =>
                    frame.GetProperty("represented").GetProperty("receiptTick").GetString()))
            });
        }

        private static string WindowForTrigger(JsonElement trigger, JsonElement[] inputs)
        {
            string command = trigger.GetProperty("command").GetRawText();
            string window = Assert.Single(inputs.Where(input => input.GetProperty("commands").EnumerateArray()
                .Any(reference => reference.GetRawText() == command)).SelectMany(input =>
                input.GetProperty("windowIds").EnumerateArray()).Select(id => id.GetString()).Distinct());
            JsonElement direct = trigger.GetProperty("windowIds");
            if (direct.ValueKind != JsonValueKind.Null) Assert.Equal(window, Assert.Single(direct.EnumerateArray()).GetString());
            return window;
        }

        private static bool NamesWindow(JsonElement input, string window)
        { return input.GetProperty("windowIds").EnumerateArray().Any(id => id.GetString() == window); }

        private static List<JsonElement> ReadRows(StockRunnerCase runner, Dictionary<string, string> environment,
            string execution, string activation)
        {
            var pages = new List<JsonElement>();
            var cursors = new HashSet<string>(StringComparer.Ordinal);
            string source = null;
            string after = null;
            for (int page = 0; page < 8; page++)
            {
                var arguments = new List<string> { "--mega-review", "rows", "--execution", execution,
                    "--activation", activation, "--max-items", "200", "--max-bytes", "1048576", "--format", "json" };
                if (after != null) { arguments.Add("--after"); arguments.Add(after); }
                JsonElement answer = Read(runner, environment, arguments.ToArray());
                Assert.Equal("None", answer.GetProperty("fault").GetString());
                string pageSource = answer.GetProperty("source").GetRawText();
                if (source == null) source = pageSource;
                else Assert.Equal(source, pageSource);
                string status = answer.GetProperty("status").GetString();
                Assert.Contains(status, new[] { "Found", "Partial" });
                pages.Add(answer);
                after = answer.GetProperty("after").GetString();
                if (after == null)
                {
                    Assert.Equal("Found", status);
                    return pages;
                }
                Assert.False(string.IsNullOrEmpty(after));
                Assert.True(cursors.Add(after), "the rows continuation did not advance");
            }
            throw new InvalidOperationException("the owned short course exceeded eight rows pages");
        }

        private static JsonElement[] Group(List<JsonElement> pages, string key)
        {
            return pages.Select(page => page.GetProperty(key)).Where(group => group.ValueKind == JsonValueKind.Array)
                .SelectMany(group => group.EnumerateArray()).ToArray();
        }

        private static bool IsContinued(JsonElement trigger)
        { return trigger.GetProperty("class").GetString() == "ContinuedFailure"; }

        private static string Row(string number, string command, string input)
        { return StockRunnerCase.Step("call", "ExecuteAuthoredRow", "FailureVideoTail", number, "Tail", command, input); }

        private static JsonElement Read(StockRunnerCase runner, Dictionary<string, string> environment,
            params string[] arguments)
        {
            CommandRun read = runner.Command(environment, arguments);
            Assert.True(read.Launch.NormalCompletion && read.Launch.SingleProcess, read.Describe());
            Assert.Equal(0, read.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(read.Output))
                return document.RootElement.GetProperty("answer").Clone();
        }

        private static long Receipt(JsonElement observed) { return Tick(observed.GetProperty("receiptTick")); }
        private static long Tick(JsonElement ticks) { return long.Parse(ticks.GetString(), CultureInfo.InvariantCulture); }
    }
}
