//◆ Observe selected execution readiness under one original final-wait cut.
//◆ Best-known arts: bounded polling; explicit result classification.
//◇ Minimal sufficiency: reads never initiate encoding, recovery or publication.
using System;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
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
            //◆ The owed wait needs all three, so a missing port is refused at construction rather than discovered
            //◆ by one operation.
            if (this.review == null) throw new ArgumentNullException("review");
            if (this.pause == null) throw new ArgumentNullException("pause");
            if (this.time == null) throw new ArgumentNullException("time");
        }
        //◆ One original cut from this unit's own clock and the caller's own budget, held unchanged across every
        //◆ selected execution and every paced round. The review establishes Ready; a missed or undelivered
        //◆ pause callback and a withdrawn caller can only end the wait, never manufacture it.
        //◇ An execution already settled is never re-read: only a still-pending selection is asked again, so a
        //◇ long selection costs one further real read per still-open item per round, not the whole set again.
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
                    latest[i] = answer == null ? null : answer.Readiness;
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

        //◆ A read cut short by this same original cut stays Pending: the outer loop's own elapsed-time check,
        //◆ not this classification, decides whether that becomes the deadline-unresolved exit. Every other
        //◆ unestablished reading -- a missing review answer, a missing Readiness, or an identified read
        //◆ failure -- is this selection's own invalid/discovery outcome, never a borrowed pending state.
        private static SelectedStanding Classify(ReviewAnswer answer)
        {
            if (answer == null) return SelectedStanding.Invalid;
            if (answer.Status == ReviewStatus.Expired || answer.Status == ReviewStatus.Cancelled)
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
        //◆ Verified local review can stand while producer handoff or cleanup remains owed.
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

        //◆ A reading that established nothing is this selection's own structural invalidity only while the
        //◆ original budget was still live. The same reading returning after that one budget already ended is
        //◆ this wait's own deadline arriving mid-read -- an admitted read that ended late, not a defective
        //◆ execution -- so it stays Pending and the loop's own elapsed-first check, not this classification,
        //◆ answers deadline-unresolved. An actually established Ready or Failed verdict stands whenever it
        //◆ arrives, and a selection already settled Invalid under a live budget is never revisited, so a mixed
        //◆ selection still answers by the stated 2 > 1 > 3 > 0 precedence.
        private SelectedStanding Settled(SelectedStanding read, MonotonicCut cut, CancellationToken cancellation)
        {
            if (read != SelectedStanding.Invalid) return read;
            TimeSpan elapsed = this.time.GetElapsedTime(cut.EntryTimestamp);
            return cut.End(elapsed, cancellation.IsCancellationRequested) == CutEnd.None
                ? SelectedStanding.Invalid : SelectedStanding.Pending;
        }
        //◆ This owner's own custody is the pause activity it owns, so retirement is that owner's answer and nothing
        //◆ is reported Retired on its behalf.
        public ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            return this.pause.Retire(cut, cancellation);
        }
    }
}
