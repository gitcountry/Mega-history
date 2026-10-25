// ◆ Protection specification and the window decision, owned by this rule unit.
using System;
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Calculates_FailureWindows
{
    // [Constraint] a well-formed protection has a present From and a Cap of zero or more; OnStart produces only such
    //   values. A public constructor does not make other values valid: a ProtectionSpec with a null From or a negative
    //   Cap is malformed caller input, which OnEnd answers as Unestablished, never as a Window. Absence of From is not
    //   unknown time and no time is invented for it.
    public sealed class ProtectionSpec
    {
        public ProtectionSpec(ObservationTime from, TimeSpan cap) { From = from; Cap = cap; }
        public ObservationTime From { get; }
        public TimeSpan Cap { get; }
    }

    public enum WindowDecisionKind { Release, Window, Unestablished }

    // [Constraint] Release: no window; From and To are null. Window: the established bounded span From..To, usable as
    //   footage; To is never later than the observed end, and Clamped is true only when the frozen cap shortened it.
    //   Unestablished: the span could not be established, so From and To are the protection's start and the observed
    //   end unchanged, Clamped is false (no shortening established) and no bounded span is known; it is evidence of a
    //   failure, never footage. Inert closed value: it grants no resource and creates no protection.
    public sealed class WindowDecision
    {
        public WindowDecision(WindowDecisionKind kind, ObservationTime from, ObservationTime to, bool clamped) { Kind = kind; From = from; To = to; Clamped = clamped; }
        public WindowDecisionKind Kind { get; }
        public ObservationTime From { get; }
        public ObservationTime To { get; }
        public bool Clamped { get; }
    }
}
