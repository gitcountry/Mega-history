// ◆ Fixture side: bounded request-reply over the authenticated transport.
using System;
using System.Collections.Immutable;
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
    // [Constraint] Protocol: Connect is attempted once; a later Connect only reports it (Connected, else Unavailable).
    //   Send writes one ChannelEnvelope request (OverBound before any write when it exceeds the frame bound) and reads
    //   until the reply with the request's own id: a reply for another id is the late answer of an earlier Send that
    //   ended at its cut, and is dropped. The reply's status and payload come back as the host wrote them (Answered,
    //   OverBound for a host Busy, or Undelivered, each unchanged, never remapped). OverBound is answered only by
    //   that local refusal before any write and by a decoded host Busy. After the write, a transport Expired answers
    //   Expired and any other end Cancelled when the caller's token was cancelled, otherwise Disconnected; a read that
    //   met an over-bound frame, or an undecodable reply (a host-forbidden or undeclared tag included), answers
    //   Disconnected and ends later Sends: the request may have been dispatched, so it is never Busy and never safe to
    //   replay.
    //   A Retire frame is one-way (IChannelClient.Send): it is written and never read for; a completed write
    //   answers Disconnected and, like any Retire write, ends later Sends.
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
