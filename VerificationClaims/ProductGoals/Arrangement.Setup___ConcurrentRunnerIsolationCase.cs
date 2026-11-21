//◆ Scope: Owns isolated real runners, explicitly shared roots, concurrent joins and private-stage last use.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace Mega.Tests.ProductGoals
{
    //◆ Duty:
    //◆   Actor:      Concurrent runner arrangement.
    //◆   Do:         Give each runner its own TEMP and Job, and its own stage and policy when built by OwnStages.
    //◆               Other runners deploy from the shared default stage. Share only explicitly chosen data and
    //◆               publication roots. Provision the root and .frames, leaving runtime children product-owned.
    //◆               Retain diagnostic roots and join every runner thread before leaving.
    internal sealed class ConcurrentRunnerIsolationCase
    {
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use the second join only to establish whether the runner thread eventually joined.
        //◇   Because:    The initial Slim containment breach still fails the case.
        internal const int JoinBoundMs = 540000;
        internal const int SecondJoinBoundMs = 120000;

        //◆ Scope:
        //◆   Covers:     One case-owned recovery watch bound for the operator kick and shared worker.
        //◆   Excludes:   A product recovery deadline.
        internal const int RecoveryBoundMs = 300000;


        private const string DataRootSetting = "MEGA_DATA_ROOT";
        private const string PublicationRootSetting = "MEGA_PUBLICATION_ROOT";
        private readonly string _shared;
        private readonly string _sharedPublication;
        private readonly StockRunnerCase[] _runners;
        private readonly bool[] _run;

        internal ConcurrentRunnerIsolationCase(int runners) : this(runners, false)
        {
        }

        internal ConcurrentRunnerIsolationCase(int runners, bool sharedPublicationRoot)
            : this(runners, sharedPublicationRoot, false)
        {
        }

        //◆ Invariant:    Shared publication is opt-in. Provision a separate short TEMP root and give it to every
        //◆               participating runner's reads and worker. It is outside shared data and individual case roots.
        private ConcurrentRunnerIsolationCase(int runners, bool sharedPublicationRoot, bool ownStages)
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
                _runners[i] = ownStages ? StockRunnerCase.OwnStage() : new StockRunnerCase();
                File.WriteAllText(_runners[i].NewFile("shared-data-root.txt"), _shared + Environment.NewLine, new UTF8Encoding(false));
            }
        }

        //◆ Precondition:
        //◆   Requires:   Own every runner's stage before writing its SettingsFile.
        //◆   By:         Use OwnStages for a policy-editing cohort.
        internal static ConcurrentRunnerIsolationCase OwnStages(int runners, bool sharedPublicationRoot)
        {
            return new ConcurrentRunnerIsolationCase(runners, sharedPublicationRoot, true);
        }

        internal string SharedDataRoot { get { return _shared; } }

        internal string SharedPublicationRoot { get { return _sharedPublication; } }

        internal string SharedBrowserProfiles { get { return Path.Combine(_shared, ".browser-profiles"); } }

        internal StockRunnerCase Runner(int index)
        {
            return _runners[index];
        }

        //◆ Precondition: Every runner and observer has joined and the last per-runner review read has finished.
        internal void RemovePrivateStages()
        {
            foreach (StockRunnerCase runner in _runners) runner.RemovePrivateStage();
        }

        //◆ Invariant:    Copy each selected child environment and replace only the explicitly shared roots. Each call
        //◆               returns a fresh dictionary.
        private Dictionary<string, string> SharedEnvironment(int index)
        {
            Dictionary<string, string> environment = _runners[index].CompleteEnvironment();
            environment[DataRootSetting] = _shared;
            if (_sharedPublication != null) environment[PublicationRootSetting] = _sharedPublication;
            return environment;
        }

        //◆ Duty:
        //◆   Actor:      Concurrent runner arrangement.
        //◆   Do:         Start each built runner once on its own thread with its selected script and environment. Keep
        //◆               its own primary outcome and report any unjoined thread.
        //◆ Invariant:    Every script is built before any runner starts or publishes its report.
        internal ConcurrentRun[] RunAll(int concurrent, Func<int, string[]> steps, Action<int, string> reportReady = null)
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
                    try { outcomes[index] = new ConcurrentRun(index, _runners[index].Run(environments[index], reportReady == null ? (Action<string>)null : path => reportReady(index, path), scripts[index]), null); }
                    catch (Exception failure) { outcomes[index] = new ConcurrentRun(index, null, failure); }
                }, TaskCreationOptions.LongRunning);
            }
            string unjoined = Join(threads);
            if (unjoined != null) throw new InvalidOperationException("the concurrent runners were not joined: " + unjoined);
            return outcomes;
        }

        internal ConcurrentRun RunLater(int index, string[] steps)
        {
            Claim(index);
            Dictionary<string, string> environment = SharedEnvironment(index);
            try { return new ConcurrentRun(index, _runners[index].Run(environment, steps), null); }
            catch (Exception failure) { return new ConcurrentRun(index, null, failure); }
        }

        internal static bool HasEstablishedBrowser(string report, int sessionAnswerIndex, string reportIdentity)
        {
            if (report == null) return false;
            string[] lines = report.Split('\n');
            string marker = "driver-clock " + ChildText.Encode("session-start-returned") + " ";
            bool established = false, returned = false;
            int answers = 0;
            for (int index = 0; index < lines.Length - 1; index++)
            {
                string line = lines[index].TrimEnd('\r');
                if (line.StartsWith("answer ", StringComparison.Ordinal) && answers++ == sessionAnswerIndex)
                {
                    string answer = ChildText.Decode(line.Substring(7));
                    if (answer == null || !answer.StartsWith("Passed: ", StringComparison.Ordinal))
                        throw new InvalidDataException("EstablishSession failed before fault injection for "
                            + reportIdentity + ": " + answer);
                    established = true;
                }
                if (line.StartsWith(marker, StringComparison.Ordinal)) returned = true;
            }
            return established && returned;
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

        internal CommandRun Read(int index, params string[] arguments)
        {
            return _runners[index].Command(SharedEnvironment(index), arguments);
        }

        //◆ Scope:
        //◆   Covers:     Observe the exact recovery child and kicked shared worker through their owned watch Job.
        //◆   Excludes:   Ending a process as part of observation.
        internal WatchedRecovery Recover(int index, string executionId, string activationId)
        {
            return RecoveryWatchLaunch.Run(_runners[index].NewFile(""), SharedEnvironment(index), RecoveryBoundMs, "--mega-recover", executionId, activationId);
        }

        private static string Number(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }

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

}
