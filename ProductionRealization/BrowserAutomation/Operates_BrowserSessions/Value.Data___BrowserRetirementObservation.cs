//◆ Scope: Carry the current retirement prerequisite and a separate last observed Browser fault.
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    public enum BrowserRetirementPrerequisite { None, Provider, OwnedProcesses, OutstandingOperations, PageUses, RetirementClock, Membership, Profiles, ActivityJoin }
    public enum BrowserRetirementFaultCategory { Argument, InvalidOperation, Cancellation, Unexpected }
    //◆ Invariant:    Values 2 and 3 remain unassigned; the remaining fault codes keep their established values.
    public enum BrowserRetirementFaultStep
    {
        ClockRead = 0, StopOperations = 1, ProviderRetirement = 4, OwnedProcessRetirement = 5,
        OperationsRetirement = 6, MembershipRead = 7, ProfileRemoval = 8, PreviousActivityJoin = 9,
        ActivityStart = 10, ActivityPass = 11, ActivityPause = 12
    }

        //◆ BoundInference:
        //◆   From:       Current prerequisite
        //◆   Warrants:   First completion unestablished by a complete pass in readiness order, then profiles and actual
        //◆               join. None is established only with Retired. Null means no complete current pass. The
        //◆               prerequisite identifies no unique cause, process death or absence.
    public sealed class BrowserRetirementObservation
    {
        public BrowserRetirementObservation(BrowserRetirementPrerequisite firstUnmet) { FirstUnmet = firstUnmet; }
        public BrowserRetirementPrerequisite FirstUnmet { get; }
    }

        //◆ BoundInference:
        //◆   From:       Last fault
        //◆   Warrants:   The latest catch and its actual reading, null when unread. Clock failure is not retried.
        //◆               Retain no exception object, text or stack. A complete pass recomputes current readiness
        //◆               independently.
        //◆   LeavesOpen: Earlier faults and the current blocker.
    public sealed class BrowserRetirementFaultObservation
    {
        public BrowserRetirementFaultObservation(BrowserRetirementFaultStep step, BrowserRetirementFaultCategory category, ObservationTime observed)
        { Step = step; Category = category; Observed = observed; }
        public BrowserRetirementFaultStep Step { get; }
        public BrowserRetirementFaultCategory Category { get; }
        public ObservationTime Observed { get; }
    }
}
