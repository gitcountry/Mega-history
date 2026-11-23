//◆ Scope: Require contained profile and answer schema reads and retirement of their exact native work.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal interface IResponseProfiles
    {
        //◆ Duty:
        //◆   Actor:      Profile reader.
        //◆   Do:         Read the named JSON and every body under the admitted real directory, with fixed bounds.
        //◆               Freeze bytes and digests; never read a body later from a route handler. Refuse an invalid
        //◆               name, unsupported shape or escaped opened handle. A failed or late read starts no browser.
        //◆ BoundInference:
        //◆   From:       Frozen.
        //◆   Warrants:   All bytes returned and handles closed before the original cut and cancellation check.
        //◆   LeavesOpen: Whether a file changed after its bytes were captured; this is not a global file snapshot.
        ResponseProfileReadAnswer Read(string directory, string name, MonotonicCut cut, CancellationToken cancellation);

        //◆ Invariant: One literal schema below the admitted directory. Null carries no established capture.
        AnswerSchemaCapture ReadAnswerSchema(string directory, string name, MonotonicCut cut,
            CancellationToken cancellation);

        //◆ Duty:
        //◆   Actor:      Profile reader.
        //◆   Do:         Close admission even for a lapsed caller. Retain actual in-flight native calls through
        //◆               read-only handle disposal; no exact-driver-death or SDK-inert escape applies to file work.
        //◆ BoundInference:
        //◆   From:       True.
        //◆   Warrants:   Every admitted call has left its read-only handle scope. False discloses an active call.
        //◆   LeavesOpen: A synchronous native read can block; the cut cannot manufacture its return or closure.
        bool Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
