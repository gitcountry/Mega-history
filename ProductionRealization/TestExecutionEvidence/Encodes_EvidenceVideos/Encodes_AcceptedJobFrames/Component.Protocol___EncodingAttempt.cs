//◆ Scope: Drive one actual native encode attempt through admission, verification and physical retirement.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal sealed class EncodingAttempt : IVideoProcessing, IVideoRetirement
    {
        private VideoProcessingAnswer _discardVerdict;
        private readonly IEncoder _encoder;
        private readonly IEncodingAdmission _admission;
        private readonly IHostObservation _observation;
        private readonly EncodeJobSlot _slot;
        private readonly TimeProvider _time;
        //◆ Invariant:    The exact port-issued exclusion hold changes only in an entered turn or during retirement with
        //◆               no entered turn. The slot publishes the turn's hold state when it ends.
        private ExclusionAnswer _hold;
        //◆ Invariant:    An Acquire that escapes before giving a token leaves exclusion tenure unknown. This attempt
        //◆               stays owed for the life of the process: the owner cannot acquire again, discharge custody or
        //◆               classify that uncertainty as a durable fault.
        private bool _unknownAcquisition;
        //◆ Invariant:    The last found machine reading belongs to this unit across attempts. It opens the next
        //◆               measured CPU interval. A first reading cannot establish a busy share.
        private MachineSample _previous;

        //◆ Invariant:    The established phase belongs to the exact held attempt and changes only on an observed
        //◆               qualifying answer. Custody release clears it; an escaped release preserves it.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Resume the exact next phase, including an owed ending.
        //◇   Because:    The native owner reserves a completed answer for the exact operation. Replaying another phase
        //◇               would return Busy and strand that answer.
        private EstablishedPhase _established;

        //◆ BoundInference:
        //◆   From:       The established phase of the held attempt.
        //◆   Warrants:   Nothing still owes a complete slice. Written owes finalize. Finalized, from finalize or the
        //◆               owed ending, owes verification. Ending owes exactly Abandon on the same session.
        private enum EstablishedPhase { Nothing, Written, Finalized, Ending }

        internal EncodingAttempt(IEncoder encoder, IEncodingAdmission admission, IHostObservation observation,
            EncodeJobSlot slot, TimeProvider time)
        {
            _encoder = encoder;
            _admission = admission;
            _observation = observation;
            _slot = slot;
            _time = time;
        }

        //◆ Precondition: A bindable request and a scratch locator whose shape is authorized before native work.
        //◆ Duty:
        //◆   Actor:      EncodingAttempt.
        //◆   Do:         Check the original cut and token before each native submission. Once either ends, retain any
        //◆               work still owed.
        //◆ Invariant:    Custody and exclusion end only after observing native work ended and resolving the attempt's
        //◆               own scratch.
        public VideoProcessingAnswer ProcessVideo(ProcessVideoRequest request, CancellationToken cancellation)
        {
            if (request == null) return Answer(VideoProcessingStatus.Refused, VideoPendingReason.None);
            CutEnd end = request.Cut.End(_time.GetElapsedTime(request.Cut.EntryTimestamp),
                cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return Answer(VideoProcessingStatus.Expired, VideoPendingReason.None);
            if (end == CutEnd.Withdrawn) return Answer(VideoProcessingStatus.Cancelled, VideoPendingReason.None);
            if (!Identified(request.Binding, request.Job, request.AttemptId)
                || request.Specification == null || request.Capture == null
                || request.Capture.SampleCadence <= TimeSpan.Zero
                || !Absolute(request.ScratchLocator)
                || request.Losses.IsDefault
                || EncodeTimeline.Represented(request.Windows).IsDefault)
                return Answer(VideoProcessingStatus.Refused, VideoPendingReason.None);

            var asked = new EncodeJob(request.Binding, request.Job, request.Windows, request.Losses,
                request.Specification, request.Capture, request.AttemptId, request.ScratchLocator);
            IEncodeSession session;
            SlotStanding standing = _slot.TryEnter(asked, out session);
            if (standing == SlotStanding.Retiring)
                return Answer(VideoProcessingStatus.Refused, VideoPendingReason.None);
            if (standing == SlotStanding.OtherAttempt || standing == SlotStanding.InCall)
                return Answer(VideoProcessingStatus.Busy, VideoPendingReason.EncoderBusy);
            EncodeJob held = _slot.ReadActive();
            if (held == null) return Answer(VideoProcessingStatus.Uncertain, VideoPendingReason.None);
            if (held.OutputRelativePath != null)
                return Keep(held, session, Answer(VideoProcessingStatus.Busy, VideoPendingReason.EncoderBusy));
            try
            {
                return Course(held, ref session, request.Admission, request.Cut, cancellation);
            }
            catch (Exception)
            {
                //◆ Invariant:    An escaping collaborator fault reaches the caller and preserves this attempt's session
                //◆               and exclusion hold.
                _slot.Retain(held, session);
                throw;
            }
        }

        //◆ Precondition:
        //◆   Requires:   The caller entered the slot and owns the turn until this answer or its exception path.
        //◆   By:         The calling protocol.
        //◆ Invariant:    Course uses the held attempt's frozen windows, specification, capture terms and scratch
        //◆               locator, together with this execution's frozen admission policy.
        private VideoProcessingAnswer Course(EncodeJob held, ref IEncodeSession session, AdmissionTerms terms,
            MonotonicCut cut, CancellationToken cancellation)
        {
            if (_unknownAcquisition)
                return Keep(held, session, Answer(VideoProcessingStatus.Uncertain, VideoPendingReason.None));

            if (_discardVerdict != null) return ContinueDiscard(held, session, cut, cancellation);

            //◆ Duty:
            //◆   When:       When prior cleanup is still owed.
            //◆   Actor:      EncodingAttempt.
            //◆   Do:         Continue owed scratch removal first, or resume the owed native ending, before measurement,
            //◆               admission, acquisition or opening. After an owed Finalized reply, proceed to ordinary
            //◆               verification.
            if (_established == EstablishedPhase.Ending)
            {
                if (session == null)
                    return Keep(held, session, Answer(VideoProcessingStatus.Uncertain, VideoPendingReason.None));
                VideoProcessingAnswer owed = EndOwedSession(held, session, cut, cancellation);
                if (owed != null) return owed;
            }

            ImmutableArray<TimelineInterval> represented = EncodeTimeline.Represented(held.Windows);
            if (represented.IsDefault)
                return EndByCustody(held, session, Answer(VideoProcessingStatus.Refused, VideoPendingReason.None));

            MachineSampleResult reading = Measured(held, cut, cancellation);
            VideoProcessingAnswer unread = Unread(reading);
            if (unread != null) return EndByCustody(held, session, unread);
            AdmissionDecision decision = _admission.Decide(Taken(reading), terms,
                held.Specification.MaxVideoBytes, session != null);
            if (decision == null)
                return EndByCustody(held, session, Answer(VideoProcessingStatus.Uncertain, VideoPendingReason.None));
            if (decision.Kind == AdmissionDecisionKind.Defer || decision.Kind == AdmissionDecisionKind.Pause)
                return EndByCustody(held, session, Answer(VideoProcessingStatus.Pending, decision.Reason));

            if (_hold == null)
            {
                ExclusionAnswer granted;
                try
                {
                    granted = _admission.Acquire(terms == null ? null : terms.ExclusionScope, cut, cancellation);
                }
                catch (Exception)
                {
                    _unknownAcquisition = true;
                    throw;
                }
                if (granted == null || granted.Status != ExclusionStatus.Held)
                    return EndByCustody(held, session, Excluded(granted));
                _hold = granted;
            }

            if (session == null)
            {
                _encoder.PrepareScratchRoot(cut, cancellation);
                EncodeOutcome begun = _encoder.Begin(held, cut, cancellation, out session);
                if (begun == null)
                    return Keep(held, session, Answer(VideoProcessingStatus.Uncertain, VideoPendingReason.None));
                if (begun.Status == EncodeStatus.Failed)
                    return Discard(held, session, Rejected("the encoder rejected this job's frozen representation", begun.Failure),
                        cut, cancellation);
                if (begun.Status == EncodeStatus.StartupFailed
                    || (begun.Status == EncodeStatus.Started && session == null))
                    return Discard(held, session,
                        Answer(VideoProcessingStatus.Unavailable, VideoPendingReason.None), cut, cancellation);
                if (begun.Status != EncodeStatus.Started) return Keep(held, session, Reported(begun.Status));
            }
            if (session == null)
                return Keep(held, session, Answer(VideoProcessingStatus.Uncertain, VideoPendingReason.None));

            while (_established == EstablishedPhase.Nothing)
            {
                VideoProcessingAnswer ended = Ended(cut, cancellation);
                if (ended != null) return Keep(held, session, ended);
                EncodeSlice slice = session.EncodeFor(held.Capture.SampleCadence, cut, cancellation);
                if (slice == null)
                    return Keep(held, session, Answer(VideoProcessingStatus.Uncertain, VideoPendingReason.None));
                if (slice.Status == EncodeStatus.Failed)
                    return Discard(held, session, Rejected("the encoder rejected this attempt's accepted frames", slice.Failure),
                        cut, cancellation);
                if (slice.Status == EncodeStatus.Unresumable) return EndNow(held, session, cut, cancellation);
                if (slice.Status != EncodeStatus.Started && slice.Status != EncodeStatus.Finalized)
                    return Keep(held, session, Reported(slice.Status));
                if (slice.AllFramesWritten)
                {
                    _established = EstablishedPhase.Written;
                    break;
                }
                ended = Ended(cut, cancellation);
                if (ended != null) return Keep(held, session, ended);
                MachineSampleResult between = Measured(held, cut, cancellation);
                VideoProcessingAnswer lost = Unread(between);
                if (lost != null) return Keep(held, session, lost);
                AdmissionDecision next = _admission.Decide(Taken(between), terms,
                    held.Specification.MaxVideoBytes, true);
                if (next == null)
                    return Keep(held, session, Answer(VideoProcessingStatus.Pending, VideoPendingReason.Unknown));
                if (next.Kind == AdmissionDecisionKind.Defer || next.Kind == AdmissionDecisionKind.Pause)
                    return Keep(held, session, Answer(VideoProcessingStatus.Pending, next.Reason));
            }

            if (_established == EstablishedPhase.Written)
            {
                EncodeOutcome closed = session.Finalize(cut, cancellation);
                if (closed == null)
                    return Keep(held, session, Answer(VideoProcessingStatus.Uncertain, VideoPendingReason.None));
                if (closed.Status == EncodeStatus.Failed)
                    return Discard(held, session, Rejected("the encoder rejected this attempt's accepted frames", closed.Failure),
                        cut, cancellation);
                if (closed.Status == EncodeStatus.Unresumable) return EndNow(held, session, cut, cancellation);
                if (closed.Status != EncodeStatus.Finalized) return Keep(held, session, Reported(closed.Status));
                _established = EstablishedPhase.Finalized;
            }

            var target = new VideoDecodeTarget(held.Binding, held.Job.JobId, held.AttemptId,
                VideoFileLocation.Scratch, held.ScratchLocator);
            long closingSample = EncodeTimeline.ClosingSampleDuration(represented, held.Specification.FramesPerSecond);
            DecodeBackOutcome decoded = _encoder.DecodeBack(target, represented.Length + (closingSample > 0 ? 1 : 0),
                cut, cancellation);
            if (decoded == null)
                return Keep(held, session, Answer(VideoProcessingStatus.Uncertain, VideoPendingReason.None));
            if (decoded.Status == DecodeBackStatus.Unfinished)
                return Keep(held, session, Answer(VideoProcessingStatus.Pending, VideoPendingReason.NativeTail));
            if (decoded.Status == DecodeBackStatus.Busy)
                return Keep(held, session, Answer(VideoProcessingStatus.Busy, VideoPendingReason.EncoderBusy));
            if (decoded.Status == DecodeBackStatus.Expired)
                return Keep(held, session, Answer(VideoProcessingStatus.Expired, VideoPendingReason.None));
            if (decoded.Status == DecodeBackStatus.Unavailable)
                return Keep(held, session, Answer(VideoProcessingStatus.Pending, VideoPendingReason.IoFailure));
            VideoProcessingAnswer qualified = Qualify(represented, decoded, held.ScratchLocator,
                held.Specification.MaxVideoBytes, closingSample);
            if (qualified.Status == VideoProcessingStatus.Verified) return Finish(held, qualified);
            if (qualified.Status == VideoProcessingStatus.Irrecoverable)
                return Discard(held, session, qualified, cut, cancellation);
            return Keep(held, session, qualified);
        }

        private VideoProcessingAnswer Keep(EncodeJob held, IEncodeSession session, VideoProcessingAnswer answer)
        {
            _slot.Retain(held, session);
            return answer;
        }

        //◆ Duty:
        //◆   Actor:      The entered encoding turn.
        //◆   Do:         Record Ending before submission and ask the exact session to end on this turn. Resume that
        //◆               operation after a lapsed, late or escaped reply.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Request the ending in the current turn.
        //◇   Because:    The live session blocks other jobs until it actually ends.
        private VideoProcessingAnswer EndNow(EncodeJob held, IEncodeSession session, MonotonicCut cut,
            CancellationToken cancellation)
        {
            _established = EstablishedPhase.Ending;
            return EndOwedSession(held, session, cut, cancellation)
                ?? Keep(held, session, Answer(VideoProcessingStatus.Pending, VideoPendingReason.Unknown));
        }

        //◆ Precondition:
        //◆   Requires:   Native work ended and the attempt's own scratch has a disposition.
        //◆   By:         The caller finishing the attempt.
        //◆ Invariant:    Finish returns the exact hold to its granting port, forgets it only after release returns,
        //◆               then clears the slot last. A thrown release leaves that token available to the next release or
        //◆               retirement.
        private VideoProcessingAnswer Finish(EncodeJob held, VideoProcessingAnswer answer)
        {
            if (_hold != null)
            {
                _admission.Release(_hold);
                _hold = null;
            }
            _discardVerdict = null;
            Released(held);
            return answer;
        }

        //◆ Invariant:    Every end of attempt custody frees the slot and clears the established phase together, so a
        //◆               new attempt cannot inherit a predecessor's observation.
        private void Released(EncodeJob attempt)
        {
            _slot.ReleaseAfterRetirement(attempt);
            _established = EstablishedPhase.Nothing;
        }

        //◆ BoundInference:
        //◆   From:       A turn ending before any session or exclusion is held.
        //◆   Warrants:   No slot reservation remains for the deferral.
        private VideoProcessingAnswer EndByCustody(EncodeJob held, IEncodeSession session,
            VideoProcessingAnswer answer)
        {
            if (session != null || _hold != null) return Keep(held, session, answer);
            return Finish(held, answer);
        }

        //◆ Duty:
        //◆   Actor:      The entered encoding turn.
        //◆   Do:         Check its cut first, then submit or resume Abandon on the exact session still owed.
        //◆ BoundInference:
        //◆   From:       A stopped wait, Busy, Expired, Unfinished, absent or escaped ending reply.
        //◆   Warrants:   The exact attempt, session and ending phase remain held.
        //◆ BoundInference:
        //◆   From:       Abandoned from the owed ending.
        //◆   Warrants:   The session ended. Resolve its own scratch before exposing attempt-ended custody. The job
        //◆               remains pending under the caller's durable identity rules.
        //◆ BoundInference:
        //◆   From:       Failed from the owed ending.
        //◆   Warrants:   The accepted frames are positively contradicted and the course reports its existing
        //◆               irrecoverable verdict.
        //◆ BoundInference:
        //◆   From:       Finalized from the owed ending.
        //◆   Warrants:   The ending is discharged. Advance to Finalized and let verification judge the actual bytes.
        //◆ BoundInference:
        //◆   From:       StartupFailed on this already-opened ending route.
        //◆   Warrants:   Unavailability rather than evidence of a clean ending.
        private VideoProcessingAnswer EndOwedSession(EncodeJob held, IEncodeSession session, MonotonicCut cut,
            CancellationToken cancellation)
        {
            VideoProcessingAnswer stopped = Ended(cut, cancellation);
            if (stopped != null) return Keep(held, session, stopped);
            EncodeOutcome owed = session.Abandon(cut, cancellation);
            if (owed == null)
                return Keep(held, session, Answer(VideoProcessingStatus.Uncertain, VideoPendingReason.None));
            if (owed.Status == EncodeStatus.Finalized)
            {
                _established = EstablishedPhase.Finalized;
                return null;
            }
            if (owed.Status == EncodeStatus.Failed)
                return Discard(held, session, Rejected("the encoder rejected this attempt's accepted frames", owed.Failure),
                    cut, cancellation);
            if (owed.Status != EncodeStatus.Abandoned) return Keep(held, session, Reported(owed.Status));
            return Discard(held, session,
                Answer(VideoProcessingStatus.Pending, VideoPendingReason.AttemptEnded), cut, cancellation);
        }

        //◆ Scope:
        //◆   Covers:     Resolve this ended attempt's own scratch.
        //◆   Excludes:   Removal of accepted inputs.
        //◆ BoundInference:
        //◆   From:       Remaining or an escaped scratch removal.
        //◆   Warrants:   Custody remains held.
        //◆ BoundInference:
        //◆   From:       RemovalUnconfirmed after the native session ended.
        //◆   Warrants:   The file's absence is unresolved. Discard can release native attempt custody.
        private VideoProcessingAnswer Discard(EncodeJob held, IEncodeSession session, VideoProcessingAnswer answer,
            MonotonicCut cut, CancellationToken cancellation)
        {
            _discardVerdict = new VideoProcessingAnswer(answer.Status, null, answer.Pending,
                answer.IrrecoverableReason, CleanupOutcome.Remaining);
            return ContinueDiscard(held, session, cut, cancellation);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Read the original cut before reporting NativeTail for a Remaining removal.
        //◇   Because:    RemoveScratch returns Remaining for a cut that ended on this reached route exactly as it
        //◇               does for genuinely held custody. NativeTail warrants an acting call, not an elapsed turn.
        private VideoProcessingAnswer ContinueDiscard(EncodeJob held, IEncodeSession session,
            MonotonicCut cut, CancellationToken cancellation)
        {
            VideoProcessingAnswer verdict = _discardVerdict;
            if (verdict.Scratch == CleanupOutcome.Remaining)
            {
                CleanupOutcome removal = RemoveDiscardScratch(held, cut, cancellation);
                if (removal == CleanupOutcome.Remaining)
                {
                    VideoProcessingAnswer elapsed = Ended(cut, cancellation);
                    if (elapsed != null) return Keep(held, session, elapsed);
                    return Keep(held, session, new VideoProcessingAnswer(VideoProcessingStatus.Pending, null,
                        VideoPendingReason.NativeTail, null, removal));
                }
                verdict = new VideoProcessingAnswer(verdict.Status, null, Disposed(verdict.Pending, removal),
                    verdict.IrrecoverableReason, removal);
                _discardVerdict = verdict;
            }
            return Finish(held, verdict);
        }

        private static VideoPendingReason Disposed(VideoPendingReason reason, CleanupOutcome removal)
        {
            return reason == VideoPendingReason.AttemptEnded && removal == CleanupOutcome.RemovalUnconfirmed
                ? VideoPendingReason.Unknown : reason;
        }

        private CleanupOutcome RemoveDiscardScratch(EncodeJob held, MonotonicCut cut, CancellationToken cancellation)
        {
            try { return _encoder.RemoveScratch(held.ScratchLocator, cut, cancellation); }
            catch (Exception) { return CleanupOutcome.Remaining; }
        }

        //◆ Duty:
        //◆   Actor:      EncodingAttempt.
        //◆   Do:         Measure on the held attempt's scratch volume from this unit's last established machine
        //◆               reading. Supply an explicitly empty process list because this unit owns no process.
        private MachineSampleResult Measured(EncodeJob held, MonotonicCut cut, CancellationToken cancellation)
        {
            var request = new MachineSampleRequest(ScratchDirectory(held.ScratchLocator), ImmutableArray<ProcessRef>.Empty, _previous,
                cut);
            MachineSampleResult reading = _observation.SampleMachine(request, cancellation);
            if (reading != null && reading.Status == ReadingStatus.Found && reading.Sample != null)
                _previous = reading.Sample;
            return reading;
        }

        //◆ Invariant:    The parent volume path retains its separator for drive and UNC share roots.
        private static string ScratchDirectory(string locator)
        {
            int end = locator.Length - 1;
            while (!Separator(locator[end])) end--;
            char[] directory = new char[end + 1];
            for (int i = 0; i <= end; i++) directory[i] = locator[i];
            return new string(directory);
        }

        private static VideoProcessingAnswer Unread(MachineSampleResult reading)
        {
            if (reading == null) return null;
            if (reading.Status == ReadingStatus.Expired)
                return Answer(VideoProcessingStatus.Expired, VideoPendingReason.None);
            if (reading.Status == ReadingStatus.Cancelled)
                return Answer(VideoProcessingStatus.Cancelled, VideoPendingReason.None);
            return null;
        }

        private static MachineSample Taken(MachineSampleResult reading)
        {
            return reading == null || reading.Status != ReadingStatus.Found ? null : reading.Sample;
        }

        private VideoProcessingAnswer Ended(MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return Answer(VideoProcessingStatus.Expired, VideoPendingReason.None);
            if (end == CutEnd.Withdrawn) return Answer(VideoProcessingStatus.Cancelled, VideoPendingReason.None);
            return null;
        }

        private static VideoProcessingAnswer Excluded(ExclusionAnswer granted)
        {
            if (granted == null) return Answer(VideoProcessingStatus.Uncertain, VideoPendingReason.None);
            if (granted.Status == ExclusionStatus.Busy)
                return Answer(VideoProcessingStatus.Pending, VideoPendingReason.EncoderBusy);
            if (granted.Status == ExclusionStatus.Expired)
                return Answer(VideoProcessingStatus.Expired, VideoPendingReason.None);
            return Answer(VideoProcessingStatus.Unavailable, VideoPendingReason.None);
        }

        private static VideoProcessingAnswer Reported(EncodeStatus status)
        {
            if (status == EncodeStatus.Busy)
                return Answer(VideoProcessingStatus.Busy, VideoPendingReason.EncoderBusy);
            if (status == EncodeStatus.Expired)
                return Answer(VideoProcessingStatus.Expired, VideoPendingReason.None);
            if (status == EncodeStatus.Unfinished)
                return Answer(VideoProcessingStatus.Pending, VideoPendingReason.NativeTail);
            if (status == EncodeStatus.Unavailable)
                return Answer(VideoProcessingStatus.Pending, VideoPendingReason.IoFailure);
            if (status == EncodeStatus.StartupFailed)
                return Answer(VideoProcessingStatus.Unavailable, VideoPendingReason.None);
            return Answer(VideoProcessingStatus.Uncertain, VideoPendingReason.None);
        }

        //◆ Scope:
        //◆   Covers:     Verify the named published output.
        //◆   Excludes:   Encoding, capacity admission, raw frame reads and file replacement.
        //◆ Precondition: Exact execution, job, attempt, contained output locator and supported qualification rule,
        //◆               with representable authored windows. Refuse an unbindable request before native work.
        //◆ Duty:
        //◆   Actor:      The verification caller.
        //◆   Do:         Keep verifications of one accepted job apart through that job's own exclusion. The native
        //◆               owner thread serializes the actual decodes.
        public VideoProcessingAnswer VerifyExisting(VideoVerificationRequest request, CancellationToken cancellation)
        {
            if (request == null) return Answer(VideoProcessingStatus.Refused, VideoPendingReason.None);
            CutEnd end = request.Cut.End(_time.GetElapsedTime(request.Cut.EntryTimestamp),
                cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return Answer(VideoProcessingStatus.Expired, VideoPendingReason.None);
            if (end == CutEnd.Withdrawn) return Answer(VideoProcessingStatus.Cancelled, VideoPendingReason.None);
            if (!Identified(request.Binding, request.Job, request.AttemptId)
                || request.Specification == null || request.Capture == null
                || !Contained(request.OutputRelativePath)
                || request.QualificationRule != VideoRules.Mp4V2RuleId)
                return Answer(VideoProcessingStatus.Refused, VideoPendingReason.None);
            ImmutableArray<TimelineInterval> represented = EncodeTimeline.Represented(request.Windows);
            if (represented.IsDefault) return Answer(VideoProcessingStatus.Refused, VideoPendingReason.None);

            var asked = new EncodeJob(request.Binding, request.Job, request.Windows,
                default(ImmutableArray<MissingExtent>), request.Specification,
                request.Capture, request.AttemptId, null, request.OutputRelativePath, request.QualificationRule);
            IEncodeSession session;
            SlotStanding standing = _slot.TryEnter(asked, out session);
            if (standing == SlotStanding.Retiring)
                return Answer(VideoProcessingStatus.Refused, VideoPendingReason.None);
            if (standing == SlotStanding.OtherAttempt || standing == SlotStanding.InCall)
                return Answer(VideoProcessingStatus.Busy, VideoPendingReason.EncoderBusy);
            EncodeJob held = _slot.ReadActive();
            if (held == null) return Answer(VideoProcessingStatus.Refused, VideoPendingReason.None);
            //◆ BoundInference:
            //◆   From:       The entered attempt has an unknown acquisition.
            //◆   Warrants:   Uncertain without submitting a decode. Keep that exact attempt because retirement still
            //◆               owes its possibly held exclusion.
            if (_unknownAcquisition)
                return Keep(held, session, Answer(VideoProcessingStatus.Uncertain, VideoPendingReason.None));
            //◆ BoundInference:
            //◆   From:       The entered attempt belongs to encoding or already holds a session or exclusion.
            //◆   Warrants:   Busy with that custody retained.
            if (held.OutputRelativePath == null || session != null || _hold != null)
                return Keep(held, session, Answer(VideoProcessingStatus.Busy, VideoPendingReason.EncoderBusy));
            if (!string.Equals(held.OutputRelativePath, asked.OutputRelativePath, StringComparison.Ordinal)
                || held.QualificationRule != asked.QualificationRule
                || held.Specification.MaxVideoBytes != asked.Specification.MaxVideoBytes)
                return Keep(held, null, Answer(VideoProcessingStatus.Refused, VideoPendingReason.None));
            if (standing == SlotStanding.SameAttempt) represented = EncodeTimeline.Represented(held.Windows);
            var target = new VideoDecodeTarget(held.Binding, held.Job.JobId, held.AttemptId,
                VideoFileLocation.PublishedOutput, held.OutputRelativePath);
            long closingSample = EncodeTimeline.ClosingSampleDuration(represented,
                held.Specification.FramesPerSecond);
            DecodeBackOutcome decoded;
            try
            {
                decoded = _encoder.DecodeBack(target, represented.Length + (closingSample > 0 ? 1 : 0),
                    request.Cut, cancellation);
            }
            catch (Exception)
            {
                _slot.Retain(held, null);
                throw;
            }
            if (decoded != null && decoded.Status == DecodeBackStatus.Unfinished)
                return Keep(held, null, Answer(VideoProcessingStatus.Pending, VideoPendingReason.NativeTail));
            if (decoded != null && decoded.Status == DecodeBackStatus.Busy && standing == SlotStanding.SameAttempt)
                return Keep(held, null, Answer(VideoProcessingStatus.Busy, VideoPendingReason.EncoderBusy));
            if (decoded != null && decoded.Status == DecodeBackStatus.Expired && standing == SlotStanding.SameAttempt)
                return Keep(held, null, Answer(VideoProcessingStatus.Expired, VideoPendingReason.None));
            Released(held);
            if (decoded == null) return Answer(VideoProcessingStatus.Uncertain, VideoPendingReason.None);
            if (decoded.Status == DecodeBackStatus.Busy)
                return Answer(VideoProcessingStatus.Busy, VideoPendingReason.EncoderBusy);
            if (decoded.Status == DecodeBackStatus.Expired)
                return Answer(VideoProcessingStatus.Expired, VideoPendingReason.None);
            if (decoded.Status == DecodeBackStatus.Unavailable)
                return Answer(VideoProcessingStatus.Pending, VideoPendingReason.IoFailure);
            return Qualify(represented, decoded, held.OutputRelativePath, held.Specification.MaxVideoBytes,
                closingSample);
        }

        //◆ Invariant:    New candidates use the current layout. Existing output uses its recorded layout.
        //◆ BoundInference:
        //◆   From:       Observed candidate bytes match the represented timeline and fit the frozen byte limit.
        //◆   Warrants:   Verified for the named locator.
        //◆ BoundInference:
        //◆   From:       A positive container contradiction, count mismatch, or byte length beyond the frozen maximum.
        //◆   Warrants:   Irrecoverable with the established cause.
        //◆ BoundInference:
        //◆   From:       A timing contradiction under the observed conversion or other evidence insufficient to
        //◆               qualify.
        //◆   Warrants:   Uncertain, with neither verification nor an irrecoverable verdict.
        private static VideoProcessingAnswer Qualify(ImmutableArray<TimelineInterval> represented,
            DecodeBackOutcome decoded, string locator, long maxVideoBytes, long closingSample)
        {
            if (decoded.Status == DecodeBackStatus.Undecodable)
                return Broken("the output's container contradicts the frozen representation");
            TimelineVerdict verdict = EncodeTimeline.Compare(represented, decoded, closingSample);
            if (verdict == TimelineVerdict.ExcessSamples || verdict == TimelineVerdict.CountDiffers)
                return Broken("the output holds a sample count the represented timeline contradicts");
            if (verdict != TimelineVerdict.Matches)
                return Answer(VideoProcessingStatus.Uncertain, VideoPendingReason.None);
            ContentBinding bytes = decoded.Binding;
            if (bytes == null || string.IsNullOrEmpty(bytes.Sha256) || bytes.Length < 0)
                return Answer(VideoProcessingStatus.Uncertain, VideoPendingReason.None);
            if (bytes.Length > maxVideoBytes)
                return Broken("the output exceeds the frozen maximum output bytes");
            return new VideoProcessingAnswer(VideoProcessingStatus.Verified,
                new VerifiedVideoCandidate(locator, bytes), VideoPendingReason.None, null, null);
        }

        //◆ Duty:
        //◆   Actor:      EncodingAttempt.
        //◆   Do:         Close new slot admission before asking the native owner to retire.
        //◆ BoundInference:
        //◆   From:       The native owner joined and this protocol has no entered turn or unresolved exclusion tenure.
        //◆   Warrants:   The prerequisites for Retired are established. A turn in a managed port can still act after
        //◆               the native join, so while it acts the exact attempt remains Owed without releasing its hold or
        //◆               slot.
        //◆ BoundInference:
        //◆   From:       An Acquire escaped without a token and the native owner joined.
        //◆   Warrants:   Failed with the exact attempt still held. No available observation can establish its exclusion
        //◆               tenure.
        //◆ Duty:
        //◆   Actor:      EncodingAttempt.
        //◆   Do:         After owned cleanup returns, recheck the original cut and token, elapsed first. Preserve any
        //◆               established release. An Expired or Cancelled delivery keeps the exact attempt for a later
        //◆               retirement without replaying its release.
        public VideoRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            _slot.CloseAdmission();
            EncoderRetirement retirement = _encoder.Retire(cut, cancellation);
            if (retirement != null && !_slot.InCall &&
                (retirement.Status == EncoderRetirementStatus.Retired || retirement.Status == EncoderRetirementStatus.Failed))
            {
                bool failed = retirement.Status == EncoderRetirementStatus.Failed || _unknownAcquisition;
                EncodeJob discarding = _slot.ReadActive();
                if (!failed && _discardVerdict != null && _discardVerdict.Scratch == CleanupOutcome.Remaining)
                {
                    CleanupOutcome removal = RemoveDiscardScratch(discarding, cut, cancellation);
                    if (removal == CleanupOutcome.Remaining)
                    {
                        CutEnd cleanupEnd = cut.End(_time.GetElapsedTime(cut.EntryTimestamp),
                            cancellation.IsCancellationRequested);
                        VideoRetirementStatus cleanupStatus = cleanupEnd == CutEnd.Expired ? VideoRetirementStatus.Expired
                            : cleanupEnd == CutEnd.Withdrawn ? VideoRetirementStatus.Cancelled : VideoRetirementStatus.Owed;
                        return new VideoRetirement(cleanupStatus, discarding.Binding, discarding.Job.JobId,
                            discarding.AttemptId);
                    }
                    _discardVerdict = new VideoProcessingAnswer(_discardVerdict.Status, null,
                        _discardVerdict.Pending, _discardVerdict.IrrecoverableReason, removal);
                }

                if (_hold != null)
                {
                    _admission.Release(_hold);
                    _hold = null;
                }
                CutEnd settled = cut.End(_time.GetElapsedTime(cut.EntryTimestamp),
                    cancellation.IsCancellationRequested);
                if (settled == CutEnd.Expired || settled == CutEnd.Withdrawn)
                {
                    EncodeJob kept = _slot.ReadActive();
                    return new VideoRetirement(
                        settled == CutEnd.Expired ? VideoRetirementStatus.Expired : VideoRetirementStatus.Cancelled,
                        kept == null ? null : kept.Binding,
                        kept == null || kept.Job == null ? null : kept.Job.JobId,
                        kept == null ? null : kept.AttemptId);
                }
                EncodeJob last = _slot.ReadActive();
                if (failed || _discardVerdict?.Scratch == CleanupOutcome.RemovalUnconfirmed)
                    return new VideoRetirement(VideoRetirementStatus.Failed, last?.Binding, last?.Job?.JobId, last?.AttemptId);
                _discardVerdict = null;
                if (last != null) Released(last);
                return new VideoRetirement(VideoRetirementStatus.Retired, null, null, null);
            }
            EncodeJob owed = retirement == null ? null : retirement.Acting;
            if (owed == null) owed = _slot.ReadActive();
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            VideoRetirementStatus status = VideoRetirementStatus.Owed;
            if (retirement != null && retirement.Status == EncoderRetirementStatus.Expired) status = VideoRetirementStatus.Expired;
            else if (end == CutEnd.Expired) status = VideoRetirementStatus.Expired;
            else if (end == CutEnd.Withdrawn) status = VideoRetirementStatus.Cancelled;
            return new VideoRetirement(status, owed == null ? null : owed.Binding,
                owed == null || owed.Job == null ? null : owed.Job.JobId, owed == null ? null : owed.AttemptId);
        }

        private static VideoProcessingAnswer Answer(VideoProcessingStatus status, VideoPendingReason reason)
        {
            return new VideoProcessingAnswer(status, null, reason, null, null);
        }

        //◆ BoundInference:
        //◆   From:       A concluded input failure and the encoder's already bounded cause, if supplied.
        //◆   Warrants:   The same irrecoverable verdict without a second native collection.
        private static VideoProcessingAnswer Rejected(string lead, string cause)
        {
            return Broken(string.IsNullOrEmpty(cause) ? lead : lead + ": " + cause);
        }

        private static VideoProcessingAnswer Broken(string reason)
        {
            return new VideoProcessingAnswer(VideoProcessingStatus.Irrecoverable, null, VideoPendingReason.None,
                reason, null);
        }

        private static bool Identified(ExecutionBinding binding, VideoJob job, string attemptId)
        {
            if (binding == null || job == null) return false;
            if (binding.Root == null || string.IsNullOrEmpty(binding.Root.Identity)) return false;
            if (string.IsNullOrEmpty(binding.ExecutionId) || string.IsNullOrEmpty(binding.ActivationId)) return false;
            return !string.IsNullOrEmpty(job.JobId) && !string.IsNullOrEmpty(attemptId);
        }

        //◆ Precondition: Scratch must use a drive-letter or UNC root and ordinary nonempty path segments, without
        //◆               stream, current or parent segments. The native owner checks configured root containment.
        private static bool Absolute(string locator)
        {
            if (string.IsNullOrEmpty(locator) || locator.Length < 3) return false;
            int from;
            if (Separator(locator[0]) && Separator(locator[1]) && !Separator(locator[2]))
            {
                from = 2;
            }
            else
            {
                char drive = locator[0];
                bool letter = (drive >= 'A' && drive <= 'Z') || (drive >= 'a' && drive <= 'z');
                if (!letter || locator[1] != ':' || !Separator(locator[2])) return false;
                from = 3;
            }
            return Segments(locator, from);
        }

        private static bool Separator(char at)
        {
            return at == '\\' || at == '/';
        }

        private static bool Segments(string locator, int from)
        {
            int segments = 0;
            int opened = from;
            for (int at = from; at <= locator.Length; at++)
            {
                if (at != locator.Length)
                {
                    if (locator[at] == ':') return false;
                    if (!Separator(locator[at])) continue;
                }
                int length = at - opened;
                if (length == 0) return false;
                if (locator[opened] == '.' && (length == 1 || (length == 2 && locator[opened + 1] == '.')))
                    return false;
                segments++;
                opened = at + 1;
            }
            return segments > 0;
        }

        //◆ Precondition: Published output uses ordinary nonempty relative segments without a leading separator, colon,
        //◆               current or parent segment.
        private static bool Contained(string relative)
        {
            if (string.IsNullOrEmpty(relative)) return false;
            if (relative[0] == '\\' || relative[0] == '/') return false;
            int from = 0;
            for (int at = 0; at <= relative.Length; at++)
            {
                if (at != relative.Length)
                {
                    if (relative[at] == ':') return false;
                    if (relative[at] != '\\' && relative[at] != '/') continue;
                }
                int length = at - from;
                if (length == 0) return false;
                if (relative[from] == '.' && (length == 1 || (length == 2 && relative[from + 1] == '.'))) return false;
                from = at + 1;
            }
            return true;
        }
    }
}
