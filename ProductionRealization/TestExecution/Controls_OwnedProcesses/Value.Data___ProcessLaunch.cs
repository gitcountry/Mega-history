//◆ Scope: Immutable launch, adoption and native ownership observations; no raw stream escapes.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_OwnedProcesses
{
    public enum StdioInheritance { Disabled, OwnedPipes }

    //◆ Invariant:    How a launched process is contained; every caller chooses explicitly and there is no default.
    //◆               None: an ordinary exact process of its scope, never a member of any Job this box owns. OwnedJob:
    //◆               the process (the root) is created inside a fresh Job this box owns (unnamed, non-inheritable,
    //◆               kill-on-close, no breakaway), a member before its first instruction runs; the Job and every pin
    //◆               taken from it stay private to this box. A pin is released only after its process's exit was
    //◆               observed (by the scope's Retire, ReleaseExited for its exact identity, or the unpublished cleanup
    //◆               of that launch); the Job only by the scope's Retire or that unpublished cleanup, after it was
    //◆               observed empty. At most one OwnedJob is pending or owned per scope. A refused or unsupported Job
    //◆               setup, assignment or creation answers Failed with its Win32 error and never launches uncontained
    //◆               instead.
    public enum ProcessContainment { None, OwnedJob }

    //◆ Invariant:    Which console a launched process starts on. Ordinary keeps the creation's own rule: a console
    //◆               image shares the launcher's console, or gets a new one when the launcher has none. Detached
    //◆               starts it on no console; a console process it then starts by an Ordinary launch gets a new
    //◆               console of its own, and one it starts Detached gets none. Containment and stdio are the same
    //◆               under either. Any other value refuses Invalid before native acquisition.
    public enum ConsoleAttachment { Ordinary, Detached }

    public sealed class EnvironmentEntry
    {
        public EnvironmentEntry(string name, string value) { Name = name; Value = value; }
        public string Name { get; }
        public string Value { get; }
    }

    //◆ Precondition: Supply an initialized environment with non-null entries and values, nonempty names without equals,
    //◆               and case-insensitively unique names. An empty overlay keeps the parent environment. Choose
    //◆               containment explicitly. A second pending or owned Job in the same scope refuses before native
    //◆               acquisition. OwnedPipes is Unsupported.
    public sealed class LaunchRequest
    {
        public LaunchRequest(OwnedScope scope, string image, ImmutableArray<string> arguments, ImmutableArray<EnvironmentEntry> environment, StdioInheritance stdio, ProcessContainment containment, MonotonicCut cut)
            : this(scope, image, arguments, environment, stdio, containment, ConsoleAttachment.Ordinary, cut) { }
        public LaunchRequest(OwnedScope scope, string image, ImmutableArray<string> arguments, ImmutableArray<EnvironmentEntry> environment, StdioInheritance stdio, ProcessContainment containment, ConsoleAttachment console, MonotonicCut cut)
        { Scope = scope; Image = image; Arguments = arguments; Environment = environment; Stdio = stdio; Containment = containment; Console = console; Cut = cut; }
        public OwnedScope Scope { get; }
        //◆ Precondition: Supply a full local or UNC image path. Otherwise Launch refuses InvalidImage before native
        //◆               submission.
        public string Image { get; }
        public ImmutableArray<string> Arguments { get; }
        public ImmutableArray<EnvironmentEntry> Environment { get; }
        public StdioInheritance Stdio { get; }
        public ProcessContainment Containment { get; }
        public ConsoleAttachment Console { get; }
        public MonotonicCut Cut { get; }
    }

    public enum LaunchStatus { Launched, Failed, Refused, Expired, Cancelled, Unknown }

    //◆ Invariant:    Launched only for a process admitted within the cut and before cancellation; Process is then its
    //◆               identity. On Expired, Cancelled or Refused, Process is present only when this call created a
    //◆               process it could not publish and did not observe it exit: the process is retained by this box, is
    //◆               not a member, and stays in its scope's Retire StillOwned until an exit is observed. Unknown
    //◆               (within the cut and before cancellation): a process was created but its start identity could not
    //◆               be read, or whether one was created is not established (below). A created unidentified process
    //◆               never has a Process here, under Unknown, Expired or Cancelled; unless its exit was observed and
    //◆               released it is retained by this box and its scope's Retire stays Owed with no reference for it. So
    //◆               an absent Process never by itself establishes that no created resource remains: only the scope's
    //◆               Retired does. Once the native creation returned to this call, the status is decided when the
    //◆               answer is given, after this call's own cleanup of an unpublished process ended: elapsed first,
    //◆               then cancellation, else the reason established in time. An answer given while the native creation
    //◆               still acts is a bounded snapshot: Expired when the cut lapsed, Cancelled when the caller withdrew,
    //◆               Unknown when the box's root retirement closed its acquisitions first; no Process, and no fact
    //◆               about whether a process was or will be created. The reservation and anything created later stay
    //◆               this box's: such a process is never admitted or published, takes the unpublished cleanup and is
    //◆               otherwise retained, and the scope's Retire stays Owed until that settles. Refused with
    //◆               AcquisitionBusy or AcquisitionClosed submitted nothing.
    public sealed class LaunchResult
    {
        public LaunchResult(LaunchStatus status, ProcessRef process, int win32Error, OwnedRefusal refusal)
        { Status = status; Process = process; Win32Error = win32Error; Refusal = refusal; }
        public LaunchStatus Status { get; }
        public ProcessRef Process { get; }
        //◆ Invariant:    With Failed, the Win32 error of the failed creation, or 0 when no error code was established
        //◆               (a failure of unknown cause, never ERROR_SUCCESS); 0 with every other status.
        public int Win32Error { get; }
        public OwnedRefusal Refusal { get; }
    }

    public sealed class RegisterRequest
    {
        public RegisterRequest(OwnedScope scope, int pid, DateTimeOffset expectedStartTime, MonotonicCut cut)
        { Scope = scope; Pid = pid; ExpectedStartTime = expectedStartTime; Cut = cut; }
        public OwnedScope Scope { get; }
        public int Pid { get; }
        //◆ Precondition: Refused Invalid when it precedes the FILETIME epoch (1601-01-01T00:00:00Z): no Windows
        //◆               creation time can be earlier, so no identity was established.
        public DateTimeOffset ExpectedStartTime { get; }
        public MonotonicCut Cut { get; }
    }

    public enum RegisterStatus { Registered, AlreadyExited, Refused, Expired, Cancelled, Unavailable }

    //◆ Invariant:    Registered only for the exact process admitted within the cut and before cancellation; Process is
    //◆               then its identity. AlreadyExited carries no Process (IOwnedProcessControl.Register says what it
    //◆               establishes). Once Pin returned to this call, every other answer is given after this call released
    //◆               the pin it did not admit (never terminating it) and is classified at that point: elapsed first,
    //◆               then cancellation, else the reason established in time. An answer given while Pin still acts is a
    //◆               bounded snapshot: Expired when the cut lapsed, Cancelled when the caller withdrew, Unavailable
    //◆               when the box's root retirement closed its acquisitions first; no Process and no fact about the
    //◆               target. A pin that arrives later is never adopted: this box releases it, never terminating its
    //◆               target, and the scope's Retire stays Owed until then. Refused with AcquisitionBusy or
    //◆               AcquisitionClosed opened nothing.
    public sealed class RegisterResult
    {
        public RegisterResult(RegisterStatus status, ProcessRef process, OwnedRefusal refusal) { Status = status; Process = process; Refusal = refusal; }
        public RegisterStatus Status { get; }
        public ProcessRef Process { get; }
        public OwnedRefusal Refusal { get; }
    }
}
