// ◆ Composes Controls_OwnedProcesses through its public factory on the system clock, with the Windows waitfor tool as
//   the waiting image, and watches the processes a case starts so each ends before the case does.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses
{
    // [Constraint] waitfor /t 60 <signal> waits up to 60 s for a signal nobody sends, starts no other process and
    //   needs no input, so a killed or retired one is a single owned process. A watched process is held by a test
    //   handle opened by pid only with an exact start-time match; one still running at disposal is killed through
    //   that handle and reported as a failure.
    internal sealed class ControlsOwnedProcessesSetup : IDisposable
    {
        private static readonly TimeSpan Generous = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(10);
        private readonly List<Process> _watched = new List<Process>();

        internal ControlsOwnedProcessesSetup()
        {
            Offer = OwnedProcessesBox.Create(new OwnedProcessesOptions(TimeProvider.System, WaitingImage));
            Scope = new OwnedScope("box-" + Guid.NewGuid().ToString("N").Substring(0, 12), OwnedScopeKind.Execution);
        }

        internal static string WaitingImage { get { return Path.Combine(Environment.SystemDirectory, "waitfor.exe"); } }
        internal OwnedProcessesOffer Offer { get; }
        internal OwnedScope Scope { get; }

        internal static ImmutableArray<string> WaitingArguments()
        {
            return ImmutableArray.Create("/t", "60", "MegaB1" + Guid.NewGuid().ToString("N").Substring(0, 12));
        }

        internal static MonotonicCut Cut()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), Generous);
        }

        internal LaunchRequest Launch(StdioInheritance stdio)
        {
            return new LaunchRequest(Scope, WaitingImage, WaitingArguments(), ImmutableArray<EnvironmentEntry>.Empty, stdio, Cut());
        }

        internal Process Watch(int pid, DateTimeOffset start)
        {
            Process watched = Process.GetProcessById(pid);
            _watched.Add(watched);
            if (watched.Handle == IntPtr.Zero || watched.StartTime.ToUniversalTime() != start.UtcDateTime) throw new InvalidOperationException("pid " + pid + " is not the answered process");
            return watched;
        }

        // [Constraint] Started by the case itself, outside the box, for adoption by Register; through ShellExecute,
        //   which inherits no handle of this test process into it.
        internal Process StartForeign()
        {
            var start = new ProcessStartInfo(WaitingImage, string.Join(" ", WaitingArguments())) { UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden };
            Process started = Process.Start(start);
            _watched.Add(started);
            return started;
        }

        internal static bool Ends(Process process)
        {
            return process.WaitForExit((int)Watchdog.TotalMilliseconds);
        }

        public void Dispose()
        {
            var problems = new List<string>();
            foreach (Process watched in _watched)
            {
                if (!watched.HasExited)
                {
                    problems.Add("pid " + watched.Id + " was still running and was killed by the test");
                    watched.Kill();
                    watched.WaitForExit((int)Watchdog.TotalMilliseconds);
                }
                watched.Dispose();
            }
            if (problems.Count > 0) throw new InvalidOperationException("cleanup refused: " + string.Join("; ", problems));
        }
    }
}
