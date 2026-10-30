//◆ Native encode into scratch in bounded slices, decode back for the content binding, scratch-root provision
//◆  and scratch removal.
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
    //◆ The native encode/decode owner thread. Each encoder instance owns one dedicated thread on which
    //◆  it creates, operates and tears down its native context (its COM initialization balanced on that thread). A
    //◆  caller's cut bounds the caller's wait only: when it lapses while a native call still acts, the call answers
    //◆  Unfinished and the call continues on that thread; a later call for the same job resumes it, any other job
    //◆  answers Busy (the job stays Pending, EncoderBusy). Late completion is retained for the same job, never
    //◆  applied to another. The physical retirement (Owed until the call returns) and the scratch cleanup duty stay
    //◆  separate facts; a host exits only on Retired (Runs_RuntimeCommands), so a held call keeps it alive.
    internal interface IEncoder
    {
        //◆ Creates the native sink in scratch; the session is returned only when Started. One opening's
        //◆  immutable result is retained through lapsed waits and consumed only by its admitted matching return.
        //◆  Partial cleanup uncertainty keeps its actual owner and escaped failure; retirement remains Owed.
        EncodeOutcome Begin(EncodeJob job, MonotonicCut cut, CancellationToken cancellation, out IEncodeSession session);
        DecodeBackOutcome DecodeBack(string scratchLocator, int expectedFrames, MonotonicCut cut, CancellationToken cancellation);
        //◆ Removed: this call deleted the file and its absence was then established; AlreadyAbsent: a
        //◆  successful query found no file before any deletion; Remaining: anything else, the file kept or unknown.
        CleanupOutcome RemoveScratch(string scratchLocator, MonotonicCut cut, CancellationToken cancellation);
        //◆ Attempts to provide the encoder's scratch root before sampling the volume a session will write
        //◆  on. Creates only that leaf, never a missing ancestor or a job's scratch, and only after an established
        //◆  not-found query while the cut and token remain open. A denied or failed query is unknown, not absence.
        //◆  No result promises existence or readable storage: the following disk sample supplies that actual fact.
        //◆  Runs on the caller's thread, not gated by Retire; storage work is not cut-bounded once submitted.
        void PrepareScratchRoot(MonotonicCut cut, CancellationToken cancellation);
        //◆ Retired only after every admitted encode/decode owner-thread call returned and its context
        //◆  was torn down on that thread. Owed while a call acts or a submitted teardown has not established release;
        //◆  never Retired while an admitted call may act. Construction creates no native context; the first session
        //◆  creates it. Caller-thread storage operations retain their separate actual completion duty. Retired does
        //◆  not certify a physical Thread.Join.
        EncoderRetirement Retire(MonotonicCut cut, CancellationToken cancellation);
    }

    internal enum EncoderRetirementStatus { Retired, Owed, Expired }

    internal sealed class EncoderRetirement
    {
        internal EncoderRetirement(EncoderRetirementStatus status, JobRef acting) { Status = status; Acting = acting; }
        internal EncoderRetirementStatus Status { get; }
        internal JobRef Acting { get; }
    }

    //◆ One native encode, returned by IEncoder.Begin and driven by EncodingAttempt (its EncodeJobSlot
    //◆  remembers it) until its finalization or abandonment answers. Each slice is bounded, so between slices
    //◆  EncodingAttempt can sample the machine and pause cooperatively (start or resume below the start percent, pause
    //◆  at or above the pause percent).
    internal interface IEncodeSession
    {
        //◆ Reads the job's frame bytes as this slice needs them, through Maintains_EvidenceInventory's ReadPayload with
        //◆  the job's binding; the job holds references only.
        EncodeSlice EncodeFor(TimeSpan slice, MonotonicCut cut, CancellationToken cancellation);
        EncodeOutcome Finalize(MonotonicCut cut, CancellationToken cancellation);
        EncodeOutcome Abandon(MonotonicCut cut, CancellationToken cancellation);
    }

    //◆ Failed is an established contradiction/refusal under the frozen operation/representation,
    //◆  including actual initial configured-format rejection after clean ending. Unavailable is current operation
    //◆  inability, never permanence or clean release. Finalized/Abandoned/Failed END outcomes require joined cleanup;
    //◆  a failed slice still requires Abandon. Unfinished/unknown cleanup retains the actual owner.
    internal enum EncodeStatus { Started, Finalized, Abandoned, Failed, StartupFailed, Expired, Unfinished, Busy, Unavailable }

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
        //◆ When present, paired actual Native.Check operation observation only; managed/unknown failures
        //◆  leave both absent. Process-local diagnosis, not permanent failure or public/durable inventory data.
        internal string NativeCall { get; }
        internal int? NativeHResult { get; }
    }

    //◆ ExcessSamples: the file holds more than expectedFrames samples; reading stopped at expectedFrames +
    //◆  1, so an unbounded file is never fully decoded before its length is judged.
    internal enum DecodeBackStatus { Decoded, Undecodable, Unavailable, Expired, ExcessSamples, Unfinished, Busy }

    //◆ one decoded sample's container presentation time and duration, in the container's own timescale
    //◆  units, in order.
    internal sealed class DecodedSample
    {
        internal DecodedSample(long presentation, long duration) { Presentation = presentation; Duration = duration; }
        internal long Presentation { get; }
        internal long Duration { get; }
    }

    //◆ TimescaleHz is the container's reported media timescale (units per second), read from the file,
    //◆  never assumed. EncodeTimeline compares Samples with the submitted timeline quantized to that timescale; the
    //◆  rounding the real Media Foundation MP4 sink applies is the provider observation stated at
    //◆  EncodeTimeline.Compare with its scope, rechecked by this unit's real-sink case on each test run.
    internal sealed class DecodeBackOutcome
    {
        internal DecodeBackOutcome(DecodeBackStatus status, int decodedFrames, ContentBinding binding, ImmutableArray<DecodedSample> samples, long timescaleHz, string nativeCall = null, int? nativeHResult = null) { Status = status; DecodedFrames = decodedFrames; Binding = binding; Samples = samples; TimescaleHz = timescaleHz; NativeCall = nativeCall; NativeHResult = nativeHResult; }
        internal DecodeBackStatus Status { get; }
        internal int DecodedFrames { get; }
        internal ContentBinding Binding { get; }
        internal ImmutableArray<DecodedSample> Samples { get; }
        internal long TimescaleHz { get; }
        //◆ Paired actual Native.Check observation only; neither a synthetic stream flag nor managed
        //◆  operation failure supplies a native call/HRESULT, and none of these facts declares permanence.
        internal string NativeCall { get; }
        internal int? NativeHResult { get; }
    }
}
