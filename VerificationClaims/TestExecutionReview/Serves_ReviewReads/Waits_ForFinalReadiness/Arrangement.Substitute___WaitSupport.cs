//◆ Controlled review/pause ports that expose exactly how many rounds the real wait Protocol actually asked.
//◆ Best-known arts: counting test double; controlled logical time.
//◇ Minimal sufficiency: these are managed source-bound ports; actual native pause custody is proved at its own scope.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecutionReview.Serves_ReviewReads.Waits_ForFinalReadiness;
using Microsoft.Extensions.Time.Testing;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Waits_ForFinalReadiness
{
    //◆ Always answers the one canned Readiness for every selected binding, counting how many rounds the real
    //◆  wait Protocol actually asked; never itself ends the wait.
    internal sealed class CannedReview : IReviewRead
    {
        private readonly ReviewAnswer answer;
        internal int OpenReviewCalls;

        internal CannedReview(Readiness answer, bool partial = false)
            : this(new ReviewAnswer(partial ? ReviewStatus.Partial : ReviewStatus.Found,
                partial ? ReviewFault.IoFailure : ReviewFault.None, null, answer, null, null, false)) { }

        internal CannedReview(ReviewAnswer answer) { this.answer = answer; }

        public ReviewAnswer OpenReview(OpenReviewRequest request, CancellationToken cancellation)
        {
            OpenReviewCalls = OpenReviewCalls + 1;
            return answer;
        }
        public ReviewSlice ReadReview(ReadReviewRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("Final wait never reads rows"); }
        public ReviewFailureItemsPage ReadFailureItems(ReadReviewFailureItemsRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("Final wait never reads failure items"); }
        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("Final wait never reads a series"); }
        public ReviewEvidenceAnswer ReadEvidence(ReviewEvidenceRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("Final wait never reads evidence bytes"); }
    }

    //◆ A review whose own read actually consumes logical time before it answers, scripted per selected execution:
    //◆  it advances the shared controlled clock by that execution's own stated cost and then answers exactly the
    //◆  unestablished shape the real composed Read answers when its configured page bound cannot reach the end of
    //◆  the fixed source -- Unavailable with a Capacity fault, carrying no Readiness at all. Nothing here ends the
    //◆  wait: whether a reading this late is a deadline or a defect is the Protocol's own decision to make.
    internal sealed class LateUnestablishedReview : IReviewRead
    {
        private readonly FakeTimeProvider clock;
        private readonly Dictionary<string, TimeSpan> cost = new Dictionary<string, TimeSpan>();
        internal int OpenReviewCalls;

        internal LateUnestablishedReview(FakeTimeProvider clock) { this.clock = clock; }

        //◆ What one read of this exact execution spends on the shared clock before answering; an unscripted
        //◆  execution answers at once, so the same unestablished reading can be staged inside a live budget.
        internal void Costs(string executionId, TimeSpan spent) { cost[executionId] = spent; }

        public ReviewAnswer OpenReview(OpenReviewRequest request, CancellationToken cancellation)
        {
            OpenReviewCalls = OpenReviewCalls + 1;
            TimeSpan spent;
            if (cost.TryGetValue(request.Binding.ExecutionId, out spent)) clock.Advance(spent);
            return new ReviewAnswer(ReviewStatus.Unavailable, ReviewFault.Capacity,
                "the configured page bound could not read the whole fixed source", null, null, null, false);
        }
        public ReviewSlice ReadReview(ReadReviewRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("Final wait never reads rows"); }
        public ReviewFailureItemsPage ReadFailureItems(ReadReviewFailureItemsRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("Final wait never reads failure items"); }
        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("Final wait never reads a series"); }
        public ReviewEvidenceAnswer ReadEvidence(ReviewEvidenceRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("Final wait never reads evidence bytes"); }
    }

    //◆ A pause that always claims a successful interval and advances the shared controlled clock by exactly the
    //◆  requested poll, so the Protocol's own elapsed-time check -- never this claim -- is what the test proves
    //◆  actually ends the wait. The clock never moves on its own: only this call or the test itself moves it.
    internal sealed class AdvancingPause : IPollPause
    {
        private readonly FakeTimeProvider clock;
        internal int PauseCalls;

        internal AdvancingPause(FakeTimeProvider clock) { this.clock = clock; }

        public bool Pause(TimeSpan poll, MonotonicCut cut, CancellationToken cancellation)
        {
            PauseCalls = PauseCalls + 1;
            if (cancellation.IsCancellationRequested) return false;
            clock.Advance(poll);
            return true;
        }
        public ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            return new ReaderCloseAnswer(ReaderCloseStatus.Retired, RecordFault.None);
        }
    }
}
