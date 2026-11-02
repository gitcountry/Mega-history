//◆ Drives GIGA's real external-runner walking scenarios and retains the independent pinned-wiki oracle.
//◆ Best-known arts: independent business oracle; external-runner isolation.
//◇ Minimal sufficiency: the driver carries observations, never expected business verdicts.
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
    //◆ The driver never reads GIGA oracle truth or judges expected business results; the outer Fact owns
    //◆  every business verdict. Every process stays inside nested owned Jobs with an explicit complete
    //◆  child environment; diagnostic roots are kept so an incomplete transcript stays inconclusive.
    internal static class GigaWalkingCourse
    {
        internal const string Schema = "mega-giga-walking-course/v1";
        internal const string Transcript = "giga-walking-course.txt";
        //◆ The raw per-step Slim report, retained in caseRoot like every other named file here; its own
        //◆  "observe-clock" lines are read directly by DriverClockObservation, the established real-elapsed-time
        //◆  proof, never duplicated into the CourseRecord transcript above.
        internal const string RawReport = "slim-report.txt";
        internal const string LocateRead = "giga-course-locate.txt";
        internal const string RowsRead = "giga-course-rows.txt";
        //◆ CaptureLifecycle starts the resource series unconditionally on every run; this is its own
        //◆  separate public read, never folded into rows' own JSONL.
        internal const string SeriesRead = "giga-course-series.txt";
        internal const string OverviewRead = "giga-course-overview.txt";
        internal const string FinalWaitRead = "giga-course-final.txt";
        internal const string PublicationParentFile = "publication-parent.txt";
        internal const string Page = "GigaWalkingGreen";
        internal const string Group = "Walking";

        //◆ This course's one own exit signal, distinct from FixtureEntryChild's Completed/Usage/Faulted:
        //◆  NotEstablished when the arrangement, the Slim transport, the owned child's exit, the actual owned cleanup
        //◆  or the recorded observation set was not established. There is deliberately no signal for an expected
        //◆  business outcome: this exit certifies driver and envelope completion only, never the course's verdict.
        internal const int NotEstablished = 7;

        private const int SessionBoundMs = 45000;
        private const int RowBoundMs = 8000;

        //◆ GIGA's external-runner contract bounds this whole process at 200000ms; the established 420000ms
        //◇  SlimRun convention used elsewhere in this folder does not fit under it, so this course uses its own
        //◇  materially smaller budgets, leaving headroom for the shipping review reads and final wait below.
        private const int SlimRunBoundMs = 90000;
        //◆ The walking-soft course's own confirmation WaitCondition alone needs a real 60000ms on top of the
        //◆  ordinary rows, so this named course alone uses a materially larger Slim bound than green's; the
        //◆  shared 200000ms GIGA external bound and 300000ms outer launcher bound
        //◆  (Assertion.Product___GigaWalkingCourse.cs's own LauncherBoundMs) are unchanged by this.
        private const int SoftSlimRunBoundMs = 120000;
        //◆ The real operation budget behind the soft course's one business-failing WaitCondition: a real
        //◆  polled 60000ms, never a sleep or padded step. Its own WaitExpired/ContinuationPermitted conclusion
        //◆  is what opens the one required ContinuedFailure video window (LeadIn 10s + this), so this value is
        //◆  also the window's own active-part size.
        private const int SoftConfirmationOperationTimeoutMs = 60000;
        private const int ReviewBoundMs = 10000;
        private const int RowsPageBoundMs = 10000;
        private const int RowsPageLimit = 5;
        private const int FinalWaitTimeoutSeconds = 20;
        private const int FinalWaitBoundMs = 25000;

        //◆ Acknowledgement/debounce readiness is visible only as a disabled attribute outside Mega vocabulary.
        //◆ These fixed idles are timing assumptions, never supported wait-until-interactive or independent evidence.
        //◆ An insufficient idle must fail the independent post-run business oracle; do not extend vocabulary for the
        //◆ fixture.
        private const int AcknowledgementIdleMs = 1500;
        private const int DraftIdleMs = 1500;
        private static readonly Regex RunIdentity = new Regex("^[A-Za-z0-9_-]{1,40}$", RegexOptions.CultureInvariant);

        //◆ Drives one course and answers its exit signal. The two arguments are GIGA's own: the per-run
        //◆  application URI and the proving run identity. Preconditions are validated here; every observation is
        //◆  recorded, line by line and flushed, so a course ended from outside keeps what it had already established.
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
            //◆ A pre-existing case root is refused, never recursively discarded: a fresh runIdentity owns no
            //◆  history to destroy, and an actual collision is this course's own refusal to investigate rather
            //◆  than a silent overwrite.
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
                    string fixtureAssembly = VerifiedFixtureAssembly();
                    //◆ The green healthy control keeps StockRunnerCase's own unmodified default (no
                    //◆  FailureVideo/VerificationStills obligation: no frame buffer begins, labelled here rather
                    //◆  than left implicit); only the soft course's own copy gains the Required/ContinuedFailure
                    //◆  obligation line, exactly EvidenceCostComparison's own RequiredFailureVideoSettings pattern.
                    string settingsFile = EvidenceSettingsFor(profile, caseRoot);
                    //◆ A short process-owned parent (RULING65: the receiving physical ReadRoot is this
                    //◇  destination's own PARENT, never a doubled execution id), allocated directly under TEMP so the
                    //◇  producer's own full-length execution/activation namespace still fits the platform path floor;
                    //◇  caseRoot's own longer name would not. Retained as diagnostic evidence beside the transcript;
                    //◇  the outer assertion owns its cleanup.
                    string publicationParent = AllocatePublicationParent();
                    File.WriteAllText(Path.Combine(caseRoot, PublicationParentFile), publicationParent, new UTF8Encoding(false));
                    Dictionary<string, string> environment = CompleteEnvironment(caseRoot, settingsFile, publicationParent, profile);

                    CourseScript script = profile == GigaWalkingTruth.SoftRuntimeProfile
                        ? SoftScript(applicationUri, runIdentity)
                        : Script(applicationUri, runIdentity);
                    int slimRunBoundMs = profile == GigaWalkingTruth.SoftRuntimeProfile ? SoftSlimRunBoundMs : SlimRunBoundMs;
                    string stepsPath = Path.Combine(caseRoot, "slim-steps.txt");
                    string reportPath = Path.Combine(caseRoot, RawReport);
                    File.WriteAllLines(stepsPath, script.Steps);
                    string slimOut = Path.Combine(caseRoot, "slim.out");
                    string slimErr = Path.Combine(caseRoot, "slim.err");
                    string slimLine = Quoted(FixtureEntryCase.ExecutablePath) + " slim " + Quoted(runnerImage) + " " +
                        Quoted(fixtureAssembly) + " " + Quoted(stepsPath) + " " + Quoted(reportPath);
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
                    if (executionId == null || activationId == null)
                    {
                        record.Add("execution none");
                        return FixtureEntryChild.Completed;
                    }
                    record.Add("execution " + ChildText.Encode(executionId) + " " + ChildText.Encode(activationId));
                    ReadShippingReview(caseRoot, environment, executionId, activationId, record);
                    return FixtureEntryChild.Completed;
                }
                catch (Exception failure)
                {
                    try { record.Add("end faulted " + ChildText.Encode(failure.ToString())); }
                    catch (IOException) { }
                    return NotEstablished;
                }
            }
        }

        //◆ Reverifies every pinned stock-runner file by SHA-256 in place; this course never copies or
        //◆  deploys a separate runner folder, since GIGA's own external-runner contract supplies this process no
        //◆  working-directory or deployment-root choice of its own.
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

        //◆ The fixture assembly beside this test assembly's own Entry closure output, verified present.
        private static string VerifiedFixtureAssembly()
        {
            string entry = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "Exposes_FitSharpFixture.Entry"));
            string fixtureAssembly = Path.Combine(entry, StockRunnerCase.FixtureAssembly);
            if (!File.Exists(fixtureAssembly)) throw new InvalidOperationException("the Entry build output has no " + StockRunnerCase.FixtureAssembly + ": " + entry);
            return fixtureAssembly;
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

        //◆ One short unique directory straight under TEMP, refused on an observed name collision rather
        //◆  than adopted; no registry, no global short-path store. The caller retains and records its path.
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

        //◆ The soft course's own Neutral wait authors a 60000ms operation cut; MEGA_FIXTURE_ROW_TIMEOUT_MS
        //◆  (the fixture's own ScriptRowRequest.Budget around that whole row) and MEGA_EXCHANGE_TIMEOUT_MS must
        //◆  both clear it with real headroom, or the transport can race the operation's own conclusion instead
        //◆  of returning a clean Neutral row reply. Green never authors a row anywhere near that long, so its
        //◆  own existing values are untouched.
        private const string SoftFixtureRowTimeoutMs = "90000";
        private const string SoftExchangeTimeoutMs = "90000";

        //◆ The complete Live-mode environment this course's own private host and browser receive: no name
        //◆  of the test host's environment reaches it, matching GIGA's own fixed, caller-selected child profile.
        internal static Dictionary<string, string> CompleteEnvironment(string caseRoot, string settingsFile,
            string publicationParent, string profile)
        {
            bool soft = profile == GigaWalkingTruth.SoftRuntimeProfile;
            string temp = Path.Combine(caseRoot, "temp");
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "SystemRoot", Environment.GetEnvironmentVariable("SystemRoot") },
                { "windir", Environment.GetEnvironmentVariable("windir") },
                { "SystemDrive", Environment.GetEnvironmentVariable("SystemDrive") },
                { "TEMP", temp },
                { "TMP", temp },
                { "MEGA_RUNTIME_EXECUTABLE", ShippingRuntimeCommand.ExecutablePath },
                { "MEGA_CHANNEL_MAX_FRAME_BYTES", "65536" },
                { "MEGA_FIXTURE_START_TIMEOUT_MS", "60000" },
                { "MEGA_FIXTURE_ACTIVATE_TIMEOUT_MS", "60000" },
                { "MEGA_FIXTURE_RELEASE_TIMEOUT_MS", "60000" },
                { "MEGA_FIXTURE_ROW_TIMEOUT_MS", soft ? SoftFixtureRowTimeoutMs : "60000" },
                { "MEGA_FIXTURE_RETIRE_TIMEOUT_MS", "60000" },
                { "MEGA_DATA_ROOT", Path.Combine(caseRoot, "data") },
                { "MEGA_PUBLICATION_ROOT", publicationParent },
                { "MEGA_BROWSER_EXECUTABLE", PinnedBrowserImage.Image },
                { "MEGA_BROWSER_VIEWPORT_WIDTH", "1280" },
                { "MEGA_BROWSER_VIEWPORT_HEIGHT", "800" },
                { "MEGA_EVIDENCE_SETTINGS", settingsFile },
                { "MEGA_EXCHANGE_TIMEOUT_MS", soft ? SoftExchangeTimeoutMs : "30000" },
                { "MEGA_WORKER_LAUNCH_TIMEOUT_MS", "30000" },
                { "MEGA_RECONCILIATION_TIMEOUT_MS", "30000" },
                { "MEGA_RETIRE_ATTEMPT_TIMEOUT_MS", "10000" },
                { "MEGA_OPERATOR_READ_TIMEOUT_MS", "15000" },
                { "MEGA_REPORT_WRITE_TIMEOUT_MS", "15000" },
                { "MEGA_RECORD_MAX_ROW_BYTES", "1048576" },
                { "MEGA_DISPATCH_WINDOW_ITEMS", "64" },
                { "MEGA_REVIEW_MAX_CONCURRENT_READS", "4" },
                { "MEGA_REVIEW_PAGE_ITEMS", "100" },
                //◆ Sweep's own cumulative materialization needs more than 1MiB to clear Capacity on the
                //◆  soft course's larger source; green's unmodified default is untouched.
                { "MEGA_REVIEW_PAGE_BYTES", soft ? "4194304" : "1048576" },
                { "MEGA_REVIEW_SOURCE_PAGE_FACTS", "2048" },
                { "MEGA_REVIEW_SOURCE_PAGE_BYTES", soft ? "1048576" : "65536" },
                { "MEGA_REVIEW_OUTPUT_BUFFER_BYTES", "8192" },
                { "MEGA_REVIEW_MAX_OUTPUT_BYTES", "16777216" },
            };
        }

        //◆ Locates the one execution BeginExecution created by its own run/test/attempt references,
        //◆  never an assumed first same-name occurrence; LocateRead always receives the raw answer.
        private static void LocateExecution(string caseRoot, string runIdentity, Dictionary<string, string> environment,
            CourseRecord record, out string executionId, out string activationId)
        {
            executionId = null;
            activationId = null;
            string locateOut = Path.Combine(caseRoot, "review-locate.out");
            string locateErr = Path.Combine(caseRoot, "review-locate.err");
            string locateLine = Quoted(ShippingRuntimeCommand.ExecutablePath) + " --mega-review locate --run " +
                Quoted("giga-runner-" + runIdentity) + " --test " + Quoted("giga-script-" + runIdentity) +
                " --attempt " + Quoted("giga-attempt-" + runIdentity) + " --format json";
            JobLaunchResult locateLaunch = JobLaunch.RunWithEnvironment(locateLine, caseRoot, environment, locateOut, locateErr, ReviewBoundMs);
            string locateOutput = File.Exists(locateOut) ? Shared(locateOut) : "";
            File.WriteAllText(Path.Combine(caseRoot, LocateRead), locateOutput, new UTF8Encoding(false));
            if (!locateLaunch.NormalCompletion || locateLaunch.ExitCode != 0 || locateOutput.Length == 0) return;
            try
            {
                using (JsonDocument document = JsonDocument.Parse(locateOutput))
                {
                    JsonElement items = document.RootElement.GetProperty("answer").GetProperty("items");
                    if (items.ValueKind != JsonValueKind.Array || items.GetArrayLength() != 1) return;
                    foreach (JsonElement item in items.EnumerateArray())
                    {
                        JsonElement binding = item.GetProperty("binding");
                        executionId = binding.GetProperty("executionId").GetString();
                        activationId = binding.GetProperty("activationId").GetString();
                    }
                }
            }
            catch (JsonException) { executionId = null; activationId = null; }
        }

        //◆ Retains the exact rows/overview/final-wait shipping reads beside the transcript; this course
        //◆  reads them only to prove the public review path, never to judge the business verdict itself. Rows
        //◆  follows its own bounded --after continuation (FORMAT-JSON-V2: pages may concatenate as JSONL) so a
        //◆  truncated single page is never silently presented as the complete set.
        private static void ReadShippingReview(string caseRoot, Dictionary<string, string> environment, string executionId, string activationId, CourseRecord record)
        {
            var rowsPages = new StringBuilder();
            string after = null;
            string status = "Partial";
            for (int page = 1; page <= RowsPageLimit && status == "Partial"; page++)
            {
                string rowsOut = Path.Combine(caseRoot, "review-rows-" + page + ".out");
                string rowsErr = Path.Combine(caseRoot, "review-rows-" + page + ".err");
                string rowsLine = Quoted(ShippingRuntimeCommand.ExecutablePath) + " --mega-review rows --execution " +
                    Quoted(executionId) + " --activation " + Quoted(activationId) +
                    " --format json --max-items 200 --max-bytes 1048576" +
                    (after == null ? "" : " --after " + Quoted(after));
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
                        status = answer.GetProperty("status").GetString();
                        JsonElement afterElement = answer.GetProperty("after");
                        after = afterElement.ValueKind == JsonValueKind.Null ? null : afterElement.GetString();
                    }
                }
                catch (JsonException) { break; }
            }
            File.WriteAllText(Path.Combine(caseRoot, RowsRead), rowsPages.ToString(), new UTF8Encoding(false));

            //◆ The public resource series, retained the same bounded paged way as rows above (its own
            //◆  --after continuation, the same page/byte bounds): CaptureLifecycle starts this series on
            //◆  every run unconditionally, so this course reads it beside rows/overview rather than ever
            //◆  claiming it uncollected.
            var seriesPages = new StringBuilder();
            after = null;
            status = "Partial";
            for (int page = 1; page <= RowsPageLimit && status == "Partial"; page++)
            {
                string seriesOut = Path.Combine(caseRoot, "review-series-" + page + ".out");
                string seriesErr = Path.Combine(caseRoot, "review-series-" + page + ".err");
                string seriesLine = Quoted(ShippingRuntimeCommand.ExecutablePath) + " --mega-review series --execution " +
                    Quoted(executionId) + " --activation " + Quoted(activationId) +
                    " --format json --max-items 200 --max-bytes 1048576" +
                    (after == null ? "" : " --after " + Quoted(after));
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
                        status = answer.GetProperty("status").GetString();
                        JsonElement afterElement = answer.GetProperty("after");
                        after = afterElement.ValueKind == JsonValueKind.Null ? null : afterElement.GetString();
                    }
                }
                catch (JsonException) { break; }
            }
            File.WriteAllText(Path.Combine(caseRoot, SeriesRead), seriesPages.ToString(), new UTF8Encoding(false));

            string overviewOut = Path.Combine(caseRoot, "review-overview.out");
            string overviewErr = Path.Combine(caseRoot, "review-overview.err");
            string overviewLine = Quoted(ShippingRuntimeCommand.ExecutablePath) + " --mega-review overview --execution " +
                Quoted(executionId) + " --activation " + Quoted(activationId) + " --format json";
            JobLaunch.RunWithEnvironment(overviewLine, caseRoot, environment, overviewOut, overviewErr, ReviewBoundMs);
            File.WriteAllText(Path.Combine(caseRoot, OverviewRead), File.Exists(overviewOut) ? Shared(overviewOut) : "", new UTF8Encoding(false));

            string finalOut = Path.Combine(caseRoot, "review-final.out");
            string finalErr = Path.Combine(caseRoot, "review-final.err");
            string finalReport = Path.Combine(caseRoot, "review-final-report.json");
            string finalLine = Quoted(ShippingRuntimeCommand.ExecutablePath) + " --mega-final-wait --report-file " +
                Quoted(finalReport) + " --execution " + Quoted(executionId) + " " + Quoted(activationId) +
                " --timeout-seconds " + Number(FinalWaitTimeoutSeconds) + " --poll-ms 500";
            JobLaunchResult finalLaunch = JobLaunch.RunWithEnvironment(finalLine, caseRoot, environment, finalOut, finalErr, FinalWaitBoundMs);
            File.WriteAllText(Path.Combine(caseRoot, FinalWaitRead), File.Exists(finalReport) ? Shared(finalReport) : "", new UTF8Encoding(false));
            record.Add("final-wait-complete " + Said(finalLaunch.NormalCompletion));
            record.Add("final-wait-exit " + (finalLaunch.NormalCompletion ? Number(finalLaunch.ExitCode) : "none"));
        }

        //◆ The standard Windows argument quoting that CommandLineToArgvW and the CLR invert exactly.
        private static string Quoted(string argument)
        {
            if (argument.Length > 0 && argument.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return argument;
            var text = new StringBuilder("\"");
            int slashes = 0;
            foreach (char c in argument)
            {
                if (c == '\\') { slashes++; continue; }
                text.Append('\\', c == '"' ? slashes * 2 + 1 : slashes);
                slashes = 0;
                text.Append(c);
            }
            return text.Append('\\', slashes * 2).Append('"').ToString();
        }

        //◆ A child's output file read while a contained descendant may still hold an inherited handle to
        //◆  it; empty when absent.
        private static string Shared(string path)
        {
            if (!File.Exists(path)) return "";
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream))
                return reader.ReadToEnd();
        }

        //◆ One recording command actually ran to its own normal completion; a command the course never
        //◆  reached is not completed, so an unreached read never counts as a recorded observation.
        private static bool Completed(CommandRun run)
        {
            return run != null && run.Launch.NormalCompletion && run.Launch.ExitCode == 0;
        }

        //◆ The compact echo of the two end answers this course recorded, each verbatim and unclassified,
        //◆  so GIGA's captured output carries what was observed without this file judging it.
        private static string Summary(SlimRun run, int rows)
        {
            if (run.Answers.Length < rows + 4) return "unreached (" + Number(run.Answers.Length) + " recorded answers)";
            return run.Answers[rows + 2].Split('\r', '\n')[0] + " | retirement answer " + run.Answers[rows + 3];
        }

        //◆ Precondition: GIGA's two arguments are this course's own application. The run identity is
        //◆  GIGA's own pattern, and the URI is exactly the walking-green OR walking-soft application URI its
        //◆  launcher builds for this identity (both map to readyDelayMs=0; walking-delay's own nonzero delay is
        //◆  deliberately not admitted here), so a changed profile mapping or delay refuses here instead of driving
        //◆  a path this truth was not transcribed from. null when accepted; the matched profile is returned.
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

        //◆ The query GIGA's launcher builds for a named profile and this proving run: that profile, the run
        //◆  identity it was given and that mapping's own zero ready delay, in that order.
        internal static string ApplicationQuery(string profile, string runIdentity)
        {
            return "?profile=" + profile + "&runIdentity=" + runIdentity + "&readyDelayMs=0";
        }

        //◆ The walking-green query, kept as the pre-existing one-argument overload every green caller used.
        internal static string ApplicationQuery(string runIdentity)
        {
            return ApplicationQuery(GigaWalkingTruth.RuntimeProfile, runIdentity);
        }

        //◆ The walking-soft query, this course's own counterpart for the soft Product Fact.
        internal static string SoftApplicationQuery(string runIdentity)
        {
            return ApplicationQuery(GigaWalkingTruth.SoftRuntimeProfile, runIdentity);
        }

        //◆ The green healthy control's unmodified StockRunnerCase default (no FailureVideo obligation, so no
        //◆  frame buffer ever begins), or the soft course's own copy with exactly one inserted obligation line —
        //◆  EvidenceCostComparison's own RequiredFailureVideoSettings pattern, reused rather than duplicated.
        private static string EvidenceSettingsFor(string profile, string caseRoot)
        {
            var lines = new List<string>(StockRunnerCase.EvidenceSettings);
            if (profile == GigaWalkingTruth.SoftRuntimeProfile)
                lines.Insert(lines.Count - 1, "obligation=FailureVideo,Required,ContinuedFailure");
            string path = Path.Combine(caseRoot, "settings", "evidence-settings.txt");
            File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            return path;
        }

        //◆ Transcribe pinned wiki order/expected values:28business rows plus11arrangement rows, total39.
        //◆ Drop only HSAC css= prefix; use text for non-control wiki value checks.
        //◆ Viewport follows open session; real visible commit conditions precede dependent rows; EndSession owns
        //◆ teardown.
        internal static CourseScript Script(string applicationUri, string runIdentity)
        {
            var build = new Builder();
            build.Make();
            build.Call("BeginExecution", "giga-attempt-" + runIdentity, "", "giga-invocation-" + runIdentity,
                "giga-runner-" + runIdentity, "giga-script-" + runIdentity, "", "", "");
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
            build.Row("WaitCondition", Css("open-payroll"), "Verification", "visible/v1");
            build.Row("ActivateTarget", Css("open-payroll"));
            build.Row("WaitCondition", LoadPayRun, "Verification", "visible/v1");
            build.Row("ActivateTarget", LoadPayRun);
            build.Row("WaitCondition", Css("loaded-pay-run-id"), "Verification", "text_equals/v1", GigaWalkingTruth.PayRun);
            build.Row("VerifyProperty", Css("loaded-pay-run-id"), "text", GigaWalkingTruth.PayRun);
            build.Row("ActivateTarget", Css("open-quick-entry"));
            build.Row("WaitCondition", Css("visible-save-count"), "Verification", "text_equals/v1", GigaWalkingTruth.VisibleSaveLabels);
            build.Row("VerifyProperty", Css("visible-save-count"), "text", GigaWalkingTruth.VisibleSaveLabels);
            build.Row("ActivateTarget", InQuickEntry(Css("choose-employee") + "[data-employee-id='" + GigaWalkingTruth.Employee + "']"));
            build.Row("WaitCondition", Css("selected-employee"), "Verification", "text_equals/v1", GigaWalkingTruth.Employee);
            build.Row("ActivateTarget", InQuickEntry(Css("choose-code") + "[data-code-id='" + GigaWalkingTruth.Code + "']"));
            build.Row("WaitCondition", Css("selected-code"), "Verification", "text_equals/v1", GigaWalkingTruth.Code);
            build.Row("EnterText", InQuickEntry(Css("hours-input")), GigaWalkingTruth.Hours);
            build.Idle(DraftIdleMs);
            build.Row("ActivateTarget", InQuickEntry(Css("quick-entry-save")));
            build.Row("WaitCondition", Css("save-toast"), "Verification", "text_equals/v1", GigaWalkingTruth.Toast);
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
            build.Row("WaitCondition", Css("session-state"), "Verification", "text_equals/v1", GigaWalkingTruth.SessionState);
            build.Row("VerifyProperty", Css("session-state"), "text", GigaWalkingTruth.SessionState);
            build.Row("VerifyProperty", Css("completion-state"), "text", GigaWalkingTruth.Completion);
            build.Row("EndSession", "");
            build.Call("EndExecution");
            build.Call("Dispose");
            return new CourseScript(build.Rows, build.Steps, build.Calls, References(runIdentity));
        }

        //◆ Transcribe pinned WalkingSoft.wiki order/expected values literally, plus one real business
        //◆  requirement WalkingSoft.wiki itself never states: a genuine Quick Entry confirmation. The soft
        //◆  profile's own save handler (public/vs1-walking.js) sets the toast to GigaWalkingTruth.SoftToast the
        //◆  instant the save commits and never revises it, so the real confirmation never arrives.
        //◆ A Neutral readiness wait on the save-effect-count signal first establishes the save actually
        //◆  committed, so the one business-failing row below can never be mistaken for a timing or locator
        //◆  artifact. That one row -- WaitCondition save-toast Verification text_equals Toast, under a real
        //◆  60000ms operation cut -- is both the first and only failure: its own WaitExpired/ContinuationPermitted
        //◆  conclusion is what opens the one required ContinuedFailure video window (LeadIn 10s + this row's own
        //◆  60000ms), never a sleep or padded step. observe-clock marks bound it so the outer Fact can assert
        //◆  the real elapsed driver time independently of anything the video pipeline itself reports.
        internal static CourseScript SoftScript(string applicationUri, string runIdentity)
        {
            var build = new Builder();
            build.Make();
            build.Call("BeginExecution", "giga-attempt-" + runIdentity, "", "giga-invocation-" + runIdentity,
                "giga-runner-" + runIdentity, "giga-script-" + runIdentity, "", "", "");
            build.Row("SetOperationTimeout", "", Number(SessionBoundMs));
            build.Row("EstablishSession", applicationUri);
            build.Observe();
            build.Row("ConfigureViewport", "", GigaWalkingTruth.Viewport);
            build.Row("SetOperationTimeout", "", Number(RowBoundMs));
            build.Idle(AcknowledgementIdleMs);
            build.Row("EnterText", Css("login-username"), GigaWalkingTruth.User);
            build.Row("EnterText", Css("login-password"), GigaWalkingTruth.Password);
            build.Row("ActivateTarget", Css("login-submit"));
            build.Row("WaitCondition", Css("open-payroll"), "Verification", "visible/v1");
            build.Row("ActivateTarget", Css("open-payroll"));
            build.Row("WaitCondition", LoadPayRun, "Verification", "visible/v1");
            build.Row("ActivateTarget", LoadPayRun);
            //◆ Not a literal WalkingSoft.wiki check (soft never asserts loaded-pay-run-id's text): pure
            //◆  readiness synchronization on the same real async boundary GreenScript's own Verification wait
            //◆  already names, authored Neutral here since soft makes no business claim on it.
            build.Row("WaitCondition", Css("loaded-pay-run-id"), "Neutral", "text_equals/v1", GigaWalkingTruth.PayRun);
            build.Row("ActivateTarget", Css("open-quick-entry"));
            //◆ Not a literal WalkingSoft.wiki check: pure readiness synchronization (no asserted business
            //◆  value), so it is authored Neutral rather than Verification.
            build.Row("WaitCondition", Css("quick-entry-form"), "Neutral", "visible/v1");
            build.Row("ActivateTarget", InQuickEntry(Css("choose-employee") + "[data-employee-id='" + GigaWalkingTruth.Employee + "']"));
            build.Row("WaitCondition", Css("selected-employee"), "Neutral", "text_equals/v1", GigaWalkingTruth.Employee);
            build.Row("ActivateTarget", InQuickEntry(Css("choose-code") + "[data-code-id='" + GigaWalkingTruth.Code + "']"));
            build.Row("WaitCondition", Css("selected-code"), "Neutral", "text_equals/v1", GigaWalkingTruth.Code);
            build.Row("EnterText", InQuickEntry(Css("hours-input")), GigaWalkingTruth.Hours);
            build.Idle(DraftIdleMs);
            build.Row("ActivateTarget", InQuickEntry(Css("quick-entry-save")));
            //◆ Readiness only, on the real save-commit signal: establishes the save actually took effect
            //◆  before any confirmation claim is made.
            build.Row("WaitCondition", Css("save-effect-count"), "Neutral", "text_equals/v1", GigaWalkingTruth.SaveEffects);
            build.Row("VerifyProperty", Css("grid-row-count"), "text", GigaWalkingTruth.GridRows);
            build.Row("VerifyProperty", Css("save-effect-count"), "text", GigaWalkingTruth.SaveEffects);
            build.ObserveClock("soft-confirmation-wait-start");
            build.Row("SetOperationTimeout", "", Number(SoftConfirmationOperationTimeoutMs));
            //◆ The one real business failure: the save actually committed (just established above), but the
            //◆  real confirmation literal never arrives for this profile.
            build.Row("WaitCondition", Css("save-toast"), "Verification", "text_equals/v1", GigaWalkingTruth.Toast);
            build.ObserveClock("soft-confirmation-wait-elapsed");
            build.Row("ResetOperationTimeout", "");
            //◆ WalkingSoft.wiki's own literal remaining checks: the actual mismatch toast it accepts, and the
            //◆  business facts a real failed confirmation does not erase.
            build.Row("VerifyProperty", Css("save-toast"), "text", GigaWalkingTruth.SoftToast);
            build.Row("VerifyProperty", Css("grid-run-identity"), "text", runIdentity);
            build.Row("ActivateTarget", Css("logout"));
            build.Row("WaitCondition", Css("session-state"), "Verification", "text_equals/v1", GigaWalkingTruth.SessionState);
            build.Row("VerifyProperty", Css("session-state"), "text", GigaWalkingTruth.SessionState);
            build.Row("EndSession", "");
            build.Call("EndExecution");
            build.Call("Dispose");
            return new CourseScript(build.Rows, build.Steps, build.Calls, References(runIdentity));
        }

        //◆ The references text the shipping locate prints for this course's own execution.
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

        private static string Read(CommandRun run)
        {
            return (run.Launch.RootExitEstablished ? Number(run.Launch.ExitCode) : "unknown") + " " + Said(run.Launch.NormalCompletion);
        }

        private static string Said(bool fact)
        {
            return fact ? "true" : "false";
        }

        private static string Number(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        //◆ The transcript file, created new and shared for reading; every line is written and flushed at
        //◆  once, so an outer end keeps each fact established before it.
        private sealed class CourseRecord : IDisposable
        {
            private readonly StreamWriter _writer;

            internal CourseRecord(string path)
            {
                _writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read), new UTF8Encoding(false)) { AutoFlush = true };
            }

            internal void Add(string line)
            {
                _writer.WriteLine(line);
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

            //◆ A real driver-clock mark, read back by DriverClockObservation; never counted as a Call, like
            //◆  Observe() above.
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

    //◆ One authored course as both of its forms: the rows as written (each its command then its cells,
    //◆  Target first), the Slim steps that carry them, how many of those steps answer, and the references the
    //◆  shipping locate prints. Rows and Calls are what an assertion needs to index the recorded answers.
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

    //◆ Reads one retained course transcript and the reads beside it, by the grammar GigaWalkingCourse
    //◆  writes: one fact per line, its key then the rest of the line; a text fact is ChildText, a count or truth
    //◆  value is its plain token; "answer <index> <text>" and "observed-member <pid> <ticks> <image>" repeat. A
    //◆  missing key, a duplicate single-valued key or an answer out of index order throws, so a damaged transcript
    //◆  never reads as a fact. It decides nothing; the assertion owns every oracle.
    internal sealed class CourseTranscript
    {
        private readonly Dictionary<string, string> _facts = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly List<string> _answers = new List<string>();
        private readonly List<string> _memberImages = new List<string>();

        private CourseTranscript()
        {
        }

        //◆ The course root holds the transcript; the three shipping reads are retained beside it and are
        //◆  empty text only when the course did not reach them.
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

        //◆ "complete" when the course recorded its own end, the faulted text when it recorded a primary
        //◆  failure, and null when it recorded no end at all, which is the outer-end case.
        internal string End
        {
            get
            {
                string rest;
                if (!_facts.TryGetValue("end", out rest)) return null;
                return rest == "complete" ? "complete" : ChildText.Decode(rest.Substring(rest.IndexOf(' ') + 1));
            }
        }

        //◆ The one listed execution's identities, or null when the course recorded none.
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
