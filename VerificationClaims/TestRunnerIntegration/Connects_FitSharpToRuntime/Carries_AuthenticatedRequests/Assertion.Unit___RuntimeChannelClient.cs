//◆ Scope: Checks exact request bytes, reply matching, outcome translation and channel exit.
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests;
using Xunit;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    public sealed class RuntimeChannelClientUnitTest
    {
        private static readonly MonotonicCut Cut = new MonotonicCut(5000, TimeSpan.FromSeconds(9));
        private static readonly ProcessRef Host = new ProcessRef(4242, new DateTimeOffset(2026, 10, 25, 12, 0, 0, TimeSpan.Zero), null);
        private static readonly ChannelBinding Binding = new ChannelBinding(new LaunchBootstrap("pipe-c5-client", "credential-c5", "digest-c5"), Host);

        //◇ CiteReliedOnFact:
        //◇   Source:     Hand-written matching reply.
        //◇   Fact:       Answered (0), ID r1, payload 10 20.
        private static readonly byte[] AnsweredR1 = { 0x00, 0x02, 0x00, 0x00, 0x00, 0x72, 0x00, 0x31, 0x00, 0x02, 0x00, 0x00, 0x00, 0x10, 0x20 };
        //◇ CiteReliedOnFact:
        //◇   Source:     Hand-written different-ID reply.
        //◇   Fact:       Answered (0), ID r0, payload 99. This case supplies it as a prior request's answer.
        private static readonly byte[] AnsweredR0 = { 0x00, 0x02, 0x00, 0x00, 0x00, 0x72, 0x00, 0x30, 0x00, 0x01, 0x00, 0x00, 0x00, 0x99 };

        private static ChannelFrame ExecuteR1()
        {
            return new ChannelFrame(ChannelFrameKind.Execute, "r1", ImmutableArray.Create<byte>(0xAA, 0x00, 0xFF));
        }

        private static ChannelFrame Payloaded(int payloadBytes)
        {
            return new ChannelFrame(ChannelFrameKind.Execute, "r1",
                ImmutableArray.CreateRange(Enumerable.Range(0, payloadBytes).Select(at => (byte)(at % 251))));
        }

        private static RuntimeChannelClient Connected(ScriptedTransport transport, int maxFrameBytes = 4096)
        {
            var client = new RuntimeChannelClient(transport, maxFrameBytes);
            Assert.Equal(ChannelConnectAnswer.Connected, client.Connect(Binding, Cut, CancellationToken.None));
            return client;
        }

        [Fact]
        public void Connect_UsesTheBindingsEndpointHostAndCredentialWithTheCallersCut_Once()
        {
            var transport = new ScriptedTransport();
            var client = new RuntimeChannelClient(transport, 4096);
            using (var source = new CancellationTokenSource())
            {
                Assert.Equal(ChannelConnectAnswer.Connected, client.Connect(Binding, Cut, source.Token));
                Assert.Equal("pipe-c5-client", transport.ConnectEndpoint);
                Assert.Same(Host, transport.ConnectPeer);
                Assert.Equal("credential-c5", transport.ConnectCredential);
                Assert.Equal(Cut.EntryTimestamp, transport.ConnectCut.EntryTimestamp);
                Assert.Equal(Cut.Bound, transport.ConnectCut.Bound);
                Assert.Equal(source.Token, transport.ConnectToken);
                Assert.Equal(ChannelConnectAnswer.Connected, client.Connect(Binding, Cut, source.Token));
                Assert.Equal(1, transport.ConnectCalls);
            }
        }

        [Fact]
        public void Connect_MapsRefusedExpiredCancelledAndUnavailable_AndNeverRetries()
        {
            var refused = new ScriptedTransport { ConnectAnswer = TransportStatus.Refused };
            var client = new RuntimeChannelClient(refused, 4096);
            Assert.Equal(ChannelConnectAnswer.Refused, client.Connect(Binding, Cut, CancellationToken.None));
            Assert.Equal(ChannelConnectAnswer.Unavailable, client.Connect(Binding, Cut, CancellationToken.None));
            Assert.Equal(1, refused.ConnectCalls);
            Assert.Equal(ChannelReplyStatus.Disconnected, client.Send(ExecuteR1(), Cut, CancellationToken.None).Status);
            Assert.Empty(refused.Written);
            Assert.Equal(ChannelConnectAnswer.Expired, new RuntimeChannelClient(new ScriptedTransport { ConnectAnswer = TransportStatus.Expired }, 4096).Connect(Binding, Cut, CancellationToken.None));
            Assert.Equal(ChannelConnectAnswer.Unavailable, new RuntimeChannelClient(new ScriptedTransport { ConnectAnswer = TransportStatus.Disconnected }, 4096).Connect(Binding, Cut, CancellationToken.None));
            using (var source = new CancellationTokenSource())
            {
                source.Cancel();
                Assert.Equal(ChannelConnectAnswer.Cancelled, new RuntimeChannelClient(new ScriptedTransport { ConnectAnswer = TransportStatus.Disconnected }, 4096).Connect(Binding, Cut, source.Token));
            }
        }

        [Fact]
        public void Send_WritesTheLiteralEnvelope_AndReturnsTheMatchingReplyAsWritten()
        {
            var transport = new ScriptedTransport();
            RuntimeChannelClient client = Connected(transport);
            transport.QueueRead(TransportStatus.Done, AnsweredR1);
            ChannelReply reply = client.Send(ExecuteR1(), Cut, CancellationToken.None);
            Assert.Equal(new[] { ChannelVectors.ExecuteR1 }, transport.Written);
            Assert.Equal(Cut.EntryTimestamp, transport.WriteCuts[0].EntryTimestamp);
            Assert.Equal(ChannelReplyStatus.Answered, reply.Status);
            Assert.Equal("r1", reply.RequestId);
            Assert.Equal(new byte[] { 0x10, 0x20 }, reply.Payload.ToArray());
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     Hand-written reply.
        //◇   Fact:       Undelivered (5), ID r1, absent payload (-1).
        [Fact]
        public void Send_ReturnsAHostUndeliveredReplyUnchanged_NeverRemapped_AndLaterSendsStillWork()
        {
            var transport = new ScriptedTransport();
            RuntimeChannelClient client = Connected(transport);
            transport.QueueRead(TransportStatus.Done, new byte[] { 0x05, 0x02, 0x00, 0x00, 0x00, 0x72, 0x00, 0x31, 0x00, 0xFF, 0xFF, 0xFF, 0xFF });
            ChannelReply reply = client.Send(ExecuteR1(), Cut, CancellationToken.None);
            Assert.Equal(ChannelReplyStatus.Undelivered, reply.Status);
            Assert.Equal("r1", reply.RequestId);
            Assert.True(reply.Payload.IsDefault);
            transport.QueueRead(TransportStatus.Done, AnsweredR1);
            Assert.Equal(ChannelReplyStatus.Answered, client.Send(ExecuteR1(), Cut, CancellationToken.None).Status);
            Assert.Equal(2, transport.Written.Length);
        }

        [Fact]
        public void Send_DropsALateReplyForAnotherId_AndReturnsItsOwn()
        {
            var transport = new ScriptedTransport();
            RuntimeChannelClient client = Connected(transport);
            transport.QueueRead(TransportStatus.Done, AnsweredR0);
            transport.QueueRead(TransportStatus.Done, AnsweredR1);
            ChannelReply reply = client.Send(ExecuteR1(), Cut, CancellationToken.None);
            Assert.Equal("r1", reply.RequestId);
            Assert.Equal(new byte[] { 0x10, 0x20 }, reply.Payload.ToArray());
            Assert.Equal(2, transport.ReadCalls);
            Assert.Single(transport.Written);
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     Hand-written request.
        //◇   Fact:       Retire (5), ID r9, absent payload (-1).
        private static readonly byte[] RetireR9 = { 0x05, 0x02, 0x00, 0x00, 0x00, 0x72, 0x00, 0x39, 0x00, 0xFF, 0xFF, 0xFF, 0xFF };

        private static ChannelFrame RetireFrame()
        {
            return new ChannelFrame(ChannelFrameKind.Retire, "r9", default(ImmutableArray<byte>));
        }

        [Fact]
        public void Send_WritesARetireFrameOnce_ReadsNothing_AnswersDisconnected_AndEndsLaterSendsWithoutWriting()
        {
            var transport = new ScriptedTransport();
            RuntimeChannelClient client = Connected(transport);
            transport.QueueRead(TransportStatus.Done, AnsweredR1);
            ChannelReply retired = client.Send(RetireFrame(), Cut, CancellationToken.None);
            Assert.Equal(ChannelReplyStatus.Disconnected, retired.Status);
            Assert.Equal("r9", retired.RequestId);
            Assert.True(retired.Payload.IsDefault);
            Assert.Equal(new[] { RetireR9 }, transport.Written);
            Assert.Equal(0, transport.ReadCalls);
            Assert.Equal(1, transport.PendingReads);
            Assert.Equal(ChannelReplyStatus.Disconnected, client.Send(ExecuteR1(), Cut, CancellationToken.None).Status);
            Assert.Single(transport.Written);
            Assert.Equal(0, transport.ReadCalls);
        }

        [Fact]
        public void Send_ARetireFrameWhoseWriteExpires_AnswersExpired_ReadsNothing_AndStillEndsLaterSends()
        {
            var transport = new ScriptedTransport();
            RuntimeChannelClient client = Connected(transport);
            transport.QueueWriteAnswer(TransportStatus.Expired);
            Assert.Equal(ChannelReplyStatus.Expired, client.Send(RetireFrame(), Cut, CancellationToken.None).Status);
            Assert.Equal(0, transport.ReadCalls);
            Assert.Equal(ChannelReplyStatus.Disconnected, client.Send(ExecuteR1(), Cut, CancellationToken.None).Status);
            Assert.Single(transport.Written);
            Assert.Equal(ChannelCloseAnswer.Closed, client.Close(Cut, CancellationToken.None));
            Assert.Equal(1, transport.CloseCalls);
        }

        [Fact]
        public void Send_WhoseReadMeetsAnOverBoundFrameAfterTheWrite_AnswersDisconnected_NeverBusy_AndEndsLaterSends()
        {
            var transport = new ScriptedTransport();
            RuntimeChannelClient client = Connected(transport);
            transport.QueueRead(TransportStatus.OverBound, null);
            ChannelReply reply = client.Send(ExecuteR1(), Cut, CancellationToken.None);
            Assert.Equal(ChannelReplyStatus.Disconnected, reply.Status);
            Assert.Equal("r1", reply.RequestId);
            Assert.True(reply.Payload.IsDefault);
            Assert.Single(transport.Written);
            Assert.Equal(ChannelReplyStatus.Disconnected, client.Send(ExecuteR1(), Cut, CancellationToken.None).Status);
            Assert.Single(transport.Written);
        }

        [Fact]
        public void Send_InOneClient_APostWriteOverBoundReadEndsTheChannel_SoALaterRetireFrameWritesNothing()
        {
            var transport = new ScriptedTransport();
            RuntimeChannelClient client = Connected(transport);
            transport.QueueRead(TransportStatus.OverBound, null);
            Assert.Equal(ChannelReplyStatus.Disconnected, client.Send(ExecuteR1(), Cut, CancellationToken.None).Status);
            ChannelReply retired = client.Send(RetireFrame(), Cut, CancellationToken.None);
            Assert.Equal(ChannelReplyStatus.Disconnected, retired.Status);
            Assert.Equal(new[] { ChannelVectors.ExecuteR1 }, transport.Written);
            Assert.Equal(1, transport.ReadCalls);
            var healthy = new ScriptedTransport();
            RuntimeChannelClient other = Connected(healthy);
            healthy.QueueRead(TransportStatus.Done, AnsweredR1);
            Assert.Equal(ChannelReplyStatus.Answered, other.Send(ExecuteR1(), Cut, CancellationToken.None).Status);
            Assert.Equal(ChannelReplyStatus.Disconnected, other.Send(RetireFrame(), Cut, CancellationToken.None).Status);
            Assert.Equal(new[] { ChannelVectors.ExecuteR1, RetireR9 }, healthy.Written);
            Assert.Equal(1, healthy.ReadCalls);
            Assert.Equal(ChannelReplyStatus.Disconnected, other.Send(ExecuteR1(), Cut, CancellationToken.None).Status);
            Assert.Equal(2, healthy.Written.Length);
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     Hand-written Busy reply.
        //◇   Fact:       OverBound (2), ID r1, empty payload.
        [Fact]
        public void Send_ReturnsADecodedHostBusyAsOverBound_AndLaterSendsStillWork()
        {
            var transport = new ScriptedTransport();
            RuntimeChannelClient client = Connected(transport);
            transport.QueueRead(TransportStatus.Done, new byte[] { 0x02, 0x02, 0x00, 0x00, 0x00, 0x72, 0x00, 0x31, 0x00, 0x00, 0x00, 0x00, 0x00 });
            ChannelReply busy = client.Send(ExecuteR1(), Cut, CancellationToken.None);
            Assert.Equal(ChannelReplyStatus.OverBound, busy.Status);
            Assert.Equal("r1", busy.RequestId);
            Assert.Empty(busy.Payload);
            transport.QueueRead(TransportStatus.Done, AnsweredR1);
            Assert.Equal(ChannelReplyStatus.Answered, client.Send(ExecuteR1(), Cut, CancellationToken.None).Status);
            Assert.Equal(2, transport.Written.Length);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use exact whole-frame twins with a two-unit ID and 13 bytes of envelope.
        //◇   Because:    65,523 payload bytes fill the bound. 65,524 exceed it by one, so the refusal writes and reads
        //◇               nothing and leaves the next exchange usable.
        [Fact]
        public void Send_WritesAFrameFillingThePublishedBound_AndRefusesOneByteMoreWithoutWritingOrReading()
        {
            const int bound = 65536;
            const int envelopeOfATwoUnitId = 9 + 2 * 2;
            Assert.Equal(bound, ChannelFraming.MaximumFrameBytes);
            var transport = new ScriptedTransport();
            RuntimeChannelClient client = Connected(transport, ChannelFraming.MaximumFrameBytes);
            transport.QueueRead(TransportStatus.Done, AnsweredR1);
            Assert.Equal(ChannelReplyStatus.Answered, client.Send(Payloaded(bound - envelopeOfATwoUnitId), Cut, CancellationToken.None).Status);
            Assert.Single(transport.Written);
            Assert.Equal(bound, transport.Written[0].Length);
            Assert.Equal(1, transport.ReadCalls);
            ChannelReply over = client.Send(Payloaded(bound - envelopeOfATwoUnitId + 1), Cut, CancellationToken.None);
            Assert.Equal(ChannelReplyStatus.OverBound, over.Status);
            Assert.Equal("r1", over.RequestId);
            Assert.Single(transport.Written);
            Assert.Equal(1, transport.ReadCalls);
            transport.QueueRead(TransportStatus.Done, AnsweredR1);
            Assert.Equal(ChannelReplyStatus.Answered, client.Send(ExecuteR1(), Cut, CancellationToken.None).Status);
            Assert.Equal(2, transport.Written.Length);
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     The activation payload layout and the f1 whole-frame envelope.
        //◇   Fact:       32,715 UTF-16 units plus 95 payload bytes fit. The 13 envelope bytes exceed 65,536 by two.
        [Fact]
        public void Send_RefusesTheWholeActivationFrameWithoutWriting_WhenItsCodecPayloadStillFits()
        {
            const int bound = 65536;
            var codec = new PayloadCodec(bound);
            var request = new RunActivationRequest("near-bound",
                new ExternalReferences(new string('x', 32715), "t", "a"), false, TimeSpan.Zero, false, 0, Host,
                new RunnerPredecessor(PredecessorStanding.None, null, null, null, false, null), Cut);
            ImmutableArray<byte> payload = codec.EncodeActivate(request);
            Assert.False(payload.IsDefault);
            Assert.Equal(65525, payload.Length);
            var transport = new ScriptedTransport();
            RuntimeChannelClient client = Connected(transport, bound);
            Assert.Equal(ChannelReplyStatus.OverBound, client.Send(
                new ChannelFrame(ChannelFrameKind.Activate, "f1", payload), Cut, CancellationToken.None).Status);
            Assert.Empty(transport.Written);
            Assert.Equal(0, transport.ReadCalls);
        }

        [Fact]
        public void Send_AnswersExpiredAndNeverResends_WhenItsWriteExpired()
        {
            var transport = new ScriptedTransport();
            RuntimeChannelClient client = Connected(transport);
            transport.QueueWriteAnswer(TransportStatus.Expired);
            Assert.Equal(ChannelReplyStatus.Expired, client.Send(ExecuteR1(), Cut, CancellationToken.None).Status);
            Assert.Single(transport.Written);
            Assert.Equal(0, transport.ReadCalls);
        }

        [Fact]
        public void Send_MapsReadEnds_ExpiredOverBoundCancelledAndDisconnected()
        {
            var expired = new ScriptedTransport();
            expired.QueueRead(TransportStatus.Expired, null);
            Assert.Equal(ChannelReplyStatus.Expired, Connected(expired).Send(ExecuteR1(), Cut, CancellationToken.None).Status);
            var overBound = new ScriptedTransport();
            overBound.QueueRead(TransportStatus.OverBound, null);
            Assert.Equal(ChannelReplyStatus.Disconnected, Connected(overBound).Send(ExecuteR1(), Cut, CancellationToken.None).Status);
            var disconnected = new ScriptedTransport();
            disconnected.QueueRead(TransportStatus.Disconnected, null);
            Assert.Equal(ChannelReplyStatus.Disconnected, Connected(disconnected).Send(ExecuteR1(), Cut, CancellationToken.None).Status);
            var cancelled = new ScriptedTransport();
            RuntimeChannelClient client = Connected(cancelled);
            using (var source = new CancellationTokenSource())
            {
                source.Cancel();
                Assert.Equal(ChannelReplyStatus.Cancelled, client.Send(ExecuteR1(), Cut, source.Token).Status);
            }
        }

        [Fact]
        public void Send_AnswersDisconnectedAndEndsLaterSends_WhenTheReplyCannotBeDecoded()
        {
            var transport = new ScriptedTransport();
            RuntimeChannelClient client = Connected(transport);
            transport.QueueRead(TransportStatus.Done, new byte[] { 0x00, 0x02, 0x00 });
            Assert.Equal(ChannelReplyStatus.Disconnected, client.Send(ExecuteR1(), Cut, CancellationToken.None).Status);
            Assert.Equal(ChannelReplyStatus.Disconnected, client.Send(ExecuteR1(), Cut, CancellationToken.None).Status);
            Assert.Single(transport.Written);
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     Hand-written malformed host reply.
        //◇   Fact:       Expired (3), ID r1, empty payload. Only the client may produce this tag as a local status.
        [Fact]
        public void Send_AnswersDisconnectedNotExpired_WhenTheHostWritesTheClientsLocalOutcomeTag()
        {
            var transport = new ScriptedTransport();
            RuntimeChannelClient client = Connected(transport);
            transport.QueueRead(TransportStatus.Done, new byte[] { 0x03, 0x02, 0x00, 0x00, 0x00, 0x72, 0x00, 0x31, 0x00, 0x00, 0x00, 0x00, 0x00 });
            Assert.Equal(ChannelReplyStatus.Disconnected, client.Send(ExecuteR1(), Cut, CancellationToken.None).Status);
            Assert.Equal(ChannelReplyStatus.Disconnected, client.Send(ExecuteR1(), Cut, CancellationToken.None).Status);
            Assert.Single(transport.Written);
        }

        [Fact]
        public void Close_MapsTransportClosedAndActing_ObservesAgain_AndEndsSends()
        {
            var transport = new ScriptedTransport();
            RuntimeChannelClient client = Connected(transport);
            transport.QueueCloseAnswer(TransportCloseStatus.Acting);
            transport.QueueCloseAnswer(TransportCloseStatus.Closed);
            Assert.Equal(ChannelCloseAnswer.Owed, client.Close(Cut, CancellationToken.None));
            Assert.Equal(ChannelCloseAnswer.Closed, client.Close(Cut, CancellationToken.None));
            Assert.Equal(2, transport.CloseCalls);
            Assert.Equal(ChannelReplyStatus.Disconnected, client.Send(ExecuteR1(), Cut, CancellationToken.None).Status);
            Assert.Empty(transport.Written);
            Assert.Equal(ChannelCloseAnswer.Closed, new RuntimeChannelClient(new ScriptedTransport(), 4096).Close(Cut, CancellationToken.None));
        }
    }
}
