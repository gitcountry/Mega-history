// ◆ Real-OS arrangement: one Windows PowerShell child inside the Controls_TestProcesses owned Job that opens a lock
//   file with no sharing, reports ready, and on the stop order exits without closing it.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    // [Constraint] control protocol over files in a directory this arrangement owns: the child opens the given lock
    //   path (FileShare None), writes "ready", waits at most 60 s for "stop" and exits with the handle still open, so
    //   the hold ends only through its process exit. Setup failure releases what was acquired, each step on its own,
    //   and rethrows; Dispose stops the child, joins its launcher within the watchdog and requires the owned Job's
    //   confirmed cleanup.
    internal sealed class LockHolderChild : IDisposable
    {
        private const string Script =
            "param($control, $lock)\r\n" +
            "$held = [IO.File]::Open($lock, [IO.FileMode]::OpenOrCreate, [IO.FileAccess]::Read, [IO.FileShare]::None)\r\n" +
            "[IO.File]::WriteAllText((Join-Path $control 'ready.tmp'), 'ready')\r\n" +
            "Move-Item (Join-Path $control 'ready.tmp') (Join-Path $control 'ready')\r\n" +
            "$w = [Diagnostics.Stopwatch]::StartNew()\r\n" +
            "while (-not (Test-Path (Join-Path $control 'stop')) -and $w.Elapsed.TotalSeconds -lt 60) { Start-Sleep -Milliseconds 20 }\r\n" +
            "exit 0\r\n";
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(60);
        private readonly string _control;
        private readonly Thread _launcher;
        private JobLaunchResult _result;
        private Exception _failure;

        internal LockHolderChild(string lockPath)
        {
            _control = Path.Combine(Path.GetTempPath(), "so-lock-child-" + Guid.NewGuid().ToString("N"));
            bool started = false;
            try
            {
                Directory.CreateDirectory(_control);
                string script = Path.Combine(_control, "child.ps1");
                File.WriteAllText(script, Script);
                string command = "powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + script + "\" \"" + _control + "\" \"" + lockPath + "\"";
                string stdout = Path.Combine(_control, "stdout.txt"), stderr = Path.Combine(_control, "stderr.txt");
                _launcher = new Thread(() =>
                {
                    try { _result = JobLaunch.Run(command, _control, stdout, stderr, 90000, IntPtr.Zero); }
                    catch (Exception failure) { _failure = failure; }
                });
                _launcher.IsBackground = true;
                _launcher.Start();
                started = true;
                if (!WaitReady()) throw new InvalidOperationException("the lock holder never reported ready");
            }
            catch (Exception setup)
            {
                Release(setup, started);
                throw;
            }
        }

        // [Constraint] orders the stop and waits (bounded) for the launcher, that is the child's exit and the owned
        //   Job's cleanup; true only when the child exited and the Job confirmed cleanup with no live member.
        internal bool StopAndAwaitExit()
        {
            File.WriteAllText(Path.Combine(_control, "stop"), "stop");
            return _launcher.Join(Watchdog) && _failure == null && _result != null && _result.CleanupConfirmed && _result.LiveMembers == 0;
        }

        public void Dispose()
        {
            try { File.WriteAllText(Path.Combine(_control, "stop"), "stop"); } catch (IOException) { }
            bool joined = _launcher.Join(Watchdog);
            try { Directory.Delete(_control, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            if (!joined) throw new InvalidOperationException("the lock holder's launcher did not finish within its watchdog");
            if (_failure != null) throw new InvalidOperationException("the lock holder's launch failed", _failure);
            if (_result != null && !_result.CleanupConfirmed) throw new InvalidOperationException("the owned Job's cleanup was not confirmed: " + _result.Describe());
        }

        private bool WaitReady()
        {
            string ready = Path.Combine(_control, "ready");
            Stopwatch waited = Stopwatch.StartNew();
            while (waited.Elapsed < Watchdog && _launcher.IsAlive)
            {
                if (File.Exists(ready)) return true;
                Thread.Sleep(10);
            }
            return File.Exists(ready);
        }

        private void Release(Exception setup, bool started)
        {
            var problems = new List<string>();
            if (started)
            {
                try { File.WriteAllText(Path.Combine(_control, "stop"), "stop"); } catch (Exception stop) { problems.Add("stop: " + stop.Message); }
                try { _launcher.Join(Watchdog); } catch (Exception join) { problems.Add("join: " + join.Message); }
            }
            try { if (Directory.Exists(_control)) Directory.Delete(_control, true); } catch (Exception directory) { problems.Add("directory: " + directory.Message); }
            if (problems.Count > 0) setup.Data["LockHolderCleanupFailure"] = string.Join("; ", problems);
        }
    }
}
