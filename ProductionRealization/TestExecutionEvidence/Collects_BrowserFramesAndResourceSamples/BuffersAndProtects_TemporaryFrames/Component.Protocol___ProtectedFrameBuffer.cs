// ◆ Owns the temporary frames and their protections: the sink Operates_BrowserSessions calls, protection standing for
//   CaptureLifecycle, read-only window frames for Submits_CapturedEvidence.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    // [Constraint] Owns: temporary frame files, byte reservations, protection standing and eviction order. Temporary
    //   cleanup of its own files is its duty; deleting accepted evidence is never (that is
    //   Maintains_EvidenceInventory's retention).
    // [Constraint] Excludes: decide windows (Calculates_FailureWindows), deliver to Maintains_EvidenceInventory
    //   (Submits_CapturedEvidence) or decide when a protection ends (CaptureLifecycle).
    // [Constraint] Protocol: Offer maps the offer's SessionRef to ObservedSession (its SessionId and Occurrence; no
    //   browser type is kept) and assigns the next FrameId; an offer without a session keeps a null Session, an unknown
    //   link that a session filter excludes and counts, never a guessed one. Preserve FrameOffer.Sequence on each
    //   BufferedFrame, including its temporary index/read, with the unchanged original image/sample observation. Window
    //   membership, leading missing extent, ReadStill nearest-before and inline TemporaryStorage loss use the
    //   FrameOffer.Source represented SAMPLE point, never the image's older source timestamp; unknown image provenance
    //   does not make a local sample point unknown. Every delivered Sequence advances processed standing after its own
    //   store/refusal settles, including OverBound/WriteFailed. Retain one fixed TemporaryStorage loss summary
    //   (count/source/receipt/causes), never a growing reason list. Foreign/pre-Begin offers affect neither this
    //   summary nor this run. Narrowing remembers admittedThrough, not a frame membership snapshot. Read/ReadStill is
    //   Pending until all sequences through that finite mark settled; exclude greater sequences from membership and
    //   still selection even if they carry an older/held source timestamp. It needs no future/newer screenshot. First
    //   established window Read freezes actual membership and existing missing intervals for identical retry. Later
    //   source loss disclosure is independent: never silently mutate an accepted job. Losses is final after frame
    //   retirement and before Finish, with no per-window loss ledger. JobWindow.Missing needs constant-size facts only,
    //   never per-failure/run/frame-attached history: retain the actual local Begin reading with its established
    //   mapping to the represented sample clock (never infer start from the first sample), a fixed eviction
    //   extent/receipt bracket snapshotted at Protect, and one TemporaryStorage extent/receipt aggregate per un-ended
    //   protection, seeded from the current fixed loss summary and folded with later possible member losses. Retain
    //   original source endpoints, completeness and greatest folded Sequence so a crossing, unordered or possible
    //   non-member contribution cannot become a known member loss. Protected and pending snapshots use the existing
    //   MaxWindows budget. The first established Read freezes extents; final run-loss counts/causes remain in the
    //   unchanged fixed summaries.
    internal sealed class ProtectedFrameBuffer : IFrameSink, IFrameProtection, IWindowFrames
    {
        internal ProtectedFrameBuffer(ITemporaryFrames storage, TimeProvider time) { throw new NotImplementedException(); }
        public SinkAnswer Offer(FrameOffer offer) { throw new NotImplementedException(); }
        public FramesRead ReadStill(FrameProtection protection, Mega.SharedPrimitives.Derives_ObservationTiming.ObservationTime at, long admittedThrough, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public BufferBegin Begin(CaptureScope scope) { throw new NotImplementedException(); }
        public ProtectionAnswer Protect(FrameProtectionRequest request) { throw new NotImplementedException(); }
        public ProtectionAnswer NarrowToWindow(FrameProtection protection, FrameWindow window, long admittedThrough) { throw new NotImplementedException(); }
        public ProtectionEndAnswer End(FrameProtection protection, ProtectionEnd end) { throw new NotImplementedException(); }
        public BufferFinish Finish(MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public BufferOccupancy Occupancy() { throw new NotImplementedException(); }
        public System.Collections.Immutable.ImmutableArray<FrameLoss> Losses() { throw new NotImplementedException(); }
        public FramesRead Read(FrameProtection window, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
