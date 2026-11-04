//◆ Own capture start, command boundaries, nonblocking source stop and actual bounded retirement.
//◆ Best-known arts: explicit lifetime; immutable observed facts; commit before reclamation.
//◇ Minimal sufficiency: one original uncertain value replaces producer registries, batches and queue platforms.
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
    public interface ICaptureControl
    {
        //◆ Start once for this execution: resource sampling always; frames only for frozen video/still obligations.
        //◆ Started means all requested sources run; Degraded means requested startup or frozen terms are unestablished.
        //◆ Refused means missing execution or repeat start; Expired/Cancelled means call admission ended.
        //◆ executionCut is the sources' lifetime; cut is this request's admission budget.
        CaptureAnswer StartCapture(ActivationSnapshot activation, MonotonicCut executionCut, MonotonicCut cut,
            CancellationToken cancellation);
        //◆ The caller serializes command boundaries with RetireCapture.
        CaptureAnswer RecordCommandBoundary(CommandReference command, BoundaryPhase phase, TriggerClass? triggerClass,
            bool verification, TimeSpan lineTimeout, ObservationTime observed, MonotonicCut cut,
            CancellationToken cancellation);
        //◆ Record the evidence window of an execution-level boundary that belongs to no authored command: a
        //◆ recorded deadline or an actually observed original boundary loss. It records a WINDOW, never the
        //◆ lifecycle fact itself, and references that fact's own already-owned Identity rather than minting a
        //◆ cause or fabricating a command. The observed time is the cause's own, so there is no second
        //◆ parameter that could disagree with it.
        //◆ Caller obligation (Lifecycle owns this ordering): request the nonblocking source stop first for a
        //◆ deadline, then this, then retirement. A stopped-but-unretired capture still admits this window; a
        //◆ retired or never-started capture refuses truthfully rather than recording late footage.
        //◆ Repeating ONE cause while the capture runs is safe for a caller whose own acknowledgement was lost:
        //◆ that cause's window is answered from what it already is, Owed while unsettled and Recorded once
        //◆ accepted, and neither repeat rebuilds its extent, re-borrows frames or appends a second time. Only
        //◆ after an original that settled as not appended does a repeat build and submit it again, and one
        //◆ that lands withdraws that loss. This is idempotence while the capture runs only: after retirement
        //◆ the refusal above governs, because a closed capture is not reopened to re-answer anything.
        CaptureAnswer RecordExecutionBoundary(LifecycleFact cause, MonotonicCut cut, CancellationToken cancellation);
        //◆ Request-only and nonblocking; no record I/O, collaborator join, expired cut or cancellation can postpone
        //◆ stop.
        //◆ A stop before start closes admission for this capture.
        CaptureAnswer StopCaptureSources(ObservationTime sourceCutoff);
        //◆ Join sources and commit CaptureClosed. Recovery forms jobs from it. Unconfirmed custody forbids deletion.
        //◆ Owed includes unestablished gaps or member losses. Retry on the existing pass with the same terminal.
        CaptureAnswer RetireCapture(TerminalSnapshot terminal, ObservationTime sourceCutoff, MonotonicCut cut,
            CancellationToken cancellation);
    }

    public interface ITemporaryFrameCleanup
    {
        //◆ Only after prior native retirement; retain exact promised membership, never delete an entire execution
        //◆ folder.
        CaptureAnswer RemoveUnpromisedFrames(ActivationSnapshot activation, ImmutableArray<FrameReference> promised,
            MonotonicCut cut, CancellationToken cancellation);
    }
}
