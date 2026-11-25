//◆ Scope: Run owned provider-observation arms and calibrate their child-Job completion.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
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
        private static readonly string DefaultRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
            "ms-playwright");
        internal const string ChromeSha256 = "b798f9e53a98d29eb7f36f8c409f905d3184780a04d2bcb56989067194784bd1";
        internal const string DriverImageRelative = @".playwright\node\win32_x64\node.exe";

        internal static string ChromeImage()
        {
            string root = Environment.GetEnvironmentVariable("PLAYWRIGHT_BROWSERS_PATH");
            if (root != null && root.Length == 0) throw new InvalidOperationException("PLAYWRIGHT_BROWSERS_PATH is set but empty");
            if (root == null && !Path.IsPathRooted(DefaultRoot))
                throw new InvalidOperationException("Browser cache unavailable; set PLAYWRIGHT_BROWSERS_PATH");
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

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Retain failed inputs; after its assertions and confirmed Job cleanup remove the owned root.
        internal void Check(Action body)
        {
            body();
            if (Job == null || !Job.NormalCompletion || Job.ForcedCleanup || !Job.CleanupConfirmed
                || Job.LiveMembers != 0)
                throw new InvalidOperationException("settlement cleanup unconfirmed; retained at " + EvidenceRoot);
            Directory.Delete(EvidenceRoot, true);
        }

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
    //◆               forced cleanup fails. Each arm reads its own Job down to itself before it reports.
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
        internal const string RequestSubscriptionArm = "page-request-subscription";
        internal const string JoinRefusalArm = "settlement-join-refusal";

        //◆ Invariant:    The member mode is this same entry held as one ordinary member of its arm's Job. It starts no
        //◆               browser and no driver and ends on the release its arm writes.
        internal const string JobMemberArm = "settlement-job-member";

        //◆ Invariant:    An arm that could not establish its own Job down to itself answers this, never success, so a
        //◆               lingering member is reported by its creator instead of found by the outer Job.
        internal const int LingeringMemberExit = 5;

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
        private const int MemberUnreleasedExit = 6;
        private const int JobObjectBasicProcessIdList = 3;
        private const int MoreData = 234;
        private const int ChildBudgetMs = 180000;
        private const int EndpointWaitMs = 40000;
        private const int AdmissionWaitMs = 30000;
        private const int ExitWaitMs = 30000;
        private const int SettleWaitMs = 10000;
        private const int PollMs = 25;

        //◆ Invariant:    Record each unmet premise and return its own failed exit. It is not an SDK observation.
        //◆ Duty:
        //◆   Actor:      Child
        //◆   Do:         Join its own Job before reporting: an arm reports success only once this process is the one
        //◆               member left. An arm that already failed keeps its own code, and the join's facts are
        //◆               recorded beside it either way, so a primary failure and a cleanup failure stay distinct.
        private static int Main(string[] args)
        {
            if (args.Length != 2) return UsageExit;
            string arm = args[0];
            if (arm == JobMemberArm) return HoldUntilReleased(args[1]);
            if (arm != DisposeAliveArm && arm != RootLossArm && arm != DriverLossArm && arm != HealthyArm
                && arm != RequestSubscriptionArm && arm != JoinRefusalArm && !ContextResponseRouting.IsArm(arm)) return UsageExit;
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
            int joined = JoinOwnJob(record, "job", ExitWaitMs);
            if (code == 0) code = joined;
            try { File.WriteAllText(args[1], record.ToString()); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return code;
        }

        //◆ Duty:
        //◆   Actor:      The held member
        //◆   Do:         Be one ordinary member of its arm's own Job and end on that arm's release, waiting at most
        //◆               the child budget that already bounds this entry. That self-bound starts when this member
        //◆               does, so it establishes a finite life, not that this member ends before its arm: outliving
        //◆               a failed arm is contained by the owning Job, which is where that fact belongs.
        private static int HoldUntilReleased(string release)
        {
            Stopwatch wall = Stopwatch.StartNew();
            while (!File.Exists(release) && wall.ElapsedMilliseconds < ChildBudgetMs) Thread.Sleep(PollMs);
            return File.Exists(release) ? 0 : MemberUnreleasedExit;
        }

        private static int Observe(string arm, StringBuilder record)
        {
            record.Append("arm=").Append(arm).Append('\n');
            if (arm == JoinRefusalArm) return JoinRefusal(record);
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
                chrome = Process.Start(new ProcessStartInfo(chromeImage, Arguments(profile, arm)) { UseShellExecute = false, WorkingDirectory = profile });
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
                if (ContextResponseRouting.IsArm(arm)) return Routing(arm, record, owned, browser, chrome, driver);
                IBrowserContext context = browser.NewContextAsync().GetAwaiter().GetResult();
                IPage page = context.NewPageAsync().GetAwaiter().GetResult();
                if (arm == RequestSubscriptionArm) return RequestSubscription(record, page, owned, chrome, driver);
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

        private static int Routing(string arm, StringBuilder record, OwnedDriver owned, IBrowser browser,
            Process chrome, Process driver)
        {
            ContextResponseRouting.Observe(arm, record, owned.Instance, browser);
            owned.Dispose(record);
            record.Append("driverExitObserved=").Append(Exited(driver, record, "driver") ? "true" : "false").Append('\n');
            Kill(chrome, record, "chrome");
            return 0;
        }

        private static int RequestSubscription(StringBuilder record, IPage page, OwnedDriver owned, Process chrome,
            Process driver)
        {
            int code = PageRequestSubscription.Observe(record, page);
            if (code != 0) return code;
            owned.Dispose(record);
            record.Append("driverExitObserved=").Append(Exited(driver, record, "driver") ? "true" : "false").Append('\n');
            Kill(chrome, record, "chrome");
            return 0;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold one real member of this child's own Job, with no browser and no driver.
        //◇   Because:    The duty under test is the join, not the provider: one started member is enough to show that
        //◇               a listed member forbids this arm's success, and leaving Chrome out keeps the control cheap.
        //◇               The member is this same bound entry in its member mode, so this arm owns and joins it.
        //◆ BoundInference:
        //◆   From:       That member's own pid listed beside this process in the Job read, then its observed exit and
        //◆               code after this arm wrote its release.
        //◆   Warrants:   A member of this child's own Job is named and refuses the arm's success, and the arm's own
        //◆               release ends it, so the later join reads the list down to this process alone.
        //◆   LeavesOpen: A member still listed after the whole cleanup bound, which no case here arranges.
        private static int JoinRefusal(StringBuilder record)
        {
            string release = Path.Combine(Path.GetTempPath(), "mega-settlement-member-" + Guid.NewGuid().ToString("N"));
            using (Process member = Process.Start(new ProcessStartInfo(BoundEntry(), JobMemberArm + " \"" + release + "\"")
                { UseShellExecute = false, CreateNoWindow = true }))
            {
                if (member == null) { record.Append("premise=member-not-started\n"); return PremiseExit; }
                try
                {
                    record.Append("memberPid=").Append(member.Id.ToString(CultureInfo.InvariantCulture)).Append('\n');
                    if (member.HasExited) { record.Append("premise=member-already-exited\n"); return PremiseExit; }
                    record.Append("memberAlive=true\n");
                    return JoinOwnJob(record, "heldJob", 0);
                }
                finally
                {
                    EndMember(member, release, record);
                }
            }
        }

        //◆ Duty:
        //◆   Actor:      The arm that started the member
        //◆   Do:         Write that member's release and observe its exit through the handle this arm holds, on every
        //◆               path after a non-null start, a failed premise or an escaping setup fault included. Record a
        //◆               refusal rather than throwing, so this cleanup never replaces the arm's primary failure.
        private static void EndMember(Process member, string release, StringBuilder record)
        {
            try
            {
                File.WriteAllText(release, "release");
                bool exited = member.WaitForExit(ExitWaitMs);
                record.Append("memberExitObserved=").Append(exited ? "true" : "false").Append('\n');
                record.Append("memberExitCode=").Append(exited
                    ? member.ExitCode.ToString(CultureInfo.InvariantCulture) : "unestablished").Append('\n');
            }
            catch (IOException failure) { record.Append("memberCleanupRefused=").Append(Kind(failure)).Append('\n'); }
            catch (UnauthorizedAccessException failure) { record.Append("memberCleanupRefused=").Append(Kind(failure)).Append('\n'); }
            catch (InvalidOperationException failure) { record.Append("memberCleanupRefused=").Append(Kind(failure)).Append('\n'); }
            catch (System.ComponentModel.Win32Exception failure) { record.Append("memberCleanupRefused=").Append(Kind(failure)).Append('\n'); }
        }

        //◆ Duty:
        //◆   Actor:      Child
        //◆   Do:         Establish that this process is the only member of its own dedicated Job, within the bound the
        //◆               caller passes from this file's existing cleanup wait. Self-only requires a complete read
        //◆               that lists this process and no other. Other members answer the lingering code by their
        //◆               listed pids; a read that is refused, incomplete, or does not list this process is
        //◆               unestablished and answers the same, never success. This reads only: nothing is terminated.
        //◇ CiteReliedOnFact:
        //◇   Source:     Windows JobObjectBasicProcessIdList.
        //◇   Fact:       A null Job handle names the innermost Job of the calling process, so this reaches the arm's
        //◇               own Job and never an enclosing one.
        private static int JoinOwnJob(StringBuilder record, string which, int boundMs)
        {
            int own = Process.GetCurrentProcess().Id;
            Stopwatch wall = Stopwatch.StartNew();
            for (;;)
            {
                int[] members;
                try { members = OwnJobMemberIds(); }
                catch (InvalidOperationException failure) { return Unestablished(record, which, OneLine(failure.Message)); }
                if (Array.IndexOf(members, own) < 0)
                    return Unestablished(record, which, "a complete list of "
                        + members.Length.ToString(CultureInfo.InvariantCulture) + " did not include this process "
                        + own.ToString(CultureInfo.InvariantCulture));
                string others = OthersInOwnJob(members, own);
                if (others == null)
                {
                    record.Append(which).Append("Members=").Append(members.Length.ToString(CultureInfo.InvariantCulture)).Append('\n');
                    record.Append(which).Append("Join=self-only\n");
                    return 0;
                }
                if (wall.ElapsedMilliseconds >= boundMs)
                {
                    record.Append(which).Append("Members=").Append(members.Length.ToString(CultureInfo.InvariantCulture)).Append('\n');
                    record.Append(which).Append("Join=others-remain\n");
                    record.Append(which).Append("Others=").Append(others).Append('\n');
                    return LingeringMemberExit;
                }
                Thread.Sleep(PollMs);
            }
        }

        private static int Unestablished(StringBuilder record, string which, string why)
        {
            record.Append(which).Append("Join=unestablished\n");
            record.Append(which).Append("JoinError=").Append(why).Append('\n');
            return LingeringMemberExit;
        }

        //◆ Invariant:    Null when the list holds this process alone. Otherwise every other member's pid exactly as
        //◆               the Job listed it; the join decides on those authoritative ids and reads no process.
        private static string OthersInOwnJob(int[] members, int own)
        {
            var others = new List<string>();
            foreach (int pid in members)
                if (pid != own) others.Add(pid.ToString(CultureInfo.InvariantCulture));
            return others.Count == 0 ? null : string.Join(",", others.ToArray());
        }

        //◆ Invariant:    The complete pid list of this process's own Job from one successful native read. A buffer
        //◆               reported too small is grown and read again, at most eight times, and a failed read's buffer
        //◆               is never interpreted. Any other native failure, a read still incomplete after those
        //◆               attempts, and a list that keeps growing leave the membership unestablished, never empty.
        private static int[] OwnJobMemberIds()
        {
            int capacity = 64;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                int size = 8 + IntPtr.Size * capacity;
                IntPtr buffer = Marshal.AllocHGlobal(size);
                try
                {
                    if (!QueryInformationJobObject(IntPtr.Zero, JobObjectBasicProcessIdList, buffer, (uint)size, IntPtr.Zero))
                    {
                        int error = Marshal.GetLastWin32Error();
                        if (error != MoreData)
                            throw new InvalidOperationException("this child's own Job member list could not be read: error "
                                + error.ToString(CultureInfo.InvariantCulture));
                        capacity = capacity * 4;
                        continue;
                    }
                    int assigned = Marshal.ReadInt32(buffer, 0), listed = Marshal.ReadInt32(buffer, 4);
                    if (listed < assigned)
                    {
                        capacity = assigned + 64;
                        continue;
                    }
                    var ids = new int[listed];
                    for (int at = 0; at < listed; at++) ids[at] = (int)Marshal.ReadIntPtr(buffer, 8 + at * IntPtr.Size).ToInt64();
                    return ids;
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }
            throw new InvalidOperationException("this child's own Job member list was never read complete in eight attempts");
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool QueryInformationJobObject(IntPtr job, int infoClass, IntPtr info, uint length, IntPtr returned);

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
        //◆   Do:         End and observe the SDK object and the two roots this arm retained, through those handles,
        //◆               on every path. These roots are all it holds; whether their own descendants are gone is
        //◆               established afterwards by the Job join, not claimed here.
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

        private static string Arguments(string profile, string arm)
        {
            return "--user-data-dir=\"" + profile + "\" --remote-debugging-port=0 --headless=new --no-first-run"
                + " --no-default-browser-check --disable-extensions --disable-component-update"
                + ContextResponseRouting.BrowserArguments(arm) + " about:blank";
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
