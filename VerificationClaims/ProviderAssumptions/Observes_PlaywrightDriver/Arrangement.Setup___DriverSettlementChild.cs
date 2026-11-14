//◆ Scope: Run one provider-settlement or request-cost arm in a child with pinned Chrome and SDK driver.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Playwright;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.ProviderAssumptions.Observes_PlaywrightDriver
{
    //◆ Precondition: Use the pinned browser and hash with the staged driver. An explicitly empty
    //◆               PLAYWRIGHT_BROWSERS_PATH is refused.
    internal static class PinnedProof
    {
        private const string Leaf = @"chromium-1228\chrome-win64\chrome.exe";
        private const string DefaultRoot = @"C:\MegaTools\ms-playwright";
        internal const string ChromeSha256 = "b798f9e53a98d29eb7f36f8c409f905d3184780a04d2bcb56989067194784bd1";
        internal const string DriverImageRelative = @".playwright\node\win32_x64\node.exe";

        internal static string ChromeImage()
        {
            string root = Environment.GetEnvironmentVariable("PLAYWRIGHT_BROWSERS_PATH");
            if (root != null && root.Length == 0) throw new InvalidOperationException("PLAYWRIGHT_BROWSERS_PATH is set but empty");
            return Path.Combine(root ?? DefaultRoot, Leaf);
        }

        internal static string DriverImage()
        {
            return Path.Combine(AppContext.BaseDirectory, DriverImageRelative);
        }

        internal static string ActualSha256(string file)
        {
            using (var sha = new SHA256Managed())
            using (FileStream image = File.OpenRead(file))
            {
                byte[] hash = sha.ComputeHash(image);
                var text = new StringBuilder(hash.Length * 2);
                foreach (byte value in hash) text.Append(value.ToString("x2", CultureInfo.InvariantCulture));
                return text.ToString();
            }
        }
    }

    //◆ Invariant:    The child records only actual observations. Missing record fields stay null.
    internal sealed class SettlementRecord
    {
        private readonly Dictionary<string, string> _lines = new Dictionary<string, string>(StringComparer.Ordinal);

        internal SettlementRecord(string text)
        {
            foreach (string line in (text ?? "").Split('\n'))
            {
                int at = line.IndexOf('=');
                if (at <= 0) continue;
                _lines[line.Substring(0, at).Trim()] = line.Substring(at + 1).Trim();
            }
        }

        internal string Read(string name)
        {
            string value;
            return _lines.TryGetValue(name, out value) ? value : null;
        }

        internal bool Flag(string name)
        {
            return Read(name) == "true";
        }

        internal string Describe()
        {
            var text = new StringBuilder();
            foreach (KeyValuePair<string, string> line in _lines) text.Append(line.Key).Append('=').Append(line.Value).Append(' ');
            return text.ToString().TrimEnd();
        }
    }

    internal sealed class SettlementRun
    {
        internal SettlementRun(JobLaunchResult job, SettlementRecord record, string evidenceRoot)
        {
            Job = job;
            Record = record;
            EvidenceRoot = evidenceRoot;
        }

        internal JobLaunchResult Job { get; }
        internal SettlementRecord Record { get; }
        internal string EvidenceRoot { get; }

        internal string Describe()
        {
            return "job[" + (Job == null ? "none" : Job.Describe()) + "] record[" + (Record == null ? "none" : Record.Describe())
                + "] evidence=" + (EvidenceRoot ?? "none");
        }
    }

    //◆ Invariant:    The arm owns the one SDK disposal and never disposes twice.
    internal sealed class OwnedDriver
    {
        private IPlaywright _playwright;

        internal OwnedDriver(IPlaywright playwright)
        {
            _playwright = playwright;
        }

        internal bool Held
        {
            get { return _playwright != null; }
        }

        internal IPlaywright Instance
        {
            get { return _playwright; }
        }

        internal void Dispose(StringBuilder record)
        {
            IPlaywright held = _playwright;
            if (held == null) return;
            _playwright = null;
            try
            {
                held.Dispose();
                record.Append("disposeReturned=true\n");
            }
            catch (Exception failure)
            {
                record.Append("disposeFault=").Append(DriverSettlementChild.Kind(failure)).Append('\n');
            }
        }
    }

    //◆ Scope:
    //◆   Covers:     Real public SDK and owned Chrome/driver inside a fresh child Job. Observe ordinary clean exit;
    //◆               forced cleanup fails.
    //◆   Excludes:   Mega provider, product witness or the production process owner.
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Use one child per arm.
    //◇   Because:    An unsettled SDK task cannot survive its owner process.
    internal static class DriverSettlementChild
    {
        internal const string DisposeAliveArm = "settlement-dispose-alive";
        internal const string RootLossArm = "settlement-root-loss";
        internal const string DriverLossArm = "settlement-driver-loss";
        internal const string HealthyArm = "settlement-healthy";
        internal const string RequestCostArm = "request-subscription-cost";

        private const string Marker = "mega-settlement-admitted";
        private const string DriverBundleRelative = @".playwright\package\cli.js";
        private const string DriverVerb = "run-driver";
        //◇ CiteReliedOnFact:
        //◇   Source:     WMI datetime
        //◇   Fact:       Creation time resolution is one microsecond, coarser than the retained handle’s 100 ns ticks.
        private const long WmiBirthToleranceTicks = 10;
        private const int UsageExit = 2;
        private const int PremiseExit = 3;
        private const int FaultExit = 4;
        private const int ChildBudgetMs = 180000;
        private const int EndpointWaitMs = 40000;
        private const int AdmissionWaitMs = 30000;
        private const int ExitWaitMs = 30000;
        private const int SettleWaitMs = 10000;
        private const int PollMs = 25;

        //◆ Invariant:    Record each unmet premise and return its own failed exit. It is not an SDK observation.
        private static int Main(string[] args)
        {
            if (args.Length != 2) return UsageExit;
            string arm = args[0];
            if (arm != DisposeAliveArm && arm != RootLossArm && arm != DriverLossArm && arm != HealthyArm
                && arm != RequestCostArm) return UsageExit;
            var record = new StringBuilder();
            int code = FaultExit;
            try
            {
                code = Observe(arm, record);
            }
            catch (Exception failure)
            {
                record.Append("childFault=").Append(Kind(failure)).Append('\n');
                record.Append("childFaultMessage=").Append(OneLine(failure.Message)).Append('\n');
            }
            try { File.WriteAllText(args[1], record.ToString()); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return code;
        }

        private static int Observe(string arm, StringBuilder record)
        {
            record.Append("arm=").Append(arm).Append('\n');
            string chromeImage = PinnedProof.ChromeImage();
            record.Append("chromeImage=").Append(chromeImage).Append('\n');
            if (!File.Exists(chromeImage)) { record.Append("premise=chrome-image-absent\n"); return PremiseExit; }
            string chromeHash = PinnedProof.ActualSha256(chromeImage);
            record.Append("chromeSha256=").Append(chromeHash).Append('\n');
            if (chromeHash != PinnedProof.ChromeSha256) { record.Append("premise=chrome-image-not-pinned\n"); return PremiseExit; }
            string driverImage = PinnedProof.DriverImage();
            record.Append("driverImage=").Append(driverImage).Append('\n');
            if (!File.Exists(driverImage)) { record.Append("premise=driver-image-absent\n"); return PremiseExit; }

            string profile = Path.Combine(Path.GetTempPath(), "mega-settlement-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(profile);
            Process chrome = null;
            Process driver = null;
            OwnedDriver owned = null;
            ManualResetEventSlim admitted = null;
            try
            {
                chrome = Process.Start(new ProcessStartInfo(chromeImage, Arguments(profile)) { UseShellExecute = false, WorkingDirectory = profile });
                if (chrome == null) { record.Append("premise=chrome-not-started\n"); return PremiseExit; }
                record.Append("chromePid=").Append(chrome.Id.ToString(CultureInfo.InvariantCulture)).Append('\n');
                record.Append("chromeStarted=").Append(Stamp(chrome.StartTime)).Append('\n');
                string endpoint = Endpoint(profile, chrome);
                if (endpoint == null) { record.Append("premise=endpoint-unread\n"); return PremiseExit; }
                record.Append("endpoint=").Append(endpoint).Append('\n');

                owned = new OwnedDriver(Playwright.CreateAsync().GetAwaiter().GetResult());
                driver = IdentifiedDriver(driverImage, record);
                if (driver == null) return PremiseExit;

                IBrowser browser = owned.Instance.Chromium.ConnectOverCDPAsync(endpoint).GetAwaiter().GetResult();
                IBrowserContext context = browser.NewContextAsync().GetAwaiter().GetResult();
                IPage page = context.NewPageAsync().GetAwaiter().GetResult();
                if (arm == RequestCostArm) return RequestCost(record, context, page, owned, chrome, driver);
                page.SetContentAsync("<html><body><p id='mega'>settlement</p></body></html>").GetAwaiter().GetResult();

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Await the exact browser console marker.
                //◇   Because:    It proves Chrome executed the request before stimulus. A pending public Evaluate has
                //◇               no timeout option. Keep the signal until callbacks can no longer reach it.
                admitted = new ManualResetEventSlim(false);
                ManualResetEventSlim signal = admitted;
                page.Console += (sender, message) => { if (message != null && message.Text == Marker) signal.Set(); };
                Task<string> request = page.EvaluateAsync<string>(Script(arm == HealthyArm));
                bool witness = admitted.Wait(AdmissionWaitMs);
                record.Append("admissionWitness=").Append(witness ? "true" : "false").Append('\n');
                if (!witness) { record.Append("premise=admission-not-witnessed\n"); return PremiseExit; }
                record.Append("statusAdmitted=").Append(request.Status.ToString()).Append('\n');

                if (arm == HealthyArm) return Healthy(record, request, owned, chrome, driver);
                if (arm == DriverLossArm) return DriverLoss(record, request, owned, chrome, driver);
                if (arm == RootLossArm) return RootLoss(record, request, owned, chrome, driver);
                return DisposeAlive(record, request, owned, chrome, driver);
            }
            finally
            {
                Release(chrome, driver, owned, record);
                if (admitted != null) admitted.Dispose();
                try { Directory.Delete(profile, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        //◆ Invariant:    Establish both peers alive and the request pending immediately before owner disposal. Root
        //◆               loss occurs only afterward as cleanup.
        private static int DisposeAlive(StringBuilder record, Task<string> request, OwnedDriver owned, Process chrome, Process driver)
        {
            bool rootAlive = !chrome.HasExited;
            bool driverAlive = !driver.HasExited;
            bool pending = !request.IsCompleted;
            record.Append("rootAliveBeforeDispose=").Append(rootAlive ? "true" : "false").Append('\n');
            record.Append("driverAliveBeforeDispose=").Append(driverAlive ? "true" : "false").Append('\n');
            record.Append("requestPendingBeforeDispose=").Append(pending ? "true" : "false").Append('\n');
            record.Append("statusBeforeDispose=").Append(request.Status.ToString()).Append('\n');
            if (!rootAlive) { record.Append("premise=browser-root-already-gone\n"); return PremiseExit; }
            if (!driverAlive) { record.Append("premise=driver-already-gone\n"); return PremiseExit; }
            if (!pending) { record.Append("premise=request-already-settled-before-dispose\n"); return PremiseExit; }
            owned.Dispose(record);
            record.Append("driverExitObserved=").Append(Exited(driver, record, "driver") ? "true" : "false").Append('\n');
            Settled(record, request);
            Kill(chrome, record, "chrome");
            return 0;
        }

        private static int RootLoss(StringBuilder record, Task<string> request, OwnedDriver owned, Process chrome, Process driver)
        {
            bool pending = !request.IsCompleted;
            record.Append("requestPendingBeforeRootLoss=").Append(pending ? "true" : "false").Append('\n');
            if (!pending) { record.Append("premise=request-already-settled-before-root-loss\n"); return PremiseExit; }
            Kill(chrome, record, "chrome");
            record.Append("statusAfterRootLoss=").Append(request.Status.ToString()).Append('\n');
            Settled(record, request);
            record.Append("settledBeforeDispose=").Append(request.IsCompleted ? "true" : "false").Append('\n');
            record.Append("driverAliveBeforeDispose=").Append(driver.HasExited ? "false" : "true").Append('\n');
            owned.Dispose(record);
            record.Append("driverExitObserved=").Append(Exited(driver, record, "driver") ? "true" : "false").Append('\n');
            return 0;
        }

        private static int DriverLoss(StringBuilder record, Task<string> request, OwnedDriver owned, Process chrome, Process driver)
        {
            Kill(driver, record, "driver");
            record.Append("driverExitObserved=").Append(Exited(driver, record, "driver") ? "true" : "false").Append('\n');
            record.Append("driverAliveBeforeDispose=false\n");
            Settled(record, request);
            owned.Dispose(record);
            Kill(chrome, record, "chrome");
            return 0;
        }

        private static int Healthy(StringBuilder record, Task<string> request, OwnedDriver owned, Process chrome, Process driver)
        {
            Settled(record, request);
            if (request.Status == TaskStatus.RanToCompletion) record.Append("value=").Append(request.Result ?? "null").Append('\n');
            record.Append("driverAliveBeforeDispose=").Append(driver.HasExited ? "false" : "true").Append('\n');
            owned.Dispose(record);
            record.Append("driverExitObserved=").Append(Exited(driver, record, "driver") ? "true" : "false").Append('\n');
            Kill(chrome, record, "chrome");
            return 0;
        }

        private static int RequestCost(StringBuilder record, IBrowserContext context, IPage page, OwnedDriver owned,
            Process chrome, Process driver)
        {
            int code = RequestSubscriptionCost.Observe(record, context, page, driver);
            if (code != 0) return code;
            owned.Dispose(record);
            record.Append("driverExitObserved=").Append(Exited(driver, record, "driver") ? "true" : "false").Append('\n');
            Kill(chrome, record, "chrome");
            return 0;
        }

        //◆ BoundInference:
        //◆   From:       Settlement reading
        //◆   Warrants:   The task's state and any observed exception within the arm's wait bound.
        //◆   LeavesOpen: Whether a task still pending at the bound later settles.
        private static void Settled(StringBuilder record, Task<string> request)
        {
            Stopwatch wall = Stopwatch.StartNew();
            while (!request.IsCompleted && wall.ElapsedMilliseconds < SettleWaitMs) Thread.Sleep(PollMs);
            wall.Stop();
            record.Append("completionBoundMs=").Append(SettleWaitMs.ToString(CultureInfo.InvariantCulture)).Append('\n');
            record.Append("settleWaitMs=").Append(wall.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture)).Append('\n');
            record.Append("statusFinal=").Append(request.Status.ToString()).Append('\n');
            record.Append("completed=").Append(request.IsCompleted ? "true" : "false").Append('\n');
            AggregateException failure = request.Exception;
            record.Append("faultType=").Append(Kind(failure == null ? null : failure.GetBaseException())).Append('\n');
        }

        //◆ Invariant:    Classify from resolved exception types only; internal SDK errors surface as the public
        //◆               PlaywrightException base.
        internal static string Kind(Exception failure)
        {
            if (failure == null) return "none";
            if (failure is ObjectDisposedException) return "disposed";
            if (failure is OperationCanceledException) return "cancelled";
            if (failure is TimeoutException) return "timeout";
            if (failure is PlaywrightException) return "playwright";
            if (failure is IOException) return "io";
            if (failure is InvalidOperationException) return "invalid-operation";
            return "other";
        }

        //◆ Precondition: Require one direct child with the exact staged node image, cli.js and driver argument. Retain
        //◆               its handle and compare WMI birth with held birth within WMI precision; a contradictory image
        //◆               rejects the premise. No PID/name fallback.
        private static Process IdentifiedDriver(string driverImage, StringBuilder record)
        {
            int own = Process.GetCurrentProcess().Id;
            string bundle = Path.Combine(AppContext.BaseDirectory, DriverBundleRelative);
            record.Append("driverBundle=").Append(bundle).Append('\n');
            if (!File.Exists(bundle)) { record.Append("premise=driver-bundle-absent\n"); return null; }
            var found = new List<int>();
            string birth = null;
            string query = "SELECT ProcessId, ParentProcessId, CreationDate, ExecutablePath, CommandLine FROM Win32_Process"
                + " WHERE ParentProcessId = " + own.ToString(CultureInfo.InvariantCulture);
            using (var searcher = new ManagementObjectSearcher(query))
            using (ManagementObjectCollection children = searcher.Get())
            {
                foreach (ManagementBaseObject child in children)
                {
                    using (child)
                    {
                        if (Convert.ToInt32(child["ParentProcessId"], CultureInfo.InvariantCulture) != own) continue;
                        string image = child["ExecutablePath"] as string;
                        string command = child["CommandLine"] as string;
                        if (!string.Equals(image, driverImage, StringComparison.OrdinalIgnoreCase)) continue;
                        if (!DrivesTheBundle(command, driverImage, bundle)) continue;
                        found.Add(Convert.ToInt32(child["ProcessId"], CultureInfo.InvariantCulture));
                        birth = child["CreationDate"] as string;
                        record.Append("driverCommandLine=").Append(OneLine(command)).Append('\n');
                    }
                }
            }
            record.Append("driverCandidates=").Append(found.Count.ToString(CultureInfo.InvariantCulture)).Append('\n');
            if (found.Count != 1 || birth == null) { record.Append("premise=driver-identity-unestablished\n"); return null; }
            Process driver = null;
            try
            {
                DateTime queried = ManagementDateTimeConverter.ToDateTime(birth);
                driver = Process.GetProcessById(found[0]);
                record.Append("driverPid=").Append(driver.Id.ToString(CultureInfo.InvariantCulture)).Append('\n');
                record.Append("driverHandleRetained=").Append(driver.Handle == IntPtr.Zero ? "false" : "true").Append('\n');
                DateTime held = driver.StartTime;
                record.Append("driverQueriedBirth=").Append(Stamp(queried)).Append('\n');
                record.Append("driverHeldBirth=").Append(Stamp(held)).Append('\n');
                long drift = Math.Abs((held - queried).Ticks);
                record.Append("driverBirthDriftTicks=").Append(drift.ToString(CultureInfo.InvariantCulture)).Append('\n');
                if (drift > WmiBirthToleranceTicks)
                {
                    record.Append("premise=driver-identity-reused\n");
                    driver.Dispose();
                    return null;
                }
                string module = MainModuleOf(driver, driverImage);
                record.Append("driverMainModule=").Append(module).Append('\n');
                if (module == "unexpected")
                {
                    record.Append("premise=driver-identity-unestablished\n");
                    driver.Dispose();
                    return null;
                }
                return driver;
            }
            catch (Exception failure)
            {
                record.Append("driverIdentityFault=").Append(Kind(failure)).Append('\n');
                record.Append("premise=driver-identity-unestablished\n");
                if (driver != null) driver.Dispose();
                return null;
            }
        }

        private static bool DrivesTheBundle(string command, string driverImage, string bundle)
        {
            if (command == null) return false;
            string[] argv = JobLaunch.Arguments(command);
            if (argv == null || argv.Length < 3) return false;
            if (!string.Equals(argv[0], driverImage, StringComparison.OrdinalIgnoreCase)) return false;
            for (int at = 1; at + 1 < argv.Length; at++)
                if (string.Equals(argv[at], bundle, StringComparison.OrdinalIgnoreCase) && argv[at + 1] == DriverVerb) return true;
            return false;
        }

        //◆ BoundInference:
        //◆   From:       Main module reading
        //◆   Warrants:   A conflicting image rejects the premise. An unavailable reading adds no image evidence.
        private static string MainModuleOf(Process driver, string driverImage)
        {
            try
            {
                string file = driver.MainModule == null ? null : driver.MainModule.FileName;
                if (file == null) return "unavailable";
                return string.Equals(file, driverImage, StringComparison.OrdinalIgnoreCase) ? "expected" : "unexpected";
            }
            catch (InvalidOperationException) { return "unavailable"; }
            catch (System.ComponentModel.Win32Exception) { return "unavailable"; }
            catch (NotSupportedException) { return "unavailable"; }
        }

        //◆ Invariant:    Revalidate birth through the retained handle before stopping. Exit requires that handle’s
        //◆               signal.
        private static void Kill(Process process, StringBuilder record, string which)
        {
            try
            {
                if (process.HasExited)
                {
                    record.Append(which).Append("Killed=already-exited\n");
                    return;
                }
                string born = Stamp(process.StartTime);
                process.Kill();
                bool exited = process.WaitForExit(ExitWaitMs);
                record.Append(which).Append("Killed=").Append(exited ? "exited" : "unconfirmed").Append('\n');
                record.Append(which).Append("KilledBirth=").Append(born).Append('\n');
            }
            catch (InvalidOperationException) { record.Append(which).Append("Killed=unestablished-no-associated-process\n"); }
            catch (System.ComponentModel.Win32Exception) { record.Append(which).Append("Killed=unestablished-refused\n"); }
        }

        private static bool Exited(Process process, StringBuilder record, string which)
        {
            try
            {
                if (process.WaitForExit(ExitWaitMs)) return true;
                record.Append(which).Append("ExitUnobserved=waited\n");
                return false;
            }
            catch (InvalidOperationException)
            {
                record.Append(which).Append("ExitUnestablished=no-associated-process\n");
                return false;
            }
            catch (System.ComponentModel.Win32Exception)
            {
                record.Append(which).Append("ExitUnestablished=refused\n");
                return false;
            }
        }

        //◆ Duty:
        //◆   Actor:      Child
        //◆   Do:         End and observe all owned live processes through retained handles on every path.
        private static void Release(Process chrome, Process driver, OwnedDriver owned, StringBuilder record)
        {
            if (owned != null && owned.Held)
            {
                record.Append("releaseDisposed=true\n");
                owned.Dispose(record);
            }
            if (driver != null)
            {
                Kill(driver, record, "releaseDriver");
                driver.Dispose();
            }
            if (chrome != null)
            {
                Kill(chrome, record, "releaseChrome");
                chrome.Dispose();
            }
        }

        private static string Script(bool resolves)
        {
            return resolves
                ? "() => { console.log('" + Marker + "'); return new Promise(resolve => resolve('settled-by-the-page')); }"
                : "() => { console.log('" + Marker + "'); return new Promise(() => {}); }";
        }

        private static string Arguments(string profile)
        {
            return "--user-data-dir=\"" + profile + "\" --remote-debugging-port=0 --headless=new --no-first-run"
                + " --no-default-browser-check --disable-extensions --disable-component-update about:blank";
        }

        //◆ Invariant:    Read only the child-owned profile’s endpoint, within bound and while its exact browser lives.
        private static string Endpoint(string profile, Process chrome)
        {
            string file = Path.Combine(profile, "DevToolsActivePort");
            Stopwatch wall = Stopwatch.StartNew();
            while (wall.ElapsedMilliseconds < EndpointWaitMs)
            {
                if (chrome.HasExited) return null;
                try
                {
                    if (File.Exists(file))
                    {
                        string[] lines = File.ReadAllLines(file);
                        int port;
                        if (lines.Length >= 2 && int.TryParse(lines[0].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out port)
                            && port > 0 && port < 65536 && lines[1].Trim().StartsWith("/devtools/browser/", StringComparison.Ordinal))
                            return "ws://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture) + lines[1].Trim();
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                Thread.Sleep(PollMs);
            }
            return null;
        }

        private static string Stamp(DateTime local)
        {
            return local.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture);
        }

        private static string OneLine(string text)
        {
            return (text ?? "").Replace('\n', ' ').Replace('\r', ' ');
        }

        //◆ Invariant:    Use one owned Job and TEMP per arm; retain its record and Job observation for the assertion.
        internal static SettlementRun Run(string arm)
        {
            string evidence = Path.Combine(Path.GetTempPath(), "mega-settlement-run-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(evidence);
            string record = Path.Combine(evidence, "record.txt");
            string command = "\"" + BoundEntry() + "\" " + arm + " \"" + record + "\"";
            JobLaunchResult job = JobLaunch.RunWithEnvironment(command, evidence, ChildEnvironment(evidence),
                Path.Combine(evidence, "stdout.txt"), Path.Combine(evidence, "stderr.txt"), ChildBudgetMs);
            SettlementRecord written = File.Exists(record) ? new SettlementRecord(File.ReadAllText(record)) : null;
            return new SettlementRun(job, written, evidence);
        }

        //◆ Invariant:    Inherit the full environment except for owned TEMP/TMP overrides and names the
        //◆               environment-block contract cannot encode.
        private static IDictionary<string, string> ChildEnvironment(string evidence)
        {
            var block = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables())
            {
                string name = entry.Key as string;
                string value = entry.Value as string;
                if (string.IsNullOrEmpty(name) || value == null) continue;
                if (name.IndexOf('=') >= 0 || name.IndexOf('\0') >= 0 || value.IndexOf('\0') >= 0) continue;
                block[name] = value;
            }
            block["TEMP"] = evidence;
            block["TMP"] = evidence;
            return block;
        }

        private static string BoundEntry()
        {
            string configuration = AppDomain.CurrentDomain.SetupInformation.ConfigurationFile;
            const string Suffix = ".exe.config";
            if (configuration == null || !configuration.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("no bound .exe configuration for this test assembly: " + configuration);
            string entry = configuration.Substring(0, configuration.Length - ".config".Length);
            if (!File.Exists(entry)) throw new InvalidOperationException("the bound test entry is missing: " + entry);
            return entry;
        }
    }
}
