// ◆ Owns the temporary frames and their protections: the sink Operates_BrowserSessions calls, protection standing for
//   CaptureLifecycle, read-only window frames for Submits_CapturedEvidence.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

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
    // [Constraint] Begin's reading and its domain: BeginReading.
    internal sealed class ProtectedFrameBuffer : IFrameSink, IFrameProtection, IWindowFrames
    {
        // [Constraint] Bound: each offer's own finite budgets, stamped where its eviction deletion or its write
        //   begins; a stalled call answers Unfinished at its budget and keeps its write tail. One offer makes at most
        //   one unsuccessful deletion (FrameReservations), so it holds the delivery activity at most one deletion
        //   budget plus one write budget.
        private static readonly TimeSpan DeletionBudget = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan WriteBudget = TimeSpan.FromSeconds(5);

        private readonly ITemporaryFrames _storage;
        private readonly FrameReservations _ledger;
        private readonly TimeProvider _time;

        // [Constraint] `ledger` is the one FrameReservations the store reports physical completions to.
        internal ProtectedFrameBuffer(ITemporaryFrames storage, FrameReservations ledger, TimeProvider time)
        {
            _storage = storage;
            _ledger = ledger;
            _time = time;
        }

        // [Constraint] IFrameSink's answers, each a TemporaryStorage loss unless Accepted: Accepted once the frame is
        //   stored; OverBound when the pool's bound refused it (no room without evicting a covered or pinned frame, or
        //   the arrival's own priority limit); Unavailable when storage failed, was not admitted or did not return;
        //   Closed for a discard (before Begin, another execution, after Finish).
        public SinkAnswer Offer(FrameOffer offer)
        {
            long receipt = Units();
            ContentBinding binding = offer == null || offer.Jpeg.IsDefaultOrEmpty ? null : FrameIdentity.Bind(offer.Jpeg);
            OfferPlan plan = _ledger.Arrive(offer, binding, receipt);
            while (plan.Step == OfferStep.Evict)
            {
                TemporaryOutcome deleted = _storage.Delete(plan.Grant, plan.Victim, Cut(DeletionBudget), default(CancellationToken));
                plan = _ledger.Evicted(plan.FrameId, plan.Victim, deleted.Status);
            }
            if (plan.Step == OfferStep.Answer) return Answer(plan.Answer);
            TemporaryOutcome written = _storage.Write(plan.Grant, plan.FrameId, offer.Jpeg, Cut(WriteBudget), default(CancellationToken));
            return Answer(_ledger.Written(plan.FrameId, written.Status));
        }

        public ImmutableArray<FrameProtection> TakeDisplaced()
        {
            return _ledger.TakeDisplaced();
        }

        public FramesRead ReadStill(FrameProtection protection, ObservationTime at, long admittedThrough, MonotonicCut cut, CancellationToken cancellation)
        {
            FramesReadStatus stopped;
            if (Stopped(cut, cancellation, out stopped)) return Unread(stopped);
            ReadPlan plan = _ledger.BeginStillRead(protection, at, admittedThrough);
            return Load(plan, cut, cancellation);
        }

        public BufferBegin Begin(CaptureScope scope)
        {
            return new BufferBegin(_ledger.Begin(scope, Units(), FrameIdentity.PrecisionUnits(_time.TimestampFrequency)));
        }

        public ProtectionAnswer Protect(FrameProtectionRequest request)
        {
            return _ledger.Protect(request);
        }

        public ProtectionAnswer NarrowToWindow(FrameProtection protection, FrameWindow window, long admittedThrough)
        {
            return _ledger.Narrow(protection, window, admittedThrough);
        }

        // [Constraint] every end kind ends the protection alike here; which kind applies is CaptureLifecycle's fact.
        public ProtectionEndAnswer End(FrameProtection protection, ProtectionEnd end)
        {
            return _ledger.End(protection);
        }

        public BufferFinish Finish(MonotonicCut cut, CancellationToken cancellation)
        {
            FinishPlan plan = _ledger.BeginFinish();
            if (plan.Answer != null) return plan.Answer;
            DirectoryRemoval removal = _storage.RemoveExecution(plan.Grant, cut, cancellation);
            return _ledger.Finished(removal);
        }

        public BufferOccupancy Occupancy()
        {
            return _ledger.Occupancy();
        }

        public ImmutableArray<FrameLoss> Losses()
        {
            return _ledger.Losses();
        }

        public FramesRead Read(FrameProtection window, MonotonicCut cut, CancellationToken cancellation)
        {
            FramesReadStatus stopped;
            if (Stopped(cut, cancellation, out stopped)) return Unread(stopped);
            ReadPlan plan = _ledger.BeginWindowRead(window);
            return Load(plan, cut, cancellation);
        }

        // [Constraint] reads the planned frames' bytes, each checked against its ContentBinding (a changed or
        //   unreadable file is Unavailable, never a fabricated frame), releases their pins whatever happens except an
        //   Unfinished read's (FrameReservations.ReadEnded), then answers elapsed first.
        private FramesRead Load(ReadPlan plan, MonotonicCut cut, CancellationToken cancellation)
        {
            FramesReadStatus stopped;
            if (plan.Status != FramesReadStatus.Read && plan.Status != FramesReadStatus.PartiallyMissing)
                return Stopped(cut, cancellation, out stopped) ? Unread(stopped) : Unread(plan.Status);
            var frames = new BufferedFrame[plan.Frames.Length];
            FramesReadStatus outcome = plan.Status;
            string acting = null;
            try
            {
                for (int i = 0; i < frames.Length; i++)
                {
                    StoredFrame frame = plan.Frames[i];
                    if (Stopped(cut, cancellation, out stopped))
                    {
                        outcome = stopped;
                        break;
                    }
                    TemporaryRead read = _storage.Read(plan.Grant, frame.FrameId, cut, cancellation);
                    if (read.Status != TemporaryStatus.Done || read.Bytes == null)
                    {
                        if (read.Status == TemporaryStatus.Unfinished) acting = frame.FrameId;
                        outcome = read.Status == TemporaryStatus.Expired ? FramesReadStatus.Expired : read.Status == TemporaryStatus.Cancelled ? FramesReadStatus.Cancelled : FramesReadStatus.Unavailable;
                        break;
                    }
                    ImmutableArray<byte> jpeg = ImmutableArray.Create(read.Bytes);
                    if (!FrameIdentity.Matches(jpeg, frame.Binding))
                    {
                        outcome = FramesReadStatus.Unavailable;
                        break;
                    }
                    frames[i] = new BufferedFrame(frame.FrameId, frame.Session, jpeg, frame.Binding, frame.Source, frame.Held, frame.Sequence);
                }
            }
            finally
            {
                _ledger.ReadEnded(plan.Frames, acting);
            }
            if (Stopped(cut, cancellation, out stopped)) return Unread(stopped);
            if (outcome != plan.Status) return Unread(outcome);
            return new FramesRead(plan.Status, ImmutableArray.Create(frames), plan.Missing);
        }

        private static SinkAnswer Answer(Retention retention)
        {
            if (retention == Retention.Retained) return SinkAnswer.Accepted;
            if (retention == Retention.OverBound) return SinkAnswer.OverBound;
            return retention == Retention.Unestablished ? SinkAnswer.Unavailable : SinkAnswer.Closed;
        }

        private static FramesRead Unread(FramesReadStatus status)
        {
            return new FramesRead(status, ImmutableArray<BufferedFrame>.Empty, ImmutableArray<FrameWindow>.Empty);
        }

        private bool Stopped(MonotonicCut cut, CancellationToken cancellation, out FramesReadStatus status)
        {
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            status = end == CutEnd.Expired ? FramesReadStatus.Expired : FramesReadStatus.Cancelled;
            return end != CutEnd.None;
        }

        private MonotonicCut Cut(TimeSpan budget)
        {
            return new MonotonicCut(_time.GetTimestamp(), budget);
        }

        private long Units()
        {
            return ObservedDuration.ToPersistedUnits(_time.GetTimestamp(), _time.TimestampFrequency);
        }
    }
}
