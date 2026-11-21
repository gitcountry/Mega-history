//◆ Scope: Owns an exact child and its root through confirmed launcher and Job cleanup; preserves case failures.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.ExceptionServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Commit untouched memory and use different write/read byte totals.
    //◇   Because:    The subject must distinguish private bytes, working set and I/O.
    //◆ Invariant:    Readiness is atomic. Join is bounded to 60 seconds and the Job covers failure.
    internal sealed class ExactChildProcess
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
        private bool _ended;
        private bool _retainRoot;

        //◆ Duty:
        //◆   When:       Setup fails after child start.
        //◆   Actor:      Arrangement.
        //◆   Do:         Attempt stop/join and handle/root cleanup. Preserve the original error and cleanup evidence.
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

        internal ProcessRef Reference { get; }

        internal long PrivateBytesOracle { get { _held.Refresh(); return _held.PrivateMemorySize64; } }

        internal void Stop() { File.WriteAllText(Path.Combine(_control, "stop"), "stop"); }

        internal bool WaitExited() { return _held != null && _held.WaitForExit((int)Watchdog.TotalMilliseconds); }

        internal DateTimeOffset ExitTimeUtc { get { return new DateTimeOffset(_held.ExitTime.ToUniversalTime(), TimeSpan.Zero); } }

        //◆ Duty:
        //◆   Actor:      Arrangement.
        //◆   Do:         Restore the child’s DACL before stopping it so the owned Job can observe the exit.
        internal void GrantOnly(uint mask) { SetDacl("D:(A;;0x" + mask.ToString("X") + ";;;" + WindowsIdentity.GetCurrent().User.Value + ")"); }

        internal void Restore() { SetDacl("D:(A;;GA;;;" + WindowsIdentity.GetCurrent().User.Value + ")"); }

        internal void Run(Action<ExactChildProcess> body)
        {
            Exception primary = null;
            try
            {
                if (Reference == null) throw new InvalidOperationException("child readiness was not established: " + _control);
                body(this);
            }
            catch (Exception failure) { primary = failure; _retainRoot = true; }
            try { End(); }
            catch (Exception cleanup)
            {
                if (primary != null) throw new AggregateException(primary, cleanup);
                throw;
            }
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
        }

        internal void WithAccess(uint mask, Action body)
        {
            Exception primary = null;
            try { GrantOnly(mask); body(); }
            catch (Exception failure) { primary = failure; }
            try { Restore(); }
            catch (Exception cleanup)
            {
                if (primary != null) throw new AggregateException(primary, cleanup);
                throw;
            }
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
        }

        internal void End()
        {
            if (_ended) return;
            var failures = new List<Exception>();
            try { Stop(); } catch (Exception failure) { failures.Add(failure); }
            bool joined = false;
            try { joined = _launcher.Join(Watchdog); }
            catch (Exception failure) { failures.Add(failure); }
            if (!joined) failures.Add(new InvalidOperationException(
                "the owned child's launcher did not finish; custody retained at " + _control));
            if (joined)
            {
                if (_failure != null) failures.Add(new InvalidOperationException("the owned child's launch failed", _failure));
                if (_result == null || !_result.CleanupConfirmed)
                    failures.Add(new InvalidOperationException("the owned Job's cleanup was not confirmed: "
                        + (_result == null ? "no result" : _result.Describe())));
                if (_result != null && _result.CleanupConfirmed)
                {
                    try { if (_held != null) { _held.Dispose(); _held = null; } }
                    catch (Exception failure) { failures.Add(failure); }
                    if (failures.Count == 0)
                    {
                        if (!_retainRoot) Directory.Delete(_control, true);
                        _ended = true;
                    }
                }
            }
            if (failures.Count != 0)
                throw new AggregateException("owned child cleanup not confirmed; retained at " + _control, failures);
        }

        private void ReleaseAfterFailedSetup(Exception setup, bool started)
        {
            var problems = new List<string>();
            bool joined = !started;
            if (started)
            {
                try { Stop(); } catch (Exception stop) { problems.Add("stop: " + stop.Message); }
                try { joined = _launcher.Join(Watchdog); } catch (Exception join) { problems.Add("join: " + join.Message); }
            }
            bool confirmed = !started || joined && _failure == null && _result != null && _result.CleanupConfirmed;
            if (confirmed)
            {
                try { if (_held != null) _held.Dispose(); }
                catch (Exception held) { problems.Add("held process: " + held.ToString()); }
                try { if (Directory.Exists(_control)) Directory.Delete(_control, true); }
                catch (Exception directory) { problems.Add("directory: " + directory.ToString()); }
            }
            else problems.Add("join or Job cleanup unconfirmed; custody retained at " + _control);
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
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Share the ready file for read and delete.
                    //◇   Because:    The publisher’s rename handle can remain open without allowing writes.
                    string payload;
                    using (var stream = new FileStream(ready, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                    using (var reader = new StreamReader(stream))
                    {
                        payload = reader.ReadToEnd();
                    }
                    string[] parts = payload.Split(' ');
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
