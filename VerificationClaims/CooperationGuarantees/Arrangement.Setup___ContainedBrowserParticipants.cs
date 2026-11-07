//◆ Owns real Browser/Processes/Host participants and exact held handles for native cooperation.
//◆ Best-known arts: public-root composition; birth-checked resource ownership.
//◇ Minimal sufficiency: Scripted issuance avoids unrelated durable Record setup.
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
    //◆ the one pinned local proof image: Chrome for Testing 149.0.7827.55 at this path, verified by its
    //◆  SHA-256 before every arrangement; never a system Chrome, a substitute or a download.
    internal static class PinnedChromeImage
    {
        internal const string Image = @"C:\MegaTools\ms-playwright\chromium-1228\chrome-win64\chrome.exe";
        internal const string Sha256 = "b798f9e53a98d29eb7f36f8c409f905d3184780a04d2bcb56989067194784bd1";

        internal static string Actual()
        {
            using (var sha = new SHA256Managed())
            using (FileStream image = File.OpenRead(Image))
            {
                byte[] hash = sha.ComputeHash(image);
                var text = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) text.Append(b.ToString("x2"));
                return text.ToString();
            }
        }
    }

    //◆ Public Browser/Processes/Host roots are real; Record issuance alone is scripted.
    //◆ HoldRoot validates birth on its own exact handle; failed open/identity is an arrangement failure.
    //◇ The pin keeps an exited process object observable, never keeps the process alive.
    //◆ Attempt every owner retirement/pin close, preserving primary failure and unresolved cleanup.
    internal sealed class ContainedBrowserParticipants : IDisposable
    {
        internal static readonly TimeSpan Budget = TimeSpan.FromSeconds(60);
        internal static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(30);
        private const uint Synchronize = 0x00100000;
        private const uint QueryLimitedInformation = 0x00001000;
        private readonly object _gate = new object();
        private readonly List<IntPtr> _held = new List<IntPtr>();
        private readonly HashSet<IntPtr> _unestablishedCloses = new HashSet<IntPtr>();
        private RetireFramesRequest _frameRetirement;
        private long _commands;

        internal ContainedBrowserParticipants()
        {
            string actual = PinnedChromeImage.Actual();
            if (actual != PinnedChromeImage.Sha256) throw new InvalidOperationException("the pinned Chrome image's SHA-256 is " + actual);
            string id = "coop-" + Guid.NewGuid().ToString("N").Substring(0, 16);
            Binding = new ExecutionBinding(new StorageRoot("coop-root"), id, "activation-1");
            Scope = new OwnedScope("scope-" + id, OwnedScopeKind.Execution);
            Owned = OwnedProcessesBox.Create(new OwnedProcessesOptions(TimeProvider.System, null));
            Host = HostMachineBox.Create(new HostMachineOptions(TimeProvider.System, Guid.NewGuid()));
            Authorization = new IssuingAuthorization();
            Profiles = Path.Combine(Path.GetTempPath(), "mega-coop-profiles-" + id);
            Directory.CreateDirectory(Profiles);
            Browser = BrowserSessionsBox.Create(new BrowserSessionsOptions(new BrowserLaunchTerms(PinnedChromeImage.Image, Profiles, 800, 600), TimeProvider.System), Owned.Control, Host, Authorization);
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
        internal bool AcquisitionsRetired { get; private set; }
        internal int HeldPins { get { lock (_gate) return _held.Count; } }

        //◆ the local cleanup checkpoint exercises a teardown failure without replacing an owner.
        //◆  Every actual retirement and held pin is still attempted afterward.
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
            IntPtr handle = OpenProcess(Synchronize | QueryLimitedInformation, false, root.Pid);
            if (handle == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error(), "the B1 root could not be opened by pid " + root.Pid);
            lock (_gate) _held.Add(handle);
            long creation, exit, kernel, user;
            if (!GetProcessTimes(handle, out creation, out exit, out kernel, out user) || DateTimeOffset.FromFileTime(creation) != root.StartTime)
            {
                throw new InvalidOperationException("pid " + root.Pid + " is not the B1 root started at " + root.StartTime.ToString("O"));
            }
        }

        //◆ re-drives RetireBrowser, each call under its own short cut, as the execution lifecycle does,
        //◆  until it answers Retired or the watchdog passes; the last answer either way.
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

        //◆ the real host observation of one exact process, re-read until it reports Exited or the
        //◆  watchdog passes; true only for an observed exit (Unknown is never taken as one).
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

        //◆ one real host observation of one exact process, with no re-read: true only when that reading
        //◆  reports it Exited.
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
            //◆ the first unmet prerequisite and the last recorded fault are what name the cause: counts
            //◆  that are all zero say only that those particular completions were not the obstacle, so without
            //◆  the owner's own readiness answer a receipt cannot tell which one actually blocked it.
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
            //◆ the Provider prerequisite is the one that carries the SDK driver's duty, and the provider's
            //◆  own driver disclosure is the only thing that names which branch of it was unmet. That disclosure
            //◆  is internal to the browser unit and this composition holds no provider reference, so a receipt
            //◆  from here can name the prerequisite but never read the branch; it says so rather than leaving a
            //◆  reader to guess, and names the Unit course that does read it. No handshake secret is involved:
            //◆  the provider's disclosure carries the adopted identity and its release, never the adoption secret.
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
    }

    //◆ Names an in-host xUnit test collection; real Chrome providers mutate process-global SDK startup ENV.
    //◇ No fixture: nothing shared, only sequential ordering within this one testhost.
    [CollectionDefinition("Mega real Chrome provider")]
    public sealed class RealChromeProviderCollection
    {
    }
}
