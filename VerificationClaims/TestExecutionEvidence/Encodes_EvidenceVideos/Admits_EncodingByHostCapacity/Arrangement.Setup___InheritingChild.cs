//◆ Scope: Owns an idle compiled child that inherits every currently inheritable parent handle.
//◆ Best-known arts: native positive calibration; exact-process cleanup.
//◇ Minimal sufficiency: needed to expose inheritance; the explicit-handle-list launcher cannot.
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity
{
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Launch the idle child with Framework Process.Start.
    //◇   Because:    It inherits every inheritable handle, which the explicit-handle-list launcher cannot probe.
    //◆ Invariant:    A known inheritable handle calibrates the probe. A 60 s child watchdog and exact-object kill bound
    //◆               cleanup.
    internal sealed class InheritingChildSetup : IDisposable
    {
        private static readonly TimeSpan Wait = TimeSpan.FromSeconds(30);
        private readonly string _control;
        private readonly Process _child;
        private bool _ended;

        internal InheritingChildSetup(string control)
        {
            _control = control;
            var start = new ProcessStartInfo(ExclusionChildSetup.BoundEntry(), "idle " + ExclusionChildSetup.Quote(control))
            {
                UseShellExecute = false,
                WorkingDirectory = control,
            };
            _child = Process.Start(start);
        }

        internal bool WaitReady()
        {
            string ready = ExclusionChildSetup.ReadyFile(_control);
            Stopwatch waited = Stopwatch.StartNew();
            while (waited.Elapsed < Wait)
            {
                if (File.Exists(ready)) return ExclusionChildSetup.ReadControl(ready) == "idle";
                if (_child.HasExited) return false;
                Thread.Sleep(5);
            }
            return false;
        }

        internal bool Alive { get { return !_child.HasExited; } }

        //◆ BoundInference:
        //◆   From:       The exit order completes within the bound.
        //◆   Warrants:   The child's exit code.
        internal int Exit()
        {
            Order();
            if (!_child.WaitForExit((int)Wait.TotalMilliseconds)) throw new InvalidOperationException("the inheriting child did not exit when ordered");
            _ended = true;
            return _child.ExitCode;
        }

        public void Dispose()
        {
            try
            {
                if (!_ended)
                {
                    Order();
                    if (!_child.WaitForExit((int)Wait.TotalMilliseconds))
                    {
                        _child.Kill();
                        _child.WaitForExit();
                    }
                }
            }
            finally
            {
                _child.Dispose();
            }
        }

        private void Order()
        {
            if (!File.Exists(ExclusionChildSetup.ExitOrder(_control))) ExclusionChildSetup.Publish(ExclusionChildSetup.ExitOrder(_control), "exit");
        }
    }
}
