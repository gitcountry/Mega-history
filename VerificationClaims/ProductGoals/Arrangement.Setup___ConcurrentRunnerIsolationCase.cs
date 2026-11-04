//◆ Owns isolated real runners over explicitly shared roots and bounded concurrent joins.
//◆ Best-known arts: resource isolation; structured concurrency.
//◇ Minimal sufficiency: One finite campaign avoids global environment mutation.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Mega.Tests.ProductGoals
{
    //◆ Each runner keeps its own settings/TEMP/Job; only explicitly chosen data/publication roots are shared.
    //◆ Provision only the root/.frames; fixed runtime children remain product-owned, never test-repaired.
    //◆ Retain diagnostic roots on every outcome; join every owned runner thread before return or failure.
    internal sealed class ConcurrentRunnerIsolationCase
    {
        //◆ Each runner's Slim child is bounded by StockRunnerCase's own Job bound, so a runner that has not
        //◆  returned within JoinBoundMs breached that bound; the further SecondJoinBoundMs only establishes whether the
        //◆  thread was joined at all. Either way the breach is reported, never absorbed.
        internal const int JoinBoundMs = 540000;
        internal const int SecondJoinBoundMs = 120000;

        //◇ The operator recovery watch's bound: one exact recovery kicks the shared worker, which
        //◇  reconciles, seals and publishes one short execution of this shared root.
        internal const int RecoveryBoundMs = 300000;


        private const string DataRootSetting = "MEGA_DATA_ROOT";
        private const string PublicationRootSetting = "MEGA_PUBLICATION_ROOT";
        private readonly string _shared;
        private readonly string _sharedPublication;
        private readonly StockRunnerCase[] _runners;
        private readonly bool[] _run;

        //◆ Builds exactly runners live cases, each a full StockRunnerCase deployment with its own pinned
        //◆  image verification, and points all of them at one fresh shared data root. A case that throws while being
        //◆  built leaves the cases already built as retained evidence and starts no process.
        internal ConcurrentRunnerIsolationCase(int runners) : this(runners, false)
        {
        }

        //◆ sharedPublicationRoot true additionally provisions one further short-named root directly
        //◆  under the platform temp path (never under the shared data root or any runner's own case root) and
        //◆  replaces every included runner's own MEGA_PUBLICATION_ROOT with it, so every runner's own automatic
        //◆  worker and every runner's own read reach the one common destination. Explicit and opt-in: constructed
        //◆  only by a case that names its own topology choice.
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

        //◆ Null unless the two-argument constructor was used.
        internal string SharedPublicationRoot { get { return _sharedPublication; } }

        //◆ The shared root's own browser-profile parent, whose per-session children the live hosts create.
        internal string SharedBrowserProfiles { get { return Path.Combine(_shared, ".browser-profiles"); } }

        internal StockRunnerCase Runner(int index)
        {
            return _runners[index];
        }

        //◆ This runner's complete child environment with the shared data root, and (when provisioned)
        //◆  the shared publication root, in place of its own. A fresh dictionary every call, so no runner and no
        //◆  later read shares one.
        private Dictionary<string, string> SharedEnvironment(int index)
        {
            Dictionary<string, string> environment = _runners[index].CompleteEnvironment();
            environment[DataRootSetting] = _shared;
            if (_sharedPublication != null) environment[PublicationRootSetting] = _sharedPublication;
            return environment;
        }

        //◆ Starts the first concurrent runners' Slim children at once, each on its own dedicated thread
        //◆  with its own already built environment and script, and joins them all. A runner's own failure is carried
        //◆  in its outcome, so the join always completes and the assertion reads the primary error; an unjoined runner
        //◆  throws naming it. Each runner starts once: a second start would reuse roots a finished run owns.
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

        //◆ One further runner of this same case on this same shared root, started after an earlier group
        //◆  returned: the next test's own start on a root the campaign already used. It carries its own failure the
        //◆  same way.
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

        //◆ One shipping read or wait over the shared root, run from this runner's own case in that
        //◆  case's own owned Job, under this runner's own environment: its own publication root unless the
        //◆  two-argument constructor replaced it with the one shared publication root for every included runner.
        internal CommandRun Read(int index, params string[] arguments)
        {
            return _runners[index].Command(SharedEnvironment(index), arguments);
        }

        //◆ The operator's exact recovery of one execution of the shared root, as a child of the
        //◆  recovery-watch Job root, so the kicked shared worker is a member of that one Job and is observed to its
        //◆  end. Nothing is ended here.
        internal WatchedRecovery Recover(int index, string executionId, string activationId)
        {
            return RecoveryWatchLaunch.Run(_runners[index].NewFile(""), SharedEnvironment(index), RecoveryBoundMs, "--mega-recover", executionId, activationId);
        }

        private static string Number(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }

    //◆ One concurrently started runner as observed: its index and either the Slim run it returned or the
    //◆  failure it threw, never both and never neither.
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
