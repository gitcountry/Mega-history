//◆ Runs one settlement arm in a child that owns a real pinned Chrome, the cached SDK driver and one request.
//◆ Best-known arts: cross-process provider probe; owned containment; exact process identity.
//◇ Minimal sufficiency: the public SDK's own Task is observed in a child whose Job proves its tree is gone.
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
    //◆ This control's own proof profile, declared here rather than taken from another arrangement: the exact
    //◆  pinned browser image, its hash, and the staged driver image this assembly's own output carries. Nothing
    //◆  product-owned is imported, and the product's own driver startup witness is deliberately not used.
    //◆ PLAYWRIGHT_BROWSERS_PATH is honoured only when the run explicitly sets it, as the local route does; an
    //◆  explicitly empty value is refused rather than replaced by the default root.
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

    //◆ What one arm observed, written by the child as its own record and read back by the assertion. Every
    //◆  field is an observation that child actually made; an absent line stays null and is never read as a fact.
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

    //◆ One arm's whole result: the contained child's own Job observation and the record it wrote.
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

    //◆ The one owner of this child's SDK instance: the arm disposes it at its own exact moment and nothing
    //◆  disposes it twice, so a second disposal never appears in the record as a fault that did not happen.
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

    //◆ The child entry and its parent-side launch. The child owns every live thing it creates: it launches the
    //◆  pinned Chrome itself, connects the cached SDK over that browser's own loopback endpoint, keeps one public
    //◆  page request outstanding, performs the arm's loss and disposal, and ends. The outer Job the launcher owns
    //◆  contains the child, the SDK driver and the whole Chrome tree, so the deciding observation - never a
    //◆  process sweep - is what says that tree is gone; a forced cleanup is a failure here and never a pass.
    //◇ Running each arm in its own child also means a request the SDK never settles cannot outlive the arm: it
    //◇ dies with that process, so no test host is ever left holding an inert task.
    internal static class DriverSettlementChild
    {
        //◆ the subject: this owner disposes its own driver while BOTH peers are still alive and one request is
        //◆  still outstanding. It replaces the earlier own-dispose arm, which killed the browser root first and
        //◆  therefore could never reach its own premise: the request had already faulted by then.
        internal const string DisposeAliveArm = "settlement-dispose-alive";
        //◆ that earlier arrangement, kept as the positive control of the settlement it actually observed.
        internal const string RootLossArm = "settlement-root-loss";
        internal const string DriverLossArm = "settlement-driver-loss";
        internal const string HealthyArm = "settlement-healthy";

        private const string Marker = "mega-settlement-admitted";
        //◆ the driver bundle and the verb this exact cached SDK stages and declares in its own bundle, so the
        //◆  argument vector is matched against the SDK's own words rather than an assumed shape.
        private const string DriverBundleRelative = @".playwright\package\cli.js";
        private const string DriverVerb = "run-driver";
        //◆ one microsecond: the documented resolution of a WMI datetime, which is the coarser of the two
        //◆  births being compared. Not the held handle's own 100 ns tick, which this control cannot require.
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

        //◆ the arm runs here, in its own process, and the record is written whatever happened. A premise the
        //◆  child could not establish ends it with its own exit code and the record names which one, so an unmet
        //◆  premise can never be read as an observation of the SDK.
        private static int Main(string[] args)
        {
            if (args.Length != 2) return UsageExit;
            string arm = args[0];
            if (arm != DisposeAliveArm && arm != RootLossArm && arm != DriverLossArm && arm != HealthyArm) return UsageExit;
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
                page.SetContentAsync("<html><body><p id='mega'>settlement</p></body></html>").GetAwaiter().GetResult();

                //◆ the admission witness is the browser's own console event for this exact text, so the
                //◆  request is established as EXECUTED by Chrome rather than merely created here. The request is
                //◆  the public page evaluate; the declared SDK offers no options or timeout overload for it, so
                //◆  nothing shortens it and a never-resolving promise keeps it outstanding by construction.
                //◇ The signal outlives this block and is released only once no further callback can reach it,
                //◇ which is after the driver is gone; releasing it earlier would set a disposed event in the SDK's
                //◇ own delivery.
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

        //◆ the subject: this owner disposes its own driver while BOTH its peers are still alive and one of its
        //◆  requests is still outstanding, which is the lifetime the caller contract is about. All three facts are
        //◆  recorded positively immediately before the call, and any one of them missing refuses the premise
        //◆  rather than producing an observation of something else.
        //◆ The browser root is killed only AFTER those observations, through the handle this child retained,
        //◆  and purely as cleanup: this arm never uses a root loss as its stimulus.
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

        //◆ the positive control for the settlement this arrangement actually observed: the same outstanding
        //◆  request, then the browser ROOT is lost and the request is expected to settle BEFORE this owner has
        //◆  disposed anything. That ordering is recorded as its own fact, not inferred from the record's order.
        //◆ It distinguishes the route and is no evidence about the identity of any other pending-task failure.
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

        //◆ the route control: the driver's transport closes while this owner has disposed nothing, which is a
        //◆  different path through the SDK and must never be read as the arm above.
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

        //◆ the healthy control: the same admitted request resolves by itself, so a request that never settles
        //◆  in another arm cannot be an artefact of this arrangement.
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

        //◆ the task's own reported state after this arm's own bounded wait, read and never awaited: a request
        //◆  the SDK does not settle must not block this child, and its final state is the observation. The
        //◆  exception is read here as well, so a faulted task is observed rather than left unobserved.
        //◆ The bound is this control's own and is recorded with the answer: an unsettled task at the end of it
        //◆  is "not settled within that bound", never "never settles".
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

        //◆ a fixed category for a record line, from resolved types only: this control never reads a type name
        //◆  at runtime, and no category here decides an arm's outcome. An internal SDK exception arrives as its
        //◆  public PlaywrightException base, which is what "playwright" names.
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

        //◆ the SDK driver this child's own SDK call started, identified positively and never guessed. Exactly
        //◆  one candidate must satisfy every clause: it is a DIRECT child of THIS process (the parent identifier
        //◆  is read back and compared, not only asked for in the query); its image is exactly this assembly's own
        //◆  staged node payload; and its argument vector carries this assembly's own staged cli.js immediately
        //◆  followed by the driver verb, split by the standard Windows split rather than searched as text.
        //◆ The handle is then opened and RETAINED before anything is required of it, and the birth the query
        //◆  reported is compared with the birth that held handle reports. That comparison is what bounds identifier
        //◆  reuse between the query and the open; without it the pid could belong to another process by then.
        //◇ The query's birth is a WMI datetime, whose documented resolution is microseconds, so the two are
        //◇ required to agree within one microsecond rather than to the handle's own 100 ns tick.
        //◆ Anything short of all of that - no candidate, several, an unreadable birth, a parent that is not
        //◆  this process, or a main module that contradicts the expected image - refuses the premise before any
        //◆  kill. There is no weaker fallback: no image-name search, no global snapshot difference, no adoption.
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

        //◆ the argument vector, split the standard Windows way by the shared launcher facility: the staged
        //◆  node image as written, then this assembly's own staged cli.js immediately followed by the driver verb
        //◆  the cached bundle itself declares. Position, never a substring of raw text.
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

        //◆ an additional pin when the platform gives one: the held process's own main module. Unavailable is
        //◆  recorded as such and refuses nothing; a module that is not the expected image refuses the premise.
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

        //◆ terminates exactly the retained identity, after re-reading its own birth through that same handle,
        //◆  and records only what it positively observed: exited means this handle's own exit was seen.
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

        //◆ a POSITIVE exit witness or nothing: only this handle's own observed exit answers true. A handle
        //◆  that cannot be waited on - invalid, disposed, never associated - establishes nothing at all and is
        //◆  recorded as unestablished, never read as an exit.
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

        //◆ this child's own cleanup, run whatever the arm did: anything of its own still alive is ended
        //◆  through its retained handle and recorded, so the outer Job never has to force it.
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

        //◆ the never-resolving or resolving public request, with the admission marker Chrome itself logs.
        private static string Script(bool resolves)
        {
            return resolves
                ? "() => { console.log('" + Marker + "'); return new Promise(resolve => resolve('settled-by-the-page')); }"
                : "() => { console.log('" + Marker + "'); return new Promise(() => {}); }";
        }

        //◆ this control's own browser command line: a fresh profile, a loopback port the browser chooses and
        //◆  publishes in that profile, headless and no first-run work. It is this arrangement's own launch and
        //◆  carries no claim about the product's.
        private static string Arguments(string profile)
        {
            return "--user-data-dir=\"" + profile + "\" --remote-debugging-port=0 --headless=new --no-first-run"
                + " --no-default-browser-check --disable-extensions --disable-component-update about:blank";
        }

        //◆ the browser's own published endpoint, read only from the profile this child created, bounded, and
        //◆  abandoned at once if that browser exits first.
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

        //◆ the parent side: one fresh child per arm inside the launcher's own Job, with its own evidence root
        //◆  as that child's whole TEMP, and the child's record read back. The Job's own deciding observation is
        //◆  what the assertion reads for containment; this method asserts nothing and retains the evidence.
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

        //◆ this run's COMPLETE inherited environment, with this arm's own TEMP and TMP replacing the
        //◆  launcher's and nothing else changed: whatever the route gave this process - PATH, DOTNET_ROOT, every
        //◆  PLAYWRIGHT_ variable - reaches the child unchanged. No allowlist and no environment policy here.
        //◇ A name the facility's own block contract cannot carry (empty, or holding '=' or NUL, as Windows's
        //◇ hidden per-drive entries do) is left out rather than refusing the launch; nothing else is filtered.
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

        //◆ this assembly's own executable, found through the bound .exe configuration of this run, as the
        //◆  existing child arrangements find theirs.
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
