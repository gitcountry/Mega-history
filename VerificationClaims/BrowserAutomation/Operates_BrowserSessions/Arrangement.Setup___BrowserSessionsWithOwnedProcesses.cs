// ◆ The real BrowserSessions box composed over the real B1 box (Controls_OwnedProcesses) and the real host
//   observation, for the caller-owned Pair: one execution binding, owned scope and pinned Chrome per arrangement;
//   native-slot runs only.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions
{
    // [Constraint] the one local proof image Root pinned: Chrome for Testing 149.0.7827.55 at this path, verified by
    //   its SHA-256 before every arrangement; never a system Chrome, a substitute or a download.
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

    // [Constraint] composes, through public roots only: OwnedProcessesBox (the real B1 control and its box
    //   retirement), HostMachineBox (the real exit observation and clock, a fresh clock context) and BrowserSessionsBox
    //   over them, with IssuingAuthorization in place of the record (not a principal of this Pair). Profiles go under
    //   this run's TEMP. The image hash is checked before anything is composed. Dispose re-drives RetireBrowser until
    //   Retired or the watchdog, then retires frames and B1's acquisitions; it never throws, so a case's own failure
    //   stays the reported one, and the case asserts retirement itself where it claims it.
    internal sealed class BrowserSessionsWithOwnedProcesses : IDisposable
    {
        internal static readonly TimeSpan Budget = TimeSpan.FromSeconds(60);
        internal static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(30);
        private long _commands;

        internal BrowserSessionsWithOwnedProcesses()
        {
            string actual = PinnedChromeImage.Actual();
            if (actual != PinnedChromeImage.Sha256) throw new InvalidOperationException("the pinned Chrome image's SHA-256 is " + actual);
            string id = "pair-" + Guid.NewGuid().ToString("N").Substring(0, 16);
            Binding = new ExecutionBinding(new StorageRoot("pair-root"), id, "activation-1");
            Scope = new OwnedScope("scope-" + id, OwnedScopeKind.Execution);
            Owned = OwnedProcessesBox.Create(new OwnedProcessesOptions(TimeProvider.System, null));
            Host = HostMachineBox.Create(new HostMachineOptions(TimeProvider.System, Guid.NewGuid()));
            Authorization = new IssuingAuthorization();
            string profiles = Path.Combine(Path.GetTempPath(), "mega-pair-profiles");
            Directory.CreateDirectory(profiles);
            Browser = BrowserSessionsBox.Create(new BrowserSessionsOptions(new BrowserLaunchTerms(PinnedChromeImage.Image, profiles, 800, 600), TimeProvider.System), Owned.Control, Host, Authorization);
        }

        internal ExecutionBinding Binding { get; }
        internal OwnedScope Scope { get; }
        internal OwnedProcessesOffer Owned { get; }
        internal IHostObservation Host { get; }
        internal IssuingAuthorization Authorization { get; }
        internal BrowserSessionsOffer Browser { get; }

        internal MonotonicCut Cut(TimeSpan bound)
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), bound);
        }

        internal EffectAttempt Attempt(string attemptId)
        {
            long command = Interlocked.Increment(ref _commands);
            return new EffectAttempt(new WriterGrant(Binding, "pair-holder", 1, "pair-fence", GrantPurpose.Live), new CommandReference(Binding.ExecutionId, "adm-" + attemptId, command), attemptId, EffectReason.First, null);
        }

        // [Constraint] re-drives RetireBrowser, each call under its own short cut, as the execution lifecycle does,
        //   until it answers Retired or the watchdog passes; the last answer either way.
        internal BrowserRetireAnswer RetireUntilSettled()
        {
            DateTime deadline = DateTime.UtcNow + Watchdog;
            BrowserRetireAnswer answer;
            do
            {
                answer = Browser.Sessions.RetireBrowser(new RetireBrowserRequest(Binding, Scope, Cut(TimeSpan.FromSeconds(5))), CancellationToken.None);
            }
            while (answer.Status != BrowserRetireStatus.Retired && DateTime.UtcNow < deadline);
            return answer;
        }

        // [Constraint] the real host observation of one exact process, re-read until it reports Exited or the
        //   watchdog passes; true only for an observed exit.
        internal bool ObservedExit(ProcessRef process)
        {
            DateTime deadline = DateTime.UtcNow + Watchdog;
            while (true)
            {
                ObserveProcessesResult observed = Host.ObserveProcesses(new ObserveProcessesRequest(ImmutableArray.Create(process), Cut(TimeSpan.FromSeconds(5))), CancellationToken.None);
                if (observed != null && observed.Status == ReadingStatus.Found && !observed.Standings.IsDefault)
                {
                    foreach (ProcessStanding standing in observed.Standings)
                    {
                        if (standing != null && standing.State == ProcessState.Exited) return true;
                    }
                }
                if (DateTime.UtcNow >= deadline) return false;
                Thread.Sleep(50);
            }
        }

        public void Dispose()
        {
            try
            {
                RetireUntilSettled();
                ClockReading reading = Host.ReadClock();
                Browser.Frames.RetireFrames(new RetireFramesRequest(Binding, reading == null ? null : reading.Observed));
                Owned.Retirement.Retire(Cut(Budget), CancellationToken.None);
            }
            catch (Exception)
            {
            }
        }
    }
}
