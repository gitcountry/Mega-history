//◆ Own the exact native encode/decode attempt, scratch access and bounded physical retirement.
//◆ Best-known arts: explicit resource ownership; immutable verification hold; callback and thread join.
//◇ Minimal sufficiency: one native attempt and scoped files replace catalog reads or a managed-memory estimate system.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal interface IEncoder
    {
        //◆ A lapsed wait retains the same acting job and late answer; another job is Busy until actual retirement.
        EncodeOutcome Begin(EncodeJob job, MonotonicCut cut, CancellationToken cancellation, out IEncodeSession session);
        //◆ Validate scratch or exact final-output scope against configured roots, binding, job and attempt.
        //◆ Hold write/delete denial from hash and profile parsing through native decode; never hash A and decode B.
        DecodeBackOutcome DecodeBack(VideoDecodeTarget target, int expectedFrames, MonotonicCut cut,
            CancellationToken cancellation);
        CleanupOutcome RemoveScratch(string scratchLocator, MonotonicCut cut, CancellationToken cancellation);
        void PrepareScratchRoot(MonotonicCut cut, CancellationToken cancellation);
        //◆ Retired requires native calls, callbacks and context teardown complete AND the actual owner thread joined.
        //◆ Owed retains all custody and exclusion; no closing flag or cancellation substitutes for join.
        EncoderRetirement Retire(MonotonicCut cut, CancellationToken cancellation);
    }

    internal enum EncoderRetirementStatus { Retired, Owed, Expired }

    internal sealed class EncoderRetirement
    {
        internal EncoderRetirement(EncoderRetirementStatus status, EncodeJob acting) { Status = status; Acting = acting; }
        internal EncoderRetirementStatus Status { get; }
        internal EncodeJob Acting { get; }
    }
    internal interface IEncodeSession
    {
        EncodeSlice EncodeFor(TimeSpan slice, MonotonicCut cut, CancellationToken cancellation);
        EncodeOutcome Finalize(MonotonicCut cut, CancellationToken cancellation);
        EncodeOutcome Abandon(MonotonicCut cut, CancellationToken cancellation);
    }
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
        internal string NativeCall { get; }
        internal int? NativeHResult { get; }
    }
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
        internal string NativeCall { get; }
        internal int? NativeHResult { get; }
    }
}
