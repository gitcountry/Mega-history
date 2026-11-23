//◆ Scope: Own capture start, command boundaries, nonblocking source stop and actual bounded retirement.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    public interface ICaptureControl
    {
        //◆ Duty:
        //◆   Actor:      Capture.
        //◆   Do:         Start resource sampling once for this execution and start frames only for frozen video or
        //◆               still obligations. Use executionCut for source lifetime and cut for request admission.
        //◆ BoundInference:
        //◆   From:       The capture start answer.
        //◆   Warrants:   Started means all requested sources run. Degraded leaves startup or frozen terms
        //◆               unestablished. Missing execution or repeat start is Refused. Expired or Cancelled means
        //◆               request admission ended.
        CaptureAnswer StartCapture(ActivationSnapshot activation, MonotonicCut executionCut, MonotonicCut cut,
            CancellationToken cancellation);
        //◆ Precondition:
        //◆   Requires:   Serialize command boundaries with RetireCapture.
        //◆   By:         The caller.
        //◆ Precondition: Supply the admitted explicit wait budget only at the Start boundary.
        CaptureAnswer RecordCommandBoundary(CommandReference command, BoundaryPhase phase, TriggerClass? triggerClass,
            bool verification, ObservationTime observed, MonotonicCut cut,
            CancellationToken cancellation, TimeSpan? admittedOperationBudget = null);
        //◆ Duty:
        //◆   Actor:      The row owner
        //◆   Do:         Complete the requested still once before permitting the next authored action.
        void CompleteVerificationStill(VerificationStillNeed need, VerificationStillImage image,
            MonotonicCut cut, CancellationToken cancellation);
        //◆ Precondition:
        //◆   Requires:   For a deadline, request nonblocking source stop first, then record its execution-boundary
        //◆               window, then retire.
        //◆   By:         Lifecycle.
        //◆ Duty:
        //◆   Actor:      Capture.
        //◆   Do:         Record a window for a recorded deadline, failed policy end or observed original boundary loss.
        //◆               Reference the already owned fact and use its observation. Admit it after stop until
        //◆               retirement, and refuse retired or never-started capture.
        //◆               Once frame stop is latched, keep the requested extent but select only through its cutoff
        //◆               and declare the rest missing. An unestablished cutoff makes the whole extent missing.
        //◆ Scope:
        //◆   Covers:     A window referencing the cause's identity.
        //◆   Excludes:   The original lifecycle fact and any authored command.
        //◆ BoundInference:
        //◆   From:       A repeat of the same cause while capture runs.
        //◆   Warrants:   Owed retains its unsettled original. Recorded returns the accepted window without rebuilding,
        //◆               borrowing or appending. Only an established non-append may be resubmitted, and success
        //◆               withdraws that loss.
        CaptureAnswer RecordExecutionBoundary(LifecycleFact cause, MonotonicCut cut, CancellationToken cancellation);
        //◆ Duty:
        //◆   Actor:      Capture.
        //◆   Do:         Stop resource sampling and request frame stop without Record I/O or collaborator join. Only
        //◆               the first live normal close may permit an already protected, still-future failure tail.
        //◆               Every forced close revokes it. A request before start closes admission.
        CaptureAnswer StopCaptureSources(ObservationTime sourceCutoff, bool permitFailureTail = false);
        //◆ Duty:
        //◆   Actor:      Capture.
        //◆   Do:         Join sources and commit CaptureClosed. Keep unestablished gaps or member losses Owed and retry
        //◆               the existing pass with the same terminal. Permit cleanup only after confirmed custody end.
        //◆ BoundInference:
        //◆   From:       FinishingFailureTail.
        //◆   Warrants:   An accepted terminal stands and a protected tail is still due. The caller keeps the browser
        //◆               open and rechecks through existing ending progress.
        //◆ BoundInference:
        //◆   From:       Degraded with Unestablished and no closure.
        //◆   Warrants:   The sources joined and the Record course can no longer establish the end of an Evidence
        //◆               append, so no retry of this capture's named work can settle. Fresh admission is closed. No
        //◆               closure is appended or presented, nothing is completed, no frame is reclaimed and no
        //◆               membership row is inferred. The caller needs its own Record witness to rely on this answer.
        //◆   LeavesOpen: Every unsettled membership row, a held tail and whether that course can ever be repaired.
        //◆ Scope:
        //◆   Covers:     Capture closure.
        //◆   Excludes:   Job formation, owned by Recovery. Permanent inability, established by Record alone.
        CaptureAnswer RetireCapture(TerminalSnapshot terminal, ObservationTime sourceCutoff, MonotonicCut cut,
            CancellationToken cancellation, ObservationTime frameDecisionObserved = null);
    }

    public interface ITemporaryFrameCleanup
    {
        //◆ Precondition:
        //◆   Requires:   Establish prior native retirement and supply exact promised membership.
        //◆   By:         The later writer.
        //◆ Duty:
        //◆   Actor:      Capture cleanup.
        //◆   Do:         Retain the exact promised set and leave the execution folder intact.
        CaptureAnswer RemoveUnpromisedFrames(ActivationSnapshot activation, ImmutableArray<FrameReference> promised,
            MonotonicCut cut, CancellationToken cancellation);
    }
}
