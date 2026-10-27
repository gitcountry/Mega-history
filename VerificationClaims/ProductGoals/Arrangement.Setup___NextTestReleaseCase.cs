// ◆ One stock Slim A/B/C next-test case with a fixed, resource-unsatisfied video policy; keeps its real roots,
//   scripted answers, public-read checkpoints and expected owned-worker exit facts for the assertion.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] Uses the existing stock runner, shipping fixture/runtime and pinned browser. Each alias is a new
    //   ordinary Slim fixture in the same runner. A's accepted video can never pass the frozen zero start threshold;
    //   after both temporal checkpoints the case deliberately ends every exact owned worker, not natural retirement.
    //   The no-video variant is a valid pre-activation arrangement control, never a frozen-policy edit.
    internal sealed class NextTestReleaseCase
    {
        internal const string RunnerLabel = "next-test-runner";
        internal const string PredecessorTest = "next-test-A";
        internal const string SuccessorTest = "next-test-C";
        internal const string PredecessorAttempt = "next-test-attempt-A";
        internal const string SuccessorAttempt = "next-test-attempt-C";
        private readonly StockRunnerCase _live;

        internal NextTestReleaseCase(bool retainVideo)
        {
            _live = new StockRunnerCase();
            var settings = new List<string>();
            foreach (string line in StockRunnerCase.EvidenceSettings)
            {
                if (line == "end" && retainVideo) settings.Add("obligation=FailureVideo,Required,BlockingFailure");
                settings.Add(line == "admission-start-below-cpu-percent=90" ? "admission-start-below-cpu-percent=0" : line);
            }
            File.WriteAllText(_live.SettingsFile, string.Join("\n", settings) + "\n", new UTF8Encoding(false));
            PolicyHash = Hash(_live.SettingsFile);
            BeforePath = _live.NewFile("next-before.txt");
            DuringPath = _live.NewFile("next-during.txt");
            AfterPath = _live.NewFile("next-after.txt");
            WorkerPath = _live.NewFile("next-worker-exits.txt");
        }

        internal string PolicyHash { get; }
        internal string PolicyHashAfter { get; private set; }
        internal string BeforePath { get; }
        internal string DuringPath { get; }
        internal string AfterPath { get; }
        internal string WorkerPath { get; }

        internal SlimRun Run()
        {
            SlimRun run = _live.Run(
                AsMake("A"),
                AsCall("A", "BeginExecution", PredecessorAttempt, "", "next-test-invocation-A", RunnerLabel, PredecessorTest, "", "", ""),
                AsCall("A", "ExecuteAuthoredRow", "Next test A", "1", "Session", "SetOperationTimeout", "\t1000"),
                AsCall("A", "ExecuteAuthoredRow", "Next test A", "2", "Session", "EstablishSession", _live.Page),
                StockRunnerCase.Step("observe"),
                AsCall("A", "ExecuteAuthoredRow", "Next test A", "3", "Session", "ActivateTarget", "#field"),
                AsMake("B"),
                AsCall("B", "BeginExecution", "next-test-attempt-B", "", "next-test-invocation-B", RunnerLabel, "next-test-B", "", "", ""),
                AsCall("B", "Acknowledged"),
                AsCall("B", "Dispose"),
                AsCall("A", "ExecutionIdentity"),
                AsCall("A", "ExecuteAuthoredRow", "Next test A", "4", "Session", "ActivateTarget", "#field"),
                AsCall("A", "ExecuteAuthoredRow", "Next test A", "5", "Session", "ActivateTarget", "#known-absent-next-test-target"),
                AsCall("A", "EndExecution"),
                StockRunnerCase.Step("next-release-checkpoint", "before", BeforePath),
                AsMake("C"),
                AsCall("C", "BeginExecution", SuccessorAttempt, "", "next-test-invocation-C", RunnerLabel, SuccessorTest, "", "", ""),
                AsCall("C", "ExecuteAuthoredRow", "Next test C", "1", "Session", "EstablishSession", _live.Page),
                AsCall("C", "ExecuteAuthoredRow", "Next test C", "2", "Session", "ActivateTarget", "#field"),
                StockRunnerCase.Step("next-release-checkpoint", "during", DuringPath),
                AsCall("C", "ExecuteAuthoredRow", "Next test C", "3", "Session", "EndSession", ""),
                AsCall("C", "EndExecution"),
                AsCall("A", "Dispose"),
                AsCall("C", "Dispose"),
                StockRunnerCase.Step("observe"),
                StockRunnerCase.Step("next-release-end-workers", WorkerPath),
                StockRunnerCase.Step("next-release-checkpoint", "after", AfterPath),
                StockRunnerCase.Step("observe"));
            PolicyHashAfter = Hash(_live.SettingsFile);
            return run;
        }

        private static string AsMake(string instance) { return StockRunnerCase.Step("make-as", instance); }

        private static string AsCall(string instance, params string[] fields)
        {
            return StockRunnerCase.Step("call-as", new[] { instance }.Concat(fields).ToArray());
        }

        internal static string Hash(string path)
        {
            using (SHA256 hash = SHA256.Create())
            using (FileStream input = File.OpenRead(path))
                return string.Concat(hash.ComputeHash(input).Select(value => value.ToString("x2", System.Globalization.CultureInfo.InvariantCulture)));
        }
    }
}
