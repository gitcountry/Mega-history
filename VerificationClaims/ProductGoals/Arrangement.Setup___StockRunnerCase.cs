// ◆ Owns one live stock-runner case: its deployment of the pinned stock runner beside the fixture's own build closure,
//   its data and publication roots and settings, the Slim child in an owned Job, and reads of what was recorded.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] The stock runner this machine provides for the local profile: the complete, unmodified FitSharp
    //   2022.11.13 lib/net462 folder in the NuGet global package folder, located as Mega.Skeleton.targets locates
    //   that folder; exactly these files, each verified by SHA-256 before every deployment; never the patched
    //   mega.fitsharp fork, a download or a substitute. It says nothing about the company profile (fitSharp
    //   2.2.4498), which is laptop commissioning.
    internal static class PinnedStockRunner
    {
        internal static readonly KeyValuePair<string, string>[] Files =
        {
            new KeyValuePair<string, string>("Runner.exe", "4cda930f2caf06438bc6023464b89478a58fe890c5225b418e955f16f265892b"),
            new KeyValuePair<string, string>("RunnerW.exe", "24550bfbe58815b7389d8e055ade5dc78dcf0b507aff7148430e2f78c52c703c"),
            new KeyValuePair<string, string>("dbfit.dll", "5a77c56d162dc85b1a43c8a54bb67bb266293afca6e8ff7de36d683a6f12fee8"),
            new KeyValuePair<string, string>("dbfit.mysql.dll", "0564a808b5dccf9b79cc1044bfc8f35548b7ae332a3337ea1736fdf4c3bd8b43"),
            new KeyValuePair<string, string>("dbfit.oracle.dll", "d6fb8b32ef72a307ab52df2a8ee8e9aa5621a7637de6ae4d983b5498ccd46544"),
            new KeyValuePair<string, string>("dbfit.sqlserver.dll", "4e281c24ff290504d12698c7be62cf3a63dfcaf550d3c74337b3d508998b7b6b"),
            new KeyValuePair<string, string>("dbfit.sybase.dll", "4a13e49886b0b37a0fcd1226a76ccc01108168c93b210ad2070dbb065d9e2be1"),
            new KeyValuePair<string, string>("fit.dll", "830367c5156ad9fb4447cf8fe19aec6c9fbd8b2ee67cbfe41a8e0759f755b4da"),
            new KeyValuePair<string, string>("fitSharp.dll", "a5576b9c036bf041a21f74293081f3d87c5adc661f4581149051440fdae7e6e9"),
        };

        internal static string Folder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages", "fitsharp", "2022.11.13", "lib", "net462"); }
        }
    }

    // [Constraint] The one local proof browser image Root pinned (the same image and SHA-256 CooperationGuarantees
    //   verifies), checked before every arrangement; never a system Chrome or a download.
    internal static class PinnedBrowserImage
    {
        internal const string Image = @"C:\MegaTools\ms-playwright\chromium-1228\chrome-win64\chrome.exe";
        internal const string Sha256 = "b798f9e53a98d29eb7f36f8c409f905d3184780a04d2bcb56989067194784bd1";
    }

    // [Constraint] Lifetime: every process it starts lives and ends inside one JobLaunch call. The case root and its
    //   one short publication root stay as run-owned diagnostic evidence, including after failed setup or assertions;
    //   publication-root.txt locates that root. Removal belongs to the run owner after inspection, not case teardown.
    internal sealed class StockRunnerCase
    {
        internal const string FixtureAssembly = "Mega.Automation.RunnerIntegration.dll";

        // [Constraint] An additional plainly short publication root for this case's recovery is retained as diagnostic
        //   evidence, just like the case root. Its exact path is recorded inside the case root; this method owns its
        //   creation and retention. The compact name keeps the full GUID without copying a publication budget.
        internal string NewRetainedPublicationRoot()
        {
            string leaf = "mp-" + Convert.ToBase64String(Guid.NewGuid().ToByteArray()).TrimEnd('=').Replace('/', '_').Replace('+', '-');
            string root = Path.Combine(Path.GetTempPath(), leaf);
            File.WriteAllText(NewFile("retained-recovery-publication-root.txt"), root, new UTF8Encoding(false));
            Directory.CreateDirectory(root);
            return root;
        }
        private const string EntryOutput = "Exposes_FitSharpFixture.Entry";
        private const int SlimRunBoundMs = 420000;
        private const int ReviewBoundMs = 60000;
        private readonly string _root;
        private int _runs;

        // [Constraint] A fresh, uniquely named case root holding: runner (the complete pinned stock folder byte-copied
        //   from the pinned folder and re-verified, plus a byte copy of every file of the Entry project's own build
        //   output folder, its SDK-resolved closure, so FitSharp loads the fixture from its own folder), data (with
        //   .frames), settings (EvidenceSettings), site (Page) and temp. The publication root is a new short folder
        //   directly under the platform temp path (temp + "\" + 8 hex), never under the case root: the shipping EXE
        //   refuses a root longer than PublicationRootBudget.MaxLength. The closure copy is top-level
        //   files only. Throws before any process starts when a pinned image's hash differs, the Entry output is
        //   missing, or it holds a subfolder (a satellite or runtimes folder the copy would otherwise drop).
        internal StockRunnerCase()
            : this(PinnedStockRunner.Folder,
                Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", EntryOutput)),
                ShippingRuntimeCommand.ExecutablePath)
        {
        }

        // [Constraint] Explicit deployment profile: all three paths come from one verified immutable stage. No
        //   omitted-path fallback is provided; the ordinary constructor supplies exactly its existing build inputs.
        //   The same pin, complete-copy and subfolder checks apply before any child can start.
        internal StockRunnerCase(string runnerSourceFolder, string fixtureEntryFolder, string runtimeImage)
        {
            Require(PinnedBrowserImage.Image, PinnedBrowserImage.Sha256);
            if (string.IsNullOrEmpty(runtimeImage)) throw new ArgumentException("the explicit runtime image is required", nameof(runtimeImage));
            RuntimeImage = runtimeImage;
            _root = Path.Combine(Path.GetTempPath(), "mega-sr-" + Guid.NewGuid().ToString("N"));
            Deployment = Path.Combine(_root, "runner");
            DataRoot = Path.Combine(_root, "data");
            PublicationRoot = Path.Combine(Path.GetTempPath().TrimEnd('\\'), Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(Deployment);
            Directory.CreateDirectory(Path.Combine(DataRoot, ".frames"));
            File.WriteAllText(Path.Combine(_root, "publication-root.txt"), PublicationRoot + Environment.NewLine,
                new UTF8Encoding(false));
            Directory.CreateDirectory(PublicationRoot);
            Directory.CreateDirectory(Path.Combine(_root, "temp"));
            Directory.CreateDirectory(Path.Combine(_root, "settings"));
            Directory.CreateDirectory(Path.Combine(_root, "site"));
            if (Directory.GetFiles(runnerSourceFolder).Length != PinnedStockRunner.Files.Length) throw new InvalidOperationException("the stock runner folder holds other files than the pinned ones: " + runnerSourceFolder);
            foreach (KeyValuePair<string, string> pinned in PinnedStockRunner.Files) CopyVerified(Path.Combine(runnerSourceFolder, pinned.Key), pinned.Value);
            string entry = Path.GetFullPath(fixtureEntryFolder);
            if (!File.Exists(Path.Combine(entry, FixtureAssembly))) throw new InvalidOperationException("the Entry build output has no " + FixtureAssembly + ": " + entry);
            if (Directory.GetDirectories(entry).Length != 0) throw new InvalidOperationException("the Entry build output holds a subfolder the top-level closure copy would drop: " + entry);
            foreach (string file in Directory.GetFiles(entry)) File.Copy(file, Path.Combine(Deployment, Path.GetFileName(file)));
            File.WriteAllText(SettingsFile, string.Join("\n", EvidenceSettings) + "\n", new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(_root, "site", "page.html"), "<!doctype html><html><head><meta charset=\"utf-8\"><title>Mega real path</title></head><body><h1 id=\"greeting\">Hello Mega</h1><input id=\"field\"><p id=\"empty\"></p></body></html>", new UTF8Encoding(false));
        }

        internal string Deployment { get; }
        internal string DataRoot { get; }
        internal string PublicationRoot { get; }
        internal string RuntimeImage { get; }
        internal string SettingsFile { get { return Path.Combine(_root, "settings", "evidence-settings.txt"); } }

        // [Constraint] A local page: #greeting's text is exactly "Hello Mega", #field an empty text input, #empty an
        //   element with no text.
        internal string Page { get { return new Uri(Path.Combine(_root, "site", "page.html")).AbsoluteUri; } }

        // [Constraint] The first shipping journey's scoped terms: the PRODUCT Bounds profile values, the operational
        //   admission defaults (start below 90, pause at 95), no FailureVideo or VerificationStills obligation (so no
        //   frame buffer begins; the resource series is unconditional), and a zero worker idle bound so the shared
        //   worker censuses once more and exits instead of lingering.
        internal static readonly string[] EvidenceSettings =
        {
            "MEGA-EVIDENCE-SETTINGS-V1",
            "schema=mega-evidence-terms/v1",
            "frame-cadence-ms=250",
            "frame-width=960",
            "frame-height=600",
            "jpeg-quality=55",
            "max-jpeg-bytes=196608",
            "lead-in-ms=10000",
            "active-protection-maximum-ms=90000",
            "max-frames-per-window=404",
            "max-windows=8",
            "max-execution-frames=4096",
            "evidence-byte-bound=805306368",
            "required-reserve-bytes=2097152",
            "sample-cadence-ms=1000",
            "max-owed-records=256",
            "video-width=960",
            "video-height=600",
            "video-fps=4",
            "video-target-bits-per-second=700000",
            "max-video-bytes=100663296",
            "video-queue-frames=60",
            "video-queue-bytes=11796480",
            "max-video-jobs=8",
            "admission-start-below-cpu-percent=90",
            "admission-pause-at-cpu-percent=95",
            "admission-exclusion-scope=machine-wide",
            "admission-worker-idle-bound-ms=0",
            "end",
        };

        // [Constraint] The complete environment the Slim child receives, which the runner, the fixture, the private
        //   host and Chrome inherit: the platform's SystemRoot, windir and SystemDrive, this case's TEMP and TMP, every
        //   fixture-entry setting and every live RuntimeDeployment setting. RuntimeImage is the shipping EXE beside
        //   this assembly for the ordinary constructor, or the explicit staged EXE for the deployment profile. The
        //   browser is the pinned image. Nothing else of the test host's environment reaches the child.
        internal Dictionary<string, string> CompleteEnvironment()
        {
            string temp = Path.Combine(_root, "temp");
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "SystemRoot", System.Environment.GetEnvironmentVariable("SystemRoot") },
                { "windir", System.Environment.GetEnvironmentVariable("windir") },
                { "SystemDrive", System.Environment.GetEnvironmentVariable("SystemDrive") },
                { "TEMP", temp },
                { "TMP", temp },
                { "MEGA_RUNTIME_EXECUTABLE", RuntimeImage },
                { "MEGA_CHANNEL_MAX_FRAME_BYTES", "65536" },
                { "MEGA_FIXTURE_START_TIMEOUT_MS", "60000" },
                { "MEGA_FIXTURE_ACTIVATE_TIMEOUT_MS", "60000" },
                { "MEGA_FIXTURE_RELEASE_TIMEOUT_MS", "60000" },
                { "MEGA_FIXTURE_ROW_TIMEOUT_MS", "120000" },
                { "MEGA_FIXTURE_RETIRE_TIMEOUT_MS", "60000" },
                { "MEGA_DATA_ROOT", DataRoot },
                { "MEGA_PUBLICATION_ROOT", PublicationRoot },
                { "MEGA_BROWSER_EXECUTABLE", PinnedBrowserImage.Image },
                { "MEGA_BROWSER_VIEWPORT_WIDTH", "960" },
                { "MEGA_BROWSER_VIEWPORT_HEIGHT", "600" },
                { "MEGA_EVIDENCE_SETTINGS", SettingsFile },
                { "MEGA_EXCHANGE_TIMEOUT_MS", "30000" },
                { "MEGA_WORKER_LAUNCH_TIMEOUT_MS", "30000" },
                { "MEGA_RECONCILIATION_TIMEOUT_MS", "30000" },
                { "MEGA_WORKER_WAITER_TIMEOUT_MS", "30000" },
                { "MEGA_RETIRE_ATTEMPT_TIMEOUT_MS", "10000" },
                { "MEGA_OPERATOR_READ_TIMEOUT_MS", "30000" },
                { "MEGA_REPORT_WRITE_TIMEOUT_MS", "30000" },
            };
        }

        // [Constraint] One step for SlimSteps: an action and its fields, each any text but null.
        internal static string Step(string action, params string[] fields)
        {
            var line = new StringBuilder(action);
            foreach (string field in fields) line.Append(' ').Append(ChildText.Encode(field));
            return line.ToString();
        }

        // [Constraint] Runs this test executable's slim mode in an owned kill-on-close Job with CompleteEnvironment():
        //   the runner, every private host, every Chrome process and the shared worker are members of that Job.
        internal SlimRun Run(params string[] steps)
        {
            return Run(CompleteEnvironment(), steps);
        }

        // [Constraint] The case supplies a complete environment for an explicit case-local child profile, exactly as
        //   the Command overload does for an explicit receiving root. RunWithEnvironment clears inheritance; neither
        //   this overload nor the default one mutates the caller's dictionary, and the default profile above keeps
        //   its own unchanged values and numbering.
        internal SlimRun Run(IDictionary<string, string> environment, params string[] steps)
        {
            return Run(environment, null, steps);
        }

        // [Constraint] The course receives this owned machine-report path before launch, so it can observe flushed
        //   complete protocol records while the child is held at an existing nonce barrier. No Job completion is
        //   invented, no product state is inspected and this does not alter the ordinary Run route or its bounds.
        internal SlimRun Run(IDictionary<string, string> environment, Action<string> reportReady, params string[] steps)
        {
            int run = ++_runs;
            string stepsPath = Path.Combine(_root, "slim-" + run + ".txt");
            string report = Path.Combine(_root, "slim-report-" + run + ".txt");
            File.WriteAllLines(stepsPath, steps);
            if (reportReady != null) reportReady(report);
            string line = Quoted(FixtureEntryCase.ExecutablePath) + " slim " + Quoted(Path.Combine(Deployment, "Runner.exe")) + " " + Quoted(Path.Combine(Deployment, FixtureAssembly)) + " " + Quoted(stepsPath) + " " + Quoted(report);
            JobLaunchResult launch = JobLaunch.RunWithEnvironment(line, _root, environment, Path.Combine(_root, "slim-" + run + ".out"), Path.Combine(_root, "slim-" + run + ".err"), SlimRunBoundMs);
            string[] reported = Shared(report).Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
            string error = Shared(Path.Combine(_root, "slim-" + run + ".err"));
            return new SlimRun(launch, reported, error, _root);
        }

        // [Constraint] Runs the shipping runtime command EXE (an offline review or final wait) over this case's roots
        //   in its own owned Job, after the Slim run ended. The Job is bounded at ReviewBoundMs, so a command's own
        //   timeout must stay below it (the final waits ask 45 s) for its report to be written.
        internal CommandRun Command(params string[] arguments)
        {
            return Command(CompleteEnvironment(), arguments);
        }

        // [Constraint] The case supplies a complete environment for an explicit receiving root. RunWithEnvironment
        //   clears inheritance; neither this overload nor the default one mutates the caller's dictionary.
        internal CommandRun Command(IDictionary<string, string> environment, params string[] arguments)
        {
            int run = ++_runs;
            string stdout = Path.Combine(_root, "command-" + run + ".out");
            string stderr = Path.Combine(_root, "command-" + run + ".err");
            var line = new StringBuilder(Quoted(RuntimeImage));
            foreach (string argument in arguments) line.Append(' ').Append(Quoted(argument));
            JobLaunchResult result = JobLaunch.RunWithEnvironment(line.ToString(), _root, environment, stdout, stderr, ReviewBoundMs);
            return new CommandRun(result, Shared(stdout), Shared(stderr));
        }

        // [Constraint] A child's output file read while a contained descendant may still hold an inherited handle to
        //   it; empty when absent.
        private static string Shared(string path)
        {
            if (!File.Exists(path)) return "";
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream))
                return reader.ReadToEnd();
        }

        internal string NewFile(string name)
        {
            return Path.Combine(_root, name);
        }

        // [Constraint] The shipping offline locate over this case's data root, one page of at most 20, and the
        //   executions it lists: each "execution <id> <activation>" line with the references line that follows it.
        internal Located Locate()
        {
            CommandRun run = Command("--mega-review", "locate", "--max-items", "20", "--max-bytes", "1048576");
            var listed = new List<LocatedExecution>();
            string[] lines = run.Output.Split(new[] { "\r\n" }, StringSplitOptions.None);
            for (int i = 0; i + 1 < lines.Length; i++)
            {
                string[] parts = lines[i].Split(' ');
                if (parts.Length == 3 && parts[0] == "execution" && lines[i + 1].StartsWith("  references: ", StringComparison.Ordinal))
                    listed.Add(new LocatedExecution(parts[1], parts[2], lines[i + 1].Substring("  references: ".Length)));
            }
            return new Located(run, listed);
        }

        private void CopyVerified(string source, string sha256)
        {
            Require(source, sha256);
            string copy = Path.Combine(Deployment, Path.GetFileName(source));
            File.Copy(source, copy);
            Require(copy, sha256);
        }

        private static void Require(string path, string sha256)
        {
            string actual;
            using (SHA256 hash = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
                actual = string.Concat(hash.ComputeHash(stream).Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
            if (actual != sha256) throw new InvalidOperationException("the pinned image " + path + " has SHA-256 " + actual);
        }

        // [Constraint] The standard Windows argument quoting that CommandLineToArgvW and the CLR invert exactly.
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

    }

    // [Constraint] A partial typed report observation, not a completed SlimRun. Only newline-terminated records and
    //   complete observe/observed blocks are returned. The final real SlimRun/Job remains the completion authority.
    internal sealed class StockRunnerProgress
    {
        internal int RunnerPid;
        internal long RunnerCreatedTicks;
        internal readonly List<SlimObservation> Observations = new List<SlimObservation>();
        internal readonly List<string> ClockLabels = new List<string>();

        internal static StockRunnerProgress Read(string reportPath)
        {
            var progress = new StockRunnerProgress();
            if (reportPath == null || !File.Exists(reportPath)) return progress;
            string text;
            try
            {
                using (var stream = new FileStream(reportPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(stream)) text = reader.ReadToEnd();
            }
            catch (IOException) { return progress; }
            int complete = text.LastIndexOf('\n');
            if (complete < 0) return progress;
            SlimObservation current = null;
            foreach (string line in text.Substring(0, complete + 1).Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] parts = line.Split(' ');
                if (parts[0] == "runner") { progress.RunnerPid = int.Parse(parts[1], CultureInfo.InvariantCulture); progress.RunnerCreatedTicks = long.Parse(parts[2], CultureInfo.InvariantCulture); }
                else if (parts[0] == "observe") current = new SlimObservation();
                else if (parts[0] == "member" && current != null) current.Members.Add(new SlimMember(int.Parse(parts[1], CultureInfo.InvariantCulture), long.Parse(parts[2], CultureInfo.InvariantCulture), ChildText.Decode(parts[3]), ChildText.Decode(parts[4])));
                else if (parts[0] == "mapped" && current != null) current.Mapped.Add(ChildText.Decode(parts[1]));
                else if (parts[0] == "observed" && current != null) { progress.Observations.Add(current); current = null; }
                else if (parts[0] == "driver-clock") progress.ClockLabels.Add(ChildText.Decode(parts[1]));
            }
            return progress;
        }
    }

    // [Constraint] One Slim child run as observed: the owned Job's facts and SlimSteps' report, parsed.
    internal sealed class SlimRun
    {
        internal SlimRun(JobLaunchResult launch, string[] report, string error, string caseRoot)
        {
            Launch = launch;
            CaseRoot = caseRoot;
            Error = error;
            Report = report;
            var answers = new List<string>();
            var observations = new List<SlimObservation>();
            SlimObservation current = null;
            foreach (string line in report)
            {
                string[] parts = line.Split(' ');
                switch (parts[0])
                {
                    case "runner": RunnerPid = int.Parse(parts[1], CultureInfo.InvariantCulture); RunnerCreatedTicks = long.Parse(parts[2], CultureInfo.InvariantCulture); break;
                    case "handshake": Handshake = ChildText.Decode(parts[1]); break;
                    case "answer": answers.Add(ChildText.Decode(parts[1])); break;
                    case "observe": current = new SlimObservation(); break;
                    case "member": current.Members.Add(new SlimMember(int.Parse(parts[1], CultureInfo.InvariantCulture), long.Parse(parts[2], CultureInfo.InvariantCulture), ChildText.Decode(parts[3]), ChildText.Decode(parts[4]))); break;
                    case "mapped": current.Mapped.Add(ChildText.Decode(parts[1])); break;
                    case "observed": observations.Add(current); current = null; break;
                    case "transport": Transport = ChildText.Decode(parts[1]); break;
                    case "stderr": RunnerError = ChildText.Decode(parts[1]); break;
                    case "runner-exit": RunnerExit = parts[1]; break;
                    case "drained": Drained = parts[1] == "true"; break;
                    case "killed": Killed = SlimKill.Parse(parts); break;
                }
            }
            Answers = answers.ToArray();
            Observations = observations.ToArray();
        }

        internal JobLaunchResult Launch { get; }
        internal string CaseRoot { get; }
        internal string Error { get; }
        internal string[] Report { get; }
        internal int RunnerPid { get; }
        internal long RunnerCreatedTicks { get; }
        internal string Handshake { get; }
        internal string[] Answers { get; }
        internal SlimObservation[] Observations { get; }
        internal string Transport { get; }
        internal string RunnerError { get; }
        internal string RunnerExit { get; }
        internal bool Drained { get; }

        // [Constraint] The last explicit kill step's outcome; null when no such step ran.
        internal SlimKill Killed { get; }

        internal string Describe()
        {
            return "case " + CaseRoot + " " + Launch.Describe() + " report=[" + string.Join(" | ", Report.Select(Readable)) + "] stderr=" + Error;
        }

        private static string Readable(string line)
        {
            string[] parts = line.Split(' ');
            for (int i = 1; i < parts.Length; i++)
            {
                if (parts[0] == "runner" || parts[0] == "runner-exit" || parts[0] == "drained" || parts[0] == "killed" && parts[1] != "none" || parts[0] == "member" && i < 3) continue;
                try { parts[i] = "'" + (ChildText.Decode(parts[i]) ?? "null") + "'"; } catch (FormatException) { }
            }
            return string.Join(" ", parts);
        }
    }

    internal sealed class SlimObservation
    {
        internal List<SlimMember> Members { get; } = new List<SlimMember>();
        internal List<string> Mapped { get; } = new List<string>();
    }

    // [Constraint] One explicit kill outcome: the exact member's pid, creation UTC ticks and exit code (null when its exit
    //   was not observed), or Refusal (why nothing was killed) with Pid 0.
    internal sealed class SlimKill
    {
        private SlimKill(int pid, long createdTicks, int? exitCode, string refusal) { Pid = pid; CreatedTicks = createdTicks; ExitCode = exitCode; Refusal = refusal; }
        internal int Pid { get; }
        internal long CreatedTicks { get; }
        internal int? ExitCode { get; }
        internal string Refusal { get; }

        internal static SlimKill Parse(string[] parts)
        {
            if (parts[1] == "none") return new SlimKill(0, -1, null, ChildText.Decode(parts[2]));
            int? code = parts[3] == "none" ? (int?)null : unchecked((int)uint.Parse(parts[3], CultureInfo.InvariantCulture));
            return new SlimKill(int.Parse(parts[1], CultureInfo.InvariantCulture), long.Parse(parts[2], CultureInfo.InvariantCulture), code, null);
        }
    }

    internal sealed class SlimMember
    {
        internal SlimMember(int pid, long createdTicks, string image, string commandLine) { Pid = pid; CreatedTicks = createdTicks; Image = image; CommandLine = commandLine; }
        internal int Pid { get; }
        internal long CreatedTicks { get; }
        internal string Image { get; }
        internal string CommandLine { get; }
    }

    // [Constraint] One shipping locate as observed: the command run and the executions it listed, in its order.
    internal sealed class Located
    {
        internal Located(CommandRun run, List<LocatedExecution> executions) { Run = run; Executions = executions; }
        internal CommandRun Run { get; }
        internal List<LocatedExecution> Executions { get; }

        // [Constraint] The one listed execution whose references text is exactly this, or null.
        internal LocatedExecution ByReferences(string references)
        {
            return Executions.SingleOrDefault(e => e.References == references);
        }
    }

    internal sealed class LocatedExecution
    {
        internal LocatedExecution(string executionId, string activationId, string references) { ExecutionId = executionId; ActivationId = activationId; References = references; }
        internal string ExecutionId { get; }
        internal string ActivationId { get; }
        internal string References { get; }
    }
}
