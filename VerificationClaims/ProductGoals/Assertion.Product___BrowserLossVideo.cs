//◆ Scope: Proves shipped loss footage after exact driver or browser death, with healthy and ordinary controls.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    //◆ Scope:
    //◆   Covers:     The shipped footage obligations over a real stock runner: one exact driver or browser root
    //◆               ended during a pending page action, a healthy peer beside it, and an ordinary blocking failure.
    //◆   Excludes:   Runner or host loss, which keep their own courses.
    public sealed class BrowserLossVideoProductTest
    {
        private const string PassedRow = "Passed: ";
        private const string NeverText = "#greeting\ttext\tNever on this page";
        private const string LossClass = "InterruptionOrBoundaryLoss";
        private const int KilledExitCode = 9;
        private const int ReadyBoundMs = 90000;

        [Fact]
        public void DriverDeathDuringAPendingPageAction_PublishesVerifiedLossVideo_AndLeavesAHealthyPeerUntouched()
        {
            StockRunnerCase lost = Arranged();
            StockRunnerCase peer = Arranged();
            string driverImage = Path.Combine(Path.GetDirectoryName(lost.RuntimeImage), ".playwright", "node",
                "win32_x64", "node.exe");
            string lossMayStart = lost.NewFile("allow-driver-loss.txt");
            string peerMayEnd = peer.NewFile("allow-peer-end.txt");
            string nonce = Guid.NewGuid().ToString("N");
            string lostReport = null, peerReport = null;
            Task<SlimRun> lossRun = Task.Factory.StartNew(() => lost.Run(lost.CompleteEnvironment(),
                path => Volatile.Write(ref lostReport, path),
                LossSteps(lost, "kill-observed-driver", driverImage, lossMayStart, nonce)),
                TaskCreationOptions.LongRunning);
            Task<SlimRun> peerRun = Task.Factory.StartNew(() => peer.Run(peer.CompleteEnvironment(),
                path => Volatile.Write(ref peerReport, path), PeerSteps(peer, peerMayEnd, nonce)),
                TaskCreationOptions.LongRunning);
            SlimRun loss, healthy;
            try
            {
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Hold the peer's live session across the whole loss.
                //◇   Because:    The peer is untouched only if it was alive when the exact driver ended.
                Assert.True(SpinWait.SpinUntil(() => Reported(Volatile.Read(ref peerReport), "driver-clock "),
                    ReadyBoundMs), "the healthy peer never reached its live session");
                File.WriteAllText(lossMayStart, nonce);
                Assert.True(SpinWait.SpinUntil(() => Reported(Volatile.Read(ref lostReport), "killed "),
                    ReadyBoundMs), "the exact driver kill was never witnessed");
            }
            finally
            {
                File.WriteAllText(lossMayStart, nonce);
                File.WriteAllText(peerMayEnd, nonce);
                loss = lossRun.GetAwaiter().GetResult();
                healthy = peerRun.GetAwaiter().GetResult();
            }
            Exception lossFailure = Xunit.Record.Exception(() => ProveLossVideo(lost, loss, driverImage));
            Exception peerFailure = Xunit.Record.Exception(() => ProveUntouchedPeer(peer, healthy));
            Assert.True(lossFailure == null && peerFailure == null,
                "Driver loss: " + lossFailure + "\nHealthy peer: " + peerFailure);
        }

        [Fact]
        public void BrowserDeathDuringAPendingPageAction_PublishesVerifiedLossVideo()
        {
            StockRunnerCase lost = Arranged();
            SlimRun loss = lost.Run(LossSteps(lost, "kill-observed-browser", PinnedBrowserImage.Image, null, null));
            ProveLossVideo(lost, loss, PinnedBrowserImage.Image);
        }

        //◆ Scope:
        //◆   Covers:     An ordinary blocking failure with no loss keeps exactly its BlockingFailure video and no tail.
        //◆   Excludes:   Continued failures, which the tail course owns.
        [Fact]
        public void OrdinaryBlockingFailure_UnderTheShippedFootagePolicy_KeepsOneBlockingVideoAndNoLossFootage()
        {
            StockRunnerCase runner = Arranged();
            //◇ CiteReliedOnFact:
            //◇   Source:     Contract.Behavior___Product.md and FailureVideoTailProductTest.
            //◇   Fact:       A failed verification continues by default; an ambiguous activation target stops the test.
            File.AppendAllText(new Uri(runner.Page).LocalPath,
                "<button class=ambiguous>One</button><button class=ambiguous>Two</button>", new UTF8Encoding(false));
            SlimRun run = runner.Run(
                StockRunnerCase.Step("make"),
                Begin("ordinary"),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                Row("ordinary", "1", "EstablishSession", runner.Page),
                Row("ordinary", "2", "SetOperationTimeout", "\t2000"),
                StockRunnerCase.Step("pause", "2000"),
                Row("ordinary", "3", "ActivateTarget", ".ambiguous"),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));
            Assert.True(run.Launch.NormalCompletion && run.Drained, run.Describe());
            Assert.Equal(8, run.Answers.Length);
            Assert.Equal(PassedRow, run.Answers[3]);
            Assert.Contains("FailedStop:", run.Answers[5]);
            Assert.StartsWith("Released: Failed", run.Answers[6]);
            Assert.Null(run.Killed);

            Published published = Publish(runner, run.Answers[2]);
            JsonElement[] triggers = Group(published.Rows, "triggers");
            JsonElement blocking = Assert.Single(triggers);
            Assert.Equal("BlockingFailure", blocking.GetProperty("class").GetString());
            JsonElement job = Assert.Single(Group(published.Rows, "jobs"));
            Assert.Equal("Completed", job.GetProperty("progress").GetProperty("standing").GetString());
            Assert.Equal(Receipt(blocking.GetProperty("observed")), Tick(job.GetProperty("job").GetProperty("lastTick")));
            VerifiedVideos(runner, published, 1);
            Assert.DoesNotContain(VideoFrames(published), frame => Receipt(frame.GetProperty("represented"))
                > Receipt(blocking.GetProperty("observed")));
            JsonElement[] footage = Footage(published.Overview);
            Assert.DoesNotContain(footage, item => item.GetProperty("triggerClass").GetString() == LossClass
                && Count(item, "expected") != 0);
        }

        //◆ Invariant:    The case keeps the stock course's admission profile and adds exactly the shipped default's
        //◆               obligation lines, so the obligations under test are the shipped ones.
        private static StockRunnerCase Arranged()
        {
            StockRunnerCase runner = StockRunnerCase.OwnStage();
            var settings = new List<string>(StockRunnerCase.EvidenceSettings);
            foreach (string line in File.ReadAllLines(ShippedDefault()).Where(line =>
                line.StartsWith("obligation=", StringComparison.Ordinal)))
                settings.Insert(settings.Count - 1, line);
            Assert.Contains("obligation=FailureVideo,Required," + LossClass, settings);
            File.WriteAllText(runner.SettingsFile, string.Join("\n", settings) + "\n", new UTF8Encoding(false));
            return runner;
        }

        private static string ShippedDefault()
        {
            string output = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd('\\');
            var folder = new DirectoryInfo(output);
            while (folder != null && !folder.Name.StartsWith("out-", StringComparison.Ordinal)) folder = folder.Parent;
            Assert.True(folder != null && folder.Parent != null, "no out-* folder above " + output);
            return Path.Combine(folder.Parent.FullName, "BuildVerification", "evidence.settings.default");
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Send the never-satisfied check under a 30 s operation bound and end the root while it waits.
        //◇   Because:    The loss then lands on a pending page action, and the reply is collected afterwards.
        private static string[] LossSteps(StockRunnerCase runner, string kill, string image, string marker,
            string nonce)
        {
            var steps = new List<string>
            {
                StockRunnerCase.Step("make"),
                Begin("loss"),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                Row("loss", "1", "EstablishSession", runner.Page),
                Row("loss", "2", "SetOperationTimeout", "\t30000"),
            };
            if (marker != null) steps.Add(StockRunnerCase.Step("await-marker", marker, nonce, "85000"));
            steps.Add(StockRunnerCase.Step("pause", "3000"));
            steps.Add(Row("loss", "3", "VerifyProperty", NeverText, "send-call"));
            steps.Add(StockRunnerCase.Step("pause", "1500"));
            steps.Add(StockRunnerCase.Step("observe"));
            steps.Add(StockRunnerCase.Step(kill, image));
            steps.Add(StockRunnerCase.Step("collect"));
            steps.Add(StockRunnerCase.Step("call", "EndExecution"));
            steps.Add(StockRunnerCase.Step("call", "Dispose"));
            return steps.ToArray();
        }

        private static string[] PeerSteps(StockRunnerCase runner, string marker, string nonce)
        {
            return new[]
            {
                StockRunnerCase.Step("make"),
                Begin("peer"),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                Row("peer", "1", "EstablishSession", runner.Page),
                StockRunnerCase.Step("observe-clock", "peer-ready"),
                StockRunnerCase.Step("await-marker", marker, nonce, "120000"),
                Row("peer", "2", "VerifyProperty", "#greeting\ttext\tHello Mega"),
                Row("peer", "3", "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"),
            };
        }

        //◆ Scope:
        //◆   Covers:     The same failed outcome as without footage, one verified loss video from frames retained
        //◆               before the loss, no frame after it and a balanced required loss-footage item.
        //◆   Excludes:   Exact window bounds, which the cooperation case pins.
        private static void ProveLossVideo(StockRunnerCase runner, SlimRun run, string killedImage)
        {
            Assert.True(run.Launch.NormalCompletion && run.Drained, run.Describe());
            Assert.Equal("0", run.RunnerExit);
            Assert.Equal(8, run.Answers.Length);
            Assert.Equal(PassedRow, run.Answers[3]);
            Assert.NotEqual(PassedRow, run.Answers[5]);
            Assert.StartsWith("Released: Failed", run.Answers[6]);
            Assert.NotNull(run.Killed);
            Assert.Null(run.Killed.Refusal);
            Assert.Equal(KilledExitCode, run.Killed.ExitCode);
            SlimMember killed = Assert.Single(run.Observations.SelectMany(observation => observation.Members),
                member => member.Pid == run.Killed.Pid);
            Assert.Equal(run.Killed.CreatedTicks, killed.CreatedTicks);
            Assert.Equal(killedImage, killed.Image, StringComparer.OrdinalIgnoreCase);

            Published published = Publish(runner, run.Answers[2]);
            JsonElement[] triggers = Group(published.Rows, "triggers");
            JsonElement[] losses = triggers.Where(trigger => trigger.GetProperty("class").GetString() == LossClass)
                .ToArray();
            Assert.NotEmpty(losses);
            Assert.All(triggers, trigger => Assert.Equal(LossClass, trigger.GetProperty("class").GetString()));
            long lastLoss = losses.Max(trigger => Receipt(trigger.GetProperty("observed")));

            JsonElement[] jobs = Group(published.Rows, "jobs");
            Assert.NotEmpty(jobs);
            Assert.All(jobs, job => Assert.Equal("Completed", job.GetProperty("progress").GetProperty("standing")
                .GetString()));
            var jobWindows = jobs.SelectMany(job => job.GetProperty("job").GetProperty("windowIds").EnumerateArray()
                .Select(window => window.GetString())).ToList();
            Assert.Equal(jobWindows.Count, jobWindows.Distinct(StringComparer.Ordinal).Count());
            foreach (JsonElement trigger in losses)
            {
                JsonElement windows = trigger.GetProperty("windowIds");
                if (windows.ValueKind == JsonValueKind.Null) continue;
                foreach (JsonElement window in windows.EnumerateArray())
                    Assert.Contains(window.GetString(), jobWindows);
            }
            VerifiedVideos(runner, published, jobs.Length);

            JsonElement[] frames = VideoFrames(published);
            Assert.NotEmpty(frames);
            Assert.DoesNotContain(frames, frame => Receipt(frame.GetProperty("represented")) > lastLoss);

            JsonElement owed = Assert.Single(Footage(published.Overview),
                item => item.GetProperty("triggerClass").GetString() == LossClass);
            Assert.Equal("Required", owed.GetProperty("requirement").GetString());
            long expected = Count(owed, "expected");
            Assert.True(expected >= 1, owed.GetRawText());
            Assert.True(Count(owed, "present") >= 1, owed.GetRawText());
            Assert.Equal(expected, Count(owed, "present") + Count(owed, "missing") + Count(owed, "pending")
                + Count(owed, "unknown"));
            if (Count(owed, "present") != expected)
            {
                Assert.NotEqual("Complete", owed.GetProperty("standing").GetString());
                Assert.False(string.IsNullOrEmpty(owed.GetProperty("reason").GetString()), owed.GetRawText());
            }
            File.WriteAllLines(runner.NewFile("browser-loss-video-proof.txt"), new[] {
                "killed: " + killed.Image + " " + run.Killed.Pid + " " + run.Killed.CreatedTicks,
                "loss triggers: " + losses.Length, "last loss receipt: " + lastLoss, "jobs: " + jobs.Length,
                "frames: " + frames.Length, "owed: " + owed.GetRawText() });
        }

        //◆ Scope:
        //◆   Covers:     The peer passes, owes no failure footage and holds no video input or loss trigger.
        private static void ProveUntouchedPeer(StockRunnerCase runner, SlimRun run)
        {
            Assert.True(run.Launch.NormalCompletion && run.Drained, run.Describe());
            Assert.Equal("0", run.RunnerExit);
            Assert.Null(run.Killed);
            Assert.Equal(8, run.Answers.Length);
            Assert.Equal(PassedRow, run.Answers[3]);
            Assert.StartsWith(PassedRow, run.Answers[4]);
            Assert.StartsWith(PassedRow, run.Answers[5]);
            Assert.Contains(run.Answers[6], new[] { "Released: Succeeded", "Released: outcome unknown" });
            Published published = Publish(runner, run.Answers[2]);
            Assert.Empty(Group(published.Rows, "triggers"));
            Assert.Empty(Group(published.Rows, "jobs"));
            Assert.Empty(VideoFrames(published));
            Assert.Equal("Succeeded", published.Overview.GetProperty("terminal").GetProperty("outcome").GetString());
            Assert.All(Footage(published.Overview), item => Assert.Equal(0, Count(item, "expected")));
        }

        private sealed class Published
        {
            internal List<JsonElement> Rows;
            internal JsonElement Overview;
            internal string Execution;
        }

        private static Published Publish(StockRunnerCase runner, string execution)
        {
            Dictionary<string, string> environment = runner.CompleteEnvironment();
            JsonElement located = Read(runner, environment, "--mega-review", "locate", "--execution", execution,
                "--max-items", "2", "--max-bytes", "1048576", "--format", "json");
            JsonElement binding = Assert.Single(located.GetProperty("items").EnumerateArray()).GetProperty("binding");
            Assert.Equal(execution, binding.GetProperty("executionId").GetString());
            string activation = binding.GetProperty("activationId").GetString();
            CommandRun wait = runner.Command(environment, "--mega-final-wait", "--report-file",
                runner.NewFile("browser-loss-final-wait-" + Guid.NewGuid().ToString("N") + ".txt"),
                "--execution", execution, activation, "--timeout-seconds", "60", "--poll-ms", "250");
            Assert.True(wait.Launch.NormalCompletion && wait.Launch.SingleProcess, wait.Describe());
            Assert.Equal(0, wait.Launch.ExitCode);
            JsonElement overview = Read(runner, environment, "--mega-review", "overview", "--execution", execution,
                "--activation", activation, "--format", "json");
            Assert.Equal("Found", overview.GetProperty("status").GetString());
            return new Published
            {
                Rows = ReadRows(runner, environment, execution, activation),
                Overview = overview.GetProperty("overview"),
                Execution = execution,
            };
        }

        //◆ Invariant:    Every published video output is a readable MP4 whose bytes match its recorded digest.
        private static void VerifiedVideos(StockRunnerCase runner, Published published, int expected)
        {
            JsonElement[] outputs = Group(published.Rows, "index")
                .Where(entry => entry.GetProperty("role").GetString() == "VideoOutput").ToArray();
            Assert.Equal(expected, outputs.Length);
            foreach (JsonElement output in outputs)
            {
                JsonElement artifact = output.GetProperty("artifact");
                string path = Path.Combine(runner.DataRoot, published.Execution.ToLowerInvariant(),
                    artifact.GetProperty("relativePath").GetString());
                byte[] bytes = File.ReadAllBytes(path);
                Assert.True(bytes.Length > 12);
                Assert.Equal("ftyp", Encoding.ASCII.GetString(bytes, 4, 4));
                using (SHA256 hash = SHA256.Create())
                    Assert.Equal(artifact.GetProperty("content").GetProperty("sha256").GetString(),
                        BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant());
            }
        }

        private static JsonElement[] VideoFrames(Published published)
        {
            return Group(published.Rows, "index").Where(entry => entry.GetProperty("role").GetString() == "VideoInput")
                .Select(entry => entry.GetProperty("rawFrame")).ToArray();
        }

        private static JsonElement[] Footage(JsonElement overview)
        {
            return overview.GetProperty("completeness").GetProperty("items").EnumerateArray()
                .Where(item => item.GetProperty("source").GetString() == "FailureVideo").ToArray();
        }

        private static long Count(JsonElement item, string name)
        {
            JsonElement value = item.GetProperty(name);
            Assert.True(value.ValueKind == JsonValueKind.String, name + " is not established: " + item.GetRawText());
            return long.Parse(value.GetString(), CultureInfo.InvariantCulture);
        }

        private static List<JsonElement> ReadRows(StockRunnerCase runner, Dictionary<string, string> environment,
            string execution, string activation)
        {
            var pages = new List<JsonElement>();
            var cursors = new HashSet<string>(StringComparer.Ordinal);
            string after = null;
            for (int page = 0; page < 8; page++)
            {
                var arguments = new List<string> { "--mega-review", "rows", "--execution", execution,
                    "--activation", activation, "--max-items", "200", "--max-bytes", "1048576", "--format", "json" };
                if (after != null) { arguments.Add("--after"); arguments.Add(after); }
                JsonElement answer = Read(runner, environment, arguments.ToArray());
                Assert.Equal("None", answer.GetProperty("fault").GetString());
                pages.Add(answer);
                after = answer.GetProperty("after").GetString();
                if (after == null)
                {
                    Assert.Equal("Found", answer.GetProperty("status").GetString());
                    return pages;
                }
                Assert.True(cursors.Add(after), "the rows continuation did not advance");
            }
            throw new InvalidOperationException("the owned short course exceeded eight rows pages");
        }

        private static JsonElement[] Group(List<JsonElement> pages, string key)
        {
            return pages.Select(page => page.GetProperty(key)).Where(group => group.ValueKind == JsonValueKind.Array)
                .SelectMany(group => group.EnumerateArray()).ToArray();
        }

        private static JsonElement Read(StockRunnerCase runner, Dictionary<string, string> environment,
            params string[] arguments)
        {
            CommandRun read = runner.Command(environment, arguments);
            Assert.True(read.Launch.NormalCompletion && read.Launch.SingleProcess, read.Describe());
            Assert.Equal(0, read.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(read.Output))
                return document.RootElement.GetProperty("answer").Clone();
        }

        private static bool Reported(string path, string prefix)
        {
            if (path == null || !File.Exists(path)) return false;
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(stream))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                        if (line.StartsWith(prefix, StringComparison.Ordinal)
                            && !line.StartsWith("killed none ", StringComparison.Ordinal)) return true;
                    return false;
                }
            }
            catch (IOException) { return false; }
        }

        private static string Begin(string label)
        {
            return StockRunnerCase.Step("call", "BeginExecution", label + "-attempt", "", label + "-invocation",
                label + "-run", label + "-test", "", "", "");
        }

        private static string Row(string label, string number, string command, string input, string action = "call")
        {
            return StockRunnerCase.Step(action, "ExecuteAuthoredRow", "BrowserLossVideo-" + label, number, "Loss",
                command, input);
        }

        private static long Receipt(JsonElement observed) { return Tick(observed.GetProperty("receiptTick")); }
        private static long Tick(JsonElement ticks) { return long.Parse(ticks.GetString(), CultureInfo.InvariantCulture); }
    }
}
