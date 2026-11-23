//◆ Scope: Prove the published video of a long explicit wait contains a frame painted after the ordinary cap.
using System;
using System.Collections.Generic;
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
    public sealed class LateWaitFootageProductTest
    {
        private const string Page = "LateWait";
        private const string Group = "FailureEvidence";
        private const string Attempt = "late-wait";
        private const string RunName = "late-wait-run";
        private const string TestName = "late-wait-script";
        private const int WaitLimitMs = 105000;
        private const int MarkerDelayMs = 98000;
        private const int FailureTailMs = 1500;

        [Fact]
        public void StockRunner_PublishesDecodableFootageOfAPaintAfterTheOrdinaryProtectionCap()
        {
            using (var server = new LoopbackHttpServer())
            {
                server.Answer("/wait", new LoopbackHttpAnswer(200, MarkerPage(), "text/html"));
                StockRunnerCase recorder = StockRunnerCase.OwnStage();
                var settings = new List<string>(StockRunnerCase.EvidenceSettings);
                settings.Insert(settings.Count - 1, "obligation=FailureVideo,Required,ContinuedFailure");
                settings.Insert(settings.Count - 1, "failure-tail-ms=" + FailureTailMs.ToString(CultureInfo.InvariantCulture));
                File.WriteAllLines(recorder.SettingsFile, settings, new UTF8Encoding(false));
                Dictionary<string, string> environment = recorder.CompleteEnvironment();

                SlimRun run = recorder.RunWithin(environment, null, 175000, 165000,
                    StockRunnerCase.Step("make"),
                    StockRunnerCase.Step("call", "BeginExecution", Attempt, "late-wait-invocation", RunName, TestName),
                    Row("1", "EstablishSession", server.Origin + "/wait"),
                    Row("2", "ActivateTarget", "#arm"),
                    Row("3", "WaitUntil", "#absent\t" + WaitLimitMs.ToString(CultureInfo.InvariantCulture)),
                    StockRunnerCase.Step("call", "EndExecution"),
                    StockRunnerCase.Step("call", "Dispose"));

                Assert.True(run.Launch.NormalCompletion && run.Drained, run.Describe());
                Assert.Equal("0", run.RunnerExit);
                Assert.Equal("Passed: ", run.Answers[2]);
                Assert.Equal("Passed: ", run.Answers[3]);
                Assert.Contains("FailedContinue: the ready condition was not established before the wait limit",
                    run.Answers[4]);
                Assert.Equal("Released: Failed", run.Answers[5]);

                StockRunnerReview.Locate(recorder, environment, RunName, TestName, Attempt, out string execution,
                    out string activation);
                StockRunnerReview.FinalWait(recorder, environment, Attempt, execution, activation);
                Assert.Equal("Failed", StockRunnerReview.PublishedOutcome(recorder, environment, execution, activation));
                byte[] video = ReadPublishedLateVideo(recorder, environment, execution, activation);

                server.Answer("/verify", new LoopbackHttpAnswer(200, PlaybackPage(video), "text/html"));
                StockRunnerCase player = new StockRunnerCase();
                SlimRun playback = player.Run(StockRunnerCase.Step("make"),
                    StockRunnerCase.Step("call", "BeginExecution", "decode-attempt", "decode-invocation",
                        "decode-run", "decode-script"),
                    Row("1", "EstablishSession", server.Origin + "/verify"),
                    Row("2", "WaitUntil", "#marker-decoded\t16000\t#decode-failed"),
                    StockRunnerCase.Step("call", "EndExecution"),
                    StockRunnerCase.Step("call", "Dispose"));
                Assert.True(playback.Launch.NormalCompletion && playback.Drained, playback.Describe());
                Assert.Equal("0", playback.RunnerExit);
                Assert.Equal("Passed: ", playback.Answers[3]);
                Assert.Equal("Released: Succeeded", playback.Answers[4]);
                recorder.RemovePrivateStage();
            }
        }

        private static byte[] ReadPublishedLateVideo(StockRunnerCase runner, Dictionary<string, string> environment,
            string execution, string activation)
        {
            CommandRun rows = runner.Command(environment, "--mega-review", "rows", "--execution", execution,
                "--activation", activation, "--format", "json", "--max-items", "4000", "--max-bytes", "8388608");
            Assert.True(rows.Launch.NormalCompletion && rows.Launch.SingleProcess, rows.Describe());
            Assert.Equal(0, rows.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(rows.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Found", answer.GetProperty("status").GetString());
                Assert.Equal(JsonValueKind.Null, answer.GetProperty("after").ValueKind);
                var timeline = answer.GetProperty("timeline").EnumerateArray().ToList();
                JsonElement armed = StockRunnerReview.FindCommand(timeline, Page, Group, "2");
                JsonElement waiting = StockRunnerReview.FindCommand(timeline, Page, Group, "3");
                Assert.Equal("WaitExpired", waiting.GetProperty("result").GetProperty("kind").GetString());
                long earliestPaint = Receipt(armed.GetProperty("admission").GetProperty("started"))
                    + TimeSpan.FromMilliseconds(MarkerDelayMs).Ticks;
                long waitStart = Receipt(waiting.GetProperty("admission").GetProperty("started"));
                Assert.True(earliestPaint > waitStart + TimeSpan.FromSeconds(90).Ticks,
                    "the marker must start strictly after the old protection cap");

                JsonElement continued = Assert.Single(answer.GetProperty("triggers").EnumerateArray()
                    .Where(trigger => trigger.GetProperty("class").GetString() == "ContinuedFailure"));
                long failed = Receipt(continued.GetProperty("observed"));
                Assert.True(failed > earliestPaint && failed > waitStart + TimeSpan.FromSeconds(90).Ticks);
                JsonElement jobEntry = Assert.Single(answer.GetProperty("jobs").EnumerateArray());
                JsonElement job = jobEntry.GetProperty("job");
                Assert.Equal(failed - TimeSpan.FromSeconds(10).Ticks, Tick(job.GetProperty("firstTick")));
                Assert.Equal(failed + TimeSpan.FromMilliseconds(FailureTailMs).Ticks, Tick(job.GetProperty("lastTick")));
                Assert.Equal("Completed", jobEntry.GetProperty("progress").GetProperty("standing").GetString());

                JsonElement artifact = Assert.Single(answer.GetProperty("index").EnumerateArray()
                    .Where(entry => entry.GetProperty("role").GetString() == "VideoOutput")).GetProperty("artifact");
                string path = Path.Combine(runner.PublicationRoot, execution.ToLowerInvariant(),
                    artifact.GetProperty("relativePath").GetString());
                byte[] bytes = File.ReadAllBytes(path);
                using (SHA256 hash = SHA256.Create())
                    Assert.Equal(artifact.GetProperty("content").GetProperty("sha256").GetString(),
                        BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant());
                return bytes;
            }
        }

        private static long Receipt(JsonElement observed) => Tick(observed.GetProperty("receiptTick"));

        private static long Tick(JsonElement tick) => long.Parse(tick.GetString(), CultureInfo.InvariantCulture);

        private static string Row(string number, string intent, string fields) =>
            StockRunnerCase.Step("call", "ExecuteAuthoredRow", Page, number, Group, intent, fields);

        private static string MarkerPage() =>
            "<!doctype html><style>body{background:#27252b;color:white}</style><button id=arm>Arm</button>"
            + "<span id=paint></span><script>document.getElementById('arm').onclick=()=>{"
            + "setTimeout(()=>{document.body.style.background='#20c840';let n=0;"
            + "setInterval(()=>{document.getElementById('paint').textContent=String(++n)},350)},"
            + MarkerDelayMs.ToString(CultureInfo.InvariantCulture) + ")}</script>";

        private static string PlaybackPage(byte[] video) =>
            "<!doctype html><p id=marker-decoded hidden>Late marker decoded</p>"
            + "<p id=decode-failed hidden>Playback failed</p><video id=video muted playsinline preload=auto></video>"
            + "<canvas id=sample width=1 height=1 hidden></canvas><script>"
            + "const video=document.getElementById('video');"
            + "const ctx=document.getElementById('sample').getContext('2d',{willReadFrequently:true});"
            + "const failed=()=>{document.getElementById('decode-failed').hidden=false};"
            + "function sample(){try{ctx.drawImage(video,Math.floor(video.videoWidth/2),"
            + "Math.floor(video.videoHeight/2),1,1,0,0,1,1);const p=ctx.getImageData(0,0,1,1).data;"
            + "if(p[0]<80&&p[1]>145&&p[2]<120){document.getElementById('marker-decoded').hidden=false;"
            + "video.pause();return}video.requestVideoFrameCallback(sample)}catch{failed()}}"
            + "video.addEventListener('error',failed);video.addEventListener('ended',failed);"
            + "const bytes=Uint8Array.from(atob('" + Convert.ToBase64String(video) + "'),x=>x.charCodeAt(0));"
            + "video.src=URL.createObjectURL(new Blob([bytes],{type:'video/mp4'}));"
            + "video.requestVideoFrameCallback(sample);video.play().catch(failed)</script>";
    }
}
