// ◆ The registry's name for one acquisition's reservation: its number and its scope, and nothing native.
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
}
