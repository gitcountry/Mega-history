//◆ Records channel operations and answers non-Retire sends from queued replies.
//◆ Best-known arts: coherent channel test double.
//◇ Minimal sufficiency: performs no I/O; reply order is explicit.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    //◆ A Retire frame is one-way, so it is recorded and answered Disconnected without consuming a queued
    //◆  reply, as IChannelClient.Send declares. A Send with no queued reply fails the case.
    internal sealed class ScriptedChannel : IChannelClient
    {
        private readonly Queue<Func<ChannelFrame, ChannelReply>> _replies = new Queue<Func<ChannelFrame, ChannelReply>>();
        internal readonly List<ChannelFrame> Sent = new List<ChannelFrame>();
        internal readonly List<MonotonicCut> SendCuts = new List<MonotonicCut>();
        internal ChannelConnectAnswer ConnectAnswer = ChannelConnectAnswer.Connected;
        internal ChannelCloseAnswer CloseAnswer = ChannelCloseAnswer.Closed;
        internal ChannelBinding ConnectBinding;
        internal MonotonicCut ConnectCut;
        internal int ConnectCalls;
        internal int CloseCalls;
        internal int SentBeforeFirstClose = -1;

        internal void Queue(Func<ChannelFrame, ChannelReply> reply)
        {
            _replies.Enqueue(reply);
        }

        internal int PendingReplies { get { return _replies.Count; } }

        public ChannelConnectAnswer Connect(ChannelBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            ConnectCalls++;
            ConnectBinding = binding;
            ConnectCut = cut;
            return ConnectAnswer;
        }

        public ChannelReply Send(ChannelFrame request, MonotonicCut cut, CancellationToken cancellation)
        {
            Sent.Add(request);
            SendCuts.Add(cut);
            if (request.Kind == ChannelFrameKind.Retire) return new ChannelReply(ChannelReplyStatus.Disconnected, request.RequestId, default(ImmutableArray<byte>));
            if (_replies.Count == 0) throw new InvalidOperationException("no scripted reply for a " + request.Kind + " frame");
            return _replies.Dequeue()(request);
        }

        public ChannelCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
        {
            if (CloseCalls == 0) SentBeforeFirstClose = Sent.Count;
            CloseCalls++;
            return CloseAnswer;
        }
    }
}
