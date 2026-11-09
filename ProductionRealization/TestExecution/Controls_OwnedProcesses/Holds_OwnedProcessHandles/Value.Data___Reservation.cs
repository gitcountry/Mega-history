//◆ Scope:        The registry's name for one acquisition's reservation: its number and its scope, and nothing native.
namespace Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    //◆ Invariant:    Its number is unique within one registry. It names the reservation; it grants no native access and
    //◆               carries nothing else.
    internal sealed class Reservation
    {
        internal Reservation(long number, OwnedScope scope) { Number = number; Scope = scope; }
        internal long Number { get; }
        internal OwnedScope Scope { get; }
    }
}
