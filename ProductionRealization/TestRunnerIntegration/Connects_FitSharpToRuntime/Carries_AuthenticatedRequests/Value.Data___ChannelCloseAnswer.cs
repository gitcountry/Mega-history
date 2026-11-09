//◆ Scope: The fixture side's answer to closing its channel connection.

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    //◆ BoundInference:
    //◆   From:       Closed.
    //◆   Warrants:   The transport confirmed close, including when no connection was made.
    //◆ BoundInference:
    //◆   From:       Owed.
    //◆   Warrants:   The transport was still acting at the call's observation. It retains its release duty and a later
    //◆               Close observes again.
    public enum ChannelCloseAnswer { Closed, Owed }
}
