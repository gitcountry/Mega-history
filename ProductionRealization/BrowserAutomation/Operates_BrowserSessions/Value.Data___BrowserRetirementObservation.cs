//◆ Scope: Carry the current retirement prerequisite and a separate last observed Browser fault.
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    public enum BrowserRetirementPrerequisite { None, Provider, OwnedProcesses, OutstandingOperations, PageUses, RetirementClock, Membership, Profiles, ActivityJoin }
    public enum BrowserRetirementFaultCategory { Argument, InvalidOperation, Cancellation, Unexpected }
    public enum BrowserRetirementFaultStep { ClockRead, StopOperations, PageUnsubscribe, PageClose, ProviderRetirement, OwnedProcessRetirement, OperationsRetirement, MembershipRead, ProfileRemoval, PreviousActivityJoin, ActivityStart, ActivityPass, ActivityPause }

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
