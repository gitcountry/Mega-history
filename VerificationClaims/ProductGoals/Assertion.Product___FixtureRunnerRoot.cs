//◆ Scope: Checks the host images and independently resolved tuning of two executions in one stock runner.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Mega.Tests.TestFacilities.Controls_TestProcesses;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    //◆ Scope:
    //◆   Covers:     Two executions from the stock FitSharp 2022.11.13 runner over its own stage. Observe distinct
    //◆               hosts using the same staged image and read each activation's tuning through shipping review.
    //◆   Excludes:   Number of private deployment acquisitions. Re-deriving an unchanged stage could return the same
    //◆               image. This arrangement also does not exercise cached Missing or Malformed refusal, including a
    //◆               UNC path outside absolute-drive admission.
    public sealed class FixtureRunnerRootProductTest
    {
        private const string Run = "rr-run-1";
        private const string FirstTest = "rr-first";
        private const string SecondTest = "rr-second";
        private const string Page = "Runner root";
        private const string Group = "First frozen";
        private const string PassedRow = "Passed: ";
        private const string CadenceKey = "frame-cadence-ms=";
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Read the staged cadence before selecting the different legal rewrite.
        //◇   Because:    The shipped cadence is an observed input rather than a hardcoded test prerequisite.
        private const int SecondCadenceMs = 500;
        private const int LabelBoundMs = 60000;
        private const int MarkerBoundMs = 60000;
        private const int ObserverJoinBoundMs = 30000;

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Rewrite only the owned tuning file between executions while the runner is at its marker.
        //◇   Because:    Independent cadence and digest expectations distinguish fresh per-execution resolution from
        //◇               cached tuning. The retired environment names exercise the absence of legacy overrides while
        //◇               both hosts use the staged image.
        [Fact]
        public void FixtureRunnerRoot_FreezesOneDeploymentAndResolvesTheTuningFileAfresh_WhenItChangesBetweenTwoExecutions()
        {
            var runnerCase = StockRunnerCase.OwnStage();
            Dictionary<string, string> live = runnerCase.CompleteEnvironment();
            live["MEGA_CHANNEL_MAX_FRAME_BYTES"] = "65537";
            live["MEGA_FIXTURE_ROW_TIMEOUT_MS"] = "1 0";
            live["MEGA_RUNTIME_EXECUTABLE"] = "C:\\no-such-stage\\no-such-host.exe";
            Dictionary<string, string> read = runnerCase.CompleteEnvironment();
            int firstCadenceMs = PublishedCadence(runnerCase);
            Assert.NotEqual(firstCadenceMs, SecondCadenceMs);
            string firstExpected = Sha256File(runnerCase.SettingsFile);

            string derived = runnerCase.RuntimeImage;
            string markerPath = runnerCase.NewFile("tuning-edited-marker.txt");
            string nonce = Guid.NewGuid().ToString("N");
            StockRunnerAfterLabelObserver observer = null;
            Exception failure = null;

            try
            {
                SlimRun run = runnerCase.Run(live,
                    reportPath => observer = new StockRunnerAfterLabelObserver(runnerCase, read, reportPath,
                        "first-ended", LabelBoundMs, markerPath, nonce, Run, FirstTest, "rr-attempt-1",
                        (caseArg, readArg, execution, activation) => Rewrite(caseArg, SecondCadenceMs)),
                    StockRunnerCase.Step("make-as", "one"),
                    StockRunnerCase.Step("call-as", "one", "BeginExecution", "rr-attempt-1", "",
                        "rr-invocation-1", Run, FirstTest, "", "", ""),
                    StockRunnerCase.Step("observe"),
                    StockRunnerCase.Step("call-as", "one", "ExecuteAuthoredRow", Page, "1", Group,
                        "SetOperationTimeout", "\t10000"),
                    StockRunnerCase.Step("call-as", "one", "EndExecution"),
                    StockRunnerCase.Step("call-as", "one", "Dispose"),
                    StockRunnerCase.Step("observe-clock", "first-ended"),
                    StockRunnerCase.Step("await-marker", markerPath, nonce,
                        MarkerBoundMs.ToString(CultureInfo.InvariantCulture)),
                    StockRunnerCase.Step("make-as", "two"),
                    StockRunnerCase.Step("call-as", "two", "BeginExecution", "rr-attempt-2", "",
                        "rr-invocation-2", Run, SecondTest, "", "", ""),
                    StockRunnerCase.Step("observe"),
                    StockRunnerCase.Step("call-as", "two", "ExecuteAuthoredRow", Page, "1", Group,
                        "SetOperationTimeout", "\t10000"),
                    StockRunnerCase.Step("call-as", "two", "EndExecution"),
                    StockRunnerCase.Step("call-as", "two", "Dispose"));

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Join the observer before checking digests.
                //◇   Because:    A failed rewrite then reports its own cause. Cleanup joins it on other paths.
                Assert.NotNull(observer);
                observer.Stop();
                observer.Join(ObserverJoinBoundMs);

                AssertSlimRan(run, 10);
                Assert.StartsWith(PassedRow, run.Answers[2]);
                Assert.StartsWith(PassedRow, run.Answers[7]);
                Assert.Contains(run.Answers[3], new[] { "Released: Succeeded", "Released: outcome unknown" });
                Assert.Contains(run.Answers[8], new[] { "Released: Succeeded", "Released: outcome unknown" });
                Assert.Equal(SecondCadenceMs, PublishedCadence(runnerCase));

                Assert.Equal(2, run.Observations.Length);
                string runnerPid = run.RunnerPid.ToString(CultureInfo.InvariantCulture);
                string runnerBirth = run.RunnerCreatedTicks.ToString(CultureInfo.InvariantCulture);
                var hosts = new List<SlimMember>();
                foreach (SlimObservation observed in run.Observations)
                    hosts.Add(Assert.Single(observed.Members.Where(
                        m => string.Equals(m.Image, derived, StringComparison.OrdinalIgnoreCase) &&
                            IsPrivateHostOf(JobLaunch.Arguments(m.CommandLine), runnerPid, runnerBirth))));
                Assert.All(hosts, host => Assert.True(host.CreatedTicks > 0, run.Describe()));
                //◆ BoundInference:
                //◆   From:       Distinct native process identities with the expected image (REQ-034).
                //◆   Warrants:   Each execution used its own host from the same staged image.
                //◆   LeavesOpen: Private location-acquisition count.
                Assert.True(hosts[0].Pid != hosts[1].Pid || hosts[0].CreatedTicks != hosts[1].CreatedTicks,
                    "the two executions used the same native host identity: " + run.Describe());

                AssertEachExecutionFrozeItsOwnTuning(runnerCase, read, firstCadenceMs, firstExpected,
                    Sha256File(runnerCase.SettingsFile));
            }
            catch (Exception primary) { failure = primary; }
            finally
            {
                try
                {
                    if (observer != null)
                    {
                        observer.Stop();
                        observer.Join(ObserverJoinBoundMs);
                    }
                }
                catch (Exception cleanup)
                {
                    failure = failure == null ? cleanup
                        : new AggregateException("this course failed and its observer was not fully confirmed",
                            failure, cleanup);
                }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Compare the two executions located by their shared Run with independent SHA-256 of each staged
        //◇               file.
        //◇   Because:    The first digest must stay fixed while the second reflects the edited bytes.
        private static void AssertEachExecutionFrozeItsOwnTuning(StockRunnerCase runnerCase,
            Dictionary<string, string> read, int firstCadenceMs, string firstExpected, string secondExpected)
        {
            Assert.NotEqual(firstExpected, secondExpected);
            CommandRun located = runnerCase.Command(read, "--mega-review", "locate", "--run", Run,
                "--max-items", "2", "--format", "json");
            Assert.True(located.Launch.NormalCompletion && located.Launch.ExitCode == 0, located.Describe());
            using (JsonDocument document = JsonDocument.Parse(located.Output))
            {
                JsonElement envelope = document.RootElement;
                Assert.Equal("mega.offline-review", envelope.GetProperty("schema").GetString());
                Assert.Equal(2, envelope.GetProperty("schemaVersion").GetInt32());
                Assert.Equal("locate", envelope.GetProperty("view").GetString());
                JsonElement[] items = envelope.GetProperty("answer").GetProperty("items")
                    .EnumerateArray().ToArray();
                Assert.Equal(2, items.Length);
                AssertFrozen(items, FirstTest, firstCadenceMs, firstExpected);
                AssertFrozen(items, SecondTest, SecondCadenceMs, secondExpected);
            }
        }

        private static void AssertFrozen(JsonElement[] items, string test, int cadenceMs, string expectedDigest)
        {
            JsonElement activation = Assert.Single(items.Where(item =>
                item.GetProperty("activation").GetProperty("externalReferences").GetProperty("test")
                    .GetString() == test)).GetProperty("activation");
            JsonElement policy = activation.GetProperty("policy");
            Assert.Equal("Resolved", policy.GetProperty("kind").GetString());
            Assert.Equal(TimeSpan.FromMilliseconds(cadenceMs).Ticks.ToString(CultureInfo.InvariantCulture),
                policy.GetProperty("terms").GetProperty("capture").GetProperty("frameCadenceTicks").GetString());
            Assert.Equal(expectedDigest, policy.GetProperty("digest").GetString());
        }

        private static string Sha256File(string path)
        {
            using (SHA256 hash = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
            {
                var text = new StringBuilder();
                foreach (byte value in hash.ComputeHash(stream)) text.Append(value.ToString("x2", CultureInfo.InvariantCulture));
                return text.ToString();
            }
        }

        //◆ Precondition: The case owns the stage before it rewrites the tuning file.
        private static void Rewrite(StockRunnerCase runnerCase, int cadenceMs)
        {
            var lines = new List<string>(StockRunnerCase.EvidenceSettings);
            int at = lines.FindIndex(line => line.StartsWith(CadenceKey, StringComparison.Ordinal));
            Assert.True(at >= 0, "the shipped terms no longer declare " + CadenceKey);
            lines[at] = CadenceKey + cadenceMs.ToString(CultureInfo.InvariantCulture);
            File.WriteAllText(runnerCase.SettingsFile, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
        }

        private static int PublishedCadence(StockRunnerCase runnerCase)
        {
            foreach (string line in File.ReadAllLines(runnerCase.SettingsFile))
                if (line.StartsWith(CadenceKey, StringComparison.Ordinal))
                    return int.Parse(line.Substring(CadenceKey.Length), NumberStyles.None,
                        CultureInfo.InvariantCulture);
            throw new InvalidDataException("the stage tuning file declares no " + CadenceKey);
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     Contract.Interface___RuntimeCommandLine.md, the private live host and the shared worker.
        //◇   Fact:       The host takes four positions: endpoint, runner PID, runner birth UTC ticks and digest. The
        //◇               shared worker that the first execution kicks runs the same staged image with its own vector.
        private static bool IsPrivateHostOf(string[] arguments, string runnerPid, string runnerBirth)
        {
            return arguments != null && arguments.Length == 5 &&
                string.Equals(arguments[2], runnerPid, StringComparison.Ordinal) &&
                string.Equals(arguments[3], runnerBirth, StringComparison.Ordinal);
        }

        private static void AssertSlimRan(SlimRun run, int answers)
        {
            Assert.True(run.Launch.NormalCompletion && run.Launch.ExitCode == FixtureEntryChild.Completed, run.Describe());
            Assert.True(run.Transport == null && run.Handshake == "Slim -- V0.5" && run.RunnerExit == "0" && run.Drained, run.Describe());
            Assert.True(run.Answers.Length == answers, run.Describe());
        }
    }
}
