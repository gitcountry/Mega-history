// ◆ Fixture side: bounded request-reply over the authenticated transport.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    // [Constraint] Protocol: one Send at a time over the connection it made. Close maps ITransport.Close within its
    //   cut: Closed to Closed, Acting to Owed; it owns no native work and never reports Closed while the transport
    //   answers Acting.
    // [Constraint] Send carries the frame's payload bytes unchanged within the frame bound: it adds, drops, defaults
    //   or rewrites no field, so an Activate frame's predecessor acknowledgement reaches the server exactly as the
    //   fixture encoded it.
    internal sealed class RuntimeChannelClient : IChannelClient
    {
        internal RuntimeChannelClient(ITransport transport, int maxFrameBytes) { throw new NotImplementedException(); }
        public ChannelConnectAnswer Connect(ChannelBinding binding, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public ChannelReply Send(ChannelFrame request, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public ChannelCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
