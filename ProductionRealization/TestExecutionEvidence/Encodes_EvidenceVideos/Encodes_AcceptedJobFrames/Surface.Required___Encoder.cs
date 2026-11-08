//◆ Own the exact native encode/decode attempt, scratch access and bounded physical retirement.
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
        //◆ A lapsed wait retains the same acting job and late answer; another job is Busy until actual retirement.
        EncodeOutcome Begin(EncodeJob job, MonotonicCut cut, CancellationToken cancellation, out IEncodeSession session);
        //◆ Establishes, and promises, only what reading the named bytes can establish:
        //◆  - the target's root is the configured source root, its execution is an admitted contained name, and
        //◆    its activation, merged job and attempt are all named;
        //◆  - the resolved file lies strictly inside the configured scope for its Location (VideoDecodeTarget
        //◆    states the two locator representations). Absolute, drive-relative, rooted-relative, stream and
        //◆    traversal forms are refused before any path is built, and no process current directory is consulted;
        //◆  - write/delete denial binds hashing, container parsing and native decode to ONE held content, across
        //◆    every resumption of an unfinished verification, so it never hashes A and decodes B;
        //◆  - the whole admitted tuple - root, folded execution, activation, job, attempt, location, resolved path
        //◆    and expected count - owns the retained work. The same path under another tuple can neither borrow
        //◆    pending work nor receive a completed answer.
        //◆ Caller obligation: select the exact candidate of the accepted job and attempt - scratch from that
        //◆  job's own retained ScratchLocator, publication from the publication or recovery course's own selected
        //◆  output path. A retry must not rebind either to a new path.
        //◆ Expressly NOT promised: that the returned bytes were historically produced by the named job and
        //◆  attempt. Two same-shaped videos of one execution are indistinguishable to a reader of bytes, so a
        //◆  mistaken or hostile same-execution relabelling is not detected here. The answer reports observed
        //◆  bytes, binding, count and timing; it commits no completion and permits no input deletion. End-to-end
        //◆  job and publication attribution stays with the accepting, publication and recovery owners.
        DecodeBackOutcome DecodeBack(VideoDecodeTarget target, int expectedFrames, MonotonicCut cut,
            CancellationToken cancellation);
        CleanupOutcome RemoveScratch(string scratchLocator, MonotonicCut cut, CancellationToken cancellation);
        void PrepareScratchRoot(MonotonicCut cut, CancellationToken cancellation);
        //◆ Retired requires native calls, callbacks and context teardown complete AND the actual owner thread joined.
        //◆ Owed retains all custody and exclusion; no closing flag or cancellation substitutes for join.
        //◆ This is the FULL-OWNER end, distinct from a job session's own terminal answer: it closes
        //◆  admission for good and is not a way to recycle the retired instance. It is also what a caller must
        //◆  reach when it will not drive an unfinished live session to its own terminal answer.
        EncoderRetirement Retire(MonotonicCut cut, CancellationToken cancellation);
    }

    internal enum EncoderRetirementStatus { Retired, Owed, Expired, Failed }

    internal sealed class EncoderRetirement
    {
        internal EncoderRetirement(EncoderRetirementStatus status, EncodeJob acting) { Status = status; Acting = acting; }
        internal EncoderRetirementStatus Status { get; }
        internal EncodeJob Acting { get; }
    }
    //◆ Terminal promise of one JOB session, and the caller obligation that goes with it.
    //◆ A returned Finalized, Abandoned, Failed or StartupFailed is an ENDED job session: this session's
    //◆  writer, sample and frame resources are released and the native owner's live-session slot is free, so the
    //◆  same owner may admit a DISTINCT job without a full-owner Retire.
    //◆ An escaped or uncertain cleanup never answers one of those clean terminal facts. It throws, or stays
    //◆  Unfinished, and keeps its custody; a retained uncertainty is observable and is not cleared by observing
    //◆  it. Nothing but an actual terminal answer ends a session.
    //◆ The owner's idle thread and platform context stay owned after a job ends, until a full-owner Retire
    //◆  joins them. That idle context is not active encoding and does not by itself hold the encoder exclusion
    //◆  once a job has actually finalized.
    //◆ Caller obligation: a live session that stops being resumed must be driven to an actual terminal
    //◆  answer through Abandon, or its native owner must be fully retired. An expired cut, a cancelled token or a
    //◆  dropped reference is not cleanup and ends nothing.
    internal interface IEncodeSession
    {
        EncodeSlice EncodeFor(TimeSpan slice, MonotonicCut cut, CancellationToken cancellation);
        EncodeOutcome Finalize(MonotonicCut cut, CancellationToken cancellation);
        EncodeOutcome Abandon(MonotonicCut cut, CancellationToken cancellation);
    }
    //◆ Unresumable is this SESSION's own observation about itself and nothing else: a fault it already
    //◆  established refuses every later slice and every finalize of it, so this exact session can produce no
    //◆  more output, whatever the cause was. It is NOT in the ENDED list above: the session is still live, still
    //◆  holds this owner's live-session slot, and its ending is still owed through Abandon.
    //◆ It states nothing about the accepted media, claims no irrecoverable transformation, and promises nothing
    //◆  about a later attempt of the same job on a fresh session. Unavailable keeps its own meaning: a refusal
    //◆  this session did not latch, which the SAME session may still get past.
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
    //◆ Decoded: a completed read, at most the expected frames, with its samples and timescale
    //◆  established. Undecodable: a positive container contradiction, or an actually read container that
    //◆  counted zero samples - never a synthetic zero-frame answer. Unavailable: no content verdict; a
    //◆  read, materialization or provider/resource failure, including a failed owner thread that leaves the
    //◆  file unread. Expired: the cut or token had already ended before any read. ExcessSamples: the file
    //◆  holds more samples than expected. Unfinished: the cut lapsed while the read acted, or its reply
    //◆  arrived after the cut ended; only the independently established binding is kept, nothing else. Busy:
    //◆  no admitted answer from this attempt, because another key's work or session is held, or this owner is closing.
    //◆  It promises no time at which this instance becomes free.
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
        //◆ What actually failed, when something did, and nothing beyond it. For a Media Foundation call
        //◆  these are that call's own name and its HRESULT. For the owner's own file access - which is not a
        //◆  native call - they are the file operation that did not complete, named after the prefix
        //◆  "managed file I/O: ", carrying that exception's own HResult; a sharing refusal on the read open
        //◆  therefore arrives against that operation with HResult 0x80070020, whose low word is Win32 32.
        //◆ Both are null when the answer rests on no failure at all, which is an absence and not an unknown.
        internal string NativeCall { get; }
        internal int? NativeHResult { get; }
    }
}
