//◆ Scope: Reads one stock-runner binding back through the shipped review commands; it judges no row itself.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Mega.Tests.ProductGoals
{
    internal static class StockRunnerReview
    {
        //◆ Invariant:    Locate requires exactly one binding for the run, script and attempt.
        internal static void Locate(StockRunnerCase runnerCase, Dictionary<string, string> environment,
            string runId, string scriptId, string attemptId, out string executionId, out string activationId)
        {
            CommandRun locate = runnerCase.Command(environment, "--mega-review", "locate", "--run", runId,
                "--test", scriptId, "--attempt", attemptId, "--format", "json");
            Require(locate);
            executionId = null;
            activationId = null;
            using (JsonDocument document = JsonDocument.Parse(locate.Output))
            {
                JsonElement items = document.RootElement.GetProperty("answer").GetProperty("items");
                if (items.GetArrayLength() != 1)
                    throw new InvalidOperationException("locate found " + items.GetArrayLength() + " bindings");
                JsonElement binding = items[0].GetProperty("binding");
                executionId = binding.GetProperty("executionId").GetString();
                activationId = binding.GetProperty("activationId").GetString();
            }
            if (string.IsNullOrEmpty(executionId) || string.IsNullOrEmpty(activationId))
                throw new InvalidOperationException("locate named no execution or activation");
        }

        //◆ Scope:        Final-wait exit 0 over the exact binding before review, establishing accepted source and
        //◆               verified local review.
        internal static void FinalWait(StockRunnerCase runnerCase, Dictionary<string, string> environment,
            string label, string executionId, string activationId)
        {
            string report = runnerCase.NewFile(label + "-final-wait-report.txt");
            CommandRun finalWait = runnerCase.Command(environment, "--mega-final-wait", "--report-file", report,
                "--execution", executionId, activationId, "--timeout-seconds", "20", "--poll-ms", "500");
            Require(finalWait);
            if (!File.Exists(report)) throw new InvalidOperationException("the final-wait report was never written");
        }

        //◆ Scope:        Follow the actual cursor until it ends. Each Found or Partial page's answer goes to the
        //◆               caller's own checks, if any, before its rows are kept; this judges no source itself.
        internal static List<JsonElement> ReadTimeline(StockRunnerCase runnerCase,
            Dictionary<string, string> environment, string executionId, string activationId,
            Action<JsonElement> eachPage = null)
        {
            var timeline = new List<JsonElement>();
            string after = null;
            for (int page = 1; ; page++)
            {
                if (page > 40) throw new InvalidOperationException("rows pagination did not end within 40 requests");
                var arguments = new List<string> { "--mega-review", "rows", "--execution", executionId,
                    "--activation", activationId, "--format", "json", "--max-items", "5",
                    "--max-bytes", "1048576" };
                if (after != null) { arguments.Add("--after"); arguments.Add(after); }
                CommandRun run = runnerCase.Command(environment, arguments.ToArray());
                Require(run);
                using (JsonDocument document = JsonDocument.Parse(run.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    string status = answer.GetProperty("status").GetString();
                    if (status != "Found" && status != "Partial")
                        throw new InvalidOperationException("an unhealthy rows page: " + status);
                    if (eachPage != null) eachPage(answer);
                    JsonElement timelineElement = answer.GetProperty("timeline");
                    if (timelineElement.ValueKind != JsonValueKind.Null)
                        foreach (JsonElement entry in timelineElement.EnumerateArray()) timeline.Add(entry.Clone());
                    JsonElement afterElement = answer.GetProperty("after");
                    after = afterElement.ValueKind == JsonValueKind.Null ? null : afterElement.GetString();
                }
                if (after == null) return timeline;
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Match a settled Result by the exact authored page, group and row-derived AuthoredId.
        //◇   Because:    A generated identity or earlier admission is not that observation.
        internal static JsonElement FindCommand(List<JsonElement> timeline, string page, string group,
            string authoredId)
        {
            foreach (JsonElement entry in timeline)
            {
                JsonElement command;
                if (!entry.TryGetProperty("command", out command) || command.ValueKind == JsonValueKind.Null)
                    continue;
                JsonElement meaning = command.GetProperty("admission").GetProperty("meaning");
                if (meaning.GetProperty("page").GetString() != page
                    || meaning.GetProperty("group").GetString() != group
                    || meaning.GetProperty("authoredId").GetString() != authoredId) continue;
                JsonElement result;
                if (command.TryGetProperty("result", out result) && result.ValueKind != JsonValueKind.Null)
                    return command;
            }
            throw new InvalidOperationException("no settled command row named page " + page + " group " + group
                + " authoredId " + authoredId);
        }

        //◆ Invariant:    The overview's terminal outcome is returned with readiness and verified local publication
        //◆               already required for this exact binding.
        internal static string PublishedOutcome(StockRunnerCase runnerCase, Dictionary<string, string> environment,
            string executionId, string activationId)
        {
            CommandRun overview = runnerCase.Command(environment, "--mega-review", "overview", "--execution",
                executionId, "--activation", activationId, "--format", "json");
            Require(overview);
            using (JsonDocument document = JsonDocument.Parse(overview.Output))
            {
                JsonElement answer = document.RootElement.GetProperty("answer");
                JsonElement body = answer.GetProperty("overview");
                JsonElement local = body.GetProperty("localPublication");
                if (answer.GetProperty("status").GetString() != "Found"
                    || answer.GetProperty("readiness").GetProperty("kind").GetString() != "Published"
                    || local.ValueKind == JsonValueKind.Null
                    || local.GetProperty("standing").GetString() != "Verified"
                    || local.GetProperty("commands").GetProperty("binding").GetProperty("executionId").GetString()
                        != executionId)
                    throw new InvalidOperationException("the binding is not published and verified: " + overview.Output);
                return body.GetProperty("terminal").GetProperty("outcome").GetString();
            }
        }

        private static void Require(CommandRun run)
        {
            if (!run.Launch.NormalCompletion || !run.Launch.SingleProcess || run.Launch.ExitCode != 0)
                throw new InvalidOperationException(run.Describe());
        }
    }
}
