//◆ Exact selected frame membership and native temporary-write custody.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    public enum ProtectionStanding { Protected, Selected, Released, Unresolved, Refused, EvictionClosed }

    public enum FrameWriteStanding { Written, Unfinished, Failed }

    public sealed class ProtectionAnswer
    {
        public ProtectionAnswer(
            ProtectionStanding standing,
            string reason)
        {
            Standing = standing;
            Reason = reason;
        }
        public ProtectionStanding Standing { get; }
        public string Reason { get; }
    }

    public sealed class WindowFrames
    {
        public WindowFrames(
            ProtectionStanding standing,
            ImmutableArray<FrameReference> frames,
            ImmutableArray<MissingExtent> missing)
        {
            Standing = standing;
            Frames = frames;
            Missing = missing;
        }
        public ProtectionStanding Standing { get; }
        public ImmutableArray<FrameReference> Frames { get; }
        public ImmutableArray<MissingExtent> Missing { get; }
    }

    public sealed class FrameWriteAnswer
    {
        public FrameWriteAnswer(
            FrameWriteStanding standing,
            FrameReference frame,
            string reason)
        {
            Standing = standing;
            Frame = frame;
            Reason = reason;
        }
        public FrameWriteStanding Standing { get; }
        public FrameReference Frame { get; }
        public string Reason { get; }
    }
}
