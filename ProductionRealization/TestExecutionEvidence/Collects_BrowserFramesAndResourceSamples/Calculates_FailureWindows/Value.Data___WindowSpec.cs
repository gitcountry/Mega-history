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

    public sealed class WindowDecision
    {
        internal WindowDecision(WindowDecisionKind kind, ObservationTime from, ObservationTime to, bool clamped) { Kind = kind; From = from; To = to; Clamped = clamped; }
        public WindowDecisionKind Kind { get; }
        public ObservationTime From { get; }
        public ObservationTime To { get; }
        public bool Clamped { get; }
    }
}
