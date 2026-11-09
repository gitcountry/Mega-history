//◆ Scope: Runs the actual encoder exclusion in an owned compiled child process.
//◆ Best-known arts: cross-process exclusion probe; process containment.
//◇ Minimal sufficiency: no runtime discovery or external script.
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity
{
    //◆ Invariant:    The child and case exchange whole files by writing beside and renaming. The child publishes held
    //◆               with pid and creation filetime or refused with status. It waits for release, publishes released,
    //◆               then waits for exit. Either wait can end Abandoned after the 60 s watchdog, with process exit
    //◆               ending any hold.
    internal static class ExclusionChildSetup
    {
        public const int Released = 0;
        public const int Usage = 2;
        public const int Refused = 3;
        public const int Abandoned = 5;
        public const int Faulted = 6;
        public const int AbruptExit = 77;

        private static readonly TimeSpan Bound = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan OrderWait = TimeSpan.FromSeconds(60);

        private static int Main(string[] args)
        {
            try
            {
                if (args.Length == 4 && args[0] == "hold") return Hold(args[1], args[2], args[3]);
                if (args.Length == 2 && args[0] == "idle") return Idle(args[1]);
                return Usage;
            }
            catch (Exception failure)
            {
                Console.Error.WriteLine(failure);
                return Faulted;
            }
        }

        //◆ Invariant:    The child releases after the case's order. The abrupt-exit case kills the child externally
        //◆               while it still holds.
        private static int Hold(string directory, string scope, string control)
        {
            TimeProvider clock = TimeProvider.System;
            var exclusion = new EncoderExclusion(directory, clock);
            ExclusionAnswer held = exclusion.TryAcquire(scope, new MonotonicCut(clock.GetTimestamp(), Bound), CancellationToken.None);
            if (held.Status != ExclusionStatus.Held)
            {
                Publish(ReadyFile(control), "refused " + held.Status);
                return Refused;
            }
            long created, exited, kernel, user;
            if (!GetProcessTimes(GetCurrentProcess(), out created, out exited, out kernel, out user)) return Faulted;
            Publish(ReadyFile(control), "held " + Process.GetCurrentProcess().Id + " " + created);
            bool ordered = AwaitFile(ReleaseOrder(control));
            exclusion.Release(held);
            Publish(ReleasedFile(control), "released");
            if (!ordered || !AwaitFile(ExitOrder(control))) return Abandoned;
            return Released;
        }

        //◆ Scope:
        //◆   Covers:     Publish idle and keep inherited handles until ordered to exit.
        //◆   Excludes:   Acquiring an exclusion hold in this child.
        private static int Idle(string control)
        {
            Publish(ReadyFile(control), "idle");
            return AwaitFile(ExitOrder(control)) ? Released : Abandoned;
        }

        //◆ Precondition: Use xUnit's original bound assembly and generated AppDomain config rather than the shadow-copy
        //◆               image.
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

        internal static string ReadyFile(string control) { return Path.Combine(control, "ready.txt"); }
        internal static string ReleaseOrder(string control) { return Path.Combine(control, "release.order"); }
        internal static string ReleasedFile(string control) { return Path.Combine(control, "released.txt"); }
        internal static string ExitOrder(string control) { return Path.Combine(control, "exit.order"); }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Share the control-file read and retry sharing failure for up to one second.
        //◇   Because:    A scanner can briefly hold a newly renamed control file.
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

    //◆ Invariant:    One JobLaunch child runs on a dedicated launcher thread. The launch bound and the kill-on-close
    //◆               Job contain it while the case acts.
    internal sealed class ExclusionChildRunSetup : IDisposable
    {
        private const int ChildBoundMilliseconds = 90000;
        private const uint ProcessTerminate = 0x0001;
        private const uint Synchronize = 0x00100000;
        private const uint ProcessQueryLimitedInformation = 0x1000;
        private static readonly TimeSpan ReadyWait = TimeSpan.FromSeconds(30);
        private readonly string _control;
        private readonly Thread _launcher;
        private JobLaunchResult _result;
        private Exception _failure;
        private bool _completed;
        private int _pid;
        private long _created;

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Launch the original bound WinExe.
        //◇   Because:    A file-only child needs no console-helper lifetime.
        internal ExclusionChildRunSetup(string directory, string scope, string control)
        {
            string entry = ExclusionChildSetup.BoundEntry();
            _control = control;
            string command = ExclusionChildSetup.Quote(entry) + " hold " + ExclusionChildSetup.Quote(directory) + " " + ExclusionChildSetup.Quote(scope) + " " + ExclusionChildSetup.Quote(control);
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

        //◆ BoundInference:
        //◆   From:       A true acquisition observation.
        //◆   Warrants:   The child published held with its exact identity. Refusal, early exit or missing readiness
        //◆               gives false.
        internal bool WaitReady()
        {
            string ready = ExclusionChildSetup.ReadyFile(_control);
            Stopwatch waited = Stopwatch.StartNew();
            while (waited.Elapsed < ReadyWait)
            {
                if (File.Exists(ready))
                {
                    string[] parts = ExclusionChildSetup.ReadControl(ready).Split(' ');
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

        //◆ BoundInference:
        //◆   From:       A successful release order.
        //◆   Warrants:   The child published released after its own release.
        internal bool RequestRelease()
        {
            ExclusionChildSetup.Publish(ExclusionChildSetup.ReleaseOrder(_control), "release");
            string released = ExclusionChildSetup.ReleasedFile(_control);
            Stopwatch waited = Stopwatch.StartNew();
            while (waited.Elapsed < ReadyWait)
            {
                if (File.Exists(released)) return true;
                if (!_launcher.IsAlive) return false;
                Thread.Sleep(5);
            }
            return false;
        }

        //◆ BoundInference:
        //◆   From:       The live check succeeds.
        //◆   Warrants:   The child with the published pid and creation time is still running.
        internal bool ChildAlive()
        {
            IntPtr process = OpenChild(Synchronize | ProcessQueryLimitedInformation);
            try { return WaitForSingleObject(process, 0) == 0x102; }
            finally { CloseHandle(process); }
        }

        internal string Diagnostics()
        {
            return "ready=" + Shared(ExclusionChildSetup.ReadyFile(_control)) + " stderr=" + Shared(Path.Combine(_control, "child.stderr.txt")) + " result=" + (_result == null ? "pending" : _result.Describe());
        }

        //◆ Duty:
        //◆   Actor:      The case arrangement.
        //◆   Do:         Require the facility's normal completion of one process. For a crash, kill the exact
        //◆               still-holding child externally so no child release code runs. Otherwise order exit after
        //◆               release.
        internal JobLaunchResult Complete(bool crash)
        {
            if (crash) Kill();
            else Order();
            Join();
            if (!_result.NormalCompletion || !_result.SingleProcess) throw new InvalidOperationException("the owned child did not complete normally as one process: " + _result.Describe());
            return _result;
        }

        //◆ Duty:
        //◆   Actor:      The case arrangement.
        //◆   Do:         Order release and exit if still owed and require confirmed launcher cleanup.
        public void Dispose()
        {
            if (_completed) return;
            Order();
            Join();
            if (!_result.CleanupConfirmed) throw new InvalidOperationException("the owned child's cleanup was not confirmed: " + _result.Describe());
        }

        private void Order()
        {
            if (!File.Exists(ExclusionChildSetup.ReleaseOrder(_control))) ExclusionChildSetup.Publish(ExclusionChildSetup.ReleaseOrder(_control), "release");
            if (!File.Exists(ExclusionChildSetup.ExitOrder(_control))) ExclusionChildSetup.Publish(ExclusionChildSetup.ExitOrder(_control), "exit");
        }

        private void Kill()
        {
            IntPtr process = OpenChild(ProcessTerminate | Synchronize | ProcessQueryLimitedInformation);
            try
            {
                if (!TerminateProcess(process, ExclusionChildSetup.AbruptExit)) throw new InvalidOperationException("the child could not be terminated (error " + Marshal.GetLastWin32Error() + ")");
            }
            finally { CloseHandle(process); }
        }

        //◆ Precondition:
        //◆   Requires:   The launcher still holds the child's process handle and the opened pid's creation time matches
        //◆               the published identity.
        //◆   By:         The case arrangement.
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
