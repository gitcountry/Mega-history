//◆ Own native temporary frame writes, one rolling frame removal and selective later-writer cleanup.
//◆ Best-known arts: bounded native ownership; validated contained paths; idempotent delete; join before release.
//◇ Minimal sufficiency: ordinary files and exact promised membership replace transfer tokens and whole-folder deletion.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.BrowserAutomation.Operates_BrowserSessions;
namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    internal interface ITemporaryFrames
    {
        //◆ Bound length before one copy; pure framing and this write use that same owned stable buffer.
        //◆ Unfinished retains its buffer/native custody until Finish, not a second immutable-to-array copy.
        //◆ representedObservation is the caller's once-derived local sample point for this frame, so the written
        //◆  reference and the caller's own refusal summary state one rule; the offer's own image provenance
        //◆  stays untouched beside it.
        FrameWriteAnswer Write(ExecutionBinding binding,
            FrameOffer frame,
            ObservationTime representedObservation,
            byte[] validatedWriteBuffer,
            MonotonicCut cut,
            CancellationToken cancellation);
        //◆ Remove exactly this one frame's own file, which is how rolling eviction bounds temporary capture.
        //◆  Retired is the established absence that alone frees its capacity; Degraded leaves the absence
        //◆  unestablished; Expired or Cancelled submitted nothing; Refused rejects the request. The path comes
        //◆  from the frame's own sequence by this unit's naming rule, never from a supplied path.
        //◆ Precondition: the caller has already excluded this frame from selection and protection. Nothing
        //◆  promised, uncertain or protected, and no separately retained still, is ever named here.
        CaptureAnswer Remove(ExecutionBinding binding, FrameReference frame, MonotonicCut cut,
            CancellationToken cancellation);
        CaptureAnswer RemoveUnpromised(ActivationSnapshot activation, ImmutableArray<FrameReference> promised,
            MonotonicCut cut, CancellationToken cancellation);
        CaptureAnswer Finish(MonotonicCut cut, CancellationToken cancellation);
    }
}
