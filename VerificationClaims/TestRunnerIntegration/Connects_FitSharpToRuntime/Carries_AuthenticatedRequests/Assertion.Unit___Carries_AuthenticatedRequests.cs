// ◆ Intent only: where Carries_AuthenticatedRequests' once-owed server and payload cases now stand; no Fact here.

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    // [Constraint] The server retirement cases (failed setup retires a still-connected peer; healthy serving
    //   retirement closes nothing until peer end) and the wake cases (onRequest and AnswerTimeout call
    //   IRunnerConnection.NotifyReplyQueued after TryAnswerFirst answered First, and only then) are
    //   RuntimeChannelServerUnitTest's. The payload cases (ActivationAcknowledged true and false reach
    //   RunActivationRequest.Predecessor unchanged against independently written literal vectors; a payload missing
    //   or truncated before the field is answered RunActivationStatus.Refused with RefusalExplanation.Invalid exactly
    //   and never dispatched; an Execute payload missing a typed line field is answered LineStatus.Refused exactly,
    //   never dispatched and never defaulted) are PayloadCodecUnitTest's and RuntimeChannelServerUnitTest's.
    internal sealed class Carries_AuthenticatedRequestsUnitTest
    {
    }
}
