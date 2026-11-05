//◆ Verifies a Neutral WaitCondition's real expiry and a real named-row/field table read over one local page.
//◆ Best-known arts: real-path acceptance testing; independent expected values and reached-phase witnesses.
//◇ Minimal sufficiency: One local page needs no external application-server dependency.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class BrowserReadSelectionProductTest
    {
        //◇ The fixture retains the status separator even when its detail message is empty.
        private const string PassedRow = "Passed: ";
        private const string Void = "/__VOID__/";

        [Fact]
        public void StockRunner_NeutralWaitExpiresNormally_AndLaterProgressEndsSucceeded()
        {
            var runnerCase = new StockRunnerCase();
            string page = WritePage(runnerCase);
            const string coursePage = "NeutralWait";
            const string courseGroup = "Session";

            SlimRun run = runnerCase.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "nw-attempt-1", "", "nw-invocation-1",
                    "nw-runner-1", "nw-script-1", "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "1", courseGroup,
                    "EstablishSession", page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "2", courseGroup,
                    "SetOperationTimeout", "\t300"),
                //◆ #neverVisible is display:none for the whole page lifetime, so this Neutral wait can never
                //◆  be satisfied; it must actually run out its 300 ms budget against the real browser.
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "3", courseGroup,
                    "WaitCondition", "#neverVisible\tNeutral\tvisible/v1"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "4", courseGroup,
                    "ResetOperationTimeout", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "5", courseGroup,
                    "VerifyProperty", "#status\ttext\tReady"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "6", courseGroup,
                    "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            //◆ make, BeginExecution, six authored rows, EndExecution, Dispose.
            Assert.Equal(10, run.Answers.Length);
            Assert.Equal(PassedRow, run.Answers[2]);
            Assert.Equal(PassedRow, run.Answers[3]);
            //◆ Neutral never answers "Passed: "; the fixture still returned normally instead of throwing.
            Assert.StartsWith("Neutral: ", run.Answers[4]);
            Assert.Equal(PassedRow, run.Answers[5]);
            Assert.Equal(PassedRow, run.Answers[6]);
            Assert.Equal(PassedRow, run.Answers[7]);
            Assert.Contains(run.Answers[8], new[] { "Released: Succeeded", "Released: outcome unknown" });
            Assert.Equal(Void, run.Answers[9]);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            Dictionary<string, string> environment = ReviewEnvironment(runnerCase);
            string executionId, activationId;
            Locate(runnerCase, environment, "nw-runner-1", "nw-script-1", "nw-attempt-1",
                out executionId, out activationId);
            FinalWait(runnerCase, environment, "neutral-wait", executionId, activationId);

            List<JsonElement> timeline = ReadTimeline(runnerCase, environment, executionId, activationId);

            JsonElement waitCommand = FindCommand(timeline, coursePage, courseGroup, "3");
            JsonElement waitMeaning = waitCommand.GetProperty("admission").GetProperty("meaning");
            Assert.Equal("WaitCondition", waitMeaning.GetProperty("intent").GetString());
            Assert.Equal("Neutral", waitMeaning.GetProperty("waitIntent").GetString());
            Assert.Equal("Neutral", waitCommand.GetProperty("admission").GetProperty("classification").GetString());
            Assert.Equal("WaitExpired", waitCommand.GetProperty("result").GetProperty("kind").GetString());
            Assert.Equal("None", waitCommand.GetProperty("uncertainty").GetString());
            Assert.Equal("Continue", waitCommand.GetProperty("continuation").GetString());
            Assert.Equal(0, waitCommand.GetProperty("softFailureCount").GetInt32());

            JsonElement readCommand = FindCommand(timeline, coursePage, courseGroup, "5");
            Assert.Equal("Succeeded", readCommand.GetProperty("result").GetProperty("kind").GetString());
            JsonElement readCell = readCommand.GetProperty("result").GetProperty("observations")
                .GetProperty("details")[0].GetProperty("cells")[0];
            Assert.Equal("Ready", readCell.GetProperty("protectedObserved").GetString());
            Assert.True(readCell.GetProperty("matched").GetBoolean());

            AssertPublished(runnerCase, environment, executionId, activationId);
        }

        [Fact]
        public void StockRunner_ReadsTheRequestedFieldsAndNamedRow_AndKeepsWaitClassificationAndLaterProgress()
        {
            var runnerCase = new StockRunnerCase();
            string page = WritePage(runnerCase);
            const string coursePage = "TableRead";
            const string courseGroup = "Session";

            SlimRun run = runnerCase.Run(
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "tr-attempt-1", "", "tr-invocation-1",
                    "tr-runner-1", "tr-script-1", "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "1", courseGroup,
                    "EstablishSession", page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "2", courseGroup,
                    "WaitCondition", "#roster\tVerification\tvisible/v1"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "3", courseGroup,
                    "VerifyCollection", "#roster\tid\tr2\tname\tGrace Hopper\tscore\t88"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", coursePage, "4", courseGroup,
                    "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"));

            Assert.True(run.Launch.NormalCompletion, run.Describe());
            Assert.Equal(FixtureEntryChild.Completed, run.Launch.ExitCode);
            //◆ make, BeginExecution, four authored rows, EndExecution, Dispose.
            Assert.Equal(8, run.Answers.Length);
            Assert.Equal(PassedRow, run.Answers[2]);
            Assert.Equal(PassedRow, run.Answers[3]);
            Assert.Equal(PassedRow, run.Answers[4]);
            Assert.Equal(PassedRow, run.Answers[5]);
            Assert.Contains(run.Answers[6], new[] { "Released: Succeeded", "Released: outcome unknown" });
            Assert.Equal(Void, run.Answers[7]);
            Assert.Equal("0", run.RunnerExit);
            Assert.True(run.Drained, run.Describe());

            Dictionary<string, string> environment = ReviewEnvironment(runnerCase);
            string executionId, activationId;
            Locate(runnerCase, environment, "tr-runner-1", "tr-script-1", "tr-attempt-1",
                out executionId, out activationId);
            FinalWait(runnerCase, environment, "table-read", executionId, activationId);

            List<JsonElement> timeline = ReadTimeline(runnerCase, environment, executionId, activationId);

            JsonElement waitCommand = FindCommand(timeline, coursePage, courseGroup, "2");
            Assert.Equal("Verification", waitCommand.GetProperty("admission").GetProperty("meaning")
                .GetProperty("waitIntent").GetString());
            Assert.Equal("ContinuationPermitted",
                waitCommand.GetProperty("admission").GetProperty("classification").GetString());
            Assert.Equal("Succeeded", waitCommand.GetProperty("result").GetProperty("kind").GetString());

            JsonElement tableCommand = FindCommand(timeline, coursePage, courseGroup, "3");
            JsonElement readSelection = tableCommand.GetProperty("admission").GetProperty("meaning")
                .GetProperty("readSelection");
            Assert.Equal("TableRow", readSelection.GetProperty("kind").GetString());
            Assert.Equal("id", readSelection.GetProperty("keyColumn").GetString());
            Assert.Equal("r2", readSelection.GetProperty("rowKey").GetString());
            JsonElement columns = readSelection.GetProperty("columns");
            Assert.Equal(2, columns.GetArrayLength());
            Assert.Equal("name", columns[0].GetString());
            Assert.Equal("score", columns[1].GetString());

            Assert.Equal("Succeeded", tableCommand.GetProperty("result").GetProperty("kind").GetString());
            Assert.Equal("None", tableCommand.GetProperty("uncertainty").GetString());
            JsonElement details = tableCommand.GetProperty("result").GetProperty("observations")
                .GetProperty("details");
            Assert.Equal(1, details.GetArrayLength());
            JsonElement detail = details[0];
            Assert.Equal("r2", detail.GetProperty("identity").GetString());
            JsonElement cells = detail.GetProperty("cells");
            Assert.Equal(2, cells.GetArrayLength());
            Assert.Equal("name", cells[0].GetProperty("column").GetString());
            Assert.Equal("Grace Hopper", cells[0].GetProperty("protectedObserved").GetString());
            Assert.True(cells[0].GetProperty("matched").GetBoolean());
            Assert.Equal("score", cells[1].GetProperty("column").GetString());
            Assert.Equal("88", cells[1].GetProperty("protectedObserved").GetString());
            Assert.True(cells[1].GetProperty("matched").GetBoolean());

            AssertPublished(runnerCase, environment, executionId, activationId);
        }

        //◆ One owned local page for both cases: #status is a plain-text field, #neverVisible is permanently
        //◆  display:none, and #roster is a real HTML table whose header row names id/name/score and whose three
        //◆  data rows hold r1/r2/r3's own stable literal cell text — the independently authored expected values
        //◆  this file's assertions compare against, never computed by the subject under test.
        private static string WritePage(StockRunnerCase runnerCase)
        {
            string path = runnerCase.NewFile("browser-read-selection.html");
            File.WriteAllText(path,
                "<!doctype html><html><head><meta charset=\"utf-8\"><title>Mega browser read</title></head><body>"
                + "<div id=\"status\">Ready</div>"
                + "<div id=\"neverVisible\" style=\"display:none\">hidden</div>"
                + "<table id=\"roster\">"
                + "<tr><th>id</th><th>name</th><th>score</th></tr>"
                + "<tr><td>r1</td><td>Ada Lovelace</td><td>92</td></tr>"
                + "<tr><td>r2</td><td>Grace Hopper</td><td>88</td></tr>"
                + "<tr><td>r3</td><td>Linus Torvalds</td><td>77</td></tr>"
                + "</table>"
                + "</body></html>",
                new UTF8Encoding(false));
            return new Uri(path).AbsoluteUri;
        }

        //◆ StockRunnerCase.CompleteEnvironment() does not carry the seven Review-mode page/fold budgets
        //◆  (COMMAND-LINE.md); copied verbatim from Arrangement.Setup___ShippingRuntimeCommand.cs's own values.
        private static Dictionary<string, string> ReviewEnvironment(StockRunnerCase runnerCase)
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

        //◆ The one binding this run/test/attempt triple actually recorded.
        private static void Locate(StockRunnerCase runnerCase, Dictionary<string, string> environment,
            string runId, string scriptId, string attemptId, out string executionId, out string activationId)
        {
            CommandRun locate = runnerCase.Command(environment, "--mega-review", "locate", "--run", runId,
                "--test", scriptId, "--attempt", attemptId, "--format", "json");
            Assert.True(locate.Launch.NormalCompletion && locate.Launch.SingleProcess, locate.Describe());
            Assert.Equal(0, locate.Launch.ExitCode);
            string foundExecution = null, foundActivation = null;
            using (JsonDocument document = JsonDocument.Parse(locate.Output))
            {
                JsonElement items = document.RootElement.GetProperty("answer").GetProperty("items");
                Assert.Equal(1, items.GetArrayLength());
                foreach (JsonElement item in items.EnumerateArray())
                {
                    JsonElement binding = item.GetProperty("binding");
                    foundExecution = binding.GetProperty("executionId").GetString();
                    foundActivation = binding.GetProperty("activationId").GetString();
                }
            }
            Assert.False(string.IsNullOrEmpty(foundExecution));
            Assert.False(string.IsNullOrEmpty(foundActivation));
            executionId = foundExecution;
            activationId = foundActivation;
        }

        //◆ The real public final-wait over this exact binding, proving accepted source and verified local
        //◆  final review (COMMAND-LINE.md exit 0) before any review read below.
        private static void FinalWait(StockRunnerCase runnerCase, Dictionary<string, string> environment,
            string label, string executionId, string activationId)
        {
            string report = runnerCase.NewFile(label + "-final-wait-report.txt");
            CommandRun finalWait = runnerCase.Command(environment, "--mega-final-wait", "--report-file", report,
                "--execution", executionId, activationId, "--timeout-seconds", "20", "--poll-ms", "500");
            Assert.True(finalWait.Launch.NormalCompletion && finalWait.Launch.SingleProcess, finalWait.Describe());
            Assert.Equal(0, finalWait.Launch.ExitCode);
            Assert.True(File.Exists(report), "the final-wait report was never written");
        }

        //◆ Follow After over one fixed source; Partial/None may contain known rows beside unknown groups.
        private static List<JsonElement> ReadTimeline(StockRunnerCase runnerCase,
            Dictionary<string, string> environment, string executionId, string activationId)
        {
            var timeline = new List<JsonElement>();
            string after = null;
            string boundKey = null;
            int page = 0;
            do
            {
                page++;
                Assert.True(page <= 40, "rows pagination did not reach a complete page within 40 requests");
                var arguments = new List<string> { "--mega-review", "rows", "--execution", executionId,
                    "--activation", activationId, "--format", "json", "--max-items", "5",
                    "--max-bytes", "1048576" };
                if (after != null) { arguments.Add("--after"); arguments.Add(after); }
                CommandRun run = runnerCase.Command(environment, arguments.ToArray());
                Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess, run.Describe());
                Assert.Equal(0, run.Launch.ExitCode);
                using (JsonDocument document = JsonDocument.Parse(run.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    string status = answer.GetProperty("status").GetString();
                    Assert.True(status == "Found" || status == "Partial", "an unhealthy rows page: " + status);
                    Assert.Equal("None", answer.GetProperty("fault").GetString());
                    string key = BoundSourceKey(answer.GetProperty("source"), executionId, activationId);
                    if (boundKey == null) boundKey = key;
                    else Assert.Equal(boundKey, key);
                    Assert.Equal("0", answer.GetProperty("unknownExcluded").GetString());
                    JsonElement timelineElement = answer.GetProperty("timeline");
                    if (timelineElement.ValueKind != JsonValueKind.Null)
                        foreach (JsonElement entry in timelineElement.EnumerateArray())
                            timeline.Add(entry.Clone());
                    JsonElement afterElement = answer.GetProperty("after");
                    after = afterElement.ValueKind == JsonValueKind.Null ? null : afterElement.GetString();
                }
            } while (after != null);
            //◇ Actual continuation supplements the callers' literal command oracles; it is not a row-count proof.
            Assert.True(page > 1, "pagination was never exercised: the whole timeline fit in one page");
            return timeline;
        }

        //◇ The bound source is fixed; operationalCommands is a separate, advancing tail.
        private static string BoundSourceKey(JsonElement source, string executionId, string activationId)
        {
            JsonElement commands = source.GetProperty("commands");
            JsonElement binding = commands.GetProperty("binding");
            Assert.Equal(executionId, binding.GetProperty("executionId").GetString());
            Assert.Equal(activationId, binding.GetProperty("activationId").GetString());
            JsonElement evidence = source.GetProperty("evidence");
            return PrefixKey(commands) + "|final:" + source.GetProperty("final").GetBoolean()
                + "|evidence:" + (evidence.ValueKind == JsonValueKind.Null ? "null" : PrefixKey(evidence));
        }

        private static string PrefixKey(JsonElement prefix)
        {
            return prefix.GetProperty("sourceId").GetString() + "/" + prefix.GetProperty("end").GetString()
                + "/" + prefix.GetProperty("lastSequence").GetString() + "/"
                + prefix.GetProperty("chainDigest").GetString();
        }

        //◆ The one settled CommandFact (a non-null Result) whose own authored Page/Group/AuthoredId match;
        //◆  AuthoredId is the row number this test itself passed to ExecuteAuthoredRow, never a generated identity.
        private static JsonElement FindCommand(List<JsonElement> timeline, string page, string group,
            string authoredId)
        {
            foreach (JsonElement entry in timeline)
            {
                JsonElement command;
                if (!entry.TryGetProperty("command", out command) || command.ValueKind == JsonValueKind.Null)
                    continue;
                JsonElement meaning = command.GetProperty("admission").GetProperty("meaning");
                if (meaning.GetProperty("page").GetString() != page
                    || meaning.GetProperty("group").GetString() != group
                    || meaning.GetProperty("authoredId").GetString() != authoredId) continue;
                JsonElement result;
                if (command.TryGetProperty("result", out result) && result.ValueKind != JsonValueKind.Null)
                    return command;
            }
            Assert.True(false, "no settled command row named page " + page + " group " + group
                + " authoredId " + authoredId);
            return default(JsonElement);
        }

        //◆ No FailureVideo/VerificationStills obligation is declared for this case's settings, so a completed
        //◆  publication never claims an MP4 here; readiness alone names the selected profile's actual expected
        //◆  output as ready, and Verified binds this exact execution/activation, not merely a path.
        private static void AssertPublished(StockRunnerCase runnerCase, Dictionary<string, string> environment,
            string executionId, string activationId)
        {
            CommandRun overview = runnerCase.Command(environment, "--mega-review", "overview", "--execution",
                executionId, "--activation", activationId, "--format", "json");
            Assert.True(overview.Launch.NormalCompletion && overview.Launch.SingleProcess, overview.Describe());
            Assert.Equal(0, overview.Launch.ExitCode);
            using (JsonDocument document = JsonDocument.Parse(overview.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                Assert.Equal("Found", answer.GetProperty("status").GetString());
                Assert.Equal("Published", answer.GetProperty("readiness").GetProperty("kind").GetString());
                JsonElement overviewBody = answer.GetProperty("overview");
                Assert.Equal("Succeeded", overviewBody.GetProperty("terminal").GetProperty("outcome").GetString());
                JsonElement local = overviewBody.GetProperty("localPublication");
                Assert.NotEqual(JsonValueKind.Null, local.ValueKind);
                Assert.Equal("Verified", local.GetProperty("standing").GetString());
                JsonElement binding = local.GetProperty("commands").GetProperty("binding");
                Assert.Equal(executionId, binding.GetProperty("executionId").GetString());
                Assert.Equal(activationId, binding.GetProperty("activationId").GetString());
            }
        }
    }
}
