//◆ Own native temporary frame writes and selective later-writer cleanup.
//◆ Best-known arts: bounded native ownership; validated contained paths; join before release.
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
        FrameWriteAnswer Write(ExecutionBinding binding,
            FrameOffer frame,
            byte[] validatedWriteBuffer,
            MonotonicCut cut,
            CancellationToken cancellation);
        CaptureAnswer RemoveUnpromised(ActivationSnapshot activation, ImmutableArray<FrameReference> promised,
            MonotonicCut cut, CancellationToken cancellation);
        CaptureAnswer Finish(MonotonicCut cut, CancellationToken cancellation);
    }
}
