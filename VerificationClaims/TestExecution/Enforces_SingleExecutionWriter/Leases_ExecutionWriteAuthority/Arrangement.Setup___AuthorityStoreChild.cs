// ◆ Real-effects arrangement: this assembly's own compiled entry holds one execution's exclusion through the actual
//   AuthorityStore in a child process inside the Controls_TestProcesses owned Job; no runtime discovery or script.
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority
{
    // [Constraint] Child protocol over files in a control directory the case owns, each appearing whole (written
    //   beside, then renamed): the child takes, publishes "held <pid> <creation filetime>" (or "refused <status>") to
    //   the ready file, waits for the release order, releases through the store, publishes "released <status>", waits
    //   for the exit order and exits. Each wait is bounded by a 60 s watchdog that releases and exits Abandoned.
    public static class AuthorityStoreChildSetup
    {
        public const int Released = 0;
        public const int Usage = 2;
        public const int Refused = 3;
        public const int ReleaseFailed = 4;
        public const int Abandoned = 5;
        public const int Faulted = 6;
        public const int AbruptExit = 77;
        public const string ActivationId = "child-activation";

        private static readonly TimeSpan Bound = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan OrderWait = TimeSpan.FromSeconds(60);

        private static int Main(string[] args)
        {
            try
            {
                if (args.Length == 4 && args[0] == "hold") return Hold(args[1], args[2], args[3]);
                if (args.Length == 4 && args[0] == "advance") return Advance(args[1], args[2], args[3]);
                if (args.Length == 2 && args[0] == "idle") return Idle(args[1]);
                return Usage;
            }
            catch (Exception failure)
            {
                Console.Error.WriteLine(failure);
                return Faulted;
            }
        }

        // [Constraint] Nothing here releases before the release order; an abrupt end is the case's external kill.
        public static int Hold(string root, string execution, string control)
        {
            TimeProvider clock = TimeProvider.System;
            var storage = new StorageRoot(root);
            var binding = new ExecutionBinding(storage, execution, ActivationId);
            var store = new AuthorityStore(storage, clock);
            ExclusionStatus taken = store.TakeExclusion(binding, new MonotonicCut(clock.GetTimestamp(), Bound), CancellationToken.None).Status;
            if (taken != ExclusionStatus.Held)
            {
                Publish(ReadyFile(control), "refused " + taken);
                return Refused;
            }
            long created, exited, kernel, user;
            if (!GetProcessTimes(GetCurrentProcess(), out created, out exited, out kernel, out user)) return Faulted;
            Publish(ReadyFile(control), "held " + Process.GetCurrentProcess().Id + " " + created);
            bool ordered = AwaitFile(ReleaseOrder(control));
            ExclusionStatus released = store.ReleaseExclusion(binding, new MonotonicCut(clock.GetTimestamp(), Bound), CancellationToken.None).Status;
            Publish(ReleasedFile(control), "released " + released);
            if (!ordered || !AwaitFile(ExitOrder(control))) return Abandoned;
            return released == ExclusionStatus.Released ? Released : ReleaseFailed;
        }

        // [Constraint] Touches no store: publishes "idle" and waits for the exit order, holding whatever handles it
        //   inherited until it exits.
        public static int Idle(string control)
        {
            Publish(ReadyFile(control), "idle");
            return AwaitFile(ExitOrder(control)) ? Released : Abandoned;
        }

        // [Constraint] xUnit supplies this assembly's generated config in its own AppDomain. Use that bound output, not
        //   a shadow-copy image.
        internal static string BoundEntry()
        {
            string configuration = AppDomain.CurrentDomain.SetupInformation.ConfigurationFile;
            const string Suffix = ".exe.config";
            if (configuration == null || !configuration.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("no bound .exe configuration for this test assembly: " + configuration);
            string entry = configuration.Substring(0, configuration.Length - ".config".Length);
            if (!File.Exists(entry)) throw new InvalidOperationException("the bound test entry is missing: " + entry);
            return entry;
        }

        internal static string Quote(string argument)
        {
            if (argument.IndexOf('"') >= 0 || argument.EndsWith("\\", StringComparison.Ordinal)) throw new ArgumentException("argument cannot be quoted safely: " + argument);
            return "\"" + argument + "\"";
        }

        // [Constraint] Takes the exclusion, then advances the epoch by one in a tight loop (fence "child-<epoch>"),
        //   publishing "advanced <epoch>" once AdvanceReport advances committed; it never stops on its own before the
        //   watchdog, so the case's external kill lands at an arbitrary point of a read, write or rename.
        public static int Advance(string root, string execution, string control)
        {
            TimeProvider clock = TimeProvider.System;
            var storage = new StorageRoot(root);
            var binding = new ExecutionBinding(storage, execution, ActivationId);
            var store = new AuthorityStore(storage, clock);
            if (store.TakeExclusion(binding, new MonotonicCut(clock.GetTimestamp(), Bound), CancellationToken.None).Status != ExclusionStatus.Held)
            {
                Publish(ReadyFile(control), "refused");
                return Refused;
            }
            long created, exited, kernel, user;
            if (!GetProcessTimes(GetCurrentProcess(), out created, out exited, out kernel, out user)) return Faulted;
            Publish(ReadyFile(control), "held " + Process.GetCurrentProcess().Id + " " + created);
            Stopwatch watchdog = Stopwatch.StartNew();
            for (long committed = 0; watchdog.Elapsed < OrderWait; )
            {
                EpochRead read = store.ReadEpoch(binding, new MonotonicCut(clock.GetTimestamp(), Bound), CancellationToken.None);
                if (read.Status != EpochReadStatus.Found && read.Status != EpochReadStatus.Absent) throw new InvalidOperationException("epoch read answered " + read.Status);
                long next = read.Status == EpochReadStatus.Found ? read.Epoch + 1 : 1;
                EpochWriteStatus written = store.WriteEpoch(binding, next, "child-" + next, next - 1, new MonotonicCut(clock.GetTimestamp(), Bound), CancellationToken.None).Status;
                if (written != EpochWriteStatus.Committed) throw new InvalidOperationException("epoch write answered " + written);
                committed++;
                if (committed == AdvanceReport) Publish(AdvancedFile(control), "advanced " + next);
            }
            store.ReleaseExclusion(binding, new MonotonicCut(clock.GetTimestamp(), Bound), CancellationToken.None);
            return Abandoned;
        }

        public const int AdvanceReport = 50;

        internal static string AdvancedFile(string control) { return Path.Combine(control, "advanced.txt"); }
        internal static string ReadyFile(string control) { return Path.Combine(control, "ready.txt"); }
        internal static string ReleaseOrder(string control) { return Path.Combine(control, "release.order"); }
        internal static string ReleasedFile(string control) { return Path.Combine(control, "released.txt"); }
        internal static string ExitOrder(string control) { return Path.Combine(control, "exit.order"); }

        // [Workaround] A scanner can hold a just-renamed control file for a moment, so a read shares everything and
        //   retries a sharing failure for at most 1 s before failing.
        internal static string ReadControl(string path)
        {
            IOException last = null;
            for (int attempt = 0; attempt < 200; attempt++)
            {
                try
                {
                    using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var reader = new StreamReader(stream))
                        return reader.ReadToEnd();
                }
                catch (FileNotFoundException)
                {
                    throw;
                }
                catch (IOException failure)
                {
                    last = failure;
                    Thread.Sleep(5);
                }
            }
            throw new IOException("the control file stayed unreadable: " + path, last);
        }

        internal static void Publish(string path, string content)
        {
            string beside = path + ".tmp";
            File.WriteAllText(beside, content);
            File.Move(beside, path);
        }

        private static bool AwaitFile(string path)
        {
            Stopwatch waited = Stopwatch.StartNew();
            while (waited.Elapsed < OrderWait)
            {
                if (File.Exists(path)) return true;
                Thread.Sleep(5);
            }
            return false;
        }

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetProcessTimes(IntPtr process, out long created, out long exited, out long kernel, out long user);
    }

    // [Constraint] Runs one child through JobLaunch on a dedicated thread so the case can act while the child holds;
    //   JobLaunch's own bound and kill-on-close Job contain the child whatever the case does.
    internal sealed class AuthorityChildRunSetup : IDisposable
    {
        private const int ChildBoundMilliseconds = 90000;
        private const uint ProcessTerminate = 0x0001;
        private const uint Synchronize = 0x00100000;
        private const uint ProcessQueryLimitedInformation = 0x1000;
        private static readonly TimeSpan ReadyWait = TimeSpan.FromSeconds(30);
        private readonly string _control;
        private readonly bool _advance;
        private readonly Thread _launcher;
        private JobLaunchResult _result;
        private Exception _failure;
        private bool _completed;
        private int _pid;
        private long _created;

        // [Constraint] Use the original bound test output. WinExe gives this file-only child no console-helper
        //   lifetime.
        internal AuthorityChildRunSetup(string root, string execution, string control, bool advance = false)
        {
            string entry = AuthorityStoreChildSetup.BoundEntry();
            _control = control;
            _advance = advance;
            string command = AuthorityStoreChildSetup.Quote(entry) + (advance ? " advance " : " hold ") + AuthorityStoreChildSetup.Quote(root) + " " + AuthorityStoreChildSetup.Quote(execution) + " " + AuthorityStoreChildSetup.Quote(control);
            string stdout = Path.Combine(control, "child.stdout.txt");
            string stderr = Path.Combine(control, "child.stderr.txt");
            _launcher = new Thread(() =>
            {
                try { _result = JobLaunch.Run(command, control, stdout, stderr, ChildBoundMilliseconds, IntPtr.Zero); }
                catch (Exception failure) { _failure = failure; }
            });
            _launcher.IsBackground = true;
            _launcher.Start();
        }

        // [Constraint] True only once the child published "held" with its identity; false if it refused, ended first or
        //   never got ready.
        internal bool WaitReady()
        {
            string ready = AuthorityStoreChildSetup.ReadyFile(_control);
            Stopwatch waited = Stopwatch.StartNew();
            while (waited.Elapsed < ReadyWait)
            {
                if (File.Exists(ready))
                {
                    string[] parts = AuthorityStoreChildSetup.ReadControl(ready).Split(' ');
                    if (parts.Length != 3 || parts[0] != "held") return false;
                    _pid = int.Parse(parts[1]);
                    _created = long.Parse(parts[2]);
                    return true;
                }
                if (!_launcher.IsAlive) return false;
                Thread.Sleep(5);
            }
            return false;
        }

        // [Constraint] The epoch an advancing child reported after AdvanceReport committed advances, or -1.
        internal long WaitAdvanced()
        {
            string advanced = AuthorityStoreChildSetup.AdvancedFile(_control);
            Stopwatch waited = Stopwatch.StartNew();
            while (waited.Elapsed < ReadyWait)
            {
                if (File.Exists(advanced)) return long.Parse(AuthorityStoreChildSetup.ReadControl(advanced).Split(' ')[1]);
                if (!_launcher.IsAlive) return -1;
                Thread.Sleep(5);
            }
            return -1;
        }

        // [Constraint] Orders the child's own release and returns the store's answer the child published, or null.
        internal string RequestRelease()
        {
            AuthorityStoreChildSetup.Publish(AuthorityStoreChildSetup.ReleaseOrder(_control), "release");
            string released = AuthorityStoreChildSetup.ReleasedFile(_control);
            Stopwatch waited = Stopwatch.StartNew();
            while (waited.Elapsed < ReadyWait)
            {
                if (File.Exists(released)) return AuthorityStoreChildSetup.ReadControl(released);
                if (!_launcher.IsAlive) return null;
                Thread.Sleep(5);
            }
            return null;
        }

        internal bool ReleaseStarted { get { return File.Exists(AuthorityStoreChildSetup.ReleaseOrder(_control)) || File.Exists(AuthorityStoreChildSetup.ReleasedFile(_control)); } }

        // [Constraint] The exact child (its pid and creation time) is still running now.
        internal bool ChildAlive()
        {
            IntPtr process = OpenChild(Synchronize | ProcessQueryLimitedInformation);
            try { return WaitForSingleObject(process, 0) == 0x102; }
            finally { CloseHandle(process); }
        }

        // [Constraint] JobLaunch keeps the child's output files open for writing until it returns, so they are read
        //   with shared access.
        internal string Diagnostics()
        {
            return "ready=" + Shared(AuthorityStoreChildSetup.ReadyFile(_control)) + " stderr=" + Shared(Path.Combine(_control, "child.stderr.txt")) + " result=" + (_result == null ? "pending" : _result.Describe());
        }

        // [Constraint] One-child arrangement: the facility's normal completion of exactly one process; anything else is
        //   preserved and fails. `crash` kills the exact child from outside while it still holds (no managed code of
        //   the child runs again); otherwise the child is ordered to exit after its own release.
        internal JobLaunchResult Complete(bool crash)
        {
            if (crash) Kill();
            else Order();
            Join();
            if (!_result.NormalCompletion || !_result.SingleProcess) throw new InvalidOperationException("the owned child did not complete normally as one process: " + _result.Describe());
            return _result;
        }

        // [Constraint] Orders a release and an exit if the case did not (an advancing child, which obeys no order, is
        //   killed), then requires the launcher to have returned with its cleanup confirmed.
        public void Dispose()
        {
            if (_completed) return;
            if (_advance && _pid != 0 && _launcher.IsAlive) Kill();
            else Order();
            Join();
            if (!_result.CleanupConfirmed) throw new InvalidOperationException("the owned child's cleanup was not confirmed: " + _result.Describe());
        }

        private void Order()
        {
            if (!File.Exists(AuthorityStoreChildSetup.ReleaseOrder(_control))) AuthorityStoreChildSetup.Publish(AuthorityStoreChildSetup.ReleaseOrder(_control), "release");
            if (!File.Exists(AuthorityStoreChildSetup.ExitOrder(_control))) AuthorityStoreChildSetup.Publish(AuthorityStoreChildSetup.ExitOrder(_control), "exit");
        }

        private void Kill()
        {
            IntPtr process = OpenChild(ProcessTerminate | Synchronize | ProcessQueryLimitedInformation);
            try
            {
                if (!TerminateProcess(process, AuthorityStoreChildSetup.AbruptExit)) throw new InvalidOperationException("the child could not be terminated (error " + Marshal.GetLastWin32Error() + ")");
            }
            finally { CloseHandle(process); }
        }

        // [Constraint] Opens the published pid only while the launcher still holds the child's handle (so the pid
        //   cannot have been reused), and only if its creation time equals the one the child published.
        private IntPtr OpenChild(uint access)
        {
            if (_pid == 0 || !_launcher.IsAlive) throw new InvalidOperationException("the child's identity is not established or its launcher has returned");
            IntPtr process = OpenProcess(access, false, _pid);
            if (process == IntPtr.Zero) throw new InvalidOperationException("the child could not be opened (error " + Marshal.GetLastWin32Error() + ")");
            long created, exited, kernel, user;
            if (!GetProcessTimes(process, out created, out exited, out kernel, out user) || created != _created)
            {
                CloseHandle(process);
                throw new InvalidOperationException("pid " + _pid + " is not the child that published its identity");
            }
            return process;
        }

        private void Join()
        {
            if (!_launcher.Join(ChildBoundMilliseconds + 30000)) throw new InvalidOperationException("the owned child's launcher did not return within its bound");
            _completed = true;
            if (_failure != null) throw new InvalidOperationException("the owned child could not be launched", _failure);
        }

        private static string Shared(string path)
        {
            if (!File.Exists(path)) return "absent";
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream))
                return reader.ReadToEnd();
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetProcessTimes(IntPtr process, out long created, out long exited, out long kernel, out long user);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool TerminateProcess(IntPtr process, uint exitCode);

        [DllImport("kernel32.dll")]
        private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);
    }
}
