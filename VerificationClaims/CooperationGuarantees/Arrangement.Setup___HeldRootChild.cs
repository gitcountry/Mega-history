// ◆ The real waitfor.exe child that stands as one session-line arrangement's held root; owns its start, its
//   identity, its end and its join.
using System;
using System.Diagnostics;
using System.IO;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.Tests.CooperationGuarantees
{
    // [Constraint] Start acquires the child through ShellExecute, so that it inherits no handle of this test process,
    //   and it waits on a unique signal for at most a minute. The case ends it by killing this own child; Cleanup
    //   kills it only if it still runs, joins it and releases the process object only once its exit is established, and
    //   returns what failed (an unestablished join included, which keeps the process held for a later Cleanup) instead
    //   of throwing so the caller keeps its primary failure beside it.
    internal sealed class HeldRootChild
    {
        private static readonly TimeSpan Join = TimeSpan.FromSeconds(30);
        private Process _process;

        internal bool Alive { get { return !_process.HasExited; } }

        internal void Start()
        {
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "waitfor.exe"), "/t 60 MegaHeld" + Guid.NewGuid().ToString("N").Substring(0, 12)) { UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden };
            _process = Process.Start(start);
        }

        internal ProcessRef Identity(OwnedScope scope)
        {
            return new ProcessRef(_process.Id, new DateTimeOffset(_process.StartTime.ToUniversalTime()), scope);
        }

        internal bool End()
        {
            _process.Kill();
            return _process.WaitForExit((int)Join.TotalMilliseconds);
        }

        internal Exception Cleanup()
        {
            if (_process == null) return null;
            try
            {
                if (!_process.HasExited) _process.Kill();
                if (!_process.WaitForExit((int)Join.TotalMilliseconds)) return new InvalidOperationException("the held child did not exit within its join bound");
                _process.Dispose();
                _process = null;
                return null;
            }
            catch (Exception failure) { return failure; }
        }
    }
}
