// ◆ Pure continuation and terminal election over frozen views.
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome
{
    public interface IOutcomeRules
    {
        EndingDecision OnResult(EndingView ending, CommandOutcomeView commands, CommandAdmission admission, ObjectiveResult result, LifecycleSettings settings);
        // [Constraint] a caller-supplied fact whose observation is LiveAuthorityEnded is Refused(Invalid); that fact
        //   comes only from OnLiveAuthorityEnded. An Encoder boundary observation is recorded but never elects a
        //   terminal or becomes a basis.
        EndingDecision OnLifecycle(EndingView ending, CommandOutcomeView commands, LifecycleFact fact, GrantPurpose purpose);
        // [Constraint] Guarantee [REQ-042, REQ-034]: an existing terminal: NoChange (answered ExistingTerminal),
        //   nothing appended. A grant that is not Recovery, or whose epoch is not above LiveEpoch:
        //   Refused(UnsupportedLoss), nothing appended. Otherwise Proposed: append one LifecycleFact
        //   (BoundaryObservation, RuntimeHost, LiveAuthorityEnded, effect Unknown, observed = Established, AuthorityEnd
        //   = {LiveEpoch, GrantEpoch}) and elect Failed when the committed facts already establish a supported failure
        //   (a failed command result, blocking, threshold, deadline), else Interrupted, with that fact as basis. Never
        //   Succeeded; never a death, stop or disconnect; never a replayed or completed command. An exact retry finds
        //   the terminal and answers NoChange.
        EndingDecision OnLiveAuthorityEnded(EndingView ending, CommandOutcomeView commands, LiveTenureView tenure);
        EndingDecision OnRecordingClosed(EndingView ending, ObservationTime observed);
    }
}
