// ◆ Owns later-writer reconciliation of one execution; called only by the shared worker, for its kicked execution and
//   its census.
using System;
using System.Threading;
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
    internal sealed class LaterWriterReconciliation : IRecovery
    {
        // [Constraint] this owner's Holder for every Recovery acquisition (see AcquireRequest): stable across its
        //   retries, and distinct from the only other acquirer, ExecutionLifecycle, which never runs in the shared
        //   worker's process. Owned here, so the caller supplies none and nothing reads an ambient identity.
        private const string RecoveryHolder = "Settles_ExecutionObligations.LaterWriterReconciliation";

        internal LaterWriterReconciliation(IExecutionAuthority authority, IExecutionRecoveryRecord recovery, IExecutionRead history, IEvidenceIntake intake, IVideoJobs jobs, IEvidenceFinalization finalization, IEvidenceRead evidence, IVideoProcessing video, IReviewPublication publication, ITemporaryFrameCleanup temporaryFrames, IOwnedProcessControl processes, TimeProvider time) { throw new NotImplementedException(); }
        public ReconcileAnswer ReconcileExecution(ReconcileRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
