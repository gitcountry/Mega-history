//◆ Declares owed checkpoint/end-workers/dispose; implements the real after-runner grammar and sequencing.
//◆ Best-known arts: public-read-only observation; exact process identity; bounded cleanup.
//◇ Minimal sufficiency: One course observer replaces old census/payload parsing and blanket worker selection.
using System;
using System.IO;
namespace Mega.Tests.ProductGoals
{
    internal sealed class NextTestReleaseObservation : IDisposable
    {
        private readonly int _runnerPid;
        private readonly string _runnerImage;
        private readonly Func<int> _remaining;
        private readonly Action<string> _report;

        internal NextTestReleaseObservation(int runnerPid, string runnerImage, Func<int> remaining, Action<string> report)
        {
            if (remaining == null) throw new ArgumentNullException(nameof(remaining));
            if (report == null) throw new ArgumentNullException(nameof(report));
            _runnerPid = runnerPid;
            _runnerImage = runnerImage;
            _remaining = remaining;
            _report = report;
        }

        //◆ Whether any step names this scenario at all: every verb it owns starts "next-release-".
        internal static bool IsNeeded(string[] steps)
        {
            return Array.Exists(steps, s => s.StartsWith("next-release-", StringComparison.Ordinal));
        }

        //◆ The one final fixed worker/after-read pair "next-release-after-runner <workers> <after>", exactly
        //◆  where SlimSteps' own step grammar puts it: at most once, and only as the whole script's last line.
        //◆  True with both paths set exactly when that line was present; false with both null otherwise.
        internal static bool TryParseAfterRunner(string[] steps, out string workersPath, out string afterPath)
        {
            workersPath = null;
            afterPath = null;
            for (int at = 0; at < steps.Length; at++)
            {
                string[] tail = steps[at].Split(' ');
                if (tail[0] != "next-release-after-runner") continue;
                if (workersPath != null || tail.Length != 3 || at != steps.Length - 1)
                    throw new InvalidDataException("next-release-after-runner is one final fixed worker/after-read pair");
                workersPath = ChildText.Decode(tail[1]);
                afterPath = ChildText.Decode(tail[2]);
                if (string.IsNullOrEmpty(workersPath) || string.IsNullOrEmpty(afterPath))
                    throw new InvalidDataException("next-release-after-runner needs two owned report paths");
            }
            return workersPath != null;
        }

        //◆ The one report line once the fixed after-runner pair is armed, exactly as SlimSteps wrote it.
        internal static string ArmedLine(string workersPath, string afterPath)
        {
            return "next-after-runner armed " + ChildText.Encode(workersPath) + " " + ChildText.Encode(afterPath);
        }

        internal void Checkpoint(string phase, string path)
        { throw new System.NotImplementedException(); }
        internal void EndWorkers(string path, string prerequisiteFailure)
        { throw new System.NotImplementedException(); }

        //◆ Attempts worker cleanup and the final checkpoint despite earlier failures; preserves all failures
        //◆ beside the primary and reports completion only when both steps and their reporting succeeded.
        internal void RunAfterRunner(string workersPath, string afterPath, Exception primary, string transportFault, bool exited, int? exitCode)
        {
            string prerequisiteFailure = primary != null ? primary.ToString() : transportFault != null ? "Slim transport failed: " + transportFault
                : !exited || exitCode != 0 ? "the stock runner's normal exit is unestablished" : null;
            Exception cleanup = null;
            try { _report.Invoke("next-after-runner " + (prerequisiteFailure == null ? "normal" : "failed " + ChildText.Encode(prerequisiteFailure))); }
            catch (Exception failure) { cleanup = failure; }
            try { EndWorkers(workersPath, prerequisiteFailure); }
            catch (Exception failure) { cleanup = cleanup == null ? failure : new AggregateException(cleanup, failure); }
            try { Checkpoint("after", afterPath); }
            catch (Exception failure) { cleanup = cleanup == null ? failure : new AggregateException(cleanup, failure); }
            try { if (cleanup == null) _report.Invoke("next-after-runner completed"); }
            catch (Exception failure) { cleanup = cleanup == null ? failure : new AggregateException(cleanup, failure); }
            if (cleanup != null)
                throw primary == null ? new AggregateException("the fixed after-runner cleanup failed", cleanup) : new AggregateException(primary, cleanup);
        }

        public void Dispose()
        { throw new System.NotImplementedException(); }
    }
}
