// ◆ Submits windows, stills, gaps and samples to Maintains_EvidenceInventory and owns what is admitted by capture but
//   not yet established there.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence
{
    // [Constraint] Owns: the order of each producer's registration, its record attempts and its retirement, and the
    //   exact identities its retries send; the owed stills, gaps and sample batches themselves are PendingSubmissions'
    //   memory, which this Protocol holds and drives.
    // [Constraint] Excludes: hold or end frame protections, decide windows, or retry an uncertain UI effect (only
    //   idempotent record submissions).
    // [Constraint] Owns: Unit Submits_CapturedEvidence: its scope is exactly what capture submitted but
    //   Maintains_EvidenceInventory has not yet established.
    // [Constraint] Protocol: answers. A grant of another execution than the scope's producers, or a ProducerRef that
    //   is not Begin-bound, is Refused before anything is sent (a window answers NotSubmitted, since its Refused means
    //   the inventory's definitive refusal). Each intake answer maps once: Accepted, Existing or
    //   Registered/Retired is established (Done); a definitive Refused is Refused and its record is not retained;
    //   StaleAuthority is StaleAuthority and its record is not retained; Expired is Expired and Uncertain,
    //   Unavailable or Cancelled is Owed, both retaining the record with its same identity. A collaborator exception
    //   leaves its record owed with its same identity and propagates.
    internal sealed class EvidenceSubmissionFromRegistrationToRetirement : IEvidenceSubmission
    {
        private readonly IEvidenceIntake _intake;
        private readonly IVideoJobs _jobs;
        private readonly IWindowFrames _frames;
        private readonly TimeProvider _time;
        private readonly PendingSubmissions _pending;

        internal EvidenceSubmissionFromRegistrationToRetirement(IEvidenceIntake intake, IVideoJobs jobs, IWindowFrames frames, TimeProvider time)
        {
            _intake = intake;
            _jobs = jobs;
            _frames = frames;
            _time = time;
            _pending = new PendingSubmissions();
        }

        public SubmissionAnswer Register(WriterGrant grant, ProducerRef producer, MonotonicCut cut, CancellationToken cancellation)
        {
            SubmissionScope scope = _pending.Scope();
            ScopeProducer which = _pending.Which(producer);
            if (scope == null || which == ScopeProducer.None || Foreign(grant, scope)) return Answer(SubmissionStatus.Refused);
            return Answer(RegisterOwed(grant, which, cut, cancellation));
        }

        public void Begin(SubmissionScope scope)
        {
            if (scope == null) throw new ArgumentNullException(nameof(scope));
            if (scope.ResourceProducer == null || scope.ResourceProducer.Source != EvidenceSourceKind.ResourceSeries
                || (scope.FrameProducer != null && scope.FrameProducer.Source != EvidenceSourceKind.BrowserFrames))
                throw new ArgumentException("A scope names a ResourceSeries producer and, for media, a BrowserFrames producer.", nameof(scope));
            if (!_pending.Begin(scope)) throw new ArgumentException("A scope of other producers begins only after every producer of the bound scope is retired.", nameof(scope));
        }

        // [Constraint] Protocol: nothing is sent unless the scope has a FrameProducer and a frozen VideoSpecification,
        //   the grant is the scope's execution, the inputs are well formed and FrameProducer is neither closed for
        //   retirement nor retired (NotSubmitted). An owed registration is attempted first within the cut (Owed while
        //   it stays unestablished). Then one Read of the window: Pending, Expired or Cancelled is Owed with nothing
        //   sent, Unavailable is NotSubmitted. Each read frame is accepted in order, any answer other than
        //   Accepted/Existing ending the attempt (a definitive refusal Refused, StaleAuthority, anything unknown Owed),
        //   then the one job of exactly `decided` with the read's frozen Missing extents.
        public WindowDelivery SubmitWindow(WriterGrant grant, FrameProtection window, FrameWindow decided, string triggerId, EvidenceObligation video, MonotonicCut cut, CancellationToken cancellation)
        {
            SubmissionScope scope = _pending.Scope();
            if (scope == null || scope.FrameProducer == null || scope.Video == null || Foreign(grant, scope) || window == null || decided == null
                || string.IsNullOrEmpty(decided.WindowId) || string.IsNullOrEmpty(triggerId) || video == null || video.Source != EvidenceSourceKind.FailureVideo
                || !video.TriggerClass.HasValue || _pending.Closed(ScopeProducer.Frame) || _pending.Retired(ScopeProducer.Frame))
                return Delivery(WindowDeliveryStatus.NotSubmitted, null, EvidenceRefusal.None, ImmutableArray<FrameWindow>.Empty);
            SubmissionStatus registered = Registration(grant, cut, cancellation);
            if (registered == SubmissionStatus.StaleAuthority) return Delivery(WindowDeliveryStatus.StaleAuthority, null, EvidenceRefusal.None, ImmutableArray<FrameWindow>.Empty);
            if (registered != SubmissionStatus.Done) return Delivery(WindowDeliveryStatus.Owed, null, EvidenceRefusal.None, ImmutableArray<FrameWindow>.Empty);
            FramesRead read = _frames.Read(window, cut, cancellation);
            FramesReadStatus readStatus = read == null ? FramesReadStatus.Unavailable : read.Status;
            if (readStatus == FramesReadStatus.Unavailable) return Delivery(WindowDeliveryStatus.NotSubmitted, null, EvidenceRefusal.None, ImmutableArray<FrameWindow>.Empty);
            if (readStatus != FramesReadStatus.Read && readStatus != FramesReadStatus.PartiallyMissing) return Delivery(WindowDeliveryStatus.Owed, null, EvidenceRefusal.None, ImmutableArray<FrameWindow>.Empty);
            ImmutableArray<FrameWindow> extents = read.Missing.IsDefault ? ImmutableArray<FrameWindow>.Empty : read.Missing;
            ImmutableArray<BufferedFrame> members = read.Frames.IsDefault ? ImmutableArray<BufferedFrame>.Empty : read.Frames;
            JobFrame[] frames = new JobFrame[members.Length];
            for (int i = 0; i < frames.Length; i++)
            {
                if (Ended(cut, cancellation) != SubmissionStatus.Done) return Delivery(WindowDeliveryStatus.Owed, null, EvidenceRefusal.None, extents);
                BufferedFrame frame = members[i];
                SourceOccurrence occurrence = Occurrence(frame);
                ItemUse use = new ItemUse(ItemRole.VideoInput, video.Requirement, window.Command, decided.WindowId, video.TriggerClass);
                AcceptAnswer accepted = _intake.AcceptCandidate(new CandidateRequest(grant, scope.FrameProducer, frame.Jpeg, CandidateKind.Jpeg, occurrence, use, cut), cancellation);
                AcceptStatus status = accepted == null ? AcceptStatus.Uncertain : accepted.Status;
                if (status == AcceptStatus.Refused) return Delivery(WindowDeliveryStatus.Refused, null, accepted.Refusal, extents);
                if (status == AcceptStatus.StaleAuthority) return Delivery(WindowDeliveryStatus.StaleAuthority, null, EvidenceRefusal.None, extents);
                if (status != AcceptStatus.Accepted && status != AcceptStatus.Existing) return Delivery(WindowDeliveryStatus.Owed, null, EvidenceRefusal.None, extents);
                frames[i] = new JobFrame(accepted.Item, occurrence);
            }
            if (Ended(cut, cancellation) != SubmissionStatus.Done) return Delivery(WindowDeliveryStatus.Owed, null, EvidenceRefusal.None, extents);
            string executionId = scope.FrameProducer.ExecutionId;
            JobWindow job = new JobWindow(decided.WindowId, decided.From, decided.To, decided.Clamped, ImmutableArray.Create(frames), WindowJobRecords.Missing(executionId, decided.WindowId, extents, video));
            JobRequest request = new JobRequest(grant, scope.FrameProducer, WindowJobRecords.JobId(executionId, triggerId, decided.WindowId), triggerId, video.TriggerClass.Value, ImmutableArray.Create(job), scope.Video, cut);
            JobAnswer answer = _jobs.AcceptVideoWork(request, cancellation);
            switch (answer == null ? AcceptStatus.Uncertain : answer.Status)
            {
                case AcceptStatus.Accepted:
                case AcceptStatus.Existing: return Delivery(WindowDeliveryStatus.Established, answer.Job, EvidenceRefusal.None, extents);
                case AcceptStatus.Refused: return Delivery(WindowDeliveryStatus.Refused, null, answer.Refusal, extents);
                case AcceptStatus.StaleAuthority: return Delivery(WindowDeliveryStatus.StaleAuthority, null, EvidenceRefusal.None, extents);
                default: return Delivery(WindowDeliveryStatus.Owed, null, EvidenceRefusal.None, extents);
            }
        }

        public SubmissionAnswer RecordGap(WriterGrant grant, ProducerRef producer, EvidenceGap gap, MonotonicCut cut, CancellationToken cancellation)
        {
            SubmissionScope scope = _pending.Scope();
            ScopeProducer which = _pending.Which(producer);
            if (scope == null || which == ScopeProducer.None || Foreign(grant, scope) || gap == null || string.IsNullOrEmpty(gap.GapId)
                || gap.Obligation == null || !Paired(which, scope, gap)) return Answer(SubmissionStatus.Refused);
            ScopeProducer owner = _pending.OwnerOf(gap.GapId);
            if (owner != ScopeProducer.None && owner != which) return Answer(SubmissionStatus.Refused);
            if (_pending.Retired(which)) return Answer(SendGap(grant, _pending.RefOf(which), which, gap, cut, cancellation, false));
            if (_pending.Closed(which)) return Answer(owner == which ? SubmissionStatus.Owed : SubmissionStatus.Refused);
            if (!_pending.Registered(which))
            {
                return Answer(_pending.AdmitGap(which, gap) == GapAdmission.Ignored ? SubmissionStatus.Refused : SubmissionStatus.Owed);
            }
            return Answer(SendGap(grant, _pending.RefOf(which), which, gap, cut, cancellation, false));
        }

        // [Constraint] Protocol: a scope without FrameProducer, a grant of another execution or malformed input is
        //   Refused with nothing admitted. Otherwise the still is first admitted to memory by its identity (an exact
        //   retry keeps the first admitted record; a record dropped for the bound answers Owed, disclosed at
        //   retirement), so from here submission owns its delivery whatever follows. Once FrameProducer is closed for
        //   retirement an owed still answers Owed and is not sent (it travels in the final gaps). An owed registration
        //   is attempted first within the cut; while unestablished the still stays owed. Then one AcceptCandidate of
        //   the admitted record.
        public SubmissionAnswer SubmitStill(WriterGrant grant, BufferedFrame frame, CommandReference command, EvidenceObligation still, MonotonicCut cut, CancellationToken cancellation)
        {
            SubmissionScope scope = _pending.Scope();
            if (scope == null || scope.FrameProducer == null || Foreign(grant, scope) || frame == null || frame.Jpeg.IsDefaultOrEmpty || frame.Binding == null
                || string.IsNullOrEmpty(frame.FrameId) || command == null || still == null || still.Source != EvidenceSourceKind.VerificationStills) return Answer(SubmissionStatus.Refused);
            PendingStill record = new PendingStill(frame, command, still);
            StillAdmission admitted = _pending.AdmitStill(record);
            if (admitted == StillAdmission.Ignored) return Answer(SubmissionStatus.Refused);
            if (admitted == StillAdmission.Dropped || _pending.Closed(ScopeProducer.Frame)) return Answer(SubmissionStatus.Owed);
            SubmissionStatus registered = Registration(grant, cut, cancellation);
            if (registered == SubmissionStatus.StaleAuthority)
            {
                _pending.StillEnded(record);
                return Answer(SubmissionStatus.StaleAuthority);
            }
            if (registered != SubmissionStatus.Done) return Answer(registered == SubmissionStatus.Expired ? SubmissionStatus.Expired : SubmissionStatus.Owed);
            return Answer(SendStill(grant, scope.FrameProducer, record, cut, cancellation));
        }

        // [Constraint] Protocol: one attempt course per call on the sampling thread, under one cut stamped at entry and
        //   bounded by one cadence, each attempt only while that cut has not lapsed and the scope is still the one the
        //   course began under: first one same-identity registration attempt for each applicable producer whose
        //   registration is owed, then one attempt for each owed gap under its own registered producer (Required
        //   before Optional, ResourceProducer before FrameProducer within a class), so slots they free are there for
        //   this tick's sample, then the sample's admission and one batch attempt. One producer's failed registration
        //   or gap never holds the other's progress. The sample is admitted even when an attempt throws (the exception
        //   then propagates, the sample stays owed). No State lock is held across a collaborator call.
        public void QueueSamples(ImmutableArray<MachineSample> samples)
        {
            if (samples.IsDefault || samples.Length == 0) return;
            SubmissionScope scope = _pending.Scope();
            if (scope == null) return;
            MonotonicCut cut = new MonotonicCut(_time.GetTimestamp(), scope.SampleCadence);
            try { Course(scope, cut); }
            finally { _pending.QueueSamples(samples); }
            if (Ended(cut, CancellationToken.None) != SubmissionStatus.Done) return;
            SubmissionScope claimed;
            PendingBatch batch = _pending.ClaimBatch(out claimed);
            if (batch == null || claimed != scope) return;
            SendBatch(claimed.Grant, batch, cut, CancellationToken.None, false);
        }

        public void QueueSamplingGap(ResourceSamplingGap gap)
        {
            if (gap == null) throw new ArgumentNullException(nameof(gap));
            if (gap.FirstDue < 0 || gap.DueCount < 1) throw new ArgumentException("A sampling gap names at least one due time from 0.", nameof(gap));
            _pending.AdmitSamplingGap(gap);
        }

        public SubmissionAnswer Flush(WriterGrant grant, MonotonicCut cut, CancellationToken cancellation)
        {
            SubmissionScope scope = _pending.Scope();
            if (scope == null || Foreign(grant, scope)) return Answer(SubmissionStatus.Refused);
            SubmissionStatus outcome = SubmissionStatus.Done;
            ScopeProducer[] producers = { ScopeProducer.Resource, ScopeProducer.Frame };
            foreach (ScopeProducer which in producers)
            {
                if (_pending.RefOf(which) == null || _pending.Retired(which) || _pending.Registered(which)) continue;
                SubmissionStatus registered = Ended(cut, cancellation);
                if (registered == SubmissionStatus.Done) registered = RegisterOwed(grant, which, cut, cancellation);
                if (registered == SubmissionStatus.StaleAuthority || registered == SubmissionStatus.Expired) return Answer(registered);
                outcome = Worse(outcome, registered);
            }
            for (int pass = 0; pass < 2; pass++)
            {
                EvidenceRequirement wanted = pass == 0 ? EvidenceRequirement.Required : EvidenceRequirement.Optional;
                foreach (ScopeProducer which in producers)
                {
                    if (_pending.RefOf(which) == null || _pending.Retired(which) || !_pending.Registered(which)) continue;
                    if (which == ScopeProducer.Frame && !_pending.Closed(which))
                    {
                        foreach (PendingStill still in _pending.OwedStills(wanted))
                        {
                            SubmissionStatus ended = Ended(cut, cancellation);
                            if (ended != SubmissionStatus.Done) return Answer(ended);
                            SubmissionStatus sent = SendStill(grant, _pending.RefOf(which), still, cut, cancellation);
                            if (sent == SubmissionStatus.StaleAuthority) return Answer(sent);
                            outcome = Worse(outcome, sent);
                        }
                    }
                    foreach (EvidenceGap gap in _pending.OwedGaps(which))
                    {
                        if (gap.Requirement != wanted) continue;
                        SubmissionStatus ended = Ended(cut, cancellation);
                        if (ended != SubmissionStatus.Done) return Answer(ended);
                        SubmissionStatus sent = SendGap(grant, _pending.RefOf(which), which, gap, cut, cancellation, true);
                        if (sent == SubmissionStatus.StaleAuthority) return Answer(sent);
                        outcome = Worse(outcome, sent);
                    }
                }
                if (wanted != scope.Samples || _pending.Retired(ScopeProducer.Resource)) continue;
                PendingBatch batch = _pending.ClaimOwedBatch();
                if (batch == null) continue;
                SubmissionStatus before = Ended(cut, cancellation);
                if (before != SubmissionStatus.Done)
                {
                    _pending.SettleBatch(batch, BatchSettlement.Unknown);
                    return Answer(before);
                }
                if (SendBatch(grant, batch, cut, cancellation, true) == BatchSettlement.AuthorityLost) return Answer(SubmissionStatus.StaleAuthority);
            }
            if (outcome == SubmissionStatus.Done && _pending.Pending() > 0) outcome = SubmissionStatus.Owed;
            return Answer(outcome);
        }

        public ProducerRetirement RetireProducer(WriterGrant grant, ProducerRef producer, MonotonicCut cut, CancellationToken cancellation)
        {
            SubmissionScope scope = _pending.Scope();
            ScopeProducer which = _pending.Which(producer);
            if (scope == null || which == ScopeProducer.None || Foreign(grant, scope)) return new ProducerRetirement(ProducerRetirementStatus.Refused, 0);
            ImmutableArray<EvidenceGap> finalGaps = _pending.Final(which);
            if (_pending.Retired(which)) return new ProducerRetirement(ProducerRetirementStatus.Existing, finalGaps.IsDefault ? 0 : finalGaps.Length);
            if (finalGaps.IsDefault) finalGaps = _pending.FixFinal(which, SubmissionGapRecords.FinalGaps(scope, _pending.RefOf(which), _pending.Close(which)));
            ProducerAnswer answer = _intake.RetireProducer(new RetireProducerRequest(grant, _pending.RefOf(which), finalGaps, cut), cancellation);
            ProducerRetirementStatus status = ProducerRetirementStatus.Uncertain;
            switch (answer == null ? ProducerStatus.Uncertain : answer.Status)
            {
                case ProducerStatus.Retired: status = ProducerRetirementStatus.Retired; break;
                case ProducerStatus.Existing: status = ProducerRetirementStatus.Existing; break;
                case ProducerStatus.Refused: status = ProducerRetirementStatus.Refused; break;
                case ProducerStatus.StaleAuthority: status = ProducerRetirementStatus.StaleAuthority; break;
                case ProducerStatus.Expired: status = ProducerRetirementStatus.Expired; break;
                case ProducerStatus.Unavailable:
                case ProducerStatus.Cancelled: status = ProducerRetirementStatus.Unavailable; break;
            }
            if (status == ProducerRetirementStatus.Retired || status == ProducerRetirementStatus.Existing) _pending.MarkRetired(which);
            return new ProducerRetirement(status, finalGaps.Length);
        }

        private SubmissionStatus RegisterOwed(WriterGrant grant, ScopeProducer which, MonotonicCut cut, CancellationToken cancellation)
        {
            if (_pending.Registered(which)) return SubmissionStatus.Done;
            if (_pending.Retired(which)) return SubmissionStatus.Refused;
            ProducerAnswer answer = _intake.RegisterProducer(new RegisterProducerRequest(grant, _pending.RefOf(which), cut), cancellation);
            switch (answer == null ? ProducerStatus.Uncertain : answer.Status)
            {
                case ProducerStatus.Registered:
                case ProducerStatus.Existing:
                    _pending.MarkRegistered(which);
                    return SubmissionStatus.Done;
                case ProducerStatus.Refused:
                case ProducerStatus.Retired:
                    _pending.MarkRegistrationRefused(which);
                    return SubmissionStatus.Refused;
                case ProducerStatus.StaleAuthority: return SubmissionStatus.StaleAuthority;
                case ProducerStatus.Expired: return SubmissionStatus.Expired;
                default: return SubmissionStatus.Owed;
            }
        }

        // [Constraint] one attempt for one gap under `producer`. For an owed record (`owedRecord`: Flush and the in-run
        //   course) the record is frozen and its current bytes taken in one step before the call, and only those bytes
        //   are sent, they and every later retry; a record no longer owed when claimed (recorded, ended or dropped by
        //   another attempt) is not sent and counts as Done for this caller (Flush): its outcome belongs to that other
        //   attempt, and a drop is disclosed at retirement. A caller's gap not yet admitted (RecordGap) is sent as
        //   offered and is admitted as owed only on an unknown outcome. An unknown outcome of an owed record leaves it
        //   owed (in its producer's final gaps once retirement fixed them) and answers Owed or Expired; Refused answers
        //   only a definitive refusal, or a caller's gap that could no longer be admitted (its producer closed for
        //   retirement).
        private SubmissionStatus SendGap(WriterGrant grant, ProducerRef producer, ScopeProducer which, EvidenceGap offered, MonotonicCut cut, CancellationToken cancellation, bool owedRecord)
        {
            EvidenceGap claimed = _pending.ClaimGapAttempt(which, offered.GapId);
            if (claimed == null && owedRecord) return SubmissionStatus.Done;
            EvidenceGap gap = claimed ?? offered;
            bool answered = false;
            try
            {
                GapAnswer answer = _intake.RecordGap(new GapRequest(grant, producer, gap, cut), cancellation);
                answered = true;
                switch (answer == null ? AcceptStatus.Uncertain : answer.Status)
                {
                    case AcceptStatus.Accepted:
                    case AcceptStatus.Existing:
                        _pending.GapRecorded(which, gap.GapId);
                        return SubmissionStatus.Done;
                    case AcceptStatus.Refused:
                        _pending.GapEnded(which, gap.GapId);
                        return SubmissionStatus.Refused;
                    case AcceptStatus.StaleAuthority:
                        _pending.GapEnded(which, gap.GapId);
                        return SubmissionStatus.StaleAuthority;
                    case AcceptStatus.Expired:
                        if (claimed == null && _pending.AdmitGap(which, gap) == GapAdmission.Ignored) return SubmissionStatus.Refused;
                        return SubmissionStatus.Expired;
                    default:
                        if (claimed == null && _pending.AdmitGap(which, gap) == GapAdmission.Ignored) return SubmissionStatus.Refused;
                        return SubmissionStatus.Owed;
                }
            }
            finally
            {
                if (!answered && claimed == null) _pending.AdmitGap(which, gap);
            }
        }

        // [Constraint] FrameProducer's registration before a window or still is sent: Done once established; a
        //   definitively refused or closed one stays Owed (its records travel in the final gaps); otherwise one
        //   same-identity attempt within the cut.
        private SubmissionStatus Registration(WriterGrant grant, MonotonicCut cut, CancellationToken cancellation)
        {
            if (_pending.Registered(ScopeProducer.Frame)) return SubmissionStatus.Done;
            if (!_pending.RegistrationOwed(_pending.Scope(), ScopeProducer.Frame)) return SubmissionStatus.Owed;
            SubmissionStatus ended = Ended(cut, cancellation);
            if (ended != SubmissionStatus.Done) return ended;
            return RegisterOwed(grant, ScopeProducer.Frame, cut, cancellation);
        }

        // [Constraint] one attempt for an owed still: the record is claimed (never a victim from then on) and exactly
        //   its first admitted bytes and identity are sent with an AdmittedStill use of its obligation's requirement
        //   and class; a still no longer owed is not sent and counts as Done for this caller (its outcome belongs to
        //   the attempt that settled it). Accepted or Existing settles it (Done); a definitive refusal or
        //   StaleAuthority ends it without retention; any unknown outcome or an exception leaves it owed with its
        //   identity.
        private SubmissionStatus SendStill(WriterGrant grant, ProducerRef producer, PendingStill offered, MonotonicCut cut, CancellationToken cancellation)
        {
            PendingStill claimed = _pending.ClaimStillAttempt(offered);
            if (claimed == null) return SubmissionStatus.Done;
            ItemUse use = new ItemUse(ItemRole.AdmittedStill, claimed.Still.Requirement, claimed.Command, "", claimed.Still.TriggerClass);
            AcceptAnswer answer = _intake.AcceptCandidate(new CandidateRequest(grant, producer, claimed.Frame.Jpeg, CandidateKind.Jpeg, Occurrence(claimed.Frame), use, cut), cancellation);
            switch (answer == null ? AcceptStatus.Uncertain : answer.Status)
            {
                case AcceptStatus.Accepted:
                case AcceptStatus.Existing:
                    _pending.StillEnded(claimed);
                    return SubmissionStatus.Done;
                case AcceptStatus.Refused:
                    _pending.StillEnded(claimed);
                    return SubmissionStatus.Refused;
                case AcceptStatus.StaleAuthority:
                    _pending.StillEnded(claimed);
                    return SubmissionStatus.StaleAuthority;
                case AcceptStatus.Expired: return SubmissionStatus.Expired;
                default: return SubmissionStatus.Owed;
            }
        }

        // [Constraint] the canonical occurrence of a buffered frame: OccurrenceId its FrameId, its session, its
        //   unchanged Source time, held flag and binding.
        private static SourceOccurrence Occurrence(BufferedFrame frame)
        {
            return new SourceOccurrence(frame.FrameId, frame.Session, frame.Source, frame.Held, frame.Binding);
        }

        private static WindowDelivery Delivery(WindowDeliveryStatus status, JobRef job, EvidenceRefusal refusal, ImmutableArray<FrameWindow> missing)
        {
            return new WindowDelivery(status, job, refusal, missing);
        }

        // [Constraint] one attempt for the claimed batch, its same BatchSequence and frozen samples, under
        //   ResourceProducer; the claim always ends, an exception leaving the batch owed with its identity.
        private BatchSettlement SendBatch(WriterGrant grant, PendingBatch batch, MonotonicCut cut, CancellationToken cancellation, bool last)
        {
            BatchSettlement settlement = BatchSettlement.Unknown;
            try
            {
                SamplesAnswer answer = _intake.RecordSamples(new SamplesRequest(grant, batch.Producer, batch.BatchSequence, batch.Samples, cut), cancellation);
                switch (answer == null ? AcceptStatus.Uncertain : answer.Status)
                {
                    case AcceptStatus.Accepted:
                    case AcceptStatus.Existing: settlement = BatchSettlement.Established; break;
                    case AcceptStatus.Refused: settlement = BatchSettlement.Refused; break;
                    case AcceptStatus.StaleAuthority: settlement = BatchSettlement.AuthorityLost; break;
                    default: settlement = last ? BatchSettlement.Unconfirmed : BatchSettlement.Unknown; break;
                }
                return settlement;
            }
            finally
            {
                _pending.SettleBatch(batch, settlement);
            }
        }

        // [Constraint] the in-run registration and gap progress of QueueSamples (its Protocol Constraint): under the
        //   scope's live grant and the call's one cut; an authority loss ends it, and failed or unknown outcomes stay
        //   bounded owed work for the next course and for Flush. A definitively refused registration is not attempted
        //   again in-run.
        private void Course(SubmissionScope scope, MonotonicCut cut)
        {
            ScopeProducer[] producers = { ScopeProducer.Resource, ScopeProducer.Frame };
            foreach (ScopeProducer which in producers)
            {
                if (!_pending.RegistrationOwed(scope, which)) continue;
                if (Ended(cut, CancellationToken.None) != SubmissionStatus.Done) return;
                if (RegisterOwed(scope.Grant, which, cut, CancellationToken.None) == SubmissionStatus.StaleAuthority) return;
            }
            for (int pass = 0; pass < 2; pass++)
            {
                EvidenceRequirement wanted = pass == 0 ? EvidenceRequirement.Required : EvidenceRequirement.Optional;
                foreach (ScopeProducer which in producers)
                {
                    ProducerRef producer = which == ScopeProducer.Resource ? scope.ResourceProducer : scope.FrameProducer;
                    foreach (EvidenceGap gap in _pending.CourseGaps(scope, which))
                    {
                        if (gap.Requirement != wanted) continue;
                        if (Ended(cut, CancellationToken.None) != SubmissionStatus.Done) return;
                        if (SendGap(scope.Grant, producer, which, gap, cut, CancellationToken.None, true) == SubmissionStatus.StaleAuthority) return;
                    }
                }
            }
        }

        // [Constraint] elapsed read first: Expired once the cut lapsed, Owed once the caller withdrew, else Done.
        private SubmissionStatus Ended(MonotonicCut cut, CancellationToken cancellation)
        {
            if (cut.Lapsed(_time.GetElapsedTime(cut.EntryTimestamp))) return SubmissionStatus.Expired;
            return cancellation.IsCancellationRequested ? SubmissionStatus.Owed : SubmissionStatus.Done;
        }

        private SubmissionAnswer Answer(SubmissionStatus status)
        {
            return new SubmissionAnswer(status, null, _pending.Pending(), _pending.Dropped());
        }

        // [Constraint] a Refused part outranks an Owed one, which outranks Done; authority and cut answers return at
        //   once.
        private static SubmissionStatus Worse(SubmissionStatus a, SubmissionStatus b)
        {
            if (a == SubmissionStatus.Refused || b == SubmissionStatus.Refused) return SubmissionStatus.Refused;
            if (a == SubmissionStatus.Owed || b == SubmissionStatus.Owed) return SubmissionStatus.Owed;
            return SubmissionStatus.Done;
        }

        // [Constraint] the closed producer/obligation pairing of RecordGap.
        private static bool Paired(ScopeProducer which, SubmissionScope scope, EvidenceGap gap)
        {
            EvidenceSourceKind source = gap.Obligation.Source;
            if (which == ScopeProducer.Resource) return source == EvidenceSourceKind.ResourceSeries;
            if (which != ScopeProducer.Frame) return false;
            return source == EvidenceSourceKind.FailureVideo || source == EvidenceSourceKind.VerificationStills
                || SubmissionGapRecords.IsFrameLossSummary(scope.FrameProducer, gap);
        }

        private static bool Foreign(WriterGrant grant, SubmissionScope scope)
        {
            return grant == null || grant.Binding == null || !string.Equals(grant.Binding.ExecutionId, scope.ResourceProducer.ExecutionId, StringComparison.OrdinalIgnoreCase);
        }
    }
}
