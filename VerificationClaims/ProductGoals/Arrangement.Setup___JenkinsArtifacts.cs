// ◆ Controlled public-format inputs and owned calls of the real repository evidence tool. This implements no
//   report, HTTP interpretation, query or comparison; those belong solely to Invoke-JenkinsEvidence.ps1.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] Offline format corpus only. These declared observations are not stored Mega records, native HTTP,
    //   a FitNesse verdict, or a three-runner course. Each instance owns fresh files and every command's Job.
    internal sealed class JenkinsArtifactCase
    {
        private readonly string _root, _tool, _toolHash, _libraries, _compatibility;
        private int _calls;
        internal readonly List<JobLaunchResult> Jobs = new List<JobLaunchResult>();

        internal JenkinsArtifactCase()
        {
            _tool = RequiredFile("MEGA_TEST_JENKINS_TOOL");
            _toolHash = Environment.GetEnvironmentVariable("MEGA_TEST_JENKINS_TOOL_SHA256");
            if (_toolHash == null || Hash(_tool) != _toolHash) throw new InvalidDataException("the independently bound repository tool hash is absent or differs");
            _libraries = Environment.GetEnvironmentVariable("MEGA_TEST_JENKINS_JSON_LIB");
            _compatibility = RequiredFile("MEGA_TEST_JENKINS_JSON_COMPAT");
            if (string.IsNullOrEmpty(_libraries) || !Path.IsPathRooted(_libraries) || !Directory.Exists(_libraries)) throw new InvalidDataException("explicit JSON library folder is required");
            _root = Path.Combine(Path.GetTempPath(), "jenkins-tool-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
            Console.WriteLine("jenkins-tool-case-root: " + _root);
            Input = new JsonObject
            {
                ["schema"] = "mega.jenkins-evidence.input", ["schemaVersion"] = 1,
                ["context"] = new JsonObject
                {
                    ["campaignId"] = "controlled-campaign", ["controllerId"] = "controlled-controller", ["runId"] = "controlled-run",
                    ["jobFullName"] = "controlled", ["buildNumber"] = "1", ["buildUrl"] = "http://127.0.0.1:4179/job/controlled/1/",
                    ["sourceCommit"] = new string('1', 40), ["profileId"] = "controlled-profile", ["policySha256"] = new string('2', 64),
                    ["provenance"] = "OFFLINE_PUBLIC_FORMAT_CORPUS_NOT_NATIVE_HTTP", ["stimulusId"] = "baseline"
                },
                ["course"] = new JsonObject { ["scope"] = "offline format inputs", ["overlapProved"] = false },
                ["occurrences"] = new JsonArray()
            };
        }

        internal JsonObject Input { get; }
        internal string Root { get { return _root; } }
        internal string Facts(string output) { return Path.Combine(_root, output, "run", Input["context"]["runId"].GetValue<string>(), "facts.json"); }
        internal JsonObject Occurrence(int index) { return Input["occurrences"][index].AsObject(); }
        internal JsonObject Rows(int index) { return Read(Path.Combine(_root, "rows-" + index + ".json")).AsObject(); }

        // [Constraint] A complete known-schema reserved payload is also cloned under console.log, unchanged. That
        //   negative distinguishes strict Kind ownership from rejection of an incomplete JSON lookalike.
        internal void Add(string identity, JsonNode originalName, string assertion = "Passed")
        {
            int index = Input["occurrences"].AsArray().Count;
            string execution = "execution-" + identity, activation = "activation-" + identity;
            var references = new JsonObject { ["run"] = "external-run", ["test"] = Copy(originalName), ["attempt"] = "external-" + identity };
            var binding = new JsonObject { ["root"] = new JsonObject { ["path"] = "C:\\controlled-public-data" }, ["executionId"] = execution, ["activationId"] = activation };
            var response500 = Response(500, 1, "http://127.0.0.1:12345/error");
            var response503 = Response(503, 2, "http://127.0.0.1:12345/unavailable");
            string message500 = response500.ToJsonString(), message503 = response503.ToJsonString();
            var diagnostics = new JsonArray
            {
                Diagnostic("mega.http.collection.v1", Marker(false, 2, Encoding.UTF8.GetByteCount(message500 + message503) + 2 * Encoding.UTF8.GetByteCount("mega.http.response.v1")).ToJsonString()),
                Diagnostic("mega.http.response.v1", message500), Diagnostic("mega.http.response.v1", message503),
                Diagnostic("console.log", message500),
                Diagnostic("mega.http.collection.v1", Marker(true, 2, Encoding.UTF8.GetByteCount(message500 + message503) + 2 * Encoding.UTF8.GetByteCount("mega.http.response.v1")).ToJsonString())
            };
            var command = new JsonObject
            {
                ["admission"] = new JsonObject { ["reference"] = new JsonObject { ["executionId"] = execution, ["admissionId"] = "admission-" + identity, ["sequence"] = "9223372036854775807" }, ["meaning"] = null, ["classification"] = "ContinuationPermitted", ["started"] = Observation(100), ["revision"] = "1" },
                ["stage"] = "Completed", ["issuance"] = null, ["result"] = new JsonObject { ["kind"] = assertion == "Failed" ? "Failed" : "Succeeded", ["providerCode"] = "controlled" },
                ["uncertainty"] = "None", ["continuation"] = "Continue", ["softFailureCount"] = assertion == "Failed" ? 1 : 0, ["revision"] = "2",
                ["observations"] = new JsonObject { ["providerCode"] = "controlled", ["details"] = new JsonArray(), ["diagnostics"] = diagnostics, ["diagnosticsCollection"] = "Observed", ["polls"] = new JsonArray(), ["session"] = new JsonObject { ["sessionId"] = "session-1", ["occurrence"] = 1 }, ["effectStarted"] = null, ["effectObserved"] = true, ["completionObserved"] = true, ["elapsedTicks"] = "-9223372036854775808", ["observed"] = Observation(200) }
            };
            var rows = Envelope("rows", new JsonObject { ["binding"] = Copy(binding), ["filter"] = null, ["maxItems"] = 20, ["continuation"] = null }, new JsonObject { ["status"] = "Found", ["applied"] = null, ["final"] = true, ["timeline"] = new JsonArray(new JsonObject { ["kind"] = "Command", ["command"] = command, ["lifecycle"] = null }), ["index"] = new JsonArray(), ["jobs"] = new JsonArray(), ["triggers"] = new JsonArray(), ["gaps"] = new JsonArray(), ["unknownExcluded"] = 0, ["continuation"] = null });
            command["observations"]["observed"]["utcDisposition"] = "Observed";
            JsonNode concludedObservations = command["observations"];
            command["observations"] = null;
            command["result"] = new JsonObject { ["kind"] = assertion == "Failed" ? "Failed" : "Succeeded", ["observations"] = concludedObservations };
            rows["answer"]["timeline"].AsArray().Add(new JsonObject { ["kind"] = "Lifecycle", ["command"] = null, ["lifecycle"] = new JsonObject { ["source"] = Observation(180), ["ownClosureBegan"] = Observation(150), ["closureScope"] = "Execution", ["closureTarget"] = new JsonObject { ["sessionId"] = "session-1", ["occurrence"] = 1 }, ["session"] = new JsonObject { ["sessionId"] = "session-1", ["occurrence"] = 1 }, ["identity"] = "controlled-loss", ["kind"] = "BoundaryObservation", ["boundary"] = "RuntimeHost", ["observation"] = "Disconnected", ["effect"] = "None", ["delivery"] = "Delivered", ["participantId"] = "runtime-1", ["participant"] = new JsonObject { ["pid"] = 1234, ["startTime"] = "2026-01-02T03:04:05.0000000+03:00", ["role"] = "runtime-host" }, ["command"] = Copy(command["admission"]["reference"]), ["observed"] = Observation(190), ["authorityEnd"] = null, ["revision"] = "3" } });
            rows["answer"]["gaps"].AsArray().Add(new JsonObject { ["gapId"] = "controlled-gap", ["obligation"] = null, ["requirement"] = "Required", ["kind"] = "Degraded", ["stage"] = "sample", ["from"] = Observation(181), ["to"] = Observation(182), ["diagnostics"] = "controlled observation gap" });
            JsonObject later = Sample(300, false); later["observed"]["clockDomain"] = "third-clock"; later["observed"]["utcDisposition"] = "Observed"; later["observed"]["utcBefore"] = "2026-01-02T03:04:07.0000000+03:00"; later["observed"]["utcAfter"] = "2026-01-02T03:04:08.0000000+03:00"; later["cpuPercent"]["recordedValue"] = "0";
            var series = Envelope("series", new JsonObject { ["binding"] = Copy(binding), ["expected"] = new JsonObject { ["count"] = "3", ["sha256"] = new string('5', 64), ["revision"] = "1" }, ["fromIndex"] = "0", ["maxItems"] = 20 }, new JsonObject { ["status"] = "Read", ["unavailable"] = "None", ["samples"] = new JsonArray(Sample(180, false), Sample(190, true), later), ["total"] = "3", ["exhausted"] = true });
            var overview = Envelope("overview", new JsonObject { ["binding"] = Copy(binding) }, new JsonObject { ["status"] = "Found", ["readiness"] = new JsonObject { ["kind"] = "Published", ["pending"] = new JsonArray(), ["pendingJobs"] = new JsonArray(), ["failure"] = null, ["unavailable"] = "None" }, ["overview"] = new JsonObject { ["spine"] = new JsonObject { ["executionId"] = execution, ["externalReferences"] = references, ["terminal"] = new JsonObject { ["identity"] = "terminal-" + identity, ["outcome"] = assertion == "Failed" ? "Failed" : "Succeeded", ["admittedThroughSequence"] = "9223372036854775807", ["revision"] = "1", ["observed"] = null, ["basis"] = null }, ["series"] = null, ["policy"] = null, ["completeness"] = "Complete", ["coverageLimits"] = new JsonArray() }, ["counts"] = null, ["sourceManifestDigest"] = null, ["foundationDigest"] = null }, ["live"] = null, ["final"] = true });
            Write("rows-" + index + ".json", rows); Write("overview-" + index + ".json", overview); Write("series-" + index + ".json", series);
            var failures = new JsonArray();
            if (assertion == "Failed") failures.Add(new JsonObject { ["code"] = "known-value-mismatch", ["rowSequence"] = "9223372036854775807", ["expected"] = "ready", ["actual"] = "different" });
            Input["occurrences"].AsArray().Add(new JsonObject
            {
                ["occurrenceId"] = identity, ["testName"] = Copy(originalName), ["caseProfile"] = new JsonObject { ["variantId"] = "same-logical-case", ["oracleSha256"] = new string('3', 64), ["parametersSha256"] = new string('4', 64) },
                ["runnerId"] = "runner-" + index, ["iteration"] = "1", ["attemptId"] = "attempt-" + identity, ["invocationId"] = "invocation-" + identity, ["externalRun"] = "external-run", ["externalAttempt"] = "external-" + identity, ["executionId"] = execution, ["activationId"] = activation,
                ["assertion"] = new JsonObject { ["status"] = assertion, ["failures"] = failures }, ["fitSharp"] = new JsonObject { ["exitKnown"] = true, ["exitCode"] = 0 }, ["process"] = Completion(),
                ["reads"] = new JsonArray(ReadInput("overview-" + index + ".json"), ReadInput("rows-" + index + ".json"), ReadInput("series-" + index + ".json")),
                ["evidence"] = new JsonArray(new JsonObject { ["role"] = "FailureVideo", ["status"] = "Unavailable", ["readIndex"] = null, ["path"] = null, ["reason"] = "controlled input has no qualified media bytes" })
            });
        }

        internal void SetRows(int index, JsonObject rows)
        {
            string file = "rows-" + index + ".json";
            Write(file, rows);
            Occurrence(index)["reads"][1]["sha256"] = Hash(Path.Combine(_root, file));
        }
        internal void AddRowsPage(int index, string file, JsonObject rows)
        {
            Write(file, rows); Occurrence(index)["reads"].AsArray().Add(ReadInput(file));
        }
        internal void SetRowsText(int index, string body)
        {
            string file = "rows-" + index + ".json";
            File.WriteAllText(Path.Combine(_root, file), body, new UTF8Encoding(false, true));
            Occurrence(index)["reads"][1]["sha256"] = Hash(Path.Combine(_root, file));
        }
        internal void SetOverview(int index, JsonObject overview)
        {
            string file = "overview-" + index + ".json"; Write(file, overview);
            Occurrence(index)["reads"][0]["sha256"] = Hash(Path.Combine(_root, file));
        }
        internal CommandRun Report(string output)
        {
            string input = Path.Combine(_root, "input-" + output + ".json");
            File.WriteAllText(input, Input.ToJsonString(), new UTF8Encoding(false, true));
            return Run("Report", "-InputFile", input, "-OutputDirectory", Path.Combine(_root, output));
        }
        internal CommandRun Query(string output, params string[] selection)
        {
            var arguments = new List<string> { "-FactsFile", Facts(output) }; arguments.AddRange(selection);
            return Run("Query", arguments.ToArray());
        }
        internal CommandRun QueryInput(params string[] selection)
        {
            string input = Path.Combine(_root, "query-input.json");
            File.WriteAllText(input, Input.ToJsonString(), new UTF8Encoding(false, true));
            var arguments = new List<string> { "-InputFile", input }; arguments.AddRange(selection);
            return Run("Query", arguments.ToArray());
        }
        internal CommandRun CompareFiles(string current, string prior)
        {
            return Run("Compare", "-FactsFile", current, "-BaselineFactsFile", prior);
        }
        internal JsonNode Read(string path) { return JsonNode.Parse(File.ReadAllText(path, new UTF8Encoding(false, true))); }

        private CommandRun Run(string mode, params string[] arguments)
        {
            if (Hash(_tool) != _toolHash) throw new InvalidDataException("source-bound tool changed during the case");
            string prefix = Path.Combine(_root, "call-" + (++_calls).ToString(CultureInfo.InvariantCulture));
            string image = Path.Combine(Environment.GetEnvironmentVariable("SystemRoot"), "System32", "WindowsPowerShell", "v1.0", "powershell.exe");
            var command = new StringBuilder(Quote(image) + " -NoProfile -ExecutionPolicy Bypass -File " + Quote(_tool) + " -Mode " + mode);
            foreach (string argument in arguments) command.Append(' ').Append(Quote(argument));
            command.Append(" -JsonLibraryDirectory ").Append(Quote(_libraries)).Append(" -UnsafeCompatibilityFile ").Append(Quote(_compatibility));
            var environment = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "SystemRoot", Environment.GetEnvironmentVariable("SystemRoot") }, { "windir", Environment.GetEnvironmentVariable("windir") },
                { "SystemDrive", Environment.GetEnvironmentVariable("SystemDrive") }, { "TEMP", _root }, { "TMP", _root }
            };
            JobLaunchResult job = JobLaunch.RunWithEnvironment(command.ToString(), _root, environment, prefix + ".out", prefix + ".err", 60000);
            Jobs.Add(job);
            return new CommandRun(job, File.Exists(prefix + ".out") ? File.ReadAllText(prefix + ".out", Encoding.UTF8) : "", File.Exists(prefix + ".err") ? File.ReadAllText(prefix + ".err", Encoding.UTF8) : "");
        }
        private JsonObject ReadInput(string file) { return new JsonObject { ["path"] = file, ["sha256"] = Hash(Path.Combine(_root, file)), ["completion"] = Completion() }; }
        private void Write(string file, JsonNode value) { File.WriteAllText(Path.Combine(_root, file), value.ToJsonString(), new UTF8Encoding(false, true)); }
        private static JsonNode Copy(JsonNode value) { return value == null ? null : value.DeepClone(); }
        private static JsonObject Completion() { return new JsonObject { ["normalCompletion"] = true, ["exitKnown"] = true, ["exitCode"] = 0, ["timedOut"] = false, ["forcedCleanup"] = false, ["cleanupConfirmed"] = true, ["liveMembers"] = "0", ["launcherConsoleAttached"] = true }; }
        private static JsonObject Envelope(string view, JsonObject request, JsonObject answer) { return new JsonObject { ["schema"] = "mega.offline-review", ["schemaVersion"] = 1, ["view"] = view, ["request"] = request, ["entryExit"] = 0, ["answer"] = answer }; }
        private static JsonObject Identity() { return new JsonObject { ["version"] = 1, ["sessionId"] = "session-1", ["sessionOccurrence"] = 1, ["windowOrdinal"] = 1, ["association"] = "operation" }; }
        private static JsonObject Observation(long tick, string domain = "controlled-clock") { return new JsonObject { ["clockDomain"] = domain, ["sourceKnown"] = true, ["sourceTick"] = tick.ToString(CultureInfo.InvariantCulture), ["receiptTick"] = (tick + 10).ToString(CultureInfo.InvariantCulture), ["utcDisposition"] = "Unavailable", ["utcBefore"] = "2026-01-02T03:04:05.0000000+03:00", ["utcAfter"] = "2026-01-02T03:04:06.0000000+03:00", ["shape"] = "Point", ["precisionTicks"] = "1" }; }
        private static JsonObject Measured(string disposition, string unit, string raw) { return new JsonObject { ["disposition"] = disposition, ["unit"] = unit, ["recordedValue"] = raw }; }
        private static JsonObject Sample(long tick, bool unavailable)
        {
            return new JsonObject
            {
                ["cpuPercent"] = Measured(unavailable ? "Unavailable" : "Observed", "percent-of-machine", unavailable ? "987.75" : "12.5"),
                ["cpuBusyTime"] = Measured("Observed", "tick100ns", "100"), ["cpuCapacityTime"] = Measured("Observed", "tick100ns", "1000"),
                ["memoryInUseBytes"] = Measured("Observed", "byte", unavailable ? "9007199254740993" : "9007199254740992"),
                ["memoryAvailableBytes"] = Measured("Unavailable", "byte", "9999"), ["freeDiskBytes"] = Measured("Absent", "byte", "9223372036854775807"),
                ["own"] = new JsonArray(new JsonObject { ["process"] = new JsonObject { ["pid"] = 1234, ["startTime"] = "2026-01-02T03:04:05.0000000+03:00", ["scope"] = new JsonObject { ["scopeId"] = "controlled-scope", ["kind"] = "Execution" } }, ["cpuPercentOfMachine"] = Measured("Observed", "percent-of-machine", "1.25"), ["processorTime"] = Measured("Unavailable", "tick100ns", "9223372036854775807"), ["privateBytes"] = Measured("Observed", "byte", "9007199254740993"), ["ioReadBytes"] = Measured("Absent", "byte", "1234"), ["ioWriteBytes"] = Measured("Observed", "byte", "5678") }),
                ["observed"] = Observation(tick, unavailable ? "another-clock" : "controlled-clock")
            };
        }
        internal static JsonObject Response(int status, int ordinal, string endpoint)
        {
            JsonObject value = Identity(); value["responseOrdinal"] = ordinal; value["status"] = status; value["endpoint"] = endpoint; value["endpointOmittedBytes"] = 0; value["endpointComplete"] = true; value["method"] = "GET"; value["methodOmittedBytes"] = 0; value["resourceType"] = "Fetch"; value["resourceTypeOmittedBytes"] = 0; value["requestId"] = null; value["requestIdOmittedBytes"] = 0; return value;
        }
        internal static JsonObject Diagnostic(string kind, string message) { return new JsonObject { ["kind"] = kind, ["message"] = message, ["omittedBytes"] = 0, ["observed"] = null }; }
        private static JsonObject Marker(bool end, int retained, int bytes)
        {
            JsonObject value = Identity(); value["phase"] = end ? "end" : "begin"; value["previousWindowOrdinal"] = 0; value["limitResponses"] = 128; value["limitBytes"] = 131072; value["byteUnit"] = "utf8"; value["reservedMarkerBytes"] = 8192; value["attached"] = true;
            if (end) { value["receivedCallbacks"] = 3; value["retained"] = retained; value["dropped"] = 0; value["malformed"] = 0; value["excludedNonHttp"] = 0; value["excludedByStatus"] = 1; value["retainedBytes"] = bytes; value["lastResponseOrdinal"] = 3; value["callbacksAtCut"] = 0; value["countsExact"] = true; value["interrupted"] = false; value["timeKnown"] = false; value["closeReason"] = "returned-snapshot"; }
            return value;
        }
        private static string Hash(string path) { using (SHA256 sha = SHA256.Create()) using (FileStream file = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant(); }
        private static string RequiredFile(string name) { string value = Environment.GetEnvironmentVariable(name); if (string.IsNullOrEmpty(value) || !Path.IsPathRooted(value) || !File.Exists(value)) throw new InvalidDataException("required explicit file: " + name); return value; }
        private static string Quote(string value)
        {
            var text = new StringBuilder("\""); int slashes = 0;
            foreach (char character in value) { if (character == '\\') { slashes++; continue; } if (character == '"') text.Append('\\', slashes * 2 + 1); else text.Append('\\', slashes); text.Append(character); slashes = 0; }
            return text.Append('\\', slashes * 2).Append('"').ToString();
        }
    }
}
