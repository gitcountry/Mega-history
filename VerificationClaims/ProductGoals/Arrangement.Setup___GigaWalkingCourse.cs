// ◆ One GIGA-driven walking course: owns the stock-runner case, drives the transcribed walking-green path through the
//   shipping entry, records every observation in the retained case root, and answers the external-runner's exit
//   signal. Assertion.Product___GigaWalkingCourse keeps the decisive oracles.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] Owns: this process's whole course when GIGA's external-runner mode starts this executable with the
    //   four GIGA arguments. It builds its own complete child environment through StockRunnerCase, because GIGA's
    //   bounded child environment forwards no MEGA_* name. Excludes: any read of the sealed oracle record, of GIGA's
    //   expected truth or of any GIGA path; the record's consumer policy admits only the post-run proving assertion
    //   and an independent reviewer. Excludes every expected business outcome: no expected row status, release
    //   outcome, retirement answer or application state is compared anywhere in this file.
    // [Constraint] Lifetime: the case root and publication root StockRunnerCase creates stay as retained diagnostic
    //   evidence (it owns that retention); the run owner removes them after inspection. Every process this course
    //   starts lives and ends inside the case's owned Job, which is itself nested inside GIGA's Job.
    // [Constraint] Bound: GIGA ends this process at its own fixed 200 s and 1 MiB combined output limits, which are
    //   below StockRunnerCase's 450 s Job bound. The course is authored to finish far inside 200 s and writes its
    //   bulky reads to files in the case root, never to stdout. An outer end therefore leaves a transcript without
    //   its "end complete" line; that is inconclusive, never a Mega course failure.
    internal static class GigaWalkingCourse
    {
        internal const string Schema = "mega-giga-walking-course/v1";
        internal const string Transcript = "giga-walking-course.txt";
        internal const string LocateRead = "giga-course-locate.txt";
        internal const string RowsRead = "giga-course-rows.txt";
        internal const string OverviewRead = "giga-course-overview.txt";
        internal const string Page = "GigaWalkingGreen";
        internal const string Group = "Walking";

        // [Constraint] This course's one own exit signal, distinct from FixtureEntryChild's Completed/Usage/Faulted:
        //   NotEstablished when the arrangement, the Slim transport, the owned child's exit, the actual owned cleanup
        //   or the recorded observation set was not established. There is deliberately no signal for an expected
        //   business outcome: this exit certifies driver and envelope completion only, never the course's verdict.
        internal const int NotEstablished = 7;

        private const int SessionBoundMs = 45000;
        private const int RowBoundMs = 8000;

        // [Workaround] Two arrangement idles, not conditions. The shipped vocabulary reads only
        //   BrowserReadKind.TextContent, ControlValue (native INPUT/SELECT/TEXTAREA value), Visibility (connected,
        //   display, visibility and a positive box) and TableRow, and WaitCondition admits only visible/v1 and
        //   text_equals/v1: no attribute, property or enabled/disabled state is observable. The walking fixture
        //   distinguishes "observation acknowledged" from "not yet" only by the disabled attribute, and neither its
        //   baseline acknowledgement nor its 100 ms hours debounce changes any text, value or visibility. No exact
        //   bounded condition therefore exists, and extending the vocabulary for GIGA alone is not authorized.
        // [Workaround] These are explicit timing assumptions, not evidence. Their only honest outcomes are a pass or
        //   a failure at the post-run oracle: if an idle is short, the click lands on a disabled control, no effect
        //   follows and a later row fails. Nothing here may be read as wait-until-interactive support.
        private const int AcknowledgementIdleMs = 1500;
        private const int DraftIdleMs = 1500;
        private static readonly Regex RunIdentity = new Regex("^[A-Za-z0-9_-]{1,40}$", RegexOptions.CultureInvariant);

        // [Constraint] Drives one course and answers its exit signal. The two arguments are GIGA's own: the per-run
        //   application URI and the proving run identity. Preconditions are validated here; every observation is
        //   recorded, line by line and flushed, so a course ended from outside keeps what it had already established.
        internal static int Run(string applicationUri, string runIdentity)
        {
            // [Constraint] GIGA reads this process's two inherited pipes as UTF-8 and bounds their combined bytes, so
            //   the echo writes UTF-8 explicitly instead of a console code page, stays compact, and is deliberately
            //   not disposed: this process owns its standard output for its whole lifetime, and closing it early
            //   would show GIGA an end of output before the course ends.
            var echo = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false));
            echo.AutoFlush = true;
            string refusal = Refusal(applicationUri, runIdentity);
            if (refusal != null)
            {
                echo.WriteLine("giga-walking-course refused: " + refusal);
                return FixtureEntryChild.Usage;
            }
            CourseScript script = Script(applicationUri, runIdentity);
            var live = new StockRunnerCase();
            string caseRoot = Path.GetDirectoryName(live.DataRoot);
            echo.WriteLine("giga-walking-course case-root: " + caseRoot);
            echo.WriteLine("giga-walking-course publication-root: " + live.PublicationRoot);
            using (var record = new CourseRecord(live.NewFile(Transcript)))
            {
                try
                {
                    record.Add("course-schema " + Schema);
                    record.Add("application-uri " + ChildText.Encode(applicationUri));
                    record.Add("run-identity " + ChildText.Encode(runIdentity));
                    record.Add("case-root " + ChildText.Encode(caseRoot));
                    record.Add("publication-root " + ChildText.Encode(live.PublicationRoot));
                    record.Add("runtime-image " + ChildText.Encode(live.RuntimeImage));
                    record.Add("browser-image " + ChildText.Encode(PinnedBrowserImage.Image));
                    record.Add("references " + ChildText.Encode(script.References));
                    record.Add("rows " + Number(script.Rows.Count));
                    record.Add("calls " + Number(script.Calls));
                    SlimRun run = live.Run(script.Steps.ToArray());
                    record.Add("launch " + ChildText.Encode(run.Launch.Describe()));
                    record.Add("normal-completion " + Said(run.Launch.NormalCompletion));
                    record.Add("exit-code " + (run.Launch.RootExitEstablished ? Number(run.Launch.ExitCode) : "unknown"));
                    record.Add("live-members " + Number(run.Launch.LiveMembers));
                    record.Add("timed-out " + Said(run.Launch.TimedOut));
                    record.Add("transport " + ChildText.Encode(run.Transport));
                    record.Add("runner-exit " + ChildText.Encode(run.RunnerExit));
                    record.Add("drained " + Said(run.Drained));
                    record.Add("stderr " + ChildText.Encode(run.Error));
                    record.Add("answers " + Number(run.Answers.Length));
                    for (int at = 0; at < run.Answers.Length; at++)
                        record.Add("answer " + Number(at) + " " + ChildText.Encode(run.Answers[at]));
                    foreach (SlimObservation observed in run.Observations)
                        foreach (SlimMember member in observed.Members)
                            record.Add("observed-member " + Number(member.Pid) + " " + Number(member.CreatedTicks) + " " + ChildText.Encode(member.Image));
                    Located located = live.Locate();
                    File.WriteAllText(live.NewFile(LocateRead), located.Run.Output, new UTF8Encoding(false));
                    record.Add("locate " + Read(located.Run));
                    LocatedExecution execution = located.ByReferences(script.References);
                    record.Add("listed " + Number(located.Executions.Count));
                    CommandRun rows = null;
                    CommandRun overview = null;
                    if (execution == null) record.Add("execution none");
                    else
                    {
                        record.Add("execution " + ChildText.Encode(execution.ExecutionId) + " " + ChildText.Encode(execution.ActivationId));
                        rows = live.Command("--mega-review", "rows", "--execution", execution.ExecutionId, execution.ActivationId, "--max-items", "100");
                        File.WriteAllText(live.NewFile(RowsRead), rows.Output, new UTF8Encoding(false));
                        record.Add("rows-read " + Read(rows));
                        overview = live.Command("--mega-review", "overview", "--execution", execution.ExecutionId, execution.ActivationId);
                        File.WriteAllText(live.NewFile(OverviewRead), overview.Output, new UTF8Encoding(false));
                        record.Add("overview-read " + Read(overview));
                    }
                    record.Add("end complete");
                    int signal = Signal(script, run, located.Run, execution, rows, overview);
                    echo.WriteLine("giga-walking-course rows=" + Number(script.Rows.Count) + " answers=" + Number(run.Answers.Length)
                        + " runner-exit=" + (run.RunnerExit ?? "none") + " drained=" + Said(run.Drained)
                        + " live-members=" + Number(run.Launch.LiveMembers) + " execution=" + (execution == null ? "none" : execution.ExecutionId));
                    echo.WriteLine("giga-walking-course recorded-end: " + Summary(run, script.Rows.Count));
                    echo.WriteLine("giga-walking-course driver-completion signal: " + Number(signal)
                        + " (0 means this driver and GIGA's envelope completed; the Mega verdict is the post-run Fact)");
                    return signal;
                }
                catch (Exception failure)
                {
                    record.Add("end faulted " + ChildText.Encode(failure.ToString()));
                    echo.WriteLine("giga-walking-course faulted; transcript in " + caseRoot);
                    throw;
                }
            }
        }

        // [Constraint] The exit signal GIGA sees, and the whole of what it certifies: the arrangement and Slim
        //   transport held, the owned child's exit was established at Completed, the owned Job's own cleanup was
        //   actually confirmed with no live member and the Job drained, and every observation this course was
        //   arranged to record was recorded. Unknown or unjoined cleanup is NotEstablished, never Completed.
        // [Constraint] Excludes: every expected business outcome. No authored row's status, no release outcome and no
        //   retirement answer is compared here. GigaWalkingCourseProductTest is the sole decisive Mega verdict, and a
        //   zero exit here means driver and envelope completion only. Duplicating the oracle so an external tool's
        //   green looks meaningful would defeat that boundary.
        private static int Signal(CourseScript script, SlimRun run, CommandRun locate, LocatedExecution execution, CommandRun rows, CommandRun overview)
        {
            bool arranged = run.Launch.NormalCompletion && run.Launch.ExitCode == FixtureEntryChild.Completed
                && run.Transport == null && run.RunnerExit == "0" && run.Drained;
            bool recorded = run.Answers.Length == script.Calls && Completed(locate) && execution != null
                && Completed(rows) && Completed(overview);
            return arranged && recorded ? FixtureEntryChild.Completed : NotEstablished;
        }

        // [Constraint] One recording command actually ran to its own normal completion; a command the course never
        //   reached is not completed, so an unreached read never counts as a recorded observation.
        private static bool Completed(CommandRun run)
        {
            return run != null && run.Launch.NormalCompletion && run.Launch.ExitCode == 0;
        }

        // [Constraint] The compact echo of the two end answers this course recorded, each verbatim and unclassified,
        //   so GIGA's captured output carries what was observed without this file judging it.
        private static string Summary(SlimRun run, int rows)
        {
            if (run.Answers.Length < rows + 4) return "unreached (" + Number(run.Answers.Length) + " recorded answers)";
            return run.Answers[rows + 2].Split('\r', '\n')[0] + " | retirement answer " + run.Answers[rows + 3];
        }

        // [Constraint] Precondition: GIGA's two arguments are this course's own application. The run identity is
        //   GIGA's own pattern, and the URI is exactly the walking-green application URI its launcher builds for this
        //   identity, so a changed profile mapping or delay refuses here instead of driving a path this truth was not
        //   transcribed from. null when both are accepted.
        private static string Refusal(string applicationUri, string runIdentity)
        {
            if (runIdentity == null || !RunIdentity.IsMatch(runIdentity)) return "the run identity is not GIGA's own [A-Za-z0-9_-]{1,40}";
            if (string.IsNullOrEmpty(applicationUri)) return "the application URI is required";
            Uri application;
            if (!Uri.TryCreate(applicationUri, UriKind.Absolute, out application)) return "the application URI is not absolute: " + applicationUri;
            if (application.Scheme != Uri.UriSchemeHttp || application.Host != "127.0.0.1") return "the application URI is not a local GIGA address: " + applicationUri;
            if (application.AbsolutePath != "/vs1/walking") return "the application URI is not the walking surface: " + applicationUri;
            return application.Query == ApplicationQuery(runIdentity)
                ? null
                : "the application URI is not this transcription's walking-green query: " + applicationUri;
        }

        // [Constraint] The query GIGA's launcher builds for walking-green and this proving run: its mapped runtime
        //   profile, the run identity it was given and that mapping's own zero ready delay, in that order.
        internal static string ApplicationQuery(string runIdentity)
        {
            return "?profile=" + GigaWalkingTruth.RuntimeProfile + "&runIdentity=" + runIdentity + "&readyDelayMs=0";
        }

        // [Constraint] The transcribed walking-green path as Mega rows, in the wiki's order. Mega targets are plain
        //   CSS selectors, so HSAC's "css=" prefix is dropped; every element the wiki checks with "value of" is an
        //   h1, p, div, strong or td, so each check reads text, never a native control value.
        // [Constraint] Row count convention: 28 business rows, exactly one per script row of the pinned
        //   WalkingGreen.wiki and carrying all of its expected values, plus 11 arrangement rows that carry no
        //   expected application value of their own (2 SetOperationTimeout, 8 synchronisation WaitCondition, 1
        //   EndSession) = 39 authored rows. All 39 answer, and the deciding assertion requires every one Passed; only
        //   the 28 business rows transcribe truth.
        // [Constraint] Three authored adaptations the wiki's HSAC form does not need, each from a named Mega or
        //   fixture fact and none inventing an expected result:
        //     ConfigureViewport follows EstablishSession, because a viewport is configured on an open page;
        //     each row the fixture reaches only after a committed observation is preceded by one WaitCondition
        //       arrangement row on the surface that commit renders, which is an exact bounded condition because the
        //       fixture sets interactionsReady before render() and the new DOM is observable only after it returns;
        //     EndSession closes the session the wiki leaves to its own suite teardown.
        internal static CourseScript Script(string applicationUri, string runIdentity)
        {
            var build = new Builder();
            build.Make();
            build.Call("BeginExecution", "giga-attempt-" + runIdentity, "", "giga-invocation-" + runIdentity,
                "giga-runner-" + runIdentity, "giga-script-" + runIdentity, "", "", "");
            build.Row("SetOperationTimeout", "", Number(SessionBoundMs));
            build.Row("EstablishSession", applicationUri);
            build.Observe();
            build.Row("ConfigureViewport", "", GigaWalkingTruth.Viewport);
            build.Row("SetOperationTimeout", "", Number(RowBoundMs));
            build.Row("VerifyProperty", Css("session-state"), "text", GigaWalkingTruth.SessionState);
            build.Idle(AcknowledgementIdleMs);
            build.Row("EnterText", Css("login-username"), GigaWalkingTruth.User);
            build.Row("EnterText", Css("login-password"), GigaWalkingTruth.Password);
            build.Row("ActivateTarget", Css("login-submit"));
            build.Row("WaitCondition", Css("open-payroll"), "Verification", "visible/v1");
            build.Row("ActivateTarget", Css("open-payroll"));
            build.Row("WaitCondition", LoadPayRun, "Verification", "visible/v1");
            build.Row("ActivateTarget", LoadPayRun);
            build.Row("WaitCondition", Css("loaded-pay-run-id"), "Verification", "text_equals/v1", GigaWalkingTruth.PayRun);
            build.Row("VerifyProperty", Css("loaded-pay-run-id"), "text", GigaWalkingTruth.PayRun);
            build.Row("ActivateTarget", Css("open-quick-entry"));
            build.Row("WaitCondition", Css("visible-save-count"), "Verification", "text_equals/v1", GigaWalkingTruth.VisibleSaveLabels);
            build.Row("VerifyProperty", Css("visible-save-count"), "text", GigaWalkingTruth.VisibleSaveLabels);
            build.Row("ActivateTarget", InQuickEntry(Css("choose-employee") + "[data-employee-id='" + GigaWalkingTruth.Employee + "']"));
            build.Row("WaitCondition", Css("selected-employee"), "Verification", "text_equals/v1", GigaWalkingTruth.Employee);
            build.Row("ActivateTarget", InQuickEntry(Css("choose-code") + "[data-code-id='" + GigaWalkingTruth.Code + "']"));
            build.Row("WaitCondition", Css("selected-code"), "Verification", "text_equals/v1", GigaWalkingTruth.Code);
            build.Row("EnterText", InQuickEntry(Css("hours-input")), GigaWalkingTruth.Hours);
            build.Idle(DraftIdleMs);
            build.Row("ActivateTarget", InQuickEntry(Css("quick-entry-save")));
            build.Row("WaitCondition", Css("save-toast"), "Verification", "text_equals/v1", GigaWalkingTruth.Toast);
            build.Row("VerifyProperty", Css("save-toast"), "text", GigaWalkingTruth.Toast);
            build.Row("VerifyProperty", Css("grid-row-count"), "text", GigaWalkingTruth.GridRows);
            build.Row("VerifyProperty", Css("save-attempt-count"), "text", GigaWalkingTruth.SaveAttempts);
            build.Row("VerifyProperty", Css("save-effect-count"), "text", GigaWalkingTruth.SaveEffects);
            build.Row("VerifyProperty", Css("decoy-save-click-count"), "text", GigaWalkingTruth.DecoySaves);
            build.Row("VerifyProperty", Css("grid-run-identity"), "text", runIdentity);
            build.Row("VerifyProperty", Css("grid-pay-run-id"), "text", GigaWalkingTruth.PayRun);
            build.Row("VerifyProperty", Css("grid-employee-id"), "text", GigaWalkingTruth.Employee);
            build.Row("VerifyProperty", Css("grid-code"), "text", GigaWalkingTruth.Code);
            build.Row("VerifyProperty", Css("grid-hours"), "text", GigaWalkingTruth.Hours);
            build.Row("ActivateTarget", Css("logout"));
            build.Row("WaitCondition", Css("session-state"), "Verification", "text_equals/v1", GigaWalkingTruth.SessionState);
            build.Row("VerifyProperty", Css("session-state"), "text", GigaWalkingTruth.SessionState);
            build.Row("VerifyProperty", Css("completion-state"), "text", GigaWalkingTruth.Completion);
            build.Row("EndSession", "");
            build.Call("EndExecution");
            build.Call("Dispose");
            return new CourseScript(build.Rows, build.Steps, build.Calls, References(runIdentity));
        }

        // [Constraint] The references text the shipping locate prints for this course's own execution.
        internal static string References(string runIdentity)
        {
            return "run giga-runner-" + runIdentity + ", test giga-script-" + runIdentity + ", attempt giga-attempt-" + runIdentity;
        }

        private static string LoadPayRun
        {
            get { return Css("pay-run-row") + "[data-pay-run-id='" + GigaWalkingTruth.PayRun + "'] " + Css("load-pay-run"); }
        }

        private static string InQuickEntry(string selector)
        {
            return Css("quick-entry-form") + " " + selector;
        }

        private static string Css(string testId)
        {
            return "[data-testid='" + testId + "']";
        }

        private static string Read(CommandRun run)
        {
            return (run.Launch.RootExitEstablished ? Number(run.Launch.ExitCode) : "unknown") + " " + Said(run.Launch.NormalCompletion);
        }

        private static string Said(bool fact)
        {
            return fact ? "true" : "false";
        }

        private static string Number(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        // [Constraint] The transcript file, created new and shared for reading; every line is written and flushed at
        //   once, so an outer end keeps each fact established before it.
        private sealed class CourseRecord : IDisposable
        {
            private readonly StreamWriter _writer;

            internal CourseRecord(string path)
            {
                _writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read), new UTF8Encoding(false)) { AutoFlush = true };
            }

            internal void Add(string line)
            {
                _writer.WriteLine(line);
            }

            public void Dispose()
            {
                _writer.Dispose();
            }
        }

        private sealed class Builder
        {
            internal readonly List<string[]> Rows = new List<string[]>();
            internal readonly List<string> Steps = new List<string>();
            internal int Calls;

            internal void Make()
            {
                Steps.Add(StockRunnerCase.Step("make"));
                Calls++;
            }

            internal void Call(params string[] arguments)
            {
                Steps.Add(StockRunnerCase.Step("call", arguments));
                Calls++;
            }

            internal void Observe()
            {
                Steps.Add(StockRunnerCase.Step("observe"));
            }

            internal void Idle(int milliseconds)
            {
                Steps.Add(StockRunnerCase.Step("pause", Number(milliseconds)));
            }

            internal void Row(params string[] cells)
            {
                Rows.Add(cells);
                Call("ExecuteAuthoredRow", Page, Number(Rows.Count), Group, cells[0], string.Join("\t", cells, 1, cells.Length - 1));
            }
        }
    }

    // [Constraint] One authored course as both of its forms: the rows as written (each its command then its cells,
    //   Target first), the Slim steps that carry them, how many of those steps answer, and the references the
    //   shipping locate prints. Rows and Calls are what an assertion needs to index the recorded answers.
    internal sealed class CourseScript
    {
        internal CourseScript(List<string[]> rows, List<string> steps, int calls, string references)
        {
            Rows = rows;
            Steps = steps;
            Calls = calls;
            References = references;
        }

        internal List<string[]> Rows { get; }
        internal List<string> Steps { get; }
        internal int Calls { get; }
        internal string References { get; }
    }

    // [Constraint] Reads one retained course transcript and the reads beside it, by the grammar GigaWalkingCourse
    //   writes: one fact per line, its key then the rest of the line; a text fact is ChildText, a count or truth
    //   value is its plain token; "answer <index> <text>" and "observed-member <pid> <ticks> <image>" repeat. A
    //   missing key, a duplicate single-valued key or an answer out of index order throws, so a damaged transcript
    //   never reads as a fact. It decides nothing; the assertion owns every oracle.
    internal sealed class CourseTranscript
    {
        private readonly Dictionary<string, string> _facts = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly List<string> _answers = new List<string>();
        private readonly List<string> _memberImages = new List<string>();

        private CourseTranscript()
        {
        }

        // [Constraint] The course root holds the transcript; the three shipping reads are retained beside it and are
        //   empty text only when the course did not reach them.
        internal static CourseTranscript Read(string caseRoot)
        {
            var transcript = new CourseTranscript();
            transcript.CaseRoot = caseRoot;
            foreach (string line in File.ReadAllLines(Path.Combine(caseRoot, GigaWalkingCourse.Transcript)))
            {
                if (line.Length == 0) continue;
                int split = line.IndexOf(' ');
                string key = split < 0 ? line : line.Substring(0, split);
                string rest = split < 0 ? "" : line.Substring(split + 1);
                if (key == "answer")
                {
                    string[] parts = rest.Split(' ');
                    if (parts.Length != 2 || parts[0] != transcript._answers.Count.ToString(CultureInfo.InvariantCulture))
                        throw new InvalidDataException("the transcript's answers are not one per index in order: " + line);
                    transcript._answers.Add(ChildText.Decode(parts[1]));
                    continue;
                }
                if (key == "observed-member")
                {
                    string[] parts = rest.Split(' ');
                    if (parts.Length != 3) throw new InvalidDataException("not an observed member: " + line);
                    transcript._memberImages.Add(ChildText.Decode(parts[2]));
                    continue;
                }
                if (transcript._facts.ContainsKey(key)) throw new InvalidDataException("the transcript repeats the fact " + key);
                transcript._facts.Add(key, rest);
            }
            transcript.LocateText = Beside(caseRoot, GigaWalkingCourse.LocateRead);
            transcript.RowsText = Beside(caseRoot, GigaWalkingCourse.RowsRead);
            transcript.OverviewText = Beside(caseRoot, GigaWalkingCourse.OverviewRead);
            return transcript;
        }

        internal string CaseRoot { get; private set; }
        internal string LocateText { get; private set; }
        internal string RowsText { get; private set; }
        internal string OverviewText { get; private set; }
        internal List<string> Answers { get { return _answers; } }
        internal List<string> MemberImages { get { return _memberImages; } }

        // [Constraint] "complete" when the course recorded its own end, the faulted text when it recorded a primary
        //   failure, and null when it recorded no end at all, which is the outer-end case.
        internal string End
        {
            get
            {
                string rest;
                if (!_facts.TryGetValue("end", out rest)) return null;
                return rest == "complete" ? "complete" : ChildText.Decode(rest.Substring(rest.IndexOf(' ') + 1));
            }
        }

        // [Constraint] The one listed execution's identities, or null when the course recorded none.
        internal string[] Execution
        {
            get
            {
                string rest = Token("execution");
                return rest == "none" ? null : new[] { ChildText.Decode(rest.Split(' ')[0]), ChildText.Decode(rest.Split(' ')[1]) };
            }
        }

        internal string Text(string key)
        {
            return ChildText.Decode(Token(key));
        }

        internal string Token(string key)
        {
            string rest;
            if (!_facts.TryGetValue(key, out rest)) throw new KeyNotFoundException("the transcript has no fact " + key);
            return rest;
        }

        internal int Count(string key)
        {
            return int.Parse(Token(key), NumberStyles.None, CultureInfo.InvariantCulture);
        }

        internal bool Truth(string key)
        {
            string rest = Token(key);
            if (rest != "true" && rest != "false") throw new InvalidDataException("the transcript's " + key + " is not a truth value: " + rest);
            return rest == "true";
        }

        private static string Beside(string caseRoot, string name)
        {
            string path = Path.Combine(caseRoot, name);
            return File.Exists(path) ? File.ReadAllText(path, new UTF8Encoding(false)) : "";
        }
    }
}
