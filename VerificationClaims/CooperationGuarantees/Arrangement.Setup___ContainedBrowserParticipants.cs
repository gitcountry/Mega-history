//◆ Scope: Owns real Browser/Processes/Host participants and exact held handles for native cooperation.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Xunit;

namespace Mega.Tests.CooperationGuarantees
{
    //◆ Precondition: Resolve the pinned local Chrome for Testing image beneath the browser root this assembly reads,
    //◆               and verify that resolved image by SHA-256 before composition.
    internal static class PinnedChromeImage
    {
        internal const string BrowserRootVariable = "PLAYWRIGHT_BROWSERS_PATH";
        internal static readonly string DefaultRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
            "ms-playwright");
        internal const string PinnedLeaf = @"chromium-1228\chrome-win64\chrome.exe";
        internal const string Sha256 = "b798f9e53a98d29eb7f36f8c409f905d3184780a04d2bcb56989067194784bd1";

        //◆ Duty:
        //◆   Actor:      This assembly's fixtures
        //◆   Do:         Take the pinned leaf beneath the given browser root, or beneath the default root when the
        //◆               environment sets none. An explicitly empty root is refused and never replaced by the default.
        internal static string ImageUnder(string root)
        {
            if (root != null && root.Length == 0)
                throw new InvalidOperationException(BrowserRootVariable
                    + " is explicitly set empty; refused, with no fallback to " + DefaultRoot);
            if (root == null && !Path.IsPathRooted(DefaultRoot))
                throw new InvalidOperationException("Browser cache unavailable; set PLAYWRIGHT_BROWSERS_PATH");
            return Path.GetFullPath(Path.Combine(root ?? DefaultRoot, PinnedLeaf));
        }

        //◆ Invariant:    One resolution per call, and the returned path is the path that was hashed, so a fixture
        //◆               composes the exact image this verified.
        internal static string VerifiedImageUnder(string root)
        {
            string image = ImageUnder(root);
            if (!File.Exists(image)) throw new InvalidOperationException("no pinned Chrome image at " + image);
            string actual = Sha256Of(image);
            if (actual != Sha256)
                throw new InvalidOperationException("the pinned Chrome image " + image + " has SHA-256 " + actual);
            return image;
        }

        internal static string VerifiedImage()
        {
            return VerifiedImageUnder(Environment.GetEnvironmentVariable(BrowserRootVariable));
        }

