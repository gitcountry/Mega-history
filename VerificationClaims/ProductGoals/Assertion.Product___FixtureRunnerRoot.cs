//◆ Checks what one runner process freezes once against what each of its executions resolves again.
//◆ Best-known arts: public-entry acceptance through the unmodified provider; independent authored inputs.
//◇ Minimal sufficiency: two executions in one real runner answer this; no settings seam or product hook.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    //◆ Composition: the public Mega type loaded by the pinned stock FitSharp 2022.11.13 runner, two
    //◆  executions in ONE runner process over its own private stage (OwnStage), each with its own real
    //◆  private host, and the shipping review command reading what each activation actually froze.
    //◆ The two promises under proof are deliberately opposite, so one case can discriminate them: the
    //◆  deployment the first construction derives is the runner's own for its whole life, while the evidence
    //◆  tuning file is resolved again for every execution and is NOT frozen by that first construction. A
    //◆  product that cached the tuning file in the runner, or that re-derived its host image per execution,
    //◆  fails here in opposite directions.
    //◆ NOT proved here: that the cached-construction refusal path can be reached. Locate refuses on exactly
    //◆  two legs, both derived from the deployment's own answer: Missing (no location) or Malformed (not an
    //◆  absolute drive path). Missing needs the fixture package at a drive root, outside the documented stage
    //◆  layout and not producible by anything confined to owned child processes. Malformed is NOT equally
    //◆  unreachable: the documented layout deployed on an ordinary UNC share composes a non-drive path and
    //◆  would reach it. That is a real supported failure this freeze does not exercise — recorded as an
    //◆  unproved limit, not waived as unreachable — and no network share is created here to drive it.
    public sealed class FixtureRunnerRootProductTest
    {
        private const string Run = "rr-run-1";
        private const string FirstTest = "rr-first";
        private const string SecondTest = "rr-second";
        private const string Page = "Runner root";
        private const string Group = "First frozen";
        private const string PassedRow = "Passed: ";
        private const string CadenceKey = "frame-cadence-ms=";
        //◆ The one cadence this case rewrites to; the tuning file's own bound is "at least 1", so it resolves
        //◆  like any other legal value. The first cadence is never hard-coded: it is read from the stage's
        //◆  actual published file before anything runs, so this case proves agreement with whatever that
        //◆  stage ships rather than making the shipped default a test prerequisite.
        private const int SecondCadenceMs = 500;
        private const int LabelBoundMs = 60000;
        private const int MarkerBoundMs = 60000;
        private const int ObserverJoinBoundMs = 30000;

        //◆ One runner process, two executions, and the tuning file rewritten between them while the runner is
        //◆  held at its own marker: the second execution freezes the new content and its own digest, the first
        //◆  keeps the content it froze and is not rewritten by the later edit, and both executions run the one
        //◆  host image the first construction derived from the fixture's own package.
        //◆ Retired setting names are planted in the child environment before anything is constructed, with
        //◆  values a reader would have refused. Nothing on either side reads them, so a live host that honoured
        //◆  one would fail its start or run a different image, and the observed host identities would not be
        //◆  the derived one.
        //◇ The ambient change exercised is the tuning file, because that is the only ambient input the source
        //◇  actually reads again per execution; the once-per-runner facts are derived or constant, so there is
        //◇  no newer value either side could read for them.
        [Fact]
        public void FixtureRunnerRoot_FreezesOneDeploymentAndResolvesTheTuningFileAfresh_WhenItChangesBetweenTwoExecutions()
        {
            var runnerCase = StockRunnerCase.OwnStage();
            Dictionary<string, string> live = runnerCase.CompleteEnvironment();
            live["MEGA_CHANNEL_MAX_FRAME_BYTES"] = "65537";
            live["MEGA_FIXTURE_ROW_TIMEOUT_MS"] = "1 0";
            live["MEGA_RUNTIME_EXECUTABLE"] = "C:\\no-such-stage\\no-such-host.exe";
            Dictionary<string, string> read = runnerCase.CompleteEnvironment();
            //◆ Captured once from the stage's own active file, never assumed: whatever this stage actually
            //◆  ships is the first expectation, and the rewrite target must still be a different legal value.
            int firstCadenceMs = PublishedCadence(runnerCase);
            Assert.NotEqual(firstCadenceMs, SecondCadenceMs);
            //◆ The expectation for what the first execution must freeze, taken from the bytes this stage holds
            //◆  before anything runs; the product's own answer never supplies it.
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

                //◆ Joined here so a failed rewrite is the reported failure rather than a later unexplained
                //◆  digest; the cleanup below joins again on every other path.
                Assert.NotNull(observer);
                observer.Stop();
                observer.Join(ObserverJoinBoundMs);

                AssertSlimRan(run, 10);
                Assert.StartsWith(PassedRow, run.Answers[2]);
                Assert.StartsWith(PassedRow, run.Answers[7]);
                Assert.Contains(run.Answers[3], new[] { "Released: Succeeded", "Released: outcome unknown" });
                Assert.Contains(run.Answers[8], new[] { "Released: Succeeded", "Released: outcome unknown" });
                Assert.Equal(SecondCadenceMs, PublishedCadence(runnerCase));

                //◆ Both children ran the image the first construction derived from the fixture's own package,
                //◆  the second after the tuning file beside that stage had already changed.
                Assert.Equal(2, run.Observations.Length);
                var hosts = new List<SlimMember>();
                foreach (SlimObservation observed in run.Observations)
                    hosts.Add(Assert.Single(observed.Members.Where(
                        m => string.Equals(m.Image, derived, StringComparison.OrdinalIgnoreCase))));
                Assert.All(hosts, host => Assert.True(host.CreatedTicks > 0, run.Describe()));
                //◆ One private host per execution (REQ-034), not one reused for both.
                Assert.NotEqual(hosts[0].Pid, hosts[1].Pid);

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

        //◆ The two executions of this one run, located together by their shared run reference: each froze
        //◆  exactly the content digest of the bytes this stage held when it activated — the expectations are
        //◆  this case's own SHA-256 of those bytes, not anything the product answered — so the first execution
        //◆  still carries the content it froze and the later edit did not rewrite it.
        private static void AssertEachExecutionFrozeItsOwnTuning(StockRunnerCase runnerCase,
            Dictionary<string, string> read, int firstCadenceMs, string firstExpected, string secondExpected)
        {
            Assert.NotEqual(firstExpected, secondExpected);
            CommandRun located = runnerCase.Command(read, "--mega-review", "locate", "--run", Run,
                "--max-items", "2", "--format", "json");
            Assert.True(located.Launch.NormalCompletion && located.Launch.ExitCode == 0, located.Describe());
            using (JsonDocument document = JsonDocument.Parse(located.Output))
            {
                //◆ The exact wire this case reads, pinned: the scalar rules below are this schema version's,
                //◆  so a changed representation arrives with a changed version and reddens here by name
                //◆  instead of being absorbed by a reader that accepts more than one shape.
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

        //◆ The one located execution of this test reference: its resolution is Resolved, its terms hold the
        //◆  cadence that stage declared for it, and its content digest is exactly this case's own digest of
        //◆  those bytes. The cadence is the published string itself (GetString refuses a Number outright, so
        //◆  no separate representation check is needed), compared against the one invariant string the ticks
        //◆  value must equal; no parser or range is needed for an expectation already known exactly.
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

        //◆ The lowercase SHA-256 hex of a file's exact bytes, which is the same convention the frozen content
        //◆  digest uses, computed here independently of the product.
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

        //◆ Rewrites this case's own stage tuning file with one changed cadence, as an operator deploying a
        //◆  reviewed file between batches does: the same shipped terms, one value different, so only that term
        //◆  and the content digest can differ. Legitimate only on a stage this case owns (OwnStage).
        private static void Rewrite(StockRunnerCase runnerCase, int cadenceMs)
        {
            var lines = new List<string>(StockRunnerCase.EvidenceSettings);
            int at = lines.FindIndex(line => line.StartsWith(CadenceKey, StringComparison.Ordinal));
            Assert.True(at >= 0, "the shipped terms no longer declare " + CadenceKey);
            lines[at] = CadenceKey + cadenceMs.ToString(CultureInfo.InvariantCulture);
            File.WriteAllText(runnerCase.SettingsFile, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
        }

        //◆ The cadence the stage's active tuning file currently declares, read from the file itself so the
        //◆  arrangement never assumes what it published.
        private static int PublishedCadence(StockRunnerCase runnerCase)
        {
            foreach (string line in File.ReadAllLines(runnerCase.SettingsFile))
                if (line.StartsWith(CadenceKey, StringComparison.Ordinal))
                    return int.Parse(line.Substring(CadenceKey.Length), NumberStyles.None,
                        CultureInfo.InvariantCulture);
            throw new InvalidDataException("the stage tuning file declares no " + CadenceKey);
        }

        //◆ The stock run completed normally: the Slim child's owned Job ended with no live member, the child
        //◆  exited Completed, the handshake was Slim V0.5, no transport fault, the runner exited 0 after bye,
        //◆  the Job drained to the child alone, and there is exactly one answer per make or call step.
        private static void AssertSlimRan(SlimRun run, int answers)
        {
            Assert.True(run.Launch.NormalCompletion && run.Launch.ExitCode == FixtureEntryChild.Completed, run.Describe());
            Assert.True(run.Transport == null && run.Handshake == "Slim -- V0.5" && run.RunnerExit == "0" && run.Drained, run.Describe());
            Assert.True(run.Answers.Length == answers, run.Describe());
        }
    }
}
