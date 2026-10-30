// ◆ Bounded operator wait for selected executions.
using System.Threading;

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public interface IFinalWait
    {
        // [Constraint] WaitForFinalization [REQ-008, REQ-017, REQ-043]: Observe the selected executions' readiness
        //   within the budget and classify the exit; expiry changes no outcome and discards no work. It waits until
        //   every selected execution is Published or FinalizationFailed, or the budget ends. Per execution: Published
        //   is 0 (a verified local bundle; a failed test or Incomplete evidence still counts as 0); FinalizationFailed
        //   is 1 (terminal failed or incomplete finalization); still Running, ActivationAbsent, TerminalPendingWork or
        //   Unavailable at the budget's end is 3 (an absent activation is unresolved, never a terminal failure). An
        //   empty selection is 0; a selected binding that is not indexed is 2. Precedence across the selection: 2, then
        //   1, then 3, else 0. The wait also ends after a round in which a selected binding reads NotIndexed (2
        //   whatever else holds), or when the caller withdraws (unresolved: 3, never 0); a zero Budget reads nothing,
        //   so a non-empty selection answers 3. NotIndexed rests on one complete clean catalog traversal at wait time,
        //   so an activation indexed during it can read NotIndexed. Writing the report is the entry's (OperatorEntry),
        //   not this read-only box's.
        FinalWaitAnswer WaitForFinalization(FinalWaitRequest request, CancellationToken cancellation);
    }
}
