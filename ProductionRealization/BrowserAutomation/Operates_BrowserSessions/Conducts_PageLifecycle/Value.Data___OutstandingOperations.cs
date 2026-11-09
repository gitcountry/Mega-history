//◆ Scope: Carry operation admission, stop-request and finish observations.
namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal enum OperationRegistrationStatus { Registered, Busy, Closed, Foreign, Invalid, Unavailable, Expired, Cancelled }
    //◆ BoundInference:
    //◆   From:       NothingRegistered
    //◆   Warrants:   No protocol registration was current; closure still latches.
    //◆ BoundInference:
    //◆   From:       ClosedBeforeAdmission
    //◆   Warrants:   The current registration never reached provider dispatch and cannot later be admitted.
    //◆ BoundInference:
    //◆   From:       MayHaveStarted
    //◆   Warrants:   At least one dispatch was admitted. This answer supplies no provider-stop observation.
    //◆   LeavesOpen: Whether the provider call still acts.
    internal enum OperationStopStatus { NothingRegistered, ClosedBeforeAdmission, MayHaveStarted, Foreign, Invalid }
    internal enum ProviderUseAdmission { Admitted, Closed, Foreign, Expired, Cancelled }
    internal enum OperationFinishStatus { Finished, Owed, Expired, Cancelled }
    //◆ Invariant:    Compare latched ExecutionId ordinally without case and root identity and ActivationId exactly.
    //◆ BoundInference:
    //◆   From:       Foreign
    //◆   Warrants:   Another well-formed binding. Invalid has separate standing.
    internal enum BindingStanding { Unbound, Owned, Foreign, Invalid }
}
