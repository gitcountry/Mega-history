// ◆ Closed observations of outstanding-operation admission, stop request and finish; none is a provider-stop fact.
namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal enum OperationRegistrationStatus { Registered, Busy, Closed, Foreign, Invalid, Unavailable, Expired, Cancelled }
    internal enum OperationStopRequest { ClosedBeforeAdmission, MayHaveStarted, Foreign, Invalid }
    internal enum ProviderUseAdmission { Admitted, Closed, Foreign, Expired, Cancelled }
    internal enum OperationFinishStatus { Finished, Owed, Expired, Cancelled }
}
