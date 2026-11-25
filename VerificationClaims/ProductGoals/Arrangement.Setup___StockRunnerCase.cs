//◆ Scope: Stages verified runner packages, runs cases, reads reports and removes private copies after last use.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.ProductGoals
{
    //◇ CiteReliedOnFact:
    //◇   Source:     The local stock-runner profile.
    //◇   Fact:       Rehash the pinned FitSharp 2022.11.13 lib/net462 package. Company 2.2.4498 commissioning stays
    //◇               outside this profile.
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

    //◆ Invariant:    Resolve the pinned Chromium image and check its hash. An explicit browser-root override, including
    //◆               empty, never falls back to a system browser.
    internal static class PinnedBrowserImage
    {
        private static readonly string DefaultRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
            "ms-playwright");
        private const string PinnedRelativePath = @"chromium-1228\chrome-win64\chrome.exe";

        internal static readonly string Image = ResolveImage();
        internal const string Sha256 = "b798f9e53a98d29eb7f36f8c409f905d3184780a04d2bcb56989067194784bd1";

        private static string ResolveImage()
        {
            string root = Environment.GetEnvironmentVariable("PLAYWRIGHT_BROWSERS_PATH");
            if (root != null && root.Length == 0) throw new InvalidOperationException(
                "PLAYWRIGHT_BROWSERS_PATH is explicitly set empty; refused, no fallback to the default root");
            if (root == null && !Path.IsPathRooted(DefaultRoot))
                throw new InvalidOperationException("Browser cache unavailable; set PLAYWRIGHT_BROWSERS_PATH");
            string image = Path.GetFullPath(Path.Combine(root ?? DefaultRoot, PinnedRelativePath));
            string actual;
            using (SHA256 hash = SHA256.Create())
            using (FileStream stream = File.OpenRead(image))
                actual = string.Concat(hash.ComputeHash(stream).Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
            if (actual != Sha256) throw new InvalidOperationException("the pinned browser image " + image + " has SHA-256 " + actual);
            return image;
        }
    }

    //◆ Duty:
    //◆   Actor:      Stock-runner case.
    //◆   Do:         Contain each invocation in its owned Job. Retain the case root and separate publication root, with
    //◆               a publication-root.txt locator, for the run owner's inspection and cleanup.
    internal sealed class StockRunnerCase
    {
        internal const string FixtureAssembly = "Mega.Automation.RunnerIntegration.dll";

        private const string EntryOutput = "Exposes_FitSharpFixture.Entry";
        //◇ CiteReliedOnFact:
        //◇   Source:     The shipped sibling package layout.
        //◇   Fact:       The case names the runtime package independently of production's constants.
        private const string HostPackage = "Runs_RuntimeCommands.Entry";
        internal const int SlimRunBoundMs = 420000;
        private const int ReviewBoundMs = 60000;
        private readonly string _root;
        private readonly string _stage;
        private int _runs;

        //◆ Invariant:    Share only immutable host package bytes and the identical once-published default policy, keyed
        //◆               by source package. Keep mutable data, publication, site and TEMP roots separate.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use OwnStage for a policy edit.
        //◇   Because:    The active policy belongs to the stage. Rewriting the shared one would change other cases,
        //◇               including ones already running.
        private static readonly Dictionary<string, string> StagedHostPackages =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private static readonly HashSet<string> PrivateHostPackages =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        //◆ Invariant:    A shared stage keeps the exact policy bytes it published and has no stage fixture settings
        //◆               file. Every later case on that stage checks both before it starts.
        private static readonly Dictionary<string, byte[]> PublishedPolicies =
            new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Record the published policy bytes inside the staging lock, before any case gets the stage.
        //◇   Because:    No case can write the policy between its publication and its record, so first creation
        //◇               never trips the check and every later case compares against what was actually published.
        private static string SharedDeploymentRootFor(string hostImage)
        {
            string source = Path.GetDirectoryName(Path.GetFullPath(hostImage));
            lock (StagedHostPackages)
            {
                string staged;
                if (!StagedHostPackages.TryGetValue(source, out staged))
                {
                    staged = StageHostPackage(source, hostImage);
                    byte[] published = File.ReadAllBytes(SettingsFileFor(staged));
                    StagedHostPackages.Add(source, staged);
                    PublishedPolicies.Add(source, published);
                }
                else RequireUnchanged(staged, PublishedPolicies[source]);
                return staged;
            }
        }

        //◆ Precondition:
        //◆   Requires:   The shared stage still deploys its published policy bytes and no stage fixture settings.
        //◆   By:         Refuse the new case with the stage-ownership rule, naming the changed file.
        private static void RequireUnchanged(string stage, byte[] published)
        {
            string policy = SettingsFileFor(stage);
            string fixture = stage.TrimEnd('\\') + ".fixture.settings";
            string changed = null;
            if (!File.Exists(policy) || !SameBytes(File.ReadAllBytes(policy), published))
                changed = "its policy " + policy + " no longer holds the bytes it published";
            else if (File.Exists(fixture))
                changed = "a stage fixture settings file appeared at " + fixture;
            if (changed == null) return;
            throw new InvalidOperationException("the shared stage " + stage + " was changed after other cases began"
                + " using it: " + changed + ". A case that edits the deployed policy or fixture settings must own its"
                + " stage: use StockRunnerCase.OwnStage() or ConcurrentRunnerIsolationCase.OwnStages().");
        }

        private static bool SameBytes(byte[] left, byte[] right)
        {
            if (left.Length != right.Length) return false;
            for (int i = 0; i < left.Length; i++) if (left[i] != right[i]) return false;
            return true;
        }

        private static string OwnDeploymentRootFor(string hostImage)
        {
            string stage = StageHostPackage(Path.GetDirectoryName(Path.GetFullPath(hostImage)), hostImage);
            lock (PrivateHostPackages) { PrivateHostPackages.Add(stage); }
            return stage;
        }

        //◆ Precondition: The caller has joined every invocation and observer and finished every read of this stage.
        //◆ Invariant:    Remove only a private stage made by this factory, once. Preserve case and publication roots.
        internal static void RemoveOwnHostPackage(string stage)
        {
            lock (PrivateHostPackages)
            {
                if (!PrivateHostPackages.Remove(stage))
                    throw new InvalidOperationException("no unused private stage is owned here: " + stage);
            }
            Directory.Delete(stage, true);
            File.Delete(SettingsFileFor(stage));
            File.Delete(stage + ".fixture.settings");
        }

        internal void RemovePrivateStage()
        {
            RemoveOwnHostPackage(_stage);
        }

        private static string StageHostPackage(string source, string hostImage)
        {
            string staged = Path.Combine(Path.GetTempPath(), "mega-sh-" + Guid.NewGuid().ToString("N"));
            string destination = Path.Combine(staged, HostPackage);
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Check the deepest staged destination path before copying.
            //◇   Because:    An inadmissible native path fails early with both lengths, not midway through launch
            //◇               setup.
            int longest = 0;
            foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
                longest = Math.Max(longest, file.Length - source.Length);
            if (destination.Length + longest > 259)
                throw new IOException("staging " + source + " under " + destination + " needs "
                    + (destination.Length + longest) + " characters");
            CopyPackage(source, destination);
            string copiedImage = Path.Combine(destination, Path.GetFileName(hostImage));
            if (!File.Exists(copiedImage))
                throw new InvalidOperationException("staging " + source + " did not produce " + copiedImage);
            PublishDefaultPolicy(staged);
            return staged;
        }

        //◆ Invariant:    Publish default policy once at the stage-derived path with CreateNew. A second publication
        //◆               cannot overwrite the owned active file.
        private static void PublishDefaultPolicy(string stage)
        {
            using (var file = new FileStream(SettingsFileFor(stage), FileMode.CreateNew, FileAccess.Write))
            using (var writer = new StreamWriter(file, new UTF8Encoding(false)))
                writer.Write(string.Join("\n", EvidenceSettings) + "\n");
        }

        internal static string SettingsFileFor(string stage)
        {
            return stage.TrimEnd('\\') + ".evidence.settings";
        }

        //◆ Scope:        An owned private host stage and default policy for a course staging its own fixture package.
        internal static string StageOwnHostPackage()
        {
            return OwnDeploymentRootFor(ShippingRuntimeCommand.ExecutablePath);
        }

        internal static void CopyPackage(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            foreach (string file in Directory.GetFiles(source))
                File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
            foreach (string folder in Directory.GetDirectories(source))
                CopyPackage(folder, Path.Combine(destination, Path.GetFileName(folder)));
        }

        //◆ Scope:        A real fixture deployment with its sibling host package absent.
        internal static StockRunnerCase WithoutHostPackage()
        {
            return new StockRunnerCase(PinnedStockRunner.Folder,
                Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", EntryOutput)), null, false);
        }

        //◆ Precondition:
        //◆   Requires:   Own the stage before writing SettingsFile.
        //◆   By:         Use OwnStage for a policy-mutating case.
        internal static StockRunnerCase OwnStage()
        {
            return new StockRunnerCase(PinnedStockRunner.Folder,
                Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", EntryOutput)),
                ShippingRuntimeCommand.ExecutablePath, true);
        }

        //◆ Duty:
        //◆   Actor:      Stock-runner arrangement.
        //◆   Do:         Copy and reverify the pinned runner and every top-level fixture closure file. Refuse an
        //◆               unexpected subfolder. Isolate mutable roots and retain publication evidence.
        internal StockRunnerCase()
            : this(PinnedStockRunner.Folder,
                Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", EntryOutput)),
                ShippingRuntimeCommand.ExecutablePath, false)
        {
        }

        internal StockRunnerCase(string runnerSourceFolder, string fixtureEntryFolder, string runtimeImage)
            : this(runnerSourceFolder, fixtureEntryFolder, runtimeImage, false)
        {
        }

        //◆ Invariant:    The explicit profile uses all three paths from the same verified stage. Stage the exact named
        //◆               sibling host or omit it only for WithoutHostPackage. Apply the same pin and complete-copy
        //◆               checks before launch.
        internal StockRunnerCase(string runnerSourceFolder, string fixtureEntryFolder, string runtimeImage,
            bool ownStage)
        {
            Require(PinnedBrowserImage.Image, PinnedBrowserImage.Sha256);
            _root = Path.Combine(Path.GetTempPath(), "mega-sr-" + Guid.NewGuid().ToString("N"));
            if (runtimeImage == null)
            {
                _stage = _root;
                Deployment = Path.Combine(_root, "runner");
                RuntimeImage = Path.Combine(_root, HostPackage, Path.GetFileName(ShippingRuntimeCommand.ExecutablePath));
                PublishDefaultPolicy(_stage);
            }
            else
            {
                _stage = ownStage ? OwnDeploymentRootFor(runtimeImage) : SharedDeploymentRootFor(runtimeImage);
                Deployment = Path.Combine(_stage, "runner-" + Guid.NewGuid().ToString("N"));
                RuntimeImage = Path.Combine(_stage, HostPackage, Path.GetFileName(runtimeImage));
            }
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
            File.WriteAllText(Path.Combine(_root, "site", "page.html"), "<!doctype html><html><head><meta charset=\"utf-8\"><title>Mega real path</title></head><body><h1 id=\"greeting\">Hello Mega</h1><input id=\"field\"><p id=\"empty\"></p></body></html>", new UTF8Encoding(false));
        }

        internal string Deployment { get; }
        internal string DataRoot { get; }
        internal string PublicationRoot { get; }
        internal string RuntimeImage { get; }
        internal string SettingsFile { get { return SettingsFileFor(_stage); } }

        //◇ CiteReliedOnFact:
        //◇   Source:     The owned local greeting page.
        //◇   Fact:       It supplies literal Hello Mega, an empty input and an empty text element.
        internal string Page { get { return new Uri(Path.Combine(_root, "site", "page.html")).AbsoluteUri; } }

        //◇ CiteReliedOnFact:
        //◇   Source:     The selected first-journey settings.
        //◇   Fact:       Admission uses below 90 to start and 95 to pause. Without a video/still obligation no frame
        //◇               buffer starts; resource series remain enabled. Zero idle permits exit after the first
        //◇               trustworthy census with no pending work.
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
            "admission-start-below-cpu-percent=90",
            "admission-pause-at-cpu-percent=95",
            "admission-exclusion-scope=machine-wide",
            "admission-worker-idle-bound-ms=0",
            "end",
        };

        //◆ Scope:
        //◆   Covers:     Copy actual inherited Windows/user context for the stock course, then replace case TEMP/TMP
        //◆               and selected deployment inputs for the owned child. The real staged host image and pinned
        //◆               browser belong to this case.
        //◆   Excludes:   A portability guarantee or any fixture-entry setting.
        internal Dictionary<string, string> CompleteEnvironment()
        {
            string temp = Path.Combine(_root, "temp");
            var environment = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (System.Collections.DictionaryEntry inherited in System.Environment.GetEnvironmentVariables())
                environment[(string)inherited.Key] = (string)inherited.Value;
            environment["TEMP"] = temp;
            environment["TMP"] = temp;
            //◆ Scope:
            //◆   Covers:     Exactly three external Mega deployment inputs in addition to standard child settings.
            //◆   Excludes:   Budget, capacity, viewport or active policy override. The runtime uses its profile and the
            //◆               stage layout.
            environment["MEGA_DATA_ROOT"] = DataRoot;
            environment["MEGA_PUBLICATION_ROOT"] = PublicationRoot;
            environment["MEGA_BROWSER_EXECUTABLE"] = PinnedBrowserImage.Image;
            return environment;
        }

        internal static string Step(string action, params string[] fields)
        {
            var line = new StringBuilder(action);
            foreach (string field in fields) line.Append(' ').Append(ChildText.Encode(field));
            return line.ToString();
        }

        //◆ Invariant:    Run the neutral Slim child in an owned kill-on-close Job that contains the runner and its
        //◆               launched members.
        internal SlimRun Run(params string[] steps)
        {
            return Run(CompleteEnvironment(), steps);
        }

        internal SlimRun Run(IDictionary<string, string> environment, params string[] steps)
        {
            return Run(environment, null, steps);
        }

        //◆ Scope:
        //◆   Covers:     Expose the owned report path before launch so a case can observe flushed records at its nonce
        //◆               barrier.
        //◆   Excludes:   Certifying Job completion or inspecting product state.
        internal SlimRun Run(IDictionary<string, string> environment, Action<string> reportReady, params string[] steps)
        {
            return RunWithin(environment, reportReady, SlimRunBoundMs, (string)null, steps);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep outer exit/stderr/drain headroom when extending the inner steps budget.
        //◇   Because:    The optional sixth argument leaves the original default route available.
        internal SlimRun RunWithin(IDictionary<string, string> environment, Action<string> reportReady, int boundMs, int stepsBudgetMs, params string[] steps)
        {
            return RunWithin(environment, reportReady, boundMs, stepsBudgetMs.ToString(CultureInfo.InvariantCulture), steps);
        }

        //◆ Invariant:    The same neutral Slim child and Job, with the stock runner started on a fresh console set to
        //◆               the code page; the console launcher reports that console to consoleReport.
        internal SlimRun RunOnConsole(int codePage, string consoleReport, params string[] steps)
        {
            return RunWithin(CompleteEnvironment(), null, SlimRunBoundMs, null,
                "slim-console " + JobLaunch.Quote(codePage.ToString(CultureInfo.InvariantCulture)) + " " + JobLaunch.Quote(consoleReport), steps);
        }

        private SlimRun RunWithin(IDictionary<string, string> environment, Action<string> reportReady, int boundMs, string stepsBudgetMsArgument, params string[] steps)
        {
            return RunWithin(environment, reportReady, boundMs, stepsBudgetMsArgument, "slim", steps);
        }

        private SlimRun RunWithin(IDictionary<string, string> environment, Action<string> reportReady, int boundMs, string stepsBudgetMsArgument, string vector, string[] steps)
        {
            int run = ++_runs;
            string stepsPath = Path.Combine(_root, "slim-" + run + ".txt");
            string report = Path.Combine(_root, "slim-report-" + run + ".txt");
            File.WriteAllLines(stepsPath, steps);
            if (reportReady != null) reportReady(report);
            string line = JobLaunch.Quote(FixtureEntryChild.ExecutablePath) + " " + vector + " " + JobLaunch.Quote(Path.Combine(Deployment, "Runner.exe")) + " " + JobLaunch.Quote(Path.Combine(Deployment, FixtureAssembly)) + " " + JobLaunch.Quote(stepsPath) + " " + JobLaunch.Quote(report)
                + (stepsBudgetMsArgument == null ? "" : " " + JobLaunch.Quote(stepsBudgetMsArgument));
            JobLaunchResult launch = JobLaunch.RunWithEnvironment(line, _root, environment, Path.Combine(_root, "slim-" + run + ".out"), Path.Combine(_root, "slim-" + run + ".err"), boundMs);
            string[] reported = Shared(report).Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
            string error = Shared(Path.Combine(_root, "slim-" + run + ".err"));
            return new SlimRun(launch, reported, error, _root);
        }

        //◆ Precondition: Run offline review or final wait under its own owned Job after the Slim run. Its command
        //◆               timeout must leave headroom before ReviewBoundMs.
        internal CommandRun Command(params string[] arguments)
        {
            return Command(CompleteEnvironment(), arguments);
        }

        //◆ Invariant:    RunWithEnvironment uses the provided environment for the receiving root and never mutates the
        //◆               caller's dictionary.
        internal CommandRun Command(IDictionary<string, string> environment, params string[] arguments)
        {
            int run = ++_runs;
            string stdout = Path.Combine(_root, "command-" + run + ".out");
            string stderr = Path.Combine(_root, "command-" + run + ".err");
            var line = new StringBuilder(JobLaunch.Quote(RuntimeImage));
            foreach (string argument in arguments) line.Append(' ').Append(JobLaunch.Quote(argument));
            JobLaunchResult result = JobLaunch.RunWithEnvironment(line.ToString(), _root, environment, stdout, stderr, ReviewBoundMs);
            return new CommandRun(result, Shared(stdout), Shared(stderr));
        }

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

    }

    //◆ Scope:
    //◆   Covers:     An incremental report of complete newline-terminated records and observation blocks.
    //◆   Excludes:   Completed SlimRun or Job standing.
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

    //◆ Duty:
    //◆   Actor:      Case-local report observer.
    //◆   Do:         Wait on the owned task for the selected complete driver-clock label, locate by run/test/attempt,
    //◆               run the caller's action and always release the marker. Preserve action and cleanup faults for
    //◆               Join.
    //◆ Scope:
    //◆   Covers:     The rendezvous and public binding lookup.
    //◆   Excludes:   Scenario oracles, which the action owns.
    internal sealed class StockRunnerAfterLabelObserver
    {
        private readonly Task _task;
        private volatile bool _stopped;
        private bool _joined;
        private Exception _fault;

        internal StockRunnerAfterLabelObserver(StockRunnerCase runnerCase, Dictionary<string, string> read,
            string reportPath, string label, int labelBoundMs, string markerPath, string nonce,
            string run, string test, string attempt,
            Action<StockRunnerCase, Dictionary<string, string>, string, string> action)
        {
            _task = Task.Run(() =>
            {
                Exception bodyFault = null;
                try
                {
                    var waited = System.Diagnostics.Stopwatch.StartNew();
                    while (!StockRunnerProgress.Read(reportPath).ClockLabels.Contains(label))
                    {
                        if (_stopped)
                            throw new OperationCanceledException("the observer was stopped before the label "
                                + label + " completed");
                        if (waited.ElapsedMilliseconds >= labelBoundMs)
                            throw new TimeoutException("the label " + label + " did not complete within "
                                + labelBoundMs + " ms");
                        Thread.Sleep(100);
                    }
                    if (_stopped) throw new OperationCanceledException("the observer was stopped before locate");
                    CommandRun locate = runnerCase.Command(read, "--mega-review", "locate", "--run", run,
                        "--test", test, "--attempt", attempt, "--max-items", "2", "--max-bytes", "1048576",
                        "--format", "json");
                    if (!locate.Launch.NormalCompletion || locate.Launch.ExitCode != 0)
                        throw new InvalidOperationException("the observer's own locate did not complete: "
                            + locate.Describe());
                    string execution, activation;
                    using (JsonDocument document = JsonDocument.Parse(locate.Output))
                    {
                        JsonElement items = document.RootElement.GetProperty("answer").GetProperty("items");
                        if (items.GetArrayLength() != 1)
                            throw new InvalidOperationException("the observer's own locate found "
                                + items.GetArrayLength() + " executions, not exactly one");
                        JsonElement binding = items[0].GetProperty("binding");
                        execution = binding.GetProperty("executionId").GetString();
                        activation = binding.GetProperty("activationId").GetString();
                    }
                    if (_stopped) throw new OperationCanceledException("the observer was stopped before its action");
                    action(runnerCase, read, execution, activation);
                }
                catch (Exception failure) { bodyFault = failure; }

                Exception cleanupFault = null;
                try { File.WriteAllText(markerPath, nonce, new UTF8Encoding(false)); }
                catch (Exception failure) { cleanupFault = failure; }

                _fault = bodyFault != null && cleanupFault != null ? new AggregateException(bodyFault, cleanupFault)
                    : bodyFault ?? cleanupFault;
            });
        }

        //◆ BoundInference:
        //◆   From:       Stop on the label observer.
        //◆   Warrants:   A stop request, with no cancellation of an in-flight read.
        //◆   LeavesOpen: Whether the task has joined.
        internal void Stop()
        {
            _stopped = true;
        }

        //◆ Duty:
        //◆   Actor:      Case-local report observer.
        //◆   Do:         Join under its supplied bound and surface merged faults once. Timeout reports the task may
        //◆               still act. Later cleanup can rejoin without duplicating an already surfaced fault.
        internal void Join(int boundMs)
        {
            if (_joined) return;
            bool ended = _task.Wait(boundMs);
            if (!ended) throw new TimeoutException("the observer did not end within " + boundMs
                + " ms and may still be acting");
            _joined = true;
            if (_fault != null) throw new InvalidOperationException(
                "the observer's own action or cleanup failed", _fault);
        }
    }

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
                    case "console": Consoles[parts[1]] = parts; break;
                    case "worker-window": WorkerWindows.Add(parts); break;
                }
            }
            Answers = answers.ToArray();
            Observations = observations.ToArray();
        }

        //◆ Invariant:    By role, the last console line: role, pid (~ when no single host matched), then the encoded
        //◆               standing or match count.
        internal Dictionary<string, string[]> Consoles { get; } = new Dictionary<string, string[]>(StringComparer.Ordinal);

        //◆ Invariant:    One line per pinned worker: pid, birth, standing, sampled rounds, visible windows, fault;
        //◆               each field encoded, or ~.
        internal List<string[]> WorkerWindows { get; } = new List<string[]>();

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
                if (parts[0] == "runner" || parts[0] == "runner-exit" || parts[0] == "drained"
                    || parts[0] == "drain-set" || parts[0] == "drain-clock"
                    || parts[0] == "killed" && parts[1] != "none"
                    || (parts[0] == "member" || parts[0] == "drain-member" || parts[0] == "console"
                        || parts[0] == "worker-window") && i < 3) continue;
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

}
