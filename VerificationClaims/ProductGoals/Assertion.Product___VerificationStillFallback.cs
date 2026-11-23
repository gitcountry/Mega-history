//◆ Scope: Checks stock-runner verification still timing, page identity and retained bytes.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Mega.Tests.TestFacilities.Serves_LoopbackHttp;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class VerificationStillFallbackProductTest
    {
        //◆ Scope:        Also checks last-use package removal preserves the report, data, still and publication.
        [Fact]
        public void VerificationOnAStaticPage_PublishesThatPageBeforeTheNextRowNavigates()
        {
            const string page = "VerificationStillFallback";
            const string group = "Session";
            const string attempt = "sf-attempt";
            const string runId = "sf-run";
            const string scriptId = "sf-script";
            var runner = StockRunnerCase.OwnStage();
            string retainedStill = null;
            var settings = new List<string>(StockRunnerCase.EvidenceSettings);
            settings.Insert(settings.Count - 1, "obligation=VerificationStills,Optional,run");
            File.WriteAllLines(runner.SettingsFile, settings, new UTF8Encoding(false));

            using (var server = new LoopbackHttpServer())
            {
                server.Answer("/static", new LoopbackHttpAnswer(200,
                    "<!doctype html><body style='background:rgb(180,20,30)'><p id='value'>ready</p>",
                    "text/html; charset=utf-8"));
                server.Answer("/after", new LoopbackHttpAnswer(200,
                    "<!doctype html><body style='background:rgb(20,30,180)'><p id='value'>next</p>",
                    "text/html; charset=utf-8"));

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Age the page's last visual change through an ordinary neutral wait.
                //◇   Because:    No redraw follows on the static page, so its initial frame lies outside the lead-in.
                SlimRun run = runner.Run(
                    StockRunnerCase.Step("make"),
                    StockRunnerCase.Step("call", "BeginExecution", attempt, "sf-invocation", runId,
                        scriptId),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", page, "1", group,
                        "EstablishSession", server.Origin + "/static"),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", page, "2", group,
                        "SetOperationTimeout", "\t11000"),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", page, "3", group,
                        "WaitCondition", "#never\tNeutral\tvisible"),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", page, "4", group,
                        "VerifyProperty", "#value\ttext\tready"),
                    StockRunnerCase.Step("call", "ExecuteAuthoredRow", page, "5", group,
                        "Navigate", server.Origin + "/after"),
                    StockRunnerCase.Step("call", "EndExecution"),
                    StockRunnerCase.Step("call", "Dispose"));

                Assert.True(run.Launch.NormalCompletion && run.Drained, run.Describe());
                Assert.StartsWith("Neutral: ", run.Answers[4]);
                Assert.StartsWith("Passed: ", run.Answers[5]);
                Assert.StartsWith("Passed: ", run.Answers[6]);
                Assert.Equal("Released: Succeeded", run.Answers[7]);

                Dictionary<string, string> environment = runner.CompleteEnvironment();
                StockRunnerReview.Locate(runner, environment, runId, scriptId, attempt,
                    out string execution, out string activation);
                StockRunnerReview.FinalWait(runner, environment, "verification-still", execution, activation);
                var timeline = StockRunnerReview.ReadTimeline(runner, environment, execution, activation);
                JsonElement verified = StockRunnerReview.FindCommand(timeline, page, group, "4");
                JsonElement navigation = StockRunnerReview.FindCommand(timeline, page, group, "5");
                string row = verified.GetProperty("admission").GetProperty("reference").GetProperty("admissionId")
                    .GetString();
                JsonElement rowEnd = verified.GetProperty("result").GetProperty("observations")
                    .GetProperty("observed");
                JsonElement nextStart = navigation.GetProperty("admission").GetProperty("started");
                CommandRun rows = runner.Command(environment, "--mega-review", "rows", "--execution", execution,
                    "--activation", activation, "--max-items", "1000", "--max-bytes", "8388608", "--format", "json");
                Assert.Equal(0, rows.Launch.ExitCode);
                using (JsonDocument document = JsonDocument.Parse(rows.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    var stills = answer.GetProperty("index").EnumerateArray().Where(item =>
                        item.GetProperty("role").GetString() == "AdmittedStill").ToArray();
                    JsonElement candidate = Assert.Single(stills.Where(item =>
                        item.GetProperty("rawFrame").ValueKind != JsonValueKind.Null
                        && item.GetProperty("commands").EnumerateArray().Any(command =>
                            command.GetProperty("admissionId").GetString() == row)));
                    JsonElement raw = candidate.GetProperty("rawFrame");
                    JsonElement captured = raw.GetProperty("represented");
                    Assert.Equal(rowEnd.GetProperty("clockDomain").GetString(),
                        captured.GetProperty("clockDomain").GetString());
                    Assert.Equal(nextStart.GetProperty("clockDomain").GetString(),
                        captured.GetProperty("clockDomain").GetString());
                    Assert.InRange(ReceiptTick(captured), ReceiptTick(rowEnd), ReceiptTick(nextStart));

                    string relative = raw.GetProperty("relativePath").GetString();
                    Assert.Equal("frames/frame-still-" + row + ".jpg", relative);
                    JsonElement accepted = Assert.Single(stills.Where(item =>
                        item.GetProperty("artifact").ValueKind != JsonValueKind.Null
                        && item.GetProperty("artifact").GetProperty("relativePath").GetString() == relative));
                    string path = Path.Combine(runner.DataRoot, execution.ToLowerInvariant(),
                        accepted.GetProperty("artifact").GetProperty("relativePath").GetString());
                    retainedStill = path;
                    using (var image = new Bitmap(path))
                    {
                        Color center = image.GetPixel(image.Width / 2, image.Height / 2);
                        Assert.True(center.R > 150 && center.B < 60, "published still is not the static red page");
                    }
                }
            }
            string stage = Path.GetDirectoryName(runner.Deployment);
            string fixtureSettings = stage + ".fixture.settings";
            File.WriteAllText(fixtureSettings, "last-use cleanup sentinel");
            string report = runner.NewFile("kept-after-stage-removal.txt");
            File.WriteAllText(report, "case evidence stays");
            string published = Directory.GetFiles(runner.PublicationRoot, "*", SearchOption.AllDirectories).First();
            runner.RemovePrivateStage();
            Assert.False(Directory.Exists(stage));
            Assert.False(File.Exists(runner.SettingsFile));
            Assert.False(File.Exists(fixtureSettings));
            Assert.Equal("case evidence stays", File.ReadAllText(report));
            Assert.True(Directory.Exists(runner.DataRoot));
            Assert.True(Directory.Exists(runner.PublicationRoot));
            Assert.True(File.Exists(retainedStill));
            Assert.True(File.Exists(published));
        }

        //◆ Scope:        Observes retained pixels and row timing on ordinary Chrome pages.
        //◆               Select the repainting delayed-token cell for the separately witnessed load run.
        [Fact]
        public void VerificationStillTiming_RecordsWhetherAScreenshotShowsALaterPaintPhase()
        {
            const string page = "VerificationStillPaintLab";
            const string group = "Session";
            const string attempt = "paint-lab-attempt";
            const string runId = "paint-lab-run";
            const string scriptId = "paint-lab-script";
            foreach (bool animation in new[] { true })
            foreach (bool delayed in new[] { true })
            {
                const string label = "repainting-later-phase";
                var runner = StockRunnerCase.OwnStage();
                var settings = new List<string>(StockRunnerCase.EvidenceSettings);
                settings.Insert(settings.Count - 1, "obligation=VerificationStills,Optional,run");
                File.WriteAllLines(runner.SettingsFile, settings, new UTF8Encoding(false));
                using (var server = new LoopbackHttpServer())
                {
                    server.Answer("/paint", new LoopbackHttpAnswer(200, PaintLabPage(animation, delayed),
                        "text/html; charset=utf-8"));
                    var steps = new List<string>
                    {
                        StockRunnerCase.Step("make"),
                        StockRunnerCase.Step("call", "BeginExecution", attempt, "paint-lab-invocation", runId, scriptId),
                        StockRunnerCase.Step("call", "ExecuteAuthoredRow", page, "1", group,
                            "EstablishSession", server.Origin + "/paint"),
                        StockRunnerCase.Step("call", "ExecuteAuthoredRow", page, "2", group,
                            "SetOperationTimeout", "\t3500")
                    };
                    for (int epoch = 1; epoch <= 20; epoch++)
                    {
                        string token = epoch.ToString(CultureInfo.InvariantCulture);
                        string target = "#token[data-epoch='" + token + "']";
                        steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", page,
                            (epoch * 3).ToString(CultureInfo.InvariantCulture), group, "ActivateTarget", "#advance"));
                        steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", page,
                            (epoch * 3 + 1).ToString(CultureInfo.InvariantCulture), group,
                            "WaitCondition", target + "\tNeutral\ttext_equals\t" + token));
                        steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", page,
                            (epoch * 3 + 2).ToString(CultureInfo.InvariantCulture), group,
                            "VerifyProperty", target + "\tdata-paint-phase\tContains\t" + token + "-"));
                    }
                    steps.Add(StockRunnerCase.Step("call", "EndExecution"));
                    steps.Add(StockRunnerCase.Step("call", "Dispose"));
                    SlimRun run = runner.Run(steps.ToArray());
                    Assert.True(run.Launch.NormalCompletion && run.Drained, run.Describe());
                    Assert.Equal("Released: Succeeded", run.Answers[run.Answers.Length - 2]);
                    Dictionary<string, string> environment = runner.CompleteEnvironment();
                    StockRunnerReview.Locate(runner, environment, runId, scriptId, attempt,
                        out string execution, out string activation);
                    StockRunnerReview.FinalWait(runner, environment, label, execution, activation);

                    CommandRun rows = runner.Command(environment, "--mega-review", "rows", "--execution", execution,
                        "--activation", activation, "--max-items", "1000", "--max-bytes", "8388608", "--format", "json");
                    Assert.Equal(0, rows.Launch.ExitCode);
                    File.WriteAllText(runner.NewFile(label + "-paint-lab-rows.json"), rows.Output, new UTF8Encoding(false));
                    string csv = runner.NewFile(label + "-paint-lab.csv");
                    using (var report = new StreamWriter(csv, false, new UTF8Encoding(false)))
                    using (JsonDocument document = JsonDocument.Parse(rows.Output))
                    {
                        JsonElement answer = document.RootElement.GetProperty("answer");
                        Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
                        List<JsonElement> timeline = answer.GetProperty("timeline").EnumerateArray().ToList();
                        JsonElement[] stills = answer.GetProperty("index").EnumerateArray().Where(item =>
                            item.GetProperty("role").GetString() == "AdmittedStill").ToArray();
                        report.WriteLine("cell,epoch,route,readPhase,pixelEpoch,pixelPhase,r,g,b,receiptTicksFromStart,receiptTicksFromEnd,file,execution,activation");
                        for (int epoch = 1; epoch <= 20; epoch++)
                        {
                            int ordinal = epoch * 3 + 2;
                            Assert.StartsWith("Passed: ", run.Answers[1 + ordinal]);
                            JsonElement command = StockRunnerReview.FindCommand(timeline, page, group,
                                ordinal.ToString(CultureInfo.InvariantCulture));
                            JsonElement admission = command.GetProperty("admission");
                            string id = admission.GetProperty("reference").GetProperty("admissionId").GetString();
                            JsonElement observations = command.GetProperty("result").GetProperty("observations");
                            string observedValue = observations.GetProperty("details").EnumerateArray().Single()
                                .GetProperty("cells").EnumerateArray().Single().GetProperty("protectedObserved").GetString();
                            string token = epoch.ToString(CultureInfo.InvariantCulture);
                            Assert.Contains(observedValue, new[] { token + "-early", token + "-later" });
                            string readPhase = observedValue.Substring(token.Length + 1);
                            JsonElement end = observations.GetProperty("observed");
                            JsonElement start = admission.GetProperty("started");
                            var candidates = stills.Where(item => item.GetProperty("rawFrame").ValueKind != JsonValueKind.Null
                                && item.GetProperty("commands").EnumerateArray().Any(c => c.GetProperty("admissionId").GetString() == id))
                                .ToArray();
                            if (candidates.Length == 0)
                            {
                                report.WriteLine("{0},{1},none,{2},,,,,,,,,{3},{4}", label, epoch, readPhase, execution, activation);
                                continue;
                            }

                            JsonElement frame = Assert.Single(candidates).GetProperty("rawFrame");
                            string relative = frame.GetProperty("relativePath").GetString();
                            JsonElement qualified = Assert.Single(stills.Where(item =>
                                item.GetProperty("artifact").ValueKind != JsonValueKind.Null
                                && item.GetProperty("artifact").GetProperty("relativePath").GetString() == relative
                                && item.GetProperty("artifact").GetProperty("command").GetProperty("admissionId").GetString() == id))
                                .GetProperty("artifact");
                            string retained = Path.Combine(runner.DataRoot, execution.ToLowerInvariant(), relative);
                            byte[] bytes = File.ReadAllBytes(retained);
                            using (var digest = SHA256.Create())
                            {
                                string hash = BitConverter.ToString(digest.ComputeHash(bytes)).Replace("-", "");
                                Assert.Equal(qualified.GetProperty("content").GetProperty("sha256").GetString(),
                                    hash.ToLowerInvariant());
                            }
                            JsonElement how = frame.GetProperty("represented");
                            Assert.Equal(end.GetProperty("clockDomain").GetString(), how.GetProperty("clockDomain").GetString());
                            Assert.Equal(start.GetProperty("clockDomain").GetString(), how.GetProperty("clockDomain").GetString());
                            long fromEnd = ReceiptTick(how) - ReceiptTick(end);
                            bool screenshot = relative == "frames/frame-still-" + id + ".jpg";
                            Assert.True(screenshot ? fromEnd >= 0 : fromEnd <= 0, relative);
                            using (var stream = new MemoryStream(bytes))
                            using (var image = new Bitmap(stream))
                            {
                                Color sample = image.GetPixel(image.Width / 2, image.Height / 2);
                                int early = PaintEpoch(sample);
                                int later = PaintEpoch(Color.FromArgb(sample.R, sample.G, Math.Max(0, sample.B - 32)));
                                int pixelEpoch = early >= 0 && later < 0 ? early : later >= 0 && early < 0 ? later : -1;
                                string pixelPhase = pixelEpoch < 0 ? "unknown" : early >= 0 ? "early" : "later";
                                report.WriteLine("{0},{1},{2},{3},{4},{5},{6},{7},{8},{9},{10},{11},{12},{13}", label, epoch,
                                    screenshot ? "screenshot" : "borrowed", readPhase, pixelEpoch, pixelPhase,
                                    sample.R, sample.G, sample.B, ReceiptTick(how) - ReceiptTick(start), fromEnd, relative,
                                    execution, activation);
                            }
                        }
                    }
                }
                runner.RemovePrivateStage();
            }
        }

        //◆ Scope:        Distinct center colors witness sequential paint states. Only the off-center spinner animates.
        //◆               The delayed token witnesses page scheduling through two animation frames, then a timer,
        //◆               without reading a display clock or holding a provider call.
        private static string PaintLabPage(bool animation, bool delayed)
        {
            return "<!doctype html><style>html,body{margin:0;height:100%;background:rgb(48,48,48)}"
                + "#advance{position:fixed;top:8px;left:8px}#token{position:fixed;left:-9999px}"
                + (animation ? "#spin{position:fixed;left:10px;top:40px;width:24px;height:24px;"
                    + "background:#fff;opacity:.8;animation:r 360ms linear infinite}@keyframes r{to{transform:rotate(360deg)}}" : "")
                + "</style><button id='advance'>Change</button><div id='spin'></div><span id='token'></span>"
                + "<script>let epoch=0;const token=document.querySelector('#token');"
                + "document.querySelector('#advance').onclick=()=>{const n=++epoch;setTimeout(()=>{"
                + "const c=[48+64*(n%3),48+64*(Math.floor(n/3)%3),48+64*Math.floor(n/9)];"
                + "document.body.style.background='rgb('+c.join(',')+')';"
                + "const show=()=>{token.dataset.epoch=n;token.textContent=String(n);token.dataset.paintPhase=n+'-early';"
                + "setTimeout(()=>{if(token.dataset.epoch!==String(n))return;c[2]+=32;"
                + "document.body.style.background='rgb('+c.join(',')+')';token.dataset.paintPhase=n+'-later';},75);};"
                + (delayed ? "requestAnimationFrame(()=>requestAnimationFrame(()=>setTimeout(show,100)));" : "show();")
                + "},350);};</script>";
        }

        private static int PaintEpoch(Color pixel)
        {
            int r = (int)Math.Round((pixel.R - 48) / 64.0);
            int g = (int)Math.Round((pixel.G - 48) / 64.0);
            int b = (int)Math.Round((pixel.B - 48) / 64.0);
            if (r < 0 || r > 2 || g < 0 || g > 2 || b < 0 || b > 2
                || Math.Abs(pixel.R - (48 + r * 64)) > 20
                || Math.Abs(pixel.G - (48 + g * 64)) > 20
                || Math.Abs(pixel.B - (48 + b * 64)) > 20) return -1;
            return r + g * 3 + b * 9;
        }


        private static long ReceiptTick(JsonElement observation)
        {
            return long.Parse(observation.GetProperty("receiptTick").GetString(), CultureInfo.InvariantCulture);
        }
    }
}
