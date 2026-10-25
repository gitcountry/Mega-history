// ◆ The next storage step FrameReservations hands ProtectedFrameBuffer: an offer's eviction or write, a read's frames,
//   the retirement removal.
using System.Collections.Immutable;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    internal enum OfferStep { Answer, Evict, Write }

    // [Constraint] Answer: the offer has settled with Answer. Evict: delete Victim under Grant, then report it. Write:
    //   write FrameId under Grant, then report it.
    internal sealed class OfferPlan
    {
        internal OfferPlan(OfferStep step, SinkAnswer answer, WriterGrant grant, string frameId, string victim) { Step = step; Answer = answer; Grant = grant; FrameId = frameId; Victim = victim; }
        internal OfferStep Step { get; }
        internal SinkAnswer Answer { get; }
        internal WriterGrant Grant { get; }
        internal string FrameId { get; }
        internal string Victim { get; }
    }

    // [Constraint] Read or PartiallyMissing: read every Frames entry (pinned until ReadEnded) under Grant; any other
    //   status is the answer as it stands.
    internal sealed class ReadPlan
    {
        internal ReadPlan(FramesReadStatus status, WriterGrant grant, ImmutableArray<StoredFrame> frames, ImmutableArray<FrameWindow> missing) { Status = status; Grant = grant; Frames = frames; Missing = missing; }
        internal FramesReadStatus Status { get; }
        internal WriterGrant Grant { get; }
        internal ImmutableArray<StoredFrame> Frames { get; }
        internal ImmutableArray<FrameWindow> Missing { get; }
    }

    // [Constraint] Answer when settled without storage; otherwise remove the execution's directory under Grant.
    internal sealed class FinishPlan
    {
        internal FinishPlan(BufferFinish answer, WriterGrant grant) { Answer = answer; Grant = grant; }
        internal BufferFinish Answer { get; }
        internal WriterGrant Grant { get; }
    }
}
