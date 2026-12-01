//◆ Scope: Prove frozen responses and policy failures through the stock runner and public Review.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using Mega.Tests.TestFacilities.Serves_LoopbackHttp;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    //◆ Scope:
    //◆   Covers:     Real fixture/host/browser, deployed files, durable observations and public review in one runner.
    //◆   Excludes:   Concurrent runner isolation, receiving load, Java page rendering and decoded video pixels.
    public sealed class ResponseProfileProductTest
    {
        //◆ Scope:
        //◆   Covers:     End with a browser request still awaiting its configured fake reply, then a live successor
        //◆               on the same stock runner; exact callback entry is observed in the provider's native cases.
        //◆   Excludes:   A cleanup deadline under continuous CPU saturation.
        [Fact]
        public void PendingFakeReply_DoesNotHoldEndOrTheSameRunnerSuccessorForItsDelay()
        {
            using (var server = new LoopbackHttpServer())
            {
                const int delay = 60000;
                server.Answer("/delayed", new LoopbackHttpAnswer(200, Page("real successor"), "text/html"));
                server.Answer("/page", new LoopbackHttpAnswer(200,
                    "<!doctype html><link rel='icon' href='data:,'><p id='value'>ready</p>"
                        + "<button id='go' onclick=\"document.getElementById('value').textContent='pending';"
                        + "fetch('/delayed').then(r=>r.text()).then(()=>{document.getElementById('value')"
                        + ".textContent='answered'}).catch(()=>{document.getElementById('value')"
                        + ".textContent='rejected'})\">go</button>", "text/html"));
                var runner = StockRunnerCase.OwnStage();
                string profiles = ProfilesAt(runner);
                File.WriteAllText(Path.Combine(profiles, "portable.json"), JsonSerializer.Serialize(new
                {
                    version = 1, liveHosts = new[] { "127.0.0.1" },
                    rules = new[] { new { id = "delayed", method = "GET", url = server.Origin + "/delayed",
                        status = 200, body = "fake reply", delayMs = delay } }
                }), new UTF8Encoding(false));
                var environment = runner.CompleteEnvironment();
                SlimRun run = runner.Run(environment,
                    StockRunnerCase.Step("make-as", "first"),
                    StockRunnerCase.Step("call-as", "first", "BeginExecution", "pending-fake-attempt",
                        "pending-fake-invocation", "pending-fake-run", "Profiles.Delay.End"),
                    Row("first", "1", "EstablishSession", server.Origin + "/page\tportable"),
                    Row("first", "2", "VerifyProperty", "#value\ttext\tready"),
                    StockRunnerCase.Step("observe-clock", "fake-trigger"),
                    Row("first", "3", "ActivateTarget", "#go"),
                    Row("first", "4", "VerifyProperty", "#value\ttext\tpending"),
                    StockRunnerCase.Step("call-as", "first", "EndExecution"),
                    StockRunnerCase.Step("call-as", "first", "Dispose"),
                    StockRunnerCase.Step("make-as", "second"),
                    StockRunnerCase.Step("call-as", "second", "BeginExecution", "pending-fake-successor",
                        "pending-fake-successor-invocation", "pending-fake-run", "Profiles.Delay.Successor"),
                    Row("second", "1", "EstablishSession", server.Origin + "/delayed"),
                    Row("second", "2", "VerifyProperty", "#value\ttext\treal successor"),
                    StockRunnerCase.Step("observe-clock", "successor-checked"),
                    StockRunnerCase.Step("call-as", "second", "EndExecution"),
                    StockRunnerCase.Step("call-as", "second", "Dispose"));
                Assert.True(run.Launch.NormalCompletion && run.Drained, run.Describe());
                Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
                Assert.Equal("0", run.RunnerExit);
                Assert.Equal(14, run.Answers.Length);
                foreach (int at in new[] { 2, 3, 4, 5, 10, 11 }) Assert.StartsWith("Passed: ", run.Answers[at]);
                Assert.Equal("Released: Succeeded", run.Answers[6]);
                Assert.Equal("Released: Succeeded", run.Answers[12]);
                double progress = DriverClockObservation.MillisecondsBetween(
                    DriverClockObservation.Read(run.Report, "fake-trigger"),
                    DriverClockObservation.Read(run.Report, "successor-checked"));
                Assert.True(progress < delay / 2, "successor waited into the configured fake delay: " + progress);
                Assert.Single(server.Requests(), request => request.Path == "/delayed");
                StockRunnerReview.Locate(runner, environment, "pending-fake-run", "Profiles.Delay.End",
                    "pending-fake-attempt", out string execution, out string activation);
                StockRunnerReview.FinalWait(runner, environment, "pending-fake", execution, activation);
                Assert.Equal("Succeeded", StockRunnerReview.PublishedOutcome(runner, environment, execution, activation));
            }
        }

        [Fact]
        public void FrozenSelection_KeepsBodyBytesAcrossSessions_AndRefreshesThemForTheNextExecutionOnTheSameRunner()
        {
            using (var server = new Mega.Tests.TestFacilities.Serves_LoopbackHttp.LoopbackHttpServer())
            {
                server.Answer("/page", new Mega.Tests.TestFacilities.Serves_LoopbackHttp.LoopbackHttpAnswer(200,
                    Page("real backend"), "text/html"));
                var runner = StockRunnerCase.OwnStage();
                string profiles = ProfilesAt(runner);
                WriteProfile(profiles, server.Origin + "/page");
                string body = Path.Combine(profiles, "page.html");
                File.WriteAllText(body, Page("frozen one"), new UTF8Encoding(false));
                var environment = runner.CompleteEnvironment();
                const string runId = "profile-snapshot-run";
                const string firstTest = "Profiles.Freeze.KeepsBytes";
                const string secondTest = "Profiles.Freeze.RefreshesBytes";
                string marker = runner.NewFile("profile-edited.txt");
                string nonce = Guid.NewGuid().ToString("N");
                StockRunnerAfterLabelObserver observer = null;
                SlimRun run = null;
                Exception failure = null;
                try
                {
                    run = runner.Run(environment,
                        report => observer = new StockRunnerAfterLabelObserver(runner, environment, report,
                            "first-profile-read", 60000, marker, nonce, runId, firstTest, "profile-attempt-one",
                            (subject, read, execution, activation) =>
                                File.WriteAllText(body, Page("fresh two"), new UTF8Encoding(false))),
                        StockRunnerCase.Step("make-as", "first"),
                        StockRunnerCase.Step("call-as", "first", "BeginExecution", "profile-attempt-one",
                            "profile-invocation-one", runId, firstTest),
                        Row("first", "1", "EstablishSession", server.Origin + "/page\tportable"),
                        Row("first", "2", "VerifyProperty", "#value\ttext\tfrozen one"),
                        StockRunnerCase.Step("observe-clock", "first-profile-read"),
                        StockRunnerCase.Step("await-marker", marker, nonce, "90000"),
                        Row("first", "3", "EndSession", ""),
                        Row("first", "4", "EstablishSession", server.Origin + "/page"),
                        Row("first", "5", "VerifyProperty", "#value\ttext\tfrozen one"),
                        StockRunnerCase.Step("call-as", "first", "EndExecution"),
                        StockRunnerCase.Step("call-as", "first", "Dispose"),
                        StockRunnerCase.Step("make-as", "second"),
                        StockRunnerCase.Step("call-as", "second", "BeginExecution", "profile-attempt-two",
                            "profile-invocation-two", runId, secondTest),
                        Row("second", "1", "EstablishSession", server.Origin + "/page\tportable"),
                        Row("second", "2", "VerifyProperty", "#value\ttext\tfresh two"),
                        StockRunnerCase.Step("call-as", "second", "EndExecution"),
                        StockRunnerCase.Step("call-as", "second", "Dispose"));
                }
                catch (Exception error) { failure = error; }
                finally
                {
                    if (observer != null)
                    {
                        observer.Stop();
                        try { observer.Join(60000); }
                        catch (Exception error) { failure = failure == null ? error : new AggregateException(failure, error); }
                    }
                }
                if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
                Assert.True(run.Launch.NormalCompletion && run.Drained, run.Describe());
                Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
                Assert.Equal("0", run.RunnerExit);
                Assert.Equal(15, run.Answers.Length);
                foreach (int at in new[] { 2, 3, 4, 5, 6, 11, 12 }) Assert.StartsWith("Passed: ", run.Answers[at]);
                Assert.Equal("Released: Succeeded", run.Answers[7]);
                Assert.Equal("Released: Succeeded", run.Answers[13]);
                Assert.DoesNotContain(server.Requests(), request => request.Path == "/page");

                StockRunnerReview.Locate(runner, environment, runId, firstTest, "profile-attempt-one",
                    out string firstExecution, out string firstActivation);
                StockRunnerReview.Locate(runner, environment, runId, secondTest, "profile-attempt-two",
                    out string secondExecution, out string secondActivation);
                Assert.NotEqual(firstExecution, secondExecution);
                var first = StockRunnerReview.ReadTimeline(runner, environment, firstExecution, firstActivation);
                var second = StockRunnerReview.ReadTimeline(runner, environment, secondExecution, secondActivation);
                JsonElement sessionOne = StockRunnerReview.FindCommand(first, "Profiles", "Session", "1");
                JsonElement sessionTwo = StockRunnerReview.FindCommand(first, "Profiles", "Session", "4");
                JsonElement refreshed = StockRunnerReview.FindCommand(second, "Profiles", "Session", "1");
                Assert.Equal(Identity(sessionOne, "source-sha256:"), Identity(sessionTwo, "source-sha256:"));
                Assert.Equal(Identity(sessionOne, "source-sha256:"), Identity(refreshed, "source-sha256:"));
                Assert.Equal(Identity(sessionOne, "snapshot-sha256:"), Identity(sessionTwo, "snapshot-sha256:"));
                Assert.NotEqual(Identity(sessionOne, "snapshot-sha256:"), Identity(refreshed, "snapshot-sha256:"));
            }
        }

        //◆ Scope:
        //◆   Covers:     Two GraphQL operations posted to one address through the stock runner, each answered by
        //◆               its own profile rule, with no backend request; the second as an expectRequest row with a
        //◆               body field, whose reviewed origin names that operation's rule.
        //◆   Excludes:   Body-shape and strict UTF-8 twins, owned by the provider's native cases.
        [Fact]
        public void OperationRules_AnswerTwoOperationsOnOneAddressThroughTheStockRunner_AndAWatchedBodyNamesItsRule()
        {
            using (var server = new LoopbackHttpServer())
            {
                server.Answer("/graphql", new LoopbackHttpAnswer(200, "backend", "text/plain"));
                server.Answer("/page", new LoopbackHttpAnswer(200, "<!doctype html><link rel='icon' href='data:,'>"
                    + "<p id='value'>ready</p>" + Operation("orders", "Orders") + Operation("customer", "Customer"),
                    "text/html"));
                var runner = StockRunnerCase.OwnStage();
                string profiles = ProfilesAt(runner);
                File.WriteAllText(Path.Combine(profiles, "portable.json"), JsonSerializer.Serialize(new
                {
                    version = 1, liveHosts = new[] { "127.0.0.1" },
                    rules = new[]
                    {
                        new { id = "orders", method = "POST", url = server.Origin + "/graphql",
                            operationName = "Orders", status = 200, body = "orders-answer" },
                        new { id = "customer", method = "POST", url = server.Origin + "/graphql",
                            operationName = "Customer", status = 201, body = "customer-answer" },
                    }
                }), new UTF8Encoding(false));
                var environment = runner.CompleteEnvironment();
                SlimRun run = runner.Run(environment,
                    StockRunnerCase.Step("make-as", "first"),
                    StockRunnerCase.Step("call-as", "first", "BeginExecution", "operation-attempt",
                        "operation-invocation", "operation-run", "Profiles.Operations.OneAddress"),
                    Row("first", "1", "EstablishSession", server.Origin + "/page\tportable"),
                    Row("first", "2", "ActivateTarget", "#orders"),
                    Row("first", "3", "VerifyProperty", "#value\ttext\torders-answer"),
                    Row("first", "4", "ActivateTarget", "#customer\texpectRequest\tPOST\t" + server.Origin
                        + "/graphql\t201\t1500\toperationName=\"Customer\""),
                    Row("first", "5", "VerifyProperty", "#value\ttext\tcustomer-answer"),
                    StockRunnerCase.Step("call-as", "first", "EndExecution"),
                    StockRunnerCase.Step("call-as", "first", "Dispose"));
                Assert.True(run.Launch.NormalCompletion && run.Drained, run.Describe());
                Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
                Assert.Equal("0", run.RunnerExit);
                Assert.Equal(9, run.Answers.Length);
                for (int at = 2; at <= 6; at++) Assert.StartsWith("Passed: ", run.Answers[at]);
                Assert.Equal("Released: Succeeded", run.Answers[7]);
                Assert.DoesNotContain(server.Requests(), request => request.Path == "/graphql");

                StockRunnerReview.Locate(runner, environment, "operation-run", "Profiles.Operations.OneAddress",
                    "operation-attempt", out string execution, out string activation);
                StockRunnerReview.FinalWait(runner, environment, "operation", execution, activation);
                var timeline = StockRunnerReview.ReadTimeline(runner, environment, execution, activation);
                JsonElement watched = StockRunnerReview.FindCommand(timeline, "Profiles", "Session", "4");
                JsonElement[] details = watched.GetProperty("result").GetProperty("observations")
                    .GetProperty("details").EnumerateArray().ToArray();
                JsonElement origin = Assert.Single(details, detail => detail.GetProperty("identity").GetString()
                    .StartsWith("response-profile:", StringComparison.Ordinal));
                Assert.Equal("response-profile:portable:rule:customer", origin.GetProperty("identity").GetString());
                Assert.Equal("configured-mock-status-observed", origin.GetProperty("stage").GetString());
                Assert.Contains(details, detail => detail.GetProperty("stage").GetString() == "body-matches");
            }
        }

        private static string Operation(string id, string name)
        {
            return "<button id='" + id + "' onclick=\"fetch('/graphql',{method:'POST',headers:{'Content-Type':"
                + "'application/json'},body:JSON.stringify({operationName:'" + name + "',query:'query " + name
                + " { id }'})}).then(r=>r.text()).then(t=>{document.getElementById('value').textContent=t})\">"
                + id + "</button>";
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold the external script until the last authored row has returned Passed.
        //◇   Because:    The next verification observes the exact policy failure. A network signal after a denial
        //◇               would itself be denied; a signal issued earlier need not be decided earlier.
        [Fact]
        public void PolicyFaultBetweenRows_FailsTheNextRow_PublishesItsEndVideo_AndLeavesTheSuccessorLive()
        {
            using (var server = new LoopbackHttpServer())
            {
                const string query = "shipping-profile-query-that-must-not-be-retained";
                string deniedOrigin = "http://localhost:" + server.Port;
                LoopbackAnswerGate held = server.CreateAnswerGate();
                server.Answer("/release-script", new LoopbackHttpAnswer(200,
                    "fetch('" + deniedOrigin + "/denied?private=" + query + "').catch(()=>{"
                        + "document.getElementById('value').textContent='denial decided'});",
                    "text/javascript", gate: held));
                server.Answer("/denied", new LoopbackHttpAnswer(200, "must not arrive"));
                server.Answer("/page", new LoopbackHttpAnswer(200, Page("real backend"), "text/html"));
                var runner = StockRunnerCase.OwnStage();
                var settings = new List<string>(StockRunnerCase.EvidenceSettings);
                settings.Insert(settings.Count - 1, "obligation=FailureVideo,Required,BlockingFailure");
                File.WriteAllLines(runner.SettingsFile, settings, new UTF8Encoding(false));
                string profiles = ProfilesAt(runner);
                string json = JsonSerializer.Serialize(new
                {
                    version = 1, liveHosts = new[] { "127.0.0.1" },
                    rules = new object[0]
                });
                //◇ CiteReliedOnFact:
                //◇   Source: Pinned Chrome's Network.loadingFailed and Audits.issueAdded in the native B0 probe.
                //◇   Fact: A fulfilled page has Unknown address space and cannot fetch the real loopback hold.
                //◇         This real permitted document keeps the browser's own local-network permission intact.
                server.Answer("/profile-page", new LoopbackHttpAnswer(200,
                    "<!doctype html><link rel='icon' href='data:,'><p id='value'>profile page</p>"
                        + "<button id='go' onclick=\"document.getElementById('value').textContent='script requested';"
                        + "var s=document.createElement('script');s.onerror=function(){document.getElementById('value')"
                        + ".textContent='script error'};s.src='" + server.Origin
                        + "/release-script';document.head.appendChild(s)\">go</button>", "text/html"));
                File.WriteAllText(Path.Combine(profiles, "portable.json"), json, new UTF8Encoding(false));
                var environment = runner.CompleteEnvironment();
                string marker = runner.NewFile("profile-fault-ready.txt");
                string nonce = Guid.NewGuid().ToString("N");
                const string runId = "profile-end-run", test = "Profiles.End.PolicyFaultBetweenRows", attempt = "profile-end-attempt";
                StockRunnerAfterLabelObserver observer = null;
                SlimRun run = null;
                Exception failure = null;
                try
                {
                    run = runner.Run(environment,
                        report => observer = new StockRunnerAfterLabelObserver(runner, environment, report,
                            "last-passed-profile-row", 60000, marker, nonce, runId, test, attempt,
                            (subject, read, execution, activation) =>
                            {
                                AwaitRequest(server, "/release-script");
                                held.Release();
                            }),
                        StockRunnerCase.Step("make-as", "first"),
                        StockRunnerCase.Step("call-as", "first", "BeginExecution", attempt,
                            "profile-end-invocation", runId, test),
                        Row("first", "1", "EstablishSession", server.Origin + "/profile-page\tportable"),
                        Row("first", "2", "ActivateTarget", "#go"),
                        Row("first", "3", "VerifyProperty", "#value\ttext\tscript requested"),
                        StockRunnerCase.Step("observe-clock", "last-passed-profile-row"),
                        StockRunnerCase.Step("await-marker", marker, nonce, "90000"),
                        Row("first", "4", "WaitCondition", "#value\tVerification\ttext_equals\tdenial decided"),
                        StockRunnerCase.Step("call-as", "first", "EndExecution"),
                        StockRunnerCase.Step("call-as", "first", "Dispose"),
                        StockRunnerCase.Step("make-as", "second"),
                        StockRunnerCase.Step("call-as", "second", "BeginExecution", "profile-live-attempt",
                            "profile-live-invocation", runId, "Profiles.End.LiveSuccessor"),
                        Row("second", "1", "EstablishSession", deniedOrigin + "/page"),
                        Row("second", "2", "VerifyProperty", "#value\ttext\treal backend"),
                        StockRunnerCase.Step("call-as", "second", "EndExecution"),
                        StockRunnerCase.Step("call-as", "second", "Dispose"));
                }
                catch (Exception error) { failure = error; }
                finally
                {
                    held.Release();
                    if (observer != null)
                    {
                        observer.Stop();
                        try { observer.Join(60000); }
                        catch (Exception error) { failure = failure == null ? error : new AggregateException(failure, error); }
                    }
                }
                if (failure != null) throw new InvalidOperationException(run == null ? "runner did not return"
                    : run.Describe() + "; backend paths: " + string.Join(",", server.Requests().Select(request => request.Path)), failure);
                Assert.True(run.Launch.NormalCompletion && run.Drained, run.Describe());
                Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
                Assert.Equal("0", run.RunnerExit);
                Assert.Equal(14, run.Answers.Length);
                foreach (int at in new[] { 2, 3, 4, 10, 11 }) Assert.StartsWith("Passed: ", run.Answers[at]);
                Assert.Contains("__EXCEPTION__:", run.Answers[5]);
                Assert.Contains("FailedContinue:", run.Answers[5]);
                Assert.Equal("Released: Failed", run.Answers[6]);
                Assert.Equal("Released: Succeeded", run.Answers[12]);
                Assert.DoesNotContain(server.Requests(), request => request.Path == "/denied");
                Assert.Single(server.Requests(), request => request.Path == "/page");
                StockRunnerReview.Locate(runner, environment, runId, test, attempt,
                    out string executionId, out string activationId);
                StockRunnerReview.FinalWait(runner, environment, "profile-end", executionId, activationId);
                Assert.Equal("Failed", StockRunnerReview.PublishedOutcome(runner, environment, executionId, activationId));
                CommandRun overview = runner.Command(environment, "--mega-review", "overview", "--execution", executionId,
                    "--activation", activationId, "--format", "json");
                Assert.True(overview.Launch.NormalCompletion && overview.Launch.SingleProcess, overview.Describe());
                Assert.Equal(0, overview.Launch.ExitCode);
                string explainedLifecycle;
                using (JsonDocument document = JsonDocument.Parse(overview.Output))
                {
                    JsonElement failures = document.RootElement.GetProperty("answer").GetProperty("failureItems");
                    Assert.Equal("2", failures.GetProperty("total").GetString());
                    JsonElement[] items = failures.GetProperty("items").EnumerateArray().ToArray();
                    Assert.Equal(2, items.Length);
                    Assert.Equal("command-failed", items[0].GetProperty("kind").GetString());
                    Assert.Equal("response-policy-fault", items[1].GetProperty("kind").GetString());
                    Assert.Equal(JsonValueKind.Null, items[1].GetProperty("command").ValueKind);
                    explainedLifecycle = items[1].GetProperty("lifecycleIdentity").GetString();
                    JsonElement video = Assert.Single(document.RootElement.GetProperty("answer").GetProperty("overview")
                        .GetProperty("completeness").GetProperty("items").EnumerateArray(),
                        item => item.GetProperty("source").GetString() == "FailureVideo");
                    Assert.Equal("Complete", video.GetProperty("standing").GetString());
                    Assert.Equal("1", video.GetProperty("expected").GetString());
                    Assert.Equal("1", video.GetProperty("present").GetString());
                }
                var timeline = StockRunnerReview.ReadTimeline(runner, environment, executionId, activationId);
                JsonElement ended = Assert.Single(timeline.Where(entry => entry.TryGetProperty("lifecycle", out var item)
                    && item.ValueKind != JsonValueKind.Null && item.GetProperty("kind").GetString() == "NormalEnd"
                    && item.GetProperty("effect").GetString() == "Failed"))
                    .GetProperty("lifecycle");
                Assert.Equal(ended.GetProperty("identity").GetString(), explainedLifecycle);
                Assert.NotEqual(JsonValueKind.Null, ended.GetProperty("session").ValueKind);
                JsonElement failed = StockRunnerReview.FindCommand(timeline, "Profiles", "Session", "4");
                Assert.Equal("response-profile:denied-request", failed.GetProperty("result")
                    .GetProperty("observations").GetProperty("providerCode").GetString());
                Assert.Equal("ContinuationPermitted", failed.GetProperty("admission").GetProperty("classification").GetString());
                JsonElement diagnosticRow = Assert.Single(timeline.Where(entry =>
                    entry.GetProperty("diagnostics").ValueKind != JsonValueKind.Null
                    && entry.GetProperty("diagnostics").GetProperty("diagnostics").EnumerateArray()
                        .Any(item => item.GetProperty("kind").GetString() == "response-profile.denied")))
                    .GetProperty("diagnostics");
                JsonElement diagnostic = Assert.Single(diagnosticRow.GetProperty("diagnostics").EnumerateArray(),
                    item => item.GetProperty("kind").GetString() == "response-profile.denied");
                Assert.Equal("GET " + deniedOrigin + "/denied", diagnostic.GetProperty("message").GetString());
                Assert.Equal(ended.GetProperty("session").GetProperty("sessionId").GetString(),
                    diagnosticRow.GetProperty("session").GetProperty("sessionId").GetString());
                Assert.Equal(ended.GetProperty("session").GetProperty("occurrence").GetInt32(),
                    diagnosticRow.GetProperty("session").GetProperty("occurrence").GetInt32());
                JsonElement priorPoint = StockRunnerReview.FindCommand(timeline, "Profiles", "Session", "3")
                    .GetProperty("result").GetProperty("observations").GetProperty("observed");
                JsonElement faultPoint = diagnostic.GetProperty("observed");
                JsonElement failedPoint = failed.GetProperty("result").GetProperty("observations").GetProperty("observed");
                Assert.Equal(priorPoint.GetProperty("clockDomain").GetString(), faultPoint.GetProperty("clockDomain").GetString());
                Assert.Equal(failedPoint.GetProperty("clockDomain").GetString(), faultPoint.GetProperty("clockDomain").GetString());
                Assert.InRange(long.Parse(faultPoint.GetProperty("receiptTick").GetString(), CultureInfo.InvariantCulture),
                    long.Parse(priorPoint.GetProperty("receiptTick").GetString(), CultureInfo.InvariantCulture),
                    long.Parse(failedPoint.GetProperty("receiptTick").GetString(), CultureInfo.InvariantCulture));
                CommandRun rows = runner.Command(environment, "--mega-review", "rows", "--execution", executionId,
                    "--activation", activationId, "--max-items", "1000", "--max-bytes", "8388608", "--format", "json");
                Assert.True(rows.Launch.NormalCompletion && rows.Launch.SingleProcess, rows.Describe());
                Assert.Equal(0, rows.Launch.ExitCode);
                Assert.DoesNotContain(query, rows.Output);
                using (JsonDocument document = JsonDocument.Parse(rows.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    JsonElement trigger = Assert.Single(answer.GetProperty("triggers")
                        .EnumerateArray(), item => item.GetProperty("class").GetString() == "BlockingFailure");
                    Assert.Equal(ended.GetProperty("identity").GetString(), trigger.GetProperty("lifecycleIdentity").GetString());
                    Assert.Equal(JsonValueKind.Null, trigger.GetProperty("command").ValueKind);
                    //◆ BoundInference:
                    //◆   From:       A completed job's qualified output and its exact boundary-window key.
                    //◆   Warrants:   The output belongs to this End, without inventing links absent from raw triggers.
                    JsonElement job = Assert.Single(answer.GetProperty("jobs").EnumerateArray());
                    string window = Assert.Single(job.GetProperty("job").GetProperty("windowIds").EnumerateArray()).GetString();
                    Assert.Equal("window-boundary-" + ended.GetProperty("identity").GetString() + "-BlockingFailure", window);
                    Assert.Equal("Completed", job.GetProperty("progress").GetProperty("standing").GetString());
                    JsonElement output = job.GetProperty("progress").GetProperty("output");
                    Assert.Equal("Mp4", output.GetProperty("representation").GetString());
                    Assert.Equal(job.GetProperty("job").GetProperty("jobId").GetString(), output.GetProperty("jobId").GetString());
                }
            }
        }

        private static void AwaitRequest(LoopbackHttpServer server, string path)
        {
            var waited = Stopwatch.StartNew();
            while (!server.Requests().Any(request => request.Path == path))
            {
                if (waited.ElapsedMilliseconds >= 10000)
                    throw new TimeoutException("no actual loopback request arrived for " + path);
                Thread.Sleep(10);
            }
        }

        private static string Row(string fixture, string row, string command, string fields)
        { return StockRunnerCase.Step("call-as", fixture, "ExecuteAuthoredRow", "Profiles", row, "Session", command, fields); }

        private static string ProfilesAt(StockRunnerCase runner)
        {
            const string suffix = ".evidence.settings";
            Assert.EndsWith(suffix, runner.SettingsFile);
            string profiles = runner.SettingsFile.Substring(0, runner.SettingsFile.Length - suffix.Length)
                + ".response-profiles";
            Directory.CreateDirectory(profiles);
            return profiles;
        }

        private static void WriteProfile(string profiles, string address)
        {
            string json = JsonSerializer.Serialize(new
            {
                version = 1, liveHosts = new string[0],
                rules = new[] { new { id = "page", method = "GET", url = address, status = 200,
                    headers = new Dictionary<string, string> { { "Content-Type", "text/html; charset=utf-8" } },
                    bodyFile = "page.html" } }
            });
            File.WriteAllText(Path.Combine(profiles, "portable.json"), json, new UTF8Encoding(false));
        }

        private static string Page(string value)
        { return "<!doctype html><html><head><link rel='icon' href='data:,'></head><body><p id='value'>"
            + value + "</p></body></html>"; }

        private static string Identity(JsonElement command, string prefix)
        {
            JsonElement[] details = command.GetProperty("result").GetProperty("observations").GetProperty("details")
                .EnumerateArray().ToArray();
            Assert.Contains(details, detail => detail.GetProperty("identity").GetString() == "response-profile:portable");
            return Assert.Single(details, detail => detail.GetProperty("identity").GetString()
                .StartsWith(prefix, StringComparison.Ordinal)).GetProperty("identity").GetString();
        }
    }
}
