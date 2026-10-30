// ◆ The finite desktop Jenkins course: three persistent stock Slim runners, ten authored scripts, owned loopback
//   applications and public shipping JSON/export calls. The repository evidence tool alone interprets HTTP/reports.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] No product factory, private record or Recovery access. Every product observation is a real Slim
    //   answer or a complete shipping CLI envelope. Report/Query invoke the source/hash-bound data-only tool.
    //   Per-lane runtime roots override the existing complete environment; deployment/default roots stay retained.
    internal sealed class JenkinsCourse
    {
        private readonly string _root, _stage, _workspace, _tool, _jsonLibrary, _compatibility, _nonce;
        private readonly Stopwatch _budget = Stopwatch.StartNew();
        private readonly DateTimeOffset _outerCourseCut;
        private readonly List<Lane> _lanes = new List<Lane>();
        private readonly List<string> _gateFailures = new List<string>();
        private readonly List<JobLaunchResult> _jobs = new List<JobLaunchResult>();
        private readonly JsonObject _input;
        private readonly JsonObject _course = new JsonObject();
        private readonly JsonArray _overlap = new JsonArray();
        private int _toolCalls;
        private bool _finished;
        private readonly string _policy;
        internal readonly List<JenkinsCourseOccurrence> Occurrences = new List<JenkinsCourseOccurrence>();
        internal IReadOnlyList<string> GateFailures { get { return _gateFailures; } }
        internal bool ReportCompleted { get; private set; }
        internal bool Red { get; }
        internal string FactsPath { get; private set; }
        internal string Root { get { return _root; } }
        internal static readonly string[] Names = {
            "Jenkins.Basic.EstablishReadEnd", "Jenkins.Fields <&> \"雪🙂\"", "Jenkins.Action.RevealThenWait",
            "Jenkins.Table.NamedRowAndEmptyKey", "Jenkins.Wait.NeutralExpiryThenProgress", "Jenkins.Session.EndThenReestablish",
            "Jenkins.HTTP.PassedTestObserved500", "Jenkins.HTTP.Exact500Versus5xx", "Jenkins.HTTP.EstablishAndIdleCarry",
            "Jenkins.Assertion.Http200AndConsole500" };

        internal JenkinsCourse()
        {
            _outerCourseCut = DateTimeOffset.Parse(Required("MEGA_JENKINS_COURSE_BOUND_UTC"), CultureInfo.InvariantCulture);
            Red = Required("MEGA_JENKINS_STIMULUS") == "red";
            if (!Red && Required("MEGA_JENKINS_STIMULUS") != "green") throw new InvalidDataException("green or red stimulus required");
            _stage = RequiredDirectory("MEGA_TEST_STAGE_ROOT");
            _workspace = RequiredDirectory("MEGA_JENKINS_WORKSPACE");
            _tool = RequiredFile("MEGA_TEST_JENKINS_TOOL");
            if (Hash(_tool) != Required("MEGA_TEST_JENKINS_TOOL_SHA256")) throw new InvalidDataException("repository tool hash differs");
            if (Hash(Path.Combine(_stage, "stage-manifest.json")) != Required("MEGA_TEST_STAGE_MANIFEST_SHA256")) throw new InvalidDataException("stage manifest hash differs");
            _jsonLibrary = RequiredDirectory("MEGA_TEST_JENKINS_JSON_LIB"); _compatibility = RequiredFile("MEGA_TEST_JENKINS_JSON_COMPAT");
            _root = ShippingRuntimeCommand.NewDirectory(Path.GetTempPath().TrimEnd('\\'), 16, "jc-");
            Plain(_root); _nonce = Guid.NewGuid().ToString("N");
            string[] terms = StockRunnerCase.EvidenceSettings.Where(t => t != "end").Concat(new[] {
                "obligation=VerificationStills,Required,run", "obligation=ResourceSeries,Required,run",
                "obligation=FailureVideo,Required,ContinuedFailure", "end" }).ToArray();
            _policy = string.Join("\n", terms) + "\n";
            WriteNew(Path.Combine(_root, "policy.txt"), _policy);
            _input = new JsonObject { ["schema"] = "mega.jenkins-evidence.input", ["schemaVersion"] = 1,
                ["context"] = new JsonObject { ["campaignId"] = Required("MEGA_JENKINS_CAMPAIGN_ID"), ["controllerId"] = Required("MEGA_JENKINS_CONTROLLER_ID"),
                    ["runId"] = Required("MEGA_JENKINS_RUN_ID"), ["jobFullName"] = Required("JOB_NAME"), ["buildNumber"] = Required("BUILD_NUMBER"),
                    ["buildUrl"] = Required("BUILD_URL"), ["sourceCommit"] = Required("MEGA_JENKINS_SOURCE_COMMIT"),
                    ["profileId"] = "desktop-stock2022-json-http-course-v1", ["policySha256"] = Hash(Path.Combine(_root, "policy.txt")),
                    ["provenance"] = "DesktopLoopbackApplication_StockFitSharp2022_SlimClient_NotCompanyFitNesse", ["stimulusId"] = Red ? "red-T10-text-on-200" : "green" },
                ["course"] = _course, ["occurrences"] = new JsonArray() };
            _course["overlap"] = _overlap; _course["retainedRoot"] = _root; _course["stageManifestSha256"] = Required("MEGA_TEST_STAGE_MANIFEST_SHA256");
            _course["mediaDecode"] = "OwedRootPostCourseGate_QualifiedExportsAreNotDecodedContent";
            _course["limits"] = new JsonArray("FinalUnpersistedIdleCrashTailUnknown", "NoCommandCausality", "NoCompanyFitNesseVerdict", "ActualJenkinsResultPendingCompletedBuildAPI");
            Progress("constructed; no controller/browser/runner has been started by construction");
        }

        internal void Run(Action<JenkinsCourseOccurrence> oracle)
        {
            try
            {
                int[][] schedule = Red ? new[] { new[] { 2, 4 }, new[] { 7, 8 }, new[] { 9, 10 } } : new[] { new[] { 1, 2, 3, 4 }, new[] { 5, 6, 7, 8 }, new[] { 9, 10, 2, 7 } };
                VerifyStage();
                for (int n = 0; n < 3; n++) PrepareLane((char)('A' + n), schedule[n]);
                foreach (Lane lane in _lanes)
                {
                    if (Remaining() < 420000) throw new TimeoutException("course bound cannot fit a new existing420s Slim owner");
                    Lane captured = lane;
                    lane.Task = Task.Run(() => captured.Live.Run(captured.Environment, report => captured.Report = report, captured.Steps.ToArray()));
                }
                try { ObserveOverlapAndRelease(); }
                finally { foreach (Lane lane in _lanes) { lane.Application.ReleaseIdle(); WriteBarrier(lane); } }
                if (!Task.WaitAll(_lanes.Select(l => l.Task).ToArray(), Math.Min(450000, Remaining()))) throw new TimeoutException("three owned Slim calls have not returned; outer process watchdog remains authoritative");
                foreach (Lane lane in _lanes)
                {
                    lane.Run = lane.Task.GetAwaiter().GetResult(); _jobs.Add(lane.Run.Launch);
                    _course["lane" + lane.Id]["completedDriverReport"] = new JsonArray(lane.Run.Report.Select(line => (JsonNode)JsonValue.Create(line)).ToArray());
                    _course["lane" + lane.Id]["fitSharpExit"] = lane.Run.RunnerExit;
                    _course["lane" + lane.Id]["driverDrainObserved"] = lane.Run.Drained;
                    if (!Healthy(lane.Run.Launch) || lane.Run.Transport != null || lane.Run.RunnerExit != "0" || !lane.Run.Drained) Gate("stock runner/process completion", lane.Run.Describe());
                    foreach (JenkinsCourseOccurrence occurrence in lane.Occurrences)
                    {
                        occurrence.SlimAnswers = lane.Run.Answers.Skip(occurrence.AnswerOffset).Take(occurrence.RowCount + 4).ToArray();
                        occurrence.Input["fitSharp"] = new JsonObject { ["exitKnown"] = lane.Run.RunnerExit != "none" && lane.Run.RunnerExit != null,
                            ["exitCode"] = lane.Run.RunnerExit == null || lane.Run.RunnerExit == "none" ? (JsonNode)null : JsonValue.Create(int.Parse(lane.Run.RunnerExit, CultureInfo.InvariantCulture)) };
                        occurrence.Input["process"] = Completion(lane.Run.Launch);
                        Collect(lane, occurrence);
                    }
                }
                SaveInput();
                foreach (JenkinsCourseOccurrence occurrence in Occurrences)
                {
                    occurrence.Http500 = Query(occurrence.Name, "-HttpStatus", "500");
                    occurrence.Http5xx = Query(occurrence.Name, "-Http5xx");
                    if (occurrence.Script == 7) occurrence.EndpointQuery = Query(occurrence.Name, "-HttpStatus", "500", "-Endpoint", occurrence.Origin + "/error500");
                    if (occurrence.Script == 8) occurrence.EndpointQuery = Query(occurrence.Name, "-HttpStatus", "500", "-Endpoint", occurrence.Origin + "/repeat500");
                    if (occurrence.Script == 9) occurrence.EndpointQuery = Query(occurrence.Name, "-HttpStatus", "500", "-Endpoint", occurrence.Origin + "/idle500");
                    try { oracle(occurrence); occurrence.Input["assertion"]["status"] = "Passed"; }
                    catch (Xunit.Sdk.XunitException failure)
                    {
                        occurrence.AssertionFailure = failure; occurrence.Input["assertion"]["status"] = "Failed";
                        occurrence.Input["assertion"]["failures"].AsArray().Add(new JsonObject { ["code"] = "independent-course-oracle", ["rowSequence"] = occurrence.Script == 10 ? "3" : null, ["expected"] = "approved authored script oracle", ["actual"] = failure.Message });
                    }
                }
            }
            catch (Exception failure) { Gate("automation", failure.ToString()); }
        }

        private Lane PrepareLane(char id, int[] scripts)
        {
            string laneRoot = Path.Combine(_root, id.ToString()); Directory.CreateDirectory(laneRoot); Plain(laneRoot);
            string data = Path.Combine(laneRoot, "d"), publication = Path.Combine(laneRoot, "p"), temp = Path.Combine(laneRoot, "t");
            foreach (string path in new[] { data, publication, temp }) { if (Directory.Exists(path) || File.Exists(path)) throw new IOException("owned lane collision: " + path); Directory.CreateDirectory(path); Plain(path); }
            if (publication.Length > 46) throw new InvalidDataException("lane publication path exceeds accepted producing profile");
            var live = new StockRunnerCase(Path.Combine(_stage, "runner"), Path.Combine(_stage, "Exposes_FitSharpFixture.Entry"), Path.Combine(_stage, "Runs_RuntimeCommands.Entry", ShippingRuntimeCommand.Executable));
            var environment = live.CompleteEnvironment();
            environment["MEGA_DATA_ROOT"] = data; environment["MEGA_PUBLICATION_ROOT"] = publication; environment["TEMP"] = temp; environment["TMP"] = temp;
            string settings = Path.Combine(laneRoot, "settings.txt"); WriteNew(settings, _policy); environment["MEGA_EVIDENCE_SETTINGS"] = settings;
            var lane = new Lane { Id = id.ToString(), Root = laneRoot, Data = data, Publication = publication, Live = live, Environment = environment,
                Barrier = Path.Combine(laneRoot, "release.txt"), Application = new CourseApplication(Red) };
            _lanes.Add(lane);
            lane.Application.Start();
            _course["lane" + id] = new JsonObject { ["dataRoot"] = data, ["publicationRoot"] = publication, ["tempRoot"] = temp, ["policySha256"] = Hash(settings),
                ["deployment"] = live.Deployment, ["defaultDataRoot"] = live.DataRoot, ["defaultPublicationRoot"] = live.PublicationRoot, ["origin"] = lane.Application.Origin };
            var initial = RawCommand(lane, null, "--mega-review", "locate", "--format", "json", "--max-items", "20", "--max-bytes", "1048576");
            if (S(initial["answer"]["status"]) != "Page" || initial["answer"]["items"].AsArray().Count != 0 || !B(initial["answer"]["traversalComplete"])) throw new InvalidDataException("fresh lane public catalog is not an empty complete page");
            JsonObject absent = RawCommand(lane, null, "--mega-review", "overview", "--format", "json", "--execution", "preflight", "preflight");
            if (S(absent["answer"]["status"]) != "Absent") throw new InvalidDataException("fresh present publication root did not establish public Absent");
            int answerAt = 0;
            for (int index = 0; index < scripts.Length; index++)
            {
                int script = scripts[index]; string occurrenceId = "lane" + id + "-" + (index + 1).ToString(CultureInfo.InvariantCulture);
                string attempt = Required("MEGA_JENKINS_RUN_ID") + "-" + occurrenceId;
                var o = new JenkinsCourseOccurrence { Script = script, Name = Names[script - 1], OccurrenceId = occurrenceId, Iteration = index + 1,
                    Origin = lane.Application.Origin, Attempt = attempt, Invocation = "inv-" + attempt, AnswerOffset = answerAt };
                o.Input = new JsonObject { ["occurrenceId"] = occurrenceId, ["testName"] = o.Name,
                    ["caseProfile"] = new JsonObject { ["variantId"] = "T" + script, ["oracleSha256"] = Required("MEGA_JENKINS_ORACLE_SHA256"), ["parametersSha256"] = TextHash("T" + script + "|" + string.Join("|", Rows(script, "CONTROLLED_ORIGIN").SelectMany(r => r))) },
                    ["runnerId"] = "lane" + id, ["iteration"] = o.Iteration.ToString(CultureInfo.InvariantCulture), ["attemptId"] = attempt,
                    ["invocationId"] = o.Invocation, ["externalRun"] = Required("MEGA_JENKINS_RUN_ID"), ["externalAttempt"] = attempt,
                    ["executionId"] = "unestablished", ["activationId"] = "unestablished", ["assertion"] = new JsonObject { ["status"] = "Unknown", ["failures"] = new JsonArray() },
                    ["fitSharp"] = new JsonObject { ["exitKnown"] = false, ["exitCode"] = null }, ["process"] = UnknownCompletion(), ["reads"] = new JsonArray(), ["evidence"] = new JsonArray() };
                Occurrences.Add(o); lane.Occurrences.Add(o); _input["occurrences"].AsArray().Add(o.Input);
                string instance = "mega-" + occurrenceId;
                lane.Steps.Add(StockRunnerCase.Step("make-as", instance));
                lane.Steps.Add(StockRunnerCase.Step("call-as", instance, "BeginExecution", attempt, "", o.Invocation, Required("MEGA_JENKINS_RUN_ID"), o.Name, "", "", ""));
                string[][] rows = Rows(script, lane.Application.Origin); o.RowCount = rows.Length;
                for (int row = 0; row < rows.Length; row++)
                {
                    lane.Steps.Add(StockRunnerCase.Step("call-as", instance, "ExecuteAuthoredRow", "Jenkins course", (row + 1).ToString(CultureInfo.InvariantCulture), "T" + script, rows[row][0], rows[row][1]));
                    if (index == 0 && row == 1)
                    {
                        lane.Steps.Add(StockRunnerCase.Step("observe")); lane.Steps.Add(StockRunnerCase.Step("observe-clock", "first-session-ready"));
                        lane.Steps.Add(StockRunnerCase.Step("await-marker", lane.Barrier, _nonce, "120000"));
                    }
                }
                lane.Steps.Add(StockRunnerCase.Step("call-as", instance, "EndExecution"));
                lane.Steps.Add(StockRunnerCase.Step("call-as", instance, "Dispose")); answerAt += rows.Length + 4;
            }
            return lane;
        }

        private static string[][] Rows(int script, string origin)
        {
            var rows = new List<string[]> { new[] { "SetOperationTimeout", "\t60000" }, new[] { "EstablishSession", origin + "/t" + script } };
            switch (script)
            {
                case 1: rows.Add(new[] { "VerifyProperty", "#greeting\ttext\tHello Mega" }); break;
                case 2: rows.AddRange(new[] { new[] { "VerifyProperty", "#field\tvalue\t Value 雪🙂 <&> " }, new[] { "VerifyProperty", "#raw\ttext\t raw 雪🙂 <&> \n " }, new[] { "VerifyProperty", "#empty\ttext\t" } }); break;
                case 3: rows.AddRange(new[] { new[] { "ActivateTarget", "#show" }, new[] { "WaitCondition", "#hidden\tVerification\tvisible/v1" }, new[] { "VerifyProperty", "#hidden\ttext\tready" } }); break;
                case 4: rows.AddRange(new[] { new[] { "VerifyCollection", "#table\tId\t42\tTotal\t7\tName\t Alpha 雪🙂 " }, new[] { "VerifyCollection", "#table\tId\t\tName\tEmpty key" } }); break;
                case 5: rows.AddRange(new[] { new[] { "SetOperationTimeout", "\t300" }, new[] { "WaitCondition", "#hidden\tNeutral\tvisible/v1" }, new[] { "SetOperationTimeout", "\t60000" }, new[] { "VerifyProperty", "#greeting\ttext\tHello Mega" } }); break;
                case 6: rows.AddRange(new[] { new[] { "EndSession", "" }, new[] { "EstablishSession", origin + "/t6-second" }, new[] { "VerifyProperty", "#greeting\ttext\tHello Mega" } }); break;
                case 7: case 8: case 9: rows.Add(new[] { "WaitCondition", "#ready\tVerification\ttext_equals/v1\tready" }); break;
                case 10: rows.AddRange(new[] { new[] { "VerifyProperty", "#verdict\ttext\texpected-green" }, new[] { "SetOperationTimeout", "\t2200" }, new[] { "WaitCondition", "#hidden\tNeutral\tvisible/v1" } }); break;
            }
            rows.Add(new[] { "EndSession", "" }); return rows.ToArray();
        }

        private void ObserveOverlapAndRelease()
        {
            Progress("waiting for real three-runner first-session barrier");
            var watch = Stopwatch.StartNew();
            while (_lanes.Any(l => l.Report == null || !StockRunnerProgress.Read(l.Report).ClockLabels.Contains("first-session-ready")))
            {
                if (watch.ElapsedMilliseconds > 110000 || _lanes.Any(l => l.Task.IsCompleted)) throw new InvalidOperationException("three live first-session observations did not arrive before barrier bound");
                // [Constraint] polling actual flushed evidence, never proof by elapsed opportunity.
                Thread.Sleep(25);
            }
            var births = new HashSet<string>(StringComparer.Ordinal);
            foreach (Lane lane in _lanes)
            {
                StockRunnerProgress progress = StockRunnerProgress.Read(lane.Report);
                if (progress.RunnerPid <= 0 || progress.RunnerCreatedTicks <= 0 || !births.Add(progress.RunnerPid + ":" + progress.RunnerCreatedTicks) || progress.Observations.Count == 0) throw new InvalidDataException("runner identity/complete observation missing or duplicated");
                SlimObservation actual = progress.Observations[0];
                if (!actual.Members.Any(m => m.CreatedTicks > 0 && string.Equals(m.Image, PinnedBrowserImage.Image, StringComparison.OrdinalIgnoreCase)) || !actual.Members.Any(m => m.CreatedTicks > 0 && string.Equals(m.Image, lane.Live.RuntimeImage, StringComparison.OrdinalIgnoreCase))) throw new InvalidDataException("held runner lacks actual browser/runtime principal");
                SlimMember host = actual.Members.Single(m => m.CreatedTicks > 0 && string.Equals(m.Image, lane.Live.RuntimeImage, StringComparison.OrdinalIgnoreCase));
                lane.HostPid = host.Pid; lane.HostBirth = host.CreatedTicks;
                JenkinsCourseOccurrence first = lane.Occurrences[0]; Locate(lane, first);
                JsonObject sample = WaitForResourceWitness(lane, first);
                _overlap.Add(new JsonObject { ["lane"] = lane.Id, ["runnerPid"] = progress.RunnerPid, ["runnerBirthTicks"] = progress.RunnerCreatedTicks.ToString(CultureInfo.InvariantCulture),
                    ["executionId"] = S(first.Binding["executionId"]), ["activationId"] = S(first.Binding["activationId"]), ["nonce"] = _nonce,
                    ["observationReadUtc"] = DateTimeOffset.UtcNow.ToString("O"), ["resourceWitness"] = sample.DeepClone(),
                    ["mappedFiles"] = new JsonArray(actual.Mapped.Select(path => (JsonNode)JsonValue.Create(path)).ToArray()),
                    ["principals"] = new JsonArray(actual.Members.Select(m => (JsonNode)new JsonObject { ["pid"] = m.Pid, ["birthTicks"] = m.CreatedTicks.ToString(CultureInfo.InvariantCulture), ["image"] = m.Image, ["commandLine"] = m.CommandLine }).ToArray()) });
                if (first.Script == 9)
                {
                    JsonObject page = RawCommand(lane, first, "--mega-review", "rows", "--format", "json", "--execution", S(first.Binding["executionId"]), S(first.Binding["activationId"]), "--max-items", "100");
                    string opaque = page["answer"]["timeline"].AsArray().Where(t => t?["command"] != null).SelectMany(t => Diagnostics(t["command"])).Where(d => S(d["kind"]) == "mega.http.response.v1").Select(d => S(d["message"])).FirstOrDefault();
                    if (opaque == null) throw new InvalidDataException("T9 establishment has no opaque actual response payload for the console negative");
                    lane.Application.ConsolePayload = opaque;
                }
            }
            foreach (Lane lane in _lanes) lane.Application.ReleaseIdle();
            foreach (Lane lane in _lanes.Where(l => l.Occurrences[0].Script == 9)) if (!lane.Application.WaitIdleBeacon(30000)) throw new InvalidDataException("T9 page completion beacon did not arrive while Slim held; even a beacon is not SDK admission proof");
            _course["overlapProved"] = true; _course["barrierReleaseUtc"] = DateTimeOffset.UtcNow.ToString("O");
            Progress("three exact runner/runtime/browser/binding witnesses and primed resource samples established; releasing nonce");
        }

        private JsonObject WaitForResourceWitness(Lane lane, JenkinsCourseOccurrence occurrence)
        {
            var watch = Stopwatch.StartNew();
            while (watch.ElapsedMilliseconds < 60000)
            {
                JsonObject page = RawCommand(lane, occurrence, "--mega-review", "series", "--format", "json", "--execution", S(occurrence.Binding["executionId"]), S(occurrence.Binding["activationId"]), "--from-index", "0", "--max-items", "100", "--live-series");
                foreach (JsonNode sample in page["answer"]?["samples"]?.AsArray() ?? new JsonArray())
                    if (new[] { "cpuPercent", "cpuBusyTime", "cpuCapacityTime", "memoryInUseBytes", "memoryAvailableBytes", "freeDiskBytes" }.All(k => S(sample[k]?["disposition"]) == "Observed") &&
                        sample["own"] != null && sample["own"].AsArray().Count > 0 && sample["own"][0]?["process"]?["pid"]?.GetValue<int>() == lane.HostPid &&
                        DateTimeOffset.Parse(S(sample["own"][0]["process"]["startTime"]), CultureInfo.InvariantCulture).UtcTicks == lane.HostBirth &&
                        S(sample["own"][0]["cpuPercentOfMachine"]?["disposition"]) == "Observed" && S(sample["own"][0]["privateBytes"]?["disposition"]) == "Observed") return sample.AsObject();
            }
            throw new InvalidDataException("no actual primed machine and Self resource witness within barrier");
        }
        private void VerifyStage()
        {
            NeedCommandBudget(); string prefix = Path.Combine(_root, "stage-verify");
            string command = Quote(Path.Combine(Environment.GetEnvironmentVariable("SystemRoot"), "System32", "WindowsPowerShell", "v1.0", "powershell.exe")) +
                " -NoProfile -ExecutionPolicy Bypass -File " + Quote(Path.Combine(_stage, "Stage-ShippingFolders.ps1")) + " -Verify -StageRoot " + Quote(_stage) +
                " -ExpectedManifestSha256 " + Required("MEGA_TEST_STAGE_MANIFEST_SHA256") + " -ChromeImage " + Quote(PinnedBrowserImage.Image);
            var environment = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["SystemRoot"] = Environment.GetEnvironmentVariable("SystemRoot"), ["windir"] = Environment.GetEnvironmentVariable("windir"), ["TEMP"] = _root, ["TMP"] = _root, ["PATH"] = Path.Combine(Environment.GetEnvironmentVariable("SystemRoot"), "System32") };
            JobLaunchResult job = JobLaunch.RunWithEnvironment(command, _root, environment, prefix + ".out", prefix + ".err", 60000); _jobs.Add(job);
            if (!Healthy(job) || job.ExitCode != 0) throw new InvalidDataException("actual immutable stage verification failed: " + job.Describe());
        }

        private void Locate(Lane lane, JenkinsCourseOccurrence occurrence)
        {
            JsonNode next = null; var matches = new List<JsonObject>(); int pages = 0;
            do
            {
                var args = new List<string> { "--mega-review", "locate", "--format", "json", "--run", Required("MEGA_JENKINS_RUN_ID"), "--test", occurrence.Name, "--attempt", occurrence.Attempt, "--max-items", "20", "--max-bytes", "1048576" };
                if (next != null) args.AddRange(new[] { "--after-key", S(next["afterKey"]), "--from-start", B(next["fromStart"]) ? "true" : "false", "--clean-so-far", B(next["cleanSoFar"]) ? "true" : "false" });
                JsonObject page = RawCommand(lane, occurrence, args.ToArray()); JsonNode answer = page["answer"];
                if (S(answer["status"]) != "Page") throw new InvalidDataException("locate is partial/unavailable, never an empty match");
                foreach (JsonNode item in answer["items"].AsArray()) matches.Add(item["item"].AsObject());
                next = answer["continuation"]?.DeepClone(); if (++pages > 100) throw new InvalidDataException("locate traversal did not finish within finite course admission");
                if (next == null && !B(answer["traversalComplete"])) throw new InvalidDataException("locate traversal unestablished");
            } while (next != null);
            if (matches.Count != 1 || S(matches[0]["externalReferences"]["run"]) != Required("MEGA_JENKINS_RUN_ID") || S(matches[0]["externalReferences"]["test"]) != occurrence.Name || S(matches[0]["externalReferences"]["attempt"]) != occurrence.Attempt) throw new InvalidDataException("exact occurrence locate membership differs");
            occurrence.Binding = matches[0]["binding"].AsObject(); occurrence.Input["executionId"] = S(occurrence.Binding["executionId"]); occurrence.Input["activationId"] = S(occurrence.Binding["activationId"]);
        }

        private void Collect(Lane lane, JenkinsCourseOccurrence occurrence)
        {
            Locate(lane, occurrence);
            string execution = S(occurrence.Binding["executionId"]), activation = S(occurrence.Binding["activationId"]);
            NeedCommandBudget();
            CommandRun wait = lane.Live.Command(lane.Environment, "--mega-final-wait", "--execution", execution, activation, "--timeout-seconds", "45", "--poll-ms", "250", "--report-file", Path.Combine(lane.Root, "final-" + occurrence.Iteration + ".txt"));
            _jobs.Add(wait.Launch); if (!Healthy(wait.Launch) || wait.Launch.ExitCode != 0) Gate("final-wait", wait.Describe());
            string copy = Path.Combine(lane.Root, "copy-" + occurrence.Iteration);
            if (!Directory.Exists(copy)) CopyTree(lane.Publication, copy);
            var copiedEnvironment = new Dictionary<string, string>(lane.Environment, StringComparer.OrdinalIgnoreCase); copiedEnvironment["MEGA_PUBLICATION_ROOT"] = copy;
            Dictionary<string, string> copyBefore = Tree(copy);
            JsonObject overview = RawCommand(lane, occurrence, copiedEnvironment, "--mega-review", "overview", "--format", "json", "--execution", execution, activation);
            occurrence.Overview = overview;
            bool qualifiedCopy = S(overview["answer"]?["status"]) == "Found" && B(overview["answer"]["final"]) && S(overview["answer"]["readiness"]?["kind"]) == "Published";
            if (!qualifiedCopy) Gate("published overview", "not final Found/Published for " + occurrence.OccurrenceId);
            string after = null; int pages = 0;
            do
            {
                var args = new List<string> { "--mega-review", "rows", "--format", "json", "--execution", execution, activation, "--max-items", "100" }; if (after != null) args.AddRange(new[] { "--after", after });
                JsonObject page = RawCommand(lane, occurrence, copiedEnvironment, args.ToArray()); occurrence.RowPages.Add(page);
                if (S(page["answer"]?["status"]) != "Found" || !B(page["answer"]["final"])) Gate("published rows", "non-final/unavailable page");
                foreach (JsonNode timeline in page["answer"]["timeline"].AsArray()) if (timeline?["command"] != null) occurrence.Commands.Add(timeline["command"].AsObject());
                foreach (JsonNode item in page["answer"]["index"].AsArray()) occurrence.Index.Add(item.AsObject());
                foreach (JsonNode job in page["answer"]["jobs"].AsArray()) occurrence.Jobs.Add(job.AsObject());
                after = S(page["answer"]["continuation"]); if (++pages > 100) throw new InvalidDataException("rows traversal exceeded course admission");
            } while (after != null);
            JsonNode pin = overview["answer"]["overview"]?["spine"]?["series"];
            if (pin == null) Gate("resource series", "published series pin missing");
            else
            {
                long from = 0; bool exhausted;
                do
                {
                    JsonObject page = RawCommand(lane, occurrence, copiedEnvironment, "--mega-review", "series", "--format", "json", "--execution", execution, activation, "--series-count", S(pin["count"]), "--series-sha256", S(pin["sha256"]), "--series-revision", S(pin["revision"]), "--from-index", from.ToString(CultureInfo.InvariantCulture), "--max-items", "100");
                    if (S(page["answer"]?["status"]) != "Read") throw new InvalidDataException("pinned copied series not readable");
                    JsonArray samples = page["answer"]["samples"].AsArray(); occurrence.Samples.AddRange(samples.Select(s => s.AsObject())); exhausted = B(page["answer"]["exhausted"]);
                    if (!exhausted && samples.Count == 0) throw new InvalidDataException("series has no traversal progress"); from += samples.Count;
                } while (!exhausted);
                if (from != long.Parse(S(pin["count"]), CultureInfo.InvariantCulture)) Gate("resource series", "actual traversal does not equal published pin");
            }
            foreach (JsonObject indexed in occurrence.Index)
            {
                if (S(indexed["payload"]) != "Present" || !B(indexed["reviewCopy"])) continue;
                JsonNode item = indexed["item"]; long length = long.Parse(S(item["length"]), CultureInfo.InvariantCulture);
                string[] roles = indexed["uses"].AsArray().Select(u => S(u?["role"])).ToArray();
                string role = roles.Contains("VideoOutput") ? "VideoOutput" : roles.Contains("AdmittedStill") ? "AdmittedStill" : roles.FirstOrDefault() ?? "qualified-item";
                if (length > 23592960) { Gate("evidence", "required whole-item export exceeds existing public transfer bound"); occurrence.Input["evidence"].AsArray().Add(new JsonObject { ["role"] = role, ["status"] = "Unavailable", ["readIndex"] = null, ["path"] = null, ["reason"] = "whole item exceeds existing23592960 transfer bound" }); continue; }
                string extension = role == "VideoOutput" ? ".mp4" : role == "AdmittedStill" ? ".jpg" : ".bin";
                string relative = "media/" + occurrence.OccurrenceId + "-" + occurrence.Input["evidence"].AsArray().Count + extension; string file = Path.Combine(_root, relative.Replace('/', '\\')); Directory.CreateDirectory(Path.GetDirectoryName(file));
                int readIndex = occurrence.Input["reads"].AsArray().Count;
                JsonObject exported = RawCommand(lane, occurrence, copiedEnvironment, "--mega-review", "evidence", "--format", "json", "--execution", execution, activation, "--item-id", S(item["itemId"]), "--inventory-revision", S(item["inventoryRevision"]), "--generation", S(item["generation"]), "--length", S(item["length"]), "--sha256", S(item["sha256"]), "--offset", "0", "--max-bytes", "23592960", "--out-file", file);
                bool qualified = S(exported["answer"]?["status"]) == "Bytes" && B(exported["output"]?["referenceMatched"]) && B(exported["output"]?["wholeItemDigestMatched"]) && S(exported["output"]?["write"]) == "Written" && File.Exists(file) && new FileInfo(file).Length == length && Hash(file) == S(item["sha256"]);
                occurrence.Input["evidence"].AsArray().Add(new JsonObject { ["role"] = role, ["status"] = qualified ? "Available" : "Unavailable", ["readIndex"] = qualified ? JsonValue.Create(readIndex) : (JsonNode)null, ["path"] = qualified ? relative : null, ["reason"] = qualified ? null : "actual public export did not establish whole item digest/CreateNew" });
                if (!qualified) Gate("evidence", "actual exported item qualification failed");
            }
            if (Red && occurrence.Script == 10 && (S(overview["answer"]?["overview"]?["spine"]?["terminal"]?["outcome"]) != "Failed" || S(occurrence.Commands.ElementAtOrDefault(2)?["result"]?["kind"]) != "Failed")) Gate("real red stimulus", "T10 has not established an actual failed Mega terminal and failing authored assertion on200");
            // [Constraint] Only this immutable test-owned copy is compared. Live data/publication can legitimately
            //   change through background workers and are never hashed to attribute their writes to a read.
            if (_course["copiedPublicationReads"] == null) _course["copiedPublicationReads"] = new JsonArray();
            JsonObject copyEvidence = new JsonObject { ["occurrenceId"] = occurrence.OccurrenceId, ["copyRoot"] = copy, ["publicFinalPublished"] = qualifiedCopy,
                ["beforeFiles"] = new JsonObject(copyBefore.Select(x => new KeyValuePair<string, JsonNode>(x.Key, JsonValue.Create(x.Value)))) };
            if (qualifiedCopy)
            {
                bool same = copyBefore.OrderBy(x => x.Key, StringComparer.Ordinal).SequenceEqual(Tree(copy).OrderBy(x => x.Key, StringComparer.Ordinal));
                copyEvidence["unchangedByCollection"] = same;
                if (!same) Gate("immutable copied publication", "test-owned qualified copy changed during collection");
            }
            else copyEvidence["unchangedByCollection"] = null;
            _course["copiedPublicationReads"].AsArray().Add(copyEvidence);
            if (occurrence.Index.Count == 0) Gate("required still evidence", "no published index for " + occurrence.OccurrenceId);
            if (Red && occurrence.Script == 10 && !occurrence.Jobs.Any(j => S(j["disposition"]) == "Completed" && long.Parse(S(j["attempts"]?["attemptsOpened"]) ?? "0", CultureInfo.InvariantCulture) > 0)) Gate("real queued/background video", "red failure has no actual completed worker attempt");
        }

        private JsonObject RawCommand(Lane lane, JenkinsCourseOccurrence occurrence, params string[] arguments) { return RawCommand(lane, occurrence, lane.Environment, arguments); }
        private JsonObject RawCommand(Lane lane, JenkinsCourseOccurrence occurrence, IDictionary<string, string> environment, params string[] arguments)
        {
            NeedCommandBudget(); CommandRun run = lane.Live.Command(environment, arguments); _jobs.Add(run.Launch);
            if (!Healthy(run.Launch) || (run.Launch.ExitCode != 0 && run.Launch.ExitCode != 1)) throw new InvalidDataException("public command failed: " + run.Describe());
            JsonObject page;
            using (JsonDocument doc = JsonDocument.Parse(run.Output)) { Unique(doc.RootElement); page = JsonNode.Parse(doc.RootElement.GetRawText()).AsObject(); }
            if (S(page["schema"]) != "mega.offline-review" || page["schemaVersion"]?.GetValue<int>() != 1 || page["entryExit"]?.GetValue<int>() != run.Launch.ExitCode || page["answer"] == null) throw new InvalidDataException("complete supported public envelope required");
            string relative = "raw/" + lane.Id + "-" + (++lane.Reads).ToString("D4", CultureInfo.InvariantCulture) + ".json";
            string path = Path.Combine(_root, relative.Replace('/', '\\')); Directory.CreateDirectory(Path.GetDirectoryName(path)); WriteNew(path, run.Output);
            if (File.ReadAllText(path, new UTF8Encoding(false, true)) != run.Output) throw new InvalidDataException("UTF8 reopened public export differs");
            if (occurrence != null) occurrence.Input["reads"].AsArray().Add(new JsonObject { ["path"] = relative, ["sha256"] = Hash(path), ["completion"] = Completion(run.Launch) });
            else
            {
                if (_course["preflightReads"] == null) _course["preflightReads"] = new JsonArray();
                _course["preflightReads"].AsArray().Add(new JsonObject { ["lane"] = lane.Id, ["sha256"] = Hash(path), ["envelope"] = page.DeepClone(), ["completion"] = Completion(run.Launch) });
            }
            return page;
        }

        private JsonObject Query(string name, params string[] selection)
        {
            SaveInput(); var args = new List<string> { "-InputFile", Path.Combine(_root, "input.json"), "-TestName", name }; args.AddRange(selection);
            return Tool("Query", args.ToArray());
        }
        private JsonObject Tool(string mode, params string[] arguments)
        {
            NeedCommandBudget(); string prefix = Path.Combine(_root, "tool-" + (++_toolCalls));
            string command = Quote(Path.Combine(Environment.GetEnvironmentVariable("SystemRoot"), "System32", "WindowsPowerShell", "v1.0", "powershell.exe")) + " -NoProfile -ExecutionPolicy Bypass -File " + Quote(_tool) + " -Mode " + mode + " -JsonLibraryDirectory " + Quote(_jsonLibrary) + " -UnsafeCompatibilityFile " + Quote(_compatibility);
            foreach (string argument in arguments) command += " " + Quote(argument);
            var environment = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["SystemRoot"] = Environment.GetEnvironmentVariable("SystemRoot"), ["windir"] = Environment.GetEnvironmentVariable("windir"), ["TEMP"] = _root, ["TMP"] = _root, ["PATH"] = Path.Combine(Environment.GetEnvironmentVariable("SystemRoot"), "System32") };
            WriteNew(prefix + ".command.txt", command);
            JobLaunchResult job = JobLaunch.RunWithEnvironment(command, _root, environment, prefix + ".out", prefix + ".err", 60000); _jobs.Add(job);
            if (!Healthy(job) || job.ExitCode != 0) throw new InvalidDataException("actual evidence tool failed: " + job.Describe() + " stderr=" + File.ReadAllText(prefix + ".err"));
            JsonObject answer = JsonNode.Parse(File.ReadAllText(prefix + ".out", new UTF8Encoding(false, true))).AsObject();
            if (S(answer["schema"]) != "mega.jenkins-evidence.operation" || answer["schemaVersion"]?.GetValue<int>() != 1 || S(answer["operation"]) != mode || S(answer["status"]) != "Completed" || answer["result"] == null) throw new InvalidDataException("tool returned no complete supported operation result");
            return answer;
        }

        // [Constraint] Called exactly once after every case oracle and independent live-resource cleanup. The final
        //   canonical facts retain actual course gates; the caller may fail the aggregate only after this Report.
        internal Exception Finish(Exception primary)
        {
            if (_finished) return new InvalidOperationException("course finalized twice"); _finished = true;
            if (primary != null) Gate("primary", primary.ToString());
            foreach (Lane lane in _lanes) { lane.Application.ReleaseIdle(); WriteBarrier(lane); }
            Task[] active = _lanes.Where(l => l.Task != null).Select(l => (Task)l.Task).ToArray();
            try { if (active.Length > 0 && !Task.WaitAll(active, Math.Min(420000, Remaining()))) Gate("runner cleanup", "owned calls did not join before the course bound"); }
            catch (Exception failure) { Gate("runner cleanup", failure.ToString()); }
            foreach (Lane lane in _lanes)
            {
                try { lane.Application.Stop(); _course["lane" + lane.Id]["serverResponses"] = lane.Application.Responses; } catch (Exception failure) { Gate("loopback cleanup", failure.ToString()); }
                if (lane.Task != null && !lane.Task.IsCompleted) Gate("runner cleanup", "owned Run call has not joined; outer watchdog must contain it");
            }
            if (_jobs.Any(j => !Healthy(j))) Gate("owned cleanup", "one or more actual Jobs did not complete normally and cleanly");
            _course["processReceipts"] = new JsonArray(_jobs.Select(j => (JsonNode)ProcessReceipt(j)).ToArray());
            _course["gates"] = new JsonObject { ["automationArtifactsCleanup"] = _gateFailures.Count == 0 ? "Passed" : "Failed", ["failures"] = new JsonArray(_gateFailures.Select(x => (JsonNode)JsonValue.Create(x)).ToArray()), ["actualOccurrences"] = Occurrences.Count, ["actualStockProcesses"] = _lanes.Count(l => l.Run != null), ["mediaDecode"] = "OwedPostCourse", ["jenkinsResult"] = "PendingCompletedBuildAPI", ["reportOperation"] = "PendingActualOperationAndOuterReceipt" };
            try
            {
                SaveInput(); Tool("Report", "-InputFile", Path.Combine(_root, "input.json"), "-OutputDirectory", _workspace);
                JsonNode front = JsonNode.Parse(File.ReadAllText(Path.Combine(_workspace, "mega-run.json"), new UTF8Encoding(false, true)));
                string relative = S(front["factsPath"]); FactsPath = Path.GetFullPath(Path.Combine(_workspace, relative.Replace('/', '\\')));
                if (!FactsPath.StartsWith(_workspace.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase) || Hash(FactsPath) != S(front["factsSha256"])) throw new InvalidDataException("generated front door does not bind actual canonical facts");
                ReportCompleted = true; Progress("one final Report completed; canonical facts=" + FactsPath);
            }
            catch (Exception failure) { Gate("Report artifact gate", failure.ToString()); return primary == null ? failure : new AggregateException("course primary and Report failed", primary, failure); }
            return primary;
        }

        private void SaveInput() { File.WriteAllText(Path.Combine(_root, "input.json"), _input.ToJsonString(), new UTF8Encoding(false, true)); }
        private void Gate(string code, string detail) { _gateFailures.Add(code + ": " + detail); Progress("gate failure " + code + ": " + detail); }
        private void NeedCommandBudget() { if (Remaining() < 60000) throw new TimeoutException("course900s budget cannot fit another existing60s command owner"); }
        private int Remaining() { return (int)Math.Max(0, Math.Min(900000 - _budget.ElapsedMilliseconds, (_outerCourseCut - DateTimeOffset.UtcNow).TotalMilliseconds)); }
        private void WriteBarrier(Lane lane) { if (!File.Exists(lane.Barrier)) WriteNew(lane.Barrier, _nonce); }
        private void Progress(string value) { try { Console.WriteLine("JENKINS_COURSE " + _root + " " + value); } catch (IOException) { } try { File.AppendAllText(Path.Combine(_root, "progress.txt"), DateTimeOffset.UtcNow.ToString("O") + " " + value + Environment.NewLine, new UTF8Encoding(false)); } catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException) { } }
        private static bool Healthy(JobLaunchResult j) { return j != null && j.NormalCompletion && j.RootExitEstablished && j.LauncherConsoleAttached && !j.TimedOut && !j.ForcedCleanup && j.CleanupConfirmed && !j.MembershipChanged && j.LiveMembers == 0 && j.AccountedActive == 0 && j.Unestablished == null; }
        private static JsonObject Completion(JobLaunchResult j) { return new JsonObject { ["normalCompletion"] = j.NormalCompletion, ["exitKnown"] = j.RootExitEstablished, ["exitCode"] = j.RootExitEstablished ? JsonValue.Create(j.ExitCode) : (JsonNode)null, ["timedOut"] = j.TimedOut, ["forcedCleanup"] = j.ForcedCleanup, ["cleanupConfirmed"] = j.CleanupConfirmed, ["liveMembers"] = j.LiveMembers.ToString(CultureInfo.InvariantCulture), ["launcherConsoleAttached"] = j.LauncherConsoleAttached }; }
        private static JsonObject ProcessReceipt(JobLaunchResult job)
        {
            JsonObject result = Completion(job); result["rootPid"] = job.ChildPid;
            result["rootCreatedUtc"] = job.ChildCreatedUtc.HasValue ? job.ChildCreatedUtc.Value.ToString("O") : null;
            result["rootExitedUtc"] = job.RootExitEstablished ? job.ChildExitedUtc.ToString("O") : null;
            result["totalProcesses"] = job.TotalProcesses; result["accountedActive"] = job.AccountedActive;
            result["membershipChanged"] = job.MembershipChanged; result["unestablished"] = job.Unestablished;
            result["elapsedMs"] = job.ElapsedMs.ToString(CultureInfo.InvariantCulture);
            result["members"] = new JsonArray(job.Members.Select(m => (JsonNode)new JsonObject { ["pid"] = m.Pid, ["birthUtc"] = m.CreatedUtc.ToString("O"), ["state"] = m.State, ["root"] = m.IsRoot, ["image"] = m.ImageName, ["detail"] = m.Detail }).ToArray());
            return result;
        }
        private static JsonObject UnknownCompletion() { return new JsonObject { ["normalCompletion"] = false, ["exitKnown"] = false, ["exitCode"] = null, ["timedOut"] = false, ["forcedCleanup"] = false, ["cleanupConfirmed"] = false, ["liveMembers"] = "0", ["launcherConsoleAttached"] = false }; }
        internal static IEnumerable<JsonNode> Diagnostics(JsonNode command) { return (command?["result"]?["observations"] ?? command?["observations"])?["diagnostics"]?.AsArray() ?? new JsonArray(); }
        internal static string S(JsonNode n) { return n == null ? null : n.GetValue<string>(); }
        internal static bool B(JsonNode n) { return n != null && n.GetValue<bool>(); }
        private static void Unique(JsonElement node) { if (node.ValueKind == JsonValueKind.Object) { var names = new HashSet<string>(StringComparer.Ordinal); foreach (JsonProperty p in node.EnumerateObject()) { if (!names.Add(p.Name)) throw new InvalidDataException("duplicate public JSON property"); Unique(p.Value); } } else if (node.ValueKind == JsonValueKind.Array) foreach (JsonElement child in node.EnumerateArray()) Unique(child); }
        private static string Required(string name) { string value = Environment.GetEnvironmentVariable(name); if (string.IsNullOrEmpty(value)) throw new InvalidDataException("required course input " + name); return value; }
        private static string RequiredDirectory(string name) { string p = Path.GetFullPath(Required(name)); if (!Directory.Exists(p)) throw new DirectoryNotFoundException(p); Plain(p); return p; }
        private static string RequiredFile(string name) { string p = Path.GetFullPath(Required(name)); if (!File.Exists(p)) throw new FileNotFoundException(name, p); return p; }
        private static void Plain(string path) { if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("reparse root refused: " + path); }
        private static void WriteNew(string path, string text) { byte[] bytes = new UTF8Encoding(false, true).GetBytes(text); using (var s = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) s.Write(bytes, 0, bytes.Length); }
        private static string TextHash(string text) { using (SHA256 h = SHA256.Create()) return string.Concat(h.ComputeHash(new UTF8Encoding(false, true).GetBytes(text)).Select(b => b.ToString("x2", CultureInfo.InvariantCulture))); }
        private static string Hash(string path) { using (SHA256 h = SHA256.Create()) using (var s = File.OpenRead(path)) return string.Concat(h.ComputeHash(s).Select(b => b.ToString("x2", CultureInfo.InvariantCulture))); }
        // [Constraint] Whole owned file bytes only, including hidden files; no private record interpretation.
        private static Dictionary<string, string> Tree(string root)
        {
            Plain(root); var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string directory in Directory.GetDirectories(root, "*", SearchOption.AllDirectories)) Plain(directory);
            foreach (string path in Directory.GetFiles(root, "*", SearchOption.AllDirectories)) { Plain(path); result.Add(path.Substring(root.Length + 1).Replace('\\', '/'), Hash(path)); }
            return result;
        }
        private static void CopyTree(string from, string to) { Plain(from); if (Directory.Exists(to) || File.Exists(to)) throw new IOException("copy collision"); Directory.CreateDirectory(to); foreach (string dir in Directory.GetDirectories(from)) CopyTree(dir, Path.Combine(to, Path.GetFileName(dir))); foreach (string file in Directory.GetFiles(from)) { Plain(file); string target = Path.Combine(to, Path.GetFileName(file)); File.Copy(file, target); if (Hash(file) != Hash(target)) throw new IOException("whole publication copy hash differs"); } }
        private static string Quote(string argument) { var s = new StringBuilder("\""); int slashes = 0; foreach (char c in argument) { if (c == '\\') { slashes++; continue; } s.Append('\\', c == '"' ? slashes * 2 + 1 : slashes); slashes = 0; s.Append(c); } return s.Append('\\', slashes * 2).Append('"').ToString(); }

        private sealed class Lane
        {
            internal string Id, Root, Data, Publication, Barrier;
            internal volatile string Report;
            internal int Reads, HostPid;
            internal long HostBirth;
            internal StockRunnerCase Live;
            internal Dictionary<string, string> Environment;
            internal readonly List<string> Steps = new List<string>();
            internal readonly List<JenkinsCourseOccurrence> Occurrences = new List<JenkinsCourseOccurrence>();
            internal CourseApplication Application;
            internal Task<SlimRun> Task;
            internal SlimRun Run;
        }

        // [Constraint] Finite test-owned HTTP application; port0 is atomically allocated. The idle response is held
        //   until the parent has read actual Slim completion evidence. Its later beacon is opportunity only; the
        //   independent oracle still requires the producer's durable idle association through the real tool query.
        private sealed class CourseApplication
        {
            private readonly bool _red;
            private TcpListener _listener;
            private Thread _thread;
            private TcpClient _client;
            private readonly object _gate = new object();
            private readonly ManualResetEventSlim _idle = new ManualResetEventSlim(false), _beacon = new ManualResetEventSlim(false);
            private bool _stop;
            private Exception _failure;
            internal string Origin;
            internal string ConsolePayload = "{}";
            internal readonly JsonArray Responses = new JsonArray();
            internal CourseApplication(bool red) { _red = red; }
            internal void Start() { _listener = new TcpListener(IPAddress.Loopback, 0); _listener.Start(16); Origin = "http://127.0.0.1:" + ((IPEndPoint)_listener.LocalEndpoint).Port.ToString(CultureInfo.InvariantCulture); _thread = new Thread(Serve) { IsBackground = true }; _thread.Start(); }
            internal void ReleaseIdle() { _idle.Set(); }
            internal bool WaitIdleBeacon(int bound) { return _beacon.Wait(bound); }
            private void Serve()
            {
                try
                {
                    while (true)
                    {
                        TcpClient client = _listener.AcceptTcpClient(); lock (_gate) { if (_stop) { client.Close(); return; } _client = client; }
                        try
                        {
                            using (client) using (NetworkStream stream = client.GetStream())
                            {
                                stream.ReadTimeout = 5000; stream.WriteTimeout = 5000; var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, true);
                                string line = reader.ReadLine(); if (line == null) continue; if (line.Length > 4096) throw new InvalidDataException("request line bound"); string[] parts = line.Split(' '); string target = parts.Length > 1 ? parts[1].Split('?')[0] : "";
                                for (int n = 0; n < 64; n++) { string header = reader.ReadLine(); if (header == null || header.Length == 0) break; if (n == 63) throw new InvalidDataException("header count bound"); }
                                if (target == "/idle500" && !_idle.Wait(120000)) throw new TimeoutException("owned idle response hold elapsed");
                                if (target == "/idle-beacon") _beacon.Set();
                                int status = target == "/error500" || target == "/repeat500" || target == "/idle500" || target == "/t9" ? 500 : target == "/error503" ? 503 : 200;
                                string body = target.StartsWith("/t", StringComparison.Ordinal) ? Page(target) : "response";
                                byte[] bytes = new UTF8Encoding(false, true).GetBytes(body); byte[] head = Encoding.ASCII.GetBytes("HTTP/1.1 " + status.ToString(CultureInfo.InvariantCulture) + " Controlled\r\nContent-Type: text/html; charset=utf-8\r\nCache-Control: no-store\r\nContent-Length: " + bytes.Length + "\r\nConnection: close\r\n\r\n"); stream.Write(head, 0, head.Length); stream.Write(bytes, 0, bytes.Length); stream.Flush();
                                Responses.Add(new JsonObject { ["requestTarget"] = target, ["status"] = status, ["serverWriteReturnedUtc"] = DateTimeOffset.UtcNow.ToString("O"), ["meaning"] = "Controlled server write only; SDK admission is independently queried" });
                            }
                        }
                        catch (IOException) { } catch (SocketException) { }
                        finally { lock (_gate) _client = null; }
                    }
                }
                catch (Exception failure) { lock (_gate) if (!_stop) _failure = failure; }
            }
            private string Page(string target)
            {
                string script = target == "/t7" ? "fetch('/error500').then(r=>r.text()).then(()=>document.getElementById('ready').textContent='ready');" : target == "/t8" ? "Promise.all([fetch('/repeat500'),fetch('/repeat500'),fetch('/error503')]).then(()=>document.getElementById('ready').textContent='ready');" : target == "/t9" ? "fetch('/idle500').then(r=>r.text()).then(()=>{document.getElementById('ready').textContent='ready';fetch('/idle-beacon')});" : "document.getElementById('ready').textContent='ready';";
                if (target == "/t10") script += "console.log('literal console 500');console.log(" + JsonSerializer.Serialize(ConsolePayload) + ");";
                string verdict = _red && target == "/t10" ? "different-actual-on200" : "expected-green";
                return "<!doctype html><meta charset=utf-8><title>Owned Jenkins course</title><h1 id=greeting>Hello Mega</h1><input id=field value=' Value 雪🙂 &lt;&amp;&gt; '><p id=raw> raw 雪🙂 &lt;&amp;&gt; \n </p><p id=empty></p><p id=verdict>" + verdict + "</p><button id=show onclick=\"document.getElementById('hidden').style.display='block'\">show</button><div id=hidden style='display:none'>ready</div><p id=ready>pending</p><table id=table><tr><th>Name</th><th>Id</th><th>Total</th></tr><tr><td>Beta</td><td>99</td><td>9</td></tr><tr><td> Alpha 雪🙂 </td><td>42</td><td>7</td></tr><tr><td>Empty key</td><td></td><td>0</td></tr></table><div id=scene style='width:500px;height:350px;background:#336699'></div><script>let n=0;setInterval(()=>document.getElementById('scene').style.background=++n%2?'#993366':'#336699',250);" + script + "</script>";
            }
            internal void Stop() { lock (_gate) { _stop = true; if (_client != null) _client.Close(); } _idle.Set(); if (_listener != null) _listener.Stop(); if (_thread != null && !_thread.Join(10000)) throw new TimeoutException("owned application thread did not join"); if (_failure != null) throw new InvalidOperationException("owned application failed", _failure); _idle.Dispose(); _beacon.Dispose(); }
        }
    }

    internal sealed class JenkinsCourseOccurrence
    {
        internal int Script, Iteration, AnswerOffset, RowCount;
        internal string Name, OccurrenceId, Origin, Attempt, Invocation;
        internal string[] SlimAnswers;
        internal JsonObject Input, Binding, Overview, Http500, Http5xx, EndpointQuery;
        internal Exception AssertionFailure;
        internal readonly List<JsonObject> RowPages = new List<JsonObject>(), Commands = new List<JsonObject>(), Index = new List<JsonObject>(), Jobs = new List<JsonObject>(), Samples = new List<JsonObject>();
    }
}