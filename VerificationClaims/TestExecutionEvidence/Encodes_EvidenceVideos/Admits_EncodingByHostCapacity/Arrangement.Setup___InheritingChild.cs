// ◆ Real-effects arrangement: an idle child of this assembly's own entry that inherits every inheritable handle of
//   this process, for the lock handle's noninheritance case.
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity
{
    // [Constraint] .NET Framework's Process.Start without the shell creates the child with inheritance on, so every
    //   inheritable handle this process holds at that moment is inherited (the case calibrates this with a known
    //   inheritable handle). The JobLaunch facility passes an explicit handle list and so cannot exercise this. The child
    //   is bounded by its own 60 s watchdog and, if it does not exit when ordered, is killed through this exact Process
    //   object, never by name.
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

        // [Constraint] Orders the exit and returns the child's exit code once it ended within the bound.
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
