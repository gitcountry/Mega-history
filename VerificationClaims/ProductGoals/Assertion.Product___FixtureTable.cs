//◆ Checks native table authoring: refused lifecycles, verbatim cells, stop summary and the next table.
//◆ Best-known arts: public-entry acceptance through the unmodified provider; independent authored inputs.
//◇ Minimal sufficiency: The existing stock-runner case and review command answer this; no FitNesse stand-in.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.ProductGoals
{
    //◆ Composition: the public Mega type loaded by the pinned stock FitSharp 2022.11.13 runner
    //◆  (StockRunnerCase), reached by one real Slim call per table whose single argument is a genuine nested
    //◆  list, with the staged runtime Entry package as the private host and the pinned Chromium image for the
    //◆  one session case. Begin and End are authored rows of the table, so the lifecycle under proof is the
    //◆  table's own.
    //◆ What FitNesse itself requires is read from the pinned FitNesse 5.3.26 the GIGA course already uses
    //◆  (fitnesse-standalone.jar, SHA-256 0b45556b…4ed5, inside the pin-verified HSAC 5.3.26 archive): its own
    //◆  shipped UserGuide/.../SliM/TableTable page and its TableTable class. The call is doTable over a list
    //◆  of rows of strings; the incoming list starts at the wiki table's SECOND row, so the fixture-name row
    //◆  is not a row here; the result has one row per incoming row and one cell per incoming cell and may be
    //◆  larger but NEVER smaller; the codes are pass, fail, ignore, report and error with optional ":message",
    //◆  an empty cell means no change, and any other text is replaced and coloured red.
    //◆ NOT proved here: that a real FitNesse front end actually drives this fixture end to end. No case in
    //◆  this repository starts FitNesse, so the Java half stays an unproved join for the later real gate; what
    //◆  these cases establish is the stock runner's binder, the authored cells and the fixture's own answers.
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

        //◆ The codes this fixture uses, on the command cell of each row, with the no-change code on every
        //◆  other cell so no authored text is rewritten: bare pass keeps a green row readable as what the
        //◆  author wrote, while report and fail replace that cell with the message the reviewer needs.
        //◇ One result cell per row would be less to carry and is what an earlier draft of this case expected;
        //◇  the pinned page forbids it outright ("It cannot be smaller!"), so the full geometry is the shape.
        private const string Passed = "pass";
        private const string Reported = "report";
        private const string Failed = "fail";
        private const string Unchanged = "";

        //◆ A structurally invalid table is refused whole, with nothing sent and no private host started: the
        //◆  lifecycle rows and their cell counts are read before any launch, so an authoring mistake cannot
        //◆  cost a host process, and the refusal names the offending row rather than the first symptom.
        //◆ Each lifecycle spelling has its own exact arity: nine cells for BeginExecution and ten for
        //◆  BeginExecutionWithDuration, so the nine-or-ten cross counts are both refused and neither spelling
        //◆  can stand in for the other. Data-row arity is not checked here at all; it belongs to the existing
        //◆  vocabulary, which has no fixed cap.
        //◇ One independent instance per table in one runner process, because one refused table says nothing
        //◇  about the next: each table is its own fixture, exactly as a page would make one per table.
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
                new[] { Begin("wide-end"), new[] { "EndExecution", "" } },
            };
            string[] expected =
            {
                "the table has no rows",
                "row 0 is neither BeginExecution nor BeginExecutionWithDuration",
                "row 1 is a second BeginExecution",
                "row 1 is EndExecution but is not the last row",
                "row 0 BeginExecution needs exactly 9 cells, not 2",
                "row 0 BeginExecution needs exactly 9 cells, not 10",
                "row 0 BeginExecutionWithDuration needs exactly 10 cells, not 9",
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

        //◆ Every authored cell crosses to the existing vocabulary exactly as written, as its own cell: a cell
        //◆  holding a TAB and a non-BMP character stays one cell and one recorded field, which the packed
        //◆  TAB-joined route cannot carry at all, and six Column/Expected pairs arrive as twelve cells rather
        //◆  than a capped or repacked shape. Each row is coloured by its own typed answer, a soft failure does
        //◆  not stop the rows after it, and the row identity recorded for each line is its own table ordinal.
        //◇ Rows 1-5 reuse the cells the packed live-host case already ran green, so what is new here is the
        //◇  carriage rather than the browser work. Row 6's six pairs are last because its runtime outcome is
        //◇  not the subject: that its twelve pair cells reached the vocabulary intact is read from the absence
        //◇  of the arity refusal the 13-cell table of the next case does get.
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

        //◆ One stopped row stops every later row of its table with nothing sent, and the End row states that
        //◆  stop once: how many rows failed, how many were never sent and which row stopped first. The stop
        //◆  itself stays the fixture execution's existing latch, which refuses each later row with its own
        //◆  unchanged message, so the summary reports that latch rather than keeping a second one, and End
        //◆  still releases the runner.
        //◇ Two tables, because the two ways a row stops before the runtime must both reach the author: an
        //◇  unsupported command cell, whose refusal echoes that cell verbatim and so is also the non-ASCII and
        //◇  TAB fidelity oracle at the refusal boundary, and a 13-cell VerifyCollection, whose refusal can only
        //◇  be reached if its odd last cell arrived as a cell of its own.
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
            Assert.Equal("Refused: unsupported command " + unsupported, Message(first[1][0]));

            string[][] second = SlimTableCarriage.Rows(run.Answers[3]);
            Assert.NotNull(second);
            AssertStoppedAtRowOne(second, oddArity);
            Assert.Equal("Refused: VerifyCollection needs KeyColumn, RowKey and Column/Expected pairs",
                Message(second[1][0]));
        }

        //◆ A table retires its own fixture when it ends, so the next table of the same runner process begins a
        //◆  new execution without any Dispose call between them: the second answers its own distinct execution
        //◆  identity, and the release the first table confirmed is not closed again by that retirement.
        //◆ One table per fixture stays the only workflow: a second table on the fixture that already began is
        //◆  refused by the existing one-start rule, its later rows by the existing stop latch and its End by
        //◆  the gone runtime, so nothing runs twice and no second lifecycle is invented.
        //◆ The exit of a retired table's own host is witnessed by its own second run below, because a host
        //◆  that both appears and exits inside one table call cannot be selected by any later step.
        [Fact]
        public void FixtureTable_RetiresItsOwnFixtureAndLetsTheNextTableBegin_InOneRunnerProcess()
        {
            var runner = new StockRunnerCase();

            var steps = new List<string> { StockRunnerCase.Step("make-as", "one") };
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

            AssertTheRetiredHostWasObservedToExit(runner);
        }

        //◆ The retired table's own host, observed by exact identity: one script in which exactly one host can
        //◆  ever exist, so the observer that holds its handle before the retirement cannot be holding another
        //◆  table's host. The table releases and then its host is observed to exit with code 0 on the very
        //◆  handle whose creation time was read back through it.
        //◇ Its own run, because the observer's pin must be taken while the host lives and the only moment
        //◇  that is possible is inside the one call that both starts and retires it. The watch step returns
        //◇  only once that observer is actually polling, so the table below is never dispatched unobserved;
        //◇  an observer that never pins reports unavailable with its reason and this case fails. The witness
        //◇  is never assumed from the host's absence, and no other run's host can be mistaken for this one.
        private static void AssertTheRetiredHostWasObservedToExit(StockRunnerCase runner)
        {
            string derived = SiblingPackageImage(runner.Deployment);
            var steps = new List<string>
            {
                StockRunnerCase.Step("watch-host-exit", derived, "60000"),
                StockRunnerCase.Step("make-as", "retired"),
            };
            steps.AddRange(SlimTableCarriage.Steps("retired", Lifecycle("retired")));
            SlimRun run = runner.Run(steps.ToArray());
            AssertSlimRan(run, 2);

            string[][] ended = SlimTableCarriage.Rows(run.Answers[1]);
            Assert.NotNull(ended);
            Assert.Equal(Reported, SlimTableCarriage.Verdict(ended[3][0]));
            Assert.Contains("Released", ended[3][0], StringComparison.Ordinal);

            string[] exit = Assert.Single(run.Report.Where(line => line.StartsWith("host-exit ", StringComparison.Ordinal))).Split(' ');
            Assert.Equal("exited", ChildText.Decode(exit[4]));
            Assert.Equal("0", ChildText.Decode(exit[5]));
            Assert.True(long.Parse(ChildText.Decode(exit[1]), CultureInfo.InvariantCulture) > 0, run.Describe());
            Assert.True(long.Parse(ChildText.Decode(exit[2]), CultureInfo.InvariantCulture) > 0, run.Describe());
        }

        //◆ Begin, the two setting rows the live host admits without a browser, and End: the smallest table
        //◆  that reaches a real release.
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

        //◆ The answered table has one row per authored row and one cell per authored cell, and every cell but
        //◆  the verdict is the blank no-change code.
        private static void AssertDocumentedGeometry(string[][] answered, string[][] authored)
        {
            //◇ The one row this fixture appends on purpose is an owed retirement, so name it rather than
            //◇  leaving a bare row-count mismatch.
            foreach (string[] extra in answered.Skip(authored.Length))
                Assert.True(false, "the fixture appended a row: " + string.Join(" | ", extra));
            Assert.Equal(authored.Length, answered.Length);
            for (int at = 0; at < authored.Length; at++)
            {
                Assert.Equal(authored[at].Length, answered[at].Length);
                for (int cell = 1; cell < answered[at].Length; cell++) Assert.Equal(Unchanged, answered[at][cell]);
            }
        }

        //◆ One Begin row of its own, so no two tables share a row array.
        private static string[] Begin(string label)
        {
            return SlimTableCarriage.BeginRow(label + "-attempt", label + "-invocation", label + "-run", label + "-test");
        }

        //◆ A Begin row of the nine-cell shape under another lifecycle spelling, which is the cross-count
        //◆  mistake: the two spellings have their own exact arity and are not interchangeable.
        private static string[] Spelled(string label, string command)
        {
            string[] row = Begin(label);
            row[0] = command;
            return row;
        }

        //◆ A VerifyCollection row with exactly pairs Column/Expected pairs: command, Target, KeyColumn, RowKey
        //◆  then one cell per column name and expected value, so its length is 4 + 2 * pairs with no cap.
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

        //◆ Row 1 failed and stopped the table: every row between it and End was refused by the execution's own
        //◆  latch with nothing sent, End still released, and the summary states that one stop once with its
        //◆  row. Only row 1's own answer is a new fact, so each caller asserts that itself.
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
            }
            Assert.Equal(Reported, SlimTableCarriage.Verdict(answered[rows - 1][0]));
            Assert.Contains("Released", answered[rows - 1][0], StringComparison.Ordinal);
            Assert.Contains("failed 1, not sent " + (rows - 3).ToString(CultureInfo.InvariantCulture)
                + ", first stop row 1", answered[rows - 1][0], StringComparison.Ordinal);
        }

        //◆ The execution's recorded authored lines are exactly the table's own rows 1..through, each under its
        //◆  own table ordinal and with its cells as written, and no line was recorded outside 1..last: a
        //◆  shifted, invented, padded or repacked row identity or field list fails here. A native table
        //◆  supplies no page or section label, so both cross as absent rather than as an invented name; the
        //◆  packed route's own sourcePage/sourceGroup cells have no table equivalent.
        //◆ The whole record is read rather than one page of it: the public rows route is followed through
        //◆  every continuation it hands back, on the product's own default page allowance, until it answers a
        //◆  null one. Asking for a wider page instead would only move the same edge further out, so this reads
        //◆  the route an operator actually has. The authored-row oracle below therefore stands over the
        //◆  concatenated pages: a missing row, a repeated page or a foreign row still fails it.
        //◆ Progress is bounded, because a route that never terminates must fail here rather than read for
        //◆  ever: every page admits at least one further item and answers a strictly later continuation, a
        //◆  repeated continuation is refused outright, and the whole record of one authored table cannot need
        //◆  more pages than the table has rows - eight pages of the default twenty rows hold 160 against the
        //◆  twenty-odd this table records.
        //◆ Scope is this one execution and activation on every request, and the route itself refuses a
        //◆  continuation that does not name the exact bound source and filter, so a page answering for
        //◆  anything else arrives as a status this read never accepts.
        //◇ Only Admitted command entries are judged, exactly as the single-page read judged them: a trigger
        //◇ is its own row in its own array and the other command stages are these same rows later on, so
        //◇ neither was ever an authored line. The degradation rows a loaded host adds are consequently judged
        //◇ by no oracle here; they are AcceptedVideoWorkerLoss's own subject, not this table's.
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
                    //◆ The page's own rows outlive its document, so each kept meaning is cloned.
                    foreach (JsonElement entry in answer.GetProperty("timeline").EnumerateArray())
                    {
                        JsonElement command = entry.GetProperty("command");
                        if (command.ValueKind != JsonValueKind.Object) continue;
                        if (command.GetProperty("stage").GetString() != "Admitted") continue;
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

        //◆ One result cell's message: the text after its directive, which for a row answer is the runtime's own
        //◆  "<LineStatus>: <message>" and for a refusal the exact text the packed route throws.
        private static string Message(string cell)
        {
            int colon = cell.IndexOf(':');
            return colon < 0 ? "" : cell.Substring(colon + 1);
        }

        //◆ The whole message of the ArgumentException a Slim exception answer carries (FitSharp prints
        //◆  "<type>: <message>" then the stack on the next line); null for any other answer.
        private static string Thrown(string answer)
        {
            const string Marker = "System.ArgumentException: ";
            int at = answer.StartsWith(SlimException, StringComparison.Ordinal) ? answer.IndexOf(Marker, StringComparison.Ordinal) : -1;
            if (at < 0) return null;
            string text = answer.Substring(at + Marker.Length);
            int end = text.IndexOf("\r\n", StringComparison.Ordinal);
            return end < 0 ? text : text.Substring(0, end);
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

        //◆ The runtime Entry image named from the fixture's own deployed package folder, as the shipping stage
        //◆  lays the Entry packages out beside each other.
        private static string SiblingPackageImage(string fixturePackage)
        {
            return System.IO.Path.GetFullPath(System.IO.Path.Combine(fixturePackage, "..", RuntimePackage,
                ShippingRuntimeCommand.Executable));
        }
    }
}
