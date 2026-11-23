//◆ Scope: Capture protection, source-stop request and actual retirement standings.
using System;
using System.Collections.Immutable;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    public enum BoundaryPhase { Start, EndSucceeded, EndFailed, NotPerformed }

    public enum CaptureStanding { Started,
            Protected,
            Recorded,
            StopRequested,
            Retired,
            Owed,
            Degraded,
            Refused,
            Expired,
            Cancelled,
            FinishingFailureTail }

    public enum WindowDecisionKind { Release, Window, Unestablished }

    public sealed class ProtectionSpec
    {
        public ProtectionSpec(
            ObservationTime from,
            TimeSpan cap, bool permitsTerminalWindow = false)
        {
            From = from;
            Cap = cap;
            PermitsTerminalWindow = permitsTerminalWindow;
        }
        public ObservationTime From { get; }
        public TimeSpan Cap { get; }
        public bool PermitsTerminalWindow { get; }
    }

    public sealed class WindowDecision
    {
        public WindowDecision(
            WindowDecisionKind kind,
            ObservationTime from,
            ObservationTime to,
            bool clamped, bool endAnchored = false)
        {
            Kind = kind;
            From = from;
            To = to;
            Clamped = clamped;
            EndAnchored = endAnchored;
        }
        public WindowDecisionKind Kind { get; }
        public ObservationTime From { get; }
        public ObservationTime To { get; }
        public bool Clamped { get; }
        public bool EndAnchored { get; }
    }

    public sealed class VerificationStillImage
    {
        public VerificationStillImage(ObservedSession session, ObservationTime observed,
            ImmutableArray<byte> jpeg, GapKind? absence = null)
        { Session = session; Observed = observed; Jpeg = jpeg; Absence = absence; }
        public ObservedSession Session { get; }
        public ObservationTime Observed { get; }
        public ImmutableArray<byte> Jpeg { get; }
        public GapKind? Absence { get; }
    }

    public sealed class VerificationStillNeed
    {
        public VerificationStillNeed(CommandReference command, EvidenceObligation obligation,
            BoundaryPhase phase, ObservationTime ending)
        { Command = command; Obligation = obligation; Phase = phase; Ending = ending; }
        public CommandReference Command { get; }
        public EvidenceObligation Obligation { get; }
        public BoundaryPhase Phase { get; }
        public ObservationTime Ending { get; }
    }

    public sealed class CaptureAnswer
    {
        public CaptureAnswer(
            CaptureStanding standing,
            CaptureClosure closure,
            RecordFault fault,
            string reason)
            : this(standing, closure, fault, reason, null) { }

        public CaptureAnswer(CaptureStanding standing, CaptureClosure closure, RecordFault fault, string reason,
            VerificationStillNeed stillNeed)
        {
            StillNeed = stillNeed;
            Standing = standing;
            Closure = closure;
            Fault = fault;
            Reason = reason;
        }
        public CaptureStanding Standing { get; }
        public CaptureClosure Closure { get; }
        public RecordFault Fault { get; }
        public string Reason { get; }
        public VerificationStillNeed StillNeed { get; }
    }
}
