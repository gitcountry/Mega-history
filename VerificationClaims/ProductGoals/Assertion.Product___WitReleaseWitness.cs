//◆ Scope: Temporary witness course that times same-runner release junctions, with an optional second runner.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class WitReleaseWitnessProductTest
    {
        private const int CourseBoundMs = 55 * 60 * 1000;
        private const int StepsBudgetMs = 50 * 60 * 1000;

        //◆ Scope:
        //◆   Covers:     One runner A with pattern letters P/F (script End then Dispose, pass/fail), E (failing
        //◆               script, End only), B (blocking script failure, End then Dispose), S (two failed checks on
        //◆               one screen, a repaint, one more failed check, End then Dispose) and T/U (table route,
        //◆               pass/fail), and an optional second runner B on the shared data root. WIT_SETTINGS_FROM names
        //◆               the evidence settings bytes; WIT_RELEASE_MS names the fixture settings release budget.
        //◆   Excludes:   Verdicts; the outside analysis judges the recorded facts.
        [Fact]
        public void WitReleaseWitness_RunsTheTimedSameRunnerCourse()
        {
            string output = Environment.GetEnvironmentVariable("WIT_OUT");
            Assert.False(string.IsNullOrEmpty(output), "WIT_OUT is not set");
            Directory.CreateDirectory(output);
            string pattern = Setting("WIT_PATTERN", "PPPFPPFP");
            string second = Setting("WIT_SECOND", "");
            string tail = Setting("WIT_TAIL_MS", "0");
            string marker = Setting("WIT_MARKER", "");
            string nonce = Setting("WIT_NONCE", "");
            string release = Setting("WIT_RELEASE_MS", "");

            StockRunnerCase a = Stage(tail, release);
            StockRunnerCase b = second.Length == 0 ? null : Stage(tail, release);
            Dictionary<string, string> environmentA = a.CompleteEnvironment();
            environmentA["WIT_OUT"] = output;
            environmentA["WIT_ROLE"] = "A";
            Dictionary<string, string> readA = a.CompleteEnvironment();
            Dictionary<string, string> environmentB = null, readB = null;
            if (b != null)
            {
                environmentB = b.CompleteEnvironment();
                environmentB["WIT_OUT"] = output;
                environmentB["WIT_ROLE"] = "B";
                environmentB["MEGA_DATA_ROOT"] = a.DataRoot;
                readB = b.CompleteEnvironment();
                readB["MEGA_DATA_ROOT"] = a.DataRoot;
            }
            File.WriteAllLines(Path.Combine(output, "course.txt"), new[]
            {
                "pattern " + pattern, "second " + second, "tail-ms " + tail,
                "release-ms " + (release.Length == 0 ? "default" : release), "marker " + marker,
                "dataRootA " + a.DataRoot, "deploymentA " + a.Deployment, "settingsA " + a.SettingsFile,
                "deploymentB " + (b == null ? "none" : b.Deployment),
                "settings-from " + Setting("WIT_SETTINGS_FROM", "") + " sha256 " + Sha(Setting("WIT_SETTINGS_FROM", "")),
                "settingsA-sha256-before " + Sha(a.SettingsFile) + " at " + Utc(),
                "fixture-settingsA-before " + Presence(FixtureSettings(a)) + " " + FixtureSettings(a),
            });
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     A course with a B test adds two buttons that share one class to this case's own page.
            //◇   Because:    Activating an ambiguous target is the shipped way to raise a blocking failure.
            if (pattern.IndexOf('B') >= 0)
                File.AppendAllText(new Uri(a.Page).LocalPath,
                    "<button class=ambiguous>One</button><button class=ambiguous>Two</button>", new UTF8Encoding(false));
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     A course with an S test adds a panel and a button that repaints it and, 750 ms later,
            //◇               shows a marker paragraph.
            //◇   Because:    S needs two failed checks on an unchanged screen, then one after a visible change.
            if (pattern.IndexOf('S') >= 0)
                File.AppendAllText(new Uri(a.Page).LocalPath,
                    "<div id=panel style=\"font:48px sans-serif;padding:0.5em;background:#0060a0;color:white\">Before change</div>"
                    + "<button id=paint onclick=\"const p=document.getElementById('panel');p.textContent='AFTER CHANGE';"
                    + "p.style.background='#a80000';setTimeout(()=>document.getElementById('changed').hidden=false,750)\">Paint</button>"
                    + "<p id=changed hidden>Changed</p>", new UTF8Encoding(false));

            Course courseA = Course.Build("A", pattern, a.Page, marker, nonce);
            Course courseB = b == null ? null : Course.Build("B", second, b.Page, marker, nonce);
            File.WriteAllLines(Path.Combine(output, "steps-A.txt"), courseA.Steps);
            if (courseB != null) File.WriteAllLines(Path.Combine(output, "steps-B.txt"), courseB.Steps);

            File.AppendAllLines(Path.Combine(output, "course.txt"), new[] { "settings " + string.Join(" ", File.ReadAllLines(a.SettingsFile)) });
            Task<SlimRun> runningB = b == null ? null : Task.Factory.StartNew(
                () => b.RunWithin(environmentB, null, CourseBoundMs, StepsBudgetMs, courseB.Steps.ToArray()),
                TaskCreationOptions.LongRunning);
            Task<SlimRun> runningA = Task.Factory.StartNew(
                () => a.RunWithin(environmentA, null, CourseBoundMs, StepsBudgetMs, courseA.Steps.ToArray()),
                TaskCreationOptions.LongRunning);
            List<string> identities = AwaitMarkerStep(output, runningA);
            Review(output, "A", a, readA, a.DataRoot, courseA, identities);
            File.WriteAllText(Path.Combine(output, "runtime-exit.txt"), AwaitRuntimeExit(Path.GetDirectoryName(a.Deployment) + "\\"));
            if (marker.Length != 0) File.WriteAllText(marker, nonce);
            File.WriteAllText(Path.Combine(output, "marker-written.txt"), Utc());
            SlimRun runA = runningA.Wait(CourseBoundMs) ? runningA.Result : null;
            SlimRun runB = null;
            if (runningB != null && runningB.Wait(CourseBoundMs)) runB = runningB.Result;
            Keep(output, "A", runA);
            if (b != null) Keep(output, "B", runB);
            File.AppendAllLines(Path.Combine(output, "course.txt"), new[]
            {
                "settingsA-sha256-after " + Sha(a.SettingsFile) + " at " + Utc(),
                "fixture-settingsA-after " + Presence(FixtureSettings(a)) + " " + FixtureSettings(a),
            });
            Assert.True(runA != null && runA.Launch.NormalCompletion, runA == null ? "runner A did not return" : runA.Describe());
            if (b != null) Assert.True(runB != null && runB.Launch.NormalCompletion, runB == null ? "runner B did not return" : runB.Describe());
        }

        private static List<string> AwaitMarkerStep(string output, Task<SlimRun> running)
        {
            var identities = new List<string>();
            DateTime limit = DateTime.UtcNow.AddMilliseconds(CourseBoundMs);
            while (DateTime.UtcNow < limit)
            {
                bool reached = running.IsCompleted;
                identities.Clear();
                foreach (string file in Directory.GetFiles(output, "drv-A-*.tsv"))
                {
                    string text;
                    using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var reader = new StreamReader(stream)) text = reader.ReadToEnd();
                    foreach (string line in text.Split('\n'))
                    {
                        if (line.Contains("\tstep await-marker")) reached = true;
                        int at = line.IndexOf(" ExecutionIdentity => ", StringComparison.Ordinal);
                        if (at < 0 || !line.Contains("\tslim.answer ")) continue;
                        identities.Add(line.Substring(at + 22).Trim());
                    }
                }
                if (reached) return identities;
                System.Threading.Thread.Sleep(250);
            }
            return identities;
        }

        private static string AwaitRuntimeExit(string stage)
        {
            string start = Utc();
            DateTime limit = DateTime.UtcNow.AddSeconds(180);
            int left = 0;
            while (true)
            {
                left = 0;
                foreach (System.Diagnostics.Process process in System.Diagnostics.Process.GetProcessesByName("Mega.TestExecution.Runs_RuntimeCommands.Entry"))
                {
                    using (process)
                    {
                        string image = "";
                        try { image = process.MainModule.FileName; } catch (Exception) { }
                        if (image.StartsWith(stage, StringComparison.OrdinalIgnoreCase)) left++;
                    }
                }
                if (left == 0 || DateTime.UtcNow >= limit) break;
                System.Threading.Thread.Sleep(500);
            }
            return "start " + start + " end " + Utc() + " left " + left.ToString(CultureInfo.InvariantCulture) + "\n";
        }

        private static string Setting(string name, string fallback)
        {
            string value = Environment.GetEnvironmentVariable(name);
            return string.IsNullOrEmpty(value) ? fallback : value;
        }

        private static StockRunnerCase Stage(string tail, string release)
        {
            StockRunnerCase runner = StockRunnerCase.OwnStage();
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Write the named evidence settings bytes unchanged; a control adds only a named failure
            //◇               tail line before the closing end line.
            //◇   Because:    The loaded slot measures the receiving profile's exact bytes.
            string from = Setting("WIT_SETTINGS_FROM", "");
            Assert.False(from.Length == 0, "WIT_SETTINGS_FROM is not set");
            byte[] bytes = File.ReadAllBytes(from);
            if (tail != "0")
            {
                string text = new UTF8Encoding(false, true).GetString(bytes);
                Assert.EndsWith("\nend\n", text);
                bytes = new UTF8Encoding(false).GetBytes(text.Substring(0, text.Length - 4) + "failure-tail-ms=" + tail + "\nend\n");
            }
            File.WriteAllBytes(runner.SettingsFile, bytes);
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Write the fixture settings file beside this case's own stage when a budget is named.
            //◇   Because:    The release budget is the fixture's existing setting; no production surface is added.
            if (release.Length != 0)
                File.WriteAllText(Path.GetDirectoryName(runner.Deployment) + ".fixture.settings",
                    "MEGA-FIXTURE-SETTINGS-V1\nrelease-timeout-ms=" + release + "\nend\n", new UTF8Encoding(false));
            return runner;
        }

        private static string FixtureSettings(StockRunnerCase runner)
        {
            return Path.GetDirectoryName(runner.Deployment) + ".fixture.settings";
        }

        private static string Presence(string path)
        {
            return File.Exists(path) ? "present" : "absent";
        }

        private static string Sha(string path)
        {
            if (path.Length == 0 || !File.Exists(path)) return "absent";
            using (SHA256 hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant();
        }

        private static void Keep(string output, string role, SlimRun run)
        {
            if (run == null) { File.WriteAllText(Path.Combine(output, "slim-describe-" + role + ".txt"), "no run"); return; }
            File.WriteAllLines(Path.Combine(output, "slim-report-" + role + ".txt"), run.Report);
            File.WriteAllText(Path.Combine(output, "slim-describe-" + role + ".txt"), run.Describe());
            File.WriteAllLines(Path.Combine(output, "answers-" + role + ".txt"),
                run.Answers.Select((answer, at) => at.ToString(CultureInfo.InvariantCulture) + "\t" + (answer ?? "null").Replace("\r", "\\r").Replace("\n", "\\n")));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Await finality in bounded repeats of the public final wait, loaded rounds first.
        //◇   Because:    Each command stays inside the case's review bound; a starved worker may need several.
        //◆ Duty:
        //◆   Actor:      Witness reader.
        //◆   Do:         For every test, locate its execution and keep all rows pages. For a failing test, also await
        //◆               finality, reread the rows and check the published video's bytes against its index entry.
        private static void Review(string output, string role, StockRunnerCase runner, Dictionary<string, string> read,
            string dataRoot, Course course, List<string> identities)
        {
            var executions = new List<string>();
            var owed = new List<string[]>();
            for (int i = 0; i < course.Tests.Count; i++)
            {
                Course.Test test = course.Tests[i];
                string n = (i + 1).ToString(CultureInfo.InvariantCulture);
                string execution = i < identities.Count ? identities[i] : null;
                executions.Add(n + "\t" + test.Kind + "\t" + (execution ?? "null"));
                if (string.IsNullOrEmpty(execution) || execution.StartsWith("__EXCEPTION__", StringComparison.Ordinal)) continue;
                CommandRun locate = runner.Command(read, "--mega-review", "locate", "--execution", execution,
                    "--max-items", "2", "--max-bytes", "1048576", "--format", "json");
                File.WriteAllText(Path.Combine(output, "locate-" + role + "-" + n + ".json"), locate.Output);
                string activation;
                try
                {
                    using (JsonDocument document = JsonDocument.Parse(locate.Output))
                        activation = document.RootElement.GetProperty("answer").GetProperty("items")[0]
                            .GetProperty("binding").GetProperty("activationId").GetString();
                }
                catch (Exception failure)
                {
                    File.WriteAllText(Path.Combine(output, "locate-" + role + "-" + n + ".err"), failure + "\n" + locate.Describe());
                    continue;
                }
                Rows(output, "rows-" + role + "-" + n, runner, read, execution, activation);
                if (test.Kind == 'F' || test.Kind == 'U' || test.Kind == 'E' || test.Kind == 'B' || test.Kind == 'S')
                    owed.Add(new[] { role + "-" + n, execution, activation, "-1" });
            }
            File.WriteAllLines(Path.Combine(output, "executions-" + role + ".txt"), executions);
            var rounds = new List<string>();
            int loadedRounds = int.Parse(Setting("WIT_LOADED_ROUNDS", "2"), CultureInfo.InvariantCulture);
            int laterRounds = int.Parse(Setting("WIT_LATER_ROUNDS", "4"), CultureInfo.InvariantCulture);
            bool hold = Setting("WIT_HOLD_LOAD", "") == "1";
            foreach (string[] video in owed) Await(output, runner, read, video, loadedRounds, hold ? "loaded" : "run", rounds);
            if (hold)
            {
                File.WriteAllText(Path.Combine(output, "loaded-done-" + role + ".txt"), Utc());
                string stopped = Path.Combine(output, "load-stopped.txt");
                DateTime limit = DateTime.UtcNow.AddSeconds(120);
                while (!File.Exists(stopped) && DateTime.UtcNow < limit) System.Threading.Thread.Sleep(250);
                rounds.Add("handshake " + role + " load-stopped-seen=" + File.Exists(stopped) + " at " + Utc());
            }
            foreach (string[] video in owed) Await(output, runner, read, video, laterRounds, hold ? "after" : "later", rounds);
            File.WriteAllLines(Path.Combine(output, "rounds-" + role + ".txt"), rounds);
            foreach (string[] video in owed) Video(output, video[0], runner, read, dataRoot, video[1], video[2]);
        }

        private static string Utc()
        {
            return DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
        }

        private static void Await(string output, StockRunnerCase runner, Dictionary<string, string> read, string[] video,
            int count, string phase, List<string> rounds)
        {
            for (int round = 1; round <= count && video[3] != "0"; round++)
            {
                string label = video[0] + "-" + phase + round.ToString(CultureInfo.InvariantCulture);
                string report = runner.NewFile("final-wait-" + label + ".txt");
                string start = Utc();
                CommandRun wait = runner.Command(read, "--mega-final-wait", "--report-file", report,
                    "--execution", video[1], video[2], "--timeout-seconds", "45", "--poll-ms", "250");
                string end = Utc();
                int exit = wait.Launch.RootExitEstablished ? wait.Launch.ExitCode : -1;
                video[3] = exit.ToString(CultureInfo.InvariantCulture);
                rounds.Add("round " + label + " phase " + phase + " start " + start + " end " + end + " exit " + video[3]);
                if (File.Exists(report)) File.Copy(report, Path.Combine(output, "final-wait-" + label + ".txt"), true);
                File.WriteAllText(Path.Combine(output, "final-wait-" + label + ".out"), wait.Output ?? "");
            }
        }

        private static List<JsonElement> Rows(string output, string name, StockRunnerCase runner, Dictionary<string, string> read,
            string execution, string activation)
        {
            var pages = new List<JsonElement>();
            string after = null;
            for (int page = 1; page <= 12; page++)
            {
                var arguments = new List<string> { "--mega-review", "rows", "--execution", execution,
                    "--activation", activation, "--format", "json", "--max-items", "500", "--max-bytes", "1048576" };
                if (after != null) { arguments.Add("--after"); arguments.Add(after); }
                CommandRun rows = runner.Command(read, arguments.ToArray());
                File.WriteAllText(Path.Combine(output, name + "-" + page.ToString(CultureInfo.InvariantCulture) + ".json"), rows.Output);
                try
                {
                    using (JsonDocument document = JsonDocument.Parse(rows.Output))
                    {
                        JsonElement answer = document.RootElement.GetProperty("answer");
                        pages.Add(answer.Clone());
                        JsonElement next = answer.GetProperty("after");
                        after = next.ValueKind == JsonValueKind.Null ? null : next.GetString();
                    }
                }
                catch (Exception) { after = null; }
                if (after == null) break;
            }
            return pages;
        }

        private static void Video(string output, string name, StockRunnerCase runner, Dictionary<string, string> read,
            string dataRoot, string execution, string activation)
        {
            var report = new List<string>();
            List<JsonElement> pages = Rows(output, "vrows-" + name, runner, read, execution, activation);
            foreach (JsonElement trigger in Group(pages, "triggers"))
                report.Add("trigger " + Text(trigger, "class") + " " + Tick(trigger, "observed"));
            foreach (JsonElement entry in Group(pages, "jobs"))
            {
                JsonElement job, progress;
                bool hasJob = entry.TryGetProperty("job", out job), hasProgress = entry.TryGetProperty("progress", out progress);
                report.Add("job standing=" + (hasProgress ? Text(progress, "standing") : "?")
                    + " first=" + (hasJob ? Text(job, "firstTick") : "?") + " last=" + (hasJob ? Text(job, "lastTick") : "?")
                    + " windows=" + (hasJob && job.TryGetProperty("windowIds", out JsonElement windows) ? windows.GetRawText() : "?"));
            }
            int inputs = 0;
            var represented = new List<string>();
            foreach (JsonElement entry in Group(pages, "index"))
            {
                string indexRole = Text(entry, "role");
                if (indexRole == "VideoInput")
                {
                    inputs++;
                    if (entry.TryGetProperty("rawFrame", out JsonElement frame)) represented.Add(Tick(frame, "represented"));
                }
                if (indexRole != "VideoOutput" || !entry.TryGetProperty("artifact", out JsonElement artifact)) continue;
                string relative = Text(artifact, "relativePath");
                string expected = artifact.TryGetProperty("content", out JsonElement content) ? Text(content, "sha256") : "?";
                string path = Path.Combine(dataRoot, execution.ToLowerInvariant(), relative);
                string actual = "absent", box = "?";
                long length = -1;
                if (File.Exists(path))
                {
                    byte[] bytes = File.ReadAllBytes(path);
                    length = bytes.Length;
                    box = bytes.Length > 12 ? Encoding.ASCII.GetString(bytes, 4, 4) : "short";
                    using (SHA256 hash = SHA256.Create())
                        actual = BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
                }
                report.Add("video " + (actual == expected ? "sha-match" : "sha-MISMATCH") + " box=" + box + " bytes="
                    + length.ToString(CultureInfo.InvariantCulture) + " expected=" + expected + " actual=" + actual + " path=" + path);
            }
            report.Add("video-inputs " + inputs.ToString(CultureInfo.InvariantCulture) + " represented " + string.Join(",", represented));
            foreach (JsonElement gap in Group(pages, "gaps")) report.Add("gap " + gap.GetRawText());
            File.WriteAllLines(Path.Combine(output, "video-" + name + ".txt"), report);
        }

        private static IEnumerable<JsonElement> Group(List<JsonElement> pages, string key)
        {
            foreach (JsonElement page in pages)
                if (page.TryGetProperty(key, out JsonElement group) && group.ValueKind == JsonValueKind.Array)
                    foreach (JsonElement item in group.EnumerateArray()) yield return item;
        }

        private static string Text(JsonElement element, string name)
        {
            if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out JsonElement value)) return "?";
            return value.ValueKind == JsonValueKind.String ? value.GetString() : value.GetRawText();
        }

        private static string Tick(JsonElement element, string name)
        {
            if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out JsonElement observed)) return "?";
            return Text(observed, "receiptTick");
        }

        //◆ Scope:
        //◆   Covers:     The steps of one runner's course and the answer index of each test's execution identity.
        private sealed class Course
        {
            internal readonly List<string> Steps = new List<string>();
            internal readonly List<Test> Tests = new List<Test>();

            internal sealed class Test
            {
                internal char Kind;
                internal int IdentityAnswer;
            }

            internal static Course Build(string role, string pattern, string page, string marker, string nonce)
            {
                var course = new Course();
                int answers = 0;
                int number = 0;
                string prefix = "wit" + role;
                foreach (char kind in pattern)
                {
                    number++;
                    string n = number.ToString(CultureInfo.InvariantCulture);
                    string expected = kind == 'F' || kind == 'U' || kind == 'E' ? "Never on this page" : "Hello Mega";
                    string script = prefix + "-script-" + n + kind;
                    course.Steps.Add(StockRunnerCase.Step("make")); answers++;
                    if (kind == 'P' || kind == 'F' || kind == 'E')
                    {
                        course.Steps.Add(StockRunnerCase.Step("call", "BeginExecution", prefix + "-attempt-" + n, prefix + "-invocation-" + n,
                            prefix + "-runner", script)); answers++;
                        course.Steps.Add(StockRunnerCase.Step("call", "ExecutionIdentity"));
                        course.Tests.Add(new Test { Kind = kind, IdentityAnswer = answers }); answers++;
                        course.Steps.Add(Row(prefix, n, "1", "EstablishSession", page)); answers++;
                        course.Steps.Add(Row(prefix, n, "2", "SetOperationTimeout", "\t2000")); answers++;
                        course.Steps.Add(Row(prefix, n, "3", "VerifyProperty", "#greeting\ttext\t" + expected)); answers++;
                        course.Steps.Add(Row(prefix, n, "4", "EndSession", "")); answers++;
                        course.Steps.Add(StockRunnerCase.Step("call", "EndExecution")); answers++;
                        //◇ JustifyNonobviousChoice:
                        //◇   Choice:     E is a failing script test whose fixture is never disposed; the next make
                        //◇               replaces it.
                        //◇   Because:    Dispose observes the launch join after an unconfirmed release. E leaves the
                        //◇               host to retire on End's own Retire frame.
                        if (kind != 'E') { course.Steps.Add(StockRunnerCase.Step("call", "Dispose")); answers++; }
                    }
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     B passes its check, then activates the ambiguous target and ends with End then
                    //◇               Dispose; no row follows the stopping row.
                    //◇   Because:    The shipped failure-tail case raises its blocking failure the same way.
                    else if (kind == 'B')
                    {
                        course.Steps.Add(StockRunnerCase.Step("call", "BeginExecution", prefix + "-attempt-" + n, prefix + "-invocation-" + n,
                            prefix + "-runner", script)); answers++;
                        course.Steps.Add(StockRunnerCase.Step("call", "ExecutionIdentity"));
                        course.Tests.Add(new Test { Kind = kind, IdentityAnswer = answers }); answers++;
                        course.Steps.Add(Row(prefix, n, "1", "EstablishSession", page)); answers++;
                        course.Steps.Add(Row(prefix, n, "2", "SetOperationTimeout", "\t2000")); answers++;
                        course.Steps.Add(Row(prefix, n, "3", "VerifyProperty", "#greeting\ttext\t" + expected)); answers++;
                        course.Steps.Add(Row(prefix, n, "4", "ActivateTarget", ".ambiguous")); answers++;
                        course.Steps.Add(StockRunnerCase.Step("call", "EndExecution")); answers++;
                        course.Steps.Add(StockRunnerCase.Step("call", "Dispose")); answers++;
                    }
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     S lets the page settle, fails two checks with nothing repainting between them,
                    //◇               repaints the page and waits for the marker, fails one more check, passes two,
                    //◇               then ends with End then Dispose.
                    //◇   Because:    Two stills on one frame followed by a still on a new frame is the shape whose
                    //◇               second frame a recovery worker failed to qualify.
                    else if (kind == 'S')
                    {
                        course.Steps.Add(StockRunnerCase.Step("call", "BeginExecution", prefix + "-attempt-" + n, prefix + "-invocation-" + n,
                            prefix + "-runner", script)); answers++;
                        course.Steps.Add(StockRunnerCase.Step("call", "ExecutionIdentity"));
                        course.Tests.Add(new Test { Kind = kind, IdentityAnswer = answers }); answers++;
                        course.Steps.Add(Row(prefix, n, "1", "EstablishSession", page)); answers++;
                        course.Steps.Add(Row(prefix, n, "2", "SetOperationTimeout", "\t2000")); answers++;
                        course.Steps.Add(StockRunnerCase.Step("pause", "750"));
                        course.Steps.Add(Row(prefix, n, "3", "VerifyProperty", "#greeting\ttext\tNever on this page")); answers++;
                        course.Steps.Add(Row(prefix, n, "4", "VerifyProperty", "#greeting\ttext\tNot on this page either")); answers++;
                        course.Steps.Add(Row(prefix, n, "5", "ActivateTarget", "#paint")); answers++;
                        course.Steps.Add(Row(prefix, n, "6", "WaitCondition", "#changed\tNeutral\tvisible")); answers++;
                        course.Steps.Add(Row(prefix, n, "7", "VerifyProperty", "#greeting\ttext\tStill not on this page")); answers++;
                        course.Steps.Add(Row(prefix, n, "8", "VerifyProperty", "#greeting\ttext\tHello Mega")); answers++;
                        course.Steps.Add(Row(prefix, n, "9", "VerifyProperty", "#panel\ttext\tAFTER CHANGE")); answers++;
                        course.Steps.Add(Row(prefix, n, "10", "EndSession", "")); answers++;
                        course.Steps.Add(StockRunnerCase.Step("call", "EndExecution")); answers++;
                        course.Steps.Add(StockRunnerCase.Step("call", "Dispose")); answers++;
                    }
                    else if (kind == 'T' || kind == 'U')
                    {
                        string[][] rows =
                        {
                            SlimTableCarriage.BeginRow(prefix + "-attempt-" + n, prefix + "-invocation-" + n, prefix + "-runner", script),
                            new[] { "EstablishSession", page },
                            new[] { "SetOperationTimeout", "", "2000" },
                            new[] { "VerifyProperty", "#greeting", "text", expected },
                            new[] { "EndSession", "" },
                            SlimTableCarriage.EndRow(),
                        };
                        course.Steps.AddRange(SlimTableCarriage.Steps("mega", rows)); answers++;
                        course.Steps.Add(StockRunnerCase.Step("call", "ExecutionIdentity"));
                        course.Tests.Add(new Test { Kind = kind, IdentityAnswer = answers }); answers++;
                    }
                    else throw new ArgumentException("unknown witness test kind " + kind);
                }
                course.Steps.Add(marker.Length == 0 ? StockRunnerCase.Step("pause", "15000")
                    : StockRunnerCase.Step("await-marker", marker, nonce, "900000"));
                return course;
            }

            private static string Row(string prefix, string test, string number, string command, string input)
            {
                return StockRunnerCase.Step("call", "ExecuteAuthoredRow", prefix + "Timing" + test, number, prefix, command, input);
            }
        }
    }
}
