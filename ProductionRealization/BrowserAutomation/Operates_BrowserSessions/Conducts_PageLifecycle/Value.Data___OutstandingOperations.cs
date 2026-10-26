// ◆ Closed observations of outstanding-operation admission, stop request and finish; none is a provider-stop fact.
namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal enum OperationRegistrationStatus { Registered, Busy, Closed, Foreign, Invalid, Unavailable, Expired, Cancelled }
    // [Constraint] NothingRegistered: no registration's protocol use was current (closure is still latched).
    //   ClosedBeforeAdmission: the current registration had never been admitted to a provider dispatch, and now never
    //   will be. MayHaveStarted: it was admitted at least once, so a provider call may be acting; never a stop fact.
    internal enum OperationStopRequest { NothingRegistered, ClosedBeforeAdmission, MayHaveStarted, Foreign, Invalid }
    internal enum ProviderUseAdmission { Admitted, Closed, Foreign, Expired, Cancelled }
    internal enum OperationFinishStatus { Finished, Owed, Expired, Cancelled }
    // [Constraint] how a binding stands against this host's one owned binding: Unbound before any binding was latched;
    //   Owned for the latched one (ExecutionId ignoring ASCII letter case, Root identity and ActivationId exact);
    //   Foreign for any other well-formed binding; Invalid for a malformed one.
    internal enum BindingStanding { Unbound, Owned, Foreign, Invalid }
}
