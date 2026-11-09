//◆ Scope:        Carries bounded fixture request-reply exchanges over authenticated transport.
//◆ Best-known arts: request-reply; correlation identity.
//◇ Minimal sufficiency: one transport exchange; no automatic replay of uncertain work.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    //◆ Invariant:    Send carries bounded payload bytes unchanged, including the encoded predecessor acknowledgement.

    //◆ Meaning:
    //◆   From:       Connect after its first attempted connection.
    //◆   Warrants:   Connected only while that attempt connected and the client has not ended. Otherwise Unavailable.

    //◆ Duty:
    //◆   Actor:      Channel client.
    //◆   Do:         Write one envelope. Refuse a locally over-bound request before writing. Drop any decoded reply
    //◆               with a different request ID and keep reading under the same cut. Return the matching host status
    //◆               and payload unchanged.

    //◆ Meaning:
    //◆   From:       An expired transport operation or an ended exchange.
    //◆   Warrants:   Transport Expired answers Expired. Another transport end answers Cancelled if the caller withdrew,
    //◆               otherwise Disconnected.

    //◆ Duty:
    //◆   When:       A read returns an over-bound frame or a malformed reply envelope.
    //◆   Actor:      Channel client.
    //◆   Do:         Answer Disconnected and close Send admission. The request might already have reached dispatch.
    internal sealed class RuntimeChannelClient : IChannelClient
    {
        private readonly ITransport _transport;
        private readonly int _maxFrameBytes;
        private bool _attempted;
        private bool _connected;
        private bool _ended;

        internal RuntimeChannelClient(ITransport transport, int maxFrameBytes)
        {
            _transport = transport;
            _maxFrameBytes = maxFrameBytes;
        }

        public ChannelConnectAnswer Connect(ChannelBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            if (_attempted) return _connected && !_ended ? ChannelConnectAnswer.Connected : ChannelConnectAnswer.Unavailable;
            if (_ended) return ChannelConnectAnswer.Unavailable;
            if (binding == null || binding.Bootstrap == null || binding.Host == null) return ChannelConnectAnswer.Refused;
            _attempted = true;
            TransportOutcome made = _transport.Connect(binding.Bootstrap.Endpoint, binding.Host, binding.Bootstrap.Credential, cut, cancellation);
            switch (made.Status)
            {
                case TransportStatus.Done:
                    _connected = true;
                    return ChannelConnectAnswer.Connected;
                case TransportStatus.Refused:
                    return ChannelConnectAnswer.Refused;
                case TransportStatus.Expired:
                    return ChannelConnectAnswer.Expired;
                default:
                    return cancellation.IsCancellationRequested ? ChannelConnectAnswer.Cancelled : ChannelConnectAnswer.Unavailable;
            }
        }

        public ChannelReply Send(ChannelFrame request, MonotonicCut cut, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (!_connected || _ended) return Ended(ChannelReplyStatus.Disconnected, request);
            ImmutableArray<byte> frame = ChannelEnvelope.EncodeRequest(request);
            if (frame.Length > _maxFrameBytes) return Ended(ChannelReplyStatus.OverBound, request);
            TransportOutcome written = _transport.Write(frame, cut, cancellation);
            if (request.Kind == ChannelFrameKind.Retire)
            {
                _ended = true;
                return Ended(written.Status == TransportStatus.Done ? ChannelReplyStatus.Disconnected : Failure(written.Status, cancellation), request);
            }
            if (written.Status != TransportStatus.Done) return Ended(Failure(written.Status, cancellation), request);
            while (true)
            {
                TransportRead read = _transport.Read(_maxFrameBytes, cut, cancellation);
                if (read.Status == TransportStatus.OverBound)
                {
                    _ended = true;
                    return Ended(ChannelReplyStatus.Disconnected, request);
                }
                if (read.Status != TransportStatus.Done) return Ended(Failure(read.Status, cancellation), request);
                ChannelReply reply = ChannelEnvelope.DecodeReply(read.Frame);
                if (reply == null)
                {
                    _ended = true;
                    return Ended(ChannelReplyStatus.Disconnected, request);
                }
                if (string.Equals(reply.RequestId, request.RequestId)) return reply;
            }
        }

        public ChannelCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
        {
            _ended = true;
            return _transport.Close(cut, cancellation) == TransportCloseStatus.Closed ? ChannelCloseAnswer.Closed : ChannelCloseAnswer.Owed;
        }

        private static ChannelReplyStatus Failure(TransportStatus status, CancellationToken cancellation)
        {
            if (status == TransportStatus.Expired) return ChannelReplyStatus.Expired;
            return cancellation.IsCancellationRequested ? ChannelReplyStatus.Cancelled : ChannelReplyStatus.Disconnected;
        }

        private static ChannelReply Ended(ChannelReplyStatus status, ChannelFrame request)
        {
            return new ChannelReply(status, request.RequestId, default(ImmutableArray<byte>));
        }
    }
}
