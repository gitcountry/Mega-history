// ◆ The shipping review rows timeline over a real record written through the stock runner, the live host and an owned
//   Chrome page: every printed command field read back exactly.
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] Composition as StockRunnerBrowserSessionProductTest: the stock FitSharp runner over stdio Slim, the
    //   shipping host, the pinned Chrome image and the shipping review EXE, all in owned Jobs; observed only through
    //   Slim answers and the shipping reads, the rows text parsed by TimelineText (CommandFactText's grammar).
    public sealed class ReviewTimelineProductTest
    {
        private const string Value = "  Hello Mega 𝄞 ";
        private const string Page = "Page\tΩ ";
        private const string Group = " Group 𝄞";

        // [Constraint] Oracle (REQ-022, REQ-038): after a passing script, the rows view prints one command line per
        //   forwarded row, in order, each Completed and Continue, whose fact holds: the located execution and the
        //   prefix's admission; the meaning's authored id and row as authored, the intent and command, the target
        //   (empty where the row has none), group and page exactly (TAB, untrimmed text and a supplementary
        //   character), the fields exactly the command followed by the TAB-split fields (a trailing TAB's empty
        //   cell kept), the session ("" before and while establishing, then the established session's id), wait
        //   NotAWait, row key none, the effective timeout and its source (the "default" 10 s before the setting, then
        //   the "set" 30 s); continuation-permitted classification for verifications and blocking for every other
        //   line; a start time; increasing admission revisions; an issuance (attempt, reason First, a later revision)
        //   for the session and text-entry lines, which ask an attempt, and none for the others; result
        //   Succeeded with, for a verification, its one observed detail whose cell compares expected and actual
        //   exactly and matched; uncertainty None, no uncertain observations, no soft failure. An absent value is
        //   none, never an empty string. Its lifecycle lines (REQ-040) parse completely: exactly one participant,
        //   since the session's Open reports only the Chrome root it launched, printed as a "BrowserMember" (the
        //   browser box names no process as Chrome) with boundary and observation None, no command, source, session
        //   or authority end, and the exact pid and start time of the pinned Chrome root (no --type= switch) the
        //   case's Job held while the session was open; the terminal delivery prints Delivered; a NormalEnd is
        //   printed; no boundary loss is.
        [Fact]
        public void OfflineReview_RowsPrintEveryCommandField_OverARealRecord()
        {
            using (var live = new StockRunnerCase())
            {
                var rows = new[]
                {
                    new[] { "1", "SetOperationTimeout", "\t30000" },
                    new[] { "2", "EstablishSession", live.Page },
                    new[] { "3", "EnterText", "#field\t" + Value },
                    new[] { "4", "VerifyProperty", "#field\tvalue\t" + Value },
                    new[] { "5", "VerifyProperty", "#empty\ttext\t" },
                    new[] { "6", "EndSession", "" },
                };
                var steps = new List<string>
                {
                    StockRunnerCase.Step("make"),
                    StockRunnerCase.Step("call", "BeginExecution", "attempt-T", "", "invocation-T", "runner-T", "script-T", "", "", ""),
                };
                foreach (string[] row in rows)
                {
                    steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", Page, row[0], Group, row[1], row[2]));
                    if (row[1] == "EstablishSession") steps.Add(StockRunnerCase.Step("observe"));
                }
                steps.Add(StockRunnerCase.Step("call", "EndExecution"));
                steps.Add(StockRunnerCase.Step("call", "Dispose"));
                SlimRun run = live.Run(steps.ToArray());
                Assert.True(run.Launch.NormalCompletion && run.Transport == null && run.RunnerExit == "0" && run.Drained && run.Answers.Length == steps.Count - 1, run.Describe());
                foreach (string answer in run.Answers.Skip(2).Take(rows.Length)) Assert.True(answer.StartsWith("Passed: ", StringComparison.Ordinal), run.Describe());
                Assert.StartsWith("Released: Succeeded", run.Answers[2 + rows.Length]);

                Located located = live.Locate();
                LocatedExecution execution = located.ByReferences("run runner-T, test script-T, attempt attempt-T");
                Assert.True(located.Executions.Count == 1 && execution != null, run.Describe() + " locate: " + located.Run.Describe());
                CommandRun view = live.Command("--mega-review", "rows", "--execution", execution.ExecutionId, execution.ActivationId, "--max-items", "100");
                Assert.True(view.Launch.NormalCompletion && view.Launch.ExitCode == 0, view.Describe());
                List<TimelineCommand> commands = TimelineText.Commands(view.Output);
                Assert.True(commands.Count == rows.Length, view.Output);

                string session = null;
                long revision = 0;
                for (int i = 0; i < rows.Length; i++)
                {
                    TimelineCommand command = commands[i];
                    TimelineNode fact = command.Fact;
                    string[] cells = new[] { rows[i][1] }.Concat(rows[i][2].Split('\t')).ToArray();
                    string intent = rows[i][1];
                    bool verification = intent == "VerifyProperty";
                    bool effect = intent == "EstablishSession" || intent == "EnterText" || intent == "EndSession";
                    string where = "row " + rows[i][0] + ": " + command.Line;

                    Assert.True(command.Sequence == i + 1 && command.Stage == "Completed" && command.Continuation == "Continue", where);
                    Assert.Equal(execution.ExecutionId, fact["execution"].Value);
                    Assert.Equal(command.Admission, fact["admission"].Value);

                    TimelineNode meaning = fact["meaning"];
                    Assert.Equal(rows[i][0], meaning["authored-id"].Value);
                    Assert.Equal(rows[i][0], meaning["row"].Value);
                    Assert.Equal(intent, meaning["intent"].Value);
                    Assert.Equal(intent, meaning["command"].Value);
                    Assert.Equal("text", meaning["target"].Kind);
                    Assert.Equal(cells[1], meaning["target"].Value);
                    Assert.Equal(Group, meaning["group"].Value);
                    Assert.Equal(Page, meaning["page"].Value);
                    Assert.Equal(cells, meaning["fields"].Items.Select(f => f.Value).ToArray());
                    Assert.All(meaning["fields"].Items, f => Assert.Equal("text", f.Kind));
                    Assert.Equal(i < 2 ? "" : session, meaning["session"].Value);
                    Assert.Equal("NotAWait", meaning["wait"].Value);
                    Assert.True(meaning["row-key"].IsNone, where);
                    Assert.Equal(i == 0 ? "100000000" : "300000000", meaning["timeout-ticks"].Value);
                    Assert.Equal(i == 0 ? "default" : "set", meaning["timeout-source"].Value);

                    Assert.Equal(verification ? "ContinuationPermitted" : "Blocking", fact["classification"].Value);
                    Assert.True(fact["started"].Kind == "time" && fact["started"].TimeFields[0].Length > 0, where);
                    long admitted = long.Parse(fact["admission-revision"].Value);
                    Assert.True(admitted > revision, where);
                    revision = admitted;
                    if (effect)
                    {
                        TimelineNode issuance = fact["issuance"];
                        Assert.True(issuance.Kind == "group" && !string.IsNullOrEmpty(issuance["attempt"].Value) && issuance["reason"].Value == "First" && long.Parse(issuance["revision"].Value) > admitted, where);
                    }
                    else Assert.True(fact["issuance"].IsNone, where);

                    TimelineNode result = fact["result"];
                    Assert.Equal("Succeeded", result["kind"].Value);
                    TimelineNode observations = result["observations"];
                    if (intent == "EstablishSession")
                    {
                        session = observations["session"]["id"].Value;
                        Assert.True(!string.IsNullOrEmpty(session) && observations["session"]["occurrence"].Value == "1", where);
                    }
                    if (verification)
                    {
                        TimelineNode detail = observations["details"].Items.Single();
                        TimelineNode cell = detail["cells"].Items.Single();
                        Assert.Equal(cells[1], detail["id"].Value);
                        Assert.Equal(cells[3], cell["expected"].Value);
                        Assert.Equal(cells[3], cell["actual"].Value);
                        Assert.Equal("ordinal-equals", cell["matcher"].Value);
                        Assert.Equal("true", cell["matched"].Value);
                        Assert.Equal("true", observations["completion-observed"].Value);
                        Assert.NotEmpty(observations["polls"].Items);
                    }
                    Assert.Equal("None", fact["uncertainty"].Value);
                    Assert.True(fact["fact-observations"].IsNone, where);
                    Assert.Equal("0", fact["soft-failures"].Value);
                }

                List<TimelineLifecycle> lifecycle = TimelineText.Lifecycles(view.Output);
                Assert.All(lifecycle.Where(e => e.Kind == "Participant"), e => Assert.Equal("BrowserMember", e.Fact["participant"]["role"].Value));
                var participants = lifecycle.Where(e => e.Kind == "Participant").ToList();
                Assert.True(participants.Count == 1, view.Output);
                foreach (TimelineLifecycle entry in participants)
                {
                    TimelineNode participant = entry.Fact["participant"];
                    long utcTicks = long.Parse(participant["start-ticks"].Value) - long.Parse(participant["start-offset-ticks"].Value);
                    Assert.True(entry.Fact["boundary"].Value == "None" && entry.Fact["observation"].Value == "None" && entry.Fact["delivery"].Value == "None", entry.Line);
                    Assert.True(entry.Fact["command"].IsNone && entry.Fact["source"].IsNone && entry.Fact["session"].IsNone && entry.Fact["authority-end"].IsNone, entry.Line);
                    Assert.Contains(run.Observations.Single().Members, m => m.Pid.ToString() == participant["pid"].Value && m.CreatedTicks == utcTicks && string.Equals(m.Image, PinnedBrowserImage.Image, StringComparison.OrdinalIgnoreCase) && m.CommandLine != null && !m.CommandLine.Contains("--type="));
                }
                TimelineLifecycle delivery = lifecycle.Single(e => e.Kind == "TerminalDelivery");
                Assert.True(delivery.Fact["delivery"].Value == "Delivered" && delivery.Fact["boundary"].Value == "None" && delivery.Fact["observation"].Value == "None" && delivery.Fact["participant"].IsNone, delivery.Line);
                Assert.Contains(lifecycle, e => e.Kind == "NormalEnd");
                Assert.DoesNotContain(lifecycle, e => e.Kind == "BoundaryObservation");
            }
        }
    }
}
