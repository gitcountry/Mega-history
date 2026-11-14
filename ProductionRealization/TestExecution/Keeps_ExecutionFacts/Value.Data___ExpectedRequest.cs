//◆ Scope: One action row's declared browser request: exact method, origin and path, a status and a close point.
using System;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    //◆ BoundInference:
    //◆   From:       Method, Origin and Path.
    //◆   Warrants:   The only request facts compared, each exactly: an upper-case method token, an http or https
    //◆               origin of scheme, host and optional port, and a path from its leading slash without a query.
    //◆               A request's query, headers and body are not compared, extracted or recorded.
    //◆   LeavesOpen: Whether the action started a matching request. With no per-invocation discriminator, one
    //◆               unrelated match inside the window satisfies the declaration, and a path the page also polls
    //◆               or sends twice inside the window cannot be attributed.
    //◆ BoundInference:
    //◆   From:       CloseAfter.
    //◆   Warrants:   The offset from the line cut's entry at which the observation window closes. Uniqueness is
    //◆               judged over the whole window, so a first matching response never decides alone.
    public sealed class ExpectedRequest
    {
        public ExpectedRequest(string method, string origin, string path, int status, TimeSpan closeAfter)
        {
            Method = method;
            Origin = origin;
            Path = path;
            Status = status;
            CloseAfter = closeAfter;
        }

        public string Method { get; }
        public string Origin { get; }
        public string Path { get; }
        public int Status { get; }
        public TimeSpan CloseAfter { get; }
    }
}
