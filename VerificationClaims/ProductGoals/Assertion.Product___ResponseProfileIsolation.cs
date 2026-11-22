//◆ Scope: Prove profile isolation, held-response release, same-runner progress and later owned cleanup.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Mega.Tests.TestFacilities.Serves_LoopbackHttp;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class ResponseProfileIsolationProductTest
    {
        //◆ Scope:
        //◆   Covers:     Real stock runners, shared storage, one private profile, native held HTTP and owned Job drain.
        //◆   Excludes:   Worker lingering; saturation unless supplied by the run; denial and failing End are separate.
        [Fact]
        public void HeldProfiledRequest_DoesNotBlockThePeerOrItsOwnUnprofiledSuccessor_AndDrainsBeforeTheAnswer()
        {
            using (var server = new LoopbackHttpServer())
            {
                var cohort = ConcurrentRunnerIsolationCase.OwnStages(2, true);
                StockRunnerCase first = cohort.Runner(0);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Use shipping terms with zero worker lingering in both private stages.
                //◇   Because:    Two queued workers otherwise each pay30s; that cannot fit the responder's60s hold.
                string activeSettings = File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                    "evidence.settings.default")).Replace("admission-worker-idle-bound-ms=30000",
                        "admission-worker-idle-bound-ms=0");
                Assert.Contains("admission-worker-idle-bound-ms=0", activeSettings);
                for (int index = 0; index < 2; index++)
                    File.WriteAllText(cohort.Runner(index).SettingsFile, activeSettings, new UTF8Encoding(false));
                LoopbackAnswerGate held = server.CreateAnswerGate();
                server.Answer("/mock", new LoopbackHttpAnswer(200, "live"));
                server.Answer("/held", new LoopbackHttpAnswer(200, "released", gate: held));
                server.Answer("/page", new LoopbackHttpAnswer(200,
                    "<!doctype html><link rel='icon' href='data:,'><p id='value'>ready</p>"
                    + "<button id='hold' onclick=\"fetch('/held').catch(()=>{});"
                    + "document.getElementById('value').textContent='requested'\">hold</button>", "text/html"));
                string profileFolder = first.SettingsFile.Substring(0,
                    first.SettingsFile.Length - ".evidence.settings".Length) + ".response-profiles";
                Directory.CreateDirectory(profileFolder);
                File.WriteAllText(Path.Combine(profileFolder, "isolation.json"), JsonSerializer.Serialize(new
                {
                    version = 1, liveHosts = new[] { "127.0.0.1" },
                    rules = new[] { new { id = "mock", method = "GET", url = server.Origin + "/mock", status = 503,
                        body = "fake" } }
                }), new UTF8Encoding(false));
                var environments = new[] { ReadEnvironment(cohort, 0), ReadEnvironment(cohort, 1) };
                string start = first.NewFile("start-held-request.txt"), finish = first.NewFile("finish-first.txt");
                string peer = cohort.Runner(1).NewFile("finish-peer.txt");
                string nonce = Guid.NewGuid().ToString("N");
                var reports = new ConcurrentDictionary<int, string>();
                Task<ConcurrentRun[]> running = Task.Run(() => cohort.RunAll(2,
                    index => Steps(index, server.Origin, start, finish, peer, nonce),
                    (index, path) => reports[index] = path));
                ConcurrentRun[] results = null;
                Exception failure = null;
                var hold = new Stopwatch();
                TimeSpan holdLimit = TimeSpan.FromTicks(LoopbackHttpServer.GateBound.Ticks * 9 / 10);
                try
                {
                    Assert.True(SpinWait.SpinUntil(() => HasLabel(reports, 0, "first-ready")
                        && HasLabel(reports, 1, "peer-ready"), LoopbackHttpServer.GateBound),
                        "both real sessions did not reach their pre-hold markers");
                    Assert.DoesNotContain(server.Requests(), request => request.Path == "/mock");
                    //◆ BoundInference:
                    //◆   From:       The watch starts before the trigger is admitted, not after a late parent wake.
                    //◆   Warrants:   Its elapsed interval bounds the native hold from above, including under load.
                    long holdEntry = Stopwatch.GetTimestamp();
                    hold.Start();
                    File.WriteAllText(first.NewFile("hold-clock.json"), JsonSerializer.Serialize(new
                    {
                        entryTick = holdEntry, frequency = Stopwatch.Frequency,
                        scope = "QPC immediately before the parent hold watch; bounds its elapsed time from above"
                    }), new UTF8Encoding(false));
                    File.WriteAllText(start, nonce);
                    Await(() => server.Requests().Any(request => request.Path == "/held")
                        && HasLabel(reports, 0, "first-held"), hold, holdLimit, "native held request");
                    File.WriteAllText(peer, nonce);
                    Await(() => HasLabel(reports, 1, "peer-finished"), hold, holdLimit, "peer completion during hold");
                    File.WriteAllText(finish, nonce);
                    Await(() => running.IsCompleted, hold, holdLimit, "both owned runner Jobs draining during hold");
                    results = running.GetAwaiter().GetResult();
                    foreach (ConcurrentRun result in results)
                    {
                        Assert.Null(result.Failure);
                        Assert.True(result.Run.Launch.NormalCompletion && result.Run.Drained, result.Describe());
                        Assert.Equal("0", result.Run.RunnerExit);
                        Assert.Equal(FixtureEntryChild.Completed, result.Run.Launch.ExitCode);
                    }
                    Assert.Equal("Released: Succeeded", results[0].Run.Answers[6]);
                    Assert.Equal("Released: Succeeded", results[0].Run.Answers[13]);
                    Assert.Equal("Released: Succeeded", results[1].Run.Answers[5]);
                    StockRunnerReview.Locate(first, environments[0], "profile-isolation-run", "Profiles.Isolation.First",
                        "first-request", out string execution, out string activation);
                    Assert.Equal(results[0].Run.Answers[2], execution);
                    StockRunnerReview.FinalWait(first, environments[0], "held-before-answer", execution, activation);
                    Assert.Equal("Succeeded", StockRunnerReview.PublishedOutcome(first, environments[0], execution, activation));
                }
                catch (Exception caught) { failure = caught; }
                finally
                {
                    held.Release();
                    hold.Stop();
                    foreach (string marker in new[] { start, finish, peer })
                    {
                        try { File.WriteAllText(marker, nonce); }
                        catch (Exception caught) { failure = Combine(failure, caught); }
                    }
                    try { results = running.GetAwaiter().GetResult(); }
                    catch (Exception caught) { failure = Combine(failure, caught); }
                    if (results != null)
                    {
                        try { File.WriteAllText(first.NewFile("held-profile-cohort-results.txt"),
                            string.Join(Environment.NewLine, results.Select(result => result.Describe())), new UTF8Encoding(false)); }
                        catch (Exception caught) { failure = Combine(failure, caught); }
                    }
                }
                if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
                Assert.True(hold.Elapsed < holdLimit, "the responder's own backstop would make this a vacuous hold");
                Assert.Equal(15, results[0].Run.Answers.Length);
                Assert.Equal(7, results[1].Run.Answers.Length);
                foreach (int at in new[] { 3, 4, 5, 11, 12 }) Assert.StartsWith("Passed: ", results[0].Run.Answers[at]);
                foreach (int at in new[] { 3, 4 }) Assert.StartsWith("Passed: ", results[1].Run.Answers[at]);
                Assert.Single(server.Requests(), request => request.Path == "/held");
                Assert.Equal(2, server.Requests().Count(request => request.Path == "/mock"));
                var bindings = new HashSet<string>(StringComparer.Ordinal);
                var hosts = new HashSet<string>(StringComparer.Ordinal);
                VerifyExecution(cohort, environments, 0, "Profiles.Isolation.First", "first-request",
                    results[0].Run.Answers[2], results[0].Run, true, bindings, hosts);
                VerifyExecution(cohort, environments, 0, "Profiles.Isolation.Successor", "successor-request",
                    results[0].Run.Answers[10], results[0].Run, false, bindings, hosts);
                VerifyExecution(cohort, environments, 1, "Profiles.Isolation.Peer", "peer-request",
                    results[1].Run.Answers[2], results[1].Run, false, bindings, hosts);
                string[] lines = results[0].Run.Report;
                var sent = DriverClockObservation.Read(lines, "first-end-sent");
                File.WriteAllText(first.NewFile("profile-isolation-times.json"), JsonSerializer.Serialize(new
                {
                    activeEvidenceSettings = activeSettings,
                    heldWindowMilliseconds = hold.Elapsed.TotalMilliseconds,
                    holdBackstopMilliseconds = LoopbackHttpServer.GateBound.TotalMilliseconds,
                    endMilliseconds = DriverClockObservation.MillisecondsBetween(sent,
                        DriverClockObservation.Read(lines, "first-end-returned")),
                    endToSuccessorCheckMilliseconds = DriverClockObservation.MillisecondsBetween(sent,
                        DriverClockObservation.Read(lines, "successor-checked"))
                }), new UTF8Encoding(false));
                cohort.RemovePrivateStages();
            }
        }

        private static Exception Combine(Exception primary, Exception secondary)
        { return primary == null ? secondary : new AggregateException(primary, secondary); }

        private static Dictionary<string, string> ReadEnvironment(ConcurrentRunnerIsolationCase cohort, int index)
        {
            Dictionary<string, string> environment = cohort.Runner(index).CompleteEnvironment();
            environment["MEGA_DATA_ROOT"] = cohort.SharedDataRoot;
            environment["MEGA_PUBLICATION_ROOT"] = cohort.SharedPublicationRoot;
            return environment;
        }

        private static void Await(Func<bool> ready, Stopwatch watch, TimeSpan limit, string label)
        {
            TimeSpan remaining = limit - watch.Elapsed;
            Assert.True(remaining > TimeSpan.Zero && SpinWait.SpinUntil(ready, remaining),
                "did not establish " + label + " inside the unchanged responder hold");
        }

        private static bool HasLabel(ConcurrentDictionary<int, string> reports, int index, string label)
        {
            return reports.TryGetValue(index, out string path)
                && StockRunnerProgress.Read(path).ClockLabels.Contains(label);
        }

        private static string[] Steps(int index, string origin, string start, string finish, string peer, string nonce)
        {
            bool first = index == 0;
            string request = first ? "first-request" : "peer-request";
            var steps = new List<string>
            {
                StockRunnerCase.Step("make-as", "first"),
                StockRunnerCase.Step("call-as", "first", "BeginExecution", request, request + "-invocation",
                    "profile-isolation-run", first ? "Profiles.Isolation.First" : "Profiles.Isolation.Peer"),
                StockRunnerCase.Step("call-as", "first", "ExecutionIdentity"),
                Row("first", "1", "EstablishSession", origin + "/page" + (first ? "\tisolation" : ""))
            };
            if (first) steps.Add(Row("first", "2", "CheckHttpStatus", "/mock\t503"));
            steps.Add(StockRunnerCase.Step("observe-clock", first ? "first-ready" : "peer-ready"));
            steps.Add(StockRunnerCase.Step("await-marker", first ? start : peer, nonce, "90000"));
            if (first)
            {
                steps.Add(Row("first", "3", "ActivateTarget", "#hold"));
                steps.Add(StockRunnerCase.Step("observe-clock", "first-held"));
                steps.Add(StockRunnerCase.Step("await-marker", finish, nonce, "90000"));
                steps.Add(StockRunnerCase.Step("observe-clock", "first-end-sent"));
            }
            else steps.Add(Row("first", "2", "CheckHttpStatus", "/mock\t200"));
            steps.Add(StockRunnerCase.Step("call-as", "first", "EndExecution"));
            steps.Add(StockRunnerCase.Step("observe-clock", first ? "first-end-returned" : "peer-ended"));
            steps.Add(StockRunnerCase.Step("call-as", "first", "Dispose"));
            if (!first) steps.Add(StockRunnerCase.Step("observe-clock", "peer-finished"));
            else
            {
                steps.Add(StockRunnerCase.Step("make-as", "next"));
                steps.Add(StockRunnerCase.Step("call-as", "next", "BeginExecution", "successor-request",
                    "successor-invocation", "profile-isolation-run", "Profiles.Isolation.Successor"));
                steps.Add(StockRunnerCase.Step("call-as", "next", "ExecutionIdentity"));
                steps.Add(Row("next", "1", "EstablishSession", origin + "/page"));
                steps.Add(Row("next", "2", "CheckHttpStatus", "/mock\t200"));
                steps.Add(StockRunnerCase.Step("observe-clock", "successor-checked"));
                steps.Add(StockRunnerCase.Step("call-as", "next", "EndExecution"));
                steps.Add(StockRunnerCase.Step("call-as", "next", "Dispose"));
            }
            steps.Add(StockRunnerCase.Step("observe"));
            return steps.ToArray();
        }

        private static string Row(string fixture, string row, string command, string fields)
        { return StockRunnerCase.Step("call-as", fixture, "ExecuteAuthoredRow", "Isolation", row, "Session", command, fields); }

        private static void VerifyExecution(ConcurrentRunnerIsolationCase cohort, Dictionary<string, string>[] environments,
            int index, string test, string attempt, string expectedExecution, SlimRun nativeRun, bool profiled,
            HashSet<string> bindings, HashSet<string> hosts)
        {
            StockRunnerCase runner = cohort.Runner(index);
            StockRunnerReview.Locate(runner, environments[index], "profile-isolation-run", test, attempt,
                out string execution, out string activation);
            Assert.Equal(expectedExecution, execution);
            Assert.True(bindings.Add(execution + ":" + activation));
            StockRunnerReview.FinalWait(runner, environments[index], attempt, execution, activation);
            Assert.Equal("Succeeded", StockRunnerReview.PublishedOutcome(runner, environments[index], execution, activation));
            CommandRun overview = cohort.Read(index, "--mega-review", "overview", "--execution", execution,
                "--activation", activation, "--format", "json");
            Assert.True(overview.Launch.NormalCompletion && overview.Launch.SingleProcess, overview.Describe());
            Assert.Equal(0, overview.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(overview.Output))
            {
                JsonElement view = document.RootElement.GetProperty("answer").GetProperty("overview");
                JsonElement owner = view.GetProperty("activation").GetProperty("runner");
                Assert.Equal(nativeRun.RunnerPid, owner.GetProperty("pid").GetInt32());
                Assert.Equal(nativeRun.RunnerCreatedTicks, owner.GetProperty("startTime").GetDateTimeOffset().UtcTicks);
                Assert.True(hosts.Add(view.GetProperty("activation").GetProperty("host").GetRawText()));
                Assert.Equal(cohort.SharedPublicationRoot, view.GetProperty("configuredPublication")
                    .GetProperty("destination").GetString());
            }
            var timeline = StockRunnerReview.ReadTimeline(runner, environments[index], execution, activation);
            JsonElement establish = StockRunnerReview.FindCommand(timeline, "Isolation", "Session", "1");
            JsonElement check = StockRunnerReview.FindCommand(timeline, "Isolation", "Session", "2");
            JsonElement details = establish.GetProperty("result").GetProperty("observations").GetProperty("details");
            Assert.Equal(profiled, details.EnumerateArray().Any(detail => detail.GetProperty("identity")
                .GetString() == "response-profile:isolation"));
            Assert.Equal(profiled, check.GetProperty("result").GetProperty("observations").GetProperty("details")
                .EnumerateArray().Any(detail => detail.GetProperty("stage").GetString() == "mock-status-observed"));
        }
    }
}
