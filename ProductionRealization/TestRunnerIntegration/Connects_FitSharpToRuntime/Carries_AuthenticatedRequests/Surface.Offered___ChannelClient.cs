//◆ Scope: Carries one correlated fixture exchange over authenticated transport.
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
        //◆   Covers:     This connection attempt and its correlated exchanges.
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
        //◆ BoundInference:
        //◆   From:       A completed Retire write.
        //◆   Warrants:   The client sent the abandonment frame and accepts no later Send.
        //◆   LeavesOpen: Whether the host received it. The host reports loss on receipt or observed transport end.
        ChannelReply Send(ChannelFrame request, MonotonicCut cut, CancellationToken cancellation);

        //◆ Precondition: The fixture calls Close serially with Send.
        //◆ BoundInference:
        //◆   From:       Close returning Closed or Owed.
        //◆   Warrants:   Closed reflects the transport's completed close. Owed reflects an acting transport that
        //◆               retains its own cleanup duty. Repeated Close observes again under its new cut and token.
        //◆ Invariant:    After Close, later Send answers Disconnected.
        ChannelCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation);
    }
}
