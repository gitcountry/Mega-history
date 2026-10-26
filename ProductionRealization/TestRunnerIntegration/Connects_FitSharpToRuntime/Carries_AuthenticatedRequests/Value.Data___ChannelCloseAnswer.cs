// ◆ The fixture side's answer to closing its channel connection.

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    // [Constraint] Closed: the transport answered Closed (released, no native operation acting, or no connection made).
    //   Owed: the transport answered Acting within the caller's cut; the transport still releases by itself, and a
    //   later Close observes it.
    public enum ChannelCloseAnswer { Closed, Owed }
}
