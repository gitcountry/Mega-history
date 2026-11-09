//◆ Scope:        Control review and pause answers while counting the wait protocol's rounds.
//◆ Best-known arts: counting test double; controlled logical time.
//◇ Minimal sufficiency: these are managed source-bound ports; actual native pause custody is proved at its own scope.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecutionReview.Serves_ReviewReads.Waits_ForFinalReadiness;
using Microsoft.Extensions.Time.Testing;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Waits_ForFinalReadiness
{
    //◆ Scope:        Answer one canned readiness for each selected binding and count the real protocol's rounds.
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

    //◆ Scope:        Charge a scripted logical time cost to each selected execution and return an unestablished
    //◆               Capacity read.
    //◆ Invariant:    The wait protocol owns classification of the late answer.
    internal sealed class LateUnestablishedReview : IReviewRead
    {
        private readonly FakeTimeProvider clock;
        private readonly Dictionary<string, TimeSpan> cost = new Dictionary<string, TimeSpan>();
        internal int OpenReviewCalls;

        internal LateUnestablishedReview(FakeTimeProvider clock) { this.clock = clock; }

        //◆ Meaning:
        //◆   From:       An unscripted execution.
        //◆   Warrants:   Its read spends no logical time.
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

    //◆ Meaning:
    //◆   From:       AdvancingPause.
    //◆   Warrants:   Each call advances the logical clock by the requested interval and answers success. The protocol
    //◆               owns the elapsed check.
    //◆   Excludes:   A native timer or callback.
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
