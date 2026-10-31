//◆ Capture protection, source-stop request and actual retirement standings.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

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
            Cancelled }

    public enum WindowDecisionKind { Release, Window, Unestablished }

    public sealed class ProtectionSpec
    {
        public ProtectionSpec(
            ObservationTime from,
            TimeSpan cap)
        {
            From = from;
            Cap = cap;
        }
        public ObservationTime From { get; }
        public TimeSpan Cap { get; }
    }

    public sealed class WindowDecision
    {
        public WindowDecision(
            WindowDecisionKind kind,
            ObservationTime from,
            ObservationTime to,
            bool clamped)
        {
            Kind = kind;
            From = from;
            To = to;
            Clamped = clamped;
        }
        public WindowDecisionKind Kind { get; }
        public ObservationTime From { get; }
        public ObservationTime To { get; }
        public bool Clamped { get; }
    }

    public sealed class CaptureAnswer
    {
        public CaptureAnswer(
            CaptureStanding standing,
            CaptureClosure closure,
            RecordFault fault,
            string reason)
        {
            Standing = standing;
            Closure = closure;
            Fault = fault;
            Reason = reason;
        }
        public CaptureStanding Standing { get; }
        public CaptureClosure Closure { get; }
        public RecordFault Fault { get; }
        public string Reason { get; }
    }
}
