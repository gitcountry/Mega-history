//◆ Scope: Observe selected execution readiness under one original final-wait cut.
using System;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;
namespace Mega.TestExecutionReview.Serves_ReviewReads.Waits_ForFinalReadiness
{
    internal enum SelectedStanding { Ready, Failed, Invalid, Pending }

    internal sealed class BoundedFinalWait : IFinalWait, IReviewRetirement
    {
        private readonly IReviewRead review;
        private readonly IPollPause pause;
        private readonly TimeProvider time;

        public BoundedFinalWait(IReviewRead review, IPollPause pause, TimeProvider time)
        {
            this.review = review;
            this.pause = pause;
            this.time = time;
            if (this.review == null) throw new ArgumentNullException("review");
            if (this.pause == null) throw new ArgumentNullException("pause");
            if (this.time == null) throw new ArgumentNullException("time");
        }
        //◆ Invariant:    Every selected execution and paced round shares one original cut. Review alone establishes
        //◆               Ready. Only still-pending selections are read in a later round.
        //◆ Invariant:    A lapsed read preserves the prior observation, which may be as old as the whole wait.
        //◆               Only the exit determines the wait result; the observation does not promise freshness.
        public FinalWaitAnswer Wait(FinalWaitRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Selection.IsDefault)
                return new FinalWaitAnswer(FinalWaitExit.InvalidOrReportFailure, ImmutableArray<Readiness>.Empty);
            if (request.Selection.Length == 0)
                return new FinalWaitAnswer(FinalWaitExit.Ready, ImmutableArray<Readiness>.Empty);

            MonotonicCut cut = new MonotonicCut(this.time.GetTimestamp(), request.Budget);
            Readiness[] latest = new Readiness[request.Selection.Length];
            SelectedStanding[] standing = new SelectedStanding[request.Selection.Length];
            for (int i = 0; i < standing.Length; i++) standing[i] = SelectedStanding.Pending;

            while (true)
            {
                for (int i = 0; i < request.Selection.Length; i++)
                {
                    if (standing[i] != SelectedStanding.Pending) continue;
                    ReviewAnswer answer = this.review.OpenReview(
                        new OpenReviewRequest(request.Selection[i], cut), cancellation);
                    bool lapsed = answer != null && (answer.Status == ReviewStatus.Expired
                        || answer.Status == ReviewStatus.Cancelled);
                    if (!lapsed || latest[i] == null) latest[i] = answer == null ? null : answer.Readiness;
                    standing[i] = Settled(Classify(answer), cut, cancellation);
                }
                bool anyPending = false;
                for (int i = 0; i < standing.Length; i++) if (standing[i] == SelectedStanding.Pending) anyPending = true;
                if (!anyPending) break;
                TimeSpan elapsed = this.time.GetElapsedTime(cut.EntryTimestamp);
                if (cut.End(elapsed, cancellation.IsCancellationRequested) != CutEnd.None) break;
                if (!this.pause.Pause(request.Poll, cut, cancellation)) break;
            }

            bool anyInvalid = false, anyFailed = false, anyUnresolved = false;
            for (int i = 0; i < standing.Length; i++)
            {
                if (standing[i] == SelectedStanding.Invalid) anyInvalid = true;
                else if (standing[i] == SelectedStanding.Failed) anyFailed = true;
                else if (standing[i] == SelectedStanding.Pending) anyUnresolved = true;
            }
            FinalWaitExit exit = anyInvalid ? FinalWaitExit.InvalidOrReportFailure
                : anyFailed ? FinalWaitExit.TerminalFinalizationFailed
                : anyUnresolved ? FinalWaitExit.DeadlineUnresolved
                : FinalWaitExit.Ready;
            return new FinalWaitAnswer(exit, ImmutableArray.Create(latest));
        }

        //◆ BoundInference:
        //◆   From:       Expired, Cancelled, or a review whose fault is Incomplete, with or without an overview.
        //◆   Warrants:   The selection stays pending under the original cut. An incomplete append can be read again;
        //◆               a readiness snapshot beside that fault does not establish a completed review.
        //◆ BoundInference:
        //◆   From:       Another unestablished or failed review.
        //◆   Warrants:   This is a candidate for invalid selection. Settled applies the live-cut rule.
        private static SelectedStanding Classify(ReviewAnswer answer)
        {
            if (answer == null) return SelectedStanding.Invalid;
            if (answer.Status == ReviewStatus.Expired || answer.Status == ReviewStatus.Cancelled)
                return SelectedStanding.Pending;
            if (answer.Fault == ReviewFault.Incomplete)
                return SelectedStanding.Pending;
            if (answer.Status == ReviewStatus.Partial) return SelectedStanding.Invalid;
            Readiness readiness = answer.Readiness;
            if (readiness == null) return SelectedStanding.Invalid;
            if (readiness.Kind == ReadinessKind.Published || VerifiedLocalReview(answer))
                return SelectedStanding.Ready;
            if (readiness.Kind == ReadinessKind.FinalizationFailed) return SelectedStanding.Failed;
            if (readiness.Kind == ReadinessKind.Running || readiness.Kind == ReadinessKind.TerminalPendingWork)
                return SelectedStanding.Pending;
            return SelectedStanding.Invalid;
        }
        //◆ BoundInference:
        //◆   From:       Verified final local review with only handoff or cleanup owed.
        //◆   Warrants:   Readiness for waiting can stand while those producer duties remain owed.
        private static bool VerifiedLocalReview(ReviewAnswer answer)
        {
            if (answer.Status != ReviewStatus.Found || !answer.Final || answer.Overview == null
                || answer.Readiness.Kind != ReadinessKind.TerminalPendingWork || answer.Readiness.Pending.IsDefaultOrEmpty)
                return false;
            PublicationFact publication = answer.Overview.LocalPublication;
            if (publication == null || publication.Scope != PublicationScope.Local
                || publication.Standing != PublicationStanding.Verified)
                return false;
            foreach (PendingWorkReason reason in answer.Readiness.Pending)
                if (reason != PendingWorkReason.HandoffOwed && reason != PendingWorkReason.CleanupOwed)
                    return false;
            return true;
        }

        //◆ BoundInference:
        //◆   From:       An unestablished reading.
        //◆   Warrants:   A live cut yields invalid selection. An ended cut leaves that selection pending, and the outer
        //◆               loop reports deadline-unresolved.
        //◆ Invariant:    An established Ready or Failed answer stands when it arrives. A selection already settled
        //◆               invalid is never revisited.
        private SelectedStanding Settled(SelectedStanding read, MonotonicCut cut, CancellationToken cancellation)
        {
            if (read != SelectedStanding.Invalid) return read;
            TimeSpan elapsed = this.time.GetElapsedTime(cut.EntryTimestamp);
            return cut.End(elapsed, cancellation.IsCancellationRequested) == CutEnd.None
                ? SelectedStanding.Invalid : SelectedStanding.Pending;
        }
        //◆ Scope:        Delegate retirement of the owned pause to its actual owner.
        public ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            return this.pause.Retire(cut, cancellation);
        }
    }
}
