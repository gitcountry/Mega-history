//◆ Scope:        Checks one open request, first-answer ownership, two queued sends and closure.
//◆ Best-known arts: state-transition tests; bounded-queue invariants.
//◇ Minimal sufficiency: one connection's state; no server or transport simulation.
using System;
using System.Collections.Immutable;
using System.Linq;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests;
using Xunit;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    public sealed class OutstandingRequestsUnitTest
    {
        private static readonly MonotonicCut RefusalCut = new MonotonicCut(100, TimeSpan.FromSeconds(1));
        private static readonly MonotonicCut AnswerCut = new MonotonicCut(200, TimeSpan.FromSeconds(2));
        private static readonly MonotonicCut TimeoutCut = new MonotonicCut(300, TimeSpan.FromSeconds(3));

        private static ChannelReply Reply(string id, byte value)
        {
            return new ChannelReply(ChannelReplyStatus.Answered, id, ImmutableArray.Create(value));
        }

        [Fact]
        public void Open_AdmitsOneRequest_RefusesTheNextBusyWithOneQueuedOverBound_ThenFull()
        {
            var requests = new OutstandingRequests();
            Assert.Equal(RequestAdmission.Admitted, requests.Open("a", RefusalCut));
            Assert.Equal(RequestAdmission.Busy, requests.Open("b", RefusalCut));
            Assert.Equal(RequestAdmission.Full, requests.Open("c", RefusalCut));
            QueuedReply refusal;
            Assert.True(requests.TryDequeueSend(out refusal));
            Assert.Equal(ChannelReplyStatus.OverBound, refusal.Reply.Status);
            Assert.Equal("b", refusal.Reply.RequestId);
            Assert.False(refusal.Reply.Payload.IsDefault);
            Assert.Empty(refusal.Reply.Payload);
            Assert.Equal(RefusalCut.EntryTimestamp, refusal.Cut.EntryTimestamp);
            Assert.Equal(RefusalCut.Bound, refusal.Cut.Bound);
            QueuedReply none;
            Assert.False(requests.TryDequeueSend(out none));
            Assert.Equal(RequestAdmission.Busy, requests.Open("d", RefusalCut));
        }

        [Fact]
        public void TryAnswerFirst_FirstAnswerWins_LaterOnesAreAlreadyAnswered_OtherIdsNoOutstanding()
        {
            var requests = new OutstandingRequests();
            Assert.Equal(AnswerAdmission.NoOutstanding, requests.TryAnswerFirst("a", Reply("a", 1), AnswerCut));
            requests.Open("a", RefusalCut);
            Assert.Equal(AnswerAdmission.First, requests.TryAnswerFirst("a", Reply("a", 1), TimeoutCut));
            Assert.Equal(AnswerAdmission.AlreadyAnswered, requests.TryAnswerFirst("a", Reply("a", 2), AnswerCut));
            Assert.Equal(AnswerAdmission.NoOutstanding, requests.TryAnswerFirst("z", Reply("z", 3), AnswerCut));
            QueuedReply answer;
            Assert.True(requests.TryDequeueSend(out answer));
            Assert.Equal(new byte[] { 1 }, answer.Reply.Payload.ToArray());
            Assert.Equal(TimeoutCut.EntryTimestamp, answer.Cut.EntryTimestamp);
            Assert.Equal(AnswerAdmission.AlreadyAnswered, requests.TryAnswerFirst("a", Reply("a", 4), AnswerCut));
            QueuedReply none;
            Assert.False(requests.TryDequeueSend(out none));
        }

        [Fact]
        public void TryDequeueSend_TakesEntriesInArrivalOrder_AndTakingTheAnswerEndsTheOpenRequest()
        {
            var requests = new OutstandingRequests();
            requests.Open("a", RefusalCut);
            Assert.Equal(RequestAdmission.Busy, requests.Open("b", RefusalCut));
            requests.TryAnswerFirst("a", Reply("a", 7), AnswerCut);
            Assert.Equal(RequestAdmission.Full, requests.Open("c", RefusalCut));
            QueuedReply first, second;
            Assert.True(requests.TryDequeueSend(out first));
            Assert.Equal("b", first.Reply.RequestId);
            Assert.Equal(RequestAdmission.Busy, requests.Open("c", RefusalCut));
            Assert.True(requests.TryDequeueSend(out second));
            Assert.Equal("a", second.Reply.RequestId);
            Assert.Equal(ChannelReplyStatus.Answered, second.Reply.Status);
            Assert.Equal(RequestAdmission.Admitted, requests.Open("d", RefusalCut));
        }

        [Fact]
        public void TryBeginDispatch_AnswersTrueOnceForTheOpenRequest_AndNeverAfterItsAnswerWon()
        {
            var requests = new OutstandingRequests();
            Assert.False(requests.TryBeginDispatch("a"));
            requests.Open("a", RefusalCut);
            Assert.False(requests.TryBeginDispatch("other"));
            Assert.True(requests.TryBeginDispatch("a"));
            Assert.False(requests.TryBeginDispatch("a"));
            QueuedReply taken;
            requests.TryAnswerFirst("a", Reply("a", 1), AnswerCut);
            requests.TryDequeueSend(out taken);
            requests.FinishDispatch("a");
            Assert.Equal(RequestAdmission.Admitted, requests.Open("b", RefusalCut));
            requests.TryAnswerFirst("b", Reply("b", 2), TimeoutCut);
            Assert.False(requests.TryBeginDispatch("b"));
        }

        [Fact]
        public void Open_StaysBusyUntilTheTakenAnswersBegunDispatchReturns_ButAnUndispatchedAnswerFreesItAtOnce()
        {
            var requests = new OutstandingRequests();
            QueuedReply taken;
            requests.Open("a", RefusalCut);
            Assert.True(requests.TryBeginDispatch("a"));
            Assert.Equal(AnswerAdmission.First, requests.TryAnswerFirst("a", Reply("a", 1), TimeoutCut));
            Assert.True(requests.TryDequeueSend(out taken));
            Assert.Equal(RequestAdmission.Busy, requests.Open("b", RefusalCut));
            Assert.Equal(AnswerAdmission.AlreadyAnswered, requests.TryAnswerFirst("a", Reply("a", 2), AnswerCut));
            requests.FinishDispatch("other");
            requests.TryDequeueSend(out taken);
            Assert.Equal(RequestAdmission.Busy, requests.Open("c", RefusalCut));
            Assert.True(requests.TryDequeueSend(out taken));
            Assert.Equal("c", taken.Reply.RequestId);
            requests.FinishDispatch("a");
            Assert.Equal(RequestAdmission.Admitted, requests.Open("d", RefusalCut));
            Assert.Equal(AnswerAdmission.First, requests.TryAnswerFirst("d", Reply("d", 3), TimeoutCut));
            Assert.True(requests.TryDequeueSend(out taken));
            Assert.Equal("d", taken.Reply.RequestId);
            Assert.False(requests.TryBeginDispatch("d"));
            Assert.Equal(RequestAdmission.Admitted, requests.Open("e", RefusalCut));
        }

        [Fact]
        public void RecordWrite_RecordsTheTakenEntrysOutcomeOnly()
        {
            var requests = new OutstandingRequests();
            TransportStatus outcome;
            requests.Open("a", RefusalCut);
            requests.TryAnswerFirst("a", Reply("a", 1), AnswerCut);
            requests.RecordWrite("a", TransportStatus.Done);
            Assert.False(requests.TryReadWrite("a", out outcome));
            QueuedReply taken;
            requests.TryDequeueSend(out taken);
            requests.RecordWrite("other", TransportStatus.Done);
            Assert.False(requests.TryReadWrite("a", out outcome));
            requests.RecordWrite("a", TransportStatus.Expired);
            Assert.True(requests.TryReadWrite("a", out outcome));
            Assert.Equal(TransportStatus.Expired, outcome);
        }

        [Fact]
        public void Close_LatchesClosure_RefusesAdmissionAnswersAndQueuedSends()
        {
            var requests = new OutstandingRequests();
            Assert.False(requests.IsClosed);
            requests.Open("a", RefusalCut);
            requests.Open("b", RefusalCut);
            requests.TryAnswerFirst("a", Reply("a", 1), AnswerCut);
            requests.Close();
            Assert.True(requests.IsClosed);
            QueuedReply none;
            Assert.False(requests.TryDequeueSend(out none));
            Assert.Equal(RequestAdmission.Closed, requests.Open("c", RefusalCut));
            Assert.Equal(AnswerAdmission.ChannelGone, requests.TryAnswerFirst("a", Reply("a", 2), AnswerCut));
            Assert.False(requests.TryBeginDispatch("c"));
            Assert.True(requests.IsClosed);
        }
    }
}
