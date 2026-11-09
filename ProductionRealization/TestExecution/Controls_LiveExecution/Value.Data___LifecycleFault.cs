//◆ Scope:        Carries the last observed lifecycle fault category, step and time without inferring process death.
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.TestExecution.Controls_LiveExecution
{
    public enum LifecycleFaultCategory { Argument, InvalidOperation, Cancellation, Unexpected }
    public enum LifecycleFaultPhase { Starting, Admitting, Ending, Abandoning, Released }
    public enum LifecycleFaultStep { CaptureStopRequest,
            PhysicalRetirement,
            HostAssociation,
            RunnerObservation,
            Terminal,
            LateFacts,
            CaptureRetirement,
            Cleanup,
            Delivery,
            RecordingClose,
            Handoff,
            DeadlineRetirement,
            RecordClose,
            ProgressRetirement,
            Kick,
            CaptureBoundary }
    public sealed class LifecycleFaultObservation
    {
        public LifecycleFaultObservation(LifecycleFaultCategory category,
            LifecycleFaultPhase? phase,
            LifecycleFaultStep? step,
            ObservationTime observed)
        { Category = category; Phase = phase; Step = step; Observed = observed; }
        public LifecycleFaultCategory Category { get; }
        public LifecycleFaultPhase? Phase { get; }
        public LifecycleFaultStep? Step { get; }
        public ObservationTime Observed { get; }
    }
}
