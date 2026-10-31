//◆ Retains independent GIGA script truth while current shipping observation remains owed.
//◆ Best-known arts: independent business oracle; external-runner isolation.
//◇ Minimal sufficiency: The driver carries observations, never expected business verdicts.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Mega.Tests.ProductGoals
{
    //◆ The driver never reads GIGA oracle truth or judges expected business results; its shipping observer is owed.
    //◆ Use explicit complete child environment; every process stays inside nested owned Jobs.
    //◆ Keep diagnostic roots; GIGA200s/1MiB outer limit below the420s inner bound makes incomplete transcript
    //◆ inconclusive.
    internal static class GigaWalkingCourse
    {
        internal const string Schema = "mega-giga-walking-course/v1";
        internal const string Transcript = "giga-walking-course.txt";
        internal const string LocateRead = "giga-course-locate.txt";
        internal const string RowsRead = "giga-course-rows.txt";
        internal const string OverviewRead = "giga-course-overview.txt";
        internal const string Page = "GigaWalkingGreen";
        internal const string Group = "Walking";

        //◆ This course's one own exit signal, distinct from FixtureEntryChild's Completed/Usage/Faulted:
        //◆  NotEstablished when the arrangement, the Slim transport, the owned child's exit, the actual owned cleanup
        //◆  or the recorded observation set was not established. There is deliberately no signal for an expected
        //◆  business outcome: this exit certifies driver and envelope completion only, never the course's verdict.
        internal const int NotEstablished = 7;

        private const int SessionBoundMs = 45000;
        private const int RowBoundMs = 8000;

        //◆ Acknowledgement/debounce readiness is visible only as a disabled attribute outside Mega vocabulary.
        //◆ These fixed idles are timing assumptions, never supported wait-until-interactive or independent evidence.
        //◆ An insufficient idle must fail the independent post-run business oracle; do not extend vocabulary for the
        //◆ fixture.
        private const int AcknowledgementIdleMs = 1500;
        private const int DraftIdleMs = 1500;
        private static readonly Regex RunIdentity = new Regex("^[A-Za-z0-9_-]{1,40}$", RegexOptions.CultureInvariant);

        //◆ Drives one course and answers its exit signal. The two arguments are GIGA's own: the per-run
        //◆  application URI and the proving run identity. Preconditions are validated here; every observation is
        //◆  recorded, line by line and flushed, so a course ended from outside keeps what it had already established.
        internal static int Run(string applicationUri, string runIdentity)
        { throw new System.NotImplementedException(); }

        //◆ One recording command actually ran to its own normal completion; a command the course never
        //◆  reached is not completed, so an unreached read never counts as a recorded observation.
        private static bool Completed(CommandRun run)
        {
            return run != null && run.Launch.NormalCompletion && run.Launch.ExitCode == 0;
        }

        //◆ The compact echo of the two end answers this course recorded, each verbatim and unclassified,
        //◆  so GIGA's captured output carries what was observed without this file judging it.
        private static string Summary(SlimRun run, int rows)
        {
            if (run.Answers.Length < rows + 4) return "unreached (" + Number(run.Answers.Length) + " recorded answers)";
            return run.Answers[rows + 2].Split('\r', '\n')[0] + " | retirement answer " + run.Answers[rows + 3];
        }

        //◆ Precondition: GIGA's two arguments are this course's own application. The run identity is
        //◆  GIGA's own pattern, and the URI is exactly the walking-green application URI its launcher builds for this
        //◆  identity, so a changed profile mapping or delay refuses here instead of driving a path this truth was not
        //◆  transcribed from. null when both are accepted.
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

        //◆ The query GIGA's launcher builds for walking-green and this proving run: its mapped runtime
        //◆  profile, the run identity it was given and that mapping's own zero ready delay, in that order.
        internal static string ApplicationQuery(string runIdentity)
        {
            return "?profile=" + GigaWalkingTruth.RuntimeProfile + "&runIdentity=" + runIdentity + "&readyDelayMs=0";
        }

        //◆ Transcribe pinned wiki order/expected values:28business rows plus11arrangement rows, total39.
        //◆ Drop only HSAC css= prefix; use text for non-control wiki value checks.
        //◆ Viewport follows open session; real visible commit conditions precede dependent rows; EndSession owns
        //◆ teardown.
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

        //◆ The references text the shipping locate prints for this course's own execution.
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

        //◆ The transcript file, created new and shared for reading; every line is written and flushed at
        //◆  once, so an outer end keeps each fact established before it.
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

    //◆ One authored course as both of its forms: the rows as written (each its command then its cells,
    //◆  Target first), the Slim steps that carry them, how many of those steps answer, and the references the
    //◆  shipping locate prints. Rows and Calls are what an assertion needs to index the recorded answers.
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

    //◆ Reads one retained course transcript and the reads beside it, by the grammar GigaWalkingCourse
    //◆  writes: one fact per line, its key then the rest of the line; a text fact is ChildText, a count or truth
    //◆  value is its plain token; "answer <index> <text>" and "observed-member <pid> <ticks> <image>" repeat. A
    //◆  missing key, a duplicate single-valued key or an answer out of index order throws, so a damaged transcript
    //◆  never reads as a fact. It decides nothing; the assertion owns every oracle.
    internal sealed class CourseTranscript
    {
        private readonly Dictionary<string, string> _facts = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly List<string> _answers = new List<string>();
        private readonly List<string> _memberImages = new List<string>();

        private CourseTranscript()
        {
        }

        //◆ The course root holds the transcript; the three shipping reads are retained beside it and are
        //◆  empty text only when the course did not reach them.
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

        //◆ "complete" when the course recorded its own end, the faulted text when it recorded a primary
        //◆  failure, and null when it recorded no end at all, which is the outer-end case.
        internal string End
        {
            get
            {
                string rest;
                if (!_facts.TryGetValue("end", out rest)) return null;
                return rest == "complete" ? "complete" : ChildText.Decode(rest.Substring(rest.IndexOf(' ') + 1));
            }
        }

        //◆ The one listed execution's identities, or null when the course recorded none.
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
