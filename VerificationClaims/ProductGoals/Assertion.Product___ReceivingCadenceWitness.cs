//◆ Scope: Private measurement of receiving-policy stills, footage gaps and one stock runner under an owned burden.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Mega.Tests.TestFacilities.Controls_TestProcesses;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class ReceivingCadenceWitnessProductTest
    {
        //◆ Scope:
        //◆   Covers:     Exact answer/record/byte/settings and cleanup envelopes on the named candidate's shipping
        //◆               bytes. The saved observations measure incidence and current driver-call times.
        //◆   Excludes:   A baseline comparison, isolated screenshot overhead, physical crash attribution or universal
        //◆               coverage. Source-derived count predictions are judged outside this witness.
        [Fact]
        public void ReceivingCadence_RecordsStaticAndMovingCoursesUnderItsNamedBurden()
        {
            string output = Required("Q21_PROOF_OUT");
            Directory.CreateDirectory(output);
            string candidateBin = Required("Q21_CANDIDATE_BIN");
            string runtime = Path.Combine(candidateBin, "Runs_RuntimeCommands.Entry", ShippingRuntimeCommand.Executable);
            string fixture = Path.Combine(candidateBin, "Exposes_FitSharpFixture.Entry");
            var runner = new StockRunnerCase(PinnedStockRunner.Folder, fixture, runtime, true);
            byte[] settings = File.ReadAllBytes(Required("Q21_RECEIVING_SETTINGS"));
            File.WriteAllBytes(runner.SettingsFile, settings);
            string settingsSha = Hash(runner.SettingsFile);
            string stage = Path.GetDirectoryName(runner.Deployment);
            string fixtureSettings = stage + ".fixture.settings";
            Assert.False(File.Exists(fixtureSettings));
            Dictionary<string, string> environment = runner.CompleteEnvironment();
            var expected = new List<string>();
            var tests = new List<string[]>();
            var steps = new List<string>();
            string runId = "q21-" + Guid.NewGuid().ToString("N");
            string marker = Path.Combine(output, "runner-release.txt");
            string nonce = Guid.NewGuid().ToString("N");
            string pattern = new string('S', 8) + new string('M', 8) + "BP";
            string pageFile = new Uri(runner.Page).LocalPath;
            File.AppendAllText(pageFile,
                "<style>@keyframes m{from{transform:translateX(0)}to{transform:translateX(600px)}}"
                + "#b{width:120px;height:120px;background:#c33}"
                + ".moving #b{animation:m 1s linear infinite alternate}</style><div id=b></div>"
                + "<div id=panel>Before change</div><button id=paint onclick=\""
                + "document.getElementById('panel').textContent='AFTER CHANGE';"
                + "document.getElementById('changed').hidden=false\">Paint</button><p id=changed hidden>Changed</p>"
                + "<button class=ambiguous>One</button><button class=ambiguous>Two</button>"
                + "<script>if(location.search==='?motion=1')document.body.className='moving';</script>",
                new UTF8Encoding(false));
            for (int n = 0; n < pattern.Length; n++)
            {
                string id = (n + 1).ToString(CultureInfo.InvariantCulture);
                char kind = pattern[n];
                string script = "course-" + id + kind;
                tests.Add(new[] { id, kind.ToString(), script, "attempt-" + id });
                Add(steps, expected, id + "-make", "ok", "make");
                Add(steps, expected, id + "-begin", "ok", "call", "BeginExecution", "attempt-" + id,
                    "invocation-" + id, runId, script);
                Row(steps, expected, id, "1", "Passed: ", "EstablishSession",
                    runner.Page + (kind == 'M' ? "?motion=1" : ""));
                Row(steps, expected, id, "2", "Passed: ", "SetOperationTimeout", "\t2000");
                if (kind == 'S' || kind == 'M')
                {
                    steps.Add(StockRunnerCase.Step("pause", "750"));
                    Row(steps, expected, id, "3", "FailedContinue:", "VerifyProperty", "#greeting\ttext\twrong one");
                    Row(steps, expected, id, "4", "FailedContinue:", "VerifyProperty", "#greeting\ttext\twrong two");
                    Row(steps, expected, id, "5", "Passed: ", "ActivateTarget", "#paint");
                    Row(steps, expected, id, "6", "Passed: ", "WaitCondition", "#changed\tNeutral\tvisible");
                    Row(steps, expected, id, "7", "FailedContinue:", "VerifyProperty", "#greeting\ttext\twrong three");
                    Row(steps, expected, id, "8", "Passed: ", "VerifyProperty", "#panel\ttext\tAFTER CHANGE");
                }
                else if (kind == 'B')
                    Row(steps, expected, id, "3", "FailedStop:", "ActivateTarget", ".ambiguous");
                else Row(steps, expected, id, "3", "Passed: ", "VerifyProperty", "#greeting\ttext\tHello Mega");
                Add(steps, expected, id + "-end", kind == 'P' ? "=Released: Succeeded" : "=Released: Failed",
                    "call", "EndExecution");
                Add(steps, expected, id + "-dispose", "=/__VOID__/", "call", "Dispose");
            }
            steps.Add(StockRunnerCase.Step("observe-clock", "course-ended"));
            steps.Add(StockRunnerCase.Step("await-marker", marker, nonce, "600000"));
            File.WriteAllLines(Path.Combine(output, "steps.txt"), steps);
            File.WriteAllLines(Path.Combine(output, "course.txt"), new[] { "run " + runId,
                "pattern " + pattern, "data " + runner.DataRoot, "publication " + runner.PublicationRoot,
                "deployment " + runner.Deployment, "settings " + runner.SettingsFile,
                "settings-before " + settingsSha, "fixture-settings absent",
                "warning-scope public overview class-level; no per-window missing-extent claim",
                "frame-count public index lower bound; distinct positive sequences and image digests, not all admissions" });
            Bind(output, "before", fixture, runner.Deployment, Path.GetDirectoryName(runtime),
                Path.GetDirectoryName(runner.RuntimeImage));
            var failures = new List<Exception>();
            Task<SlimRun> running = null;
            SlimRun run = null;
            Process load = null;
            var reportReady = new TaskCompletionSource<string>();
            int command = 0;
            var bindings = new List<string[]>();
            try
            {
                string burden = Required("Q21_BURDEN");
                if (burden != "None")
                {
                    Assert.True(burden == "Idle" || burden == "Normal");
                    load = Process.Start(new ProcessStartInfo(Required("Q21_LOADGEN"), "22 " + burden + " 900")
                    { UseShellExecute = false, CreateNoWindow = true });
                    Assert.NotNull(load);
                    IntPtr pin = load.Handle;
                    File.WriteAllText(Path.Combine(output, "load-identity.txt"), load.Id + " "
                        + load.StartTime.ToUniversalTime().ToFileTimeUtc() + " handle " + pin
                        + " sha256 " + Hash(Required("Q21_LOADGEN")));
                    TimeSpan before = load.TotalProcessorTime;
                    var warm = Stopwatch.StartNew();
                    Thread.Sleep(1000);
                    SampleLoad(load, output, "admission");
                    Assert.Equal(burden, load.PriorityClass.ToString());
                    Assert.True(load.Threads.Count >= 23, "22 spin threads were not established");
                    double active = (load.TotalProcessorTime - before).TotalSeconds;
                    File.AppendAllText(Path.Combine(output, "load-samples.txt"), "warm wall "
                        + warm.Elapsed.TotalSeconds + " cpu " + active + "\n");
                    Assert.True(active >= warm.Elapsed.TotalSeconds * Environment.ProcessorCount / 2,
                        "the named burden did not establish substantial CPU activity before admission");
                }
                running = Task.Factory.StartNew(() => runner.RunWithin(environment,
                    path => reportReady.SetResult(path), 900000, 780000, steps.ToArray()), TaskCreationOptions.LongRunning);
                Assert.True(reportReady.Task.Wait(30000), "the runner report path was not supplied");
                string reportPath = reportReady.Task.Result;
                var waiting = Stopwatch.StartNew();
                while (!StockRunnerProgress.Read(reportPath).ClockLabels.Contains("course-ended"))
                {
                    Assert.False(running.IsCompleted, "the driver ended before the whole course label");
                    Assert.True(waiting.ElapsedMilliseconds < 720000, "the course never reached its read barrier");
                    Thread.Sleep(100);
                }
                foreach (string[] test in tests)
                {
                    string locate = Command(output, runner.RuntimeImage, environment, ref command,
                        "locate-" + test[0], false, "--mega-review", "locate", "--run", runId,
                        "--test", test[2], "--attempt", test[3], "--format", "json");
                    using (JsonDocument document = JsonDocument.Parse(locate))
                    {
                        JsonElement items = document.RootElement.GetProperty("answer").GetProperty("items");
                        Assert.Equal(1, items.GetArrayLength());
                        JsonElement binding = items[0].GetProperty("binding");
                        bindings.Add(new[] { test[0], test[1], binding.GetProperty("executionId").GetString(),
                            binding.GetProperty("activationId").GetString() });
                    }
                    Read(output, "initial", runner.RuntimeImage, environment, bindings.Last(), ref command);
                    if (load != null) SampleLoad(load, output, "initial-" + test[0]);
                }
                File.WriteAllLines(Path.Combine(output, "bindings.txt"), bindings.Select(b => string.Join("\t", b)));
                File.WriteAllText(Path.Combine(output, "initial-collection-ended.txt"), DateTime.UtcNow.ToString("o"));
                StopLoad(load, output);
                foreach (string[] binding in bindings)
                {
                    string report = Path.Combine(output, "final-wait-" + binding[0] + ".txt");
                    Command(output, runner.RuntimeImage, environment, ref command, "final-wait-" + binding[0],
                        false, "--mega-final-wait", "--report-file", report, "--execution", binding[2], binding[3],
                        "--timeout-seconds", "45", "--poll-ms", "250");
                    Read(output, "final", runner.RuntimeImage, environment, binding, ref command);
                }
            }
            catch (Exception primary) { failures.Add(primary); }
            finally
            {
                try { StopLoad(load, output); }
                catch (Exception cleanup) { failures.Add(cleanup); }
                try { File.WriteAllText(marker, nonce, new UTF8Encoding(false)); }
                catch (Exception cleanup) { failures.Add(cleanup); }
                if (running != null)
                {
                    try
                    {
                        if (!running.Wait(180000)) throw new TimeoutException("owned driver may still act");
                        run = running.Result;
                        File.WriteAllLines(Path.Combine(output, "driver-report.txt"), run.Report);
                        File.WriteAllLines(Path.Combine(output, "answers.txt"), run.Answers);
                        File.WriteAllText(Path.Combine(output, "driver-result.txt"), run.Describe());
                    }
                    catch (Exception cleanup) { failures.Add(cleanup); }
                }
                try { if (load != null) load.Dispose(); }
                catch (Exception cleanup) { failures.Add(cleanup); }
            }
            if (failures.Count == 1) ExceptionDispatchInfo.Capture(failures[0]).Throw();
            if (failures.Count > 1) throw new AggregateException("witness and owned exits failed", failures);
            Assert.NotNull(run);
            Assert.True(run.Launch.NormalCompletion && run.Launch.CleanupConfirmed && !run.Launch.ForcedCleanup
                && run.Launch.ExitCode == FixtureEntryChild.Completed && run.Transport == null
                && run.Drained && run.RunnerExit == "0", run.Describe());
            Assert.Equal(expected.Count, run.Answers.Length);
            for (int i = 0; i < expected.Count; i++)
            {
                string wanted = expected[i], actual = run.Answers[i];
                if (wanted == "ok") Assert.DoesNotContain("__EXCEPTION__:", actual);
                else if (wanted.StartsWith("=", StringComparison.Ordinal)) Assert.Equal(wanted.Substring(1), actual);
                else
                {
                    const string thrown = "System.ArgumentException: ";
                    int at = actual.IndexOf(thrown, StringComparison.Ordinal);
                    if (actual.StartsWith("__EXCEPTION__:", StringComparison.Ordinal) && at >= 0)
                        actual = actual.Substring(at + thrown.Length);
                    Assert.StartsWith(wanted, actual);
                }
            }
            Assert.Equal(settingsSha, Hash(runner.SettingsFile));
            File.AppendAllText(Path.Combine(output, "course.txt"), "\nsettings-after " + Hash(runner.SettingsFile));
            Assert.False(File.Exists(fixtureSettings));
            Bind(output, "after", fixture, runner.Deployment, Path.GetDirectoryName(runtime),
                Path.GetDirectoryName(runner.RuntimeImage));
            runner.RemovePrivateStage();
        }

        private static void Add(List<string> steps, List<string> expected, string label, string answer,
            string action, params string[] fields)
        {
            steps.Add(StockRunnerCase.Step("observe-clock", label + "-before"));
            steps.Add(StockRunnerCase.Step(action, fields));
            steps.Add(StockRunnerCase.Step("observe-clock", label + "-after"));
            expected.Add(answer);
        }

        private static void Row(List<string> steps, List<string> expected, string test, string row,
            string answer, string command, string input)
        {
            Add(steps, expected, test + "-row-" + row, answer, "call", "ExecuteAuthoredRow",
                "ReceivingCadence" + test, row, "Session", command, input);
        }

        private static string Command(string output, string image, Dictionary<string, string> environment,
            ref int count, string label, bool observing, params string[] arguments)
        {
            string prefix = Path.Combine(output, (++count).ToString(CultureInfo.InvariantCulture) + "-" + label);
            string line = JobLaunch.Quote(image) + " " + string.Join(" ", arguments.Select(JobLaunch.Quote));
            File.WriteAllText(prefix + ".time.txt", "start " + DateTime.UtcNow.ToString("o") + "\n");
            JobLaunchResult result = JobLaunch.RunWithEnvironment(line, output, environment,
                prefix + ".json", prefix + ".err", 60000);
            File.AppendAllText(prefix + ".time.txt", "end " + DateTime.UtcNow.ToString("o") + "\n");
            File.WriteAllText(prefix + ".job.txt", result.Describe());
            Assert.True(result.NormalCompletion && result.CleanupConfirmed && !result.ForcedCleanup
                && (result.ExitCode == 0 || (observing && result.ExitCode == 2)), result.Describe());
            return File.ReadAllText(prefix + ".json");
        }

        private static void Read(string output, string phase, string image, Dictionary<string, string> environment,
            string[] binding, ref int count)
        {
            bool initial = phase == "initial";
            string overview = Command(output, image, environment, ref count, phase + "-overview-" + binding[0],
                initial, "--mega-review", "overview", "--execution", binding[2], "--activation", binding[3], "--format", "json");
            using (JsonDocument document = JsonDocument.Parse(overview))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                if (initial && (answer.GetProperty("status").GetString() != "Found"
                    || answer.GetProperty("fault").GetString() != "None"))
                {
                    File.AppendAllText(Path.Combine(output, "initial-incomplete.txt"), binding[0]
                        + " overview " + answer.GetProperty("status").GetString() + "/"
                        + answer.GetProperty("fault").GetString() + "\n");
                    return;
                }
                Assert.Equal("Found", answer.GetProperty("status").GetString());
                Assert.Equal("None", answer.GetProperty("fault").GetString());
                JsonElement body = answer.GetProperty("overview");
                JsonElement policy = body.GetProperty("activation").GetProperty("policy");
                Assert.Equal("Resolved", policy.GetProperty("kind").GetString());
                JsonElement terms = policy.GetProperty("terms");
                JsonElement admission = terms.GetProperty("admission");
                Assert.Equal(100, admission.GetProperty("startBelowCpuPercent").GetInt32());
                Assert.Equal(100, admission.GetProperty("pauseAtCpuPercent").GetInt32());
                Assert.Equal("300000000", admission.GetProperty("workerIdleBoundTicks").GetString());
                JsonElement capture = terms.GetProperty("capture");
                Assert.Equal("2500000", capture.GetProperty("frameCadenceTicks").GetString());
                Assert.False(capture.TryGetProperty("failureTailTicks", out _));
                Assert.Equal(4, terms.GetProperty("video").GetProperty("framesPerSecond").GetInt32());
                Assert.Contains(terms.GetProperty("obligations").EnumerateArray(), item =>
                    item.GetProperty("source").GetString() == "FailureVideo"
                    && item.GetProperty("requirement").GetString() == "Required"
                    && item.GetProperty("triggerClass").GetString() == "ContinuedFailure");
                if (phase == "final")
                {
                    Assert.Equal("Published", answer.GetProperty("readiness").GetProperty("kind").GetString());
                    Assert.Equal("Verified", body.GetProperty("localPublication").GetProperty("standing").GetString());
                    Assert.Equal(binding[1] == "P" ? "Succeeded" : "Failed",
                        body.GetProperty("terminal").GetProperty("outcome").GetString());
                }
            }
            string after = null;
            int videos = 0;
            for (int page = 1; ; page++)
            {
                Assert.InRange(page, 1, 16);
                var arguments = new List<string> { "--mega-review", "rows", "--execution", binding[2],
                    "--activation", binding[3], "--max-items", "1000", "--max-bytes", "8388608", "--format", "json" };
                if (after != null) arguments.AddRange(new[] { "--after", after });
                string rows = Command(output, image, environment, ref count,
                    phase + "-rows-" + binding[0] + "-" + page, initial, arguments.ToArray());
                using (JsonDocument document = JsonDocument.Parse(rows))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    string status = answer.GetProperty("status").GetString();
                    string fault = answer.GetProperty("fault").GetString();
                    JsonElement next = answer.GetProperty("after");
                    after = next.ValueKind == JsonValueKind.Null ? null : next.GetString();
                    bool wholePage = fault == "None" && (status == "Found" || (status == "Partial" && after != null));
                    if (initial && !wholePage)
                    {
                        File.AppendAllText(Path.Combine(output, "initial-incomplete.txt"), binding[0]
                            + " rows " + status + "/" + fault + "\n");
                        return;
                    }
                    Assert.True(wholePage, rows);
                    if (phase == "final")
                    foreach (JsonElement item in answer.GetProperty("index").EnumerateArray())
                    {
                        if (item.GetProperty("role").GetString() != "VideoOutput") continue;
                        videos++;
                        JsonElement artifact = item.GetProperty("artifact");
                        string path = Path.Combine(environment["MEGA_DATA_ROOT"], binding[2].ToLowerInvariant(),
                            artifact.GetProperty("relativePath").GetString());
                        Assert.Equal(artifact.GetProperty("content").GetProperty("sha256").GetString(), Hash(path));
                    }
                }
                if (after == null) break;
            }
            if (!initial && binding[1] != "P") Assert.True(videos > 0, "no video output for test " + binding[0]);
        }

        private static void SampleLoad(Process load, string output, string phase)
        {
            Assert.False(load.HasExited, "the bounded burden ended before observation");
            load.Refresh();
            File.AppendAllText(Path.Combine(output, "load-samples.txt"), DateTime.UtcNow.ToString("o") + " "
                + phase + " pid " + load.Id + " class " + load.PriorityClass + " threads " + load.Threads.Count
                + " cpu-ms " + load.TotalProcessorTime.TotalMilliseconds + "\n");
        }

        private static void StopLoad(Process load, string output)
        {
            if (load == null || load.HasExited) return;
            load.Kill();
            if (!load.WaitForExit(10000)) throw new TimeoutException("the exact owned burden did not exit");
            File.WriteAllText(Path.Combine(output, "load-stopped.txt"), DateTime.UtcNow.ToString("o")
                + " owned test burden terminated; not a Mega cleanup event");
        }

        private static void Bind(string output, string phase, string fixture, string stagedFixture,
            string runtime, string stagedRuntime)
        {
            var lines = new List<string>();
            foreach (string[] pair in new[] { new[] { fixture, stagedFixture }, new[] { runtime, stagedRuntime } })
            foreach (string file in Directory.GetFiles(pair[0], "*", SearchOption.AllDirectories))
            {
                string relative = file.Substring(pair[0].Length).TrimStart('\\', '/');
                string target = Path.Combine(pair[1], relative);
                string actual = Hash(target), expected = Hash(file);
                Assert.Equal(expected, actual);
                lines.Add(relative + " " + expected);
            }
            File.WriteAllLines(Path.Combine(output, "candidate-bytes-" + phase + ".txt"), lines);
        }

        private static string Hash(string path)
        {
            using (SHA256 hash = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
                return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        private static string Required(string name)
        {
            string value = Environment.GetEnvironmentVariable(name);
            Assert.False(string.IsNullOrEmpty(value), name + " is required");
            return value;
        }
    }
}
