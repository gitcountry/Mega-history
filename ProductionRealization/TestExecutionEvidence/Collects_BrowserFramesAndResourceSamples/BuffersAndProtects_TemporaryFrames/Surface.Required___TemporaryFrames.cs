//◆ Scope: Own native temporary frame writes, one rolling frame removal and selective later-writer cleanup.
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.BrowserAutomation.Operates_BrowserSessions;
namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    internal interface ITemporaryFrames
    {
        //◆ Duty:
        //◆   Actor:      The caller.
        //◆   Do:         Bound length before the one copy and submit that same stable buffer to framing and the native
        //◆               write. Pass the once-derived local sample point without changing image provenance.
        //◆ BoundInference:
        //◆   From:       Unfinished.
        //◆   Warrants:   The native owner retains the buffer and custody until Finish.
        FrameWriteAnswer Write(ExecutionBinding binding,
            FrameOffer frame,
            ObservationTime representedObservation,
            byte[] validatedWriteBuffer,
            MonotonicCut cut,
            CancellationToken cancellation);
        FrameWriteAnswer WriteVerificationImage(ExecutionBinding binding, CommandReference command,
            VerificationStillImage image, byte[] validatedWriteBuffer, MonotonicCut cut,
            CancellationToken cancellation);
        //◆ Precondition:
        //◆   Requires:   Exclude the frame from selection and protection before asking for removal. Supply no promised,
        //◆               uncertain, protected or separately retained still frame.
        //◆   By:         The caller.
        //◆ Duty:
        //◆   Actor:      The native frame owner.
        //◆   Do:         Derive the stream path from its sequence or the verification image path from its own name.
        //◆ BoundInference:
        //◆   From:       The removal answer.
        //◆   Warrants:   Retired establishes absence and frees its capacity. Degraded leaves absence unestablished.
        //◆               Expired and Cancelled submit nothing. Refused rejects the request.
        CaptureAnswer Remove(ExecutionBinding binding, FrameReference frame, MonotonicCut cut,
            CancellationToken cancellation);
        CaptureAnswer RemoveUnpromised(ActivationSnapshot activation, ImmutableArray<FrameReference> promised,
            MonotonicCut cut, CancellationToken cancellation);
        CaptureAnswer Finish(MonotonicCut cut, CancellationToken cancellation);
    }
}
