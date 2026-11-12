//◆ Scope: Owns Jenkins-only mechanics: real context, the owned HTTP probe, step accounting, review/report calls.
//◆ Best-known arts: owned external-process adapters; explicit case-local resource ownership.
//◇ Minimal sufficiency: needed only inside a real Jenkins build; the Fact keeps every oracle, not this file.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.ProductGoals
{
    //◆ Precondition:
    //◆   Requires:   All required campaign context and real Jenkins BUILD_NUMBER, JOB_NAME and BUILD_URL are supplied.
    //◆   By:         Refuse a missing value instead of defaulting.
    internal sealed class JenkinsCourseEnvironment
    {
        internal string Stimulus { get; }
        internal string Workspace { get; }
        internal string RunId { get; }
        internal string CampaignId { get; }
        internal string ControllerId { get; }
        internal string SourceCommit { get; }
        internal string OracleSha256 { get; }
        internal string ToolPath { get; }
        internal string JsonLibraryDirectory { get; }
        internal string JsonCompatibilityFile { get; }
        internal string JobFullName { get; }
        internal string BuildNumber { get; }
        internal string BuildUrl { get; }
        internal string StageRoot { get; }
        internal string StageManifestSha256 { get; }

        internal JenkinsCourseEnvironment()
        {
            Stimulus = Required("MEGA_JENKINS_STIMULUS");
            Workspace = Required("MEGA_JENKINS_WORKSPACE");
            RunId = Required("MEGA_JENKINS_RUN_ID");
            CampaignId = Required("MEGA_JENKINS_CAMPAIGN_ID");
            ControllerId = Required("MEGA_JENKINS_CONTROLLER_ID");
            SourceCommit = Required("MEGA_JENKINS_SOURCE_COMMIT");
            OracleSha256 = Required("MEGA_JENKINS_ORACLE_SHA256");
            ToolPath = Required("MEGA_TEST_JENKINS_TOOL");
            JsonLibraryDirectory = Required("MEGA_TEST_JENKINS_JSON_LIB");
            JsonCompatibilityFile = Required("MEGA_TEST_JENKINS_JSON_COMPAT");
            JobFullName = Required("JOB_NAME");
            BuildNumber = Required("BUILD_NUMBER");
            BuildUrl = Required("BUILD_URL");
            StageRoot = Required("MEGA_TEST_STAGE_ROOT");
            StageManifestSha256 = Required("MEGA_TEST_STAGE_MANIFEST_SHA256");
        }

        private static string Required(string name)
        {
            string value = Environment.GetEnvironmentVariable(name);
            if (string.IsNullOrEmpty(value)) throw new InvalidOperationException("the course requires " + name + " from the actual Jenkins/campaign context");
            return value;
        }
    }

    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Resolve all three deployment profiles from the declared hash-verified stage.
    //◇   Because:    Developer build or package-cache defaults would not exercise the actual Jenkins stage.
    internal sealed class JenkinsCourseStage
    {
        private const string RuntimeAssembly = "Mega.TestExecution.Runs_RuntimeCommands.Entry";
        private const string FixtureAssembly = "Mega.Automation.RunnerIntegration";

        internal string RunnerSourceFolder { get; }
        internal string FixtureEntryFolder { get; }
        internal string RuntimeImage { get; }

        internal JenkinsCourseStage(string stageRoot, string expectedManifestSha256, string expectedSourceCommit)
        {
            string manifestPath = Path.Combine(stageRoot, "stage-manifest.json");
            string actualSha256 = Sha256File(manifestPath);
            if (!string.Equals(actualSha256, expectedManifestSha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("the declared stage manifest does not match MEGA_TEST_STAGE_MANIFEST_SHA256");
            using (JsonDocument document = JsonDocument.Parse(File.ReadAllText(manifestPath)))
            {
                JsonElement root = document.RootElement;
                if (root.GetProperty("source").GetProperty("commit").GetString() != expectedSourceCommit)
                    throw new InvalidOperationException("the declared stage's own source commit does not match MEGA_JENKINS_SOURCE_COMMIT");
                RunnerSourceFolder = Path.Combine(stageRoot, root.GetProperty("runner").GetProperty("stageName").GetString());
                string runtimeFolder = null, fixtureFolder = null;
                foreach (JsonElement folder in root.GetProperty("folders").EnumerateArray())
                {
                    string assembly = folder.GetProperty("assembly").GetString();
                    if (assembly == RuntimeAssembly) runtimeFolder = folder.GetProperty("stageName").GetString();
                    else if (assembly == FixtureAssembly) fixtureFolder = folder.GetProperty("stageName").GetString();
                }
                if (runtimeFolder == null) throw new InvalidOperationException("the declared stage has no " + RuntimeAssembly + " folder");
                if (fixtureFolder == null) throw new InvalidOperationException("the declared stage has no " + FixtureAssembly + " folder");
                FixtureEntryFolder = Path.Combine(stageRoot, fixtureFolder);
                RuntimeImage = Path.Combine(stageRoot, runtimeFolder, RuntimeAssembly + ".exe");
            }
        }

        private static string Sha256File(string path)
        {
            using (SHA256 hash = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
            {
                byte[] bytes = hash.ComputeHash(stream);
                var text = new StringBuilder(bytes.Length * 2);
                foreach (byte b in bytes) text.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return text.ToString();
            }
        }
    }

    //◆ Scope:
    //◆   Covers:     One loopback target for T10 with actual 200/500, a browser status marker, and the unrelated
    //◆               console 500 control.
    //◆   Excludes:   Routing or a shared listener pool.
    internal sealed class JenkinsCourseHttpProbe : IDisposable
    {
        private HttpListener _listener;
        private readonly int _status;
        internal string Url { get; private set; }

        internal JenkinsCourseHttpProbe(int status)
        {
            _status = status;
            Exception last = null;
            for (int attempt = 0; attempt < 8 && _listener == null; attempt++)
            {
                int port = FreeLoopbackPort();
                string prefix = "http://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture) + "/t10-probe/";
                var candidate = new HttpListener();
                candidate.Prefixes.Add(prefix);
                try { candidate.Start(); _listener = candidate; Url = prefix; }
                catch (HttpListenerException failure) { last = failure; candidate.Close(); }
            }
            if (_listener == null) throw new InvalidOperationException("no free loopback probe port was available for the T10 HTTP server", last);
            _listener.BeginGetContext(OnContext, null);
        }

        private void OnContext(IAsyncResult result)
        {
            HttpListenerContext context;
            try { context = _listener.EndGetContext(result); }
            catch (Exception) { return; }
            try { _listener.BeginGetContext(OnContext, null); }
            catch (Exception) { }
            byte[] body = Encoding.UTF8.GetBytes(
                "<!doctype html><html><head><meta charset=\"utf-8\"></head><body>" +
                "<p id=\"t10-marker\">t10-probe</p>" +
                "<script>document.getElementById('t10-marker').textContent = " +
                "String(performance.getEntriesByType('navigation')[0].responseStatus);</script>" +
                "<script>console.log('500 (control console text only; never an HTTP fact)');</script>" +
                "</body></html>");
            context.Response.StatusCode = _status;
            context.Response.ContentType = "text/html; charset=utf-8";
            context.Response.ContentLength64 = body.Length;
            try { context.Response.OutputStream.Write(body, 0, body.Length); }
            finally { context.Response.OutputStream.Close(); }
        }

        private static int FreeLoopbackPort()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            try { return ((IPEndPoint)probe.LocalEndpoint).Port; }
            finally { probe.Stop(); }
        }

        public void Dispose()
        {
            if (_listener == null) return;
            try { _listener.Stop(); }
            finally { _listener.Close(); }
        }
    }

    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Append one occurrence's lifecycle and rows to its assigned runner and retain every answer index.
    //◇   Because:    The Fact observes the declared per-runner sequence without recomputing offsets.
    internal sealed class JenkinsCourseScript
    {
        private readonly List<string> _steps;
        internal string Instance { get; }
        internal int BeginAnswerIndex { get; private set; }
        internal int ExecutionIdentityAnswerIndex { get; private set; }
        internal int EndExecutionAnswerIndex { get; private set; }
        internal int DisposeAnswerIndex { get; private set; }
        internal List<int> RowAnswerIndices { get; } = new List<int>();

        internal JenkinsCourseScript(List<string> steps, string instance, string attemptId, string invocationId, string runnerIdentity, string scriptIdentity)
        {
            _steps = steps;
            Instance = instance;
            Add(StockRunnerCase.Step("make-as", instance));
            BeginAnswerIndex = Add(StockRunnerCase.Step("call-as", instance, "BeginExecution", attemptId, "", invocationId, runnerIdentity, scriptIdentity, "", "", ""));
            ExecutionIdentityAnswerIndex = Add(StockRunnerCase.Step("call-as", instance, "ExecutionIdentity"));
        }

        internal int Row(string page, string group, string command, params string[] fields)
        {
            int row = RowAnswerIndices.Count + 1;
            int index = Add(StockRunnerCase.Step("call-as", Instance, "ExecuteAuthoredRow", page,
                row.ToString(CultureInfo.InvariantCulture), group, command, string.Join("\t", fields)));
            RowAnswerIndices.Add(index);
            return index;
        }

        internal void EstablishSessionWithColdStartTimeout(string page, string runnerId)
        {
            Row(page, runnerId, "SetOperationTimeout", "", "45000");
            Row(page, runnerId, "EstablishSession", page);
            Row(page, runnerId, "ResetOperationTimeout", "");
        }

        internal void End()
        {
            EndExecutionAnswerIndex = Add(StockRunnerCase.Step("call-as", Instance, "EndExecution"));
            DisposeAnswerIndex = Add(StockRunnerCase.Step("call-as", Instance, "Dispose"));
        }

        private int Add(string step)
        {
            _steps.Add(step);
            return _steps.Count - 1;
        }
    }

    internal sealed class JenkinsCourseRead
    {
        internal JenkinsCourseRead(string fileName, string sha256, JobLaunchResult completion)
        {
            FileName = fileName;
            Sha256 = sha256;
            Completion = completion;
        }

        internal string FileName { get; }
        internal string Sha256 { get; }
        internal JobLaunchResult Completion { get; }
    }

    internal static class JenkinsCourseReview
    {


        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Check exit 2 and silent output before decoding JSON.
        //◇   Because:    An entry refusal must retain its own classification, raw output and Job receipt.
        private static void RequireReviewSuccess(CommandRun run, string what)
        {
            if (!run.Launch.NormalCompletion) throw new InvalidOperationException(what + " did not complete normally: " + run.Describe());
            if (!run.Launch.RootExitEstablished || run.Launch.ExitCode != 0) throw new InvalidOperationException(what + " refused: " + run.Describe());
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Find the activation by execution and follow all Locate cursors.
        //◇   Because:    ExecutionIdentity omits activation. Status Page can have more results and a second exact match
        //◇               must fail as ambiguity.
        internal static string LocateActivationId(StockRunnerCase runnerCase, string executionId)
        {
            string after = null;
            string activationId = null;
            int page = 0;
            while (true)
            {
                page++;
                if (page > 10) throw new InvalidOperationException("locate pagination did not reach a complete page within 10 requests");
                var arguments = new List<string> { "--mega-review", "locate", "--execution", executionId, "--format", "json" };
                if (after != null) { arguments.Add("--after"); arguments.Add(after); }
                CommandRun located = runnerCase.Command(runnerCase.CompleteEnvironment(), arguments.ToArray());
                RequireReviewSuccess(located, "locate");
                using (JsonDocument document = JsonDocument.Parse(located.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    string status = answer.GetProperty("status").GetString();
                    if (status != "Page") throw new InvalidOperationException("locate page " + page + " is not a healthy Page: " + located.Describe());
                    foreach (JsonElement item in answer.GetProperty("items").EnumerateArray())
                    {
                        JsonElement binding = item.GetProperty("binding");
                        if (!string.Equals(binding.GetProperty("executionId").GetString(), executionId, StringComparison.Ordinal)) continue;
                        if (activationId != null) throw new InvalidOperationException("locate matched more than one binding for execution " + executionId);
                        activationId = binding.GetProperty("activationId").GetString();
                    }
                    JsonElement afterElement = answer.GetProperty("after");
                    after = afterElement.ValueKind == JsonValueKind.Null ? null : afterElement.GetString();
                }
                if (after == null) break;
            }
            if (activationId == null) throw new InvalidOperationException("locate did not resolve the activation id for execution " + executionId);
            return activationId;
        }

        //◆ Scope:        Read Rows on one bound source, allowing established groups alongside unknown groups in
        //◆               Partial/None.
        internal static List<JsonElement> RowsWithReads(StockRunnerCase runnerCase, string executionId, string activationId, string readsFolder, List<JenkinsCourseRead> reads, string copiedRoot = null)
        {
            Directory.CreateDirectory(readsFolder);
            var timeline = new List<JsonElement>();
            string after = null;
            string bound = null;
            int page = 0;
            while (true)
            {
                page++;
                if (page > 10) throw new InvalidOperationException("rows pagination did not reach a complete page within 10 requests");
                var arguments = new List<string> { "--mega-review", "rows", "--execution", executionId, "--activation", activationId, "--format", "json", "--max-items", "10", "--max-bytes", "1048576" };
                if (after != null) { arguments.Add("--after"); arguments.Add(after); }
                Dictionary<string, string> environment = runnerCase.CompleteEnvironment();
                if (copiedRoot != null) environment["MEGA_DATA_ROOT"] = copiedRoot;
                CommandRun run = runnerCase.Command(environment, arguments.ToArray());
                string fileName = "rows-" + page.ToString("000", CultureInfo.InvariantCulture) + ".json";
                string filePath = Path.Combine(readsFolder, fileName);
                File.WriteAllText(filePath, run.Output, new UTF8Encoding(false));
                reads.Add(new JenkinsCourseRead(fileName, Sha256File(filePath), run.Launch));
                RequireReviewSuccess(run, "rows");
                using (JsonDocument document = JsonDocument.Parse(run.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    string status = answer.GetProperty("status").GetString();
                    string fault = answer.GetProperty("fault").GetString();
                    if ((status != "Found" && status != "Partial") || fault != "None") throw new InvalidOperationException("rows page " + page + " is not a healthy Found/Partial, fault-None page: " + run.Describe());
                    if (answer.GetProperty("unknownExcluded").GetString() != "0") throw new InvalidOperationException("rows page " + page + " excluded an unknown row from this read: " + run.Describe());
                    JsonElement source = answer.GetProperty("source");
                    JsonElement binding = source.GetProperty("commands").GetProperty("binding");
                    if (binding.GetProperty("executionId").GetString() != executionId
                        || binding.GetProperty("activationId").GetString() != activationId)
                        throw new InvalidOperationException("rows page " + page + " returned a different execution or activation");
                    string pin = SourcePin(source);
                    if (bound == null) bound = pin;
                    else if (pin != bound) throw new InvalidOperationException("rows page " + page + " source identity changed mid-traversal: " + run.Describe());
                    JsonElement timelineElement = answer.GetProperty("timeline");
                    if (timelineElement.ValueKind != JsonValueKind.Null) foreach (JsonElement entry in timelineElement.EnumerateArray()) timeline.Add(entry.Clone());
                    JsonElement afterElement = answer.GetProperty("after");
                    after = afterElement.ValueKind == JsonValueKind.Null ? null : afterElement.GetString();
                }
                if (after == null) break;
            }
            return timeline;
        }

        //◆ Scope:
        //◆   Covers:     Read the one exact public Overview for this binding.
        //◆   Excludes:   Promoting a real pending or partial observation to Published or equating it with process
        //◆               success.
        internal static JsonElement Overview(StockRunnerCase runnerCase, string executionId, string activationId, string readsFolder, List<JenkinsCourseRead> reads)
        {
            Directory.CreateDirectory(readsFolder);
            CommandRun run = runnerCase.Command(runnerCase.CompleteEnvironment(),
                new[] { "--mega-review", "overview", "--execution", executionId, "--activation", activationId, "--format", "json" });
            string filePath = Path.Combine(readsFolder, "overview.json");
            File.WriteAllText(filePath, run.Output, new UTF8Encoding(false));
            reads.Add(new JenkinsCourseRead("overview.json", Sha256File(filePath), run.Launch));
            RequireReviewSuccess(run, "overview");
            using (JsonDocument document = JsonDocument.Parse(run.Output))
            {
                return document.RootElement.GetProperty("answer").Clone();
            }
        }

        //◆ Invariant:    Follow Partial/Capacity only with a new cursor and the same source. Require terminal
        //◆               Found/None with no cursor.
        internal static List<JsonElement> Series(StockRunnerCase runnerCase, string executionId, string activationId, string readsFolder, List<JenkinsCourseRead> reads)
        {
            Directory.CreateDirectory(readsFolder);
            var samples = new List<JsonElement>();
            var seenContinuations = new HashSet<string>(StringComparer.Ordinal);
            string after = null;
            string bound = null;
            int page = 0;
            while (true)
            {
                page++;
                if (page > 10) throw new InvalidOperationException("series pagination did not reach a complete page within 10 requests");
                var arguments = new List<string> { "--mega-review", "series", "--execution", executionId, "--activation", activationId, "--format", "json", "--max-items", "100", "--max-bytes", "1048576" };
                if (after != null) { arguments.Add("--after"); arguments.Add(after); }
                CommandRun run = runnerCase.Command(runnerCase.CompleteEnvironment(), arguments.ToArray());
                string fileName = "series-" + page.ToString("000", CultureInfo.InvariantCulture) + ".json";
                string filePath = Path.Combine(readsFolder, fileName);
                File.WriteAllText(filePath, run.Output, new UTF8Encoding(false));
                reads.Add(new JenkinsCourseRead(fileName, Sha256File(filePath), run.Launch));
                RequireReviewSuccess(run, "series");
                using (JsonDocument document = JsonDocument.Parse(run.Output))
                {
                    JsonElement answer = document.RootElement.GetProperty("answer");
                    string status = answer.GetProperty("status").GetString();
                    string fault = answer.GetProperty("fault").GetString();
                    JsonElement afterElement = answer.GetProperty("after");
                    string next = afterElement.ValueKind == JsonValueKind.Null ? null : afterElement.GetString();
                    bool found = status == "Found" && fault == "None";
                    bool bounded = status == "Partial" && fault == "Capacity" && next != null;
                    if ((!found && !bounded) || (next != null && (next.Length == 0 || !seenContinuations.Add(next))))
                        throw new InvalidOperationException("series page " + page + " cannot complete or advance the traversal: " + run.Describe());
                    string pin = SourcePin(answer.GetProperty("source"));
                    if (bound == null) bound = pin;
                    else if (pin != bound) throw new InvalidOperationException("series page " + page + " source identity changed mid-traversal: " + run.Describe());
                    foreach (JsonElement sample in answer.GetProperty("samples").EnumerateArray()) samples.Add(sample.Clone());
                    after = next;
                }
                if (after == null) break;
            }
            return samples;
        }

        private static string SourcePin(JsonElement source)
        {
            JsonElement commands = source.GetProperty("commands");
            JsonElement evidence = source.GetProperty("evidence");
            JsonElement binding = commands.GetProperty("binding");
            return string.Join("|",
                commands.GetProperty("sourceId").GetString(), commands.GetProperty("end").GetString(),
                commands.GetProperty("lastSequence").GetString(), commands.GetProperty("chainDigest").GetString(),
                evidence.ValueKind == JsonValueKind.Null ? "-" : evidence.GetProperty("sourceId").GetString(),
                evidence.ValueKind == JsonValueKind.Null ? "-" : evidence.GetProperty("end").GetString(),
                evidence.ValueKind == JsonValueKind.Null ? "-" : evidence.GetProperty("lastSequence").GetString(),
                evidence.ValueKind == JsonValueKind.Null ? "-" : evidence.GetProperty("chainDigest").GetString(),
                source.GetProperty("final").GetBoolean().ToString(),
                binding.GetProperty("executionId").GetString(), binding.GetProperty("activationId").GetString());
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     The public Jenkins evidence text representation.
        //◇   Fact:       Decode a plain string or a utf16le-base64 tagged value to the exact original text.
        internal static string DecodeText(JsonElement value)
        {
            if (value.ValueKind == JsonValueKind.Null) return null;
            if (value.ValueKind == JsonValueKind.String) return value.GetString();
            byte[] bytes = Convert.FromBase64String(value.GetProperty("data").GetString());
            var chars = new char[bytes.Length / 2];
            for (int i = 0; i < chars.Length; i++) chars[i] = (char)(bytes[2 * i] | (bytes[2 * i + 1] << 8));
            return new string(chars);
        }

        private static string Sha256File(string path)
        {
            using (SHA256 hash = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
            {
                byte[] bytes = hash.ComputeHash(stream);
                var text = new StringBuilder(bytes.Length * 2);
                foreach (byte b in bytes) text.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return text.ToString();
            }
        }
    }

    internal static class JenkinsCourseReport
    {
        internal static CommandRun Run(string toolPath, string inputFile, string outputDirectory, string jsonLibraryDirectory, string jsonCompatibilityFile, string root, IDictionary<string, string> environment, int timeoutMs)
        {
            string command = "powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + toolPath
                + "\" -Mode Report -InputFile \"" + inputFile + "\" -OutputDirectory \"" + outputDirectory
                + "\" -JsonLibraryDirectory \"" + jsonLibraryDirectory + "\" -UnsafeCompatibilityFile \"" + jsonCompatibilityFile + "\"";
            string stdout = Path.Combine(root, "jenkins-evidence-report.out");
            string stderr = Path.Combine(root, "jenkins-evidence-report.err");
            JobLaunchResult launch = JobLaunch.RunWithEnvironment(command, root, environment, stdout, stderr, timeoutMs);
            return new CommandRun(launch, File.ReadAllText(stdout), File.ReadAllText(stderr));
        }
    }

    internal static class JenkinsCourseCompletion
    {
        internal static System.Text.Json.Nodes.JsonObject Of(JobLaunchResult launch)
        {
            var completion = new System.Text.Json.Nodes.JsonObject
            {
                ["normalCompletion"] = launch.NormalCompletion,
                ["exitKnown"] = launch.RootExitEstablished,
                ["exitCode"] = launch.RootExitEstablished ? (System.Text.Json.Nodes.JsonNode)launch.ExitCode : null,
                ["timedOut"] = launch.TimedOut,
                ["forcedCleanup"] = launch.ForcedCleanup,
                ["cleanupConfirmed"] = launch.CleanupConfirmed,
                ["liveMembers"] = launch.LiveMembers.ToString(CultureInfo.InvariantCulture),
                ["launcherConsoleAttached"] = launch.LauncherConsoleAttached,
            };
            return completion;
        }
    }
}
