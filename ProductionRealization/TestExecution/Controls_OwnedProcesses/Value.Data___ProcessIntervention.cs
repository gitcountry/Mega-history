//◆ Scope:        Intervention and retirement answers keep observed, failed and unknown apart.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_OwnedProcesses
{
    public enum InterventionKind { Stop, Kill }

    public sealed class InterveneRequest
    {
        public InterveneRequest(ProcessRef process, InterventionKind kind, MonotonicCut cut) { Process = process; Kind = kind; Cut = cut; }
        public ProcessRef Process { get; }
        public InterventionKind Kind { get; }
        public MonotonicCut Cut { get; }
    }

    public enum InterventionStatus { Observed, Failed, Unknown, Refused, Expired, Cancelled }

    public sealed class InterveneResult
    {
        public InterveneResult(InterventionStatus status, ObservationTime exitObserved, OwnedRefusal refusal) { Status = status; ExitObserved = exitObserved; Refusal = refusal; }
        public InterventionStatus Status { get; }
        //◆ Invariant:    A UTC point with no clock domain (this box names no producing clock), so it orders nothing by
        //◆               itself.
        public ObservationTime ExitObserved { get; }
        public OwnedRefusal Refusal { get; }
    }

    public sealed class RetireOwnedRequest
    {
        public RetireOwnedRequest(OwnedScope scope, MonotonicCut cut) { Scope = scope; Cut = cut; }
        public OwnedScope Scope { get; }
        public MonotonicCut Cut { get; }
    }

    public enum RetireOwnedStatus { Retired, Owed, Expired, Cancelled, Unavailable }

    //◆ Invariant:    Retired: the box's acquisition activity ended and was joined (or never started), every requested
    //◆               scope cleanup was joined, every created process the box could not issue was observed ended and
    //◆               released, no acquisition acts and no unreleased temporary pin is held. Owed: any of these still
    //◆               acts or is not established.
    public enum AcquisitionRetirementStatus { Retired, Owed }

    //◆ Invariant:    Released establishes this pin's completed return after an observed exit. NoPin establishes no
    //◆               matching pin/claim here and says nothing about physical exit. Owed retains the exact pin; no
    //◆               permanent released-pin history.
    public enum ExitPinRelease { Released, NoPin, Owed, Expired, Cancelled }

    //◆ Invariant:    Owed includes a reserved acquisition before its native call returns a ProcessRef, a retained
    //◆               created process whose start identity could not be read, the scope's OwnedJob and its pins until
    //◆               each was observed ended and released, and a requested cleanup still acting. StillOwned lists the
    //◆               established references only; an empty list with Owed never establishes that the scope is settled.
    //◆               Expired and Cancelled end only the caller's wait: the cleanup its Retire requested goes on.
    public sealed class RetireOwnedResult
    {
        public RetireOwnedResult(RetireOwnedStatus status, ImmutableArray<ProcessRef> stillOwned) { Status = status; StillOwned = stillOwned; }
        public RetireOwnedStatus Status { get; }
        public ImmutableArray<ProcessRef> StillOwned { get; }
    }
}
