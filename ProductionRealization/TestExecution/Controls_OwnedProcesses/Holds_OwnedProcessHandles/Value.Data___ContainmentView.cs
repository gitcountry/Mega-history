// ◆ The registry's answer to an observation's claim: what one scope's containment is for that observation.
namespace Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    // [Constraint] OwnedProcessRegistry.ClaimObservation's answer: what a scope's containment is for an observation.
    internal enum ContainmentView { Closed, None, Unestablished, Busy, Owned }
}
