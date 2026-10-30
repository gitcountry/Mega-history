// ◆ One bounded observation of an unexpected lifecycle attempt failure.
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.TestExecution.Controls_LiveExecution
{
    public enum LifecycleFaultCategory { Argument, InvalidOperation, Cancellation, Unexpected }
    public enum LifecycleFaultPhase { Starting, Admitting, Ending, Abandoning, Released }
    public enum LifecycleFaultStep { CaptureStopRequest, PhysicalRetirement, HostAssociation, RunnerObservation, Terminal, LateFacts, CaptureRetirement, Cleanup, Delivery, RecordingClose, Handoff, DeadlineRetirement, AuthorityRelease, ProgressRetirement, Kick }

    // [Constraint] the last caught attempt failure, not a complete history, cause or process-death claim. Phase and
    //   step name the actual observed control position; null means unestablished. Observed is the catch's one actual
    //   clock reading, null if it did not answer. A historical fault may remain after healthy release; current
    //   inability is stated separately by LifecycleFault in Blockers. No exception text or object is retained.
    public sealed class LifecycleFaultObservation
    {
        public LifecycleFaultObservation(LifecycleFaultCategory category, LifecycleFaultPhase? phase, LifecycleFaultStep? step, ObservationTime observed)
        { Category = category; Phase = phase; Step = step; Observed = observed; }
        public LifecycleFaultCategory Category { get; }
        public LifecycleFaultPhase? Phase { get; }
        public LifecycleFaultStep? Step { get; }
        public ObservationTime Observed { get; }
    }
}
