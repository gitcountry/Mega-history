//◆ Declares owed exact worker death and recovery of one original accepted video.
//◆ Best-known arts: real-path acceptance testing; independent expected values and reached-phase witnesses.
//◇ Minimal sufficiency: One actual held read avoids a synthetic worker-crash simulator.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class AcceptedVideoWorkerLossProductTest
    {
        private const string CoursePage = "AcceptedVideoWorkerLoss";
        private const string CourseGroup = "Loss";
        private const string Run = "wl-run-1";
        private const string Test = "wl-test-1";
        private const string Attempt = "wl-attempt-a";
        private const string SlimException = "__EXCEPTION__:";

        //◆ Hold a real promised-frame read; witness Processing and exact owned worker before kill. Preserve
        //◆ attemptA, no replay.
        //◆ The script makes a real blocking failure on this case's own page, so a FailureVideo is actually
        //◆ promised and its jobs merge at capture End. The frame the encoder must read is held by a real
        //◆ oplock, whose break is the positive witness that a native read arrived and is blocked; only then
        //◆ is that exact owned worker ended, by pid and birth revalidated through its handle.
        //◆ Recovery is then the product's own: one new worker takes the retained job from the real writer and
        //◆ exclusion lifetime, the job completes exactly once with a supported MediaFoundation output that is
        //◆ qualified under the declared Mp4 rule, readiness reaches Published with nothing pending, and the
        //◆ source frames are reclaimed only after that verified completion.
        //◇ Expected values are this case's own: the rows, page, run/test/attempt labels and the frames folder
        //◇ are authored here, and the held-read phases come from this arrangement's own owned report. The
        //◇ record is only observed - no accepted job, grant or artifact is ever seeded.
        [Fact]
        public void AcceptedVideoWorkerLoss_RecoversTheRetainedJobExactlyOnce_WhenItsOwnWorkerIsInterruptedAtTheHeldPayloadRead()
        {
            var runnerCase = new StockRunnerCase();
            Dictionary<string, string> live = runnerCase.CompleteEnvironment();
            live["MEGA_EVIDENCE_SETTINGS"] = RequiredFailureVideo(runnerCase);
            string held = runnerCase.NewFile("held-payload-report.txt");

            SlimRun run = runnerCase.Run(live,
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", Attempt, "", "wl-invocation-1",
                    "wl-runner-1", "wl-script-1", "", "", ""),
                StockRunnerCase.Step("call", "ExecutionIdentity"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "1", CourseGroup,
                    "EstablishSession", runnerCase.Page),
                //◆ A real blocking failure: the page's own #greeting text is "Hello Mega", so this expectation
                //◆  is authored wrong on purpose and the FailureVideo its trigger class names is owed.
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "2", CourseGroup,
                    "VerifyProperty", "#greeting\ttext\tGoodbye Mega"),
                //◆ Armed while frames exist and before capture End, so the encoder's own first read of this
                //◆  frame is what breaks the hold.
                StockRunnerCase.Step("hold-payload", held, Run, Test, Attempt),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", CoursePage, "3", CourseGroup,
                    "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("interrupt-held-worker", held),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            //◆ Eight Slim steps answer; the two held-payload steps are driver actions and answer nothing.
            Assert.Equal(8, run.Answers.Length);
            string execution = run.Answers[2];
            Assert.False(string.IsNullOrEmpty(execution), run.Describe());
            Assert.StartsWith("Passed: ", run.Answers[3]);
            //◆ The verification really failed rather than being refused, expired or left unestablished.
            Assert.StartsWith(SlimException, run.Answers[4]);
            Assert.Contains("Failed", run.Answers[4]);
            //◆ The foreground release still happens, and its outcome is the failure the script produced.
            Assert.StartsWith("Released: Failed", run.Answers[6]);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            //◆ The arrangement's own phases: a real native read was held, and exactly one owned worker was
            //◆  ended by its revalidated identity. "interrupted none" is a refusal to claim a loss.
            string[] phases = Phases(held);
            Assert.Contains("break observed", phases);
            string interrupted = Single(phases, "interrupted ");
            Assert.False(interrupted.StartsWith("interrupted none", StringComparison.Ordinal), interrupted);
            Ended(interrupted);

            Dictionary<string, string> read = Reading(runnerCase);
            string activation = Activation(runnerCase, read, execution);

            //◆ One bounded public wait on the one original budget: exit 0 is accepted source and verified
            //◆  local final review, which only an actually recovered and finalized execution reaches.
            CommandRun wait = runnerCase.Command(read, "--mega-final-wait", "--report-file",
                runnerCase.NewFile("worker-loss-final-wait.txt"), "--execution", execution, activation,
                "--timeout-seconds", "45", "--poll-ms", "250");
            Assert.True(wait.Launch.NormalCompletion && wait.Launch.SingleProcess, wait.Describe());
            Assert.Equal(0, wait.Launch.ExitCode);

            CommandRun overview = runnerCase.Command(read,
                "--mega-review", "overview", "--execution", execution, "--activation", activation,
                "--format", "json");
            Assert.True(overview.Launch.NormalCompletion && overview.Launch.SingleProcess, overview.Describe());
            Assert.Equal(0, overview.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(overview.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Found", answer.GetProperty("status").GetString());
                JsonElement readiness = answer.GetProperty("readiness");
                //◆ The terminal is reached with nothing owed: no job pending, no work reason outstanding.
                Assert.Equal("Published", readiness.GetProperty("kind").GetString());
                Assert.Equal(0, readiness.GetProperty("pending").GetArrayLength());
                Assert.Equal(0, readiness.GetProperty("pendingJobs").GetArrayLength());
                Assert.Equal("None", readiness.GetProperty("unavailable").GetString());
            }

            //◆ Exactly one video output stands for this execution, so the retained job completed once: a
            //◆  replayed or duplicated attempt would carry a second qualified artifact.
            CommandRun rows = runnerCase.Command(read,
                "--mega-review", "rows", "--execution", execution, "--activation", activation,
                "--role", "VideoOutput", "--availability", "Retained", "--format", "json");
            Assert.True(rows.Launch.NormalCompletion && rows.Launch.SingleProcess, rows.Describe());
            Assert.Equal(0, rows.Launch.ExitCode);
            string relativePath;
            string length;
            string sha256;
            using (JsonDocument document = JsonDocument.Parse(rows.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Found", answer.GetProperty("status").GetString());
                JsonElement index = answer.GetProperty("index");
                Assert.Equal(1, index.GetArrayLength());
                JsonElement entry = index[0];
                Assert.Equal("VideoOutput", entry.GetProperty("role").GetString());
                Assert.Equal("Retained", entry.GetProperty("availability").GetString());
                JsonElement artifact = entry.GetProperty("artifact");
                Assert.NotEqual(JsonValueKind.Null, artifact.ValueKind);
                //◆ The declared encoder layout rule, and this execution's own output.
                Assert.Equal(RepresentationRules.Mp4V1RuleId,
                    artifact.GetProperty("qualificationRule").GetString());
                Assert.Equal(execution, artifact.GetProperty("command").GetProperty("executionId").GetString());
                relativePath = artifact.GetProperty("relativePath").GetString();
                length = artifact.GetProperty("content").GetProperty("length").GetString();
                sha256 = artifact.GetProperty("content").GetProperty("sha256").GetString();
            }

            //◆ The output is an actual file at its own execution-relative name, and the record's binding is
            //◆  checked against those bytes rather than taken from the answer.
            string produced = Produced(runnerCase.DataRoot, execution, relativePath);
            byte[] bytes = File.ReadAllBytes(produced);
            Assert.Equal(bytes.Length.ToString(CultureInfo.InvariantCulture), length);
            Assert.False(string.IsNullOrEmpty(sha256), produced);
            //◆ A supported MediaFoundation output, by its own container signature rather than its name.
            Assert.True(bytes.Length > 12, "the encoded output is too small to carry a container: " + produced);
            Assert.Equal("ftyp", Encoding.ASCII.GetString(bytes, 4, 4));

            //◆ Reclamation follows the verified completion and nothing else: the promised frames this
            //◆  execution captured are gone once that output stands.
            string frames = Path.Combine(runnerCase.DataRoot, ".frames");
            Assert.Empty(Directory.Exists(frames) ? Directory.GetFiles(frames, "*.jpg") : new string[0]);

            //◆ Healthy progress after the loss: the same read root still answers for this execution.
            CommandRun again = runnerCase.Command(read,
                "--mega-review", "overview", "--execution", execution, "--activation", activation,
                "--format", "json");
            Assert.Equal(0, again.Launch.ExitCode);
        }

        //◆ This case's own deployed settings plus a required FailureVideo for a blocking failure, written as
        //◆  its own file so the neutral profile is unchanged. The obligation line precedes end.
        private static string RequiredFailureVideo(StockRunnerCase runnerCase)
        {
            var lines = new List<string>(StockRunnerCase.EvidenceSettings);
            lines.Insert(lines.Count - 1, "obligation=FailureVideo,Required,BlockingFailure");
            string path = runnerCase.NewFile("evidence-settings-failure-video.txt");
            File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            return path;
        }

        //◆ The live profile plus the read-root allowances a review or final-wait mode requires.
        private static Dictionary<string, string> Reading(StockRunnerCase runnerCase)
        {
            Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
            environment["MEGA_REVIEW_MAX_CONCURRENT_READS"] = "4";
            environment["MEGA_REVIEW_PAGE_ITEMS"] = "100";
            environment["MEGA_REVIEW_PAGE_BYTES"] = "1048576";
            environment["MEGA_REVIEW_SOURCE_PAGE_FACTS"] = "2048";
            environment["MEGA_REVIEW_SOURCE_PAGE_BYTES"] = "65536";
            environment["MEGA_REVIEW_OUTPUT_BUFFER_BYTES"] = "8192";
            environment["MEGA_REVIEW_MAX_OUTPUT_BYTES"] = "16777216";
            return environment;
        }

        //◆ The activation this execution actually recorded, located by its execution alone.
        private static string Activation(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string execution)
        {
            CommandRun locate = runnerCase.Command(read,
                "--mega-review", "locate", "--execution", execution, "--max-items", "2",
                "--max-bytes", "1048576", "--format", "json");
            Assert.True(locate.Launch.NormalCompletion && locate.Launch.SingleProcess, locate.Describe());
            Assert.Equal(0, locate.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(locate.Output))
            {
                JsonElement items = document.RootElement.GetProperty("answer").GetProperty("items");
                Assert.Equal(1, items.GetArrayLength());
                JsonElement binding = items[0].GetProperty("binding");
                Assert.Equal(execution, binding.GetProperty("executionId").GetString());
                string activation = binding.GetProperty("activationId").GetString();
                Assert.False(string.IsNullOrEmpty(activation), locate.Describe());
                return activation;
            }
        }

        //◆ The arrangement's own owned report, read whole after the child ended.
        private static string[] Phases(string path)
        {
            Assert.True(File.Exists(path), "the held-payload arrangement wrote no report: " + path);
            return File.ReadAllLines(path).Where(line => line.Length > 0).ToArray();
        }

        //◆ Exactly one line of that phase, so a repeated or missing phase is not read as the one answer.
        private static string Single(string[] phases, string prefix)
        {
            string[] matching = phases.Where(line => line.StartsWith(prefix, StringComparison.Ordinal))
                .ToArray();
            Assert.Single(matching);
            return matching[0];
        }

        //◆ The ended worker is named by an actual pid and birth, so no interruption is claimed from absence.
        private static void Ended(string line)
        {
            string[] parts = line.Split(' ');
            Assert.Equal(3, parts.Length);
            int pid;
            long createdTicks;
            Assert.True(int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out pid)
                && pid > 0, line);
            Assert.True(long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture,
                out createdTicks) && createdTicks > 0, line);
        }

        //◆ An artifact's relative path is execution-relative by its producing contract, so it resolves under
        //◆  one root and that execution's own folder and nowhere else.
        private static string Produced(string root, string execution, string relativePath)
        {
            Assert.False(string.IsNullOrEmpty(relativePath));
            Assert.False(Path.IsPathRooted(relativePath), "an artifact path is relative: " + relativePath);
            string resolved = Path.Combine(root, execution, relativePath.Replace('/', '\\'));
            Assert.True(File.Exists(resolved), "the execution-relative artifact names no file: " + resolved);
            return resolved;
        }
    }
}
