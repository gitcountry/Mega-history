// ◆ The pool's decisions and answers: an offer's next storage step and settled retention, a physical completion's
//   kind, a read's frames and the retirement removal.
using System.Collections.Immutable;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    internal enum OfferStep { Answer, Evict, Write }

    // [Constraint] an offer's settled retention: Retained (stored as promised), OverBound (the pool's capacity or
    //   admission bound refused it), Unestablished (storage retention failed, was refused or did not return; cause in
    //   the TemporaryStorage summary), Closed (a discard: before Begin, another execution, after Finish).
    internal enum Retention { Retained, OverBound, Unestablished, Closed }

    // [Constraint] which native call physically returned after its caller had answered Unfinished.
    internal enum CompletionKind { Write, Read, Delete }

    // [Constraint] Answer: the offer has settled with Answer. Evict: delete Victim under Grant, then report it. Write:
    //   write FrameId under Grant, then report it.
    internal sealed class OfferPlan
    {
        internal OfferPlan(OfferStep step, Retention answer, WriterGrant grant, string frameId, string victim) { Step = step; Answer = answer; Grant = grant; FrameId = frameId; Victim = victim; }
        internal OfferStep Step { get; }
        internal Retention Answer { get; }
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
