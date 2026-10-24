// ◆ The fixture side's one request-reply path over the authenticated channel.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    public interface IChannelClient
    {
        // [Constraint] once before Send, connect this launch's endpoint with its actual host identity and credential,
        //   within the original cut/token. Partial setup remains the transport's own and is joined by Close, even when
        //   no application frame was sent. Failure never resends an uncertain application request or relaunches the
        //   host.
        ChannelConnectAnswer Connect(ChannelBinding binding, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] Precondition: Connected; one request in flight per fixture; a request whose send may have
        //   reached the host is never resent.
        ChannelReply Send(ChannelFrame request, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] Precondition: the fixture is a serial owner: Close is never called concurrently with its own
        //   Send.
        // [Constraint] the connection's exit through ITransport.Close within the caller's own cut and token: Closed
        //   when the transport answers Closed, Owed when it answers Acting (a native operation an earlier Send left at
        //   its cut still acts; the transport releases it by itself). A later Send answers Disconnected. Idempotent: a
        //   repeated Close observes again.
        ChannelCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation);
    }
}
