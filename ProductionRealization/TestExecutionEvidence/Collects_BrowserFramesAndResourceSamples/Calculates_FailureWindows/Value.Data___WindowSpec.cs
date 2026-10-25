// ◆ Protection specification and the window decision, owned by this rule unit.
using System;
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Calculates_FailureWindows
{
    public sealed class ProtectionSpec
    {
        internal ProtectionSpec(ObservationTime from, TimeSpan cap) { From = from; Cap = cap; }
        public ObservationTime From { get; }
        public TimeSpan Cap { get; }
    }

    public enum WindowDecisionKind { Release, Window }

    // [Constraint] Release carries no window: From and To are null and Clamped is false. A Window's To is never later
    //   than the observed end; Clamped is true only when the frozen cap shortened it. A reversed span (end before
    //   From) is passed through unrepaired.
    public sealed class WindowDecision
    {
        internal WindowDecision(WindowDecisionKind kind, ObservationTime from, ObservationTime to, bool clamped) { Kind = kind; From = from; To = to; Clamped = clamped; }
        public WindowDecisionKind Kind { get; }
        public ObservationTime From { get; }
        public ObservationTime To { get; }
        public bool Clamped { get; }
    }
}
