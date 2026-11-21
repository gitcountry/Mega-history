//◆ Scope: Checks that a stock-runner verification still shows the static page before the next row navigates.
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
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

        private static long ReceiptTick(JsonElement observation)
        {
            return long.Parse(observation.GetProperty("receiptTick").GetString(), CultureInfo.InvariantCulture);
        }
    }
}
