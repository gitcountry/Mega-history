//◆ Scope: The checked origin, answer status and optional frozen response-profile provenance.
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ BoundInference:
    //◆   From:       Origin and Status.
    //◆   Warrants:   The page's own checked http or https origin and one observed answer status. A profile child
    //◆               distinguishes a mock from a permitted live GET; without a profile, the existing live GET applies.
    //◆   LeavesOpen: The answer's body, headers and anything the page itself sent.
    internal sealed class HttpStatusCheckFacts
    {
        internal HttpStatusCheckFacts(string origin, int status, CommandDetail responseProfile = null,
            string serverAdmissionId = null)
        {
            Origin = origin;
            Status = status;
            ResponseProfile = responseProfile;
            ServerAdmissionId = serverAdmissionId;
        }

        internal string Origin { get; }
        internal int Status { get; }
        internal CommandDetail ResponseProfile { get; }
        internal string ServerAdmissionId { get; }
    }
}
