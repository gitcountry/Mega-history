// ◆ One accepted job's encoding attempt: admission, encode into its own scratch in bounded slices with a machine sample
//   between slices, decode back for the binding, hand the candidate to Maintains_EvidenceInventory, then remove its
//   scratch.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] Per attempt: read the job (Maintains_EvidenceInventory) and the frozen admission terms
    //   (Maintains_ExecutionRecord's activation); acquire the configured exclusion; sample the machine on the scratch
    //   volume (at the scratch root, which the encoder provides first, so a root no session has created yet is no
    //   lasting unreadable disk) with the attempt's own previous sample (kept in its EncodeJobSlot) as Previous and
    //   Decide, so each
    //   decision's CPU covers the actual interval since the last sample. Nothing here waits: a call whose attempt has
    //   no previous sample takes the priming sample and answers Pending(NotStarted) with no commit, and the first
    //   decision is made by a later call over the interval since that sample. Start below the start percent; after
    //   each slice sample again and continue below the pause percent. Pause at or above it, or a deferral while
    //   running, abandons the session at once and, once that abandonment joined, records Pending with that reason
    //   keyed by the attempt's frozen AttemptOpening (ending it as Deferred), never Irrecoverable; the slot and
    //   exclusion are released and a later call starts over. A Pending recorded while native work still acts
    //   carries no opening, so that attempt stays Open. An unreadable sample or insufficient disk
    //   for the maximum output defers.
    // [Constraint] Lifetime: Scratch: one per job, at the locator derived from the execution and job ids under this
    //   box's scratch root (AttemptNames.ScratchLocator). Before the encoder creates any scratch,
    //   RecordWorkProgress(Processing, ScratchLocator) must answer Accepted or Existing: that commit carries the job's
    //   one EncoderScratch CleanupDuty. Uncertain or any other answer: no scratch is created and the attempt ends
    //   (Pending or Uncertain), so no scratch can exist without a durable owed duty. The duty stays open through
    //   Completed (Maintains_EvidenceInventory adopts a copy, so removing the scratch never touches the adopted
    //   output), a rejected or failed adoption, Irrecoverable, a crash or a lost reply, until RecordCleanup closes it.
    // [Constraint] Protocol: a fresh attempt first reads the job (IEvidenceRead), holding the configured encoder
    //   exclusion for the job. The exclusion is held for every native encoder step (Begin, slices, finalization,
    //   decode-back, a stale or terminal scratch removal) and for no settlement commit; removing a job's own scratch
    //   after its accepted commit holds none either (its native work joined and the job is in settlement custody, so no
    //   attempt of it can start). Non-terminal: after a Start decision remove a stale scratch at the job's locator,
    //   then the Processing commit, then encode as above. Terminal (Completed or Irrecoverable, including an earlier
    //   Uncertain reply whose commit landed): never re-encode; when the job's EncoderScratch duty is open,
    //   RemoveScratch at its locator and answer the terminal disposition with the outcome in
    //   VideoProcessingAnswer.Scratch, which the reconciliation (holding IEvidenceFinalization) records with
    //   RecordCleanup. This unit never closes a duty itself and answers a Scratch outcome only together with a terminal
    //   disposition; every non-terminal answer (Pending, Uncertain, Busy, Unavailable, a race) carries none and leaves
    //   the duty owed, so nothing it answers invites the inventory's refusal (Conflict) to close an EncoderScratch duty
    //   of a non-terminal job. After an Accepted or Existing Completed or Irrecoverable commit the scratch is removed
    //   the same
    //   way. Only this job's locator is ever removed: no other job's scratch, no adopted output, no accepted input. An
    //   irrecoverable outcome (a failed transformation: the encoder refused the job or failed it, the output could not
    //   be decoded back, its decoded sample count contradicts the represented one or it exceeds the job's frozen
    //   MaxVideoBytes; or a Completed candidate refused with a content rejection: Malformed, Truncated or
    //   UnsupportedLayout of this deterministic output) reads the clock once where it is observed and sends
    //   RecordWorkProgress(Irrecoverable, JobFailure{bounded reason, omitted bytes, that time}); an unknown reply
    //   resends the same value, and a later attempt that finds the job terminal never records a second one. A decoded
    //   timeline that is Unestablished or differs from the empirical timing model answers Uncertain, never Completed or
    //   Irrecoverable; it keeps the finalized candidate for bounded reinspection. BindingMismatch or Changed (a race)
    //   leaves the candidate unestablished: the job remains
    //   Processing and a later attempt encodes again. No retry count turns any repeated answer into a failure.
    // [Constraint] Protocol: Settlement custody: once the session's native work joined, its finalized output and
    //   the exact owed finding (Decode, Unverified, Complete with the decoded binding, Fail with its frozen
    //   JobFailure) are kept in the EncodeJobSlot: the job moves from the slot into custody in one step (Hand), and
    //   every call
    //   asks the slot and the custody together in one step (Enter), so no call ever finds it unclaimed, and the
    //   exclusion
    //   is released; a later call for the job retries only that phase
    //   (Settle), a concurrent one is Busy; it never removes that scratch, opens a fresh Processing attempt or encodes
    //   the same unchanged inputs again. A storage refusal, an unconfirmed commit or a missing clock stays owed. The
    //   custody is memory only: after a crash the durable open attempt and EncoderScratch duty remain, and a new
    //   process's attempt removes the stale scratch and encodes again.
    // [Constraint] Protocol: Attempt opening: holding the configured encoder exclusion and after reading the job
    //   summary, freeze one AttemptOpening (fresh AttemptId, the open attempt read as PredecessorAttemptId, this
    //   process's identity from IOwnedProcessRead's Self) before the first Processing submit, and resend it verbatim on
    //   an unknown reply. A same-job call while the EncodeJobSlot holds the job resumes it and opens no attempt. An
    //   absent Self (this host's identity unreadable at that read) freezes no opening: the attempt defers like an
    //   unreadable sample (Pending, ResourcesUnknown) and opens on a later call. An absent clock reading freezes no
    //   opening either, and records nothing: ReadClock's contract issues no new effect without a reading, so the
    //   call only answers Pending(ResourcesUnknown); an Irrecoverable observation without a reading stays owed
    //   (Unavailable).
    // [Constraint] Protocol: Exceptions: an exception from a received port propagates unchanged, and the slot is left
    //   owned: once this attempt holds an encode job (Begin was reached) the slot keeps the job, any session and the
    //   exclusion, and the next call for the job resumes them; before that no native encode activity exists for the
    //   attempt, so the slot and any exclusion it took are released. An exception while settling leaves the
    //   settlement owed as last recorded and releases the exclusion that settling took.
    // [Constraint] Protocol: Session steps: EncodingAttempt owns its EncodeJobSlot (created in its constructor) and
    //   performs the effect sequence itself: Enter (InCall, OtherJob and Retiring answer Busy; Settle retries the owed
    //   phase), IEncoder.Begin, Hold,
    //   IEncodeSession.EncodeFor slices with a machine sample between slices, then Finalize or Abandon, Note each
    //   answer, and Release once the session answered (never on Unfinished, which leaves the slot holding the same job
    //   for resumption: that call answers Expired, or Cancelled when only its token ended). Carry
    //   ProcessVideoRequest.Job unchanged through slot, EncodeJob and EncoderRetirement. Logical equality folds only
    //   execution spelling; scratch naming uses the matched stored summary's original JobRef, never a caller alias.
    internal sealed class EncodingAttempt : IVideoProcessing, IVideoRetirement
    {
        private static readonly TimeSpan Slice = TimeSpan.FromSeconds(1);
        private readonly IEncodingAdmission _admission;
        private readonly IVideoJobs _jobs;
        private readonly IEvidenceRead _evidence;
        private readonly IExecutionRead _history;
        private readonly IEncoder _encoder;
        private readonly IHostObservation _observation;
        private readonly IOwnedProcessRead _owned;
        private readonly string _scratchRoot;
        private readonly TimeProvider _time;
        private readonly ExecutionReadPageBudget _readPageBudget;
        private readonly ExecutionReadWorkBudget _readWorkBudget;
        private readonly SourceReadPageBudget _inventoryPageBudget;
        private readonly SourceReadWorkBudget _inventoryWorkBudget;
        private readonly EncodeJobSlot _slot;

        internal EncodingAttempt(IEncodingAdmission admission, IVideoJobs jobs, IEvidenceRead evidence, IExecutionRead history, IEncoder encoder, IHostObservation observation, IOwnedProcessRead owned, string scratchRoot, TimeProvider time, ExecutionReadPageBudget readPageBudget, ExecutionReadWorkBudget readWorkBudget, SourceReadPageBudget inventoryPageBudget, SourceReadWorkBudget inventoryWorkBudget, ExecutionReadAdmissionLimits historyReadLimits, SourceReadAdmissionLimits inventoryReadLimits, EncodeJobSlot custody)
        {
            if (custody == null || !ReferenceEquals(custody.HistoryLimits, historyReadLimits) || !ReferenceEquals(custody.InventoryLimits, inventoryReadLimits))
                throw new ArgumentException("the same producer read-limit objects and custody are required");
            _slot = custody;
            _admission = admission;
            _jobs = jobs;
            _evidence = evidence;
            _history = history;
            _encoder = encoder;
            _observation = observation;
            _owned = owned;
            _scratchRoot = scratchRoot;
            _time = time;
            _readPageBudget = readPageBudget;
            _readWorkBudget = readWorkBudget;
            _inventoryPageBudget = inventoryPageBudget;
            _inventoryWorkBudget = inventoryWorkBudget;
        }

        public VideoProcessingAnswer ProcessVideo(ProcessVideoRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Job == null || request.Grant == null || request.Grant.Binding == null || request.Job.ExecutionId == null || request.Job.JobId == null) return Plain(VideoProcessingStatus.Refused);
            if (!SameExecutionId(request.Grant.Binding.ExecutionId, request.Job.ExecutionId)) return Plain(VideoProcessingStatus.Refused);
            VideoProcessingStatus? ended = Ended(request.Cut, cancellation);
            if (ended.HasValue) return Plain(ended.Value);
            OwedSettlement owed;
            SlotClaim claim = _slot.Enter(request.Job, request.Grant.Binding, out owed);
            if (claim == SlotClaim.Capacity) return Plain(VideoProcessingStatus.Unavailable);
            if (claim != SlotClaim.Free && claim != SlotClaim.SameJob && claim != SlotClaim.Settle) return Busy();
            try
            {
                if (claim == SlotClaim.Settle) return Settle(request, owed, cancellation);
                return claim == SlotClaim.SameJob ? Resume(request, cancellation) : Open(request, cancellation);
            }
            catch
            {
                Escaped(request.Job);
                throw;
            }
            finally { _slot.EndCall(request.Job); }
        }

        // [Constraint] Protocol: mark retiring (a later ProcessVideo answers Busy and the job stays Pending), then ask
        //   the encoder it received: Retired gives Retired, Owed gives Owed with the acting job, Expired gives Expired.
        //   The EncodeJobSlot keeps the acting job's session and scratch duty. The received encoder owns the native
        //   call/context tail and this waits for its release under the cut; it does not certify physical thread exit.
        public VideoRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            _slot.Retire();
            EncoderRetirement retired = _encoder.Retire(cut, cancellation);
            if (retired == null) return new VideoRetirement(VideoRetirementStatus.Owed, null);
            if (retired.Status == EncoderRetirementStatus.Retired) return new VideoRetirement(VideoRetirementStatus.Retired, null);
            if (retired.Status == EncoderRetirementStatus.Expired) return new VideoRetirement(VideoRetirementStatus.Expired, null);
            return new VideoRetirement(VideoRetirementStatus.Owed, retired.Acting);
        }

        // [Constraint] A fresh attempt for a job the slot was free for: terms, exclusion, job, terminal course or
        //   admission, opening, Processing commit and Begin.
        private VideoProcessingAnswer Open(ProcessVideoRequest request, CancellationToken cancellation)
        {
            JobRef job = request.Job;
            MonotonicCut cut = request.Cut;
            AdmissionTerms admission;
            CaptureTerms capture;
            VideoProcessingStatus? unread = Terms(request, cancellation, out admission, out capture);
            if (unread.HasValue) return Done(job, Plain(unread.Value));
            ExclusionAnswer exclusion = _admission.Acquire(admission.ExclusionScope, cut, cancellation);
            if (exclusion == null || exclusion.Status != ExclusionStatus.Held)
            {
                if (exclusion != null && exclusion.Status == ExclusionStatus.Busy) return Done(job, Busy());
                return Done(job, Plain(exclusion != null && exclusion.Status == ExclusionStatus.Expired ? Lapsed(cut, cancellation) : VideoProcessingStatus.Unavailable));
            }
            _slot.Hold(job, exclusion, null, null);
            EvidenceAnswer read = ReadInventoryRow(request, EvidenceReadSelection.ForJob(job), null, cancellation);
            if (read == null || read.Status != EvidenceReadStatus.Ready) return Done(job, Plain(read == null ? VideoProcessingStatus.Unavailable : ReadStatus(read.Status)));
            JobSummary summary = read.Page.Jobs[0];
            string locator = summary == null ? null : AttemptNames.ScratchLocator(_scratchRoot, summary.Job);
            if (summary == null || summary.Specification == null || locator == null) return Done(job, Plain(VideoProcessingStatus.Unavailable));
            if (summary.Disposition == JobDisposition.Completed || summary.Disposition == JobDisposition.Irrecoverable) return Done(job, Terminal(request, summary, read.Page.Pin, cancellation));
            var encode = new EncodeJob(request.Grant.Binding, job, summary.Windows, summary.Specification, capture, locator);
            if (!_slot.Prepare(job, encode)) return Done(job, Plain(VideoProcessingStatus.Unavailable));
            MachineSample previous = _slot.Previous();
            MachineSample sample = Sample(previous, cut, cancellation);
            if (sample == null)
            {
                VideoProcessingStatus? lapsed = Ended(cut, cancellation);
                if (lapsed.HasValue) return Done(job, Plain(lapsed.Value));
                return Done(job, Defer(request, PendingReason.ResourcesUnknown, summary, null, cancellation));
            }
            if (previous == null) return Done(job, Pending(PendingReason.NotStarted));
            AdmissionDecision decision = _admission.Decide(sample, admission, summary.Specification.MaxVideoBytes, false);
            if (decision == null || decision.Kind != AdmissionDecisionKind.Start) return Done(job, Defer(request, decision == null ? PendingReason.ResourcesUnknown : decision.Reason, summary, null, cancellation));
            OwnedMembers members = _owned.ReadMembers(new OwnedScope(job.ExecutionId, OwnedScopeKind.Execution));
            ProcessRef self = members == null ? null : members.Self;
            if (self == null) return Done(job, Defer(request, PendingReason.ResourcesUnknown, summary, null, cancellation));
            ClockReading clock = _observation.ReadClock();
            if (clock == null || clock.Observed == null) return Done(job, Pending(PendingReason.ResourcesUnknown));
            CleanupOutcome stale = _encoder.RemoveScratch(locator, cut, cancellation);
            if (stale == CleanupOutcome.Remaining)
            {
                VideoProcessingStatus? lapsed = Ended(cut, cancellation);
                return Done(job, Plain(lapsed.HasValue ? lapsed.Value : VideoProcessingStatus.Unavailable));
            }
            var opening = new AttemptOpening(AttemptNames.AttemptId(job, self.Pid, self.StartTime, clock.Observed.ReceiptTick, _slot.NextAttempt()), Predecessor(summary), self.Pid, self.StartTime, clock.Observed);
            ProgressAnswer processing = Record(new ProgressRequest(request.Grant, job, ProgressKind.Processing, PendingReason.None, null, null, locator, opening, cut), cut, cancellation);
            if (processing.Status != AcceptStatus.Accepted && processing.Status != AcceptStatus.Existing) return Done(job, Progress(processing));
            _slot.Hold(job, exclusion, encode, null);
            _slot.Opened(job, opening);
            return Begin(request, encode, admission, cancellation);
        }

        // [Constraint] A call for the job the slot holds: the terms are read again for the between-slice decisions; a
        //   session that Begin has not yet returned is asked for again with the same encode job (the same key resumes
        //   it); a session whose last noted answer was Finalized decodes its output again directly; otherwise the held
        //   session continues from the state its last call left. A held job without an encode job started nothing
        //   native, so it is released (Busy) and the next call opens afresh.
        private VideoProcessingAnswer Resume(ProcessVideoRequest request, CancellationToken cancellation)
        {
            JobRef job = request.Job;
            EncodeJob encode = _slot.HeldEncode(job);
            if (encode == null) return Done(job, Busy());
            if (_slot.LastAnswer(job) == EncodeStatus.Finalized) return Decode(request, encode, cancellation, _slot.HeldCandidate(job));
            IEncodeSession session = _slot.HeldSession(job);
            if (session != null && _slot.AbandonReason(job) != PendingReason.None)
                return Abandon(request, encode, session, _slot.AbandonReason(job), cancellation);
            AdmissionTerms admission;
            CaptureTerms capture;
            VideoProcessingStatus? unread = Terms(request, cancellation, out admission, out capture);
            if (unread.HasValue) return Plain(unread.Value);
            if (session == null) return Begin(request, encode, admission, cancellation);
            return Slices(request, encode, session, admission, cancellation);
        }

        private VideoProcessingAnswer Begin(ProcessVideoRequest request, EncodeJob encode, AdmissionTerms admission, CancellationToken cancellation)
        {
            JobRef job = request.Job;
            IEncodeSession session;
            EncodeOutcome outcome = _encoder.Begin(encode, request.Cut, cancellation, out session);
            if (session != null) _slot.Hold(job, _slot.HeldExclusion(job), encode, session);
            if (outcome == null)
                return session == null ? Plain(VideoProcessingStatus.Unavailable)
                    : Abandon(request, encode, session, PendingReason.ResourcesUnknown, cancellation);
            EncodeStatus begun = outcome.Status;
            _slot.Note(job, begun);
            switch (begun)
            {
                case EncodeStatus.Started:
                    if (session == null) return Plain(VideoProcessingStatus.Unavailable);
                    _slot.Hold(job, _slot.HeldExclusion(job), encode, session);
                    return Slices(request, encode, session, admission, cancellation);
                case EncodeStatus.StartupFailed:
                    return Done(job, Defer(request, PendingReason.StartupFailed, null, _slot.HeldOpening(job), cancellation));
                case EncodeStatus.Failed:
                    return Failed(request, encode, string.IsNullOrEmpty(outcome.Failure) ? "the encoder refused the job's inputs before encoding" : outcome.Failure, cancellation);
                case EncodeStatus.Busy:
                    return Busy();
                default:
                    return Plain(Lapsed(request.Cut, cancellation));
            }
        }

        // [Constraint] Slices until every interval is written, sampling and deciding after each: Continue goes on;
        //   Pause or a deferral abandons with that reason. A session that already ended (a resumed Unfinished
        //   finalization or abandonment) answers its end here and is handled as that end.
        private VideoProcessingAnswer Slices(ProcessVideoRequest request, EncodeJob encode, IEncodeSession session, AdmissionTerms admission, CancellationToken cancellation)
        {
            JobRef job = request.Job;
            MonotonicCut cut = request.Cut;
            while (true)
            {
                EncodeSlice slice = session.EncodeFor(Slice, cut, cancellation);
                EncodeStatus status = slice == null ? EncodeStatus.Unavailable : slice.Status;
                _slot.Note(job, status);
                if (status == EncodeStatus.Finalized) return Decode(request, encode, cancellation);
                if (status == EncodeStatus.Abandoned) return Done(job, Defer(request, Reason(_slot.AbandonReason(job)), null, _slot.HeldOpening(job), cancellation));
                if (status == EncodeStatus.Failed) return Abandon(request, encode, session, PendingReason.None, cancellation);
                if (status == EncodeStatus.Unavailable) return Abandon(request, encode, session, PendingReason.ResourcesUnknown, cancellation);
                if (status == EncodeStatus.Busy) return Busy();
                if (status != EncodeStatus.Started) return Plain(Lapsed(cut, cancellation));
                if (slice.AllFramesWritten) return Finish(request, encode, session, cancellation);
                MachineSample sample = Sample(_slot.Previous(), cut, cancellation);
                if (sample == null)
                {
                    VideoProcessingStatus? lapsed = Ended(cut, cancellation);
                    if (lapsed.HasValue) return Plain(lapsed.Value);
                    return Abandon(request, encode, session, PendingReason.ResourcesUnknown, cancellation);
                }
                AdmissionDecision decision = _admission.Decide(sample, admission, encode.Specification.MaxVideoBytes, true);
                if (decision == null) return Abandon(request, encode, session, PendingReason.ResourcesUnknown, cancellation);
                if (decision.Kind != AdmissionDecisionKind.Continue && decision.Kind != AdmissionDecisionKind.Start) return Abandon(request, encode, session, decision.Reason, cancellation);
            }
        }

        // [Constraint] Abandon joined: Abandoned records the keyed Pending(reason) (Paused when the reason is
        //   unstated); a session that had failed answers its failure, which becomes Irrecoverable; an Unfinished
        //   abandonment records an unkeyed Pending(reason) now, keeps the slot holding with the reason noted, and the
        //   resuming call records the keyed one once the abandonment joined.
        private VideoProcessingAnswer Abandon(ProcessVideoRequest request, EncodeJob encode, IEncodeSession session, PendingReason reason, CancellationToken cancellation)
        {
            JobRef job = request.Job;
            _slot.Abandoning(job, reason);
            EncodeOutcome outcome = session.Abandon(request.Cut, cancellation);
            EncodeStatus status = outcome == null ? EncodeStatus.Unavailable : outcome.Status;
            _slot.Note(job, status);
            if (status == EncodeStatus.Unavailable)
            {
                if (reason == PendingReason.None) _slot.Abandoning(job, PendingReason.ResourcesUnknown);
                return Plain(VideoProcessingStatus.Unavailable);
            }
            if (status == EncodeStatus.Abandoned) return Done(job, Defer(request, Reason(reason), null, _slot.HeldOpening(job), cancellation));
            if (status == EncodeStatus.Failed) return Failed(request, encode, outcome == null || string.IsNullOrEmpty(outcome.Failure) ? "the encode failed" : outcome.Failure, cancellation);
            if (status == EncodeStatus.Finalized) return Decode(request, encode, cancellation);
            if (status == EncodeStatus.Busy) return Busy();
            if (status == EncodeStatus.Unfinished) return Defer(request, Reason(reason), null, null, cancellation);
            return Plain(Lapsed(request.Cut, cancellation));
        }

        private VideoProcessingAnswer Finish(ProcessVideoRequest request, EncodeJob encode, IEncodeSession session, CancellationToken cancellation)
        {
            JobRef job = request.Job;
            EncodeOutcome outcome = session.Finalize(request.Cut, cancellation);
            EncodeStatus status = outcome == null ? EncodeStatus.Unavailable : outcome.Status;
            _slot.Note(job, status);
            if (status == EncodeStatus.Unavailable) return Abandon(request, encode, session, PendingReason.ResourcesUnknown, cancellation);
            if (status == EncodeStatus.Finalized) return Decode(request, encode, cancellation);
            if (status == EncodeStatus.Failed) return Failed(request, encode, outcome == null || string.IsNullOrEmpty(outcome.Failure) ? "the encode could not be finalized" : outcome.Failure, cancellation);
            if (status == EncodeStatus.Abandoned) return Done(job, Defer(request, Reason(_slot.AbandonReason(job)), null, _slot.HeldOpening(job), cancellation));
            if (status == EncodeStatus.Busy) return Busy();
            return Plain(Lapsed(request.Cut, cancellation));
        }

        // [Constraint] The finalized output decoded back against its represented timeline (EncodeTimeline.Compare). A
        //   decode that is still acting (Unfinished) keeps the slot, session and exclusion, so the next call decodes
        //   the same finalized output again. Once no native call acts, the job is handed from the slot to settlement
        //   custody in one step (Hand) and the exclusion released before any bookkeeping, so another job can encode
        //   while this one's settlement is owed and no call can find the job unclaimed: a decode that did not run
        //   (Busy, Unavailable, Expired) stays owed as Decode; Matches is owed as Complete, unless the decoded output
        //   positively exceeds the job's frozen MaxVideoBytes, which is a failed transformation; a contradicted
        //   count, excess samples or an undecodable output are failed transformations (Fail); Unestablished or a timing
        //   mismatch to the empirical model is owed as Unverified/Uncertain, never Irrecoverable. An observed candidate
        //   binding stays exact across reinspection and any native tail; changed bytes never substitute for it.
        private VideoProcessingAnswer Decode(ProcessVideoRequest request, EncodeJob encode, CancellationToken cancellation, ContentBinding expectedBinding = null)
        {
            JobRef job = request.Job;
            ImmutableArray<TimelineInterval> timeline = EncodeTimeline.Represented(encode.Windows);
            if (timeline.IsDefault) return Owed(job, new OwedSettlement(encode, SettlementPhase.Unverified, expectedBinding, null, null), Plain(VideoProcessingStatus.Uncertain));
            DecodeBackOutcome decoded = _encoder.DecodeBack(encode.ScratchLocator, timeline.Length, request.Cut, cancellation);
            DecodeBackStatus status = decoded == null ? DecodeBackStatus.Unavailable : decoded.Status;
            _slot.ObserveCandidate(job, decoded == null ? null : decoded.Binding);
            expectedBinding = expectedBinding ?? _slot.HeldCandidate(job);
            if (status == DecodeBackStatus.Unfinished) return Plain(Lapsed(request.Cut, cancellation));
            if (expectedBinding != null &&
                ((decoded != null && decoded.Binding != null && (expectedBinding.Length != decoded.Binding.Length || !string.Equals(expectedBinding.Sha256, decoded.Binding.Sha256, StringComparison.Ordinal))) ||
                ((status == DecodeBackStatus.Decoded || status == DecodeBackStatus.ExcessSamples || status == DecodeBackStatus.Undecodable) && (decoded == null || decoded.Binding == null))))
                return Owed(job, new OwedSettlement(encode, SettlementPhase.Unverified, expectedBinding, null, null), Plain(VideoProcessingStatus.Uncertain));
            if (status == DecodeBackStatus.Undecodable) return Failed(request, encode, "the encoded output could not be decoded back", cancellation);
            if (status != DecodeBackStatus.Decoded && status != DecodeBackStatus.ExcessSamples)
            {
                VideoProcessingAnswer unrun = status == DecodeBackStatus.Busy ? Busy() : Plain(status == DecodeBackStatus.Expired ? Lapsed(request.Cut, cancellation) : VideoProcessingStatus.Unavailable);
                return Owed(job, new OwedSettlement(encode, SettlementPhase.Decode, expectedBinding, null, null), unrun);
            }
            switch (EncodeTimeline.Compare(timeline, decoded))
            {
                case TimelineVerdict.Matches:
                    if (decoded.Binding.Length > encode.Specification.MaxVideoBytes) return Failed(request, encode, "the encoded output exceeds the job's output bound", cancellation);
                    var candidate = new OwedSettlement(encode, SettlementPhase.Complete, decoded.Binding, null, null);
                    Handoff(job, candidate);
                    return Complete(request, candidate, cancellation);
                case TimelineVerdict.CountDiffers:
                    return Failed(request, encode, "the decoded output's sample count differs from its timeline", cancellation);
                case TimelineVerdict.TimingDiffers:
                    return Owed(job, new OwedSettlement(encode, SettlementPhase.Unverified, decoded.Binding, null, null), Plain(VideoProcessingStatus.Uncertain));
                case TimelineVerdict.ExcessSamples:
                    return Failed(request, encode, "the decoded output holds more samples than its timeline", cancellation);
                default:
                    return Owed(job, new OwedSettlement(encode, SettlementPhase.Unverified, decoded.Binding, null, null), Plain(VideoProcessingStatus.Uncertain));
            }
        }

        // [Constraint] A call for a job whose settlement is owed (this call now settling it, so a concurrent call for
        //   the job is Busy) retries only that phase, never a new attempt or encode of the same inputs. The job is
        //   read first. Native work holds the configured exclusion, taken here (Busy, Expired or Unavailable when it
        //   is not Held, the settlement still owed): removing a terminal job's open scratch (the terminal course,
        //   after which nothing is owed), and Decode/Unverified, which move the job into the slot in one step
        //   (Reclaim) to
        //   decode only the retained candidate under this request's cut and original binding. Complete/Fail retry
        //   their commit,
        //   holding no exclusion. The exclusion taken for the terminal course is released even when the scratch removal
        //   throws (the settlement then stays owed). No admission decision is taken for the re-decode, nor for a
        //   fresh attempt's Resume into Decode: admission gates starting or continuing an encode against the machine's
        //   load, while a decode-back only reads an output that was already finalized, writes nothing (so the disk test
        //   is moot) and is bounded by the call's cut; a deferral would only leave the finished output owed without
        //   progress. It is native CPU work that the start and pause thresholds do not gate.
        private VideoProcessingAnswer Settle(ProcessVideoRequest request, OwedSettlement owed, CancellationToken cancellation)
        {
            JobRef job = request.Job;
            EvidenceAnswer read = ReadInventoryRow(request, EvidenceReadSelection.ForJob(job), null, cancellation);
            JobSummary summary = read == null || read.Status != EvidenceReadStatus.Ready ? null : read.Page.Jobs[0];
            if (summary == null)
            {
                _slot.Owe(owed);
                return Plain(read == null ? VideoProcessingStatus.Unavailable : ReadStatus(read.Status));
            }
            bool terminal = summary.Disposition == JobDisposition.Completed || summary.Disposition == JobDisposition.Irrecoverable;
            if (!terminal && owed.Phase == SettlementPhase.Complete) return Complete(request, owed, cancellation);
            if (!terminal && owed.Phase == SettlementPhase.Fail) return Fail(request, owed, cancellation);
            AdmissionTerms admission;
            CaptureTerms capture;
            VideoProcessingStatus? unread = Terms(request, cancellation, out admission, out capture);
            if (unread.HasValue)
            {
                _slot.Owe(owed);
                return Plain(unread.Value);
            }
            ExclusionAnswer exclusion = _admission.Acquire(admission.ExclusionScope, request.Cut, cancellation);
            if (exclusion == null || exclusion.Status != ExclusionStatus.Held)
            {
                _slot.Owe(owed);
                if (exclusion != null && exclusion.Status == ExclusionStatus.Busy) return Busy();
                return Plain(exclusion != null && exclusion.Status == ExclusionStatus.Expired ? Lapsed(request.Cut, cancellation) : VideoProcessingStatus.Unavailable);
            }
            if (terminal)
            {
                try
                {
                    VideoProcessingAnswer settled = Terminal(request, summary, read.Page.Pin, cancellation);
                    if (settled.Status == VideoProcessingStatus.Completed || settled.Status == VideoProcessingStatus.Irrecoverable) _slot.Settled(job);
                    else _slot.Owe(owed);
                    return settled;
                }
                finally
                {
                    _admission.Release(exclusion);
                }
            }
            if (!_slot.Reclaim(job, exclusion))
            {
                _admission.Release(exclusion);
                _slot.Owe(owed);
                return Busy();
            }
            return Decode(request, owed.Encode, cancellation, owed.Binding);
        }

        // [Constraint] The Completed commit of the retained candidate: Accepted or Existing removes the scratch and
        //   answers Completed with the owner-issued reference; a content rejection (Malformed, Truncated,
        //   UnsupportedLayout) fails the job; a race (BindingMismatch, Changed) leaves the candidate unestablished,
        //   so nothing is retained: the job stays Processing (the answer is Pending) with its scratch for the next
        //   attempt; any other answer keeps the candidate owed (an OverBound refusal of a candidate within the job's
        //   own bound is not that finding). The commit holds no exclusion: the native work behind it joined.
        private VideoProcessingAnswer Complete(ProcessVideoRequest request, OwedSettlement owed, CancellationToken cancellation)
        {
            JobRef job = request.Job;
            string locator = owed.ScratchLocator;
            ProgressAnswer completed = Record(new ProgressRequest(request.Grant, job, ProgressKind.Completed, PendingReason.None, null, new VideoCandidate(locator, owed.Binding), null, null, request.Cut), request.Cut, cancellation);
            if (completed.Status == AcceptStatus.Accepted || completed.Status == AcceptStatus.Existing)
            {
                CleanupOutcome scratch = _encoder.RemoveScratch(locator, request.Cut, cancellation);
                _slot.Settled(job);
                return new VideoProcessingAnswer(VideoProcessingStatus.Completed, completed.VerifiedOutput, PendingReason.None, null, scratch);
            }
            if (completed.Status == AcceptStatus.Refused)
            {
                if (completed.Rejection == CandidateRejection.Malformed) return Fail(request, Failure(owed, "the inventory rejected the encoded output as malformed"), cancellation);
                if (completed.Rejection == CandidateRejection.Truncated) return Fail(request, Failure(owed, "the inventory rejected the encoded output as truncated"), cancellation);
                if (completed.Rejection == CandidateRejection.UnsupportedLayout) return Fail(request, Failure(owed, "the inventory rejected the encoded output's layout as unsupported"), cancellation);
                if (completed.Rejection == CandidateRejection.BindingMismatch || completed.Rejection == CandidateRejection.Changed)
                {
                    _slot.Settled(job);
                    return Pending(PendingReason.None);
                }
            }
            _slot.Owe(owed);
            return Progress(completed);
        }

        // [Constraint] The Irrecoverable commit of a failed transformation: the reason as observed (bounded at its
        //   source: these fixed texts, or the Mechanism's failure of at most 256 characters, so no byte is omitted) and
        //   the clock read once, frozen into the JobFailure that every retry resends. No clock reading records nothing
        //   and keeps the finding owed (Unavailable): a missing clock is recoverable, never itself a failure; the
        //   first later reading then freezes the JobFailure, so its time is that later finding, not the moment the
        //   failure was observed. Accepted or Existing removes the scratch; any other answer keeps the finding owed and
        //   the scratch under its duty. The commit holds no exclusion: the native work behind it joined.
        private VideoProcessingAnswer Fail(ProcessVideoRequest request, OwedSettlement owed, CancellationToken cancellation)
        {
            JobRef job = request.Job;
            JobFailure failure = owed.Failure;
            if (failure == null)
            {
                ClockReading clock = _observation.ReadClock();
                if (clock == null || clock.Observed == null)
                {
                    _slot.Owe(owed);
                    return Plain(VideoProcessingStatus.Unavailable);
                }
                failure = new JobFailure(owed.Reason, 0, clock.Observed);
                owed = new OwedSettlement(owed, owed.Binding, owed.Reason, failure);
            }
            ProgressAnswer failed = Record(new ProgressRequest(request.Grant, job, ProgressKind.Irrecoverable, PendingReason.None, failure, null, null, null, request.Cut), request.Cut, cancellation);
            if (failed.Status == AcceptStatus.Accepted || failed.Status == AcceptStatus.Existing)
            {
                CleanupOutcome scratch = _encoder.RemoveScratch(owed.ScratchLocator, request.Cut, cancellation);
                _slot.Settled(job);
                return new VideoProcessingAnswer(VideoProcessingStatus.Irrecoverable, null, PendingReason.None, failure.Reason, scratch);
            }
            _slot.Owe(owed);
            return failed.Status == AcceptStatus.Refused ? Plain(VideoProcessingStatus.Refused) : Progress(failed);
        }

        // [Constraint] A failed transformation after native work joined: the job is handed to custody (Hand) and the
        //   exclusion released, then the failure is recorded.
        private VideoProcessingAnswer Failed(ProcessVideoRequest request, EncodeJob encode, string reason, CancellationToken cancellation)
        {
            OwedSettlement failure = new OwedSettlement(encode, SettlementPhase.Fail, _slot.HeldCandidate(request.Job), reason, null);
            Handoff(request.Job, failure);
            return Fail(request, failure, cancellation);
        }

        // [Constraint] Hands the job from the slot to settlement custody in one step (this call still settling it),
        //   then releases the exclusion the slot held.
        private void Handoff(JobRef job, OwedSettlement owed)
        {
            ExclusionAnswer held = _slot.Hand(job, owed);
            if (held != null) _admission.Release(held);
        }

        // [Constraint] Hands the job to custody and leaves the settlement owed, ending this call with answer.
        private VideoProcessingAnswer Owed(JobRef job, OwedSettlement owed, VideoProcessingAnswer answer)
        {
            Handoff(job, owed);
            _slot.Owe(owed);
            return answer;
        }

        private static OwedSettlement Failure(OwedSettlement basis, string reason)
        {
            return new OwedSettlement(basis, basis.Binding, reason, null);
        }

        // [Constraint] Records Pending(reason) and answers Pending with it. Opening is the ended attempt's frozen
        //   AttemptOpening, exactly as its Processing commit sent it, passed only once that attempt's native work
        //   joined (its session abandoned or finalized, or its sink positively never started): the deferral then ends
        //   that attempt as Deferred. Null ends no attempt: a deferral before any attempt, or one recorded while the
        //   abandonment still acts (the attempt stays Open until a later call records the keyed deferral). An unkeyed
        //   deferral whose summary already reads Pending with that reason is answered without a second commit.
        private VideoProcessingAnswer Defer(ProcessVideoRequest request, PendingReason reason, JobSummary summary, AttemptOpening opening, CancellationToken cancellation)
        {
            if (opening == null && summary != null && summary.Disposition == JobDisposition.Pending && summary.Pending == reason) return Pending(reason);
            ProgressAnswer deferred = Record(new ProgressRequest(request.Grant, request.Job, ProgressKind.Pending, reason, null, null, null, opening, request.Cut), request.Cut, cancellation);
            if (deferred.Status == AcceptStatus.Accepted || deferred.Status == AcceptStatus.Existing) return Pending(reason);
            return Progress(deferred);
        }

        // [Constraint] A terminal job is never encoded again: an open EncoderScratch duty of this job has its scratch
        //   removed at the duty's locator and the outcome answered with the terminal disposition.
        private VideoProcessingAnswer Terminal(ProcessVideoRequest request, JobSummary summary, InventoryReadPin pin, CancellationToken cancellation)
        {
            CleanupOutcome? scratch = null;
            EvidenceAnswer read = ReadInventoryRow(request, EvidenceReadSelection.ForJobCleanup(summary.Job), pin, cancellation);
            if (read == null) return Plain(VideoProcessingStatus.Unavailable);
            if (read.Status == EvidenceReadStatus.Ready)
            {
                CleanupDuty duty = read.Page.Cleanup[0];
                if (!duty.Done) scratch = _encoder.RemoveScratch(duty.Locator, request.Cut, cancellation);
            }
            else if (read.Status != EvidenceReadStatus.SelectionAbsent) return Plain(ReadStatus(read.Status));
            if (summary.Disposition == JobDisposition.Completed) return new VideoProcessingAnswer(VideoProcessingStatus.Completed, summary.VerifiedOutput, PendingReason.None, null, scratch);
            return new VideoProcessingAnswer(VideoProcessingStatus.Irrecoverable, null, PendingReason.None, summary.Failure == null ? null : summary.Failure.Reason, scratch);
        }

        private EvidenceAnswer ReadInventoryRow(ProcessVideoRequest request, EvidenceReadSelection selection, InventoryReadPin expected, CancellationToken cancellation)
        {
            EvidenceReadCursor cursor = null;
            long passes = -1, offset = -1;
            try
            {
                while (true)
                {
                    VideoProcessingStatus? ended = Ended(request.Cut, cancellation);
                    if (ended.HasValue) return InventoryEnded(ended.Value);
                    EvidenceAnswer read = _evidence.ReadEvidence(new ReadEvidenceRequest(request.Grant.Binding,
                        expected == null ? null : new InventoryReadExpectation(expected, 0), selection, 0,
                        _inventoryPageBudget, _inventoryWorkBudget, cursor, request.Cut), cancellation);
                    EvidenceReadProgress progress = read == null ? null : read.Progress;
                    if (progress != null && progress.Continuation != null) cursor = progress.Continuation;
                    ended = Ended(request.Cut, cancellation);
                    if (ended.HasValue) return InventoryEnded(ended.Value);
                    if (read == null) return null;
                    if (read.Status == EvidenceReadStatus.Scanning)
                    {
                        if (progress == null || cursor == null || string.IsNullOrEmpty(cursor.Token) || progress.CompletedPasses < 0
                            || progress.NextInputOffset < 0 || progress.CompletedPasses < passes
                            || progress.CompletedPasses == passes && progress.NextInputOffset <= offset) return null;
                        passes = progress.CompletedPasses;
                        offset = progress.NextInputOffset;
                        continue;
                    }
                    if (read.Status == EvidenceReadStatus.SelectionAbsent)
                    {
                        EvidenceReadConclusion conclusion = read.Conclusion;
                        return selection.Kind == EvidenceReadKind.JobCleanup && conclusion != null && conclusion.Issue == EvidenceSelectionIssue.None
                            && InventoryPinFor(conclusion.Pin, request.Grant.Binding, expected) && SameInventorySelection(selection, conclusion.Selection) ? read : null;
                    }
                    if (read.Status != EvidenceReadStatus.Ready) return read;
                    EvidenceReadPage page = read.Page;
                    if (page == null || !InventoryPinFor(page.Pin, request.Grant.Binding, expected) || !SameInventorySelection(selection, page.Selection)
                        || page.FromIndex != 0 || page.End != SourcePageEnd.Complete || page.Continuation != null) return null;
                    if (selection.Kind == EvidenceReadKind.Job)
                        return !page.Jobs.IsDefault && page.Jobs.Length == 1 && page.Jobs[0] != null && Same(page.Jobs[0].Job, selection.Job) ? read : null;
                    return !page.Cleanup.IsDefault && page.Cleanup.Length == 1 && page.Cleanup[0] != null
                        && page.Cleanup[0].Kind == CleanupKind.EncoderScratch && page.Cleanup[0].Locator != null
                        && Same(page.Cleanup[0].Job, selection.Job) ? read : null;
                }
            }
            finally { if (cursor != null) _evidence.ReleaseEvidenceRead(cursor); }
        }

        private static bool SameInventorySelection(EvidenceReadSelection a, EvidenceReadSelection b)
        { return a != null && b != null && a.Kind == b.Kind && Same(a.Job, b.Job); }

        private static bool InventoryPinFor(InventoryReadPin pin, ExecutionBinding binding, InventoryReadPin expected)
        {
            return pin != null && pin.Binding != null && binding != null && pin.Binding.Root != null && binding.Root != null
                && string.Equals(pin.Binding.Root.Identity, binding.Root.Identity) && string.Equals(pin.Binding.ActivationId, binding.ActivationId)
                && SameExecutionId(pin.Binding.ExecutionId, binding.ExecutionId)
                && pin.Revision >= 0 && pin.CommittedEndOffset >= 0 && !string.IsNullOrEmpty(pin.TailDigest)
                && (expected == null || pin.Revision == expected.Revision && pin.CommittedEndOffset == expected.CommittedEndOffset
                    && string.Equals(pin.TailDigest, expected.TailDigest));
        }

        private static EvidenceAnswer InventoryEnded(VideoProcessingStatus ended)
        { return new EvidenceAnswer(ended == VideoProcessingStatus.Cancelled ? EvidenceReadStatus.Cancelled : EvidenceReadStatus.Expired, null, null, null, SourceReadIssue.None); }

        // [Constraint] The activation's frozen terms: a found history whose frozen policy is Resolved with admission
        //   and capture terms; anything else is not established here (Unavailable, or the read's own Refused, Expired
        //   or Cancelled).
        private VideoProcessingStatus? Terms(ProcessVideoRequest request, CancellationToken cancellation, out AdmissionTerms admission, out CaptureTerms capture)
        {
            admission = null;
            capture = null;
            ExecutionReadCursor cursor = null;
            ExecutionHistoryPin captured = null;
            long passes = -1, offset = -1;
            try
            {
                while (true)
                {
                    VideoProcessingStatus? ended = Ended(request.Cut, cancellation);
                    if (ended.HasValue) return ended;
                    ReadExecutionResult read = _history.ReadExecution(new ReadExecutionRequest(request.Grant.Binding, null,
                        ExecutionReadSelection.ForSummary(), _readPageBudget, _readWorkBudget, cursor, request.Cut), cancellation);
                    ExecutionReadProgress progress = read == null ? null : read.Progress;
                    if (progress != null && progress.Continuation != null) cursor = progress.Continuation;
                    ended = Ended(request.Cut, cancellation);
                    if (ended.HasValue) return ended;
                    if (read == null) return VideoProcessingStatus.Unavailable;
                    if (read.Status == ReadExecutionStatus.Scanning)
                    {
                        if (progress == null || cursor == null || string.IsNullOrEmpty(cursor.Token) || !TermsPinFor(progress.CapturedPin, request.Grant.Binding)
                            || captured != null && !SameTermsPin(captured, progress.CapturedPin) || progress.CompletedPasses < 0
                            || progress.NextOffset < 0 || progress.NextOffset > progress.CapturedPin.CommittedEndOffset
                            || progress.CompletedPasses < passes || progress.CompletedPasses == passes && progress.NextOffset <= offset)
                            return VideoProcessingStatus.Unavailable;
                        captured = progress.CapturedPin;
                        passes = progress.CompletedPasses;
                        offset = progress.NextOffset;
                        continue;
                    }
                    if (read.Status == ReadExecutionStatus.Expired) return VideoProcessingStatus.Expired;
                    if (read.Status == ReadExecutionStatus.Cancelled) return VideoProcessingStatus.Cancelled;
                    if (read.Status == ReadExecutionStatus.Refused) return VideoProcessingStatus.Refused;
                    if (read.Status != ReadExecutionStatus.Ready || read.Page == null || read.Page.Summary == null || read.Page.Summary.Activation == null
                        || read.Page.Selection == null || read.Page.Selection.Kind != ExecutionReadKind.Summary || !TermsPinFor(read.Page.Pin, request.Grant.Binding)
                        || captured != null && !SameTermsPin(captured, read.Page.Pin)) return VideoProcessingStatus.Unavailable;
                    FrozenPolicyResolution policy = read.Page.Summary.Activation.Policy;
                    if (policy == null || policy.Kind != FrozenPolicyKind.Resolved || policy.Terms == null || policy.Terms.Admission == null || policy.Terms.Capture == null) return VideoProcessingStatus.Unavailable;
                    admission = policy.Terms.Admission;
                    capture = policy.Terms.Capture;
                    return null;
                }
            }
            finally { if (cursor != null) _history.ReleaseRead(cursor); }
        }

        private static bool TermsPinFor(ExecutionHistoryPin pin, ExecutionBinding binding)
        {
            return pin != null && pin.Revision >= 0 && pin.CommittedEndOffset >= 0 && !string.IsNullOrEmpty(pin.TailDigest)
                && pin.Binding != null && binding != null && pin.Binding.Root != null && binding.Root != null
                && string.Equals(pin.Binding.Root.Identity, binding.Root.Identity) && string.Equals(pin.Binding.ActivationId, binding.ActivationId)
                && SameExecutionId(pin.Binding.ExecutionId, binding.ExecutionId);
        }

        private static bool SameTermsPin(ExecutionHistoryPin a, ExecutionHistoryPin b)
        { return TermsPinFor(a, b == null ? null : b.Binding) && a.Revision == b.Revision && a.CommittedEndOffset == b.CommittedEndOffset && string.Equals(a.TailDigest, b.TailDigest); }

        // [Constraint] The scratch root is provided first (IEncoder.PrepareScratchRoot), so the free-disk reading is
        //   of the volume the scratch will be written on even before any session created the root; a root that could
        //   not be provided leaves that reading unreadable (ResourcesUnknown), never a low free-space value.
        private MachineSample Sample(MachineSample previous, MonotonicCut cut, CancellationToken cancellation)
        {
            _encoder.PrepareScratchRoot(cut, cancellation);
            MachineSampleResult result = _observation.SampleMachine(new MachineSampleRequest(_scratchRoot, ImmutableArray<ProcessRef>.Empty, previous, cut), cancellation);
            if (result == null || result.Status != ReadingStatus.Found || result.Sample == null) return null;
            _slot.Sampled(result.Sample);
            return result.Sample;
        }

        // [Constraint] One resend of the same request value on an Uncertain reply while the cut admits it.
        private ProgressAnswer Record(ProgressRequest progress, MonotonicCut cut, CancellationToken cancellation)
        {
            ProgressAnswer answer = _jobs.RecordWorkProgress(progress, cancellation);
            if (answer != null && answer.Status == AcceptStatus.Uncertain && !Ended(cut, cancellation).HasValue) answer = _jobs.RecordWorkProgress(progress, cancellation);
            return answer ?? new ProgressAnswer(AcceptStatus.Unavailable, null, CandidateRejection.None, EvidenceRefusal.None, 0);
        }

        // [Constraint] A commit that did not establish its fact: a race (Refused Changed or BindingMismatch) stays
        //   Pending; every other answer is the caller's as such.
        private static VideoProcessingAnswer Progress(ProgressAnswer answer)
        {
            switch (answer.Status)
            {
                case AcceptStatus.Uncertain: return Plain(VideoProcessingStatus.Uncertain);
                case AcceptStatus.StaleAuthority: return Plain(VideoProcessingStatus.StaleAuthority);
                case AcceptStatus.Expired: return Plain(VideoProcessingStatus.Expired);
                case AcceptStatus.Cancelled: return Plain(VideoProcessingStatus.Cancelled);
                case AcceptStatus.Refused: return answer.Rejection == CandidateRejection.Changed || answer.Rejection == CandidateRejection.BindingMismatch ? Pending(PendingReason.None) : Plain(VideoProcessingStatus.Refused);
                default: return Plain(VideoProcessingStatus.Unavailable);
            }
        }

        // [Constraint] the open attempt the opener read: the latest attempt while it is Open, otherwise none.
        private static string Predecessor(JobSummary summary)
        {
            AttemptSummary attempts = summary.Attempts;
            if (attempts == null || attempts.Latest == null || attempts.Latest.State != AttemptState.Open) return null;
            return attempts.Latest.AttemptId;
        }

        private static bool Same(JobRef first, JobRef second)
        {
            if (first == null || second == null) return false;
            return SameExecutionId(first.ExecutionId, second.ExecutionId) && string.Equals(first.JobId, second.JobId) && string.Equals(first.TriggerId, second.TriggerId) && first.AcceptedRevision == second.AcceptedRevision;
        }

        private static bool SameExecutionId(string a, string b)
        {
            if (a == null || b == null) return a == b;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                char x = a[i], y = b[i];
                if (x >= 'A' && x <= 'Z') x = (char)(x + ('a' - 'A'));
                if (y >= 'A' && y <= 'Z') y = (char)(y + ('a' - 'A'));
                if (x != y) return false;
            }
            return true;
        }

        // [Constraint] Ends the call and the attempt: the exclusion is released only after the slot let go of the job,
        //   whose session (if any) already answered its finalization or abandonment.
        private VideoProcessingAnswer Done(JobRef job, VideoProcessingAnswer answer)
        {
            ExclusionAnswer held = _slot.HeldExclusion(job);
            _slot.Release(job);
            if (held != null) _admission.Release(held);
            return answer;
        }

        // [Constraint] An exception left this call: with an encode job held the attempt may own a session or an acting
        //   native call, so the slot keeps everything for the next call; without one nothing native was started, so the
        //   attempt ends as by Done.
        private void Escaped(JobRef job)
        {
            if (_slot.HeldEncode(job) == null) Done(job, null);
        }


        private VideoProcessingStatus? Ended(MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return VideoProcessingStatus.Expired;
            if (end == CutEnd.Withdrawn) return VideoProcessingStatus.Cancelled;
            return null;
        }

        // [Constraint] the answer for a step that did not answer within the cut: Cancelled only when the token alone
        //   ended, otherwise Expired.
        private VideoProcessingStatus Lapsed(MonotonicCut cut, CancellationToken cancellation)
        {
            VideoProcessingStatus? ended = Ended(cut, cancellation);
            return ended.HasValue ? ended.Value : VideoProcessingStatus.Expired;
        }

        private static VideoProcessingStatus ReadStatus(EvidenceReadStatus status)
        {
            if (status == EvidenceReadStatus.Expired) return VideoProcessingStatus.Expired;
            if (status == EvidenceReadStatus.Cancelled) return VideoProcessingStatus.Cancelled;
            if (status == EvidenceReadStatus.Refused) return VideoProcessingStatus.Refused;
            return VideoProcessingStatus.Unavailable;
        }

        private static PendingReason Reason(PendingReason reason)
        {
            return reason == PendingReason.None ? PendingReason.Paused : reason;
        }

        private static VideoProcessingAnswer Plain(VideoProcessingStatus status)
        {
            return new VideoProcessingAnswer(status, null, PendingReason.None, null, null);
        }

        private static VideoProcessingAnswer Pending(PendingReason reason)
        {
            return new VideoProcessingAnswer(VideoProcessingStatus.Pending, null, reason, null, null);
        }

        private static VideoProcessingAnswer Busy()
        {
            return new VideoProcessingAnswer(VideoProcessingStatus.Busy, null, PendingReason.EncoderBusy, null, null);
        }
    }
}
