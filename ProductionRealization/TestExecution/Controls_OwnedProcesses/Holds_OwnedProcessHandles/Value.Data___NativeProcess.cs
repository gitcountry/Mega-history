// ◆ Unit-internal native facts; the handle never crosses this box's boundary.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    internal sealed class NativeLaunchSpec
    {
        internal NativeLaunchSpec(string image, ImmutableArray<string> arguments, ImmutableArray<EnvironmentEntry> environment, StdioInheritance stdio)
        { Image = image; Arguments = arguments; Environment = environment; Stdio = stdio; }
        internal string Image { get; }
        internal ImmutableArray<string> Arguments { get; }
        internal ImmutableArray<EnvironmentEntry> Environment { get; }
        internal StdioInheritance Stdio { get; }
    }

    // [Constraint] Exited carries the process's exit code; Failed carries the Win32 error in ExitCode; StillRunning,
    //   Expired and Cancelled carry 0. Only Exited establishes exit. Cancelled is the caller's withdrawal
    //   (ObserveExit).
    internal enum NativeExitStatus { Exited, StillRunning, Failed, Expired, Cancelled }

    internal sealed class NativeExitOutcome
    {
        internal NativeExitOutcome(NativeExitStatus status, int exitCode, DateTimeOffset observedUtc) { Status = status; ExitCode = exitCode; ObservedUtc = observedUtc; }
        internal NativeExitStatus Status { get; }
        internal int ExitCode { get; }
        internal DateTimeOffset ObservedUtc { get; }
    }
}
