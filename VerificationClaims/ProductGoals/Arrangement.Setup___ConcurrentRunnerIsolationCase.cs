// ◆ Owns one deliberately shared-data-root campaign: several live stock-runner cases on that one root, their concurrent
//   start and join, and the public shared-root reads each runner's own result needs. The assertions own every oracle.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] One data root is shared by every runner of this case on purpose: it is the resource under proof.
    //   Each runner keeps its own StockRunnerCase root, its own TEMP and TMP, its own settings file, its own page and
    //   its own owned Job. Only MEGA_DATA_ROOT (RuntimeDeployment's data-root setting name) is replaced, in this
    //   case's own copy of that runner's CompleteEnvironment(); no process-wide environment is mutated and no
    //   StockRunnerCase default or body changes. The two-argument constructor additionally replaces
    //   MEGA_PUBLICATION_ROOT with one further shared short root, for a campaign that also needs one common
    //   destination namespace; the original single-argument constructor, used by this file's own two Facts, is
    //   unchanged and still gives every runner its own distinct publication root.
    // [Constraint] Provisioned here: the shared root and its .frames child only, exactly what one case provisions for
    //   its own root. The shared .catalog, .browser-profiles, .video-scratch and the dispatch and video exclusions stay
    //   the runtime's own fixed children of that root (DataRootLayout), never created or repaired here.
    // [Constraint] Lifetime: the shared root and every runner's case root and publication root are retained run-owned
    //   diagnostic evidence, including after failed setup or assertions; shared-data-root.txt in each case root locates
    //   the shared root. Removal belongs to the run owner after inspection, not to this case. The live resources this
    //   case owns are the runner threads: RunAll joins every one of them within its bounds before returning or
    //   throwing, and each runner's own Job owns its processes.
    internal sealed class ConcurrentRunnerIsolationCase
    {
        // [Constraint] Each runner's Slim child is bounded by StockRunnerCase's own Job bound, so a runner that has not
        //   returned within JoinBoundMs breached that bound; the further SecondJoinBoundMs only establishes whether the
        //   thread was joined at all. Either way the breach is reported, never absorbed.
        internal const int JoinBoundMs = 540000;
        internal const int SecondJoinBoundMs = 120000;

        // [Constraint] The operator recovery watch's bound: one exact recovery kicks the shared worker, which
        //   reconciles, seals and publishes one short execution of this shared root.
        internal const int RecoveryBoundMs = 300000;

        // [Constraint] The locate CLI pages at most --max-items 2 per call; this case's shared catalog holds at
        //   most `runners` entries (five or six here), so a clean traversal from the first key needs at most three
        //   pages. This bound is headroom for how many pages a finite catalog can structurally take, not a timing
        //   workaround, and it is never relaxed to paper over a stuck or malformed traversal.
        internal const int MaxLocatePages = 8;

        private const string DataRootSetting = "MEGA_DATA_ROOT";
        private const string PublicationRootSetting = "MEGA_PUBLICATION_ROOT";
        private readonly string _shared;
        private readonly string _sharedPublication;
        private readonly StockRunnerCase[] _runners;
        private readonly bool[] _run;

        // [Constraint] Builds exactly runners live cases, each a full StockRunnerCase deployment with its own pinned
        //   image verification, and points all of them at one fresh shared data root. A case that throws while being
        //   built leaves the cases already built as retained evidence and starts no process.
        internal ConcurrentRunnerIsolationCase(int runners) : this(runners, false)
        {
        }

        // [Constraint] sharedPublicationRoot true additionally provisions one further short-named root directly
        //   under the platform temp path (never under the shared data root or any runner's own case root) and
        //   replaces every included runner's own MEGA_PUBLICATION_ROOT with it, so every runner's own automatic
        //   worker and every runner's own read reach the one common destination. Explicit and opt-in: constructed
        //   only by a case that names its own topology choice; this file's own two existing Facts keep calling the
        //   one-argument constructor above and are unaffected.
        internal ConcurrentRunnerIsolationCase(int runners, bool sharedPublicationRoot)
        {
            if (runners < 2) throw new ArgumentOutOfRangeException(nameof(runners), "a shared-resource campaign needs at least two runners");
            _shared = Path.Combine(Path.GetTempPath(), "mega-cri-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(_shared, ".frames"));
            if (sharedPublicationRoot)
            {
                _sharedPublication = Path.Combine(Path.GetTempPath().TrimEnd('\\'), Guid.NewGuid().ToString("N").Substring(0, 8));
                Directory.CreateDirectory(_sharedPublication);
            }
            _runners = new StockRunnerCase[runners];
            _run = new bool[runners];
            for (int i = 0; i < runners; i++)
            {
                _runners[i] = new StockRunnerCase();
                File.WriteAllText(_runners[i].NewFile("shared-data-root.txt"), _shared + Environment.NewLine, new UTF8Encoding(false));
            }
        }

        internal string SharedDataRoot { get { return _shared; } }

        // [Constraint] Null unless the two-argument constructor was used.
        internal string SharedPublicationRoot { get { return _sharedPublication; } }

        // [Constraint] The shared root's own browser-profile parent, whose per-session children the live hosts create.
        internal string SharedBrowserProfiles { get { return Path.Combine(_shared, ".browser-profiles"); } }

        internal StockRunnerCase Runner(int index)
        {
            return _runners[index];
        }

        // [Constraint] This runner's complete child environment with the shared data root, and (when provisioned)
        //   the shared publication root, in place of its own. A fresh dictionary every call, so no runner and no
        //   later read shares one.
        private Dictionary<string, string> SharedEnvironment(int index)
        {
            Dictionary<string, string> environment = _runners[index].CompleteEnvironment();
            environment[DataRootSetting] = _shared;
            if (_sharedPublication != null) environment[PublicationRootSetting] = _sharedPublication;
            return environment;
        }

        // [Constraint] Starts the first concurrent runners' Slim children at once, each on its own dedicated thread
        //   with its own already built environment and script, and joins them all. A runner's own failure is carried
        //   in its outcome, so the join always completes and the assertion reads the primary error; an unjoined runner
        //   throws naming it. Each runner starts once: a second start would reuse roots a finished run owns.
        internal ConcurrentRun[] RunAll(int concurrent, Func<int, string[]> steps)
        {
            if (concurrent < 2 || concurrent > _runners.Length) throw new ArgumentOutOfRangeException(nameof(concurrent), "the concurrent group is two or more of this case's runners");
            var environments = new Dictionary<string, string>[concurrent];
            var scripts = new string[concurrent][];
            for (int i = 0; i < concurrent; i++)
            {
                Claim(i);
                environments[i] = SharedEnvironment(i);
                scripts[i] = steps(i);
            }
            var outcomes = new ConcurrentRun[concurrent];
            var threads = new Task[concurrent];
            for (int i = 0; i < concurrent; i++)
            {
                int index = i;
                threads[index] = Task.Factory.StartNew(() =>
                {
                    try { outcomes[index] = new ConcurrentRun(index, _runners[index].Run(environments[index], scripts[index]), null); }
                    catch (Exception failure) { outcomes[index] = new ConcurrentRun(index, null, failure); }
                }, TaskCreationOptions.LongRunning);
            }
            string unjoined = Join(threads);
            if (unjoined != null) throw new InvalidOperationException("the concurrent runners were not joined: " + unjoined);
            return outcomes;
        }

        // [Constraint] One further runner of this same case on this same shared root, started after an earlier group
        //   returned: the next test's own start on a root the campaign already used. It carries its own failure the
        //   same way.
        internal ConcurrentRun RunLater(int index, string[] steps)
        {
            Claim(index);
            Dictionary<string, string> environment = SharedEnvironment(index);
            try { return new ConcurrentRun(index, _runners[index].Run(environment, steps), null); }
            catch (Exception failure) { return new ConcurrentRun(index, null, failure); }
        }

        private void Claim(int index)
        {
            if (_run[index]) throw new InvalidOperationException("runner " + Number(index) + " already ran its own Slim child");
            _run[index] = true;
        }

        private static string Join(Task[] threads)
        {
            if (Task.WaitAll(threads, JoinBoundMs)) return null;
            Task.WaitAll(threads, SecondJoinBoundMs);
            var left = new List<string>();
            for (int i = 0; i < threads.Length; i++) if (!threads[i].IsCompleted) left.Add(i.ToString(CultureInfo.InvariantCulture));
            return left.Count == 0
                ? "every runner returned only after the " + Number(JoinBoundMs) + " ms join bound"
                : "runners " + string.Join(",", left) + " had not returned " + Number(JoinBoundMs + SecondJoinBoundMs) + " ms after the start";
        }

        // [Constraint] One shipping read or wait over the shared root, run from this runner's own case in that
        //   case's own owned Job, under this runner's own environment: its own publication root unless the
        //   two-argument constructor replaced it with the one shared publication root for every included runner.
        internal CommandRun Read(int index, params string[] arguments)
        {
            return _runners[index].Command(SharedEnvironment(index), arguments);
        }

        // [Constraint] The shipping offline locate of exactly one execution of the shared root, selected by the
        //   execution identity that runner's own fixture answered. At most two items are asked for per page, so a
        //   second matching item on the SAME page would be visible rather than hidden by the page size; the
        //   selector already filters to one execution id, so at most one page of the whole traversal may ever
        //   carry a match. A filtered page may come back empty with TraversalComplete false and a continuation --
        //   the catalog's own documented shape for "not reached yet", never read here as absence -- so every page
        //   is kept, not discarded, and the match (if any) is tracked across all of them, not just the last. This
        //   follows the ACTUAL returned continuation verbatim, repeating the same --execution/--max-items/
        //   --max-bytes on every call, never a forged or restarted one, until a page reports TraversalComplete
        //   true. A non-Page status, an abnormal launch, an incomplete page naming no continuation, or a
        //   continuation that failed to advance all fail closed immediately, as does exceeding MaxLocatePages;
        //   nothing here loops unboundedly, drops an earlier page's match, or is read as done without it.
        internal LocatedTraversal Locate(int index, string executionId)
        {
            var baseArguments = new List<string> { "--mega-review", "locate", "--execution", executionId, "--max-items", "2", "--max-bytes", "1048576" };
            var traversal = new LocatedTraversal();
            string[] arguments = baseArguments.ToArray();
            string priorContinuation = null;
            for (int fetched = 0; ; fetched++)
            {
                if (fetched >= MaxLocatePages)
                    throw new InvalidOperationException("locate did not complete within " + Number(MaxLocatePages) + " pages: " + traversal.Describe());
                SharedLocation page = new SharedLocation(Read(index, arguments));
                if (!page.Run.Launch.NormalCompletion || page.Run.Launch.ExitCode != 0 || page.Status != "Page")
                    throw new InvalidOperationException("locate did not return a clean Page: " + page.Describe());
                if (priorContinuation != null && page.Continuation == priorContinuation && page.TraversalComplete != "true")
                    throw new InvalidOperationException("locate's continuation did not advance: " + page.Describe());
                traversal.Add(page, executionId);
                if (page.TraversalComplete == "true") return traversal;
                if (page.TraversalComplete != "false" || string.IsNullOrEmpty(page.Continuation) || page.Continuation == "none")
                    throw new InvalidOperationException("an incomplete locate named no continuation to follow: " + page.Describe());
                priorContinuation = page.Continuation;
                var resumedArguments = new List<string>(baseArguments);
                resumedArguments.AddRange(priorContinuation.Split(' '));
                arguments = resumedArguments.ToArray();
            }
        }

        // [Constraint] The operator's exact recovery of one execution of the shared root, as a child of the
        //   recovery-watch Job root, so the kicked shared worker is a member of that one Job and is observed to its
        //   end. Nothing is ended here.
        internal WatchedRecovery Recover(int index, string executionId, string activationId)
        {
            return RecoveryWatchLaunch.Run(_runners[index].NewFile(""), SharedEnvironment(index), RecoveryBoundMs, "--mega-recover", executionId, activationId);
        }

        private static string Number(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }

    // [Constraint] One concurrently started runner as observed: its index and either the Slim run it returned or the
    //   failure it threw, never both and never neither.
    internal sealed class ConcurrentRun
    {
        internal ConcurrentRun(int index, SlimRun run, Exception failure) { Index = index; Run = run; Failure = failure; }
        internal int Index { get; }
        internal SlimRun Run { get; }
        internal Exception Failure { get; }

        internal string Describe()
        {
            return "runner " + Index.ToString(CultureInfo.InvariantCulture) + " " + (Failure != null ? "threw " + Failure : Run == null ? "neither returned nor threw" : Run.Describe());
        }
    }

    // [Constraint] One shipping locate of the shared root as printed: its status, traversal flag, item count and
    //   continuation, and the first listed item's binding, references and readiness. Absent or unparsed fields stay
    //   null or -1; nothing is inferred.
    // [Constraint] The producer of that text is Runs_RuntimeCommands ReviewText.Locate, written verbatim by
    //   OfflineReviewEntry's locate view with no enclosing prefix, so these anchors (including the two leading spaces
    //   of the references and readiness lines) are its lines at column 0. This reader is a second consumer of that
    //   printed grammar beside StockRunnerCase's own; if the view changes, both move together.
    internal sealed class SharedLocation
    {
        internal SharedLocation(CommandRun run)
        {
            Run = run;
            Items = -1;
            foreach (string line in run.Output.Split(new[] { "\r\n" }, StringSplitOptions.None))
            {
                if (Status == null && line.StartsWith("locate: ", StringComparison.Ordinal)) Status = line.Substring("locate: ".Length);
                else if (TraversalComplete == null && line.StartsWith("traversal complete: ", StringComparison.Ordinal)) TraversalComplete = line.Substring("traversal complete: ".Length);
                else if (Items < 0 && line.StartsWith("items: ", StringComparison.Ordinal)) Items = Count(line.Substring("items: ".Length));
                else if (Continuation == null && line.StartsWith("continuation: ", StringComparison.Ordinal)) Continuation = line.Substring("continuation: ".Length);
                else if (ExecutionId == null && line.StartsWith("execution ", StringComparison.Ordinal))
                {
                    string[] parts = line.Split(' ');
                    if (parts.Length == 3) { ExecutionId = parts[1]; ActivationId = parts[2]; }
                }
                else if (References == null && line.StartsWith("  references: ", StringComparison.Ordinal)) References = line.Substring("  references: ".Length);
                else if (Readiness == null && line.StartsWith("  readiness: ", StringComparison.Ordinal)) Readiness = line.Substring("  readiness: ".Length);
            }
        }

        internal CommandRun Run { get; }
        internal string Status { get; }
        internal string TraversalComplete { get; }
        internal int Items { get; }
        internal string Continuation { get; }
        internal string ExecutionId { get; }
        internal string ActivationId { get; }
        internal string References { get; }
        internal string Readiness { get; }

        internal string Describe()
        {
            return "locate " + Status + " traversal " + TraversalComplete + " items " + Items.ToString(CultureInfo.InvariantCulture) +
                " execution " + ExecutionId + " " + ActivationId + " references [" + References + "] readiness [" + Readiness + "] continuation [" + Continuation + "] " + Run.Describe();
        }

        private static int Count(string text)
        {
            int value;
            return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) ? value : -1;
        }
    }

    // [Constraint] One bounded locate traversal of exactly one execution of the shared root: every page actually
    //   fetched, in order, each kept as its own real SharedLocation with its own real command/launch evidence --
    //   never merged into one false aggregate PID or launch. The selector already filters to one execution id, so
    //   the match (if seen at all) must land on exactly one page; a second page also naming it is a duplicate, and
    //   a page naming a different execution id is a wrong-owner answer, both tracked and never silently accepted.
    internal sealed class LocatedTraversal
    {
        private readonly List<SharedLocation> _pages = new List<SharedLocation>();
        private SharedLocation _matched;
        private bool _duplicateMatch;
        private bool _wrongOwner;

        internal void Add(SharedLocation page, string executionId)
        {
            _pages.Add(page);
            if (page.Items == 1 && page.ExecutionId != null)
            {
                if (page.ExecutionId != executionId) _wrongOwner = true;
                else if (_matched != null) _duplicateMatch = true;
                else _matched = page;
            }
        }

        internal string ActivationId { get { return _matched == null ? null : _matched.ActivationId; } }
        internal string References { get { return _matched == null ? null : _matched.References; } }
        internal string Readiness { get { return _matched == null ? null : _matched.Readiness; } }

        // [Constraint] The completed-traversal predicate: completion is read from the whole bounded traversal,
        //   never from one page in isolation, so a match found on an earlier page is never lost to a later one
        //   and no completed page is synthesized by changing another's fields. True only when: every fetched
        //   page was already a clean Page on a normal launch (Locate's own loop never adds anything else); no
        //   duplicate or wrong-owner match was seen across the whole traversal; exactly one page carried the
        //   match, with a non-empty activation id and non-null references; and the last fetched page actually
        //   reported TraversalComplete true.
        internal bool CompletedTraversal(string executionId)
        {
            if (_pages.Count == 0 || _wrongOwner || _duplicateMatch) return false;
            if (_pages[_pages.Count - 1].TraversalComplete != "true") return false;
            return _matched != null && _matched.ExecutionId == executionId && !string.IsNullOrEmpty(_matched.ActivationId) && _matched.References != null;
        }

        internal string Describe()
        {
            var text = new StringBuilder();
            text.Append(_pages.Count.ToString(CultureInfo.InvariantCulture)).Append(" page(s)");
            if (_wrongOwner) text.Append(" [wrong-owner match seen]");
            if (_duplicateMatch) text.Append(" [duplicate match across pages]");
            for (int i = 0; i < _pages.Count; i++) text.Append(" | p").Append(i.ToString(CultureInfo.InvariantCulture)).Append(": ").Append(_pages[i].Describe());
            return text.ToString();
        }
    }

    // [Constraint] One execution's recorded command progress, read from its own shipping rows view: how many commands
    //   it printed, whether each reached stage Completed, and the two UTC instants its own recorded brackets establish.
    //   StartedBy is the first command's started UtcAfter, so that command had certainly begun by then; LastBegunAt is
    //   the last command's started UtcBefore, so that command had certainly not begun before then. Between them this
    //   execution was certainly inside its own command sequence.
    // [Constraint] A started time counts only as a valid UTC interval in SharedPrimitives ObservedOrder's own sense:
    //   Observed disposition and UtcBefore not after UtcAfter. Shape plays no part there and none is required here, so
    //   nothing depends on the brackets being degenerate Points. ObservedOrder's tick branch cannot apply to these
    //   observations at all — they carry SourceKnown false under a per-host clock domain — so no raw cross-domain tick
    //   is ever read as an occurrence time; only the recorded UTC brackets are used.
    internal sealed class ProgressWindow
    {
        private const string Started = "started";

        private ProgressWindow(int commands, bool stagesCompleted, bool startsValidIntervals, bool established, DateTimeOffset startedBy, DateTimeOffset lastBegunAt)
        {
            Commands = commands; StagesCompleted = stagesCompleted; StartsValidIntervals = startsValidIntervals;
            Established = established; StartedBy = startedBy; LastBegunAt = lastBegunAt;
        }

        internal int Commands { get; }
        internal bool StagesCompleted { get; }

        // [Constraint] true only when every printed command carried a started time that is a valid Observed UTC
        //   interval — Observed, and both instants parsed with UtcBefore not after UtcAfter.
        internal bool StartsValidIntervals { get; }

        // [Constraint] true only when at least two commands were printed, every started time was a valid Observed
        //   interval, and this window's own two anchors parsed; otherwise StartedBy and LastBegunAt mean nothing.
        internal bool Established { get; }
        internal DateTimeOffset StartedBy { get; }
        internal DateTimeOffset LastBegunAt { get; }

        internal static ProgressWindow Of(CommandRun rows)
        {
            List<TimelineCommand> commands = TimelineText.Commands(rows.Output);
            commands.Sort((left, right) => left.Sequence.CompareTo(right.Sequence));
            bool stages = commands.Count > 0 && commands.All(command => command.Stage == "Completed");
            bool valid = commands.Count > 0 && commands.All(command => ValidObservedInterval(command));
            if (commands.Count < 2 || !valid) return new ProgressWindow(commands.Count, stages, valid, false, default(DateTimeOffset), default(DateTimeOffset));
            DateTimeOffset? after = Instant(commands[0], 6);
            DateTimeOffset? before = Instant(commands[commands.Count - 1], 5);
            if (!after.HasValue || !before.HasValue) return new ProgressWindow(commands.Count, stages, valid, false, default(DateTimeOffset), default(DateTimeOffset));
            return new ProgressWindow(commands.Count, stages, valid, true, after.Value, before.Value);
        }

        internal string Describe()
        {
            return "commands " + Commands.ToString(CultureInfo.InvariantCulture) + " stages-completed " + StagesCompleted +
                " starts-valid-observed-intervals " + StartsValidIntervals +
                " established " + Established + " started-by " + StartedBy.UtcDateTime.ToString("O", CultureInfo.InvariantCulture) +
                " last-begun-at " + LastBegunAt.UtcDateTime.ToString("O", CultureInfo.InvariantCulture);
        }

        // [Constraint] ObservedOrder's own validity rule for a UTC interval, applied to this command's started time:
        //   an Observed disposition and UtcBefore not after UtcAfter. A bracket that is not a valid interval
        //   establishes no instant, so neither anchor may be read from it.
        private static bool ValidObservedInterval(TimelineCommand command)
        {
            TimelineNode started = command.Fact[Started];
            if (started.Kind != "time" || started.TimeFields[4] != "Observed") return false;
            DateTimeOffset? before = Instant(command, 5), after = Instant(command, 6);
            return before.HasValue && after.HasValue && before.Value <= after.Value;
        }

        // [Constraint] ObservationTimeText's printed field order: UtcBefore is field 5 and UtcAfter field 6, each in
        //   that formatter's round-trip text with its own written offset.
        private static DateTimeOffset? Instant(TimelineCommand command, int field)
        {
            DateTimeOffset value;
            return DateTimeOffset.TryParseExact(command.Fact[Started].TimeFields[field], "yyyy-MM-ddTHH:mm:ss.fffffffzzz",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out value) ? value : (DateTimeOffset?)null;
        }
    }
}
