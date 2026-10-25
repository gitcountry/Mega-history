// ◆ Live command and lifecycle history.
using System.Threading;

namespace Mega.TestExecution.Maintains_ExecutionRecord
{
    public interface IExecutionHistoryRecord
    {
        // [Constraint] AdmitCommand [REQ-020, REQ-022, REQ-036]: Assign the sequence once and freeze the owner-resolved
        //   classification before any effect; never admit past the cut or let a script choose the classification.
        AdmitResult AdmitCommand(AdmitRequest request, CancellationToken cancellation);

        // [Constraint] RecordCommandResult [REQ-020, REQ-022, REQ-042]: Commit the first objective result, with the
        //   observations its operation returned, together with the continuation decision and any elected terminal; an
        //   exact retry changes nothing. An Admitted state-changing command that conclusively failed before issuance
        //   completes Failed with a null attempt only through the narrow pre-issuance route of ICommandRules.Complete,
        //   decided from the committed stage, never from the caller's own answer; a command not admitted is never
        //   created for it.
        ResultAnswer RecordCommandResult(ResultRequest request, CancellationToken cancellation);

        // [Constraint] RecordCommandUncertainty [REQ-036, REQ-042]: Durably record an issued command's typed
        //   uncertainty with the observations its unknown response returned (null when none); for an Admitted read-only
        //   browser command (a verification or wait: null attempt, no issuance), ProviderLost from its operation's
        //   positive provider-loss answer, or CompletionUnobserved keeping a returned unknown or withdrawn response; a
        //   storage fault is never acknowledged as uncertainty.
        UncertaintyAnswer RecordCommandUncertainty(UncertaintyRequest request, CancellationToken cancellation);

        // [Constraint] RecordLifecycle [REQ-019, REQ-042, REQ-021]: Record a lifecycle fact and elect at most one
        //   terminal from it; a fact after the terminal appends without changing the winner. The committing revision is
        //   stamped by the writer. A Cleanup equal in effect to the last recorded Cleanup is ExistingFact (no flood of
        //   identical facts); a Participant is recorded once per exact identity.
        LifecycleAnswer RecordLifecycle(LifecycleRequest request, CancellationToken cancellation);

        // [Constraint] CloseCommandRecording [REQ-034, REQ-017]: Under the history gate, which no history store
        //   operation holds once its native work has returned, settle own uncertain commits by re-reading, then commit
        //   the closure fact; from that revision no command is admitted, issued, completed or marked uncertain, while
        //   an exact retry of an established fact answers NoChange; a retry of the closing answers Closed with the
        //   recorded fact; the caller closes only after its terminal and after its authored line has returned.
        CloseRecordingAnswer CloseCommandRecording(CloseRecordingRequest request, CancellationToken cancellation);
    }
}
