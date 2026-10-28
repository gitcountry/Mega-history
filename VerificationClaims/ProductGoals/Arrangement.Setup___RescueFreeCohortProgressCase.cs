// ◆ Scenario-local mechanics for the rescue-free cohort case: a genuine FailureVideo settings profile, the
//   deliberately-failing and healthy scripts, and strict parsers for the shipping rows/evidence/final-wait text
//   this scenario reads. No expected application outcome lives here; the Fact owns every oracle.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] Builds a case-local copy of StockRunnerCase.EvidenceSettings with exactly one added obligation
    //   line, inserted before "end" as Arrangement.Setup___SealedEvidenceRecoveryCase.cs's own Produce() already
    //   does for VerificationStills; the shared default array and its file are never written here. ContinuedFailure
    //   is PolicyTermsGrammar's own trigger-class spelling for a continuation-permitted authored-row failure
    //   (REQ-020/023); FailureVideo scoped to it is a valid obligation (PolicyTermsGrammar.Obligation).
    internal static class RescueFreeCohortProgressSettings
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
    //   case already exercises, substituting FailureVideo for VerificationStills. Each script carries exactly one
    //   authored row capable of failing, so exactly one accepted job is the scenario's own exact expected set; the
    //   Fact proves that set exactly rather than taking whichever job a lookup finds first.
    internal static class RescueFreeCohortProgressScripts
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

        // [Constraint] The post-settlement isolation runner's own script: healthy, no induced failure, no video
        //   obligation. It never runs before every one of the five cohort executions is independently proved
        //   settled; it is not evidence of next-test progress while evidence is owed (that course belongs to the
        //   existing NextTestRelease Fact, not duplicated here).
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
    //   fields in --evidence's own flag spelling. Identity is always read qualified by its own ExecutionId: item and
    //   job names are execution-scoped (JobRules' "item-" + ordinal and the job id), so an equal bare name in a
    //   different execution is legitimate and never compared across executions here. Reader only; it decides no
    //   outcome.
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

        // [Constraint] This job's own ExecutionId-qualified job identity: "execution/job", never a bare JobId.
        internal string QualifiedJobId { get { return ExecutionId + "/" + JobId; } }

        // [Constraint] This job's own ExecutionId-qualified output item identity, or null with no output.
        internal string QualifiedItemId { get { return HasOutput ? ExecutionId + "/" + ItemId : null; } }

        // [Constraint] Every "job " line of a rows view's Output, in order; a line whose shape does not match the
        //   exact fixed token layout is skipped rather than guessed. "job none" (a null SealedJob) parses to nothing.
        internal static List<VideoJobRow> Parse(string rowsOutput)
        {
            var jobs = new List<VideoJobRow>();
            foreach (string line in rowsOutput.Split(new[] { "\r\n" }, StringSplitOptions.None))
            {
                if (!line.StartsWith("job ", StringComparison.Ordinal)) continue;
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

    // [Constraint] One parsed "trigger " line of ReviewText.Slice: identity and class only (the fixed prefix before
    //   " observed ", whose own ObservationTime tail is not this scenario's concern and is never tokenized here).
    internal sealed class TriggerRow
    {
        private TriggerRow(string triggerId, string triggerClass) { TriggerId = triggerId; TriggerClass = triggerClass; }
        internal string TriggerId { get; }
        internal string TriggerClass { get; }

        internal static List<TriggerRow> Parse(string rowsOutput)
        {
            var triggers = new List<TriggerRow>();
            foreach (string line in rowsOutput.Split(new[] { "\r\n" }, StringSplitOptions.None))
            {
                if (!line.StartsWith("trigger ", StringComparison.Ordinal)) continue;
                int observedAt = line.IndexOf(" observed ", StringComparison.Ordinal);
                if (observedAt < 0) continue;
                string[] parts = line.Substring(0, observedAt).Split(' ');
                if (parts.Length != 11 || parts[3] != "terminal" || parts[5] != "footage" || parts[6] != "gap" ||
                    parts[8] != "coverage" || parts[9] != "gap") continue;
                triggers.Add(new TriggerRow(parts[1], parts[2]));
            }
            return triggers;
        }
    }

    // [Constraint] One parsed "index " line of ReviewText.Slice: the item's own exact EvidenceReference (the same
    //   fixed --item-id.. token shape as a job's output reference, read up to the first " producer ") and every
    //   distinct WindowId named by a " window " use token on that same line, deduplicated. The scan for " window "
    //   tokens runs over the whole remaining line text, including the captured-time segment when Occurrence is
    //   present; that segment's own ObservationTime fields are never decoded or tokenized, only passed over like
    //   any other characters, and in practice they contain no " window " substring because they are digits and a
    //   clock-domain name. A line whose reference prefix does not match the exact shape is skipped, never guessed.
    internal sealed class IndexItemRow
    {
        private IndexItemRow(string itemId, string inventoryRevision, string generation, string length, string sha256, bool videoOutput, bool videoInput, List<string> windows)
        {
            ItemId = itemId; InventoryRevision = inventoryRevision; Generation = generation; Length = length; Sha256 = sha256;
            IsVideoOutputUse = videoOutput; IsVideoInputUse = videoInput; Windows = windows;
        }

        internal string ItemId { get; }
        internal string InventoryRevision { get; }
        internal string Generation { get; }
        internal string Length { get; }
        internal string Sha256 { get; }

        // [Constraint] true when this item carries a VideoOutput use (JobRules.Completion's own sealed output use).
        //   That use's own WindowId is always empty by production design (no capture produced the output item
        //   itself), so this item's own Windows list never carries a real id for that use; it is never joined
        //   against another item's window on that basis.
        internal bool IsVideoOutputUse { get; }

        // [Constraint] true when this item carries a VideoInput use. IntakeRules refuses an empty WindowId for that
        //   role, so every such item's own Windows list holds at least one real, nonempty window id.
        internal bool IsVideoInputUse { get; }
        internal List<string> Windows { get; }

        internal static List<IndexItemRow> Parse(string rowsOutput)
        {
            var items = new List<IndexItemRow>();
            foreach (string line in rowsOutput.Split(new[] { "\r\n" }, StringSplitOptions.None))
            {
                if (!line.StartsWith("index ", StringComparison.Ordinal)) continue;
                string rest = line.Substring("index ".Length);
                int producerAt = rest.IndexOf(" producer ", StringComparison.Ordinal);
                if (producerAt < 0) continue;
                string[] reference = rest.Substring(0, producerAt).Split(' ');
                if (reference.Length != 10 || reference[0] != "--item-id" || reference[2] != "--inventory-revision" ||
                    reference[4] != "--generation" || reference[6] != "--length" || reference[8] != "--sha256") continue;
                var windows = new List<string>();
                int at = 0;
                while (true)
                {
                    int w = rest.IndexOf(" window ", at, StringComparison.Ordinal);
                    if (w < 0) break;
                    int tokenStart = w + " window ".Length;
                    int tokenEnd = rest.IndexOf(' ', tokenStart);
                    string token = tokenEnd < 0 ? rest.Substring(tokenStart) : rest.Substring(tokenStart, tokenEnd - tokenStart);
                    if (!windows.Contains(token)) windows.Add(token);
                    at = tokenStart;
                }
                items.Add(new IndexItemRow(reference[1], reference[3], reference[5], reference[7], reference[9],
                    rest.Contains("use VideoOutput "), rest.Contains("use VideoInput "), windows));
            }
            return items;
        }
    }

    // [Constraint] One parsed Component.Computation___FinalWaitReport.cs report: the overall exit and the exact
    //   returned (execution, activation) set matched, by identity and not by position or count, against the exact
    //   requested tuples. A header line (execution/activation) begins a pending tuple that only a following
    //   readiness line completes; a second header arriving while one is still pending (no readiness yet), a
    //   readiness line with no pending header (orphan), a duplicate completed header, a malformed header line, a
    //   trailing pending header at report end, a requested tuple never completed, and a completed tuple outside
    //   the requested set are each recorded as an explicit problem, never silently absorbed or overwritten. A
    //   small local parser over this one fixed report shape, not a general parser framework.
    internal sealed class FinalWaitRows
    {
        private FinalWaitRows(string exit, string[] readinessByRequest, List<string> problems)
        {
            Exit = exit; _readinessByRequest = readinessByRequest; Problems = problems;
        }

        private readonly string[] _readinessByRequest;
        internal string Exit { get; }
        internal List<string> Problems { get; }
        internal bool Malformed { get { return Problems.Count > 0; } }

        internal string ReadinessAt(int requestIndex)
        {
            return _readinessByRequest[requestIndex];
        }

        // [Constraint] requestedExecutions/requestedActivations are the exact tuples asked for, in the exact order
        //   passed to --mega-final-wait; the returned array is indexed the same way for the caller's convenience
        //   only, never because the report's own line order was trusted. A legitimately reordered but otherwise
        //   complete report (every requested tuple present exactly once, each immediately followed by its own
        //   readiness line) parses with no problem regardless of that order.
        internal static FinalWaitRows Parse(string report, string[] requestedExecutions, string[] requestedActivations)
        {
            var problems = new List<string>();
            string exit = null;
            var seen = new Dictionary<string, string>(StringComparer.Ordinal);
            string[] lines = report.Split(new[] { "\r\n" }, StringSplitOptions.None);
            string pendingKey = null;
            foreach (string line in lines)
            {
                if (exit == null && line.StartsWith("exit: ", StringComparison.Ordinal))
                {
                    exit = line.Substring("exit: ".Length).Split(' ')[0];
                    continue;
                }
                if (line.StartsWith("execution ", StringComparison.Ordinal))
                {
                    string[] parts = line.Split(' ');
                    if (parts.Length != 4 || parts[2] != "activation")
                    {
                        if (pendingKey != null) { problems.Add("pending header with no readiness before the next line: " + Readable(pendingKey)); pendingKey = null; }
                        problems.Add("malformed execution line: " + line);
                        continue;
                    }
                    if (pendingKey != null) problems.Add("pending header with no readiness before the next header: " + Readable(pendingKey));
                    string key = parts[1] + "\n" + parts[3];
                    if (seen.ContainsKey(key)) problems.Add("duplicate execution/activation header: " + Readable(key));
                    pendingKey = key;
                    continue;
                }
                if (line.StartsWith("  readiness: ", StringComparison.Ordinal))
                {
                    if (pendingKey == null) { problems.Add("orphan readiness with no preceding header: " + line); continue; }
                    seen[pendingKey] = line.Substring("  readiness: ".Length);
                    pendingKey = null;
                }
            }
            if (pendingKey != null) problems.Add("pending header with no readiness at end of report: " + Readable(pendingKey));

            var ordered = new string[requestedExecutions.Length];
            for (int i = 0; i < requestedExecutions.Length; i++)
            {
                string key = requestedExecutions[i] + "\n" + requestedActivations[i];
                string readiness;
                if (!seen.TryGetValue(key, out readiness)) problems.Add("missing readiness row for execution " + requestedExecutions[i] + " activation " + requestedActivations[i]);
                ordered[i] = readiness;
                seen.Remove(key);
            }
            foreach (string leftover in seen.Keys) problems.Add("foreign readiness row not among the requested set: " + Readable(leftover));
            return new FinalWaitRows(exit, ordered, problems);
        }

        private static string Readable(string key)
        {
            return key.Replace('\n', ' ');
        }

        internal string Describe()
        {
            string text = "exit " + Exit;
            if (Malformed) text += " problems [" + string.Join("; ", Problems) + "]";
            else text += " readiness [" + string.Join(",", _readinessByRequest) + "]";
            return text;
        }
    }
}
