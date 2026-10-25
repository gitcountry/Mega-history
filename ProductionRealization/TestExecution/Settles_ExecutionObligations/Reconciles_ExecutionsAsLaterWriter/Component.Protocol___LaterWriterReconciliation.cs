// ◆ Owns later-writer reconciliation of one execution; called only by the shared worker, for its kicked execution and
//   its census.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    // [Constraint] Owns: the order of one reconciliation attempt and its own grant from acquisition to release.
    // [Constraint] Excludes: encode (Encodes_EvidenceVideos), decide retention, completeness or terminal election
    //   (Maintains_EvidenceInventory and Maintains_ExecutionRecord rules), or store anything itself; it never replays a
    //   browser effect.
    // [Constraint] Protocol: state-aware; each step re-reads current durable facts; an Owed or unknown outcome stops
    //   the attempt and is reported: Acquire(binding, RecoveryHolder, Recovery, cut) (Busy: report, no wait) -> settle
    //   the record's uncertain commits -> when no terminal exists, RecordBoundaryLoss(this Recovery grant, observed
    //   now): the record verifies the grant and the frozen LiveEpoch itself and elects Failed or Interrupted with cause
    //   Unknown; this coordinator passes no loss sources and asserts no death; a refusal is reported -> close command
    //   recording -> when no Cleanup is recorded Observed: adopt each recorded Participant still alive into this
    //   attempt's own owned scope by exact PID and start time (RegisterOwnedProcess; Exited needs nothing),
    //   RetireOwnedProcesses on that scope, and RecordRecoveredCleanup(Observed only when every recorded Participant
    //   was observed exited; otherwise Unknown or Failed, which stops the attempt owed) -> retire every producer
    //   generation still registered (RetireProducer with a ProducerLost final gap and no unresolved identities: the
    //   earlier holder's producer can no longer write) -> remove this execution's temporary frames under this Recovery
    //   grant (RemoveExecutionFrames; Incomplete or Unfinished never blocks) -> BindHandoff when unbound (it requires
    //   every producer retired; TemporaryFramesRemoved is true only on Removed or AlreadyAbsent, otherwise the binding
    //   records a TemporaryFrames duty) -> process owed jobs (Encodes_EvidenceVideos) and record each answer's Scratch
    //   outcome with RecordCleanup -> RetireInputs for every Completed job whose eligible inputs are unretired or still
    //   marked (not only jobs processed in this attempt) -> seal when ready -> publish (a publication that reads Found
    //   or Failed is discharged: Failed is the durable finalization outcome, never retried) -> auxiliary cleanup ->
    //   Release.
    // [Constraint] Protocol: auxiliary cleanup, for every open duty in EvidenceSnapshot.OpenCleanup, also after seal
    //   and publication: TemporaryFrames: RemoveExecutionFrames under this Recovery grant (live tails ended before that
    //   grant existed), then RecordCleanup(Removed, AlreadyAbsent or Remaining). EncoderScratch: ProcessVideo for the
    //   duty's job (a Completed job is not re-encoded; ProcessVideo removes its scratch and answers the outcome), then
    //   RecordCleanup. A duty still Remaining is reported as Pending(CleanupOwed), which is auxiliary: it does not keep
    //   a shared worker from its idle exit, and the next census selects it again. Accepted payloads are never named by
    //   a duty, so none is touched.
    // [Constraint] Protocol: mapping of the steps' answers. The first step that does not establish its fact stops the
    //   attempt: a lost reply (Uncertain) is Pending(UncertainCommit); a stale grant is Busy (a later writer holds a
    //   newer epoch); Refused, Unavailable, Expired and Cancelled are answered as such. An unbound handoff the
    //   inventory answers Owed, or a recovered Cleanup that is not Observed, is Pending(ReleaseOwed); a job still
    //   Pending or Busy is Pending(JobsPending) and stops before the seal; a seal NotReady is JobsPending for
    //   JobsNotTerminal, otherwise SealNotReady; an Incomplete publication is PublishIncomplete. A history read that
    //   is Absent, or Found without an activation or any other fact, has nothing to reconcile: Settled with nothing
    //   done (no activation can land under this newer epoch); one with no activation that holds other facts is
    //   inconsistent: Unavailable. Release follows every attempt that held the grant; a release not answered
    //   Released (or StaleAuthority) adds ReleaseOwed, and the next attempt in this process reuses the grant
    //   (Existing). Settled only when nothing is pending.
    // [Constraint] Protocol: the recovered Cleanup is Observed only when every recorded Participant (by exact PID and
    //   start time) was established exited: Register answered AlreadyExited, or Registered and the adoption scope's
    //   Retire answered Retired; anything else is Unknown. Observation times this unit records carry UTC only: it
    //   holds no producing clock context, so ticks and domain are unavailable.
    internal sealed class LaterWriterReconciliation : IRecovery
    {
        // [Constraint] this owner's Holder for every Recovery acquisition (see AcquireRequest): stable across its
        //   retries, and distinct from the only other acquirer, ExecutionLifecycle, which never runs in the shared
        //   worker's process. Owned here, so the caller supplies none and nothing reads an ambient identity.
        private const string RecoveryHolder = "Settles_ExecutionObligations.LaterWriterReconciliation";

        private readonly IExecutionAuthority _authority;
        private readonly IExecutionRecoveryRecord _recovery;
        private readonly IExecutionRead _history;
        private readonly IEvidenceIntake _intake;
        private readonly IVideoJobs _jobs;
        private readonly IEvidenceFinalization _finalization;
        private readonly IEvidenceRead _evidence;
        private readonly IVideoProcessing _video;
        private readonly IReviewPublication _publication;
        private readonly ITemporaryFrameCleanup _temporaryFrames;
        private readonly IOwnedProcessControl _processes;
        private readonly TimeProvider _time;

        internal LaterWriterReconciliation(IExecutionAuthority authority, IExecutionRecoveryRecord recovery, IExecutionRead history, IEvidenceIntake intake, IVideoJobs jobs, IEvidenceFinalization finalization, IEvidenceRead evidence, IVideoProcessing video, IReviewPublication publication, ITemporaryFrameCleanup temporaryFrames, IOwnedProcessControl processes, TimeProvider time)
        {
            _authority = authority;
            _recovery = recovery;
            _history = history;
            _intake = intake;
            _jobs = jobs;
            _finalization = finalization;
            _evidence = evidence;
            _video = video;
            _publication = publication;
            _temporaryFrames = temporaryFrames;
            _processes = processes;
            _time = time;
        }

        public ReconcileAnswer ReconcileExecution(ReconcileRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null) return Answer(ReconcileStatus.Refused, 0, null);
            AcquireResult acquired = _authority.Acquire(new AcquireRequest(request.Binding, RecoveryHolder, GrantPurpose.Recovery, request.Cut), cancellation);
            switch (acquired.Status)
            {
                case AcquireStatus.Acquired:
                case AcquireStatus.Existing:
                    break;
                case AcquireStatus.Busy: return Answer(ReconcileStatus.Busy, 0, null);
                case AcquireStatus.Refused: return Answer(ReconcileStatus.Refused, 0, null);
                case AcquireStatus.Expired: return Answer(ReconcileStatus.Expired, 0, null);
                case AcquireStatus.Cancelled: return Answer(ReconcileStatus.Cancelled, 0, null);
                default: return Answer(ReconcileStatus.Unavailable, 0, null);
            }
            WriterGrant grant = acquired.Grant;
            if (grant == null || grant.Binding == null) return Answer(ReconcileStatus.Unavailable, 0, null);

            int pending = 0;
            PublicationRef publication = null;
            ReconcileStatus? stop = Run(grant, request.Cut, ref pending, ref publication, cancellation);
            ReleaseResult released = _authority.Release(new ReleaseRequest(grant, request.Cut), cancellation);
            if (released.Status != AuthorityReleaseStatus.Released && released.Status != AuthorityReleaseStatus.StaleAuthority) pending |= Bit(ReconcilePending.ReleaseOwed);
            if (stop.HasValue) return Answer(stop.Value, pending, publication);
            return Answer(pending == 0 ? ReconcileStatus.Settled : ReconcileStatus.Pending, pending, publication);
        }

        private ReconcileStatus? Run(WriterGrant grant, MonotonicCut cut, ref int pending, ref PublicationRef publication, CancellationToken cancellation)
        {
            ReadExecutionResult read = _history.ReadExecution(new ReadExecutionRequest(grant.Binding, 0, "", cut), cancellation);
            switch (read.Status)
            {
                case ReadExecutionStatus.Found: break;
                case ReadExecutionStatus.Absent: return ReconcileStatus.Settled;
                case ReadExecutionStatus.Refused: return ReconcileStatus.Refused;
                case ReadExecutionStatus.Expired: return ReconcileStatus.Expired;
                case ReadExecutionStatus.Cancelled: return ReconcileStatus.Cancelled;
                default: return ReconcileStatus.Unavailable;
            }
            ExecutionSnapshot snapshot = read.Snapshot;
            if (snapshot == null) return ReconcileStatus.Unavailable;
            if (snapshot.Activation == null) return CarriesFacts(snapshot) ? ReconcileStatus.Unavailable : ReconcileStatus.Settled;

            TerminalSnapshot terminal = snapshot.Terminal;
            if (terminal == null)
            {
                BoundaryLossAnswer loss = _recovery.RecordBoundaryLoss(new BoundaryLossRequest(grant, Now(), cut), cancellation);
                switch (loss.Status)
                {
                    case BoundaryLossStatus.Elected:
                    case BoundaryLossStatus.ExistingTerminal:
                        terminal = loss.Terminal;
                        break;
                    case BoundaryLossStatus.Uncertain: return Owe(ref pending, ReconcilePending.UncertainCommit);
                    case BoundaryLossStatus.StaleAuthority: return ReconcileStatus.Busy;
                    case BoundaryLossStatus.Refused: return ReconcileStatus.Refused;
                    case BoundaryLossStatus.Expired: return ReconcileStatus.Expired;
                    case BoundaryLossStatus.Cancelled: return ReconcileStatus.Cancelled;
                    default: return ReconcileStatus.Unavailable;
                }
                if (terminal == null) return ReconcileStatus.Unavailable;
            }

            if (snapshot.RecordingClosure == null)
            {
                CloseRecordingAnswer close = _recovery.CloseCommandRecording(new CloseRecordingRequest(grant, Now(), cut), cancellation);
                switch (close.Status)
                {
                    case CloseRecordingStatus.Closed: break;
                    case CloseRecordingStatus.Uncertain: return Owe(ref pending, ReconcilePending.UncertainCommit);
                    case CloseRecordingStatus.StaleAuthority: return ReconcileStatus.Busy;
                    case CloseRecordingStatus.Refused: return ReconcileStatus.Refused;
                    case CloseRecordingStatus.Expired: return ReconcileStatus.Expired;
                    case CloseRecordingStatus.Cancelled: return ReconcileStatus.Cancelled;
                    default: return ReconcileStatus.Unavailable;
                }
            }

            if (!CleanupObserved(snapshot.Events))
            {
                ReconcileStatus? cleanup = RecoverCleanup(grant, cut, snapshot.Events, ref pending, cancellation);
                if (cleanup.HasValue) return cleanup;
            }

            EvidenceAnswer inventory = _evidence.ReadEvidence(new ReadEvidenceRequest(grant.Binding, null, cut), cancellation);
            ReconcileStatus? unread = Unread(inventory.Status);
            if (unread.HasValue) return unread;
            EvidenceSnapshot current = inventory.Status == EvidenceReadStatus.Found ? inventory.Snapshot : null;
            if (current != null)
            {
                ReconcileStatus? producers = RetireProducers(grant, cut, current.Producers, ref pending, cancellation);
                if (producers.HasValue) return producers;
            }

            if (current == null || current.Handoff == null)
            {
                bool removed;
                ReconcileStatus? frames = RemoveFrames(grant, cut, out removed, cancellation);
                if (frames.HasValue) return frames;
                HandoffAnswer bound = _finalization.BindHandoff(new HandoffRequest(grant, terminal.Identity, removed, cut), cancellation);
                switch (bound.Status)
                {
                    case HandoffStatus.Bound:
                    case HandoffStatus.Existing:
                        break;
                    case HandoffStatus.Owed: return Owe(ref pending, ReconcilePending.ReleaseOwed);
                    case HandoffStatus.Uncertain: return Owe(ref pending, ReconcilePending.UncertainCommit);
                    case HandoffStatus.StaleAuthority: return ReconcileStatus.Busy;
                    case HandoffStatus.Refused: return ReconcileStatus.Refused;
                    case HandoffStatus.Expired: return ReconcileStatus.Expired;
                    case HandoffStatus.Cancelled: return ReconcileStatus.Cancelled;
                    default: return ReconcileStatus.Unavailable;
                }
            }

            ReconcileStatus? jobs = ProcessJobs(grant, cut, ref pending, cancellation);
            if (jobs.HasValue) return jobs;
            ReconcileStatus? finished = SealAndPublish(grant, cut, ref pending, ref publication, cancellation);
            if (finished.HasValue) return finished;
            return AuxiliaryCleanup(grant, cut, ref pending, cancellation);
        }

        private ReconcileStatus? RecoverCleanup(WriterGrant grant, MonotonicCut cut, ImmutableArray<LifecycleFact> events, ref int pending, CancellationToken cancellation)
        {
            OwnedScope scope = RecoveryIdentities.AdoptionScope(grant.Binding.ExecutionId, grant.Epoch);
            bool allExited = true, adopted = false;
            for (int i = 0; i < events.Length; i++)
            {
                ParticipantIdentity participant = Participant(events, i);
                if (participant == null || RecordedEarlier(events, i, participant)) continue;
                RegisterResult registered = _processes.Register(new RegisterRequest(scope, participant.Pid, participant.StartTime, cut), cancellation);
                if (registered.Status == RegisterStatus.AlreadyExited) continue;
                if (registered.Status == RegisterStatus.Registered) { adopted = true; continue; }
                if (registered.Status == RegisterStatus.Expired) return ReconcileStatus.Expired;
                if (registered.Status == RegisterStatus.Cancelled) return ReconcileStatus.Cancelled;
                allExited = false;
            }
            if (adopted)
            {
                RetireOwnedResult retired = _processes.Retire(new RetireOwnedRequest(scope, cut), cancellation);
                if (retired.Status == RetireOwnedStatus.Expired) return ReconcileStatus.Expired;
                if (retired.Status == RetireOwnedStatus.Cancelled) return ReconcileStatus.Cancelled;
                if (retired.Status != RetireOwnedStatus.Retired) allExited = false;
            }
            ObservedEffect effect = allExited ? ObservedEffect.Observed : ObservedEffect.Unknown;
            var fact = new LifecycleFact(RecoveryIdentities.CleanupFactIdentity(grant.Epoch, effect), LifecycleFactKind.Cleanup, BoundaryKind.None, BoundaryObservationKind.None, effect, TerminalDeliveryStanding.None, null, null, null, Now(), Unestablished(), Unestablished(), OwnClosureScope.Execution, null, null, 0);
            LifecycleAnswer recorded = _recovery.RecordRecoveredCleanup(new LifecycleRequest(grant, fact, cut), cancellation);
            switch (recorded.Status)
            {
                case LifecycleStatus.Accepted:
                case LifecycleStatus.ExistingFact:
                case LifecycleStatus.AppendedAfterTerminal:
                    break;
                case LifecycleStatus.Uncertain: return Owe(ref pending, ReconcilePending.UncertainCommit);
                case LifecycleStatus.StaleAuthority: return ReconcileStatus.Busy;
                case LifecycleStatus.Refused: return ReconcileStatus.Refused;
                case LifecycleStatus.Expired: return ReconcileStatus.Expired;
                case LifecycleStatus.Cancelled: return ReconcileStatus.Cancelled;
                default: return ReconcileStatus.Unavailable;
            }
            if (allExited) return null;
            return Owe(ref pending, ReconcilePending.ReleaseOwed);
        }

        private ReconcileStatus? RetireProducers(WriterGrant grant, MonotonicCut cut, ImmutableArray<ProducerSummary> producers, ref int pending, CancellationToken cancellation)
        {
            for (int i = 0; i < producers.Length; i++)
            {
                if (producers[i] == null || producers[i].Standing != ProducerStanding.Registered || producers[i].Producer == null) continue;
                ProducerRef producer = producers[i].Producer;
                ProducerAnswer retired = _intake.RetireProducer(new RetireProducerRequest(grant, producer, ImmutableArray.Create(RecoveryIdentities.ProducerLost(producer)), cut), cancellation);
                switch (retired.Status)
                {
                    case ProducerStatus.Retired:
                    case ProducerStatus.Existing:
                        break;
                    case ProducerStatus.Uncertain: return Owe(ref pending, ReconcilePending.UncertainCommit);
                    case ProducerStatus.StaleAuthority: return ReconcileStatus.Busy;
                    case ProducerStatus.Refused: return ReconcileStatus.Refused;
                    case ProducerStatus.Expired: return ReconcileStatus.Expired;
                    case ProducerStatus.Cancelled: return ReconcileStatus.Cancelled;
                    default: return ReconcileStatus.Unavailable;
                }
            }
            return null;
        }

        private ReconcileStatus? RemoveFrames(WriterGrant grant, MonotonicCut cut, out bool removed, CancellationToken cancellation)
        {
            FrameCleanupAnswer frames = _temporaryFrames.RemoveExecutionFrames(new RemoveFramesRequest(grant.Binding, grant, cut), cancellation);
            removed = frames.Status == FrameCleanupStatus.Removed || frames.Status == FrameCleanupStatus.AlreadyAbsent;
            if (frames.Status == FrameCleanupStatus.Expired) return ReconcileStatus.Expired;
            if (frames.Status == FrameCleanupStatus.Cancelled) return ReconcileStatus.Cancelled;
            if (frames.Status == FrameCleanupStatus.Refused && frames.Refusal == FrameCleanupRefusal.StaleGrant) return ReconcileStatus.Busy;
            return null;
        }

        // [Constraint] a job's EncoderScratch duty is committed by its first processing, so the duty a Scratch outcome
        //   closes is found by a read after processing, never in the read that listed the job.
        private ReconcileStatus? ProcessJobs(WriterGrant grant, MonotonicCut cut, ref int pending, CancellationToken cancellation)
        {
            EvidenceAnswer inventory = _evidence.ReadEvidence(new ReadEvidenceRequest(grant.Binding, null, cut), cancellation);
            ReconcileStatus? unread = UnreadFound(inventory);
            if (unread.HasValue) return unread;
            ImmutableArray<JobSummary> jobs = inventory.Snapshot.Jobs;
            bool waiting = false;
            var finishedJobs = new JobRef[jobs.Length];
            var outcomes = new CleanupOutcome[jobs.Length];
            int finished = 0;
            for (int i = 0; i < jobs.Length; i++)
            {
                JobSummary job = jobs[i];
                if (job == null || job.Job == null || job.Disposition == JobDisposition.Completed || job.Disposition == JobDisposition.Irrecoverable) continue;
                VideoProcessingAnswer processed = _video.ProcessVideo(new ProcessVideoRequest(grant, job.Job, cut), cancellation);
                switch (processed.Status)
                {
                    case VideoProcessingStatus.Completed:
                    case VideoProcessingStatus.Irrecoverable:
                        if (processed.Scratch.HasValue)
                        {
                            finishedJobs[finished] = job.Job;
                            outcomes[finished++] = processed.Scratch.Value;
                        }
                        break;
                    case VideoProcessingStatus.Pending:
                    case VideoProcessingStatus.Busy:
                        waiting = true;
                        break;
                    case VideoProcessingStatus.Uncertain: return Owe(ref pending, ReconcilePending.UncertainCommit);
                    case VideoProcessingStatus.StaleAuthority: return ReconcileStatus.Busy;
                    case VideoProcessingStatus.Refused: return ReconcileStatus.Refused;
                    case VideoProcessingStatus.Expired: return ReconcileStatus.Expired;
                    case VideoProcessingStatus.Cancelled: return ReconcileStatus.Cancelled;
                    default: return ReconcileStatus.Unavailable;
                }
            }
            if (finished > 0)
            {
                EvidenceAnswer after = _evidence.ReadEvidence(new ReadEvidenceRequest(grant.Binding, null, cut), cancellation);
                ReconcileStatus? afterUnread = UnreadFound(after);
                if (afterUnread.HasValue) return afterUnread;
                for (int i = 0; i < finished; i++)
                {
                    ReconcileStatus? scratch = RecordScratch(grant, cut, after.Snapshot.OpenCleanup, finishedJobs[i], outcomes[i], ref pending, cancellation);
                    if (scratch.HasValue) return scratch;
                }
            }
            if (waiting) return Owe(ref pending, ReconcilePending.JobsPending);
            return null;
        }

        private ReconcileStatus? SealAndPublish(WriterGrant grant, MonotonicCut cut, ref int pending, ref PublicationRef publication, CancellationToken cancellation)
        {
            EvidenceAnswer inventory = _evidence.ReadEvidence(new ReadEvidenceRequest(grant.Binding, null, cut), cancellation);
            ReconcileStatus? unread = UnreadFound(inventory);
            if (unread.HasValue) return unread;
            EvidenceSnapshot current = inventory.Snapshot;
            ImmutableArray<JobSummary> jobs = current.Jobs;
            for (int i = 0; i < jobs.Length; i++)
            {
                JobSummary job = jobs[i];
                if (job == null || job.Job == null || job.Disposition != JobDisposition.Completed || job.VerifiedOutput == null) continue;
                ImmutableArray<EvidenceReference> inputs = UnretiredInputs(job, current.Items);
                if (inputs.Length == 0) continue;
                RetireInputsAnswer retired = _jobs.RetireInputs(new RetireInputsRequest(grant, job.Job, job.VerifiedOutput, inputs, cut), cancellation);
                switch (retired.Status)
                {
                    case RetireInputsStatus.Retired:
                    case RetireInputsStatus.Partial:
                        break;
                    case RetireInputsStatus.Uncertain: return Owe(ref pending, ReconcilePending.UncertainCommit);
                    case RetireInputsStatus.StaleAuthority: return ReconcileStatus.Busy;
                    case RetireInputsStatus.Refused: return ReconcileStatus.Refused;
                    case RetireInputsStatus.Expired: return ReconcileStatus.Expired;
                    case RetireInputsStatus.Cancelled: return ReconcileStatus.Cancelled;
                    default: return ReconcileStatus.Unavailable;
                }
            }

            string digest = current.SealedManifestDigest;
            if (string.IsNullOrEmpty(digest))
            {
                SealAnswer sealedSource = _finalization.SealEvidenceSource(new SealRequest(grant, cut), cancellation);
                switch (sealedSource.Status)
                {
                    case SealStatus.Sealed:
                    case SealStatus.Existing:
                        digest = sealedSource.Manifest == null ? null : sealedSource.Manifest.ManifestDigest;
                        break;
                    case SealStatus.NotReady: return Owe(ref pending, Contains(sealedSource.NotReady, SealNotReadyReason.JobsNotTerminal) ? ReconcilePending.JobsPending : ReconcilePending.SealNotReady);
                    case SealStatus.Uncertain: return Owe(ref pending, ReconcilePending.UncertainCommit);
                    case SealStatus.StaleAuthority: return ReconcileStatus.Busy;
                    case SealStatus.Refused: return ReconcileStatus.Refused;
                    case SealStatus.Expired: return ReconcileStatus.Expired;
                    case SealStatus.Cancelled: return ReconcileStatus.Cancelled;
                    default: return ReconcileStatus.Unavailable;
                }
                if (string.IsNullOrEmpty(digest)) return ReconcileStatus.Unavailable;
            }

            PublicationResult published = _publication.PublishReview(new PublishRequest(grant, digest, cut), cancellation);
            switch (published.Status)
            {
                case PublicationStatus.Completed:
                case PublicationStatus.Existing:
                case PublicationStatus.Failed:
                    publication = published.Publication;
                    return null;
                case PublicationStatus.Incomplete: return Owe(ref pending, ReconcilePending.PublishIncomplete);
                case PublicationStatus.Uncertain: return Owe(ref pending, ReconcilePending.UncertainCommit);
                case PublicationStatus.StaleAuthority: return ReconcileStatus.Busy;
                case PublicationStatus.Expired: return ReconcileStatus.Expired;
                case PublicationStatus.Cancelled: return ReconcileStatus.Cancelled;
                default: return ReconcileStatus.Unavailable;
            }
        }

        private ReconcileStatus? AuxiliaryCleanup(WriterGrant grant, MonotonicCut cut, ref int pending, CancellationToken cancellation)
        {
            EvidenceAnswer inventory = _evidence.ReadEvidence(new ReadEvidenceRequest(grant.Binding, null, cut), cancellation);
            ReconcileStatus? unread = UnreadFound(inventory);
            if (unread.HasValue) return unread;
            ImmutableArray<CleanupDuty> duties = inventory.Snapshot.OpenCleanup;
            for (int i = 0; i < duties.Length; i++)
            {
                CleanupDuty duty = duties[i];
                if (duty == null || duty.Done) continue;
                if (duty.Kind == CleanupKind.TemporaryFrames)
                {
                    FrameCleanupAnswer frames = _temporaryFrames.RemoveExecutionFrames(new RemoveFramesRequest(grant.Binding, grant, cut), cancellation);
                    if (frames.Status == FrameCleanupStatus.Expired) return ReconcileStatus.Expired;
                    if (frames.Status == FrameCleanupStatus.Cancelled) return ReconcileStatus.Cancelled;
                    ReconcileStatus? recorded = RecordDuty(grant, cut, duty.DutyId, FrameOutcome(frames.Status), ref pending, cancellation);
                    if (recorded.HasValue) return recorded;
                }
                else if (duty.Kind == CleanupKind.EncoderScratch && duty.Job != null)
                {
                    VideoProcessingAnswer processed = _video.ProcessVideo(new ProcessVideoRequest(grant, duty.Job, cut), cancellation);
                    if (processed.Status == VideoProcessingStatus.Expired) return ReconcileStatus.Expired;
                    if (processed.Status == VideoProcessingStatus.Cancelled) return ReconcileStatus.Cancelled;
                    ReconcileStatus? recorded = RecordDuty(grant, cut, duty.DutyId, processed.Scratch, ref pending, cancellation);
                    if (recorded.HasValue) return recorded;
                }
            }
            return null;
        }

        private ReconcileStatus? RecordScratch(WriterGrant grant, MonotonicCut cut, ImmutableArray<CleanupDuty> duties, JobRef job, CleanupOutcome scratch, ref int pending, CancellationToken cancellation)
        {
            for (int i = 0; i < duties.Length; i++)
            {
                CleanupDuty duty = duties[i];
                if (duty == null || duty.Done || duty.Kind != CleanupKind.EncoderScratch || duty.Job == null) continue;
                if (string.Equals(duty.Job.JobId, job.JobId)) return RecordDuty(grant, cut, duty.DutyId, scratch, ref pending, cancellation);
            }
            return null;
        }

        // [Constraint] an unestablished outcome records nothing; Remaining, or a record reply other than Done or
        //   Existing, leaves the duty Pending(CleanupOwed), which is auxiliary and never stops the attempt; only a
        //   lapse or cancellation does.
        private ReconcileStatus? RecordDuty(WriterGrant grant, MonotonicCut cut, string dutyId, CleanupOutcome? outcome, ref int pending, CancellationToken cancellation)
        {
            if (!outcome.HasValue)
            {
                pending |= Bit(ReconcilePending.CleanupOwed);
                return null;
            }
            CleanupAnswer recorded = _finalization.RecordCleanup(new CleanupRequest(grant, dutyId, outcome.Value, cut), cancellation);
            if (recorded.Status == CleanupStatus.Expired) return ReconcileStatus.Expired;
            if (recorded.Status == CleanupStatus.Cancelled) return ReconcileStatus.Cancelled;
            bool closed = (recorded.Status == CleanupStatus.Done || recorded.Status == CleanupStatus.Existing) && outcome.Value != CleanupOutcome.Remaining;
            if (!closed) pending |= Bit(ReconcilePending.CleanupOwed);
            return null;
        }

        private static CleanupOutcome? FrameOutcome(FrameCleanupStatus status)
        {
            if (status == FrameCleanupStatus.Removed) return CleanupOutcome.Removed;
            if (status == FrameCleanupStatus.AlreadyAbsent) return CleanupOutcome.AlreadyAbsent;
            if (status == FrameCleanupStatus.Incomplete || status == FrameCleanupStatus.Unfinished) return CleanupOutcome.Remaining;
            return null;
        }

        private static ImmutableArray<EvidenceReference> UnretiredInputs(JobSummary job, ImmutableArray<ItemSummary> items)
        {
            ImmutableArray<JobWindow> windows = job.Windows;
            int capacity = 0;
            for (int w = 0; w < windows.Length; w++) if (windows[w] != null) capacity += windows[w].Frames.Length;
            var found = new EvidenceReference[capacity];
            int count = 0;
            for (int w = 0; w < windows.Length; w++)
            {
                if (windows[w] == null) continue;
                ImmutableArray<JobFrame> frames = windows[w].Frames;
                for (int f = 0; f < frames.Length; f++)
                {
                    if (frames[f] == null || frames[f].Item == null) continue;
                    ItemSummary item = FindItem(items, frames[f].Item.ItemId);
                    if (item != null && item.DeletionEstablished) continue;
                    if (Listed(found, count, frames[f].Item.ItemId)) continue;
                    found[count++] = frames[f].Item;
                }
            }
            var exact = new EvidenceReference[count];
            for (int i = 0; i < count; i++) exact[i] = found[i];
            return ImmutableArray.Create(exact);
        }

        private static bool Listed(EvidenceReference[] found, int count, string itemId)
        {
            for (int i = 0; i < count; i++) if (string.Equals(found[i].ItemId, itemId)) return true;
            return false;
        }

        private static ItemSummary FindItem(ImmutableArray<ItemSummary> items, string itemId)
        {
            for (int i = 0; i < items.Length; i++) if (items[i] != null && items[i].Item != null && string.Equals(items[i].Item.ItemId, itemId)) return items[i];
            return null;
        }

        private static ParticipantIdentity Participant(ImmutableArray<LifecycleFact> events, int index)
        {
            LifecycleFact fact = events[index];
            return fact != null && fact.Kind == LifecycleFactKind.Participant ? fact.Participant : null;
        }

        private static bool RecordedEarlier(ImmutableArray<LifecycleFact> events, int index, ParticipantIdentity participant)
        {
            for (int i = 0; i < index; i++)
            {
                ParticipantIdentity earlier = Participant(events, i);
                if (earlier != null && earlier.Pid == participant.Pid && earlier.StartTime == participant.StartTime) return true;
            }
            return false;
        }

        private static bool CarriesFacts(ExecutionSnapshot snapshot)
        {
            return snapshot.Terminal != null || snapshot.RecordingClosure != null || snapshot.Commands.Length > 0 || snapshot.Events.Length > 0;
        }

        private static bool CleanupObserved(ImmutableArray<LifecycleFact> events)
        {
            LifecycleFact latest = null;
            for (int i = 0; i < events.Length; i++)
            {
                LifecycleFact fact = events[i];
                if (fact == null || fact.Kind != LifecycleFactKind.Cleanup) continue;
                if (latest == null || fact.Revision > latest.Revision) latest = fact;
            }
            return latest != null && latest.Effect == ObservedEffect.Observed;
        }

        private static bool Contains(ImmutableArray<SealNotReadyReason> reasons, SealNotReadyReason reason)
        {
            for (int i = 0; i < reasons.Length; i++) if (reasons[i] == reason) return true;
            return false;
        }

        private static ReconcileStatus? Unread(EvidenceReadStatus status)
        {
            if (status == EvidenceReadStatus.Found || status == EvidenceReadStatus.Absent) return null;
            if (status == EvidenceReadStatus.Refused) return ReconcileStatus.Refused;
            if (status == EvidenceReadStatus.Expired) return ReconcileStatus.Expired;
            if (status == EvidenceReadStatus.Cancelled) return ReconcileStatus.Cancelled;
            return ReconcileStatus.Unavailable;
        }

        private static ReconcileStatus? UnreadFound(EvidenceAnswer answer)
        {
            if (answer.Status == EvidenceReadStatus.Found && answer.Snapshot != null) return null;
            ReconcileStatus? unread = Unread(answer.Status);
            if (unread.HasValue) return unread;
            return ReconcileStatus.Unavailable;
        }

        private ObservationTime Now()
        {
            DateTimeOffset before = _time.GetUtcNow();
            DateTimeOffset after = _time.GetUtcNow();
            return new ObservationTime("", false, 0, 0, Disposition.Observed, before, after, TimeShape.Interval, TimeSpan.FromTicks(1));
        }

        private static ObservationTime Unestablished()
        {
            return new ObservationTime("", false, 0, 0, Disposition.Unavailable, new DateTimeOffset(), new DateTimeOffset(), TimeShape.Point, TimeSpan.FromTicks(1));
        }

        private static ReconcileStatus? Owe(ref int pending, ReconcilePending reason)
        {
            pending |= Bit(reason);
            return ReconcileStatus.Pending;
        }

        private static int Bit(ReconcilePending reason) { return 1 << (int)reason; }

        private static ReconcileAnswer Answer(ReconcileStatus status, int pending, PublicationRef publication)
        {
            int count = 0;
            for (int k = 0; k <= (int)ReconcilePending.CleanupOwed; k++) if ((pending & (1 << k)) != 0) count++;
            var list = new ReconcilePending[count];
            int next = 0;
            for (int k = 0; k <= (int)ReconcilePending.CleanupOwed; k++) if ((pending & (1 << k)) != 0) list[next++] = (ReconcilePending)k;
            return new ReconcileAnswer(status, ImmutableArray.Create(list), publication);
        }
    }
}
