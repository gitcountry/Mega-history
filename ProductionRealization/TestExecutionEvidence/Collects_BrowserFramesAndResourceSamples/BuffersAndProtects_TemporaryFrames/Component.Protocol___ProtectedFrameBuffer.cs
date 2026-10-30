// ◆ Orders the buffer's offered operations over its pool and store: the sink Operates_BrowserSessions calls,
//   protection standing for CaptureLifecycle, read-only window frames for Submits_CapturedEvidence.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    // [Constraint] Excludes: decide windows (Calculates_FailureWindows), deliver to Maintains_EvidenceInventory
    //   (Submits_CapturedEvidence) or decide when a protection ends (CaptureLifecycle).
    // [Constraint] Protocol: it holds no memory of its own. Each operation takes its next step from the unit's
    //   TemporaryFramePool, which owns every memory invariant, and performs the storage call that step names outside
    //   the pool's lock: Offer arrives, deletes each planned victim and reports the outcome, then writes and reports;
    //   a read pins its frames, reads and checks each, then releases its pins; Finish removes the execution's
    //   directory only once the pool allows it.
    internal sealed class ProtectedFrameBuffer : IFrameSink, IFrameProtection, IWindowFrames
    {
        // [Constraint] Bound: each offer's own finite budgets, stamped where its eviction deletion or its write
        //   begins; a stalled call answers Unfinished at its budget and keeps its write tail. One offer makes at most
        //   one unsuccessful deletion (TemporaryFramePool); successful slow deletions and the write each stay within
        //   their own budget.
        private static readonly TimeSpan DeletionBudget = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan WriteBudget = TimeSpan.FromSeconds(5);

        private readonly ITemporaryFrames _storage;
        private readonly TemporaryFramePool _pool;
        private readonly TimeProvider _time;

        // [Constraint] `pool` is the one TemporaryFramePool the store reports physical completions to.
        internal ProtectedFrameBuffer(ITemporaryFrames storage, TemporaryFramePool pool, TimeProvider time)
        {
            _storage = storage;
            _pool = pool;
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
            OfferPlan plan = _pool.Arrive(offer, binding, receipt);
            while (plan.Step == OfferStep.Evict)
            {
                TemporaryOutcome deleted = _storage.Delete(plan.Grant, plan.Victim, Cut(DeletionBudget), default(CancellationToken));
                plan = _pool.Evicted(plan.FrameId, plan.Victim, deleted.Status);
            }
            if (plan.Step == OfferStep.Answer) return Answer(plan.Answer);
            TemporaryOutcome written = _storage.Write(plan.Grant, plan.FrameId, offer.Jpeg, Cut(WriteBudget), default(CancellationToken));
            return Answer(_pool.Written(plan.FrameId, written.Status));
        }

        public ImmutableArray<FrameProtection> TakeDisplaced()
        {
            return _pool.TakeDisplaced();
        }

        public FramesRead ReadStill(FrameProtection protection, ObservationTime at, long admittedThrough, MonotonicCut cut, CancellationToken cancellation)
        {
            FramesReadStatus stopped;
            if (Stopped(cut, cancellation, out stopped)) return Unread(stopped);
            ReadPlan plan = _pool.BeginStillRead(protection, at, admittedThrough);
            return Load(plan, cut, cancellation);
        }

        public BufferBegin Begin(CaptureScope scope)
        {
            return new BufferBegin(_pool.Begin(scope, Units(), SampleWindows.PrecisionUnits(_time.TimestampFrequency)));
        }

        public ProtectionAnswer Protect(FrameProtectionRequest request)
        {
            return _pool.Protect(request);
        }

        public ProtectionAnswer NarrowToWindow(FrameProtection protection, FrameWindow window, long admittedThrough)
        {
            return _pool.Narrow(protection, window, admittedThrough);
        }

        // [Constraint] every end kind ends the protection alike here; which kind applies is CaptureLifecycle's fact.
        public ProtectionEndAnswer End(FrameProtection protection, ProtectionEnd end)
        {
            return _pool.End(protection);
        }

        public BufferFinish Finish(MonotonicCut cut, CancellationToken cancellation)
        {
            FinishPlan plan = _pool.BeginFinish();
            if (plan.Answer != null) return plan.Answer;
            DirectoryRemoval removal = _storage.RemoveExecution(plan.Grant, cut, cancellation);
            return _pool.Finished(removal);
        }

        public BufferOccupancy Occupancy()
        {
            return _pool.Occupancy();
        }

        public ImmutableArray<FrameLoss> Losses()
        {
            return _pool.Losses();
        }

        public FramesRead Read(FrameProtection window, MonotonicCut cut, CancellationToken cancellation)
        {
            FramesReadStatus stopped;
            if (Stopped(cut, cancellation, out stopped)) return Unread(stopped);
            ReadPlan plan = _pool.BeginWindowRead(window);
            return Load(plan, cut, cancellation);
        }

        // [Constraint] reads the planned frames' bytes, each checked against its ContentBinding (a changed or
        //   unreadable file is Unavailable, never a fabricated frame), releases their pins whatever happens except an
        //   Unfinished read's (TemporaryFramePool.ReadEnded), then answers elapsed first.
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
                _pool.ReadEnded(plan.Frames, acting);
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
