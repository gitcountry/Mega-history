//◆ Stages a verified stock runner and actual fixture closure with isolated process inputs.
//◆ Best-known arts: reproducible deployment; isolated child environment.
//◇ Minimal sufficiency: One finite runner case avoids machine-wide test settings.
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
    //◆ The local profile deploys the complete pinned FitSharp 2022.11.13 lib/net462 package, rehashed each time.
    //◆ No patched fork, substitute or download; the company 2.2.4498 profile still needs laptop commissioning.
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

    //◆ Use the pinned bundled Chromium image, never system Chrome or a download. An explicit browser-root
    //◆ override, including empty, never falls back; ResolveImage verifies the hash for every caller.
    internal static class PinnedBrowserImage
    {
        private const string DefaultRoot = @"C:\MegaTools\ms-playwright";
        private const string PinnedRelativePath = @"chromium-1228\chrome-win64\chrome.exe";

        internal static readonly string Image = ResolveImage();
        internal const string Sha256 = "b798f9e53a98d29eb7f36f8c409f905d3184780a04d2bcb56989067194784bd1";

        private static string ResolveImage()
        {
            string root = Environment.GetEnvironmentVariable("PLAYWRIGHT_BROWSERS_PATH");
            if (root != null && root.Length == 0) throw new InvalidOperationException(
                "PLAYWRIGHT_BROWSERS_PATH is explicitly set empty; refused, no fallback to the default root");
            //◆ Use the Windows path spelling returned by owned process observations.
            string image = Path.GetFullPath(Path.Combine(root ?? DefaultRoot, PinnedRelativePath));
            string actual;
            using (SHA256 hash = SHA256.Create())
            using (FileStream stream = File.OpenRead(image))
                actual = string.Concat(hash.ComputeHash(stream).Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
            if (actual != Sha256) throw new InvalidOperationException("the pinned browser image " + image + " has SHA-256 " + actual);
            return image;
        }
    }

    //◆ Lifetime: every process it starts lives and ends inside one JobLaunch call. The case root and its
    //◆  one short publication root stay as run-owned diagnostic evidence, including after failed setup or assertions;
    //◆  publication-root.txt locates that root. Removal belongs to the run owner after inspection, not case teardown.
    internal sealed class StockRunnerCase
    {
        internal const string FixtureAssembly = "Mega.Automation.RunnerIntegration.dll";

        //◆ Retain a short full-GUID publication root and record its path in the case diagnostics.
        internal string NewRetainedPublicationRoot()
        {
            string leaf = "mp-" + Convert.ToBase64String(Guid.NewGuid().ToByteArray()).TrimEnd('=').Replace('/', '_').Replace('+', '-');
            string root = Path.Combine(Path.GetTempPath(), leaf);
            File.WriteAllText(NewFile("retained-recovery-publication-root.txt"), root, new UTF8Encoding(false));
            Directory.CreateDirectory(root);
            return root;
        }
        private const string EntryOutput = "Exposes_FitSharpFixture.Entry";
        //◆ The host package's own folder name, the name the stage and this build's output both give it, and the
        //◆  name the fixture derives beside its own package. Independent of production's own two constants.
        private const string HostPackage = "Runs_RuntimeCommands.Entry";
        private const int SlimRunBoundMs = 420000;
        private const int ReviewBoundMs = 60000;
        private readonly string _root;
        //◆ The stage this case's fixture package sits in: shared immutable code for a reader of default
        //◆  policy, this case's own when it edits policy (OwnStage) or has no host package at all.
        private readonly string _stage;
        private int _runs;

        //◆ One deployment root per host package, holding that 105 MB package staged once with every case's own
        //◆  1.3 MB fixture package beside it: the fixture derives its host image from its own package's parent, so
        //◆  the sibling must really be there, and a copy per case would buy nothing. Only immutable deployed code
        //◆  and the one identical default policy are shared; every mutable root (data, publication, site, TEMP)
        //◆  stays this case's own.
        //◆ The runtime now derives its active policy file from the stage it was deployed into, so that file is a
        //◆  property of the STAGE, not of a case. It is published exactly once, here, while the shared immutable
        //◆  stage is prepared, and never rewritten afterwards: a case that rewrote it would silently change the
        //◆  policy of every other case staged on the same package, including ones already running.
        //◆ A case that MUTATES policy therefore cannot use a shared stage at all; it asks for its own
        //◆  (OwnStage) and gets a private package copy whose adjacent file is its own to edit.
        //◇ Keyed by source package so a staged-bytes profile never silently runs the build output's host.
        private static readonly Dictionary<string, string> StagedHostPackages =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        //◆ The shared stage for this host package, prepared once. Every reader of identical default policy uses
        //◆  it; no caller may edit its adjacent policy file.
        private static string SharedDeploymentRootFor(string hostImage)
        {
            string source = Path.GetDirectoryName(Path.GetFullPath(hostImage));
            lock (StagedHostPackages)
            {
                string staged;
                if (!StagedHostPackages.TryGetValue(source, out staged))
                {
                    staged = StageHostPackage(source, hostImage);
                    StagedHostPackages.Add(source, staged);
                }
                return staged;
            }
        }

        //◆ One private stage of the same package, for a case that edits policy. It is the ordinary plain copy
        //◆  the shared stage also uses, so nothing new is introduced to own it: the cost is one package copy for
        //◆  that case, paid deliberately to keep its edit out of every other case's policy.
        private static string OwnDeploymentRootFor(string hostImage)
        {
            return StageHostPackage(Path.GetDirectoryName(Path.GetFullPath(hostImage)), hostImage);
        }

        private static string StageHostPackage(string source, string hostImage)
        {
            string staged = Path.Combine(Path.GetTempPath(), "mega-sh-" + Guid.NewGuid().ToString("N"));
            string destination = Path.Combine(staged, HostPackage);
            //◆ Native path admission is a property of the supported deployment, not an incidental detail:
            //◆  a root too long for the package's deepest file refuses here, naming both lengths, instead of
            //◆  failing mid-copy.
            int longest = 0;
            foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
                longest = Math.Max(longest, file.Length - source.Length);
            if (destination.Length + longest > 259)
                throw new IOException("staging " + source + " under " + destination + " needs "
                    + (destination.Length + longest) + " characters");
            CopyPackage(source, destination);
            //◆ A partial or absent package fails here, before any child runs, rather than looking like a
            //◆  fixture derivation fault.
            string copiedImage = Path.Combine(destination, Path.GetFileName(hostImage));
            if (!File.Exists(copiedImage))
                throw new InvalidOperationException("staging " + source + " did not produce " + copiedImage);
            PublishDefaultPolicy(staged);
            return staged;
        }

        //◆ The one active editable policy of a stage, beside that immutable stage and named after it, exactly
        //◆  as the runtime derives it. Written once with the shipped default terms; CreateNew so a second
        //◆  publication of the same stage would fail loudly rather than overwrite an edit.
        private static void PublishDefaultPolicy(string stage)
        {
            using (var file = new FileStream(SettingsFileFor(stage), FileMode.CreateNew, FileAccess.Write))
            using (var writer = new StreamWriter(file, new UTF8Encoding(false)))
                writer.Write(string.Join("\n", EvidenceSettings) + "\n");
        }

        //◆ The derived location the runtime itself computes: the stage path plus the fixed suffix.
        internal static string SettingsFileFor(string stage)
        {
            return stage.TrimEnd('\\') + ".evidence.settings";
        }

        //◆ A private stage holding the shipping host package and its own default policy file, for a course
        //◆  that drives the runner itself instead of through this case but still mutates policy. It is the same
        //◆  plain copy this case uses; the caller puts its own fixture package beside it with CopyPackage.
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

        //◆ A case whose fixture package has no host package beside it, for the genuinely absent image: its own
        //◆  1.3 MB fixture closure in its own root, never the staged 105 MB host.
        internal static StockRunnerCase WithoutHostPackage()
        {
            return new StockRunnerCase(PinnedStockRunner.Folder,
                Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", EntryOutput)), null, false);
        }

        //◆ A case that EDITS this stage's policy: it owns a private stage, so its adjacent active file is its
        //◆  own and no other case's policy moves. Use this, and only this, before writing SettingsFile.
        internal static StockRunnerCase OwnStage()
        {
            return new StockRunnerCase(PinnedStockRunner.Folder,
                Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", EntryOutput)),
                ShippingRuntimeCommand.ExecutablePath, true);
        }

        //◆ Copy and reverify pinned runner plus every top-level Entry closure file; subfolders refuse before launch.
        //◆ Isolate runner/data/.frames/settings/page/TEMP and retain own publication root as diagnostic evidence.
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

        //◆ Explicit deployment profile: all three paths come from one verified immutable stage. The named host
        //◆  image's own package is staged once beside this case's fixture package, so the fixture derives exactly
        //◆  that image and a staged-bytes profile never runs the build output's host. A null image is the
        //◆  no-host-package case (WithoutHostPackage), whose fixture package has no sibling at all.
        //◆  The same pin, complete-copy and subfolder checks apply before any child can start.
        internal StockRunnerCase(string runnerSourceFolder, string fixtureEntryFolder, string runtimeImage,
            bool ownStage)
        {
            Require(PinnedBrowserImage.Image, PinnedBrowserImage.Sha256);
            _root = Path.Combine(Path.GetTempPath(), "mega-sr-" + Guid.NewGuid().ToString("N"));
            if (runtimeImage == null)
            {
                //◆ No host package at all, so this case's own root is its stage and its policy file is its own.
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
        //◆ This stage's one active policy file, at the location the runtime derives for itself. Writing it is
        //◆  only legitimate on a stage this case owns (OwnStage or no host package); on the shared stage it is
        //◆  read-only, because every case staged on that package reads the same file.
        internal string SettingsFile { get { return SettingsFileFor(_stage); } }

        //◆ A local page: #greeting's text is exactly "Hello Mega", #field an empty text input, #empty an
        //◆  element with no text.
        internal string Page { get { return new Uri(Path.Combine(_root, "site", "page.html")).AbsoluteUri; } }

        //◆ The first shipping journey's scoped terms: the PRODUCT Bounds profile values, the operational
        //◆  admission defaults (start below 90, pause at 95), no FailureVideo or VerificationStills obligation (so no
        //◆  frame buffer begins; the resource series is unconditional), and a zero worker idle bound so the shared
        //◆  worker censuses once more and exits instead of lingering.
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

        //◆ The environment the Slim child receives, which the runner, the fixture, the private host and
        //◆  Chrome inherit: this launcher's own actual Windows/user context (so the target app's browser-check sees
        //◆  real profile/machine identity, for example ALLUSERSPROFILE, instead of only a hand-picked subset) plus
        //◆  this case's own run-owned overrides below (TEMP/TMP, every fixture-entry setting, every live
        //◆  RuntimeDeployment setting). RuntimeImage is the shipping EXE beside this assembly for the ordinary
        //◆  constructor, or the explicit staged EXE for the deployment profile. The browser is the pinned image.
        //◇ Indexer assignment, not a collection initializer, so an inherited name that collides with a later
        //◇  override (there are none today, but a future addition must stay safe) replaces rather than throws.
        internal Dictionary<string, string> CompleteEnvironment()
        {
            string temp = Path.Combine(_root, "temp");
            var environment = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (System.Collections.DictionaryEntry inherited in System.Environment.GetEnvironmentVariables())
                environment[(string)inherited.Key] = (string)inherited.Value;
            environment["TEMP"] = temp;
            environment["TMP"] = temp;
            //◆ The complete supported deployment input: exactly the three external values, plus the standard
            //◆  TEMP above. Every other finite value the runtime and the fixture need is their own selected
            //◆  profile, and the runtime derives its own image and its active policy file from this stage's
            //◆  layout, so nothing here names either. A retired name set here would be ignored, which is why
            //◆  none is set: this dictionary is the honest shape of a supported run.
            environment["MEGA_DATA_ROOT"] = DataRoot;
            environment["MEGA_PUBLICATION_ROOT"] = PublicationRoot;
            environment["MEGA_BROWSER_EXECUTABLE"] = PinnedBrowserImage.Image;
            return environment;
        }

        //◆ One step for SlimSteps: an action and its fields, each any text but null.
        internal static string Step(string action, params string[] fields)
        {
            var line = new StringBuilder(action);
            foreach (string field in fields) line.Append(' ').Append(ChildText.Encode(field));
            return line.ToString();
        }

        //◆ Runs this test executable's slim mode in an owned kill-on-close Job with CompleteEnvironment():
        //◆  the runner, every private host, every Chrome process and the shared worker are members of that Job.
        internal SlimRun Run(params string[] steps)
        {
            return Run(CompleteEnvironment(), steps);
        }

        //◆ Supply a complete case-local child environment without changing the caller's dictionary or default profile.
        internal SlimRun Run(IDictionary<string, string> environment, params string[] steps)
        {
            return Run(environment, null, steps);
        }

        //◆ The course receives this owned machine-report path before launch, so it can observe flushed
        //◆  complete protocol records while the child is held at an existing nonce barrier. No Job completion is
        //◆  invented, no product state is inspected and this does not alter the ordinary Run route or its bounds.
        internal SlimRun Run(IDictionary<string, string> environment, Action<string> reportReady, params string[] steps)
        {
            return RunWithin(environment, reportReady, SlimRunBoundMs, (string)null, steps);
        }

        //◆ A longer inner Slim budget needs outer exit/stderr/drain headroom; its optional sixth argument
        //◆ leaves existing five-argument callers on their unchanged default route.
        internal SlimRun RunWithin(IDictionary<string, string> environment, Action<string> reportReady, int boundMs, int stepsBudgetMs, params string[] steps)
        {
            return RunWithin(environment, reportReady, boundMs, stepsBudgetMs.ToString(CultureInfo.InvariantCulture), steps);
        }

        private SlimRun RunWithin(IDictionary<string, string> environment, Action<string> reportReady, int boundMs, string stepsBudgetMsArgument, params string[] steps)
        {
            int run = ++_runs;
            string stepsPath = Path.Combine(_root, "slim-" + run + ".txt");
            string report = Path.Combine(_root, "slim-report-" + run + ".txt");
            File.WriteAllLines(stepsPath, steps);
            if (reportReady != null) reportReady(report);
            string line = Quoted(FixtureEntryChild.ExecutablePath) + " slim " + Quoted(Path.Combine(Deployment, "Runner.exe")) + " " + Quoted(Path.Combine(Deployment, FixtureAssembly)) + " " + Quoted(stepsPath) + " " + Quoted(report)
                + (stepsBudgetMsArgument == null ? "" : " " + Quoted(stepsBudgetMsArgument));
            JobLaunchResult launch = JobLaunch.RunWithEnvironment(line, _root, environment, Path.Combine(_root, "slim-" + run + ".out"), Path.Combine(_root, "slim-" + run + ".err"), boundMs);
            string[] reported = Shared(report).Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
            string error = Shared(Path.Combine(_root, "slim-" + run + ".err"));
            return new SlimRun(launch, reported, error, _root);
        }

        //◆ Runs the shipping runtime command EXE (an offline review or final wait) over this case's roots
        //◆  in its own owned Job, after the Slim run ended. The Job is bounded at ReviewBoundMs, so a command's own
        //◆  timeout must stay below it (the final waits ask 45 s) for its report to be written.
        internal CommandRun Command(params string[] arguments)
        {
            return Command(CompleteEnvironment(), arguments);
        }

        //◆ The case supplies a complete environment for an explicit receiving root. RunWithEnvironment
        //◆  clears inheritance; neither this overload nor the default one mutates the caller's dictionary.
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

        //◆ A child's output file read while a contained descendant may still hold an inherited handle to
        //◆  it; empty when absent.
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

    }

    //◆ A partial typed report observation, not a completed SlimRun. Only newline-terminated records and
    //◆  complete observe/observed blocks are returned. The final real SlimRun/Job remains the completion authority.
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

    //◆ A per-case transient observer: on its own owned Task, polls this run's incremental report
    //◆  (StockRunnerProgress) for one named complete driver-clock label, locates the public binding
    //◆  by run/test/attempt, invokes the caller's neutral action with it, then always releases the
    //◆  marker nonce so the blocked script can proceed, merging the action's and its own cleanup's
    //◆  faults for Join to re-throw. Neutral: it knows no Mega field; the action owns every oracle.
    //◇ Case-local per this file's own Lifetime precedent; not a shared watcher or query framework.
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
                        //◆ A caller that already failed stops this wait rather than leaving the Task
                        //◆  polling and launching review children past its own Fact; the stop is reported
                        //◆  as this observer's fault, never as a satisfied oracle.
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

        //◆ Asks the label wait to end early. It is a request, not a join: only Join's own observed wait
        //◆  says the Task actually ended, and an in-flight bounded read is never abandoned mid-way.
        internal void Stop()
        {
            _stopped = true;
        }

        //◆ Joins the owned Task under its own bound and re-throws any merged action/cleanup fault; a
        //◆  timeout here is itself the failure (the Task may still be alive and is reported as such),
        //◆  never a silent pass. Idempotent: the outcome is surfaced once, so a caller may join on its
        //◆  own happy path and again from its unconditional cleanup without doubling the fault.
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

    //◆ One Slim child run as observed: the owned Job's facts and SlimSteps' report, parsed.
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

        //◆ The last explicit kill step's outcome; null when no such step ran.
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

    //◆ One explicit kill outcome: the exact member's pid, creation UTC ticks and exit code (null when its
    //◆  exit was not observed), or Refusal (why nothing was killed) with Pid 0.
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
