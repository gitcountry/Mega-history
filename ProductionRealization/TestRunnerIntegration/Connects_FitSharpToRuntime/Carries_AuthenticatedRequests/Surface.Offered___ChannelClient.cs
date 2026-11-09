//◆ Scope:        Carries one correlated fixture exchange over authenticated transport.
//◆ Best-known arts: request-reply; explicit uncertainty.
//◇ Minimal sufficiency: no automatic replay after a lost answer.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    public interface IChannelClient
    {
        //◆ Duty:
        //◆   When:       Before the first Send.
        //◆   Actor:      Fixture.
        //◆   Do:         Connect to this launch's endpoint using the actual host identity and credential under the
        //◆               original cut and token. Close observes any partial setup, even if no application frame was
        //◆               sent.

        //◆ Scope:
        //◆   Owns:       This connection attempt and its correlated exchanges.
        //◆   Excludes:   Automatic replay of uncertain requests or relaunch of the host.
        ChannelConnectAnswer Connect(ChannelBinding binding, MonotonicCut cut, CancellationToken cancellation);

        //◆ Precondition: Connected and one outstanding request per fixture.

        //◆ Duty:
        //◆   When:       A request may have reached the host.
        //◆   Actor:      Fixture.
        //◆   Do:         Leave the request unreplayed.

        //◆ Duty:
        //◆   When:       Sending Retire.
        //◆   Actor:      Channel client.
        //◆   Do:         Write under the cut without reading a reply. Return Disconnected for a completed write and
        //◆               close further Send admission even if the write expires, is cancelled or fails.

        //◆ Meaning:
        //◆   From:       Retire written or transport subsequently ends.
        //◆   Warrants:   The host treats the declaration or transport end as peer-channel loss.
        ChannelReply Send(ChannelFrame request, MonotonicCut cut, CancellationToken cancellation);

        //◆ Precondition: The fixture calls Close serially with Send.

        //◆ Meaning:
        //◆   From:       Close returning Closed or Owed.
        //◆   Warrants:   Closed reflects the transport's completed close. Owed reflects an acting transport that
        //◆               retains its own cleanup duty. Repeated Close observes again under its new cut and token.

        //◆ Invariant:    After Close, later Send answers Disconnected.
        ChannelCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation);
    }
}
