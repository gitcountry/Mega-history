//◆ Scope: Own the exact native encode/decode attempt, scratch access and bounded physical retirement.
//◆ Best-known arts: explicit resource ownership; immutable verification hold; callback and thread join.
//◇ Minimal sufficiency: one native attempt and scoped files replace catalog reads or a managed-memory estimate system.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Binds_ContentBytes;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal interface IEncoder
    {
        //◆ BoundInference:
        //◆   From:       A lapsed Begin wait.
        //◆   Warrants:   The same acting job and its late answer remain held. Another job is Busy until actual
        //◆               retirement.
        EncodeOutcome Begin(EncodeJob job, MonotonicCut cut, CancellationToken cancellation, out IEncodeSession session);
        //◆ Precondition: The configured source root, a contained execution name, and the exact activation, merged job,
        //◆               attempt and locator form required by VideoDecodeTarget.
        //◆ Duty:
        //◆   Actor:      The caller.
        //◆   Do:         Select the exact accepted job and attempt's candidate. Use its retained scratch locator or the
        //◆               publication or recovery owner's selected output path, and reuse that path on retry.
        //◆ Invariant:    Write and delete denial binds hashing, container parsing and native decode to one held content
        //◆               across retries. Retained work belongs to the configured root, folded execution, activation,
        //◆               job, attempt, location, resolved path and expected count. A different tuple cannot inherit
        //◆               work or delivery.
        //◆ BoundInference:
        //◆   From:       A verification of the named file.
        //◆   Warrants:   The binding, count and timing observed for those bytes. The read records no durable completion
        //◆               and grants no authority to delete inputs.
        //◆   LeavesOpen: Which producer wrote those bytes.
        DecodeBackOutcome DecodeBack(VideoDecodeTarget target, int expectedFrames, MonotonicCut cut,
            CancellationToken cancellation);
        CleanupOutcome RemoveScratch(string scratchLocator, MonotonicCut cut, CancellationToken cancellation);
        void PrepareScratchRoot(MonotonicCut cut, CancellationToken cancellation);
        //◆ BoundInference:
        //◆   From:       Retired.
        //◆   Warrants:   The native calls, callbacks and context teardown completed and the actual owner thread joined.
        //◆               Admission is closed for the life of this owner.
        //◆ BoundInference:
        //◆   From:       Owed.
        //◆   Warrants:   The exact native custody and exclusion remain held. A closing flag or cancellation does not
        //◆               establish a join.
        //◆ Duty:
        //◆   Actor:      The caller.
        //◆   Do:         Retire the full owner if the live session will not be driven to an observed terminal answer.
        EncoderRetirement Retire(MonotonicCut cut, CancellationToken cancellation);
    }

    internal enum EncoderRetirementStatus { Retired, Owed, Expired, Failed }

    internal sealed class EncoderRetirement
    {
        internal EncoderRetirement(EncoderRetirementStatus status, EncodeJob acting) { Status = status; Acting = acting; }
        internal EncoderRetirementStatus Status { get; }
        internal EncodeJob Acting { get; }
    }
    //◆ BoundInference:
    //◆   From:       Finalized, Abandoned or Failed from a job session.
    //◆   Warrants:   The session's writer, sample and frame resources were released and its live-session slot is free.
    //◆               A distinct job can enter this owner before full-owner retirement.
    //◆ BoundInference:
    //◆   From:       StartupFailed before a session action enters the native queue.
    //◆   Warrants:   No session ending is established. The caller still owes a terminal answer or full retirement.
    //◆ BoundInference:
    //◆   From:       Escaped or uncertain cleanup.
    //◆   Warrants:   The session keeps custody. Cleanup uncertainty can escape or leave Unfinished, and observing it
    //◆               does not discharge it.
    //◆ Invariant:    The idle owner thread and context stay owned until full Retire. After actual session finalization
    //◆               that idle context by itself carries no encoder exclusion.
    //◆ Duty:
    //◆   When:       When the caller stops resuming a live session.
    //◆   Actor:      The live-session caller.
    //◆   Do:         Drive Abandon to an actual terminal answer or fully retire the native owner. Expiry, cancellation
    //◆               and dropping the reference cannot discharge cleanup.
    internal interface IEncodeSession
    {
        EncodeSlice EncodeFor(TimeSpan slice, MonotonicCut cut, CancellationToken cancellation);
        EncodeOutcome Finalize(MonotonicCut cut, CancellationToken cancellation);
        EncodeOutcome Abandon(MonotonicCut cut, CancellationToken cancellation);
    }
    //◆ BoundInference:
    //◆   From:       Unresumable.
    //◆   Warrants:   This session rejects further slices and finalization because it latched a fault. Its live slot
    //◆               stays held and Abandon remains owed.
    //◆   LeavesOpen: The standing of the accepted media and of a fresh attempt.
    //◆ BoundInference:
    //◆   From:       Unavailable.
    //◆   Warrants:   An unlatched refusal that the same session may get past.
    internal enum EncodeStatus { Started, Finalized, Abandoned, Failed, StartupFailed, Expired, Unfinished, Busy, Unavailable, Unresumable }

    internal sealed class EncodeSlice
    {
        internal EncodeSlice(EncodeStatus status, int framesWritten, bool allFramesWritten) { Status = status; FramesWritten = framesWritten; AllFramesWritten = allFramesWritten; }
        internal EncodeStatus Status { get; }
        internal int FramesWritten { get; }
        internal bool AllFramesWritten { get; }
    }

    internal sealed class EncodeOutcome
    {
        internal EncodeOutcome(EncodeStatus status, string scratchLocator, string failure, string nativeCall, int? nativeHResult) { Status = status; ScratchLocator = scratchLocator; Failure = failure; NativeCall = nativeCall; NativeHResult = nativeHResult; }
        internal EncodeStatus Status { get; }
        internal string ScratchLocator { get; }
        internal string Failure { get; }
        internal string NativeCall { get; }
        internal int? NativeHResult { get; }
    }
    //◆ BoundInference:
    //◆   From:       Decoded.
    //◆   Warrants:   A completed read established at most the expected frame count, its samples and timescale.
    //◆ BoundInference:
    //◆   From:       Undecodable.
    //◆   Warrants:   The container positively contradicts the rule, or an actual read counted zero samples.
    //◆ BoundInference:
    //◆   From:       Unavailable.
    //◆   Warrants:   A read, materialization, provider or resource failure, including a failed owner-thread start. No
    //◆               content verdict follows.
    //◆ BoundInference:
    //◆   From:       Expired.
    //◆   Warrants:   The cut or token ended before a read.
    //◆ BoundInference:
    //◆   From:       ExcessSamples.
    //◆   Warrants:   The held file contained more samples than expected.
    //◆ BoundInference:
    //◆   From:       Unfinished.
    //◆   Warrants:   The cut lapsed while work acted or before its answer arrived. Any established binding is kept with
    //◆               the exact internal verification. This answer carries no binding or content verdict.
    //◆ BoundInference:
    //◆   From:       Busy.
    //◆   Warrants:   Another key's work or session remains held, or the owner is closing. This answer establishes no
    //◆               time at which admission will reopen.
    internal enum DecodeBackStatus { Decoded, Undecodable, Unavailable, Expired, ExcessSamples, Unfinished, Busy }
    internal sealed class DecodedSample
    {
        internal DecodedSample(long presentation, long duration) { Presentation = presentation; Duration = duration; }
        internal long Presentation { get; }
        internal long Duration { get; }
    }
    internal sealed class DecodeBackOutcome
    {
        internal DecodeBackOutcome(DecodeBackStatus status, int decodedFrames, ContentBinding binding, ImmutableArray<DecodedSample> samples, long timescaleHz, string nativeCall = null, int? nativeHResult = null) { Status = status; DecodedFrames = decodedFrames; Binding = binding; Samples = samples; TimescaleHz = timescaleHz; NativeCall = nativeCall; NativeHResult = nativeHResult; }
        internal DecodeBackStatus Status { get; }
        internal int DecodedFrames { get; }
        internal ContentBinding Binding { get; }
        internal ImmutableArray<DecodedSample> Samples { get; }
        internal long TimescaleHz { get; }
        //◆ BoundInference:
        //◆   From:       A Media Foundation failure.
        //◆   Warrants:   The actual call name and HRESULT.
        //◆ BoundInference:
        //◆   From:       A managed file operation failed.
        //◆   Warrants:   The operation name starts with "managed file I/O: " and reports the exception's own HResult. A
        //◆               sharing refusal on read open carries 0x80070020, whose low word is Win32 32.
        //◆ BoundInference:
        //◆   From:       An answer established without a failed operation.
        //◆   Warrants:   Both cause fields are null, recording absence of an operation failure.
        internal string NativeCall { get; }
        internal int? NativeHResult { get; }
    }
}
