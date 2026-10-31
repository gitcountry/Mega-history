//◆ Carries one correlated fixture exchange over authenticated transport.
//◆ Best-known arts: request-reply; explicit uncertainty.
//◇ Minimal sufficiency: no automatic replay after a lost answer.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    public interface IChannelClient
    {
        //◆ once before Send, connect this launch's endpoint with its actual host identity and credential,
        //◆  within the original cut/token. Partial setup remains the transport's own and is joined by Close, even when
        //◆  no application frame was sent. Failure never resends an uncertain application request or relaunches the
        //◆  host.
        ChannelConnectAnswer Connect(ChannelBinding binding, MonotonicCut cut, CancellationToken cancellation);

        //◆ Precondition: Connected; one request in flight per fixture; a request whose send may have
        //◆  reached the host is never resent.
        //◆ A Retire frame is one-way: Send writes it within the cut and reads nothing. A completed write
        //◆  answers Disconnected, meaning this client ended the channel by declaration; the host treats it exactly as
        //◆  the peer's end. A failed or prevented write (Expired, Cancelled, Disconnected) is the same channel loss for
        //◆  the host once the transport ends, so a caller need not tell the two apart. Either way every later Send
        //◆  answers Disconnected without writing. Every other frame kind is answered by its reply.
        ChannelReply Send(ChannelFrame request, MonotonicCut cut, CancellationToken cancellation);

        //◆ Precondition: the fixture is a serial owner: Close is never called concurrently with its own
        //◆  Send.
        //◆ the connection's exit through ITransport.Close within the caller's own cut and token: Closed
        //◆  when the transport answers Closed, Owed when it answers Acting (a native operation an earlier Send left at
        //◆  its cut still acts; the transport releases it by itself). A later Send answers Disconnected. Idempotent: a
        //◆  repeated Close observes again.
        ChannelCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation);
    }
}
