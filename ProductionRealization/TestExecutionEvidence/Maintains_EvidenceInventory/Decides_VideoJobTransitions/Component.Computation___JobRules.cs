// ◆ Inputs accepted, unmarked and this execution's; job bound independent; producer not retired; no job after handoff.
//   Progress keeps the first terminal fact and issues a verified output only for a candidate qualified to its binding.
using System;
using System.Collections.Immutable;
using System.Globalization;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_VideoJobTransitions
{
    // [Constraint] derived identities: a window's n-th Missing extent is ValueDigest.Of([JobRequest.Producer's
    //   execution id as spelled, "window-missing", WindowId, n as invariant base-10]) (JobWindow.Missing); a job's
    //   EncoderScratch duty is ValueDigest.Of([execution id with ASCII letters lowered, "cleanup", "EncoderScratch",
    //   JobId]), beside the TemporaryFrames duty's convention. A new job, attempt or output keeps the record's own
    //   spelling of the execution id and the recorded ProducerRef, so an alias caller never respells a fact.
    internal sealed class JobRules : IJobRules
    {
        private const int MaxMissingPerWindow = 3;

        public JobDecision Accept(JobView view, PolicyTerms terms, JobRequest request)
        {
            if (!ValidView(view) || request == null || !ValidProducer(request.Producer) || string.IsNullOrEmpty(request.JobId) || string.IsNullOrEmpty(request.TriggerId)
                || request.Windows.IsDefault) return Refuse(EvidenceRefusal.Invalid);
            JobSummary recorded = FindJob(view.Jobs, request.JobId);
            if (recorded != null) return SameJob(recorded, request) ? Unchanged(recorded) : Refuse(EvidenceRefusal.Conflict);
            if (!SameExecution(request.Producer.ExecutionId, view.ExecutionId)) return Refuse(EvidenceRefusal.Foreign);
            if (view.HandoffBound) return Refuse(EvidenceRefusal.HandoffBound);
            if (terms == null || terms.Capture == null || terms.Video == null || terms.Obligations.IsDefault || !SameSpecification(request.Specification, terms.Video)) return Refuse(EvidenceRefusal.Invalid);
            EvidenceObligation footage = FootageObligation(terms.Obligations, request.TriggerClass);
            if (footage == null || request.Windows.Length == 0) return Refuse(EvidenceRefusal.Invalid);
            for (int w = 0; w < request.Windows.Length; w++)
            {
                if (!ValidWindow(request.Windows[w])) return Refuse(EvidenceRefusal.Invalid);
                for (int v = 0; v < w; v++) if (string.Equals(request.Windows[v].WindowId, request.Windows[w].WindowId)) return Refuse(EvidenceRefusal.Invalid);
                if (!ValidMissing(request.Windows[w], request.Producer.ExecutionId, request.TriggerClass, footage)) return Refuse(EvidenceRefusal.Invalid);
            }
            if (request.Windows.Length > terms.Capture.MaxWindows) return Refuse(EvidenceRefusal.OverBound);
            for (int w = 0; w < request.Windows.Length; w++) if (request.Windows[w].Frames.Length > terms.Capture.MaxFramesPerWindow) return Refuse(EvidenceRefusal.OverBound);
            ProducerSummary producer = FindProducer(view.Producers, request.Producer);
            if (producer == null) return Refuse(EvidenceRefusal.Invalid);
            if (producer.Standing != ProducerStanding.Registered) return Refuse(EvidenceRefusal.ProducerRetired);
            JobWindow[] windows = new JobWindow[request.Windows.Length];
            for (int w = 0; w < windows.Length; w++)
            {
                JobWindow window = request.Windows[w];
                JobFrame[] frames = new JobFrame[window.Frames.Length];
                for (int f = 0; f < frames.Length; f++)
                {
                    JobFrame frame = window.Frames[f];
                    ItemSummary item = FindItem(view.Items, frame.Item.ItemId);
                    if (item == null || !SameReference(item.Item, frame.Item) || !SameProducer(item.Producer, request.Producer) || item.Occurrence == null
                        || !SameOccurrence(item.Occurrence, frame.Occurrence)) return Refuse(EvidenceRefusal.Conflict);
                    JobFrameUseFacts use = FindFrameUse(view.FrameUses, item.Item, window.WindowId);
                    if (use == null) return Refuse(EvidenceRefusal.Invalid);
                    if (!ServesWindow(use.FirstVideoInput, window.WindowId, request.TriggerClass)) return Refuse(EvidenceRefusal.Conflict);
                    if (item.RetirementMarked || item.DeletionEstablished) return Refuse(EvidenceRefusal.InputRetired);
                    frames[f] = new JobFrame(item.Item, item.Occurrence);
                }
                windows[w] = new JobWindow(window.WindowId, window.From, window.To, window.Clamped, ImmutableArray.Create(frames), window.Missing);
            }
            EvidenceGap[] fresh = new EvidenceGap[0];
            for (int w = 0; w < request.Windows.Length; w++)
            {
                ImmutableArray<EvidenceGap> missing = request.Windows[w].Missing;
                for (int g = 0; g < missing.Length; g++)
                {
                    EvidenceGap prior = FindGap(view.Gaps, missing[g].GapId);
                    if (prior == null) fresh = Append(fresh, missing[g]);
                    else if (!SameGap(prior, missing[g])) return Refuse(EvidenceRefusal.Conflict);
                }
            }
            if (!view.JobCount.HasValue || view.JobCount.Value < 0) return Refuse(EvidenceRefusal.Invalid);
            if (view.JobCount.Value >= terms.Video.MaxVideoJobs) return Refuse(EvidenceRefusal.OverBound);
            if (view.Revision == long.MaxValue) return Refuse(EvidenceRefusal.Invalid);
            var reference = new JobRef(view.ExecutionId, request.JobId, request.TriggerId, view.Revision + 1);
            var job = new JobSummary(reference, producer.Producer, request.TriggerClass, JobDisposition.Pending, PendingReason.NotStarted, null, null, ImmutableArray.Create(windows),
                request.Specification, new AttemptSummary(0, 0, 0, null, null));
            return new JobDecision(JobDecisionKind.Proposed, new JobProposal(job, null, null, ImmutableArray.Create(fresh), null), EvidenceRefusal.None, CandidateRejection.None);
        }

        public JobDecision Progress(JobView view, ProgressRequest request, QualifiedRepresentation qualifiedOutput)
        {
            if (!ValidView(view) || request == null || request.Job == null || string.IsNullOrEmpty(request.Job.JobId)) return Refuse(EvidenceRefusal.Invalid);
            JobSummary job = FindJob(view.Jobs, request.Job.JobId);
            if (job == null || !WellFormed(request)) return Refuse(EvidenceRefusal.Invalid);
            if (!SameJobRef(job.Job, request.Job)) return Refuse(EvidenceRefusal.Conflict);
            if (job.Disposition == JobDisposition.Completed || job.Disposition == JobDisposition.Irrecoverable) return SameTerminal(job, request) ? Unchanged(job) : Refuse(EvidenceRefusal.Conflict);
            AttemptSummary attempts = job.Attempts ?? new AttemptSummary(0, 0, 0, null, null);
            switch (request.Kind)
            {
                case ProgressKind.Pending:
                    if (request.Opening != null) return Deferral(job, attempts, request);
                    if (job.Disposition == JobDisposition.Pending && job.Pending == request.Pending) return Unchanged(job);
                    if (attempts.AttemptsOpened == 0 && attempts.DeferralsBeforeFirstAttempt == int.MaxValue) return Refuse(EvidenceRefusal.Invalid);
                    int deferrals = attempts.AttemptsOpened == 0 ? attempts.DeferralsBeforeFirstAttempt + 1 : attempts.DeferralsBeforeFirstAttempt;
                    var deferred = new AttemptSummary(attempts.AttemptsOpened, attempts.FoundUnclosedCount, deferrals, attempts.Latest, attempts.LastFoundUnclosed);
                    return Proposed(With(job, JobDisposition.Pending, request.Pending, null, null, deferred), null, null);
                case ProgressKind.Processing:
                    return Opening(view, job, attempts, request);
                case ProgressKind.Irrecoverable:
                    return Proposed(With(job, JobDisposition.Irrecoverable, PendingReason.None, null, request.Failure, Closed(attempts, AttemptState.Irrecoverable)), null, null);
                default:
                    return Completion(view, job, attempts, request.Candidate, qualifiedOutput);
            }
        }

        // [Constraint] a Processing opening (AttemptOpening): the same AttemptId as the latest attempt, with equal
        //   recorded opening facts (SameOpening), is that attempt again (NoChange while Processing, else back to
        //   Processing; same number);
        //   an AttemptId already found unclosed, or another open attempt than the stated predecessor (null when none is
        //   open), is Refused(Conflict) with Changed. Otherwise the open predecessor becomes FoundUnclosed at
        //   Opened and the new attempt is numbered AttemptsOpened + 1. The job's one EncoderScratch duty is proposed
        //   when none is recorded; a recorded one with another locator is Refused(Conflict).
        private static JobDecision Opening(JobView view, JobSummary job, AttemptSummary attempts, ProgressRequest request)
        {
            AttemptOpening opening = request.Opening;
            CleanupDuty duty = FindScratchDuty(view.Cleanup, job.Job.JobId);
            if (duty != null && !string.Equals(duty.Locator, request.ScratchLocator)) return Refuse(EvidenceRefusal.Conflict);
            CleanupDuty newDuty = duty != null ? null : new CleanupDuty(ValueDigest.Of(ImmutableArray.Create(Lower(view.ExecutionId), "cleanup", "EncoderScratch", job.Job.JobId)),
                CleanupKind.EncoderScratch, job.Job, request.ScratchLocator, false);
            AttemptFact latest = attempts.Latest;
            if (latest != null && string.Equals(latest.AttemptId, opening.AttemptId))
            {
                if (latest.State != AttemptState.Open || !SameOpening(latest, opening)) return Refuse(EvidenceRefusal.Conflict);
                if (job.Disposition == JobDisposition.Processing && newDuty == null) return Unchanged(job);
                return Proposed(With(job, JobDisposition.Processing, PendingReason.None, null, null, attempts), null, newDuty);
            }
            if (attempts.LastFoundUnclosed != null && string.Equals(attempts.LastFoundUnclosed.AttemptId, opening.AttemptId)) return Changed();
            AttemptFact open = latest != null && latest.State == AttemptState.Open ? latest : null;
            if (!string.Equals(open == null ? null : open.AttemptId, opening.PredecessorAttemptId)) return Changed();
            if (attempts.AttemptsOpened == int.MaxValue || attempts.FoundUnclosedCount == int.MaxValue) return Refuse(EvidenceRefusal.Invalid);
            int foundCount = attempts.FoundUnclosedCount;
            AttemptFact lastFound = attempts.LastFoundUnclosed;
            if (open != null)
            {
                lastFound = new AttemptFact(open.Number, open.AttemptId, open.ProcessId, open.ProcessStart, open.Opened, AttemptState.FoundUnclosed, opening.Opened);
                foundCount++;
            }
            var opened = new AttemptFact(attempts.AttemptsOpened + 1, opening.AttemptId, opening.ProcessId, opening.ProcessStart, opening.Opened, AttemptState.Open, null);
            var next = new AttemptSummary(attempts.AttemptsOpened + 1, foundCount, attempts.DeferralsBeforeFirstAttempt, opened, lastFound);
            return Proposed(With(job, JobDisposition.Processing, PendingReason.None, null, null, next), null, newDuty);
        }

        // [Constraint] a keyed deferral (ProgressRequest.Opening on Pending, AttemptState.Deferred): it ends the latest
        //   attempt only when that attempt is Open with the same AttemptId and equal recorded opening facts
        //   (SameOpening), as Deferred with no time of its own; the job becomes Pending with the reason. The same
        //   deferral again (latest already Deferred, same reason) is NoChange; another reason, or the same AttemptId
        //   with other recorded opening facts, is Refused(Conflict); any other attempt than the latest is
        //   Refused(Conflict) with Changed. Counts are kept.
        private static JobDecision Deferral(JobSummary job, AttemptSummary attempts, ProgressRequest request)
        {
            AttemptFact latest = attempts.Latest;
            AttemptOpening opening = request.Opening;
            if (latest == null || !string.Equals(latest.AttemptId, opening.AttemptId)) return Changed();
            if (!SameOpening(latest, opening)) return Refuse(EvidenceRefusal.Conflict);
            if (latest.State == AttemptState.Deferred)
            {
                return job.Disposition == JobDisposition.Pending && job.Pending == request.Pending ? Unchanged(job) : Refuse(EvidenceRefusal.Conflict);
            }
            if (latest.State != AttemptState.Open) return Refuse(EvidenceRefusal.Conflict);
            var ended = new AttemptFact(latest.Number, latest.AttemptId, latest.ProcessId, latest.ProcessStart, latest.Opened, AttemptState.Deferred, latest.FoundAt);
            var next = new AttemptSummary(attempts.AttemptsOpened, attempts.FoundUnclosedCount, attempts.DeferralsBeforeFirstAttempt, ended, attempts.LastFoundUnclosed);
            return Proposed(With(job, JobDisposition.Pending, request.Pending, null, null, next), null, null);
        }

        // [Constraint] Completed: the job has a recorded Processing, so its EncoderScratch duty, whose Locator is the
        //   candidate's ScratchLocator (CleanupKind.EncoderScratch), and its latest attempt is Open (a Deferred
        //   attempt's native work ended without this candidate, so completing it needs a new opening); else
        //   Refused(Conflict). Then the qualified
        //   representation must be this unit's MP4 v1 rule with exactly the
        //   candidate's length and digest (else Refused(QualificationRefused), with BindingMismatch for a length or
        //   digest difference). The verified output is a new item: ItemId "item-" and the next ordinal of the record's
        //   items, InventoryRevision the committing revision, Generation ItemId + "-r" + that revision, no producer or
        //   occurrence (no capture produced it), and one VideoOutput use of the job's TriggerClass whose requirement is
        //   the owner-assigned requirement of the job's window input uses (else of its Missing gaps; Required when the
        //   job has neither, never a silent downgrade).
        private static JobDecision Completion(JobView view, JobSummary job, AttemptSummary attempts, VideoCandidate candidate, QualifiedRepresentation qualified)
        {
            CleanupDuty duty = FindScratchDuty(view.Cleanup, job.Job.JobId);
            if (duty == null || !string.Equals(duty.Locator, candidate.ScratchLocator)) return Refuse(EvidenceRefusal.Conflict);
            if (attempts.Latest == null || attempts.Latest.State != AttemptState.Open) return Refuse(EvidenceRefusal.Conflict);
            if (qualified == null || qualified.Kind != RepresentationKind.Mp4 || !string.Equals(qualified.RuleId, RepresentationRules.Mp4V1RuleId)) return Refuse(EvidenceRefusal.QualificationRefused);
            if (qualified.Length != candidate.Binding.Length || !string.Equals(qualified.Sha256, candidate.Binding.Sha256))
                return new JobDecision(JobDecisionKind.Refused, null, EvidenceRefusal.QualificationRefused, CandidateRejection.BindingMismatch);
            if (view.Revision == long.MaxValue) return Refuse(EvidenceRefusal.Invalid);
            long revision = view.Revision + 1;
            if (!view.ItemCount.HasValue || view.ItemCount.Value < 0 || view.ItemCount.Value == long.MaxValue ||
                view.NextItemIdExists != false) return Refuse(EvidenceRefusal.Invalid);
            string itemId = "item-" + (view.ItemCount.Value + 1).ToString(CultureInfo.InvariantCulture);
            string generation = itemId + "-r" + revision.ToString(CultureInfo.InvariantCulture);
            var reference = new EvidenceReference(view.ExecutionId, itemId, revision, generation, candidate.Binding.Length, candidate.Binding.Sha256);
            EvidenceRequirement? requirement = FootageRequirement(view.FrameUses, job);
            if (!requirement.HasValue) return Refuse(EvidenceRefusal.Invalid);
            var use = new ItemUse(ItemRole.VideoOutput, requirement.Value, null, "", job.TriggerClass);
            var output = new ItemSummary(reference, null, null,
                new ItemUseSummary(reference, ItemUseSetStanding.Present, 1, false, false), false, false);
            return new JobDecision(JobDecisionKind.Proposed,
                new JobProposal(With(job, JobDisposition.Completed, PendingReason.None, reference, null,
                    Closed(attempts, AttemptState.Completed)), output, null, ImmutableArray<EvidenceGap>.Empty, use),
                EvidenceRefusal.None, CandidateRejection.None);
        }

        private static EvidenceRequirement? FootageRequirement(ImmutableArray<JobFrameUseFacts> uses, JobSummary job)
        {
            if (job.Windows.IsDefault) return null;
            for (int w = 0; w < job.Windows.Length; w++)
            {
                JobWindow window = job.Windows[w];
                if (window == null || window.Frames.IsDefault) return null;
                for (int f = 0; f < window.Frames.Length; f++)
                {
                    JobFrameUseFacts fact = FindFrameUse(uses, window.Frames[f].Item, window.WindowId);
                    if (fact == null) return null;
                    ItemUse use = fact.FirstVideoInput;
                    if (use != null)
                    {
                        if (use.Role != ItemRole.VideoInput || !string.Equals(use.WindowId, window.WindowId)) return null;
                        return use.Requirement;
                    }
                }
            }
            for (int w = 0; w < job.Windows.Length; w++) if (job.Windows[w].Missing.Length > 0) return job.Windows[w].Missing[0].Requirement;
            return EvidenceRequirement.Required;
        }

        // [Constraint] the latest attempt, when still Open, closes with the job's terminal state; a job without an open
        //   attempt keeps its attempt facts unchanged.
        private static AttemptSummary Closed(AttemptSummary attempts, AttemptState state)
        {
            AttemptFact latest = attempts.Latest;
            if (latest == null || latest.State != AttemptState.Open) return attempts;
            var closed = new AttemptFact(latest.Number, latest.AttemptId, latest.ProcessId, latest.ProcessStart, latest.Opened, state, latest.FoundAt);
            return new AttemptSummary(attempts.AttemptsOpened, attempts.FoundUnclosedCount, attempts.DeferralsBeforeFirstAttempt, closed, attempts.LastFoundUnclosed);
        }

        private static JobSummary With(JobSummary job, JobDisposition disposition, PendingReason pending, EvidenceReference output, JobFailure failure, AttemptSummary attempts)
        {
            return new JobSummary(job.Job, job.Producer, job.TriggerClass, disposition, pending, output, failure, job.Windows, job.Specification, attempts);
        }

        // [Constraint] the fields each kind requires: Pending a reason other than None, and an Opening only with an
        //   AttemptId and an opening time; Processing an Opening with an AttemptId, a predecessor other than itself and
        //   an opening time, and a ScratchLocator; Completed a candidate with its locator and binding; Irrecoverable a
        //   Failure with a reason, nonnegative omitted bytes and an observation time. Opening is null for Completed and
        //   Irrecoverable, Failure for every kind but Irrecoverable.
        private static bool WellFormed(ProgressRequest request)
        {
            if (request.Kind != ProgressKind.Processing && request.Kind != ProgressKind.Pending && request.Opening != null) return false;
            if (request.Kind != ProgressKind.Irrecoverable && request.Failure != null) return false;
            switch (request.Kind)
            {
                case ProgressKind.Pending:
                    return request.Pending != PendingReason.None && (request.Opening == null || !string.IsNullOrEmpty(request.Opening.AttemptId) && request.Opening.Opened != null);
                case ProgressKind.Processing:
                    AttemptOpening o = request.Opening;
                    return o != null && !string.IsNullOrEmpty(o.AttemptId) && !string.Equals(o.AttemptId, o.PredecessorAttemptId) && o.Opened != null && !string.IsNullOrEmpty(request.ScratchLocator);
                case ProgressKind.Completed:
                    VideoCandidate c = request.Candidate;
                    return c != null && !string.IsNullOrEmpty(c.ScratchLocator) && c.Binding != null && c.Binding.Length > 0 && !string.IsNullOrEmpty(c.Binding.Sha256);
                case ProgressKind.Irrecoverable:
                    JobFailure f = request.Failure;
                    return f != null && f.Reason != null && f.OmittedBytes >= 0 && f.Observed != null;
                default:
                    return false;
            }
        }

        // [Constraint] the lost-reply retry of a terminal job's fact: Completed with a candidate of the verified
        //   output's length and digest, or Irrecoverable with an equal Failure (reason, omitted bytes, observation).
        private static bool SameTerminal(JobSummary job, ProgressRequest request)
        {
            if (job.Disposition == JobDisposition.Completed)
            {
                return request.Kind == ProgressKind.Completed && job.VerifiedOutput != null && request.Candidate.Binding.Length == job.VerifiedOutput.Length
                    && string.Equals(request.Candidate.Binding.Sha256, job.VerifiedOutput.Sha256);
            }
            return request.Kind == ProgressKind.Irrecoverable && job.Failure != null && string.Equals(job.Failure.Reason, request.Failure.Reason)
                && job.Failure.OmittedBytes == request.Failure.OmittedBytes && SameTime(job.Failure.Observed, request.Failure.Observed);
        }

        // [Constraint] the opening facts an AttemptFact records: ProcessId, ProcessStart (ticks and offset) and Opened.
        //   PredecessorAttemptId is not recorded, so it is not compared; the caller has already matched AttemptId.
        private static bool SameOpening(AttemptFact latest, AttemptOpening opening)
        {
            return latest.ProcessId == opening.ProcessId && latest.ProcessStart.UtcTicks == opening.ProcessStart.UtcTicks && latest.ProcessStart.Offset == opening.ProcessStart.Offset
                && SameTime(latest.Opened, opening.Opened);
        }

        private static bool ValidWindow(JobWindow window)
        {
            if (window == null || string.IsNullOrEmpty(window.WindowId) || window.From == null || window.To == null || window.Frames.IsDefault || window.Missing.IsDefault) return false;
            for (int f = 0; f < window.Frames.Length; f++)
            {
                JobFrame frame = window.Frames[f];
                if (frame == null || frame.Item == null || string.IsNullOrEmpty(frame.Item.ItemId) || frame.Occurrence == null) return false;
                for (int e = 0; e < f; e++) if (string.Equals(window.Frames[e].Item.ItemId, frame.Item.ItemId)) return false;
            }
            return true;
        }

        // [Constraint] a window's Missing (JobWindow.Missing): at most three CaptureMissing gaps of the class's frozen
        //   FailureVideo obligation and requirement, each with its ordinal GapId and both ends present; zero frames
        //   take exactly the one extent From..To of the window. An extent whose both ends are SourceKnown must not lie
        //   established outside the window or inverted (Outside); an unknown end leaves it unestablished and admitted.
        private static bool ValidMissing(JobWindow window, string executionId, TriggerClass triggerClass, EvidenceObligation footage)
        {
            ImmutableArray<EvidenceGap> missing = window.Missing;
            if (missing.Length > MaxMissingPerWindow) return false;
            if (window.Frames.Length == 0 && (missing.Length != 1 || missing[0] == null || !SameTime(missing[0].From, window.From) || !SameTime(missing[0].To, window.To))) return false;
            for (int g = 0; g < missing.Length; g++)
            {
                EvidenceGap gap = missing[g];
                if (gap == null || gap.Obligation == null || gap.From == null || gap.To == null || gap.Kind != GapKind.CaptureMissing) return false;
                string ordinal = (g + 1).ToString(CultureInfo.InvariantCulture);
                if (!string.Equals(gap.GapId, ValueDigest.Of(ImmutableArray.Create(executionId, "window-missing", window.WindowId, ordinal)))) return false;
                if (gap.Obligation.Source != EvidenceSourceKind.FailureVideo || !gap.Obligation.TriggerClass.HasValue || gap.Obligation.TriggerClass.Value != triggerClass
                    || gap.Obligation.Requirement != footage.Requirement || gap.Requirement != footage.Requirement) return false;
                if (gap.From.SourceKnown && gap.To.SourceKnown && (Outside(gap.From, window.From, false) || Outside(gap.To, window.To, true) || Outside(gap.To, gap.From, false))) return false;
            }
            return true;
        }

        // [Constraint] `point` is established Before `bound` (or After it when `after`): both source coordinates known
        //   in one clock domain and their difference beyond the combined precision, the same tick rule as
        //   ObservedOrder; anything less establishes nothing and refuses nothing.
        private static bool Outside(ObservationTime point, ObservationTime bound, bool after)
        {
            if (!point.SourceKnown || !bound.SourceKnown || string.IsNullOrEmpty(point.ClockDomain) || !string.Equals(point.ClockDomain, bound.ClockDomain)
                || point.Precision.Ticks < 1 || bound.Precision.Ticks < 1) return false;
            decimal difference = after ? (decimal)point.SourceTick - bound.SourceTick : (decimal)bound.SourceTick - point.SourceTick;
            return difference > (decimal)point.Precision.Ticks + bound.Precision.Ticks;
        }

        // [Constraint] exact job equality: the whole producer, trigger id and class, specification, and every window's
        //   id, bounds, Clamped, frames (item reference and occurrence) and Missing content, in order.
        private static bool SameJob(JobSummary recorded, JobRequest request)
        {
            if (!SameProducer(recorded.Producer, request.Producer) || !string.Equals(recorded.Job.TriggerId, request.TriggerId) || recorded.TriggerClass != request.TriggerClass
                || recorded.Specification == null || !SameSpecification(request.Specification, recorded.Specification) || recorded.Windows.Length != request.Windows.Length) return false;
            for (int w = 0; w < request.Windows.Length; w++)
            {
                JobWindow a = recorded.Windows[w];
                JobWindow b = request.Windows[w];
                if (b == null || b.Frames.IsDefault || b.Missing.IsDefault || !string.Equals(a.WindowId, b.WindowId) || !SameTime(a.From, b.From) || !SameTime(a.To, b.To) || a.Clamped != b.Clamped
                    || a.Frames.Length != b.Frames.Length || a.Missing.Length != b.Missing.Length) return false;
                for (int f = 0; f < a.Frames.Length; f++)
                {
                    JobFrame x = a.Frames[f];
                    JobFrame y = b.Frames[f];
                    if (y == null || y.Item == null || y.Occurrence == null || !SameReference(x.Item, y.Item) || !SameOccurrence(x.Occurrence, y.Occurrence)) return false;
                }
                for (int g = 0; g < a.Missing.Length; g++) if (b.Missing[g] == null || b.Missing[g].Obligation == null || !SameGap(a.Missing[g], b.Missing[g])) return false;
            }
            return true;
        }

        private static bool ServesWindow(ItemUse use, string windowId, TriggerClass triggerClass)
        {
            return use != null && use.Role == ItemRole.VideoInput && string.Equals(use.WindowId, windowId) &&
                use.TriggerClass.HasValue && use.TriggerClass.Value == triggerClass;
        }

        private static JobFrameUseFacts FindFrameUse(ImmutableArray<JobFrameUseFacts> uses, EvidenceReference item, string window)
        {
            if (uses.IsDefault) return null;
            for (int i = 0; i < uses.Length; i++)
            {
                JobFrameUseFacts fact = uses[i];
                if (fact != null && SameReference(fact.Item, item) && string.Equals(fact.WindowId, window)) return fact;
            }
            return null;
        }

        private static EvidenceObligation FootageObligation(ImmutableArray<EvidenceObligation> obligations, TriggerClass triggerClass)
        {
            for (int i = 0; i < obligations.Length; i++)
            {
                EvidenceObligation o = obligations[i];
                if (o != null && o.Source == EvidenceSourceKind.FailureVideo && o.TriggerClass.HasValue && o.TriggerClass.Value == triggerClass) return o;
            }
            return null;
        }

        private static bool ValidView(JobView view)
        {
            return view != null && !string.IsNullOrEmpty(view.ExecutionId) && !view.Items.IsDefault && !view.Producers.IsDefault && !view.Jobs.IsDefault && !view.Gaps.IsDefault && !view.Cleanup.IsDefault;
        }

        private static bool ValidProducer(ProducerRef producer)
        {
            return producer != null && !string.IsNullOrEmpty(producer.ExecutionId) && !string.IsNullOrEmpty(producer.ProducerId) && producer.Generation >= 0;
        }

        private static JobSummary FindJob(ImmutableArray<JobSummary> jobs, string jobId)
        {
            for (int i = 0; i < jobs.Length; i++) if (jobs[i] != null && jobs[i].Job != null && string.Equals(jobs[i].Job.JobId, jobId)) return jobs[i];
            return null;
        }

        private static ItemSummary FindItem(ImmutableArray<ItemSummary> items, string itemId)
        {
            for (int i = 0; i < items.Length; i++) if (items[i] != null && items[i].Item != null && string.Equals(items[i].Item.ItemId, itemId)) return items[i];
            return null;
        }

        private static ProducerSummary FindProducer(ImmutableArray<ProducerSummary> producers, ProducerRef producer)
        {
            for (int i = 0; i < producers.Length; i++) if (producers[i] != null && SameProducer(producers[i].Producer, producer)) return producers[i];
            return null;
        }

        private static EvidenceGap FindGap(ImmutableArray<EvidenceGap> gaps, string gapId)
        {
            for (int i = 0; i < gaps.Length; i++) if (gaps[i] != null && string.Equals(gaps[i].GapId, gapId)) return gaps[i];
            return null;
        }

        private static CleanupDuty FindScratchDuty(ImmutableArray<CleanupDuty> cleanup, string jobId)
        {
            for (int i = 0; i < cleanup.Length; i++)
            {
                CleanupDuty d = cleanup[i];
                if (d != null && d.Kind == CleanupKind.EncoderScratch && d.Job != null && string.Equals(d.Job.JobId, jobId)) return d;
            }
            return null;
        }

        private static bool SameJobRef(JobRef a, JobRef b)
        {
            return SameExecution(a.ExecutionId, b.ExecutionId) && string.Equals(a.JobId, b.JobId) && string.Equals(a.TriggerId, b.TriggerId) && a.AcceptedRevision == b.AcceptedRevision;
        }

        private static bool SameProducer(ProducerRef a, ProducerRef b)
        {
            if (a == null || b == null) return false;
            return SameExecution(a.ExecutionId, b.ExecutionId) && string.Equals(a.ProducerId, b.ProducerId) && a.Source == b.Source && a.Generation == b.Generation;
        }

        private static bool SameReference(EvidenceReference a, EvidenceReference b)
        {
            return a != null && b != null && SameExecution(a.ExecutionId, b.ExecutionId) && string.Equals(a.ItemId, b.ItemId) && a.InventoryRevision == b.InventoryRevision && string.Equals(a.Generation, b.Generation)
                && a.Length == b.Length && string.Equals(a.Sha256, b.Sha256);
        }

        private static bool SameOccurrence(SourceOccurrence a, SourceOccurrence b)
        {
            if (a.Binding == null || b.Binding == null) return false;
            return string.Equals(a.OccurrenceId, b.OccurrenceId) && a.Held == b.Held && SameSession(a.Session, b.Session) && SameTime(a.Captured, b.Captured)
                && a.Binding.Length == b.Binding.Length && string.Equals(a.Binding.Sha256, b.Binding.Sha256);
        }

        private static bool SameSession(ObservedSession a, ObservedSession b)
        {
            if (a == null || b == null) return a == null && b == null;
            return string.Equals(a.SessionId, b.SessionId) && a.Occurrence == b.Occurrence;
        }

        private static bool SameGap(EvidenceGap a, EvidenceGap b)
        {
            return string.Equals(a.GapId, b.GapId) && a.Obligation.Source == b.Obligation.Source && a.Obligation.Requirement == b.Obligation.Requirement
                && SameClass(a.Obligation.TriggerClass, b.Obligation.TriggerClass) && a.Requirement == b.Requirement && a.Kind == b.Kind
                && string.Equals(a.Stage, b.Stage) && SameTime(a.From, b.From) && SameTime(a.To, b.To) && string.Equals(a.Diagnostics, b.Diagnostics);
        }

        private static bool SameClass(TriggerClass? a, TriggerClass? b)
        {
            if (!a.HasValue || !b.HasValue) return !a.HasValue && !b.HasValue;
            return a.Value == b.Value;
        }

        private static bool SameSpecification(VideoSpecification a, VideoSpecification b)
        {
            if (a == null || b == null) return false;
            return a.Width == b.Width && a.Height == b.Height && a.FramesPerSecond == b.FramesPerSecond && a.TargetBitsPerSecond == b.TargetBitsPerSecond
                && a.MaxVideoBytes == b.MaxVideoBytes && a.QueueFrames == b.QueueFrames && a.QueueBytes == b.QueueBytes && a.MaxVideoJobs == b.MaxVideoJobs;
        }

        private static bool SameTime(ObservationTime a, ObservationTime b)
        {
            if (a == null || b == null) return a == null && b == null;
            return string.Equals(a.ClockDomain, b.ClockDomain) && a.SourceKnown == b.SourceKnown && a.SourceTick == b.SourceTick
                && a.ReceiptTick == b.ReceiptTick && a.UtcDisposition == b.UtcDisposition && a.UtcBefore.UtcTicks == b.UtcBefore.UtcTicks
                && a.UtcAfter.UtcTicks == b.UtcAfter.UtcTicks && a.Shape == b.Shape && a.Precision.Ticks == b.Precision.Ticks;
        }

        // [Constraint] execution ids differing only in ASCII case name one execution (ordinal comparison ignoring
        //   case); job, item, window, attempt and producer ids stay exact.
        private static bool SameExecution(string a, string b)
        {
            if (a == null || b == null) return a == null && b == null;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                char left = a[i], right = b[i];
                if (left >= 'A' && left <= 'Z') left = (char)(left - 'A' + 'a');
                if (right >= 'A' && right <= 'Z') right = (char)(right - 'A' + 'a');
                if (left != right) return false;
            }
            return true;
        }

        private static string Lower(string executionId)
        {
            char[] folded = new char[executionId.Length];
            for (int i = 0; i < executionId.Length; i++)
            {
                char c = executionId[i];
                folded[i] = c >= 'A' && c <= 'Z' ? (char)(c - 'A' + 'a') : c;
            }
            return new string(folded);
        }

        private static T[] Append<T>(T[] values, T value)
        {
            T[] copy = new T[values.Length + 1];
            for (int i = 0; i < values.Length; i++) copy[i] = values[i];
            copy[values.Length] = value;
            return copy;
        }

        private static JobDecision Unchanged(JobSummary job)
        {
            return new JobDecision(JobDecisionKind.NoChange, new JobProposal(job, null, null, ImmutableArray<EvidenceGap>.Empty, null), EvidenceRefusal.None, CandidateRejection.None);
        }

        private static JobDecision Proposed(JobSummary job, ItemSummary output, CleanupDuty duty)
        {
            return new JobDecision(JobDecisionKind.Proposed, new JobProposal(job, output, duty, ImmutableArray<EvidenceGap>.Empty, null), EvidenceRefusal.None, CandidateRejection.None);
        }

        private static JobDecision Changed()
        {
            return new JobDecision(JobDecisionKind.Refused, null, EvidenceRefusal.Conflict, CandidateRejection.Changed);
        }

        private static JobDecision Refuse(EvidenceRefusal why)
        {
            return new JobDecision(JobDecisionKind.Refused, null, why, CandidateRejection.None);
        }
    }
}
