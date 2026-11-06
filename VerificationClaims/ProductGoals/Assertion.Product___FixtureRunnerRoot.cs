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
    //◆ NOT proved here: that the once-per-runner refusal path can be reached at all. The entry refuses its
    //◆  startup only when its own deployment answers no location or a non-drive path, and neither is
    //◆  producible by a supported stage or by anything confined to owned child processes; that law stays
    //◆  unexercised rather than driven through an unsupported deployment.
    public sealed class FixtureRunnerRootProductTest
    {
        private const string Run = "rr-run-1";
        private const string FirstTest = "rr-first";
        private const string SecondTest = "rr-second";
        private const string Page = "Runner root";
        private const string Group = "First frozen";
        private const string PassedRow = "Passed: ";
        private const string CadenceKey = "frame-cadence-ms=";
        //◆ The shipped default this stage is published with, and one other legal value: the tuning file's own
        //◆  bound is "at least 1", so both resolve and only the cadence differs between them.
        private const int FirstCadenceMs = 250;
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
            Assert.Equal(FirstCadenceMs, PublishedCadence(runnerCase));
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

                AssertEachExecutionFrozeItsOwnTuning(runnerCase, read, firstExpected,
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
            Dictionary<string, string> read, string firstExpected, string secondExpected)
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
                AssertFrozen(items, FirstTest, FirstCadenceMs, firstExpected, located);
                AssertFrozen(items, SecondTest, SecondCadenceMs, secondExpected, located);
            }
        }

        //◆ The one located execution of this test reference: its resolution is Resolved, its terms hold the
        //◆  cadence that stage declared for it, and its content digest is exactly this case's own digest of
        //◆  those bytes.
        private static void AssertFrozen(JsonElement[] items, string test, int cadenceMs, string expectedDigest,
            CommandRun located)
        {
            JsonElement activation = Assert.Single(items.Where(item =>
                item.GetProperty("activation").GetProperty("externalReferences").GetProperty("test")
                    .GetString() == test)).GetProperty("activation");
            JsonElement policy = activation.GetProperty("policy");
            Assert.Equal("Resolved", policy.GetProperty("kind").GetString());
            Assert.Equal(TimeSpan.FromMilliseconds(cadenceMs).Ticks,
                Ticks(policy.GetProperty("terms").GetProperty("capture"), "frameCadenceTicks", located));
            Assert.Equal(expectedDigest, policy.GetProperty("digest").GetString());
        }

        //◆ One tick count in the representation this wire mandates: an Int64 as an invariant decimal JSON
        //◆  string, never a JSON number (the schema's own scalar rules; the renderer quotes every Int64 while
        //◆  it leaves Int32 bare). Read as exactly that one shape — a number here is drift and must redden,
        //◆  which is why nothing falls back to a second reading — and parsed with no sign, separator or other
        //◆  number form admitted.
        //◆ Its range is the contract's own: a tick count at least the one millisecond the tuning grammar
        //◆  requires, and well under a day, so a value rendered in milliseconds or in another unit fails here
        //◆  rather than being compared as if it were ticks.
        private static long Ticks(JsonElement owner, string name, CommandRun located)
        {
            JsonElement value = owner.GetProperty(name);
            Assert.Equal(JsonValueKind.String, value.ValueKind);
            string text = value.GetString();
            long ticks;
            Assert.True(long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out ticks),
                name + " is not an invariant decimal Int64 string: " + text + "; " + located.Describe());
            Assert.InRange(ticks, TimeSpan.TicksPerMillisecond, TimeSpan.TicksPerDay);
            return ticks;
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
