//◆ Scope: Drives GIGA's real external-runner courses and retains their observations for the pinned-wiki oracle.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.ProductGoals
{
    //◆ Scope:
    //◆   Covers:     A real external-runner transcript, explicit child environment, owned nested Jobs and retained
    //◆               diagnostic roots.
    //◆   Excludes:   Business verdicts or reading GIGA's oracle truth. The outer Fact owns those.
    internal static class GigaWalkingCourse
    {
        internal const string Transcript = "giga-walking-course.txt";
        //◇ CiteReliedOnFact:
        //◇   Source:     The retained raw Slim report.
        //◇   Fact:       DriverClockObservation reads its observe-clock lines directly, separate from the course
        //◇               transcript.
        internal const string RawReport = "slim-report.txt";
        internal const string LocateRead = "giga-course-locate.txt";
        internal const string RowsRead = "giga-course-rows.txt";
        internal const string SeriesRead = "giga-course-series.txt";
        internal const string OverviewRead = "giga-course-overview.txt";
        internal const string FinalWaitRead = "giga-course-final.txt";
        internal const string PublicationParentFile = "publication-parent.txt";
        internal const string Page = "GigaWalkingGreen";
        internal const string Group = "Walking";

        //◆ BoundInference:
        //◆   From:       Driver completion or NotEstablished.
        //◆   Warrants:   The signal concerns arrangement, Slim transport, owned exit and cleanup, and the recorded
        //◆               envelope, including a failed public review after the driver end.
        //◆   LeavesOpen: A business verdict.
        internal const int NotEstablished = 7;

        private const int SessionBoundMs = 45000;
        private const int RowBoundMs = 8000;

        private const int SlimRunBoundMs = 90000;
        private const int SoftSlimRunBoundMs = 120000;
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Poll actual confirmation for 60 seconds.
        //◇   Because:    A real WaitExpired/ContinuationPermitted drives the ContinuedFailure window with its 10-second
        //◇               lead-in. No artificial sleep supplies the window.
        private const int SoftConfirmationOperationTimeoutMs = 60000;
        private const int ReviewBoundMs = 10000;
        private const int RowsPageBoundMs = 10000;
        private const int RowsPageLimit = 5;
        private const int FinalWaitTimeoutSeconds = 20;
        private const int FinalWaitBoundMs = 25000;

        //◇ CiteReliedOnFact:
        //◇   Source:     The external application's disabled-attribute readiness.
        //◇   Fact:       Fixed acknowledgement/debounce idles are timing assumptions outside Mega vocabulary. Only the
        //◇               independent post-run business oracle validates the effects.
        private const int AcknowledgementIdleMs = 1500;
        private const int DraftIdleMs = 1500;
        private static readonly Regex RunIdentity = new Regex("^[A-Za-z0-9_-]{1,40}$", RegexOptions.CultureInvariant);

        internal static int Run(string applicationUri, string runIdentity)
        {
            string profile;
            string refusal = Refusal(applicationUri, runIdentity, out profile);
            if (refusal != null)
            {
                Console.Error.WriteLine("giga walking course refused: " + refusal);
                return NotEstablished;
            }
            string caseRoot = Path.Combine(Path.GetTempPath().TrimEnd('\\'), "mega-giga-" + runIdentity);
            //◆ Invariant:    Refuse a pre-existing case root. A new run identity grants no custody over existing
            //◆               history.
            if (Directory.Exists(caseRoot))
            {
                Console.Error.WriteLine("giga walking course refused: a case root already exists and is never discarded: " + caseRoot);
                return NotEstablished;
            }
            try
            {
                Directory.CreateDirectory(Path.Combine(caseRoot, "data", ".frames"));
                Directory.CreateDirectory(Path.Combine(caseRoot, "settings"));
                Directory.CreateDirectory(Path.Combine(caseRoot, "temp"));
            }
            catch (Exception failure)
            {
                Console.Error.WriteLine("giga walking course could not stage its own case root " + caseRoot + ": " + failure);
                return NotEstablished;
            }
            using (var record = new CourseRecord(Path.Combine(caseRoot, Transcript)))
            {
                try
                {
                    string runnerImage = Path.Combine(VerifiedRunnerFolder(), "Runner.exe");
                    string fixtureAssembly;
                    string stage = StageOwnedFixture(out fixtureAssembly);
                    record.Add("owned-stage " + ChildText.Encode(stage));
                    WriteOwnedPolicy(profile, stage);
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Use a short owned TEMP publication parent as ReadRoot.
                    //◇   Because:    The producer needs room for its execution/activation namespace. The outer Fact
                    //◇               owns cleanup.
                    string publicationParent = AllocatePublicationParent();
                    File.WriteAllText(Path.Combine(caseRoot, PublicationParentFile), publicationParent, new UTF8Encoding(false));
                    Dictionary<string, string> environment = CompleteEnvironment(caseRoot, publicationParent);

                    CourseScript script = profile == GigaWalkingTruth.SoftRuntimeProfile
                        ? SoftScript(applicationUri, runIdentity)
                        : Script(applicationUri, runIdentity);
                    int slimRunBoundMs = profile == GigaWalkingTruth.SoftRuntimeProfile ? SoftSlimRunBoundMs : SlimRunBoundMs;
                    string stepsPath = Path.Combine(caseRoot, "slim-steps.txt");
                    string reportPath = Path.Combine(caseRoot, RawReport);
                    File.WriteAllLines(stepsPath, script.Steps);
                    string slimOut = Path.Combine(caseRoot, "slim.out");
                    string slimErr = Path.Combine(caseRoot, "slim.err");
                    string slimLine = JobLaunch.Quote(FixtureEntryCase.ExecutablePath) + " slim " + JobLaunch.Quote(runnerImage) + " " +
                        JobLaunch.Quote(fixtureAssembly) + " " + JobLaunch.Quote(stepsPath) + " " + JobLaunch.Quote(reportPath);
                    JobLaunchResult launch = JobLaunch.RunWithEnvironment(slimLine, caseRoot, environment, slimOut, slimErr, slimRunBoundMs);
                    string[] reported = File.Exists(reportPath)
                        ? Shared(reportPath).Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries)
                        : new string[0];
                    var run = new SlimRun(launch, reported, Shared(slimErr), caseRoot);

                    record.Add("launch-complete " + Said(run.Launch.NormalCompletion));
                    record.Add("runner-exit " + (run.RunnerExit ?? "none"));
                    record.Add("drained " + Said(run.Drained));
                    for (int i = 0; i < run.Answers.Length; i++)
                        record.Add("answer " + Number(i) + " " + ChildText.Encode(run.Answers[i]));
                    foreach (SlimObservation observation in run.Observations)
                        foreach (SlimMember member in observation.Members)
                            record.Add("observed-member " + Number(member.Pid) + " " + Number(member.CreatedTicks) + " " + ChildText.Encode(member.Image));

                    bool envelopeComplete = run.Launch.NormalCompletion && run.Answers.Length == script.Calls;
                    if (!envelopeComplete)
                    {
                        record.Add("end faulted " + ChildText.Encode("the Slim envelope did not complete: " + run.Describe()));
                        return NotEstablished;
                    }
                    record.Add("end complete");

                    string executionId, activationId;
                    LocateExecution(caseRoot, runIdentity, environment, record, out executionId, out activationId);
                    record.Add("execution " + ChildText.Encode(executionId) + " " + ChildText.Encode(activationId));
                    ReadShippingReview(caseRoot, environment, executionId, activationId, record);
                    if (run.Launch.NormalCompletion && run.Launch.CleanupConfirmed
                        && !run.Launch.ForcedCleanup && run.Drained)
                        StockRunnerCase.RemoveOwnHostPackage(stage);
                    return FixtureEntryChild.Completed;
                }
                catch (Exception failure)
                {
                    try { record.RecordFailure(failure); }
                    catch (IOException) { }
                    return NotEstablished;
                }
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Recheck every stock-runner file's SHA-256 in place.
        //◇   Because:    GIGA's external-runner contract gives the child no separate runner deployment choice.
        private static string VerifiedRunnerFolder()
        {
            string folder = PinnedStockRunner.Folder;
            foreach (KeyValuePair<string, string> pinned in PinnedStockRunner.Files)
            {
                string path = Path.Combine(folder, pinned.Key);
                string actual = Sha256Of(path);
                if (actual != pinned.Value) throw new InvalidOperationException("the pinned stock runner file " + path + " has SHA-256 " + actual);
            }
            return folder;
        }


        private static string Sha256Of(string path)
        {
            using (SHA256 hash = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
            {
                byte[] digest = hash.ComputeHash(stream);
                var text = new StringBuilder(digest.Length * 2);
                foreach (byte b in digest) text.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return text.ToString();
            }
        }

        private static string AllocatePublicationParent()
        {
            string parent = Path.GetTempPath().TrimEnd('\\');
            for (int attempt = 0; attempt < 8; attempt++)
            {
                string path = Path.Combine(parent, Guid.NewGuid().ToString("N").Substring(0, 8));
                if (Directory.Exists(path) || File.Exists(path)) continue;
                Directory.CreateDirectory(path);
                return path;
            }
            throw new IOException("could not allocate a fresh short publication parent after name collisions");
        }

        //◆ Scope:
        //◆   Covers:     The actual inherited Windows/user context for the GIGA target and explicit case-owned
        //◆               overrides, including replacement of TEMP and TMP.
        //◆   Excludes:   Claiming the 60-second soft cut as a configurable runner transport budget.
        internal static Dictionary<string, string> CompleteEnvironment(string caseRoot, string publicationParent)
        {
            string temp = Path.Combine(caseRoot, "temp");
            var environment = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (System.Collections.DictionaryEntry inherited in Environment.GetEnvironmentVariables())
                environment[(string)inherited.Key] = (string)inherited.Value;
            environment["TEMP"] = temp;
            environment["TMP"] = temp;
            //◆ Scope:
            //◆   Covers:     The three supported deployment inputs and public review byte allowance.
            //◆   Excludes:   Setting fixture or runtime transport budgets, capacities, viewport or derived
            //◆               package/policy locations.
            environment["MEGA_DATA_ROOT"] = Path.Combine(caseRoot, "data");
            environment["MEGA_PUBLICATION_ROOT"] = publicationParent;
            environment["MEGA_BROWSER_EXECUTABLE"] = PinnedBrowserImage.Image;
            return environment;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Locate by exact run/test/attempt and keep the raw answer.
        //◇   Because:    A repeated same-name occurrence cannot supply this execution's identity.
        private static void LocateExecution(string caseRoot, string runIdentity, Dictionary<string, string> environment,
            CourseRecord record, out string executionId, out string activationId)
        {
            executionId = null;
            activationId = null;
            string locateOut = Path.Combine(caseRoot, "review-locate.out");
            string locateErr = Path.Combine(caseRoot, "review-locate.err");
            string locateLine = JobLaunch.Quote(ShippingRuntimeCommand.ExecutablePath) + " --mega-review locate --run " +
                JobLaunch.Quote("giga-runner-" + runIdentity) + " --test " + JobLaunch.Quote("giga-script-" + runIdentity) +
                " --attempt " + JobLaunch.Quote("giga-attempt-" + runIdentity) + " --format json";
            JobLaunchResult locateLaunch = JobLaunch.RunWithEnvironment(locateLine, caseRoot, environment, locateOut, locateErr, ReviewBoundMs);
            string locateOutput = File.Exists(locateOut) ? Shared(locateOut) : "";
            File.WriteAllText(Path.Combine(caseRoot, LocateRead), locateOutput, new UTF8Encoding(false));
            record.Add("locate-process " + ChildText.Encode(locateLaunch.Describe()));
            string failure = ReadLocatedExecution(locateLaunch.NormalCompletion, locateLaunch.ExitCode, locateOutput,
                out executionId, out activationId);
            if (failure != null)
                throw new InvalidDataException(failure + "; " + locateLaunch.Describe() + "; stdout=" + locateOut
                    + "; stderr=" + locateErr);
        }

        internal static string ReadLocatedExecution(bool normalCompletion, int exitCode, string output,
            out string executionId, out string activationId)
        {
            executionId = null;
            activationId = null;
            if (!normalCompletion) return "GIGA locate did not complete normally";
            if (exitCode != 0) return "GIGA locate returned exit " + Number(exitCode);
            if (string.IsNullOrEmpty(output)) return "GIGA locate returned no output";
            try
            {
                using (JsonDocument document = JsonDocument.Parse(output))
                {
                    JsonElement answer, items;
                    if (document.RootElement.ValueKind != JsonValueKind.Object
                        || !document.RootElement.TryGetProperty("answer", out answer)
                        || answer.ValueKind != JsonValueKind.Object || !answer.TryGetProperty("items", out items)
                        || items.ValueKind != JsonValueKind.Array || items.GetArrayLength() != 1)
                        return "GIGA locate did not return exactly one execution";
                    foreach (JsonElement item in items.EnumerateArray())
                    {
                        JsonElement binding, execution, activation;
                        if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("binding", out binding)
                            || binding.ValueKind != JsonValueKind.Object
                            || !binding.TryGetProperty("executionId", out execution)
                            || execution.ValueKind != JsonValueKind.String
                            || !binding.TryGetProperty("activationId", out activation)
                            || activation.ValueKind != JsonValueKind.String
                            || string.IsNullOrEmpty(execution.GetString()) || string.IsNullOrEmpty(activation.GetString()))
                            return "GIGA locate returned an invalid execution binding";
                        executionId = execution.GetString();
                        activationId = activation.GetString();
                    }
                }
            }
            catch (JsonException failure) { return "GIGA locate returned invalid JSON: " + failure.Message; }
            return null;
        }

        //◆ Scope:
        //◆   Covers:     Public rows and resource series across their continuations, plus overview and final wait.
        //◆   Excludes:   The independent business verdict.
        private static void ReadShippingReview(string caseRoot, Dictionary<string, string> environment, string executionId, string activationId, CourseRecord record)
        {
            var rowsPages = new StringBuilder();
            string after = null;
            for (int page = 1; page <= RowsPageLimit; page++)
            {
                string rowsOut = Path.Combine(caseRoot, "review-rows-" + page + ".out");
                string rowsErr = Path.Combine(caseRoot, "review-rows-" + page + ".err");
                string rowsLine = JobLaunch.Quote(ShippingRuntimeCommand.ExecutablePath) + " --mega-review rows --execution " +
                    JobLaunch.Quote(executionId) + " --activation " + JobLaunch.Quote(activationId) +
                    " --format json --max-items 200 --max-bytes 1048576" +
                    (after == null ? "" : " --after " + JobLaunch.Quote(after));
                JobLaunchResult rowsLaunch = JobLaunch.RunWithEnvironment(rowsLine, caseRoot, environment, rowsOut, rowsErr, RowsPageBoundMs);
                string pageOutput = File.Exists(rowsOut) ? Shared(rowsOut) : "";
                rowsPages.Append(pageOutput.TrimEnd('\r', '\n')).Append('\n');
                record.Add("rows-page-" + Number(page) + " " + Said(rowsLaunch.NormalCompletion) + " " + Number(rowsLaunch.ExitCode));
                if (!rowsLaunch.NormalCompletion || rowsLaunch.ExitCode != 0 || pageOutput.Length == 0) break;
                try
                {
                    using (JsonDocument document = JsonDocument.Parse(pageOutput))
                    {
                        JsonElement answer = document.RootElement.GetProperty("answer");
                        string status = answer.GetProperty("status").GetString();
                        JsonElement afterElement = answer.GetProperty("after");
                        after = afterElement.ValueKind == JsonValueKind.Null ? null : afterElement.GetString();
                        if (after == null || (status != "Found" && status != "Partial")) break;
                    }
                }
                catch (JsonException) { break; }
            }
            File.WriteAllText(Path.Combine(caseRoot, RowsRead), rowsPages.ToString(), new UTF8Encoding(false));


            var seriesPages = new StringBuilder();
            after = null;
            for (int page = 1; page <= RowsPageLimit; page++)
            {
                string seriesOut = Path.Combine(caseRoot, "review-series-" + page + ".out");
                string seriesErr = Path.Combine(caseRoot, "review-series-" + page + ".err");
                string seriesLine = JobLaunch.Quote(ShippingRuntimeCommand.ExecutablePath) + " --mega-review series --execution " +
                    JobLaunch.Quote(executionId) + " --activation " + JobLaunch.Quote(activationId) +
                    " --format json --max-items 200 --max-bytes 1048576" +
                    (after == null ? "" : " --after " + JobLaunch.Quote(after));
                JobLaunchResult seriesLaunch = JobLaunch.RunWithEnvironment(seriesLine, caseRoot, environment, seriesOut, seriesErr, RowsPageBoundMs);
                string seriesPageOutput = File.Exists(seriesOut) ? Shared(seriesOut) : "";
                seriesPages.Append(seriesPageOutput.TrimEnd('\r', '\n')).Append('\n');
                record.Add("series-page-" + Number(page) + " " + Said(seriesLaunch.NormalCompletion) + " " + Number(seriesLaunch.ExitCode));
                if (!seriesLaunch.NormalCompletion || seriesLaunch.ExitCode != 0 || seriesPageOutput.Length == 0) break;
                try
                {
                    using (JsonDocument document = JsonDocument.Parse(seriesPageOutput))
                    {
                        JsonElement answer = document.RootElement.GetProperty("answer");
                        string status = answer.GetProperty("status").GetString();
                        JsonElement afterElement = answer.GetProperty("after");
                        after = afterElement.ValueKind == JsonValueKind.Null ? null : afterElement.GetString();
                        if (after == null || (status != "Found" && status != "Partial")) break;
                    }
                }
                catch (JsonException) { break; }
            }
            File.WriteAllText(Path.Combine(caseRoot, SeriesRead), seriesPages.ToString(), new UTF8Encoding(false));

            string overviewOut = Path.Combine(caseRoot, "review-overview.out");
            string overviewErr = Path.Combine(caseRoot, "review-overview.err");
            string overviewLine = JobLaunch.Quote(ShippingRuntimeCommand.ExecutablePath) + " --mega-review overview --execution " +
                JobLaunch.Quote(executionId) + " --activation " + JobLaunch.Quote(activationId) + " --format json";
            JobLaunch.RunWithEnvironment(overviewLine, caseRoot, environment, overviewOut, overviewErr, ReviewBoundMs);
            File.WriteAllText(Path.Combine(caseRoot, OverviewRead), File.Exists(overviewOut) ? Shared(overviewOut) : "", new UTF8Encoding(false));

            string finalOut = Path.Combine(caseRoot, "review-final.out");
            string finalErr = Path.Combine(caseRoot, "review-final.err");
            string finalReport = Path.Combine(caseRoot, "review-final-report.json");
            string finalLine = JobLaunch.Quote(ShippingRuntimeCommand.ExecutablePath) + " --mega-final-wait --report-file " +
                JobLaunch.Quote(finalReport) + " --execution " + JobLaunch.Quote(executionId) + " " + JobLaunch.Quote(activationId) +
                " --timeout-seconds " + Number(FinalWaitTimeoutSeconds) + " --poll-ms 500";
            JobLaunchResult finalLaunch = JobLaunch.RunWithEnvironment(finalLine, caseRoot, environment, finalOut, finalErr, FinalWaitBoundMs);
            File.WriteAllText(Path.Combine(caseRoot, FinalWaitRead), File.Exists(finalReport) ? Shared(finalReport) : "", new UTF8Encoding(false));
            record.Add("final-wait-complete " + Said(finalLaunch.NormalCompletion));
            record.Add("final-wait-exit " + (finalLaunch.NormalCompletion ? Number(finalLaunch.ExitCode) : "none"));
        }

        private static string Shared(string path)
        {
            if (!File.Exists(path)) return "";
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream))
                return reader.ReadToEnd();
        }

        //◆ Precondition:
        //◆   Requires:   GIGA supplies this course's run identity and the exact walking-green or walking-soft URI at
        //◆               readyDelayMs=0.
        //◆   By:         Reject other profiles or mapping changes before driving a path outside the transcribed truth.
        private static string Refusal(string applicationUri, string runIdentity, out string profile)
        {
            profile = null;
            if (runIdentity == null || !RunIdentity.IsMatch(runIdentity)) return "the run identity is not GIGA's own [A-Za-z0-9_-]{1,40}";
            if (string.IsNullOrEmpty(applicationUri)) return "the application URI is required";
            Uri application;
            if (!Uri.TryCreate(applicationUri, UriKind.Absolute, out application)) return "the application URI is not absolute: " + applicationUri;
            if (application.Scheme != Uri.UriSchemeHttp || application.Host != "127.0.0.1") return "the application URI is not a local GIGA address: " + applicationUri;
            if (application.AbsolutePath != "/vs1/walking") return "the application URI is not the walking surface: " + applicationUri;
            if (application.Query == ApplicationQuery(GigaWalkingTruth.RuntimeProfile, runIdentity))
            {
                profile = GigaWalkingTruth.RuntimeProfile;
                return null;
            }
            if (application.Query == ApplicationQuery(GigaWalkingTruth.SoftRuntimeProfile, runIdentity))
            {
                profile = GigaWalkingTruth.SoftRuntimeProfile;
                return null;
            }
            return "the application URI is not this transcription's walking-green or walking-soft query: " + applicationUri;
        }

        internal static string ApplicationQuery(string profile, string runIdentity)
        {
            return "?profile=" + profile + "&runIdentity=" + runIdentity + "&readyDelayMs=0";
        }

        internal static string ApplicationQuery(string runIdentity)
        {
            return ApplicationQuery(GigaWalkingTruth.RuntimeProfile, runIdentity);
        }

        internal static string SoftApplicationQuery(string runIdentity)
        {
            return ApplicationQuery(GigaWalkingTruth.SoftRuntimeProfile, runIdentity);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the default green policy and insert one required failure-video obligation for soft on a
        //◇               private stage.
        //◇   Because:    The deployed stage owns the active policy. Editing the build output's shared sibling file
        //◇               would change unrelated runs.
        private static void WriteOwnedPolicy(string profile, string stage)
        {
            var lines = new List<string>(StockRunnerCase.EvidenceSettings);
            if (profile == GigaWalkingTruth.SoftRuntimeProfile)
                lines.Insert(lines.Count - 1, "obligation=FailureVideo,Required,ContinuedFailure");
            File.WriteAllText(StockRunnerCase.SettingsFileFor(stage), string.Join("\n", lines) + "\n",
                new UTF8Encoding(false));
        }

        //◆ Scope:
        //◆   Covers:     Private sibling fixture and shipping-host packages and their case-owned policy.
        //◆   Excludes:   Copying or changing the in-place verified stock runner.
        private static string StageOwnedFixture(out string fixtureAssembly)
        {
            string stage = StockRunnerCase.StageOwnHostPackage();
            string entry = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..",
                "Exposes_FitSharpFixture.Entry"));
            string deployment = Path.Combine(stage, "fixture");
            StockRunnerCase.CopyPackage(entry, deployment);
            fixtureAssembly = Path.Combine(deployment, StockRunnerCase.FixtureAssembly);
            if (!File.Exists(fixtureAssembly))
                throw new InvalidOperationException("staging " + entry + " did not produce " + fixtureAssembly);
            return stage;
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     Pinned green wiki order and values.
        //◇   Fact:       28 business rows and 11 arrangement rows. Drop only the HSAC css= prefix. Open the session
        //◇               before viewport, synchronize on visible commits and use EndSession for teardown.
        internal static CourseScript Script(string applicationUri, string runIdentity)
        {
            var build = new Builder();
            build.Make();
            build.Call("BeginExecution", "giga-attempt-" + runIdentity, "giga-invocation-" + runIdentity,
                "giga-runner-" + runIdentity, "giga-script-" + runIdentity);
            build.Row("SetOperationTimeout", "", Number(SessionBoundMs));
            build.Row("EstablishSession", applicationUri);
            build.Observe();
            build.Row("ConfigureViewport", "", GigaWalkingTruth.Viewport);
            build.Row("SetOperationTimeout", "", Number(RowBoundMs));
            build.Row("VerifyProperty", Css("session-state"), "text", GigaWalkingTruth.SessionState);
            build.Idle(AcknowledgementIdleMs);
            build.Row("EnterText", Css("login-username"), GigaWalkingTruth.User);
            build.Row("EnterText", Css("login-password"), GigaWalkingTruth.Password);
            build.Row("ActivateTarget", Css("login-submit"));
            build.Row("WaitCondition", Css("open-payroll"), "Verification", "visible");
            build.Row("ActivateTarget", Css("open-payroll"));
            build.Row("WaitCondition", LoadPayRun, "Verification", "visible");
            build.Row("ActivateTarget", LoadPayRun);
            build.Row("WaitCondition", Css("loaded-pay-run-id"), "Verification", "text_equals", GigaWalkingTruth.PayRun);
            build.Row("VerifyProperty", Css("loaded-pay-run-id"), "text", GigaWalkingTruth.PayRun);
            build.Row("ActivateTarget", Css("open-quick-entry"));
            build.Row("WaitCondition", Css("visible-save-count"), "Verification", "text_equals", GigaWalkingTruth.VisibleSaveLabels);
            build.Row("VerifyProperty", Css("visible-save-count"), "text", GigaWalkingTruth.VisibleSaveLabels);
            build.Row("ActivateTarget", InQuickEntry(Css("choose-employee") + "[data-employee-id='" + GigaWalkingTruth.Employee + "']"));
            build.Row("WaitCondition", Css("selected-employee"), "Verification", "text_equals", GigaWalkingTruth.Employee);
            build.Row("ActivateTarget", InQuickEntry(Css("choose-code") + "[data-code-id='" + GigaWalkingTruth.Code + "']"));
            build.Row("WaitCondition", Css("selected-code"), "Verification", "text_equals", GigaWalkingTruth.Code);
            build.Row("EnterText", InQuickEntry(Css("hours-input")), GigaWalkingTruth.Hours);
            build.Idle(DraftIdleMs);
            build.Row("ActivateTarget", InQuickEntry(Css("quick-entry-save")));
            build.Row("WaitCondition", Css("save-toast"), "Verification", "text_equals", GigaWalkingTruth.Toast);
            build.Row("VerifyProperty", Css("save-toast"), "text", GigaWalkingTruth.Toast);
            build.Row("VerifyProperty", Css("grid-row-count"), "text", GigaWalkingTruth.GridRows);
            build.Row("VerifyProperty", Css("save-attempt-count"), "text", GigaWalkingTruth.SaveAttempts);
            build.Row("VerifyProperty", Css("save-effect-count"), "text", GigaWalkingTruth.SaveEffects);
            build.Row("VerifyProperty", Css("decoy-save-click-count"), "text", GigaWalkingTruth.DecoySaves);
            build.Row("VerifyProperty", Css("grid-run-identity"), "text", runIdentity);
            build.Row("VerifyProperty", Css("grid-pay-run-id"), "text", GigaWalkingTruth.PayRun);
            build.Row("VerifyProperty", Css("grid-employee-id"), "text", GigaWalkingTruth.Employee);
            build.Row("VerifyProperty", Css("grid-code"), "text", GigaWalkingTruth.Code);
            build.Row("VerifyProperty", Css("grid-hours"), "text", GigaWalkingTruth.Hours);
            build.Row("ActivateTarget", Css("logout"));
            build.Row("WaitCondition", Css("session-state"), "Verification", "text_equals", GigaWalkingTruth.SessionState);
            build.Row("VerifyProperty", Css("session-state"), "text", GigaWalkingTruth.SessionState);
            build.Row("VerifyProperty", Css("completion-state"), "text", GigaWalkingTruth.Completion);
            build.Row("EndSession", "");
            build.Call("EndExecution");
            build.Call("Dispose");
            return new CourseScript(build.Rows, build.Steps, build.Calls, References(runIdentity));
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     Pinned WalkingSoft.wiki and public/vs1-walking.js.
        //◇   Fact:       The save commits and sets SoftToast without the real confirmation the additional business
        //◇               check requires.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Observe save commitment before the Verification wait and bracket it with driver-clock marks.
        //◇   Because:    The one real 60-second timeout must be the first and only ContinuedFailure trigger. The outer
        //◇               Fact measures elapsed independently of video extent.
        internal static CourseScript SoftScript(string applicationUri, string runIdentity)
        {
            var build = new Builder();
            build.Make();
            build.Call("BeginExecution", "giga-attempt-" + runIdentity, "giga-invocation-" + runIdentity,
                "giga-runner-" + runIdentity, "giga-script-" + runIdentity);
            build.Row("SetOperationTimeout", "", Number(SessionBoundMs));
            build.Row("EstablishSession", applicationUri);
            build.Observe();
            build.Row("ConfigureViewport", "", GigaWalkingTruth.Viewport);
            build.Row("SetOperationTimeout", "", Number(RowBoundMs));
            build.Idle(AcknowledgementIdleMs);
            build.Row("EnterText", Css("login-username"), GigaWalkingTruth.User);
            build.Row("EnterText", Css("login-password"), GigaWalkingTruth.Password);
            build.Row("ActivateTarget", Css("login-submit"));
            build.Row("WaitCondition", Css("open-payroll"), "Verification", "visible");
            build.Row("ActivateTarget", Css("open-payroll"));
            build.Row("WaitCondition", LoadPayRun, "Verification", "visible");
            build.Row("ActivateTarget", LoadPayRun);
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Use Neutral for loaded pay-run and form readiness.
            //◇   Because:    These waits synchronize the course without adding a wiki business assertion.
            build.Row("WaitCondition", Css("loaded-pay-run-id"), "Neutral", "text_equals", GigaWalkingTruth.PayRun);
            build.Row("ActivateTarget", Css("open-quick-entry"));
            build.Row("WaitCondition", Css("quick-entry-form"), "Neutral", "visible");
            build.Row("ActivateTarget", InQuickEntry(Css("choose-employee") + "[data-employee-id='" + GigaWalkingTruth.Employee + "']"));
            build.Row("WaitCondition", Css("selected-employee"), "Neutral", "text_equals", GigaWalkingTruth.Employee);
            build.Row("ActivateTarget", InQuickEntry(Css("choose-code") + "[data-code-id='" + GigaWalkingTruth.Code + "']"));
            build.Row("WaitCondition", Css("selected-code"), "Neutral", "text_equals", GigaWalkingTruth.Code);
            build.Row("EnterText", InQuickEntry(Css("hours-input")), GigaWalkingTruth.Hours);
            build.Idle(DraftIdleMs);
            build.Row("ActivateTarget", InQuickEntry(Css("quick-entry-save")));
            build.Row("WaitCondition", Css("save-effect-count"), "Neutral", "text_equals", GigaWalkingTruth.SaveEffects);
            build.Row("VerifyProperty", Css("grid-row-count"), "text", GigaWalkingTruth.GridRows);
            build.Row("VerifyProperty", Css("save-effect-count"), "text", GigaWalkingTruth.SaveEffects);
            build.ObserveClock("soft-confirmation-wait-start");
            build.Row("SetOperationTimeout", "", Number(SoftConfirmationOperationTimeoutMs));
            build.Row("WaitCondition", Css("save-toast"), "Verification", "text_equals", GigaWalkingTruth.Toast);
            build.ObserveClock("soft-confirmation-wait-elapsed");
            build.Row("ResetOperationTimeout", "");
            //◇ CiteReliedOnFact:
            //◇   Source:     WalkingSoft.wiki's remaining literal checks.
            //◇   Fact:       Its mismatch toast and later business facts remain independently asserted after the real
            //◇               confirmation failure.
            build.Row("VerifyProperty", Css("save-toast"), "text", GigaWalkingTruth.SoftToast);
            build.Row("VerifyProperty", Css("grid-run-identity"), "text", runIdentity);
            build.Row("ActivateTarget", Css("logout"));
            build.Row("WaitCondition", Css("session-state"), "Verification", "text_equals", GigaWalkingTruth.SessionState);
            build.Row("VerifyProperty", Css("session-state"), "text", GigaWalkingTruth.SessionState);
            build.Row("EndSession", "");
            build.Call("EndExecution");
            build.Call("Dispose");
            return new CourseScript(build.Rows, build.Steps, build.Calls, References(runIdentity));
        }

        internal static string References(string runIdentity)
        {
            return "run giga-runner-" + runIdentity + ", test giga-script-" + runIdentity + ", attempt giga-attempt-" + runIdentity;
        }

        private static string LoadPayRun
        {
            get { return Css("pay-run-row") + "[data-pay-run-id='" + GigaWalkingTruth.PayRun + "'] " + Css("load-pay-run"); }
        }

        private static string InQuickEntry(string selector)
        {
            return Css("quick-entry-form") + " " + selector;
        }

        private static string Css(string testId)
        {
            return "[data-testid='" + testId + "']";
        }

        private static string Said(bool fact)
        {
            return fact ? "true" : "false";
        }

        private static string Number(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Create the transcript exclusively and flush each shared-readable line.
        //◇   Because:    An outer interruption must retain already established facts without calling the transcript
        //◇               complete.
        internal sealed class CourseRecord : IDisposable
        {
            private readonly StreamWriter _writer;
            private bool _endRecorded;

            internal CourseRecord(string path)
            {
                _writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read), new UTF8Encoding(false)) { AutoFlush = true };
            }

            internal void Add(string line)
            {
                bool ending = line.StartsWith("end ", StringComparison.Ordinal);
                if (ending && _endRecorded) throw new InvalidDataException("the course end is already recorded");
                _writer.WriteLine(line);
                if (ending) _endRecorded = true;
            }

            internal void RecordFailure(Exception failure)
            {
                Add((_endRecorded ? "review-fault " : "end faulted ") + ChildText.Encode(failure.ToString()));
            }

            public void Dispose()
            {
                _writer.Dispose();
            }
        }

        private sealed class Builder
        {
            internal readonly List<string[]> Rows = new List<string[]>();
            internal readonly List<string> Steps = new List<string>();
            internal int Calls;

            internal void Make()
            {
                Steps.Add(StockRunnerCase.Step("make"));
                Calls++;
            }

            internal void Call(params string[] arguments)
            {
                Steps.Add(StockRunnerCase.Step("call", arguments));
                Calls++;
            }

            internal void Observe()
            {
                Steps.Add(StockRunnerCase.Step("observe"));
            }

            internal void ObserveClock(string label)
            {
                Steps.Add(StockRunnerCase.Step("observe-clock", label));
            }

            internal void Idle(int milliseconds)
            {
                Steps.Add(StockRunnerCase.Step("pause", Number(milliseconds)));
            }

            internal void Row(params string[] cells)
            {
                Rows.Add(cells);
                Call("ExecuteAuthoredRow", Page, Number(Rows.Count), Group, cells[0], string.Join("\t", cells, 1, cells.Length - 1));
            }
        }
    }

    internal sealed class CourseScript
    {
        internal CourseScript(List<string[]> rows, List<string> steps, int calls, string references)
        {
            Rows = rows;
            Steps = steps;
            Calls = calls;
            References = references;
        }

        internal List<string[]> Rows { get; }
        internal List<string> Steps { get; }
        internal int Calls { get; }
        internal string References { get; }
    }

    //◆ Invariant:    Retain answers and members in order. Refuse duplicate scalars or out-of-order answer indices.
    //◆               A required scalar access refuses an absent key.
    internal sealed class CourseTranscript
    {
        private readonly Dictionary<string, string> _facts = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly List<string> _answers = new List<string>();
        private readonly List<string> _memberImages = new List<string>();

        private CourseTranscript()
        {
        }

        //◆ BoundInference:
        //◆   From:       A missing or unreadable optional diagnostic transcript.
        //◆   Warrants:   Diagnostic text only; the caller still checks owned launcher completion independently.
        internal static CourseTranscript ReadForDiagnosis(string caseRoot, out string failure)
        {
            failure = "transcript not available at " + caseRoot;
            if (!File.Exists(Path.Combine(caseRoot, GigaWalkingCourse.Transcript))) return null;
            try
            {
                CourseTranscript transcript = Read(caseRoot);
                failure = transcript.Failure;
                return transcript;
            }
            catch (Exception unreadable)
            {
                failure = "transcript unreadable: " + unreadable;
                return null;
            }
        }

        //◆ BoundInference:
        //◆   From:       Empty retained sidecar text.
        //◆   Warrants:   No established public result. A missing or empty sidecar yields the same value.
        //◆   LeavesOpen: Whether the producer reached the read.
        internal static CourseTranscript Read(string caseRoot)
        {
            var transcript = new CourseTranscript();
            transcript.CaseRoot = caseRoot;
            foreach (string line in File.ReadAllLines(Path.Combine(caseRoot, GigaWalkingCourse.Transcript)))
            {
                if (line.Length == 0) continue;
                int split = line.IndexOf(' ');
                string key = split < 0 ? line : line.Substring(0, split);
                string rest = split < 0 ? "" : line.Substring(split + 1);
                if (key == "answer")
                {
                    string[] parts = rest.Split(' ');
                    if (parts.Length != 2 || parts[0] != transcript._answers.Count.ToString(CultureInfo.InvariantCulture))
                        throw new InvalidDataException("the transcript's answers are not one per index in order: " + line);
                    transcript._answers.Add(ChildText.Decode(parts[1]));
                    continue;
                }
                if (key == "observed-member")
                {
                    string[] parts = rest.Split(' ');
                    if (parts.Length != 3) throw new InvalidDataException("not an observed member: " + line);
                    transcript._memberImages.Add(ChildText.Decode(parts[2]));
                    continue;
                }
                if (transcript._facts.ContainsKey(key)) throw new InvalidDataException("the transcript repeats the fact " + key);
                transcript._facts.Add(key, rest);
            }
            transcript.LocateText = Beside(caseRoot, GigaWalkingCourse.LocateRead);
            transcript.RowsText = Beside(caseRoot, GigaWalkingCourse.RowsRead);
            transcript.OverviewText = Beside(caseRoot, GigaWalkingCourse.OverviewRead);
            transcript.FinalWaitText = Beside(caseRoot, GigaWalkingCourse.FinalWaitRead);
            return transcript;
        }

        internal string CaseRoot { get; private set; }
        internal string LocateText { get; private set; }
        internal string RowsText { get; private set; }
        internal string OverviewText { get; private set; }
        internal string FinalWaitText { get; private set; }
        internal List<string> Answers { get { return _answers; } }
        internal List<string> MemberImages { get { return _memberImages; } }

        internal string Failure
        {
            get
            {
                string failure;
                if (_facts.TryGetValue("review-fault", out failure)) return ChildText.Decode(failure);
                return _facts.TryGetValue("end", out failure) && failure.StartsWith("faulted ", StringComparison.Ordinal)
                    ? ChildText.Decode(failure.Substring(8)) : null;
            }
        }

        //◆ BoundInference:
        //◆   From:       The recorded driver end.
        //◆   Warrants:   complete is the observed driver end. Fault text is its primary failure. Null leaves the end
        //◆               unrecorded.
        internal string End
        {
            get
            {
                string rest;
                if (!_facts.TryGetValue("end", out rest)) return null;
                return rest == "complete" ? "complete" : ChildText.Decode(rest.Substring(rest.IndexOf(' ') + 1));
            }
        }

        internal string[] Execution
        {
            get
            {
                string rest = Token("execution");
                return rest == "none" ? null : new[] { ChildText.Decode(rest.Split(' ')[0]), ChildText.Decode(rest.Split(' ')[1]) };
            }
        }

        internal string Text(string key)
        {
            return ChildText.Decode(Token(key));
        }

        internal string Token(string key)
        {
            string rest;
            if (!_facts.TryGetValue(key, out rest)) throw new KeyNotFoundException("the transcript has no fact " + key);
            return rest;
        }

        internal int Count(string key)
        {
            return int.Parse(Token(key), NumberStyles.None, CultureInfo.InvariantCulture);
        }

        internal bool Truth(string key)
        {
            string rest = Token(key);
            if (rest != "true" && rest != "false") throw new InvalidDataException("the transcript's " + key + " is not a truth value: " + rest);
            return rest == "true";
        }

        private static string Beside(string caseRoot, string name)
        {
            string path = Path.Combine(caseRoot, name);
            return File.Exists(path) ? File.ReadAllText(path, new UTF8Encoding(false)) : "";
        }
    }
}
