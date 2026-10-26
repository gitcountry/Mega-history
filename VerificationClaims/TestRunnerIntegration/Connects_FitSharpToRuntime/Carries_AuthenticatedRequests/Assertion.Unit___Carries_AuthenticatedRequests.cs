// ◆ Intent only: owed RuntimeChannelServer unit cases for Carries_AuthenticatedRequests; no Fact exists yet.

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    // [Constraint] Owed server retirement cases: failed setup retires a still-connected peer, while healthy serving
    //   retirement closes nothing until peer end. Owed wake cases: onRequest and AnswerTimeout call
    //   IRunnerConnection.NotifyReplyQueued after TryAnswerFirst answered First, and only then.
    // [Constraint] Owed payload cases for the predecessor's ActivationAcknowledged in the existing Activate frame:
    //   true and false each reach RunActivationRequest.Predecessor unchanged through the actual payload encoding and
    //   the server's decode, checked against independently written literal payload vectors, not the subject's own
    //   round trip; a payload missing the field, or truncated before it, is answered RunActivationStatus.Refused with
    //   RefusalExplanation.Invalid exactly (any other status or explanation fails the case) and is never dispatched as
    //   false. An Execute payload missing a typed line field (Intent, WaitIntent or OperationTimeout), or truncated
    //   before it, is answered LineStatus.Refused exactly (any other status fails the case), never dispatched and
    //   never defaulted. A wrong body whose decode defaults a missing field, or whose encoding drops one, must fail
    //   these cases when the body lands.
    internal sealed class Carries_AuthenticatedRequestsUnitTest
    {
    }
}