        internal static string Sha256Of(string file)
        {
            using (var sha = new SHA256Managed())
            using (FileStream image = File.OpenRead(file))
            {
                byte[] hash = sha.ComputeHash(image);
                var text = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) text.Append(b.ToString("x2"));
                return text.ToString();
            }
        }
    }

    //◆ Scope:
    //◆   Covers:     The real public Browser, Processes and Host roots.
    //◆   Excludes:   Durable Record issuance. The fixture supplies scripted authorization.
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Hold the exact root handle.
    //◇   Because:    It preserves the exited process object for observation without keeping the process alive.
    //◆ Duty:
    //◆   Actor:      The fixture
    //◆   Do:         Attempt every retirement and pin close. Retain the primary failure and unresolved cleanup.
    internal sealed class ContainedBrowserParticipants : IDisposable
    {
        internal static readonly TimeSpan Budget = TimeSpan.FromSeconds(60);
        internal static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(30);
        private const uint Synchronize = 0x00100000;
        private const uint QueryLimitedInformation = 0x00001000;
        private const uint Terminate = 0x00000001;
        private readonly object _gate = new object();
        private readonly List<IntPtr> _held = new List<IntPtr>();
        private readonly HashSet<IntPtr> _unestablishedCloses = new HashSet<IntPtr>();
        private RetireFramesRequest _frameRetirement;
        private long _commands;

        internal ContainedBrowserParticipants(RegisteredDriverHold driver = null)
        {
            string image = PinnedChromeImage.VerifiedImage();
            string id = "coop-" + Guid.NewGuid().ToString("N").Substring(0, 16);
            Binding = new ExecutionBinding(new StorageRoot("coop-root"), id, "activation-1");
            Scope = new OwnedScope("scope-" + id, OwnedScopeKind.Execution);
            Owned = OwnedProcessesBox.Create(new OwnedProcessesOptions(TimeProvider.System, null));
            Host = HostMachineBox.Create(new HostMachineOptions(TimeProvider.System, Guid.NewGuid()));
            Authorization = new IssuingAuthorization();
            Profiles = Path.Combine(Path.GetTempPath(), "mega-coop-profiles-" + id);
            Directory.CreateDirectory(Profiles);
            IOwnedProcessControl control = driver == null ? Owned.Control : driver.Bind(Owned.Control);
            Browser = BrowserSessionsBox.Create(new BrowserSessionsOptions(new BrowserLaunchTerms(image, Profiles, 800, 600), TimeProvider.System), control, Host, Authorization);
        }

        internal ExecutionBinding Binding { get; }
        internal OwnedScope Scope { get; }
        internal OwnedProcessesOffer Owned { get; }
        internal IHostObservation Host { get; }
        internal IssuingAuthorization Authorization { get; }
        internal BrowserSessionsOffer Browser { get; }
        internal string Profiles { get; }
        internal bool BrowserRetired { get; private set; }
        internal bool FramesRetired { get; private set; }
        internal FrameRetireAnswer FrameRetirement { get; private set; }
        internal bool AcquisitionsRetired { get; private set; }
        internal int HeldPins { get { lock (_gate) return _held.Count; } }

        //◆ Scope:        Injects a local teardown failure without replacing an owner.
        internal void Run(Action<ContainedBrowserParticipants> assertion, Action cleanupCheckpoint = null)
        {
            Exception primary = null;
            try { assertion(this); }
            catch (Exception failure) { primary = failure; throw; }
            finally
            {
                try { DisposeAfter(cleanupCheckpoint); }
                catch (Exception cleanup)
                {
                    if (primary != null)
                        throw new AggregateException("contained-browser assertion and cleanup failed", primary, cleanup);
                    throw;
                }
            }
        }

        internal MonotonicCut Cut(TimeSpan bound)
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), bound);
        }

        internal EffectAttempt Attempt(string attemptId)
        {
            long command = Interlocked.Increment(ref _commands);
            return new EffectAttempt(new CommandReference(Binding.ExecutionId, "adm-" + attemptId, command), attemptId, EffectReason.First, null);
        }

        internal void HoldRoot(ProcessRef root)
        {
            IntPtr handle = OpenProcess(Synchronize | QueryLimitedInformation | Terminate, false, root.Pid);
            if (handle == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error(), "the B1 root could not be opened by pid " + root.Pid);
            lock (_gate) _held.Add(handle);
            long creation, exit, kernel, user;
            if (!GetProcessTimes(handle, out creation, out exit, out kernel, out user) || DateTimeOffset.FromFileTime(creation) != root.StartTime)
            {
                throw new InvalidOperationException("pid " + root.Pid + " is not the B1 root started at " + root.StartTime.ToString("O"));
            }
        }

        //◆ Precondition: The case already holds this exact root. Termination is an external loss stimulus.
        internal uint TerminateHeldRoot(ProcessRef root)
        {
            lock (_gate)
            {
                foreach (IntPtr handle in _held)
                {
                    if (GetProcessId(handle) != root.Pid) continue;
                    long creation, exit, kernel, user;
                    if (!GetProcessTimes(handle, out creation, out exit, out kernel, out user)
                        || DateTimeOffset.FromFileTime(creation) != root.StartTime) continue;
                    if (!TerminateProcess(handle, 9)) throw new Win32Exception(Marshal.GetLastWin32Error());
                    if (WaitForSingleObject(handle, (uint)Watchdog.TotalMilliseconds) != 0)
                        throw new InvalidOperationException("the exact held root's exit was not observed");
                    uint code;
                    if (!GetExitCodeProcess(handle, out code)) throw new Win32Exception(Marshal.GetLastWin32Error());
                    return code;
                }
            }
            throw new InvalidOperationException("the requested root has no matching held PID and birth");
        }

        //◆ Duty:
        //◆   Actor:      The fixture
        //◆   Do:         Redrive RetireBrowser with a fresh short caller cut until the outer bound.
        internal BrowserRetireAnswer RetireUntilSettled()
        {
            DateTime deadline = DateTime.UtcNow + Watchdog;
            BrowserRetireAnswer answer;
            do
            {
                answer = Browser.Sessions.RetireBrowser(new RetireBrowserRequest(Binding, Scope, Cut(TimeSpan.FromSeconds(5))), CancellationToken.None);
            }
            while (answer != null && answer.Status != BrowserRetireStatus.Retired && DateTime.UtcNow < deadline);
            return answer;
        }

        //◆ BoundInference:
        //◆   From:       An Exited reading for the requested process.
        //◆   Warrants:   The host observed exit. The watchdog bounds retries between readings.
        //◆   LeavesOpen: Whether the last reading returned before the watchdog.
        internal bool ObservedExit(ProcessRef process)
        {
            DateTime deadline = DateTime.UtcNow + Watchdog;
            while (true)
            {
                if (ExitedAtFirstReading(process)) return true;
                if (DateTime.UtcNow >= deadline) return false;
                Thread.Sleep(50);
            }
        }

        //◆ BoundInference:
        //◆   From:       A single exact host observation.
        //◆   Warrants:   Only an Exited reading confirms exit.
        internal bool ExitedAtFirstReading(ProcessRef process)
        {
            ObserveProcessesResult observed = Host.ObserveProcesses(new ObserveProcessesRequest(ImmutableArray.Create(process), Cut(TimeSpan.FromSeconds(5))), CancellationToken.None);
            if (observed == null || observed.Status != ReadingStatus.Found || observed.Standings.IsDefault) return false;
            foreach (ProcessStanding standing in observed.Standings)
            {
                if (standing != null && standing.State == ProcessState.Exited) return true;
            }
            return false;
        }

        public void Dispose()
        {
            DisposeAfter(null);
        }

        private void DisposeAfter(Action cleanupCheckpoint)
        {
            var failures = new List<Exception>();
            if (cleanupCheckpoint != null) CleanupAttempt(failures, "local cleanup checkpoint", cleanupCheckpoint);
            if (!BrowserRetired) CleanupAttempt(failures, "browser retirement", () =>
            {
                BrowserRetireAnswer retired = RetireUntilSettled();
                if (retired == null || retired.Status != BrowserRetireStatus.Retired ||
                    retired.StillOwned.IsDefault || !retired.StillOwned.IsEmpty || retired.PageUsesActing != 0 ||
                    retired.OutstandingOperations != 0)
                    throw new InvalidOperationException(BrowserCleanupFacts(retired));
                BrowserRetired = true;
            });
            if (!FramesRetired) CleanupAttempt(failures, "frame retirement", () =>
            {
                if (_frameRetirement == null)
                {
                    ClockReading reading = Host.ReadClock();
                    if (reading == null || reading.Observed == null)
                        throw new InvalidOperationException("the frame cutoff was not observed");
                    _frameRetirement = new RetireFramesRequest(Binding, reading.Observed);
                }
                DateTime deadline = DateTime.UtcNow + Watchdog;
                FrameRetireAnswer retired;
                do
                {
                    retired = Browser.Frames.RetireFrames(_frameRetirement);
                    if (retired != null && retired.Status == FrameRetireStatus.Retired) break;
                    if (retired == null || retired.Status != FrameRetireStatus.Owed)
                        throw new InvalidOperationException(FrameCleanupFacts(retired));
                    Thread.Sleep(50);
                } while (DateTime.UtcNow < deadline);
                if (retired == null || retired.Status != FrameRetireStatus.Retired)
                    throw new InvalidOperationException(FrameCleanupFacts(retired));
                FrameRetirement = retired;
                FramesRetired = true;
            });
            if (!AcquisitionsRetired) CleanupAttempt(failures, "acquisition retirement", () =>
            {
                AcquisitionRetirementStatus retired = Owned.Retirement.Retire(Cut(Budget), CancellationToken.None);
                if (retired != AcquisitionRetirementStatus.Retired)
                    throw new InvalidOperationException("owned-process acquisition retirement answered " + retired);
                AcquisitionsRetired = true;
            });
            lock (_gate)
            {
                foreach (IntPtr handle in _held.ToArray()) CleanupAttempt(failures, "held process pin close", () =>
                {
                    if (_unestablishedCloses.Contains(handle))
                        throw new InvalidOperationException("an earlier held-pin close is unestablished");
                    if (!CloseHandle(handle))
                    {
                        int error = Marshal.GetLastWin32Error();
                        _unestablishedCloses.Add(handle);
                        throw new Win32Exception(error, "the held process pin close was not established");
                    }
                    _held.Remove(handle);
                });
            }
            if (failures.Count != 0) throw new AggregateException("contained-browser cleanup failed", failures);
        }

        private static void CleanupAttempt(List<Exception> failures, string stage, Action cleanup)
        {
            try { cleanup(); }
            catch (Exception failure) { failures.Add(new InvalidOperationException(stage, failure)); }
        }

        private static string BrowserCleanupFacts(BrowserRetireAnswer answer)
        {
            if (answer == null) return "browser retirement answer is unestablished";
            //◆ BoundInference:
            //◆   From:       The first unmet prerequisite and last recorded fault, when disclosed.
            //◆   Warrants:   They locate the current blocked duty and the last recorded failure separately.
            var facts = new StringBuilder("browser retirement answered ").Append(answer.Status)
                .Append("; firstUnmet=").Append(answer.CurrentPrerequisite == null ? "unestablished" : answer.CurrentPrerequisite.FirstUnmet.ToString())
                .Append("; lastFault=").Append(answer.LastFault == null ? "none" : answer.LastFault.Step.ToString() + "/" + answer.LastFault.Category.ToString())
                .Append("; pageUsesActing=").Append(answer.PageUsesActing)
                .Append("; outstandingOperations=").Append(answer.OutstandingOperations).Append("; stillOwned=");
            if (answer.StillOwned.IsDefault) facts.Append("unestablished");
            else
            {
                facts.Append(answer.StillOwned.Length).Append('[');
                foreach (ProcessRef member in answer.StillOwned)
                {
                    if (member == null) facts.Append("unestablished;");
                    else facts.Append(member.Pid).Append('@').Append(member.StartTime.ToString("O")).Append(';');
                }
                facts.Append(']');
            }
            //◆ BoundInference:
            //◆   From:       Provider is the first unmet prerequisite.
            //◆   Warrants:   The SDK driver duty is still owed.
            //◆   LeavesOpen: The exact provider branch, which requires the provider's internal disclosure.
            if (answer.CurrentPrerequisite != null && answer.CurrentPrerequisite.FirstUnmet == BrowserRetirementPrerequisite.Provider)
                facts.Append("; providerPrerequisite=the SDK driver duty (setup, SDK objects, callbacks, disposal,")
                    .Append(" and the exact registered driver's exit by its own released pin or by a relayed Retired")
                    .Append(" for its scope); the branch is in the provider's own driver disclosure, which is internal")
                    .Append(" to its unit and readable only from the ChromeProviderUnitTest driver cases");
            return facts.ToString();
        }

        private static string FrameCleanupFacts(FrameRetireAnswer answer)
        {
            return answer == null ? "frame retirement answer is unestablished" :
                "frame retirement answered " + answer.Status + "; owedStage=" + answer.Owed +
                "; delivered=" + answer.Delivered + "; discarded=" + answer.Discarded;
        }

        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint access, bool inheritHandle, int processId);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetProcessTimes(IntPtr process, out long creation, out long exit, out long kernel, out long user);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern uint GetProcessId(IntPtr handle);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool TerminateProcess(IntPtr handle, uint code);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetExitCodeProcess(IntPtr handle, out uint code);
    }

    //◆ Precondition: Keep real Chrome provider startup sequential within one testhost because its SDK mutates
    //◆               process-global environment.
    [CollectionDefinition("Mega real Chrome provider")]
    public sealed class RealChromeProviderCollection
    {
    }
}
