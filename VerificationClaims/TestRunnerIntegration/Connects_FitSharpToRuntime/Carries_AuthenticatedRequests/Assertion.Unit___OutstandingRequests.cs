//◆ Scope: Checks one open request, its dispatched operation, first-answer ownership, two queued sends and closure.
//◆ Best-known arts: state-transition tests; bounded-queue invariants.
//◇ Minimal sufficiency: one connection's state; no server or transport simulation.
using System;
using System.Collections.Immutable;
using System.Linq;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests;
using Xunit;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    public sealed class OutstandingRequestsUnitTest
    {
        private static readonly MonotonicCut RefusalCut = new MonotonicCut(100, TimeSpan.FromSeconds(1));
        private static readonly MonotonicCut AnswerCut = new MonotonicCut(200, TimeSpan.FromSeconds(2));
        private static readonly MonotonicCut TimeoutCut = new MonotonicCut(300, TimeSpan.FromSeconds(3));

        private static readonly ExecutionBinding Dispatched = new ExecutionBinding(new StorageRoot("r"), "e1", "a1");

        private static ChannelReply Reply(string id, byte value)
        {
            return new ChannelReply(ChannelReplyStatus.Answered, id, ImmutableArray.Create(value));
        }

        private static ExecutionBinding Binding(string root, string execution, string activation)
        {
            return new ExecutionBinding(root == null ? null : new StorageRoot(root), execution, activation);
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

        [Fact]
        public void ScopeDispatch_NamesTheOpenAdmissionsOperation_AndNothingForAnotherIdAnUnopenedFrameOrAfterClosure()
        {
            var requests = new OutstandingRequests();
            string frameId;
            long dispatch;
            requests.ScopeDispatch("a", "inv-1", null);
            Assert.False(requests.TryResolveDispatch("inv-1", null, out frameId, out dispatch));
            Assert.Equal(RequestAdmission.Admitted, requests.Open("a", RefusalCut));
            Assert.False(requests.TryResolveDispatch("inv-1", Dispatched, out frameId, out dispatch));
            requests.ScopeDispatch("other", "inv-1", null);
            Assert.False(requests.TryResolveDispatch("inv-1", null, out frameId, out dispatch));
            Assert.Null(frameId);
            Assert.Equal(0L, dispatch);
            requests.ScopeDispatch("a", "inv-1", null);
            Assert.True(requests.TryResolveDispatch("inv-1", null, out frameId, out dispatch));
            Assert.Equal("a", frameId);
            Assert.NotEqual(0L, dispatch);
            requests.Close();
            requests.ScopeDispatch("a", "inv-1", null);
            Assert.False(requests.TryResolveDispatch("inv-1", null, out frameId, out dispatch));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Vary one binding field at a time and cross the two scope kinds in both directions.
        //◇   Because:    ExecutionBinding carries no equality of its own, and a stop supplies an invocation and a
        //◇               binding together, so a match must come from the one identity the frame actually dispatched.
        [Fact]
        public void TryResolveDispatch_MatchesAnInvocationOnlyToAnActivatesScope_AndABindingFieldByField()
        {
            var invocation = new OutstandingRequests();
            string frameId;
            long dispatch;
            invocation.Open("f-act", RefusalCut);
            invocation.ScopeDispatch("f-act", "inv-1", null);
            Assert.True(invocation.TryResolveDispatch("inv-1", Dispatched, out frameId, out dispatch));
            Assert.Equal("f-act", frameId);
            Assert.False(invocation.TryResolveDispatch("inv-2", Dispatched, out frameId, out dispatch));
            Assert.False(invocation.TryResolveDispatch(null, Dispatched, out frameId, out dispatch));

            var binding = new OutstandingRequests();
            binding.Open("f-end", RefusalCut);
            binding.ScopeDispatch("f-end", null, Dispatched);
            Assert.True(binding.TryResolveDispatch("inv-1", Binding("r", "e1", "a1"), out frameId, out dispatch));
            Assert.Equal("f-end", frameId);
            Assert.False(binding.TryResolveDispatch("inv-1", null, out frameId, out dispatch));
            Assert.False(binding.TryResolveDispatch("e1", null, out frameId, out dispatch));
            foreach (ExecutionBinding differing in new[] { Binding("other", "e1", "a1"), Binding("r", "e2", "a1"), Binding("r", "e1", "a2"), Binding(null, "e1", "a1") })
            {
                Assert.False(binding.TryResolveDispatch(null, differing, out frameId, out dispatch));
            }

            //◆ BoundInference:
            //◆   From:       An open request whose decoded operation published no binding.
            //◆   Warrants:   No stop names it, so no unrelated frame is associated.
            var absent = new OutstandingRequests();
            absent.Open("f-exec", RefusalCut);
            absent.ScopeDispatch("f-exec", null, null);
            Assert.False(absent.TryResolveDispatch("inv-1", Dispatched, out frameId, out dispatch));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Settle the first admission, reopen the same frame-ID string and offer the stale identity.
        //◇   Because:    The peer chooses the ID and may repeat one. The ID string alone cannot tell the two
        //◇               dispatches apart, so a late stop would otherwise take the next request's answer.
        [Fact]
        public void TryAnswerDispatchFirst_AnswersOnlyTheResolvedAdmission_NotALaterOneReusingTheSameFrameId()
        {
            var requests = new OutstandingRequests();
            string frameId;
            long first;
            long second;
            QueuedReply taken;
            requests.Open("same", RefusalCut);
            requests.ScopeDispatch("same", null, Dispatched);
            Assert.True(requests.TryResolveDispatch(null, Dispatched, out frameId, out first));
            Assert.Equal(AnswerAdmission.First, requests.TryAnswerDispatchFirst(first, Reply("same", 1), TimeoutCut));
            Assert.True(requests.TryDequeueSend(out taken));
            Assert.Equal(new byte[] { 1 }, taken.Reply.Payload.ToArray());
            Assert.Equal(RequestAdmission.Admitted, requests.Open("same", RefusalCut));
            Assert.Equal(AnswerAdmission.NoOutstanding, requests.TryAnswerDispatchFirst(first, Reply("same", 2), AnswerCut));
            requests.ScopeDispatch("same", null, Dispatched);
            Assert.True(requests.TryResolveDispatch(null, Dispatched, out frameId, out second));
            Assert.Equal("same", frameId);
            Assert.NotEqual(first, second);
            Assert.Equal(AnswerAdmission.First, requests.TryAnswerDispatchFirst(second, Reply("same", 3), TimeoutCut));
            Assert.True(requests.TryDequeueSend(out taken));
            Assert.Equal(new byte[] { 3 }, taken.Reply.Payload.ToArray());
        }

        [Fact]
        public void TryAnswerDispatchFirst_IsAlreadyAnsweredOnceAnyAnswerWon_AndChannelGoneOnceClosed()
        {
            var requests = new OutstandingRequests();
            string frameId;
            long open;
            long dispatch;
            requests.Open("f1", RefusalCut);
            requests.ScopeDispatch("f1", "inv-1", null);
            Assert.True(requests.TryResolveDispatch("inv-1", null, out frameId, out open));
            Assert.Equal(AnswerAdmission.First, requests.TryAnswerFirst("f1", Reply("f1", 1), AnswerCut));
            Assert.Equal(AnswerAdmission.AlreadyAnswered, requests.TryAnswerDispatchFirst(open, Reply("f1", 2), TimeoutCut));
            Assert.True(requests.TryResolveDispatch("inv-1", null, out frameId, out dispatch));
            Assert.Equal(open, dispatch);
            requests.Close();
            Assert.False(requests.TryResolveDispatch("inv-1", null, out frameId, out dispatch));
            Assert.Equal(0L, dispatch);
            Assert.Equal(AnswerAdmission.ChannelGone, requests.TryAnswerDispatchFirst(open, Reply("f1", 3), TimeoutCut));
            QueuedReply none;
            Assert.False(requests.TryDequeueSend(out none));
        }
    }
}
