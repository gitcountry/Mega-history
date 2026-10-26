// ◆ Unit-internal native facts; the handle never crosses this box's boundary.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    // [Constraint] One acquisition's reservation in the registry: its number, unique within one registry, and its
    //   scope. It names the reservation; it grants no native access and carries nothing else.
    internal sealed class Reservation
    {
        internal Reservation(long number, OwnedScope scope) { Number = number; Scope = scope; }
        internal long Number { get; }
        internal OwnedScope Scope { get; }
    }

    // [Constraint] The one acquisition a slot started for its caller: its number, unique within one slot.
    internal sealed class AcquisitionTicket
    {
        internal AcquisitionTicket(long number) { Number = number; }
        internal long Number { get; }
    }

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

    // [Constraint] One reading of a containment Job's own kernel accounting, taken at one instant. TotalProcesses
    //   counts every process ever associated with the Job, ended and never-pinned ones included: cumulative, never a
    //   live count. ActiveProcesses counts the associated processes not yet terminated at that instant. Neither is a
    //   member list, and no difference of the two, or of either with a pin count, is an established member count.
    internal sealed class JobAccounting
    {
        internal JobAccounting(int totalProcesses, int activeProcesses) { TotalProcesses = totalProcesses; ActiveProcesses = activeProcesses; }
        internal int TotalProcesses { get; }
        internal int ActiveProcesses { get; }
    }

    // [Constraint] Which course IProcessHost.SettleUnissued takes for the created processes it kept from Create's
    //   fault course. Release: each one no course claimed yet was an independent creation; its handle is closed and
    //   it is never killed. Stop: each one no course claimed yet was an owned creation; it is claimed for stopping and
    //   then treated as by Continue. Continue: each one claimed for stopping is killed again and its handle closed
    //   only after its observed exit.
    internal enum UnissuedCourse { Release, Stop, Continue }

    // [Constraint] IProcessHost.SettleUnissued's answer. Settled: the host keeps no created process it could not
    //   issue (none was kept, each released one was closed, each stopped one was observed exited and closed). Owed:
    //   Kept such processes are still kept, each possibly live and reachable only through its kept handle.
    internal enum UnissuedStatus { Settled, Owed }

    internal sealed class UnissuedSettlement
    {
        internal UnissuedSettlement(UnissuedStatus status, int kept) { Status = status; Kept = kept; }
        internal UnissuedStatus Status { get; }
        internal int Kept { get; }
    }

    // [Constraint] OwnedProcessRegistry.ClaimObservation's answer: what a scope's containment is for an observation.
    internal enum ContainmentView { Closed, None, Unestablished, Busy, Owned }

    // [Constraint] How far one membership observation establishes the containment's members; there is no Complete.
    //   Partial: the round finished, both accounting readings were taken and every listed member was pinned, already
    //   held, or found gone or outside; members that joined after the listing, or ended before it, are still not
    //   covered. Unknown: the round stopped early, a reading failed, or a listed member could not be established, so
    //   a listed member may be live and unpinned. A pinned member never makes the rest of the membership known.
    internal enum MembershipCoverage { Partial, Unknown }
}
