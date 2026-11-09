//◆ Scope:        Carry the current retirement prerequisite and a separate last observed Browser fault.
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    public enum BrowserRetirementPrerequisite { None, Provider, OwnedProcesses, OutstandingOperations, PageUses, RetirementClock, Membership, Profiles, ActivityJoin }
    public enum BrowserRetirementFaultCategory { Argument, InvalidOperation, Cancellation, Unexpected }
    public enum BrowserRetirementFaultStep { ClockRead, StopOperations, PageUnsubscribe, PageClose, ProviderRetirement, OwnedProcessRetirement, OperationsRetirement, MembershipRead, ProfileRemoval, PreviousActivityJoin, ActivityStart, ActivityPass, ActivityPause }

        //◆ Meaning:
        //◆   From:       Current prerequisite
        //◆   Warrants:   First completion unestablished by a complete pass, in readiness order, then profiles and
        //◆               actual join. None is established only with Retired. Null means no complete current pass.
        //◆   Excludes:   Absence, readiness, one unique cause or process death.
    public sealed class BrowserRetirementObservation
    {
        public BrowserRetirementObservation(BrowserRetirementPrerequisite firstUnmet) { FirstUnmet = firstUnmet; }
        public BrowserRetirementPrerequisite FirstUnmet { get; }
    }

        //◆ Meaning:
        //◆   From:       Last fault
        //◆   Warrants:   The latest recorded catch and its actual catch-time reading, null when unread. Clock failure
        //◆               is not retried. Retain no exception object, text or stack.
        //◆   Excludes:   Complete history or current blocker. A healthy pass recomputes readiness independently.
    public sealed class BrowserRetirementFaultObservation
    {
        public BrowserRetirementFaultObservation(BrowserRetirementFaultStep step, BrowserRetirementFaultCategory category, ObservationTime observed)
        { Step = step; Category = category; Observed = observed; }
        public BrowserRetirementFaultStep Step { get; }
        public BrowserRetirementFaultCategory Category { get; }
        public ObservationTime Observed { get; }
    }
}
