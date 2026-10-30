// ◆ Bounded current retirement prerequisite and a separate last observed Browser fault.
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    public enum BrowserRetirementPrerequisite { None, Provider, OwnedProcesses, OutstandingOperations, PageUses, RetirementClock, Membership, Profiles, ActivityJoin }
    public enum BrowserRetirementFaultCategory { Argument, InvalidOperation, Cancellation, Unexpected }
    public enum BrowserRetirementFaultStep { ClockRead, StopOperations, PageUnsubscribe, PageClose, ProviderRetirement, OwnedProcessRetirement, OperationsRetirement, MembershipRead, ProfileRemoval, PreviousActivityJoin, ActivityStart, ActivityPass, ActivityPause }

    // [Constraint] the first completion not established by a complete pass, in the owner's readiness order, then
    //   profiles and the actual activity join. None is established only with Retired. A null observation means no
    //   complete current pass, never absence or readiness; it does not identify a unique cause or process death.
    public sealed class BrowserRetirementObservation
    {
        public BrowserRetirementObservation(BrowserRetirementPrerequisite firstUnmet) { FirstUnmet = firstUnmet; }
        public BrowserRetirementPrerequisite FirstUnmet { get; }
    }

    // [Constraint] one last recorded catch, not a complete history or current blocker. A healthy pass recomputes
    //   readiness independently. Observed is one actual catch-time reading, null if unreadable; a clock's own
    //   failure is never retried to invent its time. No exception object, text or stack is retained.
    public sealed class BrowserRetirementFaultObservation
    {
        public BrowserRetirementFaultObservation(BrowserRetirementFaultStep step, BrowserRetirementFaultCategory category, ObservationTime observed)
        { Step = step; Category = category; Observed = observed; }
        public BrowserRetirementFaultStep Step { get; }
        public BrowserRetirementFaultCategory Category { get; }
        public ObservationTime Observed { get; }
    }
}
