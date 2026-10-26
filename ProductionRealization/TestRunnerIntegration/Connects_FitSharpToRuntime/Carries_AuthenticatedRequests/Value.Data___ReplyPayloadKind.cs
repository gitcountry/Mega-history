// ◆ What a reply payload answers its request with.
namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    // [Constraint] Result: the request's own answer type (RunActivationAnswer, LineAnswer, EndAnswer or ReleaseAnswer)
    //   decided by run control. Timeout: the TimeoutNotice the execution deadline answered the open request with first;
    //   it is not a result of the request and states only the lapse, the stop so far and the terminal's durability.
    public enum ReplyPayloadKind { Result, Timeout }
}
