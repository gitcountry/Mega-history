//◆ Scope: Checks shipped loss footage after exact driver or browser death, with healthy and ordinary controls.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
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
    //◆               ended while a held navigation request was observed unanswered, a healthy peer beside the driver
    //◆               loss, and an ordinary blocking failure.
    //◆   Excludes:   Runner or host loss, exact physical death time beyond one clock quantum, decoding the encoded
    //◆               video, and a window's missing extents, which no review row or overview projects; the Capture
    //◆               and frame-buffer owners' Unit cases prove those.
    public sealed class BrowserLossVideoProductTest
    {
        private const string PassedRow = "Passed: ";
        private const string LossClass = "InterruptionOrBoundaryLoss";
        private const int KilledExitCode = 9;
        private const int ReadyBoundMs = 90000;
        private const int RequestBoundMs = 60000;
        //◇ CiteReliedOnFact:
        //◇   Source:     GetProcessTimes and DateTimeOffset.UtcNow on one Windows host.
        //◇   Fact:       Both read the same system clock. One 16 ms clock quantum bounds their disagreement.
        private static readonly TimeSpan ClockQuantum = TimeSpan.FromMilliseconds(16);

        [Fact]
        public void DriverDeathDuringAPendingPageAction_PublishesVerifiedLossVideo_AndLeavesAHealthyPeerUntouched()
        {
            StockRunnerCase lost = Arranged();
            StockRunnerCase peer = Arranged();
            string driverImage = Path.Combine(Path.GetDirectoryName(lost.RuntimeImage), ".playwright", "node",
                "win32_x64", "node.exe");
            LossRun loss = RunLoss(lost, "kill-observed-driver", driverImage, peer);
            Exception lossFailure = Xunit.Record.Exception(() =>
            {
                Published published = ProveLossVideo(lost, loss, driverImage);
                Assert.False(OnlyOwnMissingResourceTriggers(published));
            });
            Exception peerFailure = Xunit.Record.Exception(() => ProveUntouchedPeer(peer, loss.Peer));
            Assert.True(lossFailure == null && peerFailure == null,
                "Driver loss: " + lossFailure + "\nHealthy peer: " + peerFailure);
        }

        [Fact]
        public void BrowserDeathDuringAPendingPageAction_PublishesVerifiedLossVideo()
        {
            StockRunnerCase lost = Arranged();
            LossRun loss = RunLoss(lost, "kill-observed-browser", PinnedBrowserImage.Image, null);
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
            VerifiedVideo(runner, published, job);
            Assert.DoesNotContain(VideoFrames(published), frame => Receipt(frame.GetProperty("represented"))
                > Receipt(blocking.GetProperty("observed")));
            JsonElement[] footage = Footage(published.Overview);
            Assert.DoesNotContain(footage, item => item.GetProperty("triggerClass").GetString() == LossClass
                && Count(item, "expected") != 0);
        }

        //◆ Invariant:    The case keeps the stock course's admission profile and adds exactly the shipped default's
        //◆               obligation lines. Whether those lines owe loss footage is the settings test's claim.
        private static StockRunnerCase Arranged()
        {
            StockRunnerCase runner = StockRunnerCase.OwnStage();
            var settings = new List<string>(StockRunnerCase.EvidenceSettings);
            foreach (string line in File.ReadAllLines(ShippedDefault()).Where(line =>
                line.StartsWith("obligation=", StringComparison.Ordinal)))
                settings.Insert(settings.Count - 1, line);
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

        private sealed class LossRun
        {
            internal SlimRun Run;
            internal SlimRun Peer;
            internal DateTimeOffset? RequestArrivedUtc;
            internal DateTimeOffset? AnswerAttemptedUtc;
            internal int RepeatedNonceRequests;
        }

        //◆ Duty:
        //◆   Actor:      Loss course.
        //◆   Do:         Send a navigation to a held loopback responder. Release the exact kill only after that
        //◆               exact request arrived unanswered within its bound. Never answer it before the run ends.
        private static LossRun RunLoss(StockRunnerCase lost, string kill, string image, StockRunnerCase peer)
        {
            var held = new HeldLoopbackNavigation("<html><body>held loss navigation</body></html>");
            string nonce = Guid.NewGuid().ToString("N");
            string courseMayStart = null, killMayStart = null, peerMayEnd = null;
            string lostReport = null, peerReport = null;
            Task<SlimRun> lossRun = null, peerRun = null;
            var loss = new LossRun();
            Exception failure = null;
            try
            {
                courseMayStart = peer == null ? null : lost.NewFile("allow-loss-course.txt");
                killMayStart = lost.NewFile("allow-kill.txt");
                peerMayEnd = peer == null ? null : peer.NewFile("allow-peer-end.txt");
                lossRun = Task.Factory.StartNew(() => lost.Run(lost.CompleteEnvironment(),
                    path => Volatile.Write(ref lostReport, path),
                    LossSteps(lost, kill, image, held.StartLocation, courseMayStart, killMayStart, nonce)),
                    TaskCreationOptions.LongRunning);
                if (peer != null)
                    peerRun = Task.Factory.StartNew(() => peer.Run(peer.CompleteEnvironment(),
                        path => Volatile.Write(ref peerReport, path), PeerSteps(peer, peerMayEnd, nonce)),
                        TaskCreationOptions.LongRunning);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Hold the peer's live session across the whole loss.
                //◇   Because:    The peer is untouched only if it was alive when the exact member ended.
                if (peer != null)
                {
                    Assert.True(SpinWait.SpinUntil(() => Reported(Volatile.Read(ref peerReport), "driver-clock "),
                        ReadyBoundMs), "the healthy peer never reached its live session");
                    File.WriteAllText(courseMayStart, nonce);
                }
                Assert.True(held.AwaitNavigationRequest(TimeSpan.FromMilliseconds(RequestBoundMs)),
                    "the authored navigation never reached the held responder");
                Assert.Equal("/" + held.NavigationNonce, held.RequestTarget);
                Assert.Null(held.AnswerAttemptedUtc);
                File.WriteAllText(killMayStart, nonce);
                if (peer != null)
                    Assert.True(SpinWait.SpinUntil(() => Reported(Volatile.Read(ref lostReport), "killed "),
                        ReadyBoundMs), "the exact kill was never witnessed");
            }
            catch (Exception primary) { failure = primary; }
            finally
            {
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Write every marker, join each run and close the responder, each step on its own.
                //◇   Because:    A failed step must neither hide the course's primary failure nor leave a runner held
                //◇               at a marker that a faulting earlier write never released.
                var faults = new List<Exception>();
                foreach (string marker in new[] { courseMayStart, killMayStart, peerMayEnd })
                    if (marker != null)
                    {
                        try { File.WriteAllText(marker, nonce); }
                        catch (Exception fault) { faults.Add(fault); }
                    }
                if (lossRun != null)
                {
                    try { loss.Run = lossRun.GetAwaiter().GetResult(); }
                    catch (Exception fault) { faults.Add(fault); }
                }
                if (peerRun != null)
                {
                    try { loss.Peer = peerRun.GetAwaiter().GetResult(); }
                    catch (Exception fault) { faults.Add(fault); }
                }
                try
                {
                    loss.RequestArrivedUtc = held.RequestArrivedUtc;
                    loss.AnswerAttemptedUtc = held.AnswerAttemptedUtc;
                    loss.RepeatedNonceRequests = held.RepeatedNonceRequests;
                }
                catch (Exception fault) { faults.Add(fault); }
                try { held.Dispose(); }
                catch (Exception fault) { faults.Add(fault); }
                if (faults.Count != 0)
                {
                    var cleanup = new AggregateException("this loss course's own cleanup was not fully confirmed",
                        faults);
                    failure = failure == null ? cleanup
                        : new AggregateException("this loss course failed and its cleanup was not fully confirmed",
                            failure, cleanup);
                }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
            return loss;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Pause before the navigation, then wait on the held request rather than on time.
        //◇   Because:    The pause lets frames be retained; the marker releases the kill only while the request is
        //◇               observed pending at the responder.
        private static string[] LossSteps(StockRunnerCase runner, string kill, string image, string location,
            string courseMayStart, string killMayStart, string nonce)
        {
            var steps = new List<string>
            {
                StockRunnerCase.Step("make"),
                Begin("loss"),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                Row("loss", "1", "EstablishSession", runner.Page),
                Row("loss", "2", "SetOperationTimeout", "\t60000"),
            };
            if (courseMayStart != null) steps.Add(StockRunnerCase.Step("await-marker", courseMayStart, nonce, "120000"));
            steps.Add(StockRunnerCase.Step("pause", "3000"));
            steps.Add(Row("loss", "3", "Navigate", location, "send-call"));
            steps.Add(StockRunnerCase.Step("await-marker", killMayStart, nonce, "90000"));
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
                StockRunnerCase.Step("await-marker", marker, nonce, "180000"),
                Row("peer", "2", "VerifyProperty", "#greeting\ttext\tHello Mega"),
                Row("peer", "3", "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"),
            };
        }

        //◆ Scope:
        //◆   Covers:     The failed outcome; the exact member ended after the held request arrived and before the
        //◆               loss was observed, within one clock quantum; every loss trigger naming its published
        //◆               original boundary, one of them execution-level; the held navigation either attributed to
        //◆               the loss or ended uncertain before it; one completed job with one loss window per loss
        //◆               trigger, plus the navigation's blocking window only when it ended first; no retained
        //◆               frame after its own window's cutoff; one MP4-signed output whose length and SHA-256
        //◆               match its record, in the data root and in the verified configured publication; required
        //◆               footage items that count every owed window as present; and no recorded gap on a job window.
        //◆   Excludes:   Decoding the video, exact physical death time beyond the clock quantum, and a window's
        //◆               missing extents. The review rows and overview do not project them, so this case cannot see
        //◆               them; the Capture and frame-buffer owners' Unit cases prove them.
        private static Published ProveLossVideo(StockRunnerCase runner, LossRun loss, string killedImage)
        {
            SlimRun run = loss.Run;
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

            //◆ Invariant:    The request was pending when the member ended, and nothing answered or repeated it.
            Assert.True(loss.RequestArrivedUtc.HasValue, "the held request has no arrival time");
            Assert.Null(loss.AnswerAttemptedUtc);
            Assert.Equal(0, loss.RepeatedNonceRequests);
            DateTimeOffset exit = ExitOccurrence(run);
            Assert.True(exit + ClockQuantum >= loss.RequestArrivedUtc.Value,
                "the member exited at " + exit.ToString("o") + " before the request arrived at "
                + loss.RequestArrivedUtc.Value.ToString("o"));

            Published published = Publish(runner, run.Answers[2]);
            JsonElement[] all = Group(published.Rows, "triggers");
            JsonElement[] triggers = all.Where(trigger => trigger.GetProperty("class").GetString() == LossClass)
                .ToArray();
            //◆ Invariant:    Besides loss, only evidence degradation may trigger, such as a load-missed resource
            //◆               interval. The gap check below keeps any recorded gap off the loss video's windows.
            Assert.All(all.Where(trigger => trigger.GetProperty("class").GetString() != LossClass), trigger =>
                Assert.Equal("EvidenceDegradation", trigger.GetProperty("class").GetString()));
            Assert.Contains(triggers, trigger => trigger.GetProperty("command").ValueKind == JsonValueKind.Null);
            JsonElement[] lifecycle = Group(published.Rows, "timeline").Select(entry => entry.GetProperty("lifecycle"))
                .Where(fact => fact.ValueKind != JsonValueKind.Null).ToArray();
            foreach (JsonElement trigger in triggers)
            {
                string cause = trigger.GetProperty("lifecycleIdentity").GetString();
                JsonElement boundary = Assert.Single(lifecycle, fact => fact.GetProperty("identity").GetString() == cause);
                Assert.Equal("BoundaryObservation", boundary.GetProperty("kind").GetString());
                Assert.Contains(boundary.GetProperty("boundary").GetString(), new[] { "Chrome", "PageLifecycle" });
                Assert.Contains(boundary.GetProperty("observation").GetString(),
                    new[] { "Disconnected", "ProcessExitObserved", "StopObserved" });
                Assert.Equal(Receipt(boundary.GetProperty("observed")), Receipt(trigger.GetProperty("observed")));
                JsonElement observed = trigger.GetProperty("observed");
                Assert.Equal("Observed", observed.GetProperty("utcDisposition").GetString());
                Assert.True(observed.GetProperty("utcAfter").GetDateTimeOffset() + ClockQuantum >= exit,
                    "the loss " + cause + " was observed before the member exited");
            }
            long cutoff = triggers.Min(trigger => Receipt(trigger.GetProperty("observed")));

            //◆ Invariant:    The provider attributes a failed call to loss only when the loss is already observed.
            //◆               Otherwise the held navigation, still pending when the member ended, settles uncertain
            //◆               after that exit and before the loss callback is observed. It keeps its own
            //◆               blocking-failure window, merged into the same job as the loss windows. A settlement
            //◆               earlier than the exit by more than one clock quantum is not this case and fails.
            JsonElement pending = Group(published.Rows, "timeline").Select(entry => entry.GetProperty("command"))
                .Where(command => command.ValueKind != JsonValueKind.Null && command.GetProperty("admission")
                    .GetProperty("meaning").GetProperty("intent").GetString() == "Navigate").Last();
            string navigation = pending.GetProperty("admission").GetProperty("reference")
                .GetProperty("admissionId").GetString();
            JsonElement settled = pending.GetProperty("observations").GetProperty("observed");
            bool attributed = triggers.Any(trigger => trigger.GetProperty("command").ValueKind != JsonValueKind.Null
                && trigger.GetProperty("command").GetProperty("admissionId").GetString() == navigation);
            if (!attributed)
            {
                Assert.Equal("Uncertain", pending.GetProperty("stage").GetString());
                Assert.Equal(JsonValueKind.Null, pending.GetProperty("result").ValueKind);
                Assert.Equal("Observed", settled.GetProperty("utcDisposition").GetString());
                Assert.True(settled.GetProperty("utcAfter").GetDateTimeOffset() + ClockQuantum >= exit,
                    "the navigation settled at " + settled.GetProperty("utcAfter").GetString()
                    + ", before the member exited at " + exit.ToString("o"));
                Assert.True(Receipt(settled) < cutoff, "the navigation ended uncertain only after the loss was observed");
            }
            JsonElement jobEntry = Assert.Single(Group(published.Rows, "jobs"));
            Assert.Equal("Completed", jobEntry.GetProperty("progress").GetProperty("standing").GetString());
            string[] jobWindows = jobEntry.GetProperty("job").GetProperty("windowIds").EnumerateArray()
                .Select(window => window.GetString()).OrderBy(id => id, StringComparer.Ordinal).ToArray();
            JsonElement[] inputs = Group(published.Rows, "index")
                .Where(entry => entry.GetProperty("role").GetString() == "VideoInput").ToArray();
            Assert.NotEmpty(inputs);
            string[] inputWindows = inputs.SelectMany(input => input.GetProperty("windowIds").EnumerateArray())
                .Select(window => window.GetString()).Distinct().OrderBy(id => id, StringComparer.Ordinal).ToArray();
            Assert.Equal(jobWindows, inputWindows);
            Assert.True(jobWindows.Length >= 2, "the course should merge a command and a boundary window");
            //◇ CiteReliedOnFact:
            //◇   Source:     CaptureLifecycle WindowId and BoundaryWindowId, as published in the review rows.
            //◇   Fact:       A command window is window-<admission>-<class>; a boundary window is
            //◇               window-boundary-<lifecycle identity>-<class>.
            string[] lossWindows = jobWindows.Where(id => id.EndsWith("-" + LossClass, StringComparison.Ordinal))
                .ToArray();
            Assert.Equal(triggers.Length, lossWindows.Length);
            foreach (JsonElement trigger in triggers.Where(trigger => trigger.GetProperty("command").ValueKind
                == JsonValueKind.Null))
                Assert.Contains("window-boundary-" + trigger.GetProperty("lifecycleIdentity").GetString() + "-"
                    + LossClass, lossWindows);
            if (attributed) Assert.Contains("window-" + navigation + "-" + LossClass, lossWindows);
            Assert.Equal(attributed ? new string[0] : new[] { "window-" + navigation + "-BlockingFailure" },
                jobWindows.Except(lossWindows).ToArray());
            //◆ Invariant:    Each window has its own cutoff. A boundary window ends where its loss was observed; the
            //◆               navigation's window ends where its ending was observed, which can follow the loss.
            foreach (JsonElement input in inputs)
                foreach (string window in input.GetProperty("windowIds").EnumerateArray().Select(id => id.GetString()))
                {
                    long represented = Receipt(input.GetProperty("rawFrame").GetProperty("represented"));
                    long windowCutoff = window.StartsWith("window-" + navigation + "-", StringComparison.Ordinal)
                        ? Receipt(settled)
                        : Receipt(Assert.Single(lifecycle, fact => window == "window-boundary-"
                            + fact.GetProperty("identity").GetString() + "-" + LossClass).GetProperty("observed"));
                    Assert.True(represented <= windowCutoff,
                        "frame at " + represented + " follows the cutoff " + windowCutoff + " of " + window);
                }
            JsonElement[] frames = inputs.Select(input => input.GetProperty("rawFrame")).ToArray();
            VerifiedVideo(runner, published, jobEntry);

            JsonElement owed = Assert.Single(Footage(published.Overview),
                item => item.GetProperty("triggerClass").GetString() == LossClass);
            CompleteItem(owed, lossWindows.Length);
            if (!attributed)
                CompleteItem(Assert.Single(Footage(published.Overview),
                    item => item.GetProperty("triggerClass").GetString() == "BlockingFailure"), 1);
            Assert.DoesNotContain(Group(published.Rows, "gaps"), gap => gap.GetProperty("windowId").ValueKind
                == JsonValueKind.String && jobWindows.Contains(gap.GetProperty("windowId").GetString()));

            JsonElement lastFrame = frames.OrderBy(frame => Receipt(frame.GetProperty("represented"))).Last();
            File.WriteAllLines(runner.NewFile("browser-loss-video-proof.txt"), new[] {
                "killed: " + killed.Image + " " + run.Killed.Pid + " " + run.Killed.CreatedTicks,
                "request arrived utc: " + loss.RequestArrivedUtc.Value.ToString("o"),
                "member exit utc: " + exit.ToString("o"),
                "earliest loss observed: " + cutoff + " at " + triggers.Select(trigger => trigger.GetProperty("observed"))
                    .OrderBy(Receipt).First().GetProperty("utcAfter").GetString(),
                "last frame represented: " + Receipt(lastFrame.GetProperty("represented")) + " at "
                    + lastFrame.GetProperty("represented").GetProperty("utcAfter").GetString(),
                "navigation: " + (attributed ? "attributed to the loss" : "ended uncertain before the loss"),
                "loss triggers: " + triggers.Length, "job windows: " + string.Join(",", jobWindows),
                "frames: " + frames.Length, "owed: " + owed.GetRawText() });
            return published;
        }

        //◆ Scope:
        //◆   Covers:     The peer passes, owes no failure footage and holds no video input or loss trigger.
        //◆               Any trigger refers only to its own Missing ResourceSeries gap, without jobs or windows.
        private static void ProveUntouchedPeer(StockRunnerCase runner, SlimRun run)
        {
            Assert.True(run.Launch.NormalCompletion && run.Drained, run.Describe());
            Assert.Equal("0", run.RunnerExit);
            Assert.Null(run.Killed);
            Assert.Equal(8, run.Answers.Length);
            Assert.Equal(PassedRow, run.Answers[3]);
            Assert.StartsWith(PassedRow, run.Answers[4]);
            Assert.StartsWith(PassedRow, run.Answers[5]);
            Assert.Equal("Released: Succeeded", run.Answers[6]);
            Published published = Publish(runner, run.Answers[2]);
            Assert.True(OnlyOwnMissingResourceTriggers(published), "the peer has a trigger beyond its own resource gap");
            Assert.Empty(Group(published.Rows, "jobs"));
            Assert.Empty(VideoFrames(published));
            Assert.Equal("Succeeded", published.Overview.GetProperty("terminal").GetProperty("outcome").GetString());
            Assert.All(Footage(published.Overview), item => Assert.Equal(0, Count(item, "expected")));
        }

        //◆ Scope:
        //◆   Covers:     Check trigger class, referenced gap identity, source and kind, and empty job/window membership.
        //◆   Excludes:   The gap's reason and time extent, or gaps that no trigger references.
        private static bool OnlyOwnMissingResourceTriggers(Published published)
        {
            string ownGap = "resource-gap-" + published.Execution;
            JsonElement[] gaps = Group(published.Rows, "gaps");
            foreach (JsonElement trigger in Group(published.Rows, "triggers"))
            {
                JsonElement gapIds = trigger.GetProperty("gapIds");
                if (trigger.GetProperty("class").GetString() != "EvidenceDegradation"
                    || !NoIds(trigger, "windowIds") || !NoIds(trigger, "jobIds")
                    || gapIds.ValueKind != JsonValueKind.Array || gapIds.GetArrayLength() == 0) return false;
                foreach (JsonElement id in gapIds.EnumerateArray())
                    if (id.GetString() != ownGap || !gaps.Any(gap => gap.GetProperty("identity").GetString() == ownGap
                        && gap.GetProperty("source").GetString() == "ResourceSeries"
                        && gap.GetProperty("kind").GetString() == "Missing")) return false;
            }
            return true;
        }

        private static bool NoIds(JsonElement item, string name)
        {
            JsonElement ids = item.GetProperty(name);
            return ids.ValueKind == JsonValueKind.Null
                || (ids.ValueKind == JsonValueKind.Array && ids.GetArrayLength() == 0);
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

        //◆ Invariant:    The job's one output starts with an MP4 ftyp box and matches its recorded length and SHA-256,
        //◆               both in the data root and in the configured publication that the overview reports Verified.
        //◆               Playback is not decoded here.
        private static void VerifiedVideo(StockRunnerCase runner, Published published, JsonElement jobEntry)
        {
            JsonElement output = Assert.Single(Group(published.Rows, "index"),
                entry => entry.GetProperty("role").GetString() == "VideoOutput");
            JsonElement artifact = output.GetProperty("artifact");
            Assert.Equal(jobEntry.GetProperty("job").GetProperty("jobId").GetString(),
                artifact.GetProperty("jobId").GetString());
            JsonElement configured = published.Overview.GetProperty("configuredPublication");
            Assert.Equal("Verified", configured.GetProperty("standing").GetString());
            Assert.Equal(runner.PublicationRoot, configured.GetProperty("destination").GetString());
            string relative = artifact.GetProperty("relativePath").GetString();
            foreach (string root in new[] { runner.DataRoot, runner.PublicationRoot })
            {
                byte[] bytes = File.ReadAllBytes(Path.Combine(root, published.Execution.ToLowerInvariant(), relative));
                Assert.Equal(long.Parse(artifact.GetProperty("content").GetProperty("length").GetString(),
                    CultureInfo.InvariantCulture), bytes.LongLength);
                Assert.True(bytes.Length > 12);
                Assert.Equal("ftyp", Encoding.ASCII.GetString(bytes, 4, 4));
                using (SHA256 hash = SHA256.Create())
                    Assert.Equal(artifact.GetProperty("content").GetProperty("sha256").GetString(),
                        BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant());
            }
        }

        private static DateTimeOffset ExitOccurrence(SlimRun run)
        {
            string line = Assert.Single(run.Report, row => row.StartsWith("member-exit-occurrence ",
                StringComparison.Ordinal));
            string value = line.Substring("member-exit-occurrence ".Length);
            Assert.NotEqual("none", value);
            return new DateTimeOffset(long.Parse(value, CultureInfo.InvariantCulture), TimeSpan.Zero);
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

        private static void CompleteItem(JsonElement item, long windows)
        {
            Assert.Equal("Required", item.GetProperty("requirement").GetString());
            Assert.Equal(windows, Count(item, "expected"));
            Assert.Equal(windows, Count(item, "present"));
            Assert.Equal(0, Count(item, "missing"));
            Assert.Equal(0, Count(item, "pending"));
            Assert.Equal(0, Count(item, "unknown"));
            Assert.Equal("Complete", item.GetProperty("standing").GetString());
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
            return StockRunnerCase.Step("call", "BeginExecution", label + "-attempt", label + "-invocation",
                label + "-run", label + "-test");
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
