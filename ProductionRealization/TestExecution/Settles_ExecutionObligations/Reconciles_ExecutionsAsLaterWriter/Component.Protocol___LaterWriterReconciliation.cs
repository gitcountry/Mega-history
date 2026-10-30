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
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    // [Constraint] Owns one attempt's order and finite admission over its grant/scope, unfinished job position and
    //   frozen process finding. Reservation precedes acquisition; only the last actual route's clearance frees it.
    // [Constraint] Excludes: encode (Encodes_EvidenceVideos), decide retention, completeness or terminal election
    //   (Maintains_EvidenceInventory and Maintains_ExecutionRecord rules), store anything itself, or count, limit or
    //   dead-letter a job's attempts; it never replays a browser effect.
    // [Constraint] Protocol: state-aware; each step re-reads current durable facts; an Owed or unknown outcome stops
    //   the attempt and is reported (a job-local answer stops only its own job: ProcessJobs):
    //   Acquire(binding, RecoveryHolder, Recovery, cut) (Busy: report, no wait)
    //   -> settle the record's uncertain commits
    //   -> when no terminal exists, RecordBoundaryLoss(this Recovery grant, observed now): the record verifies the
    //     grant and the frozen LiveEpoch itself and elects Failed or Interrupted with cause Unknown; this coordinator
    //     passes no loss sources and asserts no death; a refusal is reported
    //   -> close command recording
    //   -> when no Cleanup is recorded Observed: adopt each recorded Participant still alive into this attempt's own
    //     owned scope by exact PID and start time (RegisterOwnedProcess; Exited needs nothing), RetireOwnedProcesses on
    //     that scope, and RecordRecoveredCleanup(Observed only when every recorded Participant was observed exited;
    //     otherwise Unknown or Failed, which stops the attempt owed)
    //   -> retire every producer generation still registered (RetireProducer with a ProducerLost final gap and no
    //     unresolved identities: the earlier holder's producer can no longer write)
    //   -> remove this execution's temporary frames under this Recovery grant (RemoveExecutionFrames; Incomplete or
    //     Unfinished never blocks)
    //   -> BindHandoff when unbound (it requires every producer retired; TemporaryFramesRemoved is true only on Removed
    //     or AlreadyAbsent, otherwise the binding records a TemporaryFrames duty)
    //   -> the job pass (ProcessJobs: RetireInputs for jobs already Completed, then each owed job through
    //     Encodes_EvidenceVideos, each returned Scratch outcome recorded with RecordCleanup at once)
    //   -> RetireInputs (RetireCompletedInputs) for every Completed job whose eligible inputs are unretired or still
    //     marked (not only jobs processed in this attempt, and also when the pass left another job unresolved, which
    //     then stops the attempt here: Unresolved)
    //   -> seal when ready
    //   -> publish (a publication that reads Found or Failed is discharged: Failed is the durable finalization outcome,
    //     never retried)
    //   -> auxiliary cleanup
    //   -> Release.
    // [Constraint] Protocol: auxiliary cleanup, for every duty in the pinned OpenCleanup traversal, also after seal
    //   and publication: TemporaryFrames: RemoveExecutionFrames under this Recovery grant (live tails ended before that
    //   grant existed), then RecordCleanup(Removed, AlreadyAbsent or Remaining). EncoderScratch: ProcessVideo for the
    //   duty's job (a Completed job is not re-encoded; ProcessVideo removes its scratch and answers the outcome), then
    //   RecordCleanup. A duty still Remaining is reported as Pending(CleanupOwed), which is auxiliary: it does not keep
    //   a shared worker from its idle exit, and the next census selects it again. Accepted payloads are never named by
    //   a duty, so none is touched. A stale grant (a Refused StaleGrant frame removal, a StaleAuthority ProcessVideo or
    //   record reply) is Busy there too, never CleanupOwed: the grant is lost.
    // [Constraint] Protocol: mapping of the steps' answers. The first step that does not establish its fact stops the
    //   attempt, except a job-local answer in the job pass or the RetireInputs step (ProcessJobs,
    //   RetireCompletedInputs), which leaves only that job open: a job-pass Uncertain is JobsPending (not an uncertain
    //   commit), a RetireInputs Uncertain is UncertainCommit. For every other step a lost reply (Uncertain) is
    //   Pending(UncertainCommit); a stale grant is Busy (a later writer holds a newer epoch); Refused, Unavailable,
    //   Expired and Cancelled are answered as such. An unbound handoff the inventory answers Owed, or a recovered
    //   Cleanup that is not Observed, is Pending(ReleaseOwed); a job pass left unresolved answers its aggregate
    //   (Unresolved) after the RetireInputs step and before the seal; a seal NotReady is JobsPending for
    //   JobsNotTerminal, otherwise SealNotReady; an Incomplete publication is PublishIncomplete; a Failed publication
    //   discharges only with its durable failure record set (Settled then carries no failure detail: the publication
    //   owner holds it), otherwise it is Unavailable. Settled only when nothing is pending.
    // [Constraint] Protocol: quiescence before absence. History is read only after Acquire(Recovery) succeeded, and
    //   Acquire grants only once the earlier holder's exclusion is free (released, or its process exited) and the
    //   epoch advanced, so no original write can still land when the read is made. A read then Absent, or Found
    //   without an activation or any other fact, has nothing to reconcile now: Settled with nothing done. One with no
    //   activation that holds other facts is inconsistent: Unavailable.
    // [Constraint] Protocol: what this unit acquired stays its obligation (RetainedOwnership) until confirmed: the
    //   exact grant until Release answers Released or StaleAuthority, the adoption scope (retained before its first
    //   Register) until Retire answers Retired. Release and scope retirement are owned cleanup, each under its own
    //   5 s budget (ReleaseBudget, ScopeCleanupBudget), also after the attempt's cut lapsed or its caller withdrew.
    //   An attempt first drains what an earlier one left: while that is not confirmed it answers Pending(ReleaseOwed)
    //   and acquires nothing (the authority answers Busy, not Existing, to a writer whose release is still closing),
    //   and no new adoption cohort starts before the old one is Retired. Never Settled while anything stays retained;
    //   the attempt's own answer (Expired, Cancelled, a refusal) stays the public answer after cleanup, also when a
    //   cleanup step faults: the fault leaves its reference retained and ReleaseOwed added, never an exception in
    //   place of the answer.
    // [Constraint] Protocol: the recovered Cleanup is Observed only when every recorded Participant (by exact PID and
    //   start time) was established exited: Register answered AlreadyExited, or Registered and the adoption scope's
    //   Retire answered Retired; anything else is Unknown, and a refusal (RetiredScope included) is never proof of
    //   exit. The cohort's scope is opened and retained before its first Register and retired once all were
    //   submitted, whatever they answered (a refused Register may still leave a late pin to the process owner); an
    //   owed retirement keeps the scope for exit cleanup and later drains. Observation times this unit records carry
    //   UTC only (it holds no producing clock context, so ticks and domain are unavailable); an inverted UTC bracket
    //   is Unavailable.
    internal sealed class LaterWriterReconciliation : IRecovery
    {
        // [Constraint] this owner's Holder for every Recovery acquisition (see AcquireRequest): stable across its
        //   retries, and distinct from the only other acquirer, ExecutionLifecycle, which never runs in the shared
        //   worker's process. Owned here, so the caller supplies none and nothing reads an ambient identity.
        private const string RecoveryHolder = "Settles_ExecutionObligations.LaterWriterReconciliation";
        private static readonly TimeSpan ReleaseBudget = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan ScopeCleanupBudget = TimeSpan.FromSeconds(5);
        private const int JobsWaiting = 1;
        private const int JobsRefused = 2;
        private const int JobsUnavailable = 4;
        private readonly RetainedOwnership _ownership = new RetainedOwnership();
        private readonly JobContinuation _continuation = new JobContinuation();
        private readonly PendingProcessObservation _processObservation = new PendingProcessObservation();
        private readonly ActiveBindings _active;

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
        private readonly IHostObservation _observation;
        private readonly TimeProvider _time;
        private readonly ExecutionReadPageBudget _readPageBudget;
        private readonly ExecutionReadWorkBudget _readWorkBudget;
        private readonly SourceReadPageBudget _inventoryPageBudget;
        private readonly SourceReadWorkBudget _inventoryWorkBudget;

        internal LaterWriterReconciliation(IExecutionAuthority authority, IExecutionRecoveryRecord recovery, IExecutionRead history, IEvidenceIntake intake, IVideoJobs jobs, IEvidenceFinalization finalization, IEvidenceRead evidence, IVideoProcessing video, IReviewPublication publication, ITemporaryFrameCleanup temporaryFrames, IOwnedProcessControl processes, IHostObservation observation, TimeProvider time, ExecutionReadPageBudget readPageBudget, ExecutionReadWorkBudget readWorkBudget, SourceReadPageBudget inventoryPageBudget, SourceReadWorkBudget inventoryWorkBudget, int activeBindingCapacity)
        {
            _active = new ActiveBindings(activeBindingCapacity);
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
            _observation = observation;
            _time = time;
            _readPageBudget = readPageBudget;
            _readWorkBudget = readWorkBudget;
            _inventoryPageBudget = inventoryPageBudget;
            _inventoryWorkBudget = inventoryWorkBudget;
        }

        public ReconcileAnswer ReconcileExecution(ReconcileRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null) return Answer(ReconcileStatus.Refused, 0, null);
            string key = RecoveryIdentities.BindingKey(request.Binding);
            if (!_active.Admit(key, request.Binding)) return Answer(ReconcileStatus.Unavailable, 0, null);
            try { return ReconcileAdmitted(key, request, cancellation); }
            finally
            {
                _active.Complete(key, _ownership.Grant(key) != null || _ownership.Scope(key) != null
                    || _continuation.Held(key) != null || _processObservation.Held(key) != null);
            }
        }

        public ImmutableArray<ExecutionBinding> ReadRetainedBindings() { return _active.Snapshot(); }

        private ReconcileAnswer ReconcileAdmitted(string key, ReconcileRequest request, CancellationToken cancellation)
        {
            int pending = 0;
            if (!DrainRetained(key, ref pending)) return Answer(ReconcileStatus.Pending, pending, null);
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
            _ownership.HoldGrant(key, grant);

            PublicationRef publication = null;
            ReconcileStatus? stop;
            try { stop = Run(key, grant, request.Cut, ref pending, ref publication, cancellation); }
            catch (Exception)
            {
                DrainRetained(key, ref pending);
                throw;
            }
            DrainRetained(key, ref pending);
            if (stop.HasValue && stop.Value != ReconcileStatus.Settled) return Answer(stop.Value, pending, publication);
            return Answer(pending == 0 ? ReconcileStatus.Settled : ReconcileStatus.Pending, pending, publication);
        }

        // [Constraint] Protocol: retained cleanup, at the start of every attempt (before any acquisition) and on every
        //   exit, normal or exceptional. The retained adoption scope is retired under its own cut from
        //   ScopeCleanupBudget, then the retained grant is released under its own cut from ReleaseBudget; both run with
        //   no caller token, whatever the attempt's cut or token did. Released (or StaleAuthority) clears the grant and
        //   Retired clears the scope; any other answer, or a fault, keeps the reference retained and adds ReleaseOwed.
        //   A cleanup fault never replaces the attempt's outcome: before the acquisition and on a normal exit the
        //   attempt answers with the retained reference visible as ReleaseOwed (the next attempt drains it first); on
        //   an exceptional exit the primary failure propagates unchanged. A retire fault never skips the release. False
        //   while anything is still retained.
        private bool DrainRetained(string key, ref int pending)
        {
            OwnedScope scope = _ownership.Scope(key);
            if (scope != null)
            {
                try
                {
                    RetireOwnedResult retired = _processes.Retire(new RetireOwnedRequest(scope, new MonotonicCut(_time.GetTimestamp(), ScopeCleanupBudget)), CancellationToken.None);
                    if (retired.Status == RetireOwnedStatus.Retired) _ownership.ClearScope(key, scope);
                }
                catch (Exception) { }
            }
            WriterGrant grant = _ownership.Grant(key);
            if (grant != null)
            {
                try
                {
                    ReleaseResult released = _authority.Release(new ReleaseRequest(grant, new MonotonicCut(_time.GetTimestamp(), ReleaseBudget)), CancellationToken.None);
                    if (released.Status == AuthorityReleaseStatus.Released || released.Status == AuthorityReleaseStatus.StaleAuthority) _ownership.ClearGrant(key, grant);
                }
                catch (Exception) { }
            }
            bool clear = _ownership.Scope(key) == null && _ownership.Grant(key) == null;
            if (!clear) pending |= Bit(ReconcilePending.ReleaseOwed);
            return clear;
        }

        private ReconcileStatus? Run(string key, WriterGrant grant, MonotonicCut cut, ref int pending, ref PublicationRef publication, CancellationToken cancellation)
        {
            ReadExecutionResult read = ReadHistorySummary(grant.Binding, cut, cancellation);
            if (read == null) return ReconcileStatus.Unavailable;
            switch (read.Status)
            {
                case ReadExecutionStatus.Ready: break;
                case ReadExecutionStatus.ExecutionAbsent: return ReconcileStatus.Settled;
                case ReadExecutionStatus.Refused: return ReconcileStatus.Refused;
                case ReadExecutionStatus.Expired: return ReconcileStatus.Expired;
                case ReadExecutionStatus.Cancelled: return ReconcileStatus.Cancelled;
                default: return ReconcileStatus.Unavailable;
            }
            ExecutionSummary snapshot = read.Page.Summary;
            if (snapshot == null) return ReconcileStatus.Unavailable;
            if (snapshot.Activation == null) return snapshot.Terminal != null || snapshot.RecordingClosure != null || snapshot.DistinctCommandCount != 0 || snapshot.LifecycleCount != 0 ? ReconcileStatus.Unavailable : ReconcileStatus.Settled;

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

            if (snapshot.LatestCleanupEffect != ObservedEffect.Observed)
            {
                ReconcileStatus? cleanup = RecoverCleanup(key, grant, cut, read.Page.Pin, ref pending, cancellation);
                if (cleanup.HasValue) return cleanup;
            }

            EvidenceAnswer inventory = ReadInventoryRow(grant.Binding, null, EvidenceReadSelection.ForSummary(), cut, cancellation);
            ReconcileStatus? unread = inventory == null ? ReconcileStatus.Unavailable : Unread(inventory.Status);
            if (unread.HasValue) return unread;
            EvidenceSummary current = inventory.Status == EvidenceReadStatus.Ready ? inventory.Page.Summary : null;
            InventoryReadPin inventoryPin = current == null ? null : inventory.Page.Pin;
            ReconcileStatus? observed = ObservePriorProcesses(key, grant, cut, read.Page.Pin, current, inventoryPin, ref pending, cancellation);
            if (observed.HasValue) return observed;
            if (current != null)
            {
                ReconcileStatus? producers = RetireProducers(grant, cut, inventoryPin, ref pending, cancellation);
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

            int open = 0;
            ReconcileStatus? jobs = ProcessJobs(key, grant, cut, ref pending, ref open, cancellation);
            if (jobs.HasValue) return jobs;
            EvidenceAnswer afterJobs = ReadInventoryRow(grant.Binding, null, EvidenceReadSelection.ForSummary(), cut, cancellation);
            ReconcileStatus? afterUnread = UnreadFound(afterJobs);
            if (afterUnread.HasValue) return afterUnread;
            ReconcileStatus? retired = RetireCompletedInputs(grant, cut, afterJobs.Page.Pin, ref pending, ref open, cancellation);
            if (retired.HasValue) return retired;
            ReconcileStatus? unresolved = Unresolved(open);
            if (unresolved.HasValue) return unresolved;
            ReconcileStatus? finished = SealAndPublish(grant, cut, ref pending, ref publication, cancellation);
            if (finished.HasValue) return finished;
            return AuxiliaryCleanup(grant, cut, ref pending, cancellation);
        }

        // [Constraint] observational only, before any ProcessVideo/successor/admission: an exact neutral host
        //   association in durable history, and prior Open/retained FoundUnclosed workers in the inventory. Neither
        //   grants adoption. Current OS standing, not a disconnect/epoch/attempt state, establishes exit/nonpresence.
        //   One caller's cut/token, no wait. Unread/Alive/Unknown means no finding, never healthy or exited.
        //   Durable events and this pass deduplicate identities. Only one unconfirmed first payload per binding is
        //   retained across uncertain/expired/stale writes; history read-settles it before another probe. This memory
        //   is no ledger: confirmed writes clear it. An existing seal is never rewritten or newly observed. A pending
        //   finding absent from history when that seal is encountered is discarded as unpublished/unconfirmed and
        //   this attempt answers Unavailable, not Settled; the sealed bundle cannot include that later finding.
        private ReconcileStatus? ObservePriorProcesses(string key, WriterGrant grant, MonotonicCut cut, ExecutionHistoryPin pin, EvidenceSummary inventory, InventoryReadPin inventoryPin, ref int pending, CancellationToken cancellation)
        {
            LifecycleFact held = _processObservation.Held(key);
            if (held != null)
            {
                bool established;
                ReconcileStatus? settled = ReadPendingFinding(grant.Binding, pin, held, cut, out established, cancellation);
                if (settled.HasValue) return settled;
                if (established) _processObservation.Clear(key);
                else
                {
                    if (inventory != null && !string.IsNullOrEmpty(inventory.SealedManifestDigest))
                    {
                        _processObservation.Clear(key);
                        return ReconcileStatus.Unavailable;
                    }
                    ReconcileStatus? retry = AppendProcessObservation(key, grant, held, cut, ref pending, cancellation);
                    if (retry.HasValue) return retry;
                }
            }
            if (inventory != null && !string.IsNullOrEmpty(inventory.SealedManifestDigest)) return null;
            ExecutionReadCursor cursor = null;
            var selection = ExecutionReadSelection.ForLifecycle(new LifecycleReadFilter(LifecycleFactKind.BoundaryObservation, BoundaryKind.RuntimeHost, BoundaryObservationKind.ProcessIdentityObserved));
            long ordinal = 0;
            try
            {
                while (true)
                {
                    ReadExecutionResult read = ReadHistoryPage(grant.Binding, pin, selection, ref cursor, cut, cancellation);
                    ReconcileStatus? unread = HistoryUnread(read);
                    if (unread.HasValue) return unread;
                    foreach (LifecycleFact fact in read.Page.Lifecycle.Items)
                    {
                        long position = ordinal++;
                        ParticipantIdentity process = fact == null ? null : fact.Participant;
                        if (fact == null || fact.Kind != LifecycleFactKind.BoundaryObservation || fact.Boundary != BoundaryKind.RuntimeHost
                            || fact.Observation != BoundaryObservationKind.ProcessIdentityObserved || process == null || process.Role != "RuntimeHost"
                            || held != null && SameProcess(held.Participant, process)) continue;
                        bool earlier;
                        ReconcileStatus? duplicate = EarlierAssociation(grant.Binding, pin, process, position, cut, out earlier, cancellation);
                        if (duplicate.HasValue) return duplicate;
                        if (earlier) continue;
                        ReconcileStatus? observed = ObserveProcess(key, grant, pin, process, cut, ref pending, cancellation);
                        if (observed.HasValue) return observed;
                    }
                    if (read.Page.Lifecycle.End == ExecutionPageEnd.Complete) break;
                }
            }
            finally { if (cursor != null) _history.ReleaseRead(cursor); }
            return inventory == null ? null : ObserveWorkers(key, grant, pin, inventoryPin, held == null ? null : held.Participant, cut, ref pending, cancellation);
        }

        private ReconcileStatus? ObserveWorkers(string key, WriterGrant grant, ExecutionHistoryPin historyPin, InventoryReadPin inventoryPin,
            ParticipantIdentity held, MonotonicCut cut, ref int pending, CancellationToken cancellation)
        {
            EvidenceReadCursor cursor = null;
            long ordinal = 0;
            try
            {
                while (true)
                {
                    EvidenceAnswer read = ReadInventoryPage(grant.Binding, inventoryPin, EvidenceReadSelection.ForJobs(), 0, ref cursor, cut, cancellation);
                    ReconcileStatus? unread = UnreadFound(read);
                    if (unread.HasValue) return unread;
                    foreach (JobSummary job in read.Page.Jobs)
                    {
                        long position = ordinal++;
                        if (job == null || job.Attempts == null) continue;
                        ParticipantIdentity latest = PriorWorker(job.Attempts.Latest);
                        ParticipantIdentity retained = PriorWorker(job.Attempts.LastFoundUnclosed);
                        for (int which = 0; which < 2; which++)
                        {
                            ParticipantIdentity process = which == 0 ? latest : retained;
                            if (process == null || SameProcess(held, process) || which == 1 && SameProcess(latest, process)) continue;
                            bool earlier;
                            ReconcileStatus? duplicate = EarlierWorker(grant.Binding, inventoryPin, process, position, cut, out earlier, cancellation);
                            if (duplicate.HasValue) return duplicate;
                            if (earlier) continue;
                            ReconcileStatus? observed = ObserveProcess(key, grant, historyPin, process, cut, ref pending, cancellation);
                            if (observed.HasValue) return observed;
                        }
                    }
                    if (read.Page.End == SourcePageEnd.Complete) return null;
                }
            }
            finally { if (cursor != null) _evidence.ReleaseEvidenceRead(cursor); }
        }

        private ReconcileStatus? EarlierWorker(ExecutionBinding binding, InventoryReadPin pin, ParticipantIdentity process, long before,
            MonotonicCut cut, out bool found, CancellationToken cancellation)
        {
            found = false;
            if (before == 0) return null;
            EvidenceReadCursor cursor = null;
            long ordinal = 0;
            try
            {
                while (true)
                {
                    EvidenceAnswer read = ReadInventoryPage(binding, pin, EvidenceReadSelection.ForJobs(), 0, ref cursor, cut, cancellation);
                    ReconcileStatus? unread = UnreadFound(read);
                    if (unread.HasValue) return unread;
                    foreach (JobSummary job in read.Page.Jobs)
                    {
                        if (ordinal++ >= before) return null;
                        AttemptSummary attempts = job == null ? null : job.Attempts;
                        if (attempts != null && (SameProcess(PriorWorker(attempts.Latest), process) || SameProcess(PriorWorker(attempts.LastFoundUnclosed), process)))
                        { found = true; return null; }
                    }
                    if (read.Page.End == SourcePageEnd.Complete) return null;
                }
            }
            finally { if (cursor != null) _evidence.ReleaseEvidenceRead(cursor); }
        }

        private ReconcileStatus? ObserveProcess(string key, WriterGrant grant, ExecutionHistoryPin pin, ParticipantIdentity process,
            MonotonicCut cut, ref int pending, CancellationToken cancellation)
        {
            if (process.Pid <= 0 || process.StartTime == default(DateTimeOffset)) return null;
            bool recorded;
            ReconcileStatus? unread = ReadProcessFinding(grant.Binding, pin, process, cut, out recorded, cancellation);
            if (unread.HasValue) return unread;
            if (recorded) return null;
            ReconcileStatus? ended = Ended(cut, cancellation);
            if (ended.HasValue) return ended;
            var reference = new ProcessRef(process.Pid, process.StartTime, null);
            ObserveProcessesResult result = _observation.ObserveProcesses(new ObserveProcessesRequest(ImmutableArray.Create(reference), cut), cancellation);
            if (result == null) return null;
            if (result.Status == ReadingStatus.Expired) return ReconcileStatus.Expired;
            if (result.Status == ReadingStatus.Cancelled) return ReconcileStatus.Cancelled;
            if (result.Status != ReadingStatus.Found || result.Standings.IsDefault || result.Standings.Length != 1) return null;
            ProcessStanding standing = result.Standings[0];
            if (standing == null || standing.Process == null || standing.Process.Pid != process.Pid || standing.Process.StartTime != process.StartTime) return null;
            if (standing.State != ProcessState.Exited && standing.State != ProcessState.NotPresent) return null;
            ObservationTime source = standing.SourceTime ?? Unestablished();
            if (standing.State == ProcessState.NotPresent && (source.SourceKnown || source.UtcDisposition != Disposition.Unavailable)) return null;
            BoundaryObservationKind kind = standing.State == ProcessState.Exited ? BoundaryObservationKind.ProcessExitObserved : BoundaryObservationKind.ProcessNotPresent;
            string identity = RecoveryIdentities.ProcessObservationIdentity(grant.Binding.ExecutionId, process, kind);
            var finding = new LifecycleFact(identity, LifecycleFactKind.BoundaryObservation,
                process.Role == "RuntimeHost" ? BoundaryKind.RuntimeHost : BoundaryKind.Encoder, kind,
                ObservedEffect.None, TerminalDeliveryStanding.None, null, process, null, standing.Observed ?? Unestablished(), source,
                Unestablished(), OwnClosureScope.None, null, null, null, 0);
            _processObservation.Hold(key, finding);
            return AppendProcessObservation(key, grant, finding, cut, ref pending, cancellation);
        }

        private static bool SameProcess(ParticipantIdentity a, ParticipantIdentity b)
        { return a != null && b != null && a.Role == b.Role && a.Pid == b.Pid && a.StartTime == b.StartTime; }

        private ReconcileStatus? AppendProcessObservation(string key, WriterGrant grant, LifecycleFact finding, MonotonicCut cut, ref int pending, CancellationToken cancellation)
        {
            ReconcileStatus? ended = Ended(cut, cancellation);
            if (ended.HasValue) return ended;
            LifecycleAnswer answer = _recovery.RecordRecoveredProcessObservation(new LifecycleRequest(grant, finding, cut), cancellation);
            switch (answer.Status)
            {
                case LifecycleStatus.AppendedAfterTerminal:
                case LifecycleStatus.ExistingFact:
                    _processObservation.Clear(key);
                    return null;
                case LifecycleStatus.Uncertain: return Owe(ref pending, ReconcilePending.UncertainCommit);
                case LifecycleStatus.StaleAuthority: return ReconcileStatus.Busy;
                case LifecycleStatus.Refused: return ReconcileStatus.Refused;
                case LifecycleStatus.Expired: return ReconcileStatus.Expired;
                case LifecycleStatus.Cancelled: return ReconcileStatus.Cancelled;
                default: return ReconcileStatus.Unavailable;
            }
        }

        private static ParticipantIdentity PriorWorker(AttemptFact attempt)
        {
            if (attempt != null && (attempt.State == AttemptState.Open || attempt.State == AttemptState.FoundUnclosed))
                return new ParticipantIdentity(attempt.ProcessId, attempt.ProcessStart, "SharedVideoWorker");
            return null;
        }

        private ReconcileStatus? ReadProcessFinding(ExecutionBinding binding, ExecutionHistoryPin pin, ParticipantIdentity process,
            MonotonicCut cut, out bool found, CancellationToken cancellation)
        {
            found = false;
            ExecutionReadCursor cursor = null;
            var selection = ExecutionReadSelection.ForLifecycle(new LifecycleReadFilter(LifecycleFactKind.BoundaryObservation,
                process.Role == "RuntimeHost" ? BoundaryKind.RuntimeHost : BoundaryKind.Encoder, null));
            try
            {
                while (true)
                {
                    ReadExecutionResult read = ReadHistoryPage(binding, pin, selection, ref cursor, cut, cancellation);
                    ReconcileStatus? unread = HistoryUnread(read);
                    if (unread.HasValue) return unread;
                    foreach (LifecycleFact fact in read.Page.Lifecycle.Items)
                    {
                        if (fact != null && fact.Kind == LifecycleFactKind.BoundaryObservation
                            && (fact.Observation == BoundaryObservationKind.ProcessExitObserved || fact.Observation == BoundaryObservationKind.ProcessNotPresent)
                            && SameProcess(fact.Participant, process) && fact.Boundary == (process.Role == "RuntimeHost" ? BoundaryKind.RuntimeHost : BoundaryKind.Encoder))
                        { found = true; return null; }
                    }
                    if (read.Page.Lifecycle.End == ExecutionPageEnd.Complete) return null;
                }
            }
            finally { if (cursor != null) _history.ReleaseRead(cursor); }
        }

        private ReconcileStatus? EarlierAssociation(ExecutionBinding binding, ExecutionHistoryPin pin, ParticipantIdentity process,
            long before, MonotonicCut cut, out bool found, CancellationToken cancellation)
        {
            found = false;
            if (before == 0) return null;
            ExecutionReadCursor cursor = null;
            long ordinal = 0;
            var selection = ExecutionReadSelection.ForLifecycle(new LifecycleReadFilter(LifecycleFactKind.BoundaryObservation, BoundaryKind.RuntimeHost, BoundaryObservationKind.ProcessIdentityObserved));
            try
            {
                while (true)
                {
                    ReadExecutionResult read = ReadHistoryPage(binding, pin, selection, ref cursor, cut, cancellation);
                    ReconcileStatus? unread = HistoryUnread(read);
                    if (unread.HasValue) return unread;
                    foreach (LifecycleFact fact in read.Page.Lifecycle.Items)
                    {
                        if (ordinal++ >= before) return null;
                        if (fact != null && SameProcess(fact.Participant, process)) { found = true; return null; }
                    }
                    if (read.Page.Lifecycle.End == ExecutionPageEnd.Complete) return null;
                }
            }
            finally { if (cursor != null) _history.ReleaseRead(cursor); }
        }

        private ReconcileStatus? ReadPendingFinding(ExecutionBinding binding, ExecutionHistoryPin pin, LifecycleFact held,
            MonotonicCut cut, out bool found, CancellationToken cancellation)
        {
            found = false;
            ExecutionReadCursor cursor = null;
            try
            {
                ReadExecutionResult read = ReadHistoryPage(binding, pin, ExecutionReadSelection.ForLifecycleIdentity(held.Identity), ref cursor, cut, cancellation);
                if (read != null && read.Status == ReadExecutionStatus.SelectionAbsent && read.Conclusion.Issue == ReadSelectionIssue.None) return null;
                ReconcileStatus? unread = HistoryUnread(read);
                if (unread.HasValue) return unread;
                LifecycleReadPage page = read.Page.Lifecycle;
                if (page.End != ExecutionPageEnd.Complete || page.Items.Length != 1) return ReconcileStatus.Unavailable;
                found = PendingFindingRecorded(page.Items[0], held);
                return null;
            }
            finally { if (cursor != null) _history.ReleaseRead(cursor); }
        }

        // [Constraint] a different kind for the same process can prevent a new probe, but cannot read-settle this
        //   frozen write. The exact identity and full neutral content must be durable, excluding stamped revision.
        private static bool PendingFindingRecorded(LifecycleFact fact, LifecycleFact pending)
        {
            if (fact == null || fact.Identity != pending.Identity || fact.Kind != pending.Kind || fact.Boundary != pending.Boundary || fact.Observation != pending.Observation) return false;
            ParticipantIdentity process = fact.Participant;
            return process != null && process.Role == pending.Participant.Role && process.Pid == pending.Participant.Pid && process.StartTime == pending.Participant.StartTime
                && fact.Effect == pending.Effect && fact.Delivery == pending.Delivery && fact.ParticipantId == null && fact.Command == null
                && fact.Session == null && fact.AuthorityEnd == null && fact.ClosureScope == OwnClosureScope.None && fact.ClosureTarget == null
                && SameObservationTime(fact.Observed, pending.Observed) && SameObservationTime(fact.Source, pending.Source)
                && SameObservationTime(fact.OwnClosureBegan, pending.OwnClosureBegan);
        }

        private static bool SameObservationTime(ObservationTime a, ObservationTime b)
        {
            if (a == null || b == null) return a == null && b == null;
            return a.ClockDomain == b.ClockDomain && a.SourceKnown == b.SourceKnown && a.SourceTick == b.SourceTick
                && a.ReceiptTick == b.ReceiptTick && a.UtcDisposition == b.UtcDisposition && a.UtcBefore.UtcTicks == b.UtcBefore.UtcTicks
                && a.UtcAfter.UtcTicks == b.UtcAfter.UtcTicks && a.Shape == b.Shape && a.Precision == b.Precision;
        }

        private ReconcileStatus? RecoverCleanup(string key, WriterGrant grant, MonotonicCut cut, ExecutionHistoryPin pin, ref int pending, CancellationToken cancellation)
        {
            OwnedScope scope = null;
            bool allExited = true;
            ExecutionReadCursor cursor = null;
            long ordinal = 0;
            try
            {
                while (true)
                {
                    ReadExecutionResult read = ReadHistoryPage(grant.Binding, pin, ExecutionReadSelection.ForParticipants(null), ref cursor, cut, cancellation);
                    ReconcileStatus? unread = HistoryUnread(read);
                    if (unread.HasValue) return unread;
                    LifecycleReadPage page = read.Page.Lifecycle;
                    foreach (LifecycleFact member in page.Items)
                    {
                        ParticipantIdentity participant = member == null || member.Kind != LifecycleFactKind.Participant ? null : member.Participant;
                        long position = ordinal++;
                        if (participant == null)
                        {
                            if (member != null && member.Kind == LifecycleFactKind.Participant) allExited = false;
                            continue;
                        }
                        bool earlier;
                        ReconcileStatus? duplicate = EarlierParticipant(grant.Binding, pin, participant, position, cut, out earlier, cancellation);
                        if (duplicate.HasValue) return duplicate;
                        if (earlier) continue;
                        if (scope == null) scope = _ownership.OpenScope(key, grant.Binding.ExecutionId, grant.Epoch);
                        if (scope == null) return Owe(ref pending, ReconcilePending.ReleaseOwed);
                        RegisterResult registered = _processes.Register(new RegisterRequest(scope, participant.Pid, participant.StartTime, cut), cancellation);
                        if (registered.Status == RegisterStatus.AlreadyExited || registered.Status == RegisterStatus.Registered) continue;
                        if (registered.Status == RegisterStatus.Expired) return ReconcileStatus.Expired;
                        if (registered.Status == RegisterStatus.Cancelled) return ReconcileStatus.Cancelled;
                        allExited = false;
                    }
                    if (page.End == ExecutionPageEnd.Complete) break;
                }
            }
            finally { if (cursor != null) _history.ReleaseRead(cursor); }
            if (scope != null)
            {
                RetireOwnedResult retired = _processes.Retire(new RetireOwnedRequest(scope, cut), cancellation);
                if (retired.Status == RetireOwnedStatus.Retired) _ownership.ClearScope(key, scope);
                if (retired.Status == RetireOwnedStatus.Expired) return ReconcileStatus.Expired;
                if (retired.Status == RetireOwnedStatus.Cancelled) return ReconcileStatus.Cancelled;
                if (retired.Status != RetireOwnedStatus.Retired) allExited = false;
            }
            ObservedEffect effect = allExited ? ObservedEffect.Observed : ObservedEffect.Unknown;
            // [Constraint] Session is null: a recovered Cleanup is no BoundaryObservation, and the record keeps an
            //   observed Session only for those.
            var fact = new LifecycleFact(RecoveryIdentities.CleanupFactIdentity(grant.Epoch, effect), LifecycleFactKind.Cleanup, BoundaryKind.None, BoundaryObservationKind.None, effect, TerminalDeliveryStanding.None, null, null, null, Now(), Unestablished(), Unestablished(), OwnClosureScope.Execution, null, null, null, 0);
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

        private ReconcileStatus? EarlierParticipant(ExecutionBinding binding, ExecutionHistoryPin pin, ParticipantIdentity process,
            long before, MonotonicCut cut, out bool found, CancellationToken cancellation)
        {
            found = false;
            if (before == 0) return null;
            ExecutionReadCursor cursor = null;
            long ordinal = 0;
            try
            {
                while (true)
                {
                    ReadExecutionResult read = ReadHistoryPage(binding, pin, ExecutionReadSelection.ForParticipants(null), ref cursor, cut, cancellation);
                    ReconcileStatus? unread = HistoryUnread(read);
                    if (unread.HasValue) return unread;
                    foreach (LifecycleFact fact in read.Page.Lifecycle.Items)
                    {
                        if (ordinal++ >= before) return null;
                        ParticipantIdentity prior = fact == null || fact.Kind != LifecycleFactKind.Participant ? null : fact.Participant;
                        if (prior != null && prior.Pid == process.Pid && prior.StartTime == process.StartTime) { found = true; return null; }
                    }
                    if (read.Page.Lifecycle.End == ExecutionPageEnd.Complete) return null;
                }
            }
            finally { if (cursor != null) _history.ReleaseRead(cursor); }
        }

        private ReconcileStatus? RetireProducers(WriterGrant grant, MonotonicCut cut, InventoryReadPin pin, ref int pending, CancellationToken cancellation)
        {
            EvidenceReadCursor cursor = null;
            try
            {
                while (true)
                {
                    EvidenceAnswer read = ReadInventoryPage(grant.Binding, pin, EvidenceReadSelection.ForProducers(), 0, ref cursor, cut, cancellation);
                    ReconcileStatus? unread = UnreadFound(read);
                    if (unread.HasValue) return unread;
                    foreach (ProducerSummary summary in read.Page.Producers)
                    {
                        if (summary == null || summary.Standing != ProducerStanding.Registered || summary.Producer == null) continue;
                        ProducerRef producer = summary.Producer;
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
                    if (read.Page.End == SourcePageEnd.Complete) return null;
                }
            }
            finally { if (cursor != null) _evidence.ReleaseEvidenceRead(cursor); }
        }

        private ReconcileStatus? RemoveFrames(WriterGrant grant, MonotonicCut cut, out bool removed, CancellationToken cancellation)
        {
            FrameCleanupAnswer frames = _temporaryFrames.RemoveExecutionFrames(new RemoveFramesRequest(grant.Binding, grant, cut), cancellation);
            removed = frames.Status == FrameCleanupStatus.Removed || frames.Status == FrameCleanupStatus.AlreadyAbsent;
            return FrameStop(frames);
        }

        // [Constraint] the frame removal answers that end the attempt: a lapse, a cancellation or a stale grant (Busy).
        private static ReconcileStatus? FrameStop(FrameCleanupAnswer frames)
        {
            if (frames.Status == FrameCleanupStatus.Expired) return ReconcileStatus.Expired;
            if (frames.Status == FrameCleanupStatus.Cancelled) return ReconcileStatus.Cancelled;
            if (frames.Status == FrameCleanupStatus.Refused && frames.Refusal == FrameCleanupRefusal.StaleGrant) return ReconcileStatus.Busy;
            return null;
        }

        // [Constraint] Protocol: the job pass. Every listed job neither Completed nor Irrecoverable gets one
        //   ProcessVideo under the attempt's one cut, in list order from this binding's held continuation job
        //   (JobContinuation), wrapping once; the cut and token are checked before each call. Answers are either:
        //   - job-local, which never stop the pass: Pending, Busy and Uncertain (the job stays JobsPending; an unknown
        //     verification is not by itself an uncertain commit), Refused and Unavailable;
        //   - global, which stop it at once with no further effect: StaleAuthority (Busy), Expired, Cancelled, the cut
        //     or token already ended before a call, or an unread or unusable census. An exception propagates unchanged:
        //     the call may still be acting, so it is never a finished job-local answer. Refused carries no reason, so
        //     a refusal the encoder meant globally (for example its own refused read) is still taken as job-local.
        //   A Completed or Irrecoverable answer's Scratch outcome is recorded at once, before the next call (after the
        //   cut and token are checked again), so no later answer or stop discards it. Before the first call, the
        //   inputs of jobs the census already lists Completed go to RetireInputs (RetireCompletedInputs; its
        //   job-local answers are left to the same step after the pass, which reports them), so a job that spends
        //   every attempt's budget never keeps a finished sibling's inputs on disk. open collects JobsWaiting,
        //   JobsRefused and JobsUnavailable for Unresolved; JobsPending is owed whenever a job waits.
        // [Constraint] a job's EncoderScratch duty is committed by its first processing, so the duty a Scratch outcome
        //   closes is found by a read after processing, never in the read that listed the job.
        // [Constraint] Bound: the job whose call is current stays held until a pass visits every job. When that call
        //   itself ends the pass (Expired, Cancelled, StaleAuthority, an exception) or its recording does, the next
        //   pass starts at that job (the encoder resumes an unfinished call only for the same job; a Completed one is
        //   skipped); when a budget-long job answers job-locally, the pass ends at the next job's check, so the next
        //   pass starts at that next job. Never again from the first job ahead of it.
        private ReconcileStatus? ProcessJobs(string key, WriterGrant grant, MonotonicCut cut, ref int pending, ref int open, CancellationToken cancellation)
        {
            EvidenceAnswer inventory = ReadInventoryRow(grant.Binding, null, EvidenceReadSelection.ForSummary(), cut, cancellation);
            ReconcileStatus? unread = UnreadFound(inventory);
            if (unread.HasValue) return unread;
            int aheadPending = 0, aheadOpen = 0;
            ReconcileStatus? ahead = RetireCompletedInputs(grant, cut, inventory.Page.Pin, ref aheadPending, ref aheadOpen, cancellation);
            if (ahead.HasValue) return ahead;
            long start;
            ReconcileStatus? located = HeldPosition(grant.Binding, inventory.Page.Pin, _continuation.Held(key), cut, out start, cancellation);
            if (located.HasValue) return located;
            ReconcileStatus? forward = ProcessJobRange(key, grant, inventory.Page.Pin, start, null, cut, ref pending, ref open, cancellation);
            if (forward.HasValue) return forward;
            if (start > 0)
            {
                ReconcileStatus? wrapped = ProcessJobRange(key, grant, inventory.Page.Pin, 0, start, cut, ref pending, ref open, cancellation);
                if (wrapped.HasValue) return wrapped;
            }
            _continuation.Clear(key);
            return null;
        }

        private ReconcileStatus? ProcessJobRange(string key, WriterGrant grant, InventoryReadPin pin, long from, long? until,
            MonotonicCut cut, ref int pending, ref int open, CancellationToken cancellation)
        {
            EvidenceReadCursor cursor = null;
            long position = from;
            try
            {
                while (true)
                {
                    EvidenceAnswer read = ReadInventoryPage(grant.Binding, pin, EvidenceReadSelection.ForJobs(), from, ref cursor, cut, cancellation);
                    ReconcileStatus? unread = UnreadFound(read);
                    if (unread.HasValue) return unread;
                    if (read.Page.FromIndex != position) return ReconcileStatus.Unavailable;
                    foreach (JobSummary job in read.Page.Jobs)
                    {
                        if (until.HasValue && position >= until.Value) return null;
                        position++;
                        if (job == null || job.Job == null || job.Disposition == JobDisposition.Completed || job.Disposition == JobDisposition.Irrecoverable) continue;
                        _continuation.Hold(key, job.Job);
                        ReconcileStatus? ended = Ended(cut, cancellation);
                        if (ended.HasValue) return ended;
                        JobRef next;
                        ReconcileStatus? ahead = NextRunnableJob(grant.Binding, pin, position, until, cut, out next, cancellation);
                        if (ahead.HasValue) return ahead;
                        if (next == null && !until.HasValue && from > 0)
                        {
                            ahead = NextRunnableJob(grant.Binding, pin, 0, from, cut, out next, cancellation);
                            if (ahead.HasValue) return ahead;
                        }
                        VideoProcessingAnswer processed = _video.ProcessVideo(new ProcessVideoRequest(grant, job.Job, cut), cancellation);
                        switch (processed.Status)
                        {
                            case VideoProcessingStatus.Completed:
                            case VideoProcessingStatus.Irrecoverable:
                                if (!processed.Scratch.HasValue) break;
                                ReconcileStatus? recorded = RecordReturnedScratch(grant, cut, job.Job, processed.Scratch.Value, ref pending, cancellation);
                                if (recorded.HasValue) return recorded;
                                break;
                            case VideoProcessingStatus.Pending:
                            case VideoProcessingStatus.Busy:
                            case VideoProcessingStatus.Uncertain:
                                open |= JobsWaiting;
                                pending |= Bit(ReconcilePending.JobsPending);
                                break;
                            case VideoProcessingStatus.Refused: open |= JobsRefused; break;
                            case VideoProcessingStatus.StaleAuthority: return ReconcileStatus.Busy;
                            case VideoProcessingStatus.Expired: return ReconcileStatus.Expired;
                            case VideoProcessingStatus.Cancelled: return ReconcileStatus.Cancelled;
                            default: open |= JobsUnavailable; break;
                        }
                        if (next == null) _continuation.Clear(key);
                        else _continuation.Hold(key, next);
                    }
                    if (read.Page.End == SourcePageEnd.Complete) return until.HasValue && position < until.Value ? ReconcileStatus.Unavailable : (ReconcileStatus?)null;
                }
            }
            finally { if (cursor != null) _evidence.ReleaseEvidenceRead(cursor); }
        }

        // [Constraint] freeze only the next runnable reference from this same census before a job-local call can
        //   spend the cut. A global/acting outcome keeps the current job; a finished local outcome can advance without
        //   reading after expiry. This preserves the old exact held-job match across a later census's re-spelling.
        private ReconcileStatus? NextRunnableJob(ExecutionBinding binding, InventoryReadPin pin, long from, long? until,
            MonotonicCut cut, out JobRef next, CancellationToken cancellation)
        {
            next = null;
            EvidenceReadCursor cursor = null;
            long position = from;
            try
            {
                while (true)
                {
                    if (until.HasValue && position >= until.Value) return null;
                    EvidenceAnswer read = ReadInventoryPage(binding, pin, EvidenceReadSelection.ForJobs(), from, ref cursor, cut, cancellation);
                    ReconcileStatus? unread = UnreadFound(read);
                    if (unread.HasValue) return unread;
                    if (read.Page.FromIndex != position) return ReconcileStatus.Unavailable;
                    foreach (JobSummary job in read.Page.Jobs)
                    {
                        if (until.HasValue && position >= until.Value) return null;
                        position++;
                        if (job != null && job.Job != null && job.Disposition != JobDisposition.Completed && job.Disposition != JobDisposition.Irrecoverable)
                        { next = job.Job; return null; }
                    }
                    if (read.Page.End == SourcePageEnd.Complete) return null;
                }
            }
            finally { if (cursor != null) _evidence.ReleaseEvidenceRead(cursor); }
        }

        private ReconcileStatus? RecordReturnedScratch(WriterGrant grant, MonotonicCut cut, JobRef job, CleanupOutcome scratch, ref int pending, CancellationToken cancellation)
        {
            ReconcileStatus? ended = Ended(cut, cancellation);
            if (ended.HasValue) return ended;
            EvidenceAnswer after = ReadInventoryRow(grant.Binding, null, EvidenceReadSelection.ForJobCleanup(job), cut, cancellation);
            if (after != null && after.Status == EvidenceReadStatus.SelectionAbsent && after.Conclusion.Issue == EvidenceSelectionIssue.None) return null;
            ReconcileStatus? unread = UnreadFound(after);
            if (unread.HasValue) return unread;
            CleanupDuty duty = after.Page.Cleanup[0];
            return duty.Done ? null : RecordDuty(grant, cut, duty.DutyId, scratch, ref pending, cancellation);
        }

        // [Constraint] the aggregate of a job pass and its RetireInputs step that left work unresolved: Pending while
        //   any job waits (a waiting job keeps the shared worker, so a refused sibling is offered again only while
        //   something genuinely waits), else Unavailable, else Refused; null when nothing is unresolved. Refused
        //   alone would end that binding's product work for the rest of the dispatch run (DispatchLoop).
        private static ReconcileStatus? Unresolved(int open)
        {
            if ((open & JobsWaiting) != 0) return ReconcileStatus.Pending;
            if ((open & JobsUnavailable) != 0) return ReconcileStatus.Unavailable;
            if ((open & JobsRefused) != 0) return ReconcileStatus.Refused;
            return null;
        }

        // [Constraint] the held job's index in this listing; 0 when none is held or it is no longer listed.
        //   ExecutionIds differing only in ASCII case name one execution (ExecutionBinding), so they match under the
        //   same owner-local fold as BindingKey (RecoveryIdentities.AsciiLower) and a later census's re-spelling keeps
        //   the position; JobId is exact. The held reference keeps its stored spelling.
        private ReconcileStatus? HeldPosition(ExecutionBinding binding, InventoryReadPin pin, JobRef held, MonotonicCut cut,
            out long position, CancellationToken cancellation)
        {
            position = 0;
            if (held == null) return null;
            EvidenceReadCursor cursor = null;
            long ordinal = 0;
            try
            {
                while (true)
                {
                    EvidenceAnswer read = ReadInventoryPage(binding, pin, EvidenceReadSelection.ForJobs(), 0, ref cursor, cut, cancellation);
                    ReconcileStatus? unread = UnreadFound(read);
                    if (unread.HasValue) return unread;
                    foreach (JobSummary job in read.Page.Jobs)
                    {
                        if (job != null && SameJobKey(job.Job, held)) { position = ordinal; return null; }
                        ordinal++;
                    }
                    if (read.Page.End == SourcePageEnd.Complete) return null;
                }
            }
            finally { if (cursor != null) _evidence.ReleaseEvidenceRead(cursor); }
        }

        // [Constraint] Protocol: the RetireInputs step, before the job pass and again after it: every Completed job
        //   whose inputs are unretired or still marked is sent, also while another job stays unresolved (a sibling
        //   never holds a finished job's retirement back). Which inputs may go is the inventory's retention decision,
        //   so every unretired input is sent unfiltered. Retired and Partial pass; StaleAuthority (Busy), Expired and
        //   Cancelled stop at once; the rest is that job's own: Uncertain owes UncertainCommit and waits, Refused and
        //   Unavailable mark open (Unresolved), and the next Completed job is still sent.
        private ReconcileStatus? RetireCompletedInputs(WriterGrant grant, MonotonicCut cut, InventoryReadPin pin, ref int pending, ref int open, CancellationToken cancellation)
        {
            EvidenceReadCursor cursor = null;
            try
            {
                while (true)
                {
                    EvidenceAnswer read = ReadInventoryPage(grant.Binding, pin, EvidenceReadSelection.ForJobs(), 0, ref cursor, cut, cancellation);
                    ReconcileStatus? unread = UnreadFound(read);
                    if (unread.HasValue) return unread;
                    foreach (JobSummary job in read.Page.Jobs)
                    {
                        if (job == null || job.Job == null || job.Disposition != JobDisposition.Completed || job.VerifiedOutput == null) continue;
                        ImmutableArray<EvidenceReference> inputs;
                        ReconcileStatus? selection = UnretiredInputs(grant.Binding, pin, job, cut, out inputs, cancellation);
                        if (selection.HasValue) return selection;
                        if (inputs.Length == 0) continue;
                        RetireInputsAnswer retired = _jobs.RetireInputs(new RetireInputsRequest(grant, job.Job, job.VerifiedOutput, inputs, cut), cancellation);
                        switch (retired.Status)
                        {
                            case RetireInputsStatus.Retired:
                            case RetireInputsStatus.Partial: break;
                            case RetireInputsStatus.Uncertain:
                                open |= JobsWaiting;
                                pending |= Bit(ReconcilePending.UncertainCommit);
                                break;
                            case RetireInputsStatus.StaleAuthority: return ReconcileStatus.Busy;
                            case RetireInputsStatus.Expired: return ReconcileStatus.Expired;
                            case RetireInputsStatus.Cancelled: return ReconcileStatus.Cancelled;
                            case RetireInputsStatus.Refused: open |= JobsRefused; break;
                            default: open |= JobsUnavailable; break;
                        }
                    }
                    if (read.Page.End == SourcePageEnd.Complete) return null;
                }
            }
            finally { if (cursor != null) _evidence.ReleaseEvidenceRead(cursor); }
        }

        // [Constraint] Precondition: the job pass and RetireInputs left nothing unresolved. Read a fresh current header
        //   after their writes before selecting the seal/publication course.
        private ReconcileStatus? SealAndPublish(WriterGrant grant, MonotonicCut cut, ref int pending, ref PublicationRef publication, CancellationToken cancellation)
        {
            EvidenceAnswer current = ReadInventoryRow(grant.Binding, null, EvidenceReadSelection.ForSummary(), cut, cancellation);
            ReconcileStatus? unread = UnreadFound(current);
            if (unread.HasValue) return unread;
            string digest = current.Page.Summary.SealedManifestDigest;
            if (string.IsNullOrEmpty(digest))
            {
                SealAnswer sealedSource = _finalization.SealEvidenceSource(new SealRequest(grant, cut), cancellation);
                switch (sealedSource.Status)
                {
                    case SealStatus.Sealed:
                    case SealStatus.Existing:
                        digest = sealedSource.Manifest == null || sealedSource.Manifest.Reference == null ? null : sealedSource.Manifest.Reference.ManifestDigest;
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
                    publication = published.Publication;
                    return null;
                case PublicationStatus.Failed:
                    if (published.Failure == null) return ReconcileStatus.Unavailable;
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
            EvidenceAnswer inventory = ReadInventoryRow(grant.Binding, null, EvidenceReadSelection.ForSummary(), cut, cancellation);
            ReconcileStatus? unread = UnreadFound(inventory);
            if (unread.HasValue) return unread;
            EvidenceReadCursor cursor = null;
            long minimumPosition = 0;
            try
            {
                while (true)
                {
                    EvidenceAnswer read = ReadInventoryPage(grant.Binding, inventory.Page.Pin, EvidenceReadSelection.ForOpenCleanup(), 0, ref cursor, cut, cancellation);
                    unread = UnreadFound(read);
                    if (unread.HasValue) return unread;
                    if (read.Page.FromIndex < minimumPosition) return ReconcileStatus.Unavailable;
                    minimumPosition = read.Page.FromIndex + read.Page.Cleanup.Length;
                    foreach (CleanupDuty duty in read.Page.Cleanup)
                    {
                        if (duty == null || duty.Done) continue;
                        if (duty.Kind == CleanupKind.TemporaryFrames)
                        {
                            FrameCleanupAnswer frames = _temporaryFrames.RemoveExecutionFrames(new RemoveFramesRequest(grant.Binding, grant, cut), cancellation);
                            ReconcileStatus? stopped = FrameStop(frames);
                            if (stopped.HasValue) return stopped;
                            ReconcileStatus? recorded = RecordDuty(grant, cut, duty.DutyId, FrameOutcome(frames.Status), ref pending, cancellation);
                            if (recorded.HasValue) return recorded;
                        }
                        else if (duty.Kind == CleanupKind.EncoderScratch && duty.Job != null)
                        {
                            VideoProcessingAnswer processed = _video.ProcessVideo(new ProcessVideoRequest(grant, duty.Job, cut), cancellation);
                            if (processed.Status == VideoProcessingStatus.Expired) return ReconcileStatus.Expired;
                            if (processed.Status == VideoProcessingStatus.Cancelled) return ReconcileStatus.Cancelled;
                            if (processed.Status == VideoProcessingStatus.StaleAuthority) return ReconcileStatus.Busy;
                            ReconcileStatus? recorded = RecordDuty(grant, cut, duty.DutyId, processed.Scratch, ref pending, cancellation);
                            if (recorded.HasValue) return recorded;
                        }
                    }
                    if (read.Page.End == SourcePageEnd.Complete) return null;
                }
            }
            finally { if (cursor != null) _evidence.ReleaseEvidenceRead(cursor); }
        }

        // [Constraint] an unestablished outcome records nothing; Remaining, or a record reply other than Done or
        //   Existing (a refusal included), leaves the duty Pending(CleanupOwed), which is auxiliary and never stops the
        //   attempt; only a lapse, a cancellation or a stale grant (Busy: the grant is lost) does.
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
            if (recorded.Status == CleanupStatus.StaleAuthority) return ReconcileStatus.Busy;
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

        private ReconcileStatus? UnretiredInputs(ExecutionBinding binding, InventoryReadPin pin, JobSummary job, MonotonicCut cut,
            out ImmutableArray<EvidenceReference> inputs, CancellationToken cancellation)
        {
            inputs = default(ImmutableArray<EvidenceReference>);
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
                    if (Listed(found, count, frames[f].Item.ItemId)) continue;
                    EvidenceAnswer read = ReadInventoryRow(binding, pin, EvidenceReadSelection.ForItem(frames[f].Item), cut, cancellation);
                    ReconcileStatus? unread = UnreadFound(read);
                    if (unread.HasValue) return unread;
                    ItemSummary item = read.Page.Items[0];
                    if (item.DeletionEstablished) continue;
                    found[count++] = frames[f].Item;
                }
            }
            var exact = new EvidenceReference[count];
            for (int i = 0; i < count; i++) exact[i] = found[i];
            inputs = ImmutableArray.Create(exact);
            return null;
        }

        private static bool Listed(EvidenceReference[] found, int count, string itemId)
        {
            for (int i = 0; i < count; i++) if (string.Equals(found[i].ItemId, itemId)) return true;
            return false;
        }

        private ReadExecutionResult ReadHistorySummary(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            ExecutionReadCursor cursor = null;
            try { return ReadHistoryPage(binding, null, ExecutionReadSelection.ForSummary(), ref cursor, cut, cancellation); }
            finally { if (cursor != null) _history.ReleaseRead(cursor); }
        }

        private ReadExecutionResult ReadHistoryPage(ExecutionBinding binding, ExecutionHistoryPin expected, ExecutionReadSelection selection,
            ref ExecutionReadCursor cursor, MonotonicCut cut, CancellationToken cancellation)
        {
            long passes = -1, offset = -1;
            ExecutionHistoryPin captured = expected;
            while (true)
            {
                ReconcileStatus? ended = Ended(cut, cancellation);
                if (ended.HasValue) return new ReadExecutionResult(ended == ReconcileStatus.Cancelled ? ReadExecutionStatus.Cancelled : ReadExecutionStatus.Expired, ReadUnavailableReason.None, RefusalExplanation.None);
                ReadExecutionResult read = _history.ReadExecution(new ReadExecutionRequest(binding,
                    expected == null ? null : new ExecutionReadExpectation(expected, 0, null), selection, _readPageBudget, _readWorkBudget, cursor, cut), cancellation);
                ExecutionReadProgress progress = read == null ? null : read.Progress;
                if (progress != null && progress.Continuation != null) cursor = progress.Continuation;
                if (read != null && read.Page != null && read.Page.Lifecycle != null && read.Page.Lifecycle.Continuation != null)
                    cursor = read.Page.Lifecycle.Continuation;
                ended = Ended(cut, cancellation);
                if (ended.HasValue) return new ReadExecutionResult(ended == ReconcileStatus.Cancelled ? ReadExecutionStatus.Cancelled : ReadExecutionStatus.Expired, ReadUnavailableReason.None, RefusalExplanation.None);
                if (read == null) return null;
                if (read.Status == ReadExecutionStatus.Scanning)
                {
                    if (progress == null || cursor == null || string.IsNullOrEmpty(cursor.Token) || !HistoryPinFor(progress.CapturedPin, binding, captured)
                        || progress.CompletedPasses < 0 || progress.NextOffset < 0 || progress.NextOffset > progress.CapturedPin.CommittedEndOffset
                        || progress.CompletedPasses < passes || progress.CompletedPasses == passes && progress.NextOffset <= offset) return null;
                    captured = progress.CapturedPin;
                    passes = progress.CompletedPasses;
                    offset = progress.NextOffset;
                    continue;
                }
                if (read.Status == ReadExecutionStatus.SelectionAbsent || read.Status == ReadExecutionStatus.SelectionUnknown)
                    return read.Conclusion != null && HistoryPinFor(read.Conclusion.Pin, binding, captured)
                        && SameHistorySelection(selection, read.Conclusion.Selection) ? read : null;
                if (read.Status != ReadExecutionStatus.Ready) return read;
                ExecutionReadPage page = read.Page;
                if (page == null || !HistoryPinFor(page.Pin, binding, captured) || !SameHistorySelection(selection, page.Selection)) return null;
                if (selection.Kind == ExecutionReadKind.Summary) return page.Summary == null ? null : read;
                LifecycleReadPage lifecycle = page.Lifecycle;
                if (lifecycle == null || lifecycle.Items.IsDefault) return null;
                if (lifecycle.Continuation != null) cursor = lifecycle.Continuation;
                if (lifecycle.End == ExecutionPageEnd.More)
                    return lifecycle.Items.Length > 0 && lifecycle.Continuation != null && !string.IsNullOrEmpty(lifecycle.Continuation.Token) ? read : null;
                return lifecycle.End == ExecutionPageEnd.Complete && lifecycle.Continuation == null ? read : null;
            }
        }

        private static bool HistoryPinFor(ExecutionHistoryPin pin, ExecutionBinding binding, ExecutionHistoryPin expected)
        {
            return pin != null && pin.Binding != null && binding != null && pin.Binding.Root != null && binding.Root != null
                && string.Equals(pin.Binding.Root.Identity, binding.Root.Identity) && string.Equals(pin.Binding.ActivationId, binding.ActivationId)
                && string.Equals(RecoveryIdentities.AsciiLower(pin.Binding.ExecutionId), RecoveryIdentities.AsciiLower(binding.ExecutionId))
                && pin.Revision >= 0 && pin.CommittedEndOffset >= 0 && !string.IsNullOrEmpty(pin.TailDigest)
                && (expected == null || pin.Revision == expected.Revision && pin.CommittedEndOffset == expected.CommittedEndOffset && string.Equals(pin.TailDigest, expected.TailDigest));
        }

        private static bool SameHistorySelection(ExecutionReadSelection a, ExecutionReadSelection b)
        {
            if (a == null || b == null || a.Kind != b.Kind || a.Identity != b.Identity || a.ParticipantRole != b.ParticipantRole) return false;
            LifecycleReadFilter x = a.LifecycleFilter, y = b.LifecycleFilter;
            return x == null || y == null ? x == null && y == null : x.Kind == y.Kind && x.Boundary == y.Boundary && x.Observation == y.Observation;
        }

        private static ReconcileStatus? HistoryUnread(ReadExecutionResult read)
        {
            if (read == null) return ReconcileStatus.Unavailable;
            if (read.Status == ReadExecutionStatus.Ready) return null;
            if (read.Status == ReadExecutionStatus.Expired) return ReconcileStatus.Expired;
            if (read.Status == ReadExecutionStatus.Cancelled) return ReconcileStatus.Cancelled;
            if (read.Status == ReadExecutionStatus.Refused) return ReconcileStatus.Refused;
            return ReconcileStatus.Unavailable;
        }

        private EvidenceAnswer ReadInventoryRow(ExecutionBinding binding, InventoryReadPin pin, EvidenceReadSelection selection,
            MonotonicCut cut, CancellationToken cancellation)
        {
            EvidenceReadCursor cursor = null;
            try { return ReadInventoryPage(binding, pin, selection, 0, ref cursor, cut, cancellation); }
            finally { if (cursor != null) _evidence.ReleaseEvidenceRead(cursor); }
        }

        private EvidenceAnswer ReadInventoryPage(ExecutionBinding binding, InventoryReadPin pin, EvidenceReadSelection selection, long from,
            ref EvidenceReadCursor cursor, MonotonicCut cut, CancellationToken cancellation)
        {
            long passes = -1, offset = -1;
            while (true)
            {
                ReconcileStatus? ended = Ended(cut, cancellation);
                if (ended.HasValue) return InventoryEnded(ended.Value);
                EvidenceAnswer read = _evidence.ReadEvidence(new ReadEvidenceRequest(binding,
                    pin == null ? null : new InventoryReadExpectation(pin, 0), selection, from, _inventoryPageBudget, _inventoryWorkBudget, cursor, cut), cancellation);
                EvidenceReadProgress progress = read == null ? null : read.Progress;
                if (progress != null && progress.Continuation != null) cursor = progress.Continuation;
                if (read != null && read.Page != null && read.Page.Continuation != null) cursor = read.Page.Continuation;
                ended = Ended(cut, cancellation);
                if (ended.HasValue) return InventoryEnded(ended.Value);
                if (read == null) return null;
                if (read.Status == EvidenceReadStatus.Scanning)
                {
                    if (progress == null || cursor == null || string.IsNullOrEmpty(cursor.Token) || progress.CompletedPasses < 0 || progress.NextInputOffset < 0
                        || progress.CompletedPasses < passes || progress.CompletedPasses == passes && progress.NextInputOffset <= offset) return null;
                    passes = progress.CompletedPasses;
                    offset = progress.NextInputOffset;
                    continue;
                }
                if (read.Status == EvidenceReadStatus.SelectionAbsent || read.Status == EvidenceReadStatus.SelectionUnknown)
                    return read.Conclusion != null && InventoryPinFor(read.Conclusion.Pin, binding, pin)
                        && SameInventorySelection(selection, read.Conclusion.Selection) ? read : null;
                if (read.Status != EvidenceReadStatus.Ready) return read;
                EvidenceReadPage page = read.Page;
                if (page == null || !InventoryPinFor(page.Pin, binding, pin) || !SameInventorySelection(selection, page.Selection)) return null;
                if (selection.Kind == EvidenceReadKind.Summary) return page.Summary == null ? null : read;
                bool present;
                switch (selection.Kind)
                {
                    case EvidenceReadKind.ProducersPage: present = !page.Producers.IsDefault; break;
                    case EvidenceReadKind.JobsPage: present = !page.Jobs.IsDefault; break;
                    case EvidenceReadKind.OpenCleanupPage: present = !page.Cleanup.IsDefault; break;
                    case EvidenceReadKind.Item:
                        present = !page.Items.IsDefault && page.Items.Length == 1 && page.Items[0] != null && SameItem(page.Items[0].Item, selection.Item);
                        break;
                    case EvidenceReadKind.JobCleanup:
                        present = !page.Cleanup.IsDefault && page.Cleanup.Length == 1 && page.Cleanup[0] != null
                            && page.Cleanup[0].Kind == CleanupKind.EncoderScratch && SameJob(page.Cleanup[0].Job, selection.Job);
                        break;
                    default: return null;
                }
                if (!present || page.FromIndex < from) return null;
                if (page.Continuation != null) cursor = page.Continuation;
                if (selection.Kind == EvidenceReadKind.Item || selection.Kind == EvidenceReadKind.JobCleanup)
                    return page.FromIndex == 0 && page.End == SourcePageEnd.Complete && page.Continuation == null ? read : null;
                if (page.End == SourcePageEnd.More)
                    return page.Continuation != null && !string.IsNullOrEmpty(page.Continuation.Token) ? read : null;
                return page.End == SourcePageEnd.Complete && page.Continuation == null ? read : null;
            }
        }

        private static bool InventoryPinFor(InventoryReadPin pin, ExecutionBinding binding, InventoryReadPin expected)
        {
            return pin != null && pin.Binding != null && binding != null && pin.Binding.Root != null && binding.Root != null
                && string.Equals(pin.Binding.Root.Identity, binding.Root.Identity) && string.Equals(pin.Binding.ActivationId, binding.ActivationId)
                && string.Equals(RecoveryIdentities.AsciiLower(pin.Binding.ExecutionId), RecoveryIdentities.AsciiLower(binding.ExecutionId))
                && pin.Revision >= 0 && pin.CommittedEndOffset >= 0 && !string.IsNullOrEmpty(pin.TailDigest)
                && (expected == null || pin.Revision == expected.Revision && pin.CommittedEndOffset == expected.CommittedEndOffset && string.Equals(pin.TailDigest, expected.TailDigest));
        }

        private static bool SameInventorySelection(EvidenceReadSelection a, EvidenceReadSelection b)
        {
            if (a == null || b == null || a.Kind != b.Kind) return false;
            if (a.Kind == EvidenceReadKind.JobCleanup) return SameJob(a.Job, b.Job);
            return a.Kind != EvidenceReadKind.Item || SameItem(a.Item, b.Item);
        }

        private static bool SameJob(JobRef a, JobRef b)
        { return SameJobKey(a, b) && a.TriggerId == b.TriggerId && a.AcceptedRevision == b.AcceptedRevision; }

        private static bool SameJobKey(JobRef a, JobRef b)
        { return a != null && b != null && string.Equals(RecoveryIdentities.AsciiLower(a.ExecutionId), RecoveryIdentities.AsciiLower(b.ExecutionId)) && a.JobId == b.JobId; }

        private static bool SameItem(EvidenceReference a, EvidenceReference b)
        { return a != null && b != null && string.Equals(RecoveryIdentities.AsciiLower(a.ExecutionId), RecoveryIdentities.AsciiLower(b.ExecutionId))
            && a.ItemId == b.ItemId && a.InventoryRevision == b.InventoryRevision && a.Generation == b.Generation && a.Length == b.Length && a.Sha256 == b.Sha256; }

        private static EvidenceAnswer InventoryEnded(ReconcileStatus ended)
        { return new EvidenceAnswer(ended == ReconcileStatus.Cancelled ? EvidenceReadStatus.Cancelled : EvidenceReadStatus.Expired, null, null, null, SourceReadIssue.None); }

        private static bool Contains(ImmutableArray<SealNotReadyReason> reasons, SealNotReadyReason reason)
        {
            for (int i = 0; i < reasons.Length; i++) if (reasons[i] == reason) return true;
            return false;
        }

        private static ReconcileStatus? Unread(EvidenceReadStatus status)
        {
            if (status == EvidenceReadStatus.Ready || status == EvidenceReadStatus.Absent) return null;
            if (status == EvidenceReadStatus.Refused) return ReconcileStatus.Refused;
            if (status == EvidenceReadStatus.Expired) return ReconcileStatus.Expired;
            if (status == EvidenceReadStatus.Cancelled) return ReconcileStatus.Cancelled;
            return ReconcileStatus.Unavailable;
        }

        private ReconcileStatus? Ended(MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return ReconcileStatus.Expired;
            if (end == CutEnd.Withdrawn) return ReconcileStatus.Cancelled;
            return null;
        }

        private static ReconcileStatus? UnreadFound(EvidenceAnswer answer)
        {
            if (answer == null) return ReconcileStatus.Unavailable;
            if (answer.Status == EvidenceReadStatus.Ready && answer.Page != null) return null;
            ReconcileStatus? unread = Unread(answer.Status);
            if (unread.HasValue) return unread;
            return ReconcileStatus.Unavailable;
        }

        private ObservationTime Now()
        {
            DateTimeOffset before = _time.GetUtcNow();
            DateTimeOffset after = _time.GetUtcNow();
            if (after < before) return Unestablished();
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
