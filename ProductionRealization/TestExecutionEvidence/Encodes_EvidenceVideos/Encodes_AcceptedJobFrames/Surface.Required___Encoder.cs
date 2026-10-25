// ◆ Native encode into scratch in bounded slices, decode back for the content binding, and scratch removal.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal interface IEncoder
    {
        // [Constraint] Creates the native sink in scratch; the session is returned through `session` only when Started.
        EncodeStatus Begin(EncodeJob job, MonotonicCut cut, CancellationToken cancellation, out IEncodeSession session);
        DecodeBackOutcome DecodeBack(string scratchLocator, int expectedFrames, MonotonicCut cut, CancellationToken cancellation);
        bool RemoveScratch(string scratchLocator, MonotonicCut cut, CancellationToken cancellation);
        // [Constraint] Retired only after every native call this encoder admitted has returned and its native context
        //   was torn down on the encoder's own native thread; Owed while one still acts, then Retired once it returned
        //   (never Retired while one may still act); abandons no call. Construction creates no native context; the
        //   first session creates it.
        EncoderRetirement Retire(MonotonicCut cut, CancellationToken cancellation);
    }

    // [Constraint] the native owner thread. Each encoder instance owns one dedicated thread on which it creates,
    //   operates and tears down its native context (its COM initialization balanced on that thread). A caller's cut
    //   bounds the caller's wait only: when it lapses while a native call still acts, the call answers Unfinished and
    //   the call continues on that thread; a later call for the same job resumes it, any other job answers Busy (the
    //   job stays Pending, EncoderBusy). Late completion is retained for the same job, never applied to another. The
    //   physical retirement (Owed until the call returns) and the scratch cleanup duty stay separate facts; a host
    //   exits only on Retired (Runs_RuntimeCommands), so a held call keeps it alive.
    internal enum EncoderRetirementStatus { Retired, Owed, Expired }

    internal sealed class EncoderRetirement
    {
        internal EncoderRetirement(EncoderRetirementStatus status, JobRef acting) { Status = status; Acting = acting; }
        internal EncoderRetirementStatus Status { get; }
        internal JobRef Acting { get; }
    }

    // [Constraint] One native encode, returned by IEncoder.Begin and driven by EncodingAttempt (its EncodeJobSlot
    //   remembers it) until its finalization or abandonment answers. Each slice is bounded, so between slices
    //   EncodingAttempt can sample the machine and pause cooperatively (start or resume below the start percent, pause
    //   at or above the pause percent).
    internal interface IEncodeSession
    {
        EncodeSlice EncodeFor(TimeSpan slice, MonotonicCut cut, CancellationToken cancellation);
        EncodeOutcome Finalize(MonotonicCut cut, CancellationToken cancellation);
        EncodeOutcome Abandon(MonotonicCut cut, CancellationToken cancellation);
    }

    internal sealed class EncodeJob
    {
        internal EncodeJob(ExecutionBinding binding, JobRef job, ImmutableArray<JobWindow> windows, VideoSpecification specification, CaptureTerms capture, string scratchLocator) { Binding = binding; Job = job; Windows = windows; Specification = specification; Capture = capture; ScratchLocator = scratchLocator; }
        // [Constraint] ProcessVideoRequest.Grant.Binding copied unchanged by EncodingAttempt; the encoder uses it only
        //   for ReadPayload of this job's frame references. Its ExecutionId must equal the job's and every frame
        //   item's, otherwise nothing is read. A session belongs to this exact binding and job: another binding or
        //   attempt never inherits its acting call or late completion because the job id matches.
        internal ExecutionBinding Binding { get; }
        internal JobRef Job { get; }
        // [Constraint] the job's accepted windows unchanged (From, To, Clamped and frames with their occurrences), from
        //   the JobSummary. Within a window frames are ordered by ReceiptTick; each frame is shown until the next
        //   frame's ReceiptTick, the last until the window's decided To; the window is clipped to [From, To] and no
        //   frame is fabricated, so equal last frame times in windows with different ends give different final
        //   durations (REQ-027 actual elapsed duration). Held frames stay marked and gaps between windows stay explicit
        //   segments. Each known Missing envelope is visibly disclosed over the frames it overlaps without
        //   hiding/fabricating them or claiming an exact hole; an unestablished extent is disclosed for the whole
        //   window without a guessed position. The encoder owns the presentation. Bytes are read through
        //   Maintains_EvidenceInventory's ReadPayload as the slices need them; the job holds references only.
        internal ImmutableArray<JobWindow> Windows { get; }
        internal VideoSpecification Specification { get; }
        // [Constraint] the accepted job's frozen CaptureTerms, copied by EncodingAttempt from the policy the job was
        //   accepted under: each frame item must be at most MaxJpegBytes and decode to at most FrameWidth x
        //   FrameHeight, both checked before any decoded image is allocated.
        internal CaptureTerms Capture { get; }
        internal string ScratchLocator { get; }
    }

    internal enum EncodeStatus { Started, Finalized, Abandoned, Failed, StartupFailed, Expired, Unfinished, Busy }

    internal sealed class EncodeSlice
    {
        internal EncodeSlice(EncodeStatus status, int framesWritten, bool allFramesWritten) { Status = status; FramesWritten = framesWritten; AllFramesWritten = allFramesWritten; }
        internal EncodeStatus Status { get; }
        internal int FramesWritten { get; }
        internal bool AllFramesWritten { get; }
    }

    internal sealed class EncodeOutcome
    {
        internal EncodeOutcome(EncodeStatus status, string scratchLocator, string failure) { Status = status; ScratchLocator = scratchLocator; Failure = failure; }
        internal EncodeStatus Status { get; }
        internal string ScratchLocator { get; }
        internal string Failure { get; }
    }

    // [Constraint] ExcessSamples: the file holds more than expectedFrames samples; reading stopped at expectedFrames +
    //   1, so an unbounded file is never fully decoded before its length is judged.
    internal enum DecodeBackStatus { Decoded, Undecodable, Unavailable, Expired, ExcessSamples, Unfinished, Busy }

    // [Constraint] one decoded sample's container presentation time and duration, in the container's own timescale
    //   units, in order.
    internal sealed class DecodedSample
    {
        internal DecodedSample(long presentation, long duration) { Presentation = presentation; Duration = duration; }
        internal long Presentation { get; }
        internal long Duration { get; }
    }

    // [Constraint] TimescaleHz is the container's reported media timescale (units per second), read from the file,
    //   never assumed. EncodeTimeline compares Samples with the submitted timeline quantized to that timescale; the
    //   rounding the real Media Foundation MP4 sink applies is the provider observation stated at
    //   EncodeTimeline.Compare with its scope, rechecked by this unit's real-sink case on each test run.
    internal sealed class DecodeBackOutcome
    {
        internal DecodeBackOutcome(DecodeBackStatus status, int decodedFrames, ContentBinding binding, ImmutableArray<DecodedSample> samples, long timescaleHz) { Status = status; DecodedFrames = decodedFrames; Binding = binding; Samples = samples; TimescaleHz = timescaleHz; }
        internal DecodeBackStatus Status { get; }
        internal int DecodedFrames { get; }
        internal ContentBinding Binding { get; }
        internal ImmutableArray<DecodedSample> Samples { get; }
        internal long TimescaleHz { get; }
    }
}
