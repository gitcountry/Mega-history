// ◆ The execution's temporary pool: reservations, ring order, bounded protection claims and standing, displaced
//   protections awaiting hand-back and physical completion of native calls (disk I/O happens outside it).
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    // [Constraint] Pool (IFrameProtection's Bound): every reservation counts against terms.EvidenceByteBound and
    //   terms.MaxExecutionFrames: a frame being written, stored or deleted, a failed write's possible file, a call
    //   still acting and a residual file whose deletion failed. A reservation is released only after an established
    //   deletion (Done or AlreadyAbsent) or when its write was never submitted (Expired, Cancelled, NotAdmitted).
    // [Constraint] Claims: a protection claims the frames in its span (Open: From..From+Cap; Windowed: its window,
    //   Sequence at/below its mark) at their admission, at most terms.MaxFramesPerWindow; a frame beyond that bound is
    //   not its member and folds into its own storage envelope as OverBound. A frame is covered while an un-ended
    //   protection that claimed it still spans it; covered frames, and frames a read pins, are never evicted.
    // [Constraint] Arrival priority: a frame some un-ended Required protection would claim may fill the whole pool; any
    //   other may not spend terms.RequiredReserveBytes. Room is made by eviction in ring order: first a failed write's
    //   file, then the oldest uncovered, unpinned stored frame, but only once evicting every such reservation is known
    //   to admit the arrival in bytes and frames; only when that does not suffice and the arrival is Required, Open
    //   Optional protections that claim no pinned frame are displaced, newest first, only as many as make the combined
    //   reclaim suffice and only when it does; they are ended Abandoned and held for TakeDisplaced. When neither route
    //   can admit it the arrival is OverBound and nothing is deleted or displaced. Bound: one offer makes at most one
    //   deletion attempt that fails, does not return or is not submitted; after it the arrival is a storage loss
    //   (Unestablished, cause WriteFailed), not a capacity refusal. Displacement ends its protections on the
    //   predicted room; when an eviction then fails, the arrival is lost and the displacement stands (handed back).
    // [Constraint] Physical completion: a call that answered Unfinished stays Acting with its reservation (or its read
    //   pin) until the store reports its actual return (Completed): a late write's file is the store's own cleanup,
    //   so the reservation is released once its absence is established and stays Residual otherwise. A returned failed
    //   deletion is Residual, the later writer's cleanup (FailedDeferred at Finish), never retried by eviction; a late
    //   deletion that was never submitted is Dead again, deletable by a later eviction.
    // [Constraint] Owns: the memory of the unit's temporary frames: reservations, protection standing and eviction
    //   order (the files themselves are TemporaryFrames' native work). Temporary cleanup of its own files is this
    //   unit's duty; deleting accepted evidence is never (that is Maintains_EvidenceInventory's retention).
    // [Constraint] Invariants:
    //   - Arrival: Arrive maps the offer's SessionRef to ObservedSession (its SessionId and Occurrence; no browser
    //     type is kept) and assigns the next FrameId. An offer without a session keeps a null Session: an unknown link
    //     that a session filter excludes and counts, never a guessed one. Each BufferedFrame keeps FrameOffer.Sequence,
    //     in its temporary index and read too, with the original image and sample observation unchanged.
    //   - Time: window membership, the leading missing extent, ReadStill's nearest-before and inline TemporaryStorage
    //     loss use FrameOffer.Source's represented sample point, never the image's older source timestamp; unknown
    //     image provenance does not make the local sample point unknown.
    //   - Standing: every delivered Sequence advances processed standing once its own store or refusal settles,
    //     OverBound and WriteFailed included. Read and ReadStill stay Pending until every sequence through
    //     admittedThrough, their finite mark, has settled, needing no newer screenshot; greater sequences are excluded
    //     from membership and still selection even when they carry an older or held source timestamp. Narrowing
    //     remembers admittedThrough, not a snapshot of frame membership.
    //   - Losses: one fixed TemporaryStorage loss summary (count, source, receipt, causes), never a growing reason
    //     list and no per-window loss ledger; foreign and pre-Begin offers affect neither it nor this run. Losses is
    //     final after frame retirement and before Finish.
    //   - Freezing: a window's first established Read freezes its actual membership and existing missing extents, so
    //     a retry is identical. Later source-loss disclosure is independent and never silently mutates an accepted
    //     job.
    //   - JobWindow.Missing needs constant-size facts only, never per-failure, per-run or frame-attached history: the
    //     actual local Begin reading with its established mapping to the represented sample clock (start is never
    //     inferred from the first sample); a fixed eviction extent and receipt bracket snapshotted at Protect; and
    //     one TemporaryStorage extent and receipt aggregate per un-ended protection, seeded from the current fixed
    //     loss summary and folded with later possible member losses. The eviction bracket and each aggregate keep
    //     their original source endpoints, completeness and greatest folded Sequence, so a crossing, unordered or
    //     possible non-member contribution never becomes a known member loss. Protected and pending snapshots use the
    //     existing MaxWindows budget; final run-loss counts and causes stay in the unchanged fixed summaries.
    // [Constraint] Begin's reading and its domain: BeginReading.
    internal sealed class TemporaryFramePool
    {
        private readonly object _gate = new object();
        private readonly List<Entry> _ring = new List<Entry>();
        private readonly Dictionary<string, Entry> _byId = new Dictionary<string, Entry>();
        private readonly List<Guard> _guards = new List<Guard>();
        private readonly List<FrameProtection> _displaced = new List<FrameProtection>();
        private CaptureScope _scope;
        private BeginReading _begin;
        private bool _closed;
        private bool _removed;
        private long _nextFrame;
        private long _nextProtection;
        private long _processed;
        private long _reservedBytes;
        private int _reservedFiles;
        private long _storedBytes;
        private int _storedFrames;
        private LossEnvelope _unstored;
        private LossEnvelope _evicted;

        // [Constraint] Dead: a failed write or a deletion never submitted, deletable by eviction. Acting: a write or
        //   deletion whose native call has not returned. Residual: a file whose deletion returned failure.
        private enum Phase { Arriving, Writing, Stored, Evicting, Dead, Acting, Residual }

        private sealed class Entry
        {
            internal ImmutableArray<long> Claims = ImmutableArray<long>.Empty;
            internal string FrameId;
            internal ObservedSession Session;
            internal ContentBinding Binding;
            internal ObservationTime Source;
            internal ObservationTime Point;
            internal ObservationTime Receipt;
            internal bool Held;
            internal long Sequence;
            internal long Bytes;
            internal Phase Phase;
            internal int Readers;
            internal bool Returned;
            internal TemporaryStatus ReturnedStatus;
        }

        private sealed class Guard
        {
            internal FrameProtection Handle;
            internal CommandReference Command;
            internal ObservationTime From;
            internal TimeSpan Cap;
            internal EvidenceRequirement Requirement;
            internal bool Windowed;
            internal FrameWindow Window;
            internal long Mark;
            internal bool Ended;
            internal bool Excluded;
            internal int Claimed;
            internal LossEnvelope Evicted;
            internal LossEnvelope Unstored;
            internal bool Frozen;
            internal ImmutableArray<StoredFrame> Members;
            internal ImmutableArray<FrameWindow> Missing;
        }

        // [Constraint] Unavailable: a scope that is incomplete, names a grant of another execution binding or a
        //   non-Live grant, or terms that bound nothing (a non-positive byte, frame, window or per-window frame bound,
        //   or a negative reserve); also a first Begin after Finish closed the buffer, and a repeat for the same
        //   binding whose grant or frozen terms differ or are missing, which changes nothing.
        internal BufferBeginStatus Begin(CaptureScope scope, long units, long precisionUnits)
        {
            lock (_gate)
            {
                if (_scope != null)
                {
                    if (scope == null || scope.Execution == null) return BufferBeginStatus.Unavailable;
                    if (!FrameIdentity.SameExecution(_scope.Execution, scope.Execution)) return BufferBeginStatus.OtherExecution;
                    return FrameIdentity.SameScope(_scope, scope) ? BufferBeginStatus.Existing : BufferBeginStatus.Unavailable;
                }
                if (_closed || scope == null || scope.Execution == null || scope.Terms == null || scope.Grant == null || scope.Grant.Purpose != GrantPurpose.Live
                    || !FrameIdentity.SameExecution(scope.Execution, scope.Grant.Binding) || scope.Terms.EvidenceByteBound <= 0 || scope.Terms.MaxExecutionFrames <= 0
                    || scope.Terms.MaxWindows <= 0 || scope.Terms.MaxFramesPerWindow <= 0 || scope.Terms.RequiredReserveBytes < 0) return BufferBeginStatus.Unavailable;
                _scope = scope;
                _begin = new BeginReading(units, precisionUnits, null, false);
                _unstored = SampleWindows.NoLoss();
                _evicted = SampleWindows.NoLoss();
                return BufferBeginStatus.Begun;
            }
        }

        internal OfferPlan Arrive(FrameOffer offer, ContentBinding binding, long receiptUnits)
        {
            lock (_gate)
            {
                if (offer == null || _scope == null || _closed || !FrameIdentity.SameExecutionId(offer.ExecutionId, _scope.Execution.ExecutionId)) return Settled(Retention.Closed);
                ObservationTime point = SampleWindows.SamplePoint(offer.Source);
                NoteDomain(point);
                ObservationTime receipt = Receipt(receiptUnits);
                if (binding == null || binding.Length <= 0)
                {
                    Lose(point, receipt, offer.Sequence, FrameLossReason.WriteFailed);
                    Settle(offer.Sequence);
                    return Settled(Retention.Unestablished);
                }
                if (binding.Length > _scope.Terms.EvidenceByteBound)
                {
                    Lose(point, receipt, offer.Sequence, FrameLossReason.OverBound);
                    Settle(offer.Sequence);
                    return Settled(Retention.OverBound);
                }
                _nextFrame++;
                var entry = new Entry
                {
                    FrameId = FrameIdentity.FrameId(_nextFrame),
                    Session = offer.Session == null ? null : new ObservedSession(offer.Session.SessionId, offer.Session.Occurrence),
                    Binding = binding,
                    Source = offer.Source,
                    Point = point,
                    Receipt = receipt,
                    Held = offer.Kind == FrameOfferKind.HeldFrame,
                    Sequence = offer.Sequence,
                    Bytes = binding.Length,
                    Phase = Phase.Arriving
                };
                _ring.Add(entry);
                _byId.Add(entry.FrameId, entry);
                return Reserve(entry);
            }
        }

        internal OfferPlan Evicted(string arrival, string victim, TemporaryStatus status)
        {
            lock (_gate)
            {
                Entry chosen, arriving;
                if (!_byId.TryGetValue(victim, out chosen) | !_byId.TryGetValue(arrival, out arriving)) return Settled(Retention.Closed);
                if (status == TemporaryStatus.Done || status == TemporaryStatus.AlreadyAbsent)
                {
                    Release(chosen);
                    return Reserve(arriving);
                }
                if (status == TemporaryStatus.Unfinished) Abandoned(chosen);
                else chosen.Phase = status == TemporaryStatus.Failed ? Phase.Residual : Phase.Dead;
                Drop(arriving, FrameLossReason.WriteFailed);
                return Settled(Retention.Unestablished);
            }
        }

        internal Retention Written(string frameId, TemporaryStatus status)
        {
            lock (_gate)
            {
                Entry entry;
                if (!_byId.TryGetValue(frameId, out entry)) return Retention.Closed;
                if (status == TemporaryStatus.Done)
                {
                    entry.Phase = Phase.Stored;
                    _storedBytes += entry.Bytes;
                    _storedFrames++;
                    Settle(entry.Sequence);
                    return Retention.Retained;
                }
                Unclaim(entry);
                Lose(entry.Point, entry.Receipt, entry.Sequence, FrameLossReason.WriteFailed);
                Settle(entry.Sequence);
                if (status == TemporaryStatus.Expired || status == TemporaryStatus.Cancelled || status == TemporaryStatus.NotAdmitted) Release(entry);
                else if (status == TemporaryStatus.Unfinished) Abandoned(entry);
                else entry.Phase = Phase.Dead;
                return Retention.Unestablished;
            }
        }

        // [Constraint] the store's report that a call it answered Unfinished has physically returned: a read releases
        //   its pin; a write or deletion reports whether its file's absence is now established (Done or AlreadyAbsent)
        //   or not. A report that arrives before the caller recorded Unfinished is kept and applied then.
        internal void Completed(string frameId, CompletionKind kind, TemporaryStatus status)
        {
            lock (_gate)
            {
                Entry entry;
                if (!_byId.TryGetValue(frameId, out entry)) return;
                if (kind == CompletionKind.Read)
                {
                    if (entry.Readers > 0) entry.Readers--;
                    return;
                }
                if (entry.Phase == Phase.Acting)
                {
                    Settled(entry, status);
                    return;
                }
                entry.Returned = true;
                entry.ReturnedStatus = status;
            }
        }

        internal ProtectionAnswer Protect(FrameProtectionRequest request)
        {
            lock (_gate)
            {
                ImmutableArray<FrameProtection> none = ImmutableArray<FrameProtection>.Empty;
                if (_scope == null || _closed || request == null || request.Command == null || request.From == null || request.Cap < TimeSpan.Zero
                    || request.Requirement != EvidenceRequirement.Required && request.Requirement != EvidenceRequirement.Optional
                    || !FrameIdentity.SameExecutionId(request.Command.ExecutionId, _scope.Execution.ExecutionId)) return new ProtectionAnswer(ProtectionStatus.Refused, null, none);
                Guard existing = ForCommand(request.Command);
                if (existing != null)
                {
                    ProtectionStatus standing = existing.Ended ? ProtectionStatus.AlreadyEnded : existing.Windowed ? ProtectionStatus.Windowed : ProtectionStatus.Open;
                    return new ProtectionAnswer(standing, existing.Handle, none);
                }
                var candidate = new Guard { Command = request.Command, From = request.From, Cap = request.Cap, Requirement = request.Requirement };
                ImmutableArray<FrameProtection> displaced = none;
                if (!Fits(candidate))
                {
                    if (request.Requirement != EvidenceRequirement.Required) return new ProtectionAnswer(ProtectionStatus.OverBound, null, none);
                    int excluded = 0;
                    for (int i = _guards.Count - 1; i >= 0 && !Fits(candidate); i--)
                    {
                        Guard other = _guards[i];
                        if (!Displaceable(other)) continue;
                        other.Excluded = true;
                        excluded++;
                    }
                    bool fits = Fits(candidate);
                    var ended = new FrameProtection[fits ? excluded : 0];
                    int next = 0;
                    for (int i = 0; i < _guards.Count; i++)
                    {
                        Guard other = _guards[i];
                        if (!other.Excluded) continue;
                        other.Excluded = false;
                        if (!fits) continue;
                        other.Ended = true;
                        ended[next++] = other.Handle;
                    }
                    if (!fits) return new ProtectionAnswer(ProtectionStatus.OverBound, null, none);
                    displaced = ImmutableArray.Create(ended);
                }
                _nextProtection++;
                candidate.Handle = new FrameProtection(_nextProtection, request.Command, request.From, request.Cap);
                candidate.Evicted = _evicted;
                candidate.Unstored = _unstored;
                _guards.Add(candidate);
                for (int i = 0; i < _ring.Count; i++)
                {
                    Entry entry = _ring[i];
                    if ((entry.Phase == Phase.Writing || entry.Phase == Phase.Stored) && Spans(candidate, entry)) Claim(candidate, entry);
                }
                return new ProtectionAnswer(ProtectionStatus.Open, candidate.Handle, displaced);
            }
        }

        // [Constraint] the protections displaced at arrivals since the last call, each once, in displacement order; an
        //   untaken one keeps occupying a terms.MaxWindows slot, so the held set stays bounded.
        internal ImmutableArray<FrameProtection> TakeDisplaced()
        {
            lock (_gate)
            {
                var taken = new FrameProtection[_displaced.Count];
                for (int i = 0; i < taken.Length; i++) taken[i] = _displaced[i];
                _displaced.Clear();
                return ImmutableArray.Create(taken);
            }
        }

        // [Constraint] Windowed only for a same-domain known window inside From..From+Cap; anything else leaves the
        //   protection Open and unchanged. The first narrowing holds; a later call answers Windowed, changing nothing.
        internal ProtectionAnswer Narrow(FrameProtection protection, FrameWindow window, long admittedThrough)
        {
            lock (_gate)
            {
                ImmutableArray<FrameProtection> none = ImmutableArray<FrameProtection>.Empty;
                Guard guard = Find(protection);
                if (guard == null) return new ProtectionAnswer(ProtectionStatus.Refused, null, none);
                if (guard.Ended) return new ProtectionAnswer(ProtectionStatus.AlreadyEnded, guard.Handle, none);
                if (guard.Windowed) return new ProtectionAnswer(ProtectionStatus.Windowed, guard.Handle, none);
                if (window == null || !Subset(guard, window)) return new ProtectionAnswer(ProtectionStatus.Open, guard.Handle, none);
                guard.Windowed = true;
                guard.Window = window;
                guard.Mark = admittedThrough;
                return new ProtectionAnswer(ProtectionStatus.Windowed, guard.Handle, none);
            }
        }

        // [Constraint] DeletionsOwed: the stored frames this end released, that no other un-ended protection covers;
        //   they are deleted by later eviction or by Finish.
        internal ProtectionEndAnswer End(FrameProtection protection)
        {
            lock (_gate)
            {
                Guard guard = Find(protection);
                if (guard == null || guard.Ended) return new ProtectionEndAnswer(false, 0);
                guard.Ended = true;
                int released = 0;
                for (int i = 0; i < _ring.Count; i++)
                {
                    Entry entry = _ring[i];
                    if (entry.Phase == Phase.Stored && Covers(guard, entry) && !CoveredByAny(entry)) released++;
                }
                return new ProtectionEndAnswer(true, released);
            }
        }

        internal ReadPlan BeginWindowRead(FrameProtection protection)
        {
            lock (_gate)
            {
                Guard guard = Find(protection);
                if (guard == null || guard.Ended || !guard.Windowed) return Plan(FramesReadStatus.Unavailable);
                if (!guard.Frozen)
                {
                    if (_processed < guard.Mark) return Plan(FramesReadStatus.Pending);
                    int count = 0;
                    for (int i = 0; i < _ring.Count; i++) if (Member(guard, _ring[i])) count++;
                    var members = new StoredFrame[count];
                    int next = 0;
                    for (int i = 0; i < _ring.Count; i++)
                    {
                        Entry entry = _ring[i];
                        if (Member(guard, entry)) members[next++] = Index(entry);
                    }
                    guard.Members = ImmutableArray.Create(members);
                    guard.Missing = SampleWindows.Missing(guard.Window, guard.Mark, count > 0, _begin, guard.Evicted, guard.Unstored);
                    guard.Frozen = true;
                }
                foreach (StoredFrame member in guard.Members)
                {
                    Entry entry;
                    if (!_byId.TryGetValue(member.FrameId, out entry) || entry.Phase != Phase.Stored) return Plan(FramesReadStatus.Unavailable);
                }
                foreach (StoredFrame member in guard.Members) _byId[member.FrameId].Readers++;
                return new ReadPlan(guard.Missing.Length == 0 ? FramesReadStatus.Read : FramesReadStatus.PartiallyMissing, _scope.Grant, guard.Members, guard.Missing);
            }
        }

        // [Constraint] Unavailable when `at` has no known point or any stored frame at/below the mark is not
        //   comparable with it, so a selection or absence is never claimed across unmatched clocks. Ties at one
        //   sample point select the greater Sequence.
        internal ReadPlan BeginStillRead(FrameProtection protection, ObservationTime at, long admittedThrough)
        {
            lock (_gate)
            {
                Guard guard = Find(protection);
                if (guard == null || guard.Ended) return Plan(FramesReadStatus.Unavailable);
                if (_processed < admittedThrough) return Plan(FramesReadStatus.Pending);
                if (at == null || !at.SourceKnown || string.IsNullOrEmpty(at.ClockDomain)) return Plan(FramesReadStatus.Unavailable);
                Entry best = null;
                for (int i = 0; i < _ring.Count; i++)
                {
                    Entry entry = _ring[i];
                    if (entry.Phase != Phase.Stored || entry.Sequence > admittedThrough) continue;
                    if (!SampleWindows.Known(entry.Point, at.ClockDomain)) return Plan(FramesReadStatus.Unavailable);
                    if (entry.Point.SourceTick > at.SourceTick) continue;
                    if (best == null || entry.Point.SourceTick > best.Point.SourceTick || entry.Point.SourceTick == best.Point.SourceTick && entry.Sequence > best.Sequence) best = entry;
                }
                ImmutableArray<FrameWindow> noMissing = ImmutableArray<FrameWindow>.Empty;
                if (best == null) return new ReadPlan(FramesReadStatus.Read, _scope.Grant, ImmutableArray<StoredFrame>.Empty, noMissing);
                best.Readers++;
                return new ReadPlan(FramesReadStatus.Read, _scope.Grant, ImmutableArray.Create(Index(best)), noMissing);
            }
        }

        // [Constraint] Lifetime: releases the read's pins except `acting`, a frame whose native read answered
        //   Unfinished: that pin stays until the store reports the read's physical return (Completed).
        internal void ReadEnded(ImmutableArray<StoredFrame> frames, string acting)
        {
            lock (_gate)
            {
                if (frames.IsDefault) return;
                foreach (StoredFrame frame in frames)
                {
                    Entry entry;
                    if (string.Equals(frame.FrameId, acting)) continue;
                    if (_byId.TryGetValue(frame.FrameId, out entry) && entry.Readers > 0) entry.Readers--;
                }
            }
        }

        // [Constraint] Unavailable, closing nothing, while any protection is un-ended; otherwise the sink closes and
        //   the directory's removal proceeds. Never begun: nothing was written, Removed.
        internal FinishPlan BeginFinish()
        {
            lock (_gate)
            {
                if (_scope == null || _removed)
                {
                    _closed = true;
                    return new FinishPlan(new BufferFinish(BufferFinishStatus.Removed, 0, 0), null);
                }
                for (int i = 0; i < _guards.Count; i++) if (!_guards[i].Ended) return new FinishPlan(new BufferFinish(BufferFinishStatus.Unavailable, _reservedFiles, 0), null);
                _closed = true;
                return new FinishPlan(null, _scope.Grant);
            }
        }

        internal BufferFinish Finished(DirectoryRemoval removal)
        {
            lock (_gate)
            {
                DirectoryRemovalStatus status = removal.Status;
                if (status == DirectoryRemovalStatus.Removed || status == DirectoryRemovalStatus.AlreadyAbsent)
                {
                    _removed = true;
                    _ring.Clear();
                    _byId.Clear();
                    _reservedBytes = 0;
                    _reservedFiles = 0;
                    _storedBytes = 0;
                    _storedFrames = 0;
                    return new BufferFinish(BufferFinishStatus.Removed, 0, 0);
                }
                if (status == DirectoryRemovalStatus.Incomplete) return new BufferFinish(BufferFinishStatus.FailedDeferred, removal.RemainingFiles, removal.StillActing);
                if (status == DirectoryRemovalStatus.Unfinished) return new BufferFinish(BufferFinishStatus.Unfinished, removal.RemainingFiles, removal.StillActing);
                if (status == DirectoryRemovalStatus.Expired) return new BufferFinish(BufferFinishStatus.Expired, removal.RemainingFiles, removal.StillActing);
                return new BufferFinish(BufferFinishStatus.Unavailable, removal.RemainingFiles, removal.StillActing);
            }
        }

        internal BufferOccupancy Occupancy()
        {
            lock (_gate)
            {
                int open = 0;
                for (int i = 0; i < _guards.Count; i++) if (!_guards[i].Ended) open++;
                return new BufferOccupancy(_storedBytes, _storedFrames, _reservedBytes, open);
            }
        }

        internal ImmutableArray<FrameLoss> Losses()
        {
            lock (_gate)
            {
                FrameLoss summary = _unstored == null ? null : SampleWindows.Summary(_unstored);
                return summary == null ? ImmutableArray<FrameLoss>.Empty : ImmutableArray.Create(summary);
            }
        }

        private OfferPlan Reserve(Entry arriving)
        {
            long limit = RequiredArrival(arriving) ? _scope.Terms.EvidenceByteBound : _scope.Terms.EvidenceByteBound - _scope.Terms.RequiredReserveBytes;
            if (_reservedBytes + arriving.Bytes <= limit && _reservedFiles < _scope.Terms.MaxExecutionFrames)
            {
                arriving.Phase = Phase.Writing;
                _reservedBytes += arriving.Bytes;
                _reservedFiles++;
                for (int i = 0; i < _guards.Count; i++) if (!_guards[i].Ended && Spans(_guards[i], arriving)) Claim(_guards[i], arriving);
                return new OfferPlan(OfferStep.Write, Retention.Retained, _scope.Grant, arriving.FrameId, null);
            }
            Entry victim = Reclaimable(arriving, limit) || RequiredArrival(arriving) && DisplaceFor(arriving, limit) ? Victim() : null;
            if (victim == null)
            {
                Drop(arriving, FrameLossReason.OverBound);
                return Settled(Retention.OverBound);
            }
            if (victim.Phase == Phase.Stored)
            {
                _storedBytes -= victim.Bytes;
                _storedFrames--;
                _evicted = SampleWindows.Fold(_evicted, victim.Point, arriving.Receipt, victim.Sequence, FrameLossReason.None);
            }
            victim.Phase = Phase.Evicting;
            return new OfferPlan(OfferStep.Evict, Retention.Retained, _scope.Grant, arriving.FrameId, victim.FrameId);
        }

        // [Constraint] feasibility before any deletion: whether evicting every reservation Victim may choose (with
        //   protections marked Excluded counted as ended) would admit the arrival within `limit` and the frame bound.
        private bool Reclaimable(Entry arriving, long limit)
        {
            long bytes = 0;
            int files = 0;
            for (int i = 0; i < _ring.Count; i++)
            {
                Entry entry = _ring[i];
                if (!Evictable(entry)) continue;
                bytes += entry.Bytes;
                files++;
            }
            return _reservedBytes - bytes + arriving.Bytes <= limit && _reservedFiles - files < _scope.Terms.MaxExecutionFrames;
        }

        // [Constraint] displaces the fewest Open Optional protections, newest first, whose end makes the arrival
        //   reclaimable within `limit` (the same Victim reservations, failed writes' files included); displaces none
        //   when even all of them would not.
        private bool DisplaceFor(Entry arriving, long limit)
        {
            bool enough = false;
            for (int i = _guards.Count - 1; i >= 0 && !enough; i--)
            {
                Guard guard = _guards[i];
                if (!Displaceable(guard)) continue;
                guard.Excluded = true;
                enough = Reclaimable(arriving, limit);
            }
            for (int i = 0; i < _guards.Count; i++)
            {
                Guard guard = _guards[i];
                if (!guard.Excluded) continue;
                guard.Excluded = false;
                if (!enough) continue;
                guard.Ended = true;
                _displaced.Add(guard.Handle);
            }
            return enough;
        }

        private bool Displaceable(Guard guard)
        {
            if (guard.Ended || guard.Excluded || guard.Windowed || guard.Requirement != EvidenceRequirement.Optional) return false;
            for (int i = 0; i < _ring.Count; i++) if (_ring[i].Readers > 0 && Covers(guard, _ring[i])) return false;
            return true;
        }

        private bool RequiredArrival(Entry arriving)
        {
            for (int i = 0; i < _guards.Count; i++)
            {
                Guard guard = _guards[i];
                if (!guard.Ended && guard.Requirement == EvidenceRequirement.Required && guard.Claimed < _scope.Terms.MaxFramesPerWindow && Spans(guard, arriving)) return true;
            }
            return false;
        }

        private void Claim(Guard guard, Entry entry)
        {
            if (guard.Claimed < _scope.Terms.MaxFramesPerWindow)
            {
                var claims = new long[entry.Claims.Length + 1];
                for (int i = 0; i < entry.Claims.Length; i++) claims[i] = entry.Claims[i];
                claims[claims.Length - 1] = guard.Handle.Identity;
                entry.Claims = ImmutableArray.Create(claims);
                guard.Claimed++;
                return;
            }
            guard.Unstored = SampleWindows.Fold(guard.Unstored, entry.Point, entry.Receipt, entry.Sequence, FrameLossReason.OverBound);
        }

        private void Unclaim(Entry entry)
        {
            for (int i = 0; i < entry.Claims.Length; i++)
            {
                Guard guard = Find(entry.Claims[i]);
                if (guard != null && guard.Claimed > 0) guard.Claimed--;
            }
            entry.Claims = ImmutableArray<long>.Empty;
        }

        private void Abandoned(Entry entry)
        {
            entry.Phase = Phase.Acting;
            if (entry.Returned) Settled(entry, entry.ReturnedStatus);
        }

        private void Settled(Entry entry, TemporaryStatus status)
        {
            if (status == TemporaryStatus.Done || status == TemporaryStatus.AlreadyAbsent) Release(entry);
            else if (status == TemporaryStatus.Expired || status == TemporaryStatus.Cancelled || status == TemporaryStatus.NotAdmitted) entry.Phase = Phase.Dead;
            else entry.Phase = Phase.Residual;
        }

        private Entry Victim()
        {
            for (int i = 0; i < _ring.Count; i++) if (_ring[i].Phase == Phase.Dead && Evictable(_ring[i])) return _ring[i];
            for (int i = 0; i < _ring.Count; i++) if (_ring[i].Phase == Phase.Stored && Evictable(_ring[i])) return _ring[i];
            return null;
        }

        // [Constraint] the one eviction predicate of Victim and Reclaimable: a failed write's file, or a stored frame
        //   no un-ended, non-Excluded protection covers; never one a read pins.
        private bool Evictable(Entry entry)
        {
            if (entry.Readers > 0) return false;
            if (entry.Phase == Phase.Dead) return true;
            return entry.Phase == Phase.Stored && !CoveredByAny(entry);
        }

        private void Release(Entry entry)
        {
            _reservedBytes -= entry.Bytes;
            _reservedFiles--;
            Remove(entry);
        }

        private void Drop(Entry entry, FrameLossReason reason)
        {
            Remove(entry);
            Lose(entry.Point, entry.Receipt, entry.Sequence, reason);
            Settle(entry.Sequence);
        }

        private void Remove(Entry entry)
        {
            for (int i = 0; i < _ring.Count; i++)
            {
                if (!string.Equals(_ring[i].FrameId, entry.FrameId)) continue;
                _ring.RemoveAt(i);
                break;
            }
            _byId.Remove(entry.FrameId);
        }

        // [Constraint] folds a member never stored into the run's fixed summary and into each un-ended protection it
        //   may belong to: above a Windowed mark it cannot; an incomparable point may.
        private void Lose(ObservationTime point, ObservationTime receipt, long sequence, FrameLossReason reason)
        {
            _unstored = SampleWindows.Fold(_unstored, point, receipt, sequence, reason);
            for (int i = 0; i < _guards.Count; i++)
            {
                Guard guard = _guards[i];
                if (!guard.Ended && PossibleMember(guard, point, sequence)) guard.Unstored = SampleWindows.Fold(guard.Unstored, point, receipt, sequence, reason);
            }
        }

        private static bool PossibleMember(Guard guard, ObservationTime point, long sequence)
        {
            if (guard.Windowed)
            {
                if (sequence > guard.Mark) return false;
                if (point == null || !SampleWindows.Known(guard.Window.From, point.ClockDomain) || !SampleWindows.Known(guard.Window.To, point.ClockDomain)) return true;
                return SampleWindows.Inside(point, guard.Window.From, guard.Window.To);
            }
            if (point == null || !SampleWindows.Known(guard.From, point.ClockDomain)) return true;
            return SampleWindows.InsideSpan(point, guard.From, guard.Cap);
        }

        private void Settle(long sequence)
        {
            if (sequence > _processed) _processed = sequence;
        }

        private void NoteDomain(ObservationTime point)
        {
            if (point == null || _begin.Contradicted) return;
            if (_begin.Domain == null) _begin = new BeginReading(_begin.Units, _begin.PrecisionUnits, point.ClockDomain, false);
            else if (!string.Equals(_begin.Domain, point.ClockDomain))
            {
                _begin = new BeginReading(_begin.Units, _begin.PrecisionUnits, _begin.Domain, true);
                return;
            }
            ObservationTime began = SampleWindows.Reading(_begin.Domain, _begin.Units, _begin.PrecisionUnits, true);
            if (ObservedOrder.Compare(point, began) == OccurrenceOrder.Before) _begin = new BeginReading(_begin.Units, _begin.PrecisionUnits, _begin.Domain, true);
        }

        private ObservationTime Receipt(long units)
        {
            string domain = _begin.Domain != null && !_begin.Contradicted ? _begin.Domain : "";
            return SampleWindows.Reading(domain, units, _begin.PrecisionUnits, false);
        }

        // [Constraint] Protect's admission: un-ended protections plus untaken displaced ones, the candidate included,
        //   at most terms.MaxWindows; covered frames plus the candidate's prospective claims at most
        //   terms.MaxExecutionFrames and terms.EvidenceByteBound bytes, less terms.RequiredReserveBytes if Optional.
        private bool Fits(Guard candidate)
        {
            int windows = 1 + _displaced.Count;
            for (int i = 0; i < _guards.Count; i++) if (!_guards[i].Ended && !_guards[i].Excluded) windows++;
            if (windows > _scope.Terms.MaxWindows) return false;
            long bytes = 0;
            int frames = 0;
            int prospective = 0;
            for (int i = 0; i < _ring.Count; i++)
            {
                Entry entry = _ring[i];
                if (entry.Phase != Phase.Writing && entry.Phase != Phase.Stored) continue;
                bool claimed = prospective < _scope.Terms.MaxFramesPerWindow && Spans(candidate, entry);
                if (claimed) prospective++;
                if (!claimed && !CoveredByAny(entry)) continue;
                bytes += entry.Bytes;
                frames++;
            }
            long limit = candidate.Requirement == EvidenceRequirement.Optional ? _scope.Terms.EvidenceByteBound - _scope.Terms.RequiredReserveBytes : _scope.Terms.EvidenceByteBound;
            return bytes <= limit && frames <= _scope.Terms.MaxExecutionFrames;
        }

        private bool CoveredByAny(Entry entry)
        {
            for (int i = 0; i < _guards.Count; i++)
            {
                Guard guard = _guards[i];
                if (!guard.Ended && !guard.Excluded && Covers(guard, entry)) return true;
            }
            return false;
        }

        private static bool Covers(Guard guard, Entry entry)
        {
            if (!Spans(guard, entry)) return false;
            for (int i = 0; i < entry.Claims.Length; i++) if (entry.Claims[i] == guard.Handle.Identity) return true;
            return false;
        }

        private static bool Spans(Guard guard, Entry entry)
        {
            if (guard.Windowed) return entry.Sequence <= guard.Mark && SampleWindows.Inside(entry.Point, guard.Window.From, guard.Window.To);
            return SampleWindows.InsideSpan(entry.Point, guard.From, guard.Cap);
        }

        private static bool Member(Guard guard, Entry entry)
        {
            return entry.Phase == Phase.Stored && Covers(guard, entry);
        }

        private static bool Subset(Guard guard, FrameWindow window)
        {
            ObservationTime from = guard.From;
            if (from == null || !from.SourceKnown || string.IsNullOrEmpty(from.ClockDomain)) return false;
            if (!SampleWindows.Known(window.From, from.ClockDomain) || !SampleWindows.Known(window.To, from.ClockDomain)) return false;
            if (window.From.SourceTick < from.SourceTick || window.To.SourceTick < window.From.SourceTick) return false;
            return SampleWindows.InsideSpan(window.To, from, guard.Cap);
        }

        // [Constraint] a received handle is this buffer's only when it is the very object this buffer issued; its
        //   Identity is a per-buffer ordinal that another buffer's handle can share.
        private Guard Find(FrameProtection protection)
        {
            if (protection == null) return null;
            for (int i = 0; i < _guards.Count; i++) if (ReferenceEquals(_guards[i].Handle, protection)) return _guards[i];
            return null;
        }

        private Guard Find(long identity)
        {
            for (int i = 0; i < _guards.Count; i++) if (_guards[i].Handle.Identity == identity) return _guards[i];
            return null;
        }

        private Guard ForCommand(CommandReference command)
        {
            for (int i = 0; i < _guards.Count; i++)
            {
                CommandReference other = _guards[i].Command;
                if (FrameIdentity.SameExecutionId(other.ExecutionId, command.ExecutionId) && string.Equals(other.AdmissionId, command.AdmissionId) && other.Sequence == command.Sequence) return _guards[i];
            }
            return null;
        }

        private ReadPlan Plan(FramesReadStatus status)
        {
            return new ReadPlan(status, null, ImmutableArray<StoredFrame>.Empty, ImmutableArray<FrameWindow>.Empty);
        }

        private static OfferPlan Settled(Retention answer)
        {
            return new OfferPlan(OfferStep.Answer, answer, null, null, null);
        }

        private static StoredFrame Index(Entry entry)
        {
            return new StoredFrame(entry.FrameId, entry.Session, entry.Binding, entry.Source, entry.Held, entry.Sequence);
        }
    }
}
