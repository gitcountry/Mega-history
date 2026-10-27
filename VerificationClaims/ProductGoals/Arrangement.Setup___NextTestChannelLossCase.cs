// ◆ Owns one U06 channel-loss case: its real stock-runner roots, the case-local client budgets, the own stale
//   history candidate the neutral oplock holds, and the exact identities and conservative brackets the assertion
//   reads. It injects no process kill and implements no product outcome.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.Tests.TestFacilities.Controls_FileOplocks;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] The injected fault is always a real channel end of the authenticated runner channel, reached only
    //   through the shipping fixture's own offered course: never a process kill, never a substituted transport, never
    //   a direct test call to ObserveBoundary, and never a fabricated grant or principal. This case starts the real
    //   stock runner, the real shipping Mega Entry and the real private host; besides its own roots it owns only one
    //   neutral file hold on an empty temporary candidate it created itself.
    // [Constraint] This case reaches the record exactly as a native product test may: through the shipping runtime
    //   command's offline review views in their own child processes. It composes no box, so it holds no write
    //   authority, derives no binding of its own and seeds no epoch, activation, history or terminal; every identity
    //   it uses is one the real product published and this case then located.
    // [Constraint] Lifetime: every process lives and ends inside a StockRunnerCase Job launch. The case root and its
    //   publication root stay as run-owned diagnostic evidence, including after failed setup or assertions; removal
    //   belongs to the run owner after inspection, never to case teardown.
    internal sealed class NextTestChannelLossCase
    {
        internal const string RunnerLabel = "u06-loss-runner";
        internal const string EndTest = "u06-end-test";
        internal const string EndAttempt = "u06-end-attempt";
        internal const string EndInvocation = "u06-end-invocation";

        // [Constraint] The successor attempted while the subject is still unsettled, so its refusal is the runtime's
        //   own offered PredecessorUnsettled answer and not a client budget ending. It is a distinct invocation, so it
        //   can never be mistaken for a retry of the subject.
        internal const string EndRefusedTest = "u06-end-refused-test";
        internal const string EndRefusedAttempt = "u06-end-refused-attempt";
        internal const string EndRefusedInvocation = "u06-end-refused-invocation";

        // [Constraint] The healthy successor attempted only after the subject settled safely.
        internal const string EndSuccessorTest = "u06-end-successor-test";
        internal const string EndSuccessorAttempt = "u06-end-successor-attempt";
        internal const string EndSuccessorInvocation = "u06-end-successor-invocation";

        // [Constraint] The unchanged host exchange budget this case must stay inside, and the case-local client
        //   budget. 10000 ms is a valid existing positive decimal fixture input, not a new or longer product
        //   deadline; the host's own 30000 ms request cut and the execution deadline are never restamped.
        internal const string ClientBudgetMs = "10000";
        internal const int ServerExchangeBoundMs = 30000;

        // [Constraint] The activation (S1) identities. The bootstrap and the subject deliberately share ONE
        //   invocation, because the bootstrap exists only to make that invocation's own authority.epoch durable
        //   without an accepted execution; the refused and healthy successors are distinct invocations.
        internal const string ActivationInvocation = "u06-s1-invocation";
        internal const string ActivationBootstrapTest = "u06-s1-bootstrap-test";
        internal const string ActivationBootstrapAttempt = "u06-s1-bootstrap-attempt";
        internal const string ActivationTest = "u06-s1-test";
        internal const string ActivationAttempt = "u06-s1-attempt";
        internal const string ActivationRefusedTest = "u06-s1-refused-test";
        internal const string ActivationRefusedAttempt = "u06-s1-refused-attempt";
        internal const string ActivationRefusedInvocation = "u06-s1-refused-invocation";
        internal const string ActivationSuccessorTest = "u06-s1-successor-test";
        internal const string ActivationSuccessorAttempt = "u06-s1-successor-attempt";
        internal const string ActivationSuccessorInvocation = "u06-s1-successor-invocation";

        // [Constraint] REQ-021's shortest accepted whole-execution override, in seconds. The runtime judges this
        //   range, so it is the smallest public value whose deadline can lapse while ResolvePolicy is held.
        internal const string ShortestExecutionSeconds = "20";
        // [Constraint] The same value the override text carries, so the hold below and the request can never drift.

        private readonly StockRunnerCase _live;
        private readonly List<string> _ownership = new List<string>();
        private int _runs;

        internal NextTestChannelLossCase()
        {
            _live = new StockRunnerCase();
        }

        internal string DataRoot { get { return _live.DataRoot; } }
        internal string Page { get { return _live.Page; } }

        // [Constraint] The report of the Slim run this case started, named by the same run numbering the underlying
        //   case advances for every Slim run and every review command. This case is that case's only caller, so the
        //   mirrored number is exact, and StartSlim refuses to proceed if the expected report already exists.
        internal string SlimReportPath { get; private set; }

        // [Constraint] Every hold and temporary file this case ATTEMPTED, appended before the attempt, so a refused,
        //   late or unknown outcome is still reconciled by the body's cleanup and still reported.
        internal IList<string> AttemptedOwnership { get { return _ownership; } }

        // [Constraint] The complete child environment with ONLY the case-local client budgets lowered. The host
        //   exchange budget, the worker, operator and retire budgets, the roots, the runtime image and the pinned
        //   browser stay the stock ones; this mutates neither the test host's environment nor a caller's dictionary.
        internal Dictionary<string, string> ClientBudgets()
        {
            Dictionary<string, string> environment = _live.CompleteEnvironment();
            environment["MEGA_FIXTURE_ACTIVATE_TIMEOUT_MS"] = ClientBudgetMs;
            environment["MEGA_FIXTURE_RELEASE_TIMEOUT_MS"] = ClientBudgetMs;
            return environment;
        }

        internal Task<SlimRun> StartSlim(IDictionary<string, string> environment, params string[] steps)
        {
            SlimReportPath = _live.NewFile("slim-report-" + (++_runs).ToString(CultureInfo.InvariantCulture) + ".txt");
            if (File.Exists(SlimReportPath)) throw new InvalidOperationException("the expected run report already exists: " + SlimReportPath);
            return Task.Run(() => _live.Run(environment, steps));
        }

        // [Constraint] The shipping offline locate, in its own child process, over this case's own data root.
        internal Located Locate()
        {
            _runs++;
            return _live.Locate();
        }

        // [Constraint] One shipping offline review view in its own child process. Its normal completion and exit are
        //   the caller's to require; this never turns a refused or partial read into data.
        internal CommandRun Review(params string[] arguments)
        {
            _runs++;
            return _live.Command(arguments);
        }

        // [Constraint] The one located execution carrying exactly these caller labels, as the shipping locate view
        //   named it. Nothing is derived, folded or digested here: the identity comes from the product.
        internal LocatedExecution Located(Located located, string test, string attempt)
        {
            if (!located.Run.Launch.NormalCompletion || located.Run.Launch.ExitCode != 0)
                throw new InvalidDataException("the public locate did not complete normally: " + located.Run.Launch.Describe() + " " + located.Run.Output);
            LocatedExecution found = located.ByReferences("run " + RunnerLabel + ", test " + test + ", attempt " + attempt);
            if (found == null)
                throw new InvalidDataException("the public locate named no execution for test " + test + " attempt " + attempt + ": " + located.Run.Output);
            return found;
        }

        // [Constraint] The published history folder of an execution the product named, discovered rather than
        //   reconstructed: its own directory must name that execution ignoring ASCII letter case, and exactly one
        //   must match.
        internal string PublishedHistoryFolder(string executionId)
        {
            var matches = new List<string>();
            foreach (string folder in Directory.GetDirectories(_live.DataRoot, "history", SearchOption.AllDirectories))
            {
                if (string.Equals(Path.GetFileName(Path.GetDirectoryName(folder)), executionId, StringComparison.OrdinalIgnoreCase)) matches.Add(folder);
            }
            if (matches.Count != 1)
                throw new InvalidOperationException(matches.Count.ToString(CultureInfo.InvariantCulture) + " history folders name execution " + executionId + " under " + _live.DataRoot);
            return matches[0];
        }

        // [Constraint] Creates ONLY this case's own empty stale head.tmp candidate: the unpublished temporary the
        //   store's own FileMode.Create explicitly overwrites. The already published head and log must exist, so the
        //   hold lands on an ENDING publication and not on genesis, and they are never altered, removed or read for
        //   content: no committed byte of history is touched. An existing head.tmp means a publication may be in
        //   flight and refuses the arrangement rather than racing it.
        internal string OwnStaleHeadCandidate(string historyFolder)
        {
            if (!File.Exists(Path.Combine(historyFolder, "head")) || !File.Exists(Path.Combine(historyFolder, "log")))
                throw new InvalidOperationException("no published head and log exist yet in " + historyFolder + ", so a held head temporary would not be an ending publication");
            string candidate = Path.Combine(historyFolder, "head.tmp");
            if (File.Exists(candidate))
                throw new InvalidOperationException("a head temporary already exists, so a publication may be in flight: " + candidate);
            _ownership.Add("stale-candidate-attempted " + candidate);
            using (new FileStream(candidate, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
            _ownership.Add("stale-candidate-created " + candidate);
            return candidate;
        }

        // [Constraint] Arms the existing unmodified neutral facility on a file this case owns. The attempt is
        //   recorded before the native request, so a refused or late grant is still reconciled and reported. The
        //   facility's WaitBreak is generic competing-open notification: it names no pid, no caller and no product
        //   callback, and this case never claims that it does.
        internal FileOpenOplock ArmHold(string path)
        {
            _ownership.Add("hold-attempted " + path);
            FileOpenOplock hold = FileOpenOplock.Open(path);
            _ownership.Add("hold-armed " + path);
            return hold;
        }

        // [Constraint] This case's own Slim report, read while the child still holds it open, exactly as the case
        //   reads a child's other shared outputs. Empty before the child creates it.
        internal string[] ReportLines()
        {
            if (SlimReportPath == null || !File.Exists(SlimReportPath)) return new string[0];
            using (var stream = new FileStream(SlimReportPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream))
                return reader.ReadToEnd().Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
        }

        // [Constraint] A bounded rendezvous opportunity on the child's own flushed report. Reaching a line is never
        //   evidence that a product stage, a loss or a store call occurred: the proof is always the actual oplock
        //   break and the actual answers. A bound that passes is a setup failure carrying every line seen.
        internal string[] AwaitReport(Func<string[], bool> reached, TimeSpan bound, string what)
        {
            var waited = Stopwatch.StartNew();
            while (true)
            {
                string[] lines = ReportLines();
                if (reached(lines)) return lines;
                if (waited.Elapsed >= bound)
                    throw new TimeoutException("the child report did not reach " + what + " within " + bound + "; lines so far: " + string.Join(" | ", lines));
                Thread.Sleep(25);
            }
        }

        // [Constraint] True once the child has reported an answer for a call it had already announced on that exact
        //   instance and method, so the parent waits for the real returned course and never for a delay.
        internal static bool Answered(string[] lines, string instance, string method)
        {
            int call = Array.IndexOf(lines, "next-call " + ChildText.Encode(instance) + " " + ChildText.Encode(method));
            if (call < 0) return false;
            for (int at = call + 1; at < lines.Length; at++)
                if (lines[at].StartsWith("answer ", StringComparison.Ordinal)) return true;
            return false;
        }

        // [Constraint] The exact runner identity the child reported before any exchange: its pid and creation UTC
        //   ticks. Both must be present before any liveness claim; a reused pid is excluded by the birth.
        internal static bool TryRunner(string[] lines, out int pid, out long birth)
        {
            pid = 0;
            birth = 0;
            foreach (string line in lines)
            {
                if (!line.StartsWith("runner ", StringComparison.Ordinal)) continue;
                string[] parts = line.Split(' ');
                if (parts.Length != 3) return false;
                return int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out pid)
                    && long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out birth)
                    && pid > 0 && birth > 0;
            }
            return false;
        }

        // [Constraint] Observes whether exactly this pid and birth is live now, through a handle whose creation time
        //   is read again so a reused pid is never mistaken for the subject. "live" and "exited" are established
        //   answers; every other answer is unknown and is never read as either. This is a WHILE-ALIVE reading only:
        //   once the process is gone the pid cannot be opened at all and the honest answer is unknown, so an ordinary
        //   exit must come from the owning process's own exit receipt and never from a later lookup here.
        internal static string ObserveExact(int pid, long birth)
        {
            IntPtr process = SlimSteps.OpenProcess(QueryLimited | Synchronize, false, pid);
            if (process == IntPtr.Zero) return "unknown-no-handle";
            try
            {
                if (SlimSteps.CreatedTicks(process) != birth) return "reused";
                uint state = SlimSteps.WaitForSingleObject(process, 0);
                if (state == WaitTimeout) return "live";
                return state == 0 ? "exited" : "unknown-state";
            }
            finally
            {
                SlimSteps.CloseHandle(process);
            }
        }

        // [Constraint] This parent's own conservative UTC bracket around one act it performed: SourceKnown false and
        //   an empty clock domain, so the shipping ObservedOrder can only use the UTC interval and no raw tick of
        //   this process's clock domain is ever compared with the host's. Precision is the one tick ObservationTime
        //   requires at least; the bracket interval itself carries the real uncertainty.
        internal static ObservationTime Bracket(DateTimeOffset before, DateTimeOffset after)
        {
            return new ObservationTime("", false, 0, 0, Disposition.Observed, before, after, TimeShape.Interval, TimeSpan.FromTicks(1));
        }

        internal static string Make(string instance) { return StockRunnerCase.Step("make-as", instance); }

        internal static string Call(string instance, params string[] fields)
        {
            return StockRunnerCase.Step("call-as", new[] { instance }.Concat(fields).ToArray());
        }

        // [Constraint] The eight pinned Begin fields in their exact order, with this case's own invocation, runner
        //   and test labels; nothing is omitted, reordered or defaulted.
        internal static string Begin(string instance, string attempt, string invocation, string test)
        {
            return Call(instance, "BeginExecution", attempt, "", invocation, RunnerLabel, test, "", "", "");
        }

        // [Constraint] A bounded opportunity for the child to idle while the parent arms or observes. It is never
        //   evidence: if the parent has not armed before the child's next call, no break arrives and the case fails
        //   its setup rather than passing on a delay.
        internal static string Pause(int milliseconds)
        {
            return StockRunnerCase.Step("pause", milliseconds.ToString(CultureInfo.InvariantCulture));
        }

        // [Constraint] Keeps the bootstrap hold in place strictly longer than the whole-execution duration the
        //   override requested, so the deadline course certainly begins while ResolvePolicy is still blocked. It is
        //   a bounded wait and never evidence by itself: the proof is the actual break and the runtime's own Failed
        //   answer, and a wait that is too short simply fails the assertion instead of passing.
        internal static void WaitPastExecutionDuration()
        {
            Thread.Sleep(TimeSpan.FromSeconds(ShortestExecutionSecondsValue + 5));
        }

        private const int ShortestExecutionSecondsValue = 20;

        // [Constraint] The same eight pinned Begin fields plus the public whole-execution duration override in
        //   seconds, which the fixture parses and the runtime judges. Nothing else differs from Begin.
        internal static string BeginWithDuration(string instance, string attempt, string invocation, string test, string seconds)
        {
            return Call(instance, "BeginExecutionWithDuration", attempt, "", invocation, RunnerLabel, test, "", "", "", seconds);
        }

        // [Constraint] The complete stock child environment with its DEFAULT client budgets, used by the bootstrap
        //   run: its activation budget must outlast the held ResolvePolicy so the runtime, not the client, decides
        //   the outcome. Nothing is lowered here.
        internal Dictionary<string, string> StockBudgets()
        {
            return _live.CompleteEnvironment();
        }

        // [Constraint] The evidence-settings file this case already owns and wrote. Holding it is the calibrated
        //   third-mode hold: FileMode.Open/FileAccess.Read/FileShare.Read/4096/FileOptions.SequentialScan, which
        //   ResolvePolicy is the single production reader of.
        internal string SettingsFile { get { return _live.SettingsFile; } }

        // [Constraint] The ONE authority.epoch an abandoned admission actually left under this case's own data
        //   root, discovered rather than derived: exactly one must exist, and the execution directory it sits in is
        //   the identity the product itself created. No digest rule is reimplemented here.
        internal string DiscoveredEpochFile(out string executionDirectory)
        {
            string[] found = Directory.GetFiles(_live.DataRoot, "authority.epoch", SearchOption.AllDirectories);
            if (found.Length != 1)
                throw new InvalidOperationException(found.Length.ToString(CultureInfo.InvariantCulture) + " authority.epoch records exist under " + _live.DataRoot + "; the bootstrap must leave exactly one");
            executionDirectory = Path.GetFileName(Path.GetDirectoryName(found[0]));
            if (string.IsNullOrEmpty(executionDirectory))
                throw new InvalidOperationException("the discovered epoch has no execution directory: " + found[0]);
            return found[0];
        }

        // [Constraint] No accepted execution exists for that identity: the store creates the history folder only
        //   when it publishes, so its absence is the durable statement that nothing was accepted. Any history
        //   folder at all under this root refuses, so a later publication can never be mistaken for none.
        internal void RequireNoPublishedHistory(string executionDirectory)
        {
            string[] folders = Directory.GetDirectories(_live.DataRoot, "history", SearchOption.AllDirectories);
            if (folders.Length != 0)
                throw new InvalidOperationException(folders.Length.ToString(CultureInfo.InvariantCulture)
                    + " history folders exist under " + _live.DataRoot + " after the bootstrap; the first found is " + folders[0]
                    + ", so an execution was accepted and this is not an abandoned admission");
            if (!Directory.Exists(Path.Combine(_live.DataRoot, executionDirectory)))
                throw new InvalidOperationException("the bootstrap left no execution directory " + executionDirectory);
        }

        private const uint QueryLimited = 0x1000;
        private const uint Synchronize = 0x100000;
        private const uint WaitTimeout = 258;
    }
}
