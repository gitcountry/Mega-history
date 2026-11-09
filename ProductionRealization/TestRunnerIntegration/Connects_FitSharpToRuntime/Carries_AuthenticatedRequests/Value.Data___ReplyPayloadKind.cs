//◆ Scope: What a reply payload's header says it carries.
namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    //◆ BoundInference:
    //◆   From:       Result or Timeout from IPayloadCodec.ReplyKindOf.
    //◆   Warrants:   The header carries a run-control answer tag (activation, line, end or release) or the distinct
    //◆               TimeoutNotice tag. A deadline notice carries no command result.
    //◆   LeavesOpen: Whether the tagged body is valid.
    public enum ReplyPayloadKind { Result, Timeout }
}
