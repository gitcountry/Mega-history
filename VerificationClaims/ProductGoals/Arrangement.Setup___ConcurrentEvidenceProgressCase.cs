// ◆ Scenario-local mechanics for one shared-root campaign that also shares its publication root: a genuine
//   FailureVideo settings profile, the deliberately-failing and healthy scripts, and parsers for the shipping
//   rows/evidence/final-wait text this scenario reads. No expected application outcome lives here; the Fact owns
//   every oracle.
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] Builds a case-local copy of StockRunnerCase.EvidenceSettings with exactly one added obligation
    //   line, inserted before "end" as Arrangement.Setup___SealedEvidenceRecoveryCase.cs's own Produce() already
    //   does for VerificationStills; the shared default array and its file are never written here. ContinuedFailure
    //   is PolicyTermsGrammar's own trigger-class spelling for a continuation-permitted authored-row failure
    //   (REQ-020/023); FailureVideo scoped to it is a valid obligation (PolicyTermsGrammar.Obligation).
    internal static class ConcurrentEvidenceProgressSettings
    {
        internal const string FailureVideoObligation = "obligation=FailureVideo,Required,ContinuedFailure";

        internal static void ApplyFailureVideoTerms(StockRunnerCase runner)
        {
            var terms = new List<string>(StockRunnerCase.EvidenceSettings);
            terms.Insert(terms.Count - 1, FailureVideoObligation);
            File.WriteAllText(runner.SettingsFile, string.Join("\n", terms) + "\n", new UTF8Encoding(false));
        }
    }

    // [Constraint] The two authored scripts this scenario needs. Rows in the failing script deliberately mirror
    //   Arrangement.Setup___SealedEvidenceRecoveryCase.cs's own Produce(): a short 2000 ms operation timeout then a
    //   WaitCondition the page can never satisfy, which is the same real continuation-permitted failure path that
    //   case already exercises, substituting FailureVideo for VerificationStills.
    internal static class ConcurrentEvidenceProgressScripts
    {
        internal const string VideoTest = "script-shared-evidence-video";
        internal const string NextTest = "script-shared-evidence-next";
        private const string Group = "SharedVideo";

        internal static string[] FailingVideoScript(ConcurrentRunnerIsolationCase campaign, int index)
        {
            string tag = Tag(index);
            return new[]
            {
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "attempt-" + tag, "", "invocation-" + tag, "runner-" + tag, VideoTest, "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", Group, "1", "Session", "SetOperationTimeout", "\t60000"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", Group, "2", "Session", "EstablishSession", campaign.Runner(index).Page),
                StockRunnerCase.Step("observe"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", Group, "3", "Session", "SetOperationTimeout", "\t2000"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", Group, "4", "Session", "WaitCondition", "#greeting\tVerification\ttext_equals/v1\tGoodbye Mega"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", Group, "5", "Session", "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"),
            };
        }

        internal static string[] HealthyNextScript(ConcurrentRunnerIsolationCase campaign, int index)
        {
            string tag = Tag(index);
            return new[]
            {
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "attempt-" + tag, "", "invocation-" + tag, "runner-" + tag, NextTest, "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", Group, "1", "Session", "SetOperationTimeout", "\t60000"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", Group, "2", "Session", "EstablishSession", campaign.Runner(index).Page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", Group, "3", "Session", "VerifyProperty", "#greeting\ttext\tHello Mega"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", Group, "4", "Session", "EndSession", ""),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"),
            };
        }

        internal static string Tag(int index)
        {
            return "v" + (index + 1).ToString(CultureInfo.InvariantCulture);
        }

        internal static string References(int index, string test)
        {
            string tag = Tag(index);
            return "run runner-" + tag + ", test " + test + ", attempt attempt-" + tag;
        }
    }

    // [Constraint] One parsed "job " line of Component.Computation___ReviewText.cs Slice: the owning execution/job,
    //   its trigger id and class, its disposition and, when present, its verified output's exact EvidenceReference
    //   fields in --evidence's own flag spelling. Reader only; it decides no outcome.
    internal sealed class VideoJobRow
    {
        private VideoJobRow(string executionId, string jobId, string triggerId, string triggerClass, string disposition,
            string itemId, string inventoryRevision, string generation, string length, string sha256)
        {
            ExecutionId = executionId; JobId = jobId; TriggerId = triggerId; TriggerClass = triggerClass; Disposition = disposition;
            ItemId = itemId; InventoryRevision = inventoryRevision; Generation = generation; Length = length; Sha256 = sha256;
        }

        internal string ExecutionId { get; }
        internal string JobId { get; }
        internal string TriggerId { get; }
        internal string TriggerClass { get; }
        internal string Disposition { get; }
        internal bool HasOutput { get { return ItemId != null; } }
        internal string ItemId { get; }
        internal string InventoryRevision { get; }
        internal string Generation { get; }
        internal string Length { get; }
        internal string Sha256 { get; }

        // [Constraint] Every "job " line of a rows view's Output, in order; a line whose shape does not match the
        //   exact fixed token layout is skipped rather than guessed. "job none" (a null SealedJob) parses to nothing.
        internal static List<VideoJobRow> Parse(string rowsOutput)
        {
            var jobs = new List<VideoJobRow>();
            foreach (string line in rowsOutput.Split(new[] { "\r\n" }, System.StringSplitOptions.None))
            {
                if (!line.StartsWith("job ", System.StringComparison.Ordinal)) continue;
                string[] parts = line.Split(' ');
                if (parts.Length < 7 || parts[2] != "trigger" || parts[6] != "output") continue;
                int slash = parts[1].IndexOf('/');
                if (slash < 0) continue;
                string executionId = parts[1].Substring(0, slash), jobId = parts[1].Substring(slash + 1);
                string triggerId = parts[3], triggerClass = parts[4], disposition = parts[5];
                if (parts.Length == 8 && parts[7] == "none")
                {
                    jobs.Add(new VideoJobRow(executionId, jobId, triggerId, triggerClass, disposition, null, null, null, null, null));
                    continue;
                }
                if (parts.Length == 17 && parts[7] == "--item-id" && parts[9] == "--inventory-revision" &&
                    parts[11] == "--generation" && parts[13] == "--length" && parts[15] == "--sha256")
                {
                    jobs.Add(new VideoJobRow(executionId, jobId, triggerId, triggerClass, disposition,
                        parts[8], parts[10], parts[12], parts[14], parts[16]));
                }
            }
            return jobs;
        }

        internal string Describe()
        {
            return ExecutionId + "/" + JobId + " trigger " + TriggerId + " " + TriggerClass + " " + Disposition +
                " output " + (HasOutput ? ItemId + " len " + Length + " sha " + Sha256 : "none");
        }
    }

    // [Constraint] One parsed Component.Computation___FinalWaitReport.cs report: the overall exit and, per selected
    //   execution in the exact order it was asked for, its readiness Kind only (the fields this scenario's oracle
    //   needs); a missing or unanswered row reads as null, never as a guessed Kind.
    internal sealed class FinalWaitRows
    {
        private FinalWaitRows(string exit, string[] readinessKinds) { Exit = exit; ReadinessKinds = readinessKinds; }
        internal string Exit { get; }
        internal string[] ReadinessKinds { get; }

        internal static FinalWaitRows Parse(string report, int expected)
        {
            string[] lines = report.Split(new[] { "\r\n" }, System.StringSplitOptions.None);
            string exit = null;
            var kinds = new string[expected];
            int at = 0;
            foreach (string line in lines)
            {
                if (exit == null && line.StartsWith("exit: ", System.StringComparison.Ordinal))
                    exit = line.Substring("exit: ".Length).Split(' ')[0];
                else if (at < expected && line.StartsWith("  readiness: ", System.StringComparison.Ordinal))
                    kinds[at++] = line.Substring("  readiness: ".Length);
            }
            return new FinalWaitRows(exit, kinds);
        }

        internal string Describe()
        {
            return "exit " + Exit + " readiness [" + string.Join(",", ReadinessKinds ?? new string[0]) + "]";
        }
    }
}
