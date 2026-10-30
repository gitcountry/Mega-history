// ◆ What a recovery grant may record: boundary loss, command-recording closure, its observed cleanup and neutral
//   process observations.
using System.Threading;

namespace Mega.TestExecution.Maintains_ExecutionRecord
{
    public interface IExecutionRecoveryRecord
    {
        // [Constraint] RecordBoundaryLoss [REQ-010, REQ-042, REQ-003]: Elect from established loss of the necessary
        //   live-control boundary over the surviving history: an existing terminal stays; the record compares the
        //   presented Recovery grant's epoch with the frozen activation's LiveEpoch and commits only through its store,
        //   which admits the exact current grant; Elected is answered only after that commit; a committed grant above
        //   LiveEpoch establishes that the original live authority ended (REQ-034), recorded as LiveAuthorityEnded with
        //   both epochs and cause Unknown; then Failed when committed facts establish a supported failure, otherwise
        //   Interrupted (REQ-042); a Live, same-epoch, stale or forged grant or an unreadable or missing activation
        //   establishes nothing; never a process death, stop or disconnect without a recorded observation; never replay
        //   or complete a command.
        BoundaryLossAnswer RecordBoundaryLoss(BoundaryLossRequest request, CancellationToken cancellation);

        // [Constraint] CloseRecoveredRecording [REQ-034]: Under a Recovery grant, after any terminal from established
        //   loss, commit the closure fact as CloseCommandRecording does; the advanced epoch has already fenced every
        //   native write of the earlier holder, whether it died or was fenced while alive.
        CloseRecordingAnswer CloseCommandRecording(CloseRecordingRequest request, CancellationToken cancellation);

        // [Constraint] RecordRecoveredCleanup [REQ-034, REQ-017]: Under a Recovery grant whose epoch is above
        //   LiveEpoch, after the terminal, commit a Cleanup fact (Observed, Failed or Unknown) from the recovery's own
        //   retirement of the execution's recorded Participants; Observed only when every recorded Participant was
        //   observed exited (exact PID and start time). An equal effect to the last recorded Cleanup is ExistingFact,
        //   so retries never repeat identical facts; any other request kind is Refused(Invalid).
        LifecycleAnswer RecordRecoveredCleanup(LifecycleRequest request, CancellationToken cancellation);

        // [Constraint] RecordRecoveredProcessObservation [REQ-003, REQ-019]: Append only, under a current Recovery
        //   grant above frozen LiveEpoch and after a durable terminal. Admit BoundaryObservation with exactly
        //   ProcessIdentityObserved, ProcessExitObserved or ProcessNotPresent, an exact positive PID/established birth,
        //   and Runner/Runner, RuntimeHost/RuntimeHost or Encoder/SharedVideoWorker boundary/role. Observed and Source
        //   objects are supplied and may carry Unavailable: known identity/state is not discarded for an unknown clock.
        //   Source retains the complete independent SourceTime, otherwise Unavailable; NotPresent has no occurrence.
        //   Effect/Delivery are None; command, session, participant id, authority-end and own-closure claims are
        //   absent. The producer establishes association from its actual Self/committed association/durable attempt
        //   and matches an actual OS standing; role/shape is no attestation.
        //   Identity is ValueDigest.Of([ASCII-lower ExecutionId, "process-observation", canonical role, invariant PID,
        //   UTC birth ticks, exact neutral-kind identifier]); numeric values use invariant decimal strings. No poll
        //   time or job id enters. Preserve first finding/source through uncertain retries and full-fact idempotency;
        //   never elect, assert cleanup ownership, admit an established control loss or replace an existing terminal.
        LifecycleAnswer RecordRecoveredProcessObservation(LifecycleRequest request, CancellationToken cancellation);
    }
}
