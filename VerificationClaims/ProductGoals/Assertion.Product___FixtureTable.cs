//◆ Scope: Checks native table authoring: refused lifecycles, verbatim cells, stop summary and the next table.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.ProductGoals
{
    //◆ Scope:
    //◆   Covers:     The pinned stock FitSharp 2022.11.13 binder, one real Slim nested-list call per table, the staged
    //◆               private host and the table-authored Begin/End. Two session cases use pinned Chromium.
    //◆   Excludes:   A real Java FitNesse front-end run, which remains an unproved join.
    //◇ CiteReliedOnFact:
    //◇   Source:     Pinned FitNesse 5.3.26 TableTable class and UserGuide in the HSAC 5.3.26 archive.
    //◇   Fact:       doTable receives the authored rows after the fixture name. The result can be larger but preserves
    //◇               all incoming positions. pass, fail, ignore, report and error may carry a message, empty means no
    //◇               change, and other text is replaced red.
    public sealed class FixtureTableProductTest
    {
        private readonly ITestOutputHelper _output;

        public FixtureTableProductTest(ITestOutputHelper output)
        {
            _output = output;
        }

        private const string SlimException = "__EXCEPTION__:";
        private const string TableRefusal = "Mega table refused: ";
        private const string NothingSent = "nothing was sent";
        private const string RuntimePackage = "Runs_RuntimeCommands.Entry";

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Check the full result geometry and per-command directive.
        //◇   Because:    The pinned contract permits extra rows but cannot be smaller. Bare pass and empty noncommand
        //◇               cells preserve authored text.
        private const string Passed = "pass";
        private const string Reported = "report";
        private const string Failed = "fail";
        private const string Unchanged = "";

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a fresh fixture for each malformed table and cross the two lifecycle arities.
        //◇   Because:    Begin and BeginWithDuration must refuse each other's counts before native start. Data-row
        //◇               arity belongs to the vocabulary.
        [Fact]
        public void FixtureTable_RefusesTheWholeTableAndStartsNoHost_WhenItsLifecycleRowsOrCountsAreWrong()
        {
            var runner = new StockRunnerCase();
            string derived = SiblingPackageImage(runner.Deployment);
            string[][][] invalid =
            {
                new string[0][],
                new[] { new[] { "SetOperationTimeout", "", "10000" }, Begin("late"), SlimTableCarriage.EndRow() },
                new[] { Begin("twice"), Begin("twice"), SlimTableCarriage.EndRow() },
                new[] { Begin("early-end"), SlimTableCarriage.EndRow(), new[] { "EndSession", "" } },
                new[] { new[] { "BeginExecution", "one-cell-short" }, SlimTableCarriage.EndRow() },
                new[] { Begin("too-many").Concat(new[] { "120" }).ToArray(), SlimTableCarriage.EndRow() },
                new[] { Spelled("no-duration", "BeginExecutionWithDuration"), SlimTableCarriage.EndRow() },
                new[] { new[] { "BeginExecution", "old-attempt", "", "old-invocation", "old-run", "old-test",
                    "", "", "" }, SlimTableCarriage.EndRow() },
                new[] { new[] { "BeginExecutionWithDuration", "old-attempt", "", "old-invocation", "old-run",
                    "old-test", "", "", "", "30" }, SlimTableCarriage.EndRow() },
                new[] { Begin("wide-end"), new[] { "EndExecution", "" } },
            };
            string[] expected =
            {
                "the table has no rows",
                "row 0 is neither BeginExecution nor BeginExecutionWithDuration",
                "row 1 is a second BeginExecution",
                "row 1 is EndExecution but is not the last row",
                "row 0 BeginExecution needs exactly 5 cells, not 2",
                "row 0 BeginExecution needs exactly 5 cells, not 6",
                "row 0 BeginExecutionWithDuration needs exactly 6 cells, not 5",
                "row 0 BeginExecution needs exactly 5 cells, not 9",
                "row 0 BeginExecutionWithDuration needs exactly 6 cells, not 10",
                "row 1 EndExecution needs exactly 1 cell, not 2",
            };

            var steps = new List<string>();
            for (int at = 0; at < invalid.Length; at++)
            {
                string instance = "invalid" + at.ToString(CultureInfo.InvariantCulture);
                steps.Add(StockRunnerCase.Step("make-as", instance));
                steps.AddRange(SlimTableCarriage.Steps(instance, invalid[at]));
            }
            steps.Add(StockRunnerCase.Step("observe"));
            steps.Add(StockRunnerCase.Step("await-host-exit", derived, "200"));

            SlimRun run = runner.Run(steps.ToArray());
            AssertSlimRan(run, 2 * invalid.Length);
            for (int at = 0; at < invalid.Length; at++)
            {
                string refused = Thrown(run.Answers[2 * at + 1]);
                Assert.True(refused != null && refused.StartsWith(TableRefusal, StringComparison.Ordinal), run.Describe());
                Assert.Equal(TableRefusal + expected[at], refused);
            }

            SlimObservation observed = Assert.Single(run.Observations);
            Assert.DoesNotContain(observed.Members,
                m => string.Equals(m.Image, derived, StringComparison.OrdinalIgnoreCase));
            string[] exit = Assert.Single(run.Report.Where(line => line.StartsWith("host-exit ", StringComparison.Ordinal))).Split(' ');
            Assert.Equal("unavailable", ChildText.Decode(exit[4]));
            Assert.Equal("0 matching hosts", ChildText.Decode(exit[6]));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Include one cell with both TAB and a non-BMP value, plus six separate column/expected pairs.
        //◇   Because:    The oracle distinguishes verbatim cell carriage and ordinal identity from packed
        //◇               serialization. The twelve pair cells are an arity control, not a runtime outcome claim.
        [Fact]
        public void FixtureTable_CarriesEveryAuthoredCellVerbatimAndColorsEachRowByItsTypedAnswer_ThroughTheLiveHost()
        {
            const string mismatch = "Hello\tMega \U0001D11E";
            var runner = new StockRunnerCase();
            string[][] rows =
            {
                Begin("table"),
                new[] { "SetOperationTimeout", "", "10000" },
                new[] { "EstablishSession", runner.Page },
                new[] { "VerifyProperty", "#greeting", "text", mismatch },
                new[] { "VerifyProperty", "#field", "value", "" },
                new[] { "EndSession", "" },
                Collection(6),
                SlimTableCarriage.EndRow(),
            };

            var steps = new List<string> { StockRunnerCase.Step("make") };
            steps.AddRange(SlimTableCarriage.Steps("mega", rows));
            steps.Add(StockRunnerCase.Step("call", "ExecutionIdentity"));
            SlimRun run = runner.Run(steps.ToArray());
            AssertSlimRan(run, 3);

            string[][] answered = SlimTableCarriage.Rows(run.Answers[1]);
            Assert.NotNull(answered);
            AssertDocumentedGeometry(answered, rows);
            Assert.Equal(Passed, SlimTableCarriage.Verdict(answered[0][0]));
            Assert.Equal(Passed, SlimTableCarriage.Verdict(answered[1][0]));
            Assert.Equal(Passed, SlimTableCarriage.Verdict(answered[2][0]));
            Assert.Equal(Failed, SlimTableCarriage.Verdict(answered[3][0]));
            Assert.Contains("FailedContinue", answered[3][0], StringComparison.Ordinal);
            Assert.Equal(Passed, SlimTableCarriage.Verdict(answered[4][0]));
            Assert.Equal(Passed, SlimTableCarriage.Verdict(answered[5][0]));
            Assert.Equal(Failed, SlimTableCarriage.Verdict(answered[6][0]));
            Assert.DoesNotContain("needs KeyColumn", answered[6][0], StringComparison.Ordinal);
            Assert.Equal(Reported, SlimTableCarriage.Verdict(answered[7][0]));
            Assert.Contains("Released", answered[7][0], StringComparison.Ordinal);
            Assert.Contains("failed 2, not sent 0", answered[7][0], StringComparison.Ordinal);

            AssertRecordedExactly(runner, run.Answers[2], rows, 5, 6);
        }

        [Fact]
        public void FixtureTable_ReportsTheRecordedMismatchAndAmbiguousAction_WithoutEchoingTypedInput()
        {
            const string typed = "synthetic-input-for-row-disclosure";
            const string fieldExpectation = "synthetic-field-expectation";
            var runner = new StockRunnerCase();
            const string prefix = "Different heading ";
            string expected = prefix + new string('x', 100) + " tail beyond preview";
            string[][] rows =
            {
                Begin("failure-reasons"),
                new[] { "EstablishSession", runner.Page },
                new[] { "VerifyProperty", "#greeting", "textContent", "Equals", expected },
                new[] { "ReplaceText", "#field", typed },
                new[] { "VerifyProperty", "#field", "value", "Equals", typed },
                new[] { "VerifyProperty", "#field", "value", "Equals", fieldExpectation },
                new[] { "ReplaceText", "input, h1", typed },
                new[] { "VerifyProperty", "#greeting", "textContent", "Equals", "Hello Mega" },
                SlimTableCarriage.EndRow(),
            };
            var steps = new List<string> { StockRunnerCase.Step("make") };
            steps.AddRange(SlimTableCarriage.Steps("mega", rows));

            SlimRun run = runner.Run(steps.ToArray());
            AssertSlimRan(run, 2);
            string[][] answered = SlimTableCarriage.Rows(run.Answers[1]);
            Assert.NotNull(answered);
            Assert.Equal(Passed, SlimTableCarriage.Verdict(answered[1][0]));
            Assert.Equal("FailedContinue: verification did not match: expected \""
                + prefix + new string('x', 80 - prefix.Length) + "…\", observed \"Hello Mega\"",
                Message(answered[2][0]));
            Assert.Equal(Passed, SlimTableCarriage.Verdict(answered[3][0]));
            Assert.Equal(Passed, SlimTableCarriage.Verdict(answered[4][0]));
            string fieldMismatch = Message(answered[5][0]);
            Assert.Contains("FailedContinue: verification failed; see the recorded row", fieldMismatch,
                StringComparison.Ordinal);
            Assert.DoesNotContain(fieldExpectation, fieldMismatch, StringComparison.Ordinal);
            Assert.DoesNotContain(typed, fieldMismatch, StringComparison.Ordinal);
            Assert.Contains("FailedStop: the target matched more than one element", Message(answered[6][0]),
                StringComparison.Ordinal);
            Assert.DoesNotContain(typed, Message(answered[6][0]), StringComparison.Ordinal);
            Assert.Contains(NothingSent, Message(answered[7][0]), StringComparison.Ordinal);
            Assert.StartsWith("report:Released: Failed", answered[8][0]);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use an unsupported literal command and a VerifyCollection with an odd final cell.
        //◇   Because:    Their exact refusals witness cell fidelity. Later rows must follow the existing stop, and End
        //◇               reports failed count, undispatched count and first stop while releasing.
        [Fact]
        public void FixtureTable_StopsEveryLaterRowAndStatesThatStopOnceOnItsEndRow_AfterOneRowStopsTheScript()
        {
            const string unsupported = "Ähnlich—コマンド\t2";
            var runner = new StockRunnerCase();
            string[][] echoed =
            {
                Begin("echo"),
                new[] { unsupported, "" },
                new[] { "SetOperationTimeout", "", "10000" },
                new[] { "EndSession", "" },
                SlimTableCarriage.EndRow(),
            };
            string[][] oddArity =
            {
                Begin("pairs"),
                Collection(6).Concat(new[] { "dangling" }).ToArray(),
                new[] { "SetOperationTimeout", "", "10000" },
                new[] { "EndSession", "" },
                SlimTableCarriage.EndRow(),
            };

            var steps = new List<string> { StockRunnerCase.Step("make-as", "echo") };
            steps.AddRange(SlimTableCarriage.Steps("echo", echoed));
            steps.Add(StockRunnerCase.Step("make-as", "pairs"));
            steps.AddRange(SlimTableCarriage.Steps("pairs", oddArity));
            SlimRun run = runner.Run(steps.ToArray());
            AssertSlimRan(run, 4);

            string[][] first = SlimTableCarriage.Rows(run.Answers[1]);
            Assert.NotNull(first);
            AssertStoppedAtRowOne(first, echoed);
            Assert.Equal("Refused: unsupported command " + unsupported + "; call #1; source row 1",
                Message(first[1][0]));

            string[][] second = SlimTableCarriage.Rows(run.Answers[3]);
            Assert.NotNull(second);
            AssertStoppedAtRowOne(second, oddArity);
            Assert.Equal("Refused: VerifyCollection needs KeyColumn, RowKey and Column/Expected pairs; call #1; source row 1",
                Message(second[1][0]));
        }

        //◆ Scope:
        //◆   Covers:     Successive tables with distinct fixtures on one runner and no Dispose between them, plus a
        //◆               reused fixture refused by the one-start rule. A prearmed watch confirms the first table's
        //◆               exact recorded host exited with code zero.
        [Fact]
        public void FixtureTable_RetiresItsOwnFixtureAndLetsTheNextTableBegin_InOneRunnerProcess()
        {
            var runner = new StockRunnerCase();

            var steps = new List<string>
            {
                StockRunnerCase.Step("watch-host-exit", SiblingPackageImage(runner.Deployment), "60000"),
                StockRunnerCase.Step("make-as", "one"),
            };
            steps.AddRange(SlimTableCarriage.Steps("one", Lifecycle("first")));
            steps.Add(StockRunnerCase.Step("call-as", "one", "ExecutionIdentity"));
            steps.AddRange(SlimTableCarriage.Steps("one", Lifecycle("again")));
            steps.Add(StockRunnerCase.Step("make-as", "two"));
            steps.AddRange(SlimTableCarriage.Steps("two", Lifecycle("next")));
            steps.Add(StockRunnerCase.Step("call-as", "two", "ExecutionIdentity"));
            SlimRun run = runner.Run(steps.ToArray());
            AssertSlimRan(run, 7);

            string[][] ended = SlimTableCarriage.Rows(run.Answers[1]);
            Assert.NotNull(ended);
            Assert.Equal(Passed, SlimTableCarriage.Verdict(ended[0][0]));
            Assert.Equal(Passed, SlimTableCarriage.Verdict(ended[1][0]));
            Assert.Equal(Passed, SlimTableCarriage.Verdict(ended[2][0]));
            Assert.Equal(Reported, SlimTableCarriage.Verdict(ended[3][0]));
            Assert.Contains("Released", ended[3][0], StringComparison.Ordinal);
            Assert.Contains("failed 0, not sent 0, first stop none", ended[3][0], StringComparison.Ordinal);

            string[][] refusedAgain = SlimTableCarriage.Rows(run.Answers[3]);
            Assert.NotNull(refusedAgain);
            Assert.Equal(4, refusedAgain.Length);
            Assert.Equal(Failed, SlimTableCarriage.Verdict(refusedAgain[0][0]));
            Assert.Equal("Mega already started a runtime for this fixture; one start per fixture.",
                Message(refusedAgain[0][0]));
            Assert.Contains(NothingSent, refusedAgain[1][0], StringComparison.Ordinal);
            Assert.Contains(NothingSent, refusedAgain[2][0], StringComparison.Ordinal);
            Assert.Equal(Failed, SlimTableCarriage.Verdict(refusedAgain[3][0]));
            Assert.Contains("did not release", refusedAgain[3][0], StringComparison.Ordinal);

            string[][] again = SlimTableCarriage.Rows(run.Answers[5]);
            Assert.NotNull(again);
            Assert.Equal(Passed, SlimTableCarriage.Verdict(again[0][0]));
            Assert.Equal(Reported, SlimTableCarriage.Verdict(again[3][0]));
            Assert.Contains("Released", again[3][0], StringComparison.Ordinal);
            Assert.DoesNotContain(SlimException, run.Answers[6], StringComparison.Ordinal);
            Assert.NotEqual(run.Answers[2], run.Answers[6]);

            AssertTheRetiredHostWasObservedToExit(runner, run, run.Answers[2]);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Bind the prearmed watch's pinned identity to the first table's public activation.
        //◇   Because:    A later host exiting cannot establish that the first table's own host retired.
        private static void AssertTheRetiredHostWasObservedToExit(StockRunnerCase runner, SlimRun run, string execution)
        {
            string[] exit = Assert.Single(run.Report.Where(line => line.StartsWith("host-exit ", StringComparison.Ordinal))).Split(' ');
            Assert.Equal("exited", ChildText.Decode(exit[4]));
            Assert.Equal("0", ChildText.Decode(exit[5]));
            Assert.True(long.Parse(ChildText.Decode(exit[1]), CultureInfo.InvariantCulture) > 0, run.Describe());
            Assert.True(long.Parse(ChildText.Decode(exit[2]), CultureInfo.InvariantCulture) > 0, run.Describe());
            CommandRun located = runner.Command(runner.CompleteEnvironment(), "--mega-review", "locate",
                "--execution", execution, "--max-items", "2", "--format", "json");
            Assert.True(located.Launch.NormalCompletion && located.Launch.ExitCode == 0, located.Describe());
            using (JsonDocument document = JsonDocument.Parse(located.Output))
            {
                JsonElement item = Assert.Single(document.RootElement.GetProperty("answer").GetProperty("items")
                    .EnumerateArray());
                Assert.Equal(execution, item.GetProperty("binding").GetProperty("executionId").GetString());
                JsonElement host = item.GetProperty("activation").GetProperty("host");
                Assert.Equal(int.Parse(ChildText.Decode(exit[1]), CultureInfo.InvariantCulture),
                    host.GetProperty("pid").GetInt32());
                Assert.Equal(long.Parse(ChildText.Decode(exit[2]), CultureInfo.InvariantCulture),
                    host.GetProperty("startTime").GetDateTimeOffset().UtcTicks);
            }
        }

        private static string[][] Lifecycle(string label)
        {
            return new[]
            {
                Begin(label),
                new[] { "SetOperationTimeout", "", "10000" },
                new[] { "ResetOperationTimeout", "" },
                SlimTableCarriage.EndRow(),
            };
        }

        private static void AssertDocumentedGeometry(string[][] answered, string[][] authored)
        {
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Name any extra owed-retirement row in the failure.
            //◇   Because:    It is a separate report from the table's ordinary result rows.
            foreach (string[] extra in answered.Skip(authored.Length))
                Assert.True(false, "the fixture appended a row: " + string.Join(" | ", extra));
            Assert.Equal(authored.Length, answered.Length);
            for (int at = 0; at < authored.Length; at++)
            {
                Assert.Equal(authored[at].Length, answered[at].Length);
                for (int cell = 1; cell < answered[at].Length; cell++) Assert.Equal(Unchanged, answered[at][cell]);
            }
        }

        private static string[] Begin(string label)
        {
            return SlimTableCarriage.BeginRow(label + "-attempt", label + "-invocation", label + "-run", label + "-test");
        }

        private static string[] Spelled(string label, string command)
        {
            string[] row = Begin(label);
            row[0] = command;
            return row;
        }

        private static string[] Collection(int pairs)
        {
            var cells = new List<string> { "VerifyCollection", "#greeting", "Key", "row key" };
            for (int at = 1; at <= pairs; at++)
            {
                cells.Add("Column " + at.ToString(CultureInfo.InvariantCulture));
                cells.Add("Expected " + at.ToString(CultureInfo.InvariantCulture));
            }
            return cells.ToArray();
        }

        private static void AssertStoppedAtRowOne(string[][] answered, string[][] authored)
        {
            int rows = authored.Length;
            AssertDocumentedGeometry(answered, authored);
            Assert.Equal(Passed, SlimTableCarriage.Verdict(answered[0][0]));
            Assert.Equal(Failed, SlimTableCarriage.Verdict(answered[1][0]));
            for (int at = 2; at < rows - 1; at++)
            {
                Assert.Equal(Failed, SlimTableCarriage.Verdict(answered[at][0]));
                Assert.Contains(NothingSent, answered[at][0], StringComparison.Ordinal);
                string row = at.ToString(CultureInfo.InvariantCulture);
                Assert.Contains("call #" + row + " stopped by call #1 (Refused); source row " + row,
                    answered[at][0], StringComparison.Ordinal);
            }
            Assert.Equal(Reported, SlimTableCarriage.Verdict(answered[rows - 1][0]));
            Assert.Contains("Released", answered[rows - 1][0], StringComparison.Ordinal);
            Assert.Contains("failed 1, not sent " + (rows - 3).ToString(CultureInfo.InvariantCulture)
                + ", first stop row 1", answered[rows - 1][0], StringComparison.Ordinal);
        }

        //◆ Scope:
        //◆   Covers:     Exact admitted table ordinal and original cells with absent page/group, over all default-sized
        //◆               Rows pages pinned to one execution and activation.
        //◆   Excludes:   Trigger, later command stage or degradation rows as authored lines.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Follow the default public continuations and reject empty, repeated or unbounded progress.
        //◇   Because:    A wider page would hide the boundary. The complete oracle detects missing, duplicate, foreign
        //◇               or repacked admitted rows.
        private void AssertRecordedExactly(StockRunnerCase runner, string execution, string[][] rows,
            int through, int last)
        {
            Dictionary<string, string> read = runner.CompleteEnvironment();
            CommandRun located = runner.Command(read, "--mega-review", "locate", "--execution", execution, "--format", "json");
            Assert.True(located.Launch.NormalCompletion && located.Launch.ExitCode == 0, located.Describe());
            string activation;
            using (JsonDocument document = JsonDocument.Parse(located.Output))
                activation = Assert.Single(document.RootElement.GetProperty("answer").GetProperty("items").EnumerateArray())
                    .GetProperty("binding").GetProperty("activationId").GetString();

            var admitted = new List<JsonElement>();
            var continuations = new HashSet<string>(StringComparer.Ordinal);
            string sourcePin = null;
            string after = null;
            int pages = 0;
            while (true)
            {
                var arguments = new List<string> { "--mega-review", "rows", "--execution", execution,
                    "--activation", activation, "--format", "json" };
                if (after != null) { arguments.Add("--after"); arguments.Add(after); }
                CommandRun reviewed = runner.Command(read, arguments.ToArray());
                Assert.True(reviewed.Launch.NormalCompletion && reviewed.Launch.ExitCode == 0, reviewed.Describe());
                pages++;
                using (JsonDocument document = JsonDocument.Parse(reviewed.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    Assert.Equal("Found", answer.GetProperty("status").GetString());
                    Assert.Equal("None", answer.GetProperty("fault").GetString());
                    Assert.Equal("0", answer.GetProperty("unknownExcluded").GetString());
                    string observedPin = BoundSourcePin(answer.GetProperty("source"), runner.DataRoot,
                        execution, activation);
                    if (sourcePin == null) sourcePin = observedPin;
                    else Assert.Equal(sourcePin, observedPin);
                    foreach (JsonElement entry in answer.GetProperty("timeline").EnumerateArray())
                    {
                        JsonElement command = entry.GetProperty("command");
                        if (command.ValueKind != JsonValueKind.Object) continue;
                        if (command.GetProperty("stage").GetString() != "Admitted") continue;
                        Assert.Equal(execution, command.GetProperty("admission").GetProperty("reference")
                            .GetProperty("executionId").GetString());
                        admitted.Add(command.GetProperty("admission").GetProperty("meaning").Clone());
                    }
                    after = answer.GetProperty("after").GetString();
                }
                if (after == null) break;
                Assert.True(after.Length > 0 && continuations.Add(after),
                    "the rows route repeated its continuation on page " + pages.ToString(CultureInfo.InvariantCulture)
                    + ": " + after);
                Assert.True(pages < rows.Length, "the rows route did not reach its null continuation within "
                    + rows.Length.ToString(CultureInfo.InvariantCulture) + " pages");
            }
            _output.WriteLine("FixtureTable rows pages: " + pages.ToString(CultureInfo.InvariantCulture));
            JsonElement[] meanings = admitted
                .OrderBy(meaning => meaning.GetProperty("row").GetInt32()).ToArray();
            Assert.InRange(meanings.Length, through, last);
            for (int at = 0; at < meanings.Length; at++)
            {
                JsonElement meaning = meanings[at];
                int row = meaning.GetProperty("row").GetInt32();
                Assert.Equal(at + 1, row);
                Assert.Equal(row.ToString(CultureInfo.InvariantCulture), meaning.GetProperty("authoredId").GetString());
                Assert.Equal(rows[row][0], meaning.GetProperty("originalCommand").GetString());
                Assert.Equal(rows[row][1], meaning.GetProperty("originalTarget").GetString());
                Assert.Equal(rows[row], meaning.GetProperty("originalFields").EnumerateArray()
                    .Select(field => field.GetString()).ToArray());
                Assert.Equal(JsonValueKind.Null, meaning.GetProperty("page").ValueKind);
                Assert.Equal(JsonValueKind.Null, meaning.GetProperty("group").ValueKind);
            }
        }

        //◆ Scope:
        //◆   Covers:     The pinned command/evidence prefixes and binding of one paged rows selection.
        //◆   Excludes:   The operational-command tail, which may advance while these pages are read.
        private static string BoundSourcePin(JsonElement source, string root, string execution, string activation)
        {
            var parts = new List<string>();
            foreach (string stream in new[] { "commands", "evidence" })
            {
                JsonElement prefix = source.GetProperty(stream);
                if (stream == "evidence" && prefix.ValueKind == JsonValueKind.Null)
                { parts.Add("evidence:null"); continue; }
                JsonElement binding = prefix.GetProperty("binding");
                Assert.Equal(root, binding.GetProperty("root").GetProperty("identity").GetString());
                Assert.Equal(execution, binding.GetProperty("executionId").GetString());
                Assert.Equal(activation, binding.GetProperty("activationId").GetString());
                parts.Add(prefix.GetProperty("sourceId").GetString() + "/" + prefix.GetProperty("end").GetString()
                    + "/" + prefix.GetProperty("lastSequence").GetString() + "/"
                    + prefix.GetProperty("chainDigest").GetString());
            }
            return string.Join("|", parts) + "|" + source.GetProperty("final").GetBoolean();
        }

        private static string Message(string cell)
        {
            int colon = cell.IndexOf(':');
            return colon < 0 ? "" : cell.Substring(colon + 1);
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     Pinned Slim exception rendering.
        //◇   Fact:       The ArgumentException message precedes the stack. Other answers do not yield a thrown row
        //◇               message.
        private static string Thrown(string answer)
        {
            const string Marker = "System.ArgumentException: ";
            int at = answer.StartsWith(SlimException, StringComparison.Ordinal) ? answer.IndexOf(Marker, StringComparison.Ordinal) : -1;
            if (at < 0) return null;
            string text = answer.Substring(at + Marker.Length);
            int end = text.IndexOf("\r\n", StringComparison.Ordinal);
            return end < 0 ? text : text.Substring(0, end);
        }

        private static void AssertSlimRan(SlimRun run, int answers)
        {
            Assert.True(run.Launch.NormalCompletion && run.Launch.ExitCode == FixtureEntryChild.Completed, run.Describe());
            Assert.True(run.Transport == null && run.Handshake == "Slim -- V0.5" && run.RunnerExit == "0" && run.Drained, run.Describe());
            Assert.True(run.Answers.Length == answers, run.Describe());
        }

        private static string SiblingPackageImage(string fixturePackage)
        {
            return System.IO.Path.GetFullPath(System.IO.Path.Combine(fixturePackage, "..", RuntimePackage,
                ShippingRuntimeCommand.Executable));
        }
    }
}
