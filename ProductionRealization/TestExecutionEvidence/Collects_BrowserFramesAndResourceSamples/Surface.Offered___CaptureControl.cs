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
        CaptureAnswer StartCapture(ActivationSnapshot activation, MonotonicCut executionCut, MonotonicCut cut,
            CancellationToken cancellation);
        CaptureAnswer RecordCommandBoundary(CommandReference command, BoundaryPhase phase, TriggerClass? triggerClass,
            bool verification, TimeSpan lineTimeout, ObservationTime observed, MonotonicCut cut,
            CancellationToken cancellation);
        //◆ Request-only and nonblocking; no record I/O, collaborator join, expired cut or cancellation can postpone
        //◆ stop.
        CaptureAnswer StopCaptureSources(ObservationTime sourceCutoff);
        //◆ Join sources; commit CaptureClosed before merged jobs. Owed or unconfirmed custody never permits deletion.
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
