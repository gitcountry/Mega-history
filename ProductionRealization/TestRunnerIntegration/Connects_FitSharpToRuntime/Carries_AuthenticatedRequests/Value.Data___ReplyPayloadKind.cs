// ◆ What a reply payload's header says it carries.
namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    // [Constraint] A header classification only (IPayloadCodec.ReplyKindOf). Result: a run-control answer tag
    //   (RunActivationAnswer, LineAnswer, EndAnswer or ReleaseAnswer). Timeout: the TimeoutNotice tag, the notice the
    //   execution deadline answered the open request with first; it is not a result of the request and states only the
    //   lapse, the stop so far and the terminal's durability.
    public enum ReplyPayloadKind { Result, Timeout }
}
