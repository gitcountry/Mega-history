//◆ Scope: The origin a status check was sent to and the status its one answer carried.

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ BoundInference:
    //◆   From:       Origin and Status.
    //◆   Warrants:   The page's own http or https origin the one GET was sent to, and the status of its one answer,
    //◆               redirects included as their own status.
    //◆   LeavesOpen: The answer's body, headers and anything the page itself sent.
    internal sealed class HttpStatusCheckFacts
    {
        internal HttpStatusCheckFacts(string origin, int status)
        {
            Origin = origin;
            Status = status;
        }

        internal string Origin { get; }
        internal int Status { get; }
    }
}
