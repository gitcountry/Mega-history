// ◆ Real-OS arrangement: one Windows PowerShell child inside the Controls_TestProcesses owned Job that reports its own
//   identity, waits for the case's stop order and exits with a chosen code; the case holds a handle to it.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    // [Constraint] child protocol over files in a control directory this case owns. With a workload the child first
    //   commits 256 MiB it never touches (private bytes, not working set), writes a 64 MiB file and reads 3 MiB of it
    //   (distinct transfer byte counts in few operations). Then it writes "<pid> <creation filetime utc>" beside the
    //   ready file and renames it into place, waits (at most 60 s) for the stop file and exits with ExitCode. The
    //   case's own handle keeps the exited process object, so its exit stays observable; the owned Job retires the
    //   child if the case fails. Every wait is bounded by a real-time watchdog.
    internal sealed class ExactChildProcess : IDisposable
    {
        private const string Script =
            "param($control, $code, $work, $malformed)\r\n" +
            "if ($work -eq 1) { $global:held = [Runtime.InteropServices.Marshal]::AllocHGlobal(256MB); $f = Join-Path $control 'io.bin'; [IO.File]::WriteAllBytes($f, (New-Object byte[] (64MB))); $s = [IO.File]::OpenRead($f); $b = New-Object byte[] (3MB); $r = 0; while ($r -lt $b.Length) { $n = $s.Read($b, $r, $b.Length - $r); if ($n -le 0) { break }; $r += $n }; $s.Close() }\r\n" +
            "$p = [Diagnostics.Process]::GetCurrentProcess()\r\n" +
            "$stamp = if ($malformed -eq 1) { 'not-a-filetime' } else { $p.StartTime.ToUniversalTime().ToFileTimeUtc() }\r\n" +
            "[IO.File]::WriteAllText((Join-Path $control 'ready.tmp'), \"$($p.Id) $stamp\")\r\n" +
            "Move-Item (Join-Path $control 'ready.tmp') (Join-Path $control 'ready')\r\n" +
            "$w = [Diagnostics.Stopwatch]::StartNew()\r\n" +
            "while (-not (Test-Path (Join-Path $control 'stop')) -and $w.Elapsed.TotalSeconds -lt 60) { Start-Sleep -Milliseconds 20 }\r\n" +
            "exit [int]$code\r\n";
        private const uint DaclSecurityInformation = 4;
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(60);
        private readonly string _control;
        private readonly Thread _launcher;
        private JobLaunchResult _result;
        private Exception _failure;
        private Process _held;
        private int _reportedPid;

        // [Constraint] malformedReadiness makes the child report an unparsable creation time, so setup fails after the
        //   child started. Any setup failure (directory, script, launch or readiness) is rethrown after the arrangement
        //   released what it acquired, each step tried on its own: the stop order and the launcher join only for a
        //   started launcher, then the held process and the directory. The failure records the child's PID, whether
        //   it started and whether the owned Job confirmed cleanup with no live member; cleanup problems are recorded
        //   on it and never replace it.
        internal ExactChildProcess(int exitCode, bool workload = false, bool malformedReadiness = false)
        {
            _control = Path.Combine(Path.GetTempPath(), "h1-child-" + Guid.NewGuid().ToString("N"));
            bool started = false;
            try
            {
                Directory.CreateDirectory(_control);
                string script = Path.Combine(_control, "child.ps1");
                File.WriteAllText(script, Script);
                string command = "powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + script + "\" \"" + _control + "\" " + exitCode + (workload ? " 1" : " 0") + (malformedReadiness ? " 1" : " 0");
                string stdout = Path.Combine(_control, "stdout.txt"), stderr = Path.Combine(_control, "stderr.txt");
                _launcher = new Thread(() =>
                {
                    try { _result = JobLaunch.Run(command, _control, stdout, stderr, 90000, IntPtr.Zero); }
                    catch (Exception failure) { _failure = failure; }
                });
                _launcher.IsBackground = true;
                _launcher.Start();
                started = true;
                Reference = WaitReady();
            }
            catch (Exception setup)
            {
                ReleaseAfterFailedSetup(setup, started);
                throw;
            }
        }

        // [Constraint] the child's exact identity as it reported it (PID and creation time), confirmed against the
        //   process this case opened; null when it never got ready.
        internal ProcessRef Reference { get; }

        // [Constraint] .NET's private-bytes reading of the held child, an independent oracle for the subject's value.
        internal long PrivateBytesOracle { get { _held.Refresh(); return _held.PrivateMemorySize64; } }

        internal void Stop() { File.WriteAllText(Path.Combine(_control, "stop"), "stop"); }

        internal bool WaitExited() { return _held != null && _held.WaitForExit((int)Watchdog.TotalMilliseconds); }

        // [Constraint] the exit time .NET reads for the held process, an independent oracle for the subject's exit UTC.
        internal DateTimeOffset ExitTimeUtc { get { return new DateTimeOffset(_held.ExitTime.ToUniversalTime(), TimeSpan.Zero); } }

        // [Constraint] replaces the child's DACL so the current user is granted exactly `mask`; Restore grants it all
        //   access again (before the child is stopped, so the owned Job's observation is not refused).
        internal void GrantOnly(uint mask) { SetDacl("D:(A;;0x" + mask.ToString("X") + ";;;" + WindowsIdentity.GetCurrent().User.Value + ")"); }

        internal void Restore() { SetDacl("D:(A;;GA;;;" + WindowsIdentity.GetCurrent().User.Value + ")"); }

        public void Dispose()
        {
            try { Stop(); } catch (IOException) { }
            _launcher.Join(Watchdog);
            if (_held != null) _held.Dispose();
            try { Directory.Delete(_control, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            if (_launcher.IsAlive) throw new InvalidOperationException("the owned child's launcher did not finish within its watchdog");
            if (_failure != null) throw new InvalidOperationException("the owned child's launch failed", _failure);
            if (_result != null && !_result.CleanupConfirmed) throw new InvalidOperationException("the owned Job's cleanup was not confirmed: " + _result.Describe());
        }

        private void ReleaseAfterFailedSetup(Exception setup, bool started)
        {
            var problems = new List<string>();
            bool joined = false;
            if (started)
            {
                try { Stop(); } catch (Exception stop) { problems.Add("stop: " + stop.Message); }
                try { joined = _launcher.Join(Watchdog); } catch (Exception join) { problems.Add("join: " + join.Message); }
            }
            try { if (_held != null) _held.Dispose(); } catch (Exception held) { problems.Add("held process: " + held.Message); }
            try { if (Directory.Exists(_control)) Directory.Delete(_control, true); }
            catch (Exception directory) { problems.Add("directory: " + directory.Message); }
            setup.Data["OwnedChildPid"] = _reportedPid;
            setup.Data["OwnedChildStarted"] = started;
            setup.Data["OwnedChildCleanupConfirmed"] = started && joined && _failure == null && _result != null && _result.CleanupConfirmed;
            setup.Data["OwnedChildLiveMembers"] = _result == null ? -1 : _result.LiveMembers;
            if (problems.Count > 0) setup.Data["OwnedChildCleanupFailure"] = string.Join("; ", problems);
        }

        private ProcessRef WaitReady()
        {
            string ready = Path.Combine(_control, "ready");
            Stopwatch waited = Stopwatch.StartNew();
            while (waited.Elapsed < Watchdog && _launcher.IsAlive)
            {
                if (File.Exists(ready))
                {
                    string[] parts = File.ReadAllText(ready).Split(' ');
                    int pid = int.Parse(parts[0]);
                    _reportedPid = pid;
                    long creation = long.Parse(parts[1]);
                    _held = Process.GetProcessById(pid);
                    IntPtr opened = _held.Handle;
                    DateTime start = _held.StartTime.ToUniversalTime();
                    if (opened == IntPtr.Zero || start.ToFileTimeUtc() != creation) return null;
                    return new ProcessRef(pid, new DateTimeOffset(DateTime.FromFileTimeUtc(creation), TimeSpan.Zero), new OwnedScope("h1-case", OwnedScopeKind.Execution));
                }
                Thread.Sleep(10);
            }
            return null;
        }

        private void SetDacl(string sddl)
        {
            var descriptor = new RawSecurityDescriptor(sddl);
            byte[] binary = new byte[descriptor.BinaryLength];
            descriptor.GetBinaryForm(binary, 0);
            if (!SetKernelObjectSecurity(_held.Handle, DaclSecurityInformation, binary)) throw new InvalidOperationException("the child's DACL could not be set (error " + Marshal.GetLastWin32Error() + ")");
        }

        [DllImport("advapi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetKernelObjectSecurity(IntPtr handle, uint information, byte[] descriptor);
    }
}
