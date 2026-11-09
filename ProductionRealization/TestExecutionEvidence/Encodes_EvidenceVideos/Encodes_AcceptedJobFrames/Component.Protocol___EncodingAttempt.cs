//◆ Drive one actual native encode attempt through admission, verification and physical retirement.
//◆ Best-known arts: explicit state machine; owned native lifetime; finite resource admission.
//◇ Minimal sufficiency: native observations return to Worker; no record writer, catalog or memory-estimate platform.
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
        //◆ The one exclusion hold this one-attempt owner currently owns, exactly as its port granted it, or
        //◆  none. Written only inside an entered turn or by Retire with the slot not in call, and published
        //◆  through the slot's own gate as that turn ends, so no reader sees a half-ended tenure.
        private ExclusionAnswer _hold;
        //◆ Set once an Acquire escaped before it returned a token, and never cleared. That port's published
        //◆  answers describe only Held, Busy, Expired and Unavailable, so an escape is outside them altogether
        //◆  and establishes nothing: this owner cannot tell whether that call obtained the scope. There is no
        //◆  token to hand back and no witness anywhere in this API that could ever establish the outcome, so
        //◆  this owner acquires nothing further, reports itself retired never, and keeps owing.
        //◆ Only termination of this process ends that. This is an actual adverse-failure limit of this
        //◆  owner, not a state it can recover from, and nothing here pretends the unknown can be resolved in
        //◆  process: no healthy exit, no reclassification of the fault into a durable one, no hidden retry.
        private bool _unknownAcquisition;
        //◆ This unit's own last established machine reading, which opens the next sample's CPU interval. It
        //◆  is this caller's own reading, not an attempt's property and not a cache of anything derived: a first
        //◆  reading cannot establish a busy share, so the first admission of a fresh process honestly defers.
        private MachineSample _previous;

        //◆ How far the attempt this slot holds has ACTUALLY got, and nothing more: Nothing until a slice
        //◆  answered with its whole timeline written, Written until a finalize - or the owed ending itself -
        //◆  answered Finalized, Ending once a slice or a finalize answered that its own session cannot resume.
        //◆  It records observed answers only - an Unfinished, Busy, Unavailable, absent or escaped reply advances
        //◆  it never - so it says either that an operation this owner already completed need not be submitted
        //◆  again, or - Ending - that the ONE ending it owes is the only operation this attempt may submit.
        //◆ Its one duty: a resumed turn asks the exact next operation instead of re-submitting a completed
        //◆  one. The native owner reserves a completed reply for its exact operation and refuses every unrelated
        //◆  one, so re-submitting an earlier phase is not merely wasteful - it is refused Busy, and the retained
        //◆  answer then has no caller that can ever take it while this attempt keeps its session and exclusion.
        //◆ Invariant: it describes the attempt the slot holds, so it is cleared exactly where this unit ends
        //◆  that attempt's custody and nowhere else. A release that escaped ends no custody and clears nothing,
        //◆  so the same attempt resumes at the same next operation with its own hold still owed.
        private EstablishedPhase _established;

        //◆ Nothing: no slice has reported the whole timeline written. Written: one did, so finalize is the
        //◆  next operation. Finalized: a finalize answered Finalized, so the verification decode is.
        //◆ Ending: this attempt's own session reported that it cannot resume, so this attempt OWES that
        //◆  session's ending and the exact next operation is its Abandon - never another slice or finalize,
        //◆  which the native owner refuses Busy while it reserves that ending's own reply, and never a second
        //◆  Begin. It is recorded before any ending is submitted and cleared only where custody ends.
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

        //◆ Admits at most one attempt and drives exactly that one: refuse an unbindable request or an
        //◆  unauthorized scratch locator before any native work, enter the one slot, then measure, admit, open,
        //◆  slice, finalize and verify this attempt's own frozen inputs.
        //◆ Every native submission is preceded by a check of this call's own original cut and token; once
        //◆  either has ended nothing further is submitted, and the attempt stays owed rather than abandoned.
        //◆ Custody and the exclusion end only on an observed native end with this attempt's own scratch
        //◆  resolved: an elapsed wait, a withdrawn caller, an escaped fault or an unestablished reply never does.
        public VideoProcessingAnswer ProcessVideo(ProcessVideoRequest request, CancellationToken cancellation)
        {
            if (request == null) return Answer(VideoProcessingStatus.Refused, VideoPendingReason.None);
            CutEnd end = request.Cut.End(_time.GetElapsedTime(request.Cut.EntryTimestamp),
                cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return Answer(VideoProcessingStatus.Expired, VideoPendingReason.None);
            if (end == CutEnd.Withdrawn) return Answer(VideoProcessingStatus.Cancelled, VideoPendingReason.None);
            //◆ Unestablished loss is refused with this request's other unusable shapes: an encode may not proceed
            //◆  on an input that cannot say whether any source loss was observed. An empty array passes, because
            //◆  observing none is an established answer.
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
            try
            {
                return Course(held, ref session, request.Admission, request.Cut, cancellation);
            }
            catch (Exception)
            {
                //◆ The actual fault reaches the caller and this attempt keeps its session and its hold: an
                //◆  escaped collaborator fault establishes neither ended native work nor a releasable turn.
                _slot.Retain(held, session);
                throw;
            }
        }

        //◆ One admitted turn over the attempt the slot holds. It reads only that attempt's own frozen
        //◆  windows, specification, capture terms and scratch locator, so a resumption never rebinds its inputs;
        //◆  `terms` is this execution's frozen admission policy, identical for every call of one execution.
        //◆ Precondition: the caller entered the slot and ends this turn exactly once through the answer
        //◆  this returns, or through its own catch when a collaborator fault escapes.
        private VideoProcessingAnswer Course(EncodeJob held, ref IEncodeSession session, AdmissionTerms terms,
            MonotonicCut cut, CancellationToken cancellation)
        {
            //◆ An acquisition whose call escaped leaves this owner's exclusion tenure unknown, so nothing
            //◆  further is submitted on it: no reading, no decision, and above all no second Acquire, which
            //◆  could only lay a second unestablished tenure over the first. The attempt is kept rather than
            //◆  given up, because forgetting it is how a possibly held scope would be lost, and the answer
            //◆  establishes nothing - which is exactly what this owner knows.
            if (_unknownAcquisition)
                return Keep(held, session, Answer(VideoProcessingStatus.Uncertain, VideoPendingReason.None));

            if (_discardVerdict != null) return ContinueDiscard(held, session, cut, cancellation);

            //◆ An owed ending is this attempt's own cleanup, not new encoding, so it is resumed here beside an
            //◆  owed removal and ahead of any measurement, admission, acquisition or opening: no capacity
            //◆  decision may postpone the ending of a session that is still holding this owner's one live slot.
            //◆ An owed REMOVAL answers first, above: that ending already happened, and only this attempt's own
            //◆  scratch is still owed, so the ending is never submitted twice.
            //◆ Null means the one thing declared in EndOwedSession: the ending answered Finalized, which is no
            //◆  owed ending at all, so the ordinary course judges the bytes it says exist.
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
                    //◆ The call escaped before returning a token, so whether it took the scope is unknown
                    //◆  here and unknowable from here. That is latched before this caller's own exception
                    //◆  continues on its way untouched: the fault it receives is exactly the one that was
                    //◆  thrown, and this owner simply stops acquiring from now on.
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
                    return Discard(held, session, Broken("the encoder rejected this job's frozen representation"),
                        cut, cancellation);
                if (begun.Status == EncodeStatus.StartupFailed
                    || (begun.Status == EncodeStatus.Started && session == null))
                    return Discard(held, session,
                        Answer(VideoProcessingStatus.Unavailable, VideoPendingReason.None), cut, cancellation);
                if (begun.Status != EncodeStatus.Started) return Keep(held, session, Reported(begun.Status));
            }
            if (session == null)
                return Keep(held, session, Answer(VideoProcessingStatus.Uncertain, VideoPendingReason.None));

            //◆ Each phase is submitted only while this attempt has not already established it. A resumption
            //◆  therefore asks the exact operation it left owing, which is the only one the native owner will
            //◆  admit while it reserves that operation's own completed reply.
            while (_established == EstablishedPhase.Nothing)
            {
                VideoProcessingAnswer ended = Ended(cut, cancellation);
                if (ended != null) return Keep(held, session, ended);
                EncodeSlice slice = session.EncodeFor(held.Capture.SampleCadence, cut, cancellation);
                if (slice == null)
                    return Keep(held, session, Answer(VideoProcessingStatus.Uncertain, VideoPendingReason.None));
                if (slice.Status == EncodeStatus.Failed)
                    return Discard(held, session, Broken("the encoder rejected this attempt's accepted frames"),
                        cut, cancellation);
                if (slice.Status == EncodeStatus.Unresumable) return EndNow(held, session, cut, cancellation);
                if (slice.Status != EncodeStatus.Started && slice.Status != EncodeStatus.Finalized)
                    return Keep(held, session, Reported(slice.Status));
                //◆ The one fact that establishes this phase: a slice that actually reported the whole
                //◆  timeline written. Anything else above kept it unestablished and left the slice owing.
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
                    return Discard(held, session, Broken("the encoder rejected this attempt's accepted frames"),
                        cut, cancellation);
                if (closed.Status == EncodeStatus.Unresumable) return EndNow(held, session, cut, cancellation);
                if (closed.Status != EncodeStatus.Finalized) return Keep(held, session, Reported(closed.Status));
                _established = EstablishedPhase.Finalized;
            }

            var target = new VideoDecodeTarget(held.Binding, held.Job.JobId, held.AttemptId,
                VideoFileLocation.Scratch, held.ScratchLocator);
            DecodeBackOutcome decoded = _encoder.DecodeBack(target, represented.Length, cut, cancellation);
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
                held.Specification.MaxVideoBytes);
            //◆ A verified candidate is left exactly where it is: its publication, its Completed and any
            //◆  input removal belong to the accepting caller, never to this attempt.
            if (qualified.Status == VideoProcessingStatus.Verified) return Finish(held, qualified);
            if (qualified.Status == VideoProcessingStatus.Irrecoverable)
                return Discard(held, session, qualified, cut, cancellation);
            return Keep(held, session, qualified);
        }

        //◆ Ends this turn with the attempt, its session, its hold and this unit's sample interval retained.
        private VideoProcessingAnswer Keep(EncodeJob held, IEncodeSession session, VideoProcessingAnswer answer)
        {
            _slot.Retain(held, session);
            return answer;
        }

        //◆ Records the ONE ending this attempt owes in its own phase, BEFORE anything is submitted, and then
        //◆  submits it in this same entered turn. The record is what makes a lapsed, late or escaped reply
        //◆  resumable: a later pass asks the EXACT same operation, which is the only one the native owner
        //◆  admits while it reserves that operation's own reply, instead of one it would refuse Busy.
        //◆ Submitting here rather than on a later pass is not an optimisation of this unit: while this
        //◆  session is live it holds the owner's one live-session slot, and every job of every OTHER caller is
        //◆  refused Busy for exactly as long as that lasts.
        //◆ Null from the ending means the one thing EndOwedSession declares it can mean - the session reported
        //◆  Finalized, so the phase is that, this unit retains the attempt, and the next turn's verification
        //◆  decode judges the bytes it says exist. Nothing is claimed about them here.
        private VideoProcessingAnswer EndNow(EncodeJob held, IEncodeSession session, MonotonicCut cut,
            CancellationToken cancellation)
        {
            _established = EstablishedPhase.Ending;
            return EndOwedSession(held, session, cut, cancellation)
                ?? Keep(held, session, Answer(VideoProcessingStatus.Pending, VideoPendingReason.Unknown));
        }

        //◆ Ends this turn and this attempt's custody together: the hold goes back to the port that granted
        //◆  it, then the slot is freed last, so no later attempt is admitted while anything of this one is held.
        //◆ The exact hold is forgotten only AFTER its release actually returned. A release that escapes
        //◆  establishes none of its own postcondition - this port promises nothing at all about a throwing call -
        //◆  so that very token stays this attempt's own and is offered again by the next release or retirement.
        //◆  Forgetting it first would let a later retirement read null, hand back nothing and still declare
        //◆  itself Retired while the collaborator was in fact still holding.
        //◆ Precondition: this attempt's native work has actually ended and its own scratch has a removal disposition.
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

        //◆ The one place this unit ends an attempt's custody: the slot is freed and the phase that attempt
        //◆  had established goes with it, so nothing a later attempt submits is ever skipped on the strength of
        //◆  a predecessor's observed answer. Every custody end goes through here for exactly that reason.
        private void Released(EncodeJob attempt)
        {
            _slot.ReleaseAfterRetirement(attempt);
            _established = EstablishedPhase.Nothing;
        }

        //◆ Ends this turn keeping custody only while this attempt actually holds a native session or an
        //◆  exclusion; an attempt that has started nothing keeps no slot, so a deferral registers nowhere.
        private VideoProcessingAnswer EndByCustody(EncodeJob held, IEncodeSession session,
            VideoProcessingAnswer answer)
        {
            if (session != null || _hold != null) return Keep(held, session, answer);
            return Finish(held, answer);
        }

        //◆ Submits, or resumes, the ONE ending this attempt owes, on the exact session that owes it. The cut is
        //◆  read first, because an elapsed or withdrawn caller submits nothing and leaves the ending owed
        //◆  rather than abandoning it.
        //◆ Custody ends only on an answer that really ended the session, so a Busy, Expired, Unfinished,
        //◆  absent or escaped reply keeps this exact attempt, this exact session and this exact phase, and
        //◆  releases and discards nothing underneath the native work.
        //◆ Only the endings this session's own contract calls ENDED are taken as one (Surface.Required
        //◆  ___Encoder: "A returned Finalized, Abandoned, Failed or StartupFailed is an ENDED job session"),
        //◆  and each is taken for exactly what it states:
        //◆  - Abandoned is the ending this attempt asked for. This session is over and this attempt's own
        //◆    partial scratch goes with it; the JOB is judged nowhere here. It returns to pending with this
        //◆    attempt's own custody as the reason, so a later attempt may be admitted under the durable
        //◆    identity rules its own caller keeps, and nothing claims that attempt will or will not succeed;
        //◆  - Failed is a positive contradiction of this attempt's accepted frames, which is this unit's
        //◆    existing irrecoverable record for that, word for word;
        //◆  - Finalized states that this session actually completed its output. Nothing irrecoverable and no
        //◆    success is claimed from it: the owed ending is discharged, the phase becomes exactly what that
        //◆    answer established, and the ordinary verification decode judges the real bytes;
        //◆  - StartupFailed cannot be established by an ending of an already opened session, so it claims
        //◆    nothing here and is reported as the one unavailability that route reports.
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
                return Discard(held, session, Broken("the encoder rejected this attempt's accepted frames"),
                    cut, cancellation);
            if (owed.Status != EncodeStatus.Abandoned) return Keep(held, session, Reported(owed.Status));
            //◆ The ending this attempt asked for actually happened. What this answer states is this attempt's
            //◆  own custody and nothing else: its session is over, its own partial scratch goes with it, and
            //◆  the JOB is judged nowhere here. Discard resolves the scratch first, and only an ESTABLISHED
            //◆  absence keeps this reason - an unconfirmed removal says Unknown and keeps the narrower thing owed.
            return Discard(held, session,
                Answer(VideoProcessingStatus.Pending, VideoPendingReason.AttemptEnded), cut, cancellation);
        }

        //◆ Ends this turn after attempting removal of this attempt's own scratch output, which is never an
        //◆  accepted input. Remaining or an escaped answer retains custody. RemovalUnconfirmed reports
        //◆  unresolved disk cleanup after native custody ended, so the next attempt can proceed.
        private VideoProcessingAnswer Discard(EncodeJob held, IEncodeSession session, VideoProcessingAnswer answer,
            MonotonicCut cut, CancellationToken cancellation)
        {
            _discardVerdict = new VideoProcessingAnswer(answer.Status, null, answer.Pending,
                answer.IrrecoverableReason, CleanupOutcome.Remaining);
            return ContinueDiscard(held, session, cut, cancellation);
        }

        private VideoProcessingAnswer ContinueDiscard(EncodeJob held, IEncodeSession session,
            MonotonicCut cut, CancellationToken cancellation)
        {
            VideoProcessingAnswer verdict = _discardVerdict;
            if (verdict.Scratch == CleanupOutcome.Remaining)
            {
                CleanupOutcome removal = RemoveDiscardScratch(held, cut, cancellation);
                if (removal == CleanupOutcome.Remaining)
                    return Keep(held, session, new VideoProcessingAnswer(VideoProcessingStatus.Pending, null,
                        VideoPendingReason.NativeTail, null, removal));
                verdict = new VideoProcessingAnswer(verdict.Status, null, Disposed(verdict.Pending, removal),
                    verdict.IrrecoverableReason, removal);
                _discardVerdict = verdict;
            }
            return Finish(held, verdict);
        }

        //◆ An ended attempt whose own scratch absence is established reports its custody as ended; one whose
        //◆  removal the surface could not confirm leaves that exact narrower thing owed and says only Unknown,
        //◆  because a file that may still stand under this attempt's own locator is something of it retained.
        //◆ Every other reason is returned untouched: this decides one value and classifies nothing else.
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

        //◆ One fresh machine observation on this attempt's own scratch volume, opened at this unit's own
        //◆  last established reading. This unit owns no process, so it names none rather than leaving the list
        //◆  missing, which the observation port refuses.
        private MachineSampleResult Measured(EncodeJob held, MonotonicCut cut, CancellationToken cancellation)
        {
            var request = new MachineSampleRequest(ScratchDirectory(held.ScratchLocator), ImmutableArray<ProcessRef>.Empty, _previous,
                cut);
            MachineSampleResult reading = _observation.SampleMachine(request, cancellation);
            if (reading != null && reading.Status == ReadingStatus.Found && reading.Sample != null)
                _previous = reading.Sample;
            return reading;
        }

        //◆ The validated file locator's parent, including its separator for drive and UNC share roots.
        private static string ScratchDirectory(string locator)
        {
            int end = locator.Length - 1;
            while (!Separator(locator[end])) end--;
            char[] directory = new char[end + 1];
            for (int i = 0; i <= end; i++) directory[i] = locator[i];
            return new string(directory);
        }

        //◆ The answer an unusable reading forces, or null when the decision may proceed. An unestablished
        //◆  reading supplies no sample at all, which the admission contract keeps unknown.
        private static VideoProcessingAnswer Unread(MachineSampleResult reading)
        {
            if (reading == null) return null;
            if (reading.Status == ReadingStatus.Expired)
                return Answer(VideoProcessingStatus.Expired, VideoPendingReason.None);
            if (reading.Status == ReadingStatus.Cancelled)
                return Answer(VideoProcessingStatus.Cancelled, VideoPendingReason.None);
            return null;
        }

        //◆ Only an actually found sample reaches the decision; nothing is substituted for one that was not.
        private static MachineSample Taken(MachineSampleResult reading)
        {
            return reading == null || reading.Status != ReadingStatus.Found ? null : reading.Sample;
        }

        //◆ The answer this call's own cut forces before a further submission, or null while it still runs.
        private VideoProcessingAnswer Ended(MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return Answer(VideoProcessingStatus.Expired, VideoPendingReason.None);
            if (end == CutEnd.Withdrawn) return Answer(VideoProcessingStatus.Cancelled, VideoPendingReason.None);
            return null;
        }

        //◆ An exclusion this attempt does not hold: a scope another holder owns is scarcity and stays
        //◆  pending, an ended wait is Expired, and a withdrawn, invalid or faulted facility is unavailable.
        private static VideoProcessingAnswer Excluded(ExclusionAnswer granted)
        {
            if (granted == null) return Answer(VideoProcessingStatus.Uncertain, VideoPendingReason.None);
            if (granted.Status == ExclusionStatus.Busy)
                return Answer(VideoProcessingStatus.Pending, VideoPendingReason.EncoderBusy);
            if (granted.Status == ExclusionStatus.Expired)
                return Answer(VideoProcessingStatus.Expired, VideoPendingReason.None);
            return Answer(VideoProcessingStatus.Unavailable, VideoPendingReason.None);
        }

        //◆ What a native step that did not progress reports: an occupied encoder is busy, an ended wait is
        //◆  Expired, a possibly acting call retains its tail, a resource failure is a transient pending, a failed
        //◆  opening is unavailable, and anything else establishes nothing.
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

        //◆ Verifies the exact already published output and nothing else: it submits no encode, takes no
        //◆  capacity admission, reads no retained input frame and never writes or replaces the file. The caller's
        //◆  own accepted-job exclusion, not the encoder's capacity exclusion, keeps two verifications of one job
        //◆  apart; the encoder's own owner thread keeps two native decodes apart.
        //◆ A request this unit cannot bind to one exact execution, job, attempt and contained output path,
        //◆  or whose authored windows cannot be represented at all, is Refused before any native call.
        //◆ Verified certifies only that these returned bytes decode to the represented timeline within the
        //◆  frozen output bound; it commits nothing and permits no input deletion. A positive container
        //◆  contradiction, a decoded sample count unequal to the timeline, or bytes over the frozen maximum are
        //◆  Irrecoverable with their reason; a timing contradiction under the host-observed conversion model, and
        //◆  anything that establishes neither, stay Uncertain, never a fabricated success or irrecoverable claim.
        public VideoProcessingAnswer VerifyExisting(VideoVerificationRequest request, CancellationToken cancellation)
        {
            if (request == null) return Answer(VideoProcessingStatus.Refused, VideoPendingReason.None);
            CutEnd end = request.Cut.End(_time.GetElapsedTime(request.Cut.EntryTimestamp),
                cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return Answer(VideoProcessingStatus.Expired, VideoPendingReason.None);
            if (end == CutEnd.Withdrawn) return Answer(VideoProcessingStatus.Cancelled, VideoPendingReason.None);
            if (!Identified(request.Binding, request.Job, request.AttemptId)
                || request.Specification == null || request.Capture == null
                || !Contained(request.OutputRelativePath))
                return Answer(VideoProcessingStatus.Refused, VideoPendingReason.None);
            ImmutableArray<TimelineInterval> represented = EncodeTimeline.Represented(request.Windows);
            if (represented.IsDefault) return Answer(VideoProcessingStatus.Refused, VideoPendingReason.None);

            //◆ Verification reads bytes that already exist and is handed no loss input, so this job's loss array
            //◆  is left unestablished rather than stated as an observed none it was never told.
            var asked = new EncodeJob(request.Binding, request.Job, request.Windows,
                default(ImmutableArray<MissingExtent>), request.Specification,
                request.Capture, request.AttemptId, null);
            IEncodeSession session;
            SlotStanding standing = _slot.TryEnter(asked, out session);
            if (standing == SlotStanding.Retiring)
                return Answer(VideoProcessingStatus.Refused, VideoPendingReason.None);
            if (standing == SlotStanding.OtherAttempt || standing == SlotStanding.InCall)
                return Answer(VideoProcessingStatus.Busy, VideoPendingReason.EncoderBusy);
            //◆ Whatever this owner is still holding, this route steps over none of it and gives up nothing.
            //◆  The exact entered attempt is retained in every case below, because ending it here is precisely
            //◆  how the attempt that is still owed would be replaced by another job.
            //◆ An unknown acquisition answers first. This owner cannot tell whether it holds the scope, so
            //◆  it establishes nothing and submits no decode; and it must not end the attempt that unknown
            //◆  belongs to, or a later job would enter the freed slot and become the one retirement owes while
            //◆  the original attempt's possibly held scope went with it.
            if (_unknownAcquisition)
            {
                _slot.Retain(asked, session);
                return Answer(VideoProcessingStatus.Uncertain, VideoPendingReason.None);
            }
            //◆ Then an encode session this job's own attempt still holds, which may still own the file, and
            //◆  equally an exclusion this owner actually holds: hand the attempt back untouched and answer Busy
            //◆  rather than decode underneath a native owner, or end a tenure this route never took. Ending the
            //◆  attempt while a hold stands would let another job enter and run under THIS job's token - a
            //◆  token granted for this scope, which no admission ever granted that other job.
            if (session != null || _hold != null)
            {
                _slot.Retain(asked, session);
                return Answer(VideoProcessingStatus.Busy, VideoPendingReason.EncoderBusy);
            }
            //◆ The held attempt's own authored windows decide what is expected, so a resumed request
            //◆  never rebinds the inputs the first admitted attempt was given.
            EncodeJob held = _slot.ReadActive();
            represented = held == null
                ? default(ImmutableArray<TimelineInterval>) : EncodeTimeline.Represented(held.Windows);
            if (represented.IsDefault)
            {
                if (held != null) Released(held);
                return Answer(VideoProcessingStatus.Refused, VideoPendingReason.None);
            }
            var target = new VideoDecodeTarget(held.Binding, held.Job.JobId, held.AttemptId,
                VideoFileLocation.PublishedOutput, request.OutputRelativePath);
            DecodeBackOutcome decoded;
            try
            {
                decoded = _encoder.DecodeBack(target, represented.Length, request.Cut, cancellation);
            }
            catch (Exception)
            {
                //◆ The actual fault reaches the caller and the attempt keeps the slot: an escaped native
                //◆  failure establishes neither ended native work nor a releasable turn.
                _slot.Retain(held, null);
                throw;
            }
            if (decoded != null && decoded.Status == DecodeBackStatus.Unfinished)
            {
                _slot.Retain(held, null);
                return Answer(VideoProcessingStatus.Pending, VideoPendingReason.NativeTail);
            }
            Released(held);
            if (decoded == null) return Answer(VideoProcessingStatus.Uncertain, VideoPendingReason.None);
            if (decoded.Status == DecodeBackStatus.Busy)
                return Answer(VideoProcessingStatus.Busy, VideoPendingReason.EncoderBusy);
            if (decoded.Status == DecodeBackStatus.Expired)
                return Answer(VideoProcessingStatus.Expired, VideoPendingReason.None);
            if (decoded.Status == DecodeBackStatus.Unavailable)
                return Answer(VideoProcessingStatus.Pending, VideoPendingReason.IoFailure);
            return Qualify(represented, decoded, request.OutputRelativePath, request.Specification.MaxVideoBytes);
        }

        //◆ The one qualification both routes use, so an encoded candidate and an already published output are
        //◆  never judged by different rules. Verified means only that these returned bytes decode to the
        //◆  represented timeline within the frozen output bound, bound to the locator the caller named.
        //◆ A positive container contradiction, a decoded sample count the timeline contradicts, and bytes
        //◆  over the frozen maximum are Irrecoverable with their reason; a timing contradiction under the
        //◆  host-observed conversion model, and anything that establishes neither, stay Uncertain.
        private static VideoProcessingAnswer Qualify(ImmutableArray<TimelineInterval> represented,
            DecodeBackOutcome decoded, string locator, long maxVideoBytes)
        {
            if (decoded.Status == DecodeBackStatus.Undecodable)
                return Broken("the output's container contradicts the frozen representation");
            TimelineVerdict verdict = EncodeTimeline.Compare(represented, decoded);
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

        //◆ Closes new admission first, so nothing enters while the native owner is asked to retire, then
        //◆  joins that owner. An elapsed or withdrawn caller answers Expired or Cancelled and keeps the exact
        //◆  attempt owed: no cut, cancellation or unobserved reply retires native work.
        //◆ Retired needs both an actually joined native owner AND no admitted call of this owner still in
        //◆  the slot. The native owner's join establishes only its own Mechanism: an admitted call of this unit
        //◆  can be waiting in the host resource sample or the exclusion port, and would return after that native
        //◆  answer still able to submit or to release a hold. While such a call acts, this answers Owed with the
        //◆  exact attempt and ends nothing: no exclusion released, no slot cleared, no Retired claimed.
        //◆ A terminal that did its own cleanup is classified after it, not before: the original cut and
        //◆  token are read again once the release returned, elapsed first. The release stands as the fact it
        //◆  is, and the exact attempt is retained for a later retirement rather than ended on a budget this
        //◆  caller no longer has; that later call delivers Retired without releasing anything a second time.
        //◆ Retired also needs this owner's exclusion tenure to be KNOWN. This owner may still join its
        //◆  native owner and may still hand back a hold it actually holds, but an Acquire that escaped before
        //◆  returning a token left a tenure that may or may not exist, with no token to hand back and nothing
        //◆  in this API able to witness which. Such an owner keeps owing its exact attempt for as long as it
        //◆  runs. After the native join it reports Failed with the exact attempt retained.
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

                //◆ The same order Finish keeps: this exact hold is forgotten only once its release has
                //◆  actually returned, so an escaped release leaves this retirement unresolved and offers that
                //◆  very token again, instead of claiming Retired over a collaborator that may still hold it.
                if (_hold != null)
                {
                    _admission.Release(_hold);
                    _hold = null;
                }
                //◆ Owned cleanup takes its own time, and this answer is still this caller's: the original
                //◆  cut is read AGAIN once that release returned, elapsed first and then withdrawal, exactly as
                //◆  every other answer of this unit is classified. The release itself actually happened and is
                //◆  kept - the token is forgotten and is never offered again - but an elapsed or withdrawn
                //◆  caller is told so rather than handed a Retired its own budget no longer covers.
                //◆ Such a delivery frees nothing: the exact attempt stays held for a later retirement to
                //◆  end, which can deliver Retired without replaying a release that already returned.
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

        private static VideoProcessingAnswer Broken(string reason)
        {
            return new VideoProcessingAnswer(VideoProcessingStatus.Irrecoverable, null, VideoPendingReason.None,
                reason, null);
        }

        //◆ One exact execution, activation, storage root, merged job and native attempt; any absent or
        //◆  empty identity binds nothing and is refused before native work.
        private static bool Identified(ExecutionBinding binding, VideoJob job, string attemptId)
        {
            if (binding == null || job == null) return false;
            if (binding.Root == null || string.IsNullOrEmpty(binding.Root.Identity)) return false;
            if (string.IsNullOrEmpty(binding.ExecutionId) || string.IsNullOrEmpty(binding.ActivationId)) return false;
            return !string.IsNullOrEmpty(job.JobId) && !string.IsNullOrEmpty(attemptId);
        }

        //◆ A full path that names one file on a volume: a drive-letter root or a UNC root, then at least
        //◆  one ordinary segment. A root-relative or drive-relative path, a stream colon, an empty segment and a
        //◆  `.` or `..` segment are refused, so no request reaches native work able to address an escaping file.
        //◆ Whether that path lies under the configured scratch root is the native owner's own check on its
        //◆  port; this refuses the shapes that could not be checked there at all.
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

        //◆ At least one segment, each nonempty, none a `.` or `..` and none holding a colon.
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

        //◆ A path that can only name a file beneath the configured source root: a relative path of
        //◆  nonempty ordinary segments. A leading separator (root-relative), a volume or stream colon
        //◆  (drive-relative or an alternate stream), an empty segment and a `.` or `..` segment are refused, so no
        //◆  request reaches native work able to address a foreign or escaping file.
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
