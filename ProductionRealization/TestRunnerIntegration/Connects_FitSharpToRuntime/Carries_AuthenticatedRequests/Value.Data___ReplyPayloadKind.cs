//◆ Scope:        What a reply payload's header says it carries.
namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    //◆ Meaning:
    //◆   From:       Result or Timeout from IPayloadCodec.ReplyKindOf.
    //◆   Warrants:   The header carries a run-control answer tag (activation, line, end or release) or the distinct
    //◆               TimeoutNotice tag.
    //◆   Excludes:   Body validity or a command result inferred from a deadline notice.
    public enum ReplyPayloadKind { Result, Timeout }
}
