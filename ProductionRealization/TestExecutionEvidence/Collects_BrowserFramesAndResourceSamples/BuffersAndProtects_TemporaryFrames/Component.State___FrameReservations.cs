// ◆ Byte reservations, protection standing (Open, Windowed, ended) and ring order (disk I/O happens outside it).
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
    // [Constraint] Bound: the temporary store holds at most terms.EvidenceByteBound bytes and terms.MaxExecutionFrames
    //   files, counting every reservation: a frame being written, stored or being deleted, and a file whose deletion
    //   is not established (a failed or unfinished write or deletion). A reservation is released only after an
    //   established deletion (Done or AlreadyAbsent) or when its write was never submitted (Expired, Cancelled,
    //   NotAdmitted). A frame larger than the whole bound is lost at once.
    // [Constraint] Eviction makes room for an arriving frame in ring (arrival) order: first a file whose write failed,
    //   then the oldest stored frame that no un-ended protection covers and no read pins. A chosen stored frame leaves
    //   membership at once and is folded into the run's eviction envelope; a deletion that failed or did not return
    //   keeps its reservation and is never chosen again, and one never submitted is retried as a failed write.
    //   Bound: one offer makes at most one deletion attempt that fails, does not return or is not submitted; after it
    //   the arrival is an OverBound loss, so one offer holds the delivery activity for at most one stalled deletion.
    // [Constraint] Bound: Protect admits a protection while un-ended protections, it included, number at most
    //   terms.MaxWindows and the frames covered by any of them (being written or stored) total at most
    //   terms.MaxExecutionFrames and terms.EvidenceByteBound bytes, less terms.RequiredReserveBytes for an Optional
    //   one. A Required one that does not fit displaces Open Optional protections, newest first, only as many as make
    //   it fit and only when that suffices; a Windowed one is being delivered and is never displaced.
    // [Constraint] Coverage: an Open protection covers frames whose represented sample point lies in From..From+Cap; a
    //   Windowed one covers frames with Sequence at/below its mark whose point lies in its window.
    internal sealed class FrameReservations
    {
        private readonly object _gate = new object();
        private readonly List<Entry> _ring = new List<Entry>();
        private readonly Dictionary<string, Entry> _byId = new Dictionary<string, Entry>();
        private readonly List<Guard> _guards = new List<Guard>();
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

        // [Constraint] Dead: a failed write or a deletion never submitted, deletable by eviction. Retained: a failed
        //   or unfinished deletion or an unfinished write; it waits for Finish.
        private enum Phase { Arriving, Writing, Stored, Evicting, Dead, Retained }

        private sealed class Entry
        {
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
            internal LossEnvelope Evicted;
            internal LossEnvelope Unstored;
            internal bool Frozen;
            internal ImmutableArray<StoredFrame> Members;
            internal ImmutableArray<FrameWindow> Missing;
        }

        // [Constraint] Unavailable: a scope that is incomplete, names a grant of another execution or a non-Live grant,
        //   or terms that bound nothing (a non-positive byte, frame or window bound, or a negative reserve); also a
        //   first Begin after Finish closed the buffer.
        internal BufferBeginStatus Begin(CaptureScope scope, long units, long precisionUnits)
        {
            lock (_gate)
            {
                if (_scope != null)
                {
                    if (scope == null || scope.Execution == null) return BufferBeginStatus.Unavailable;
                    return FrameIdentity.SameExecution(_scope.Execution, scope.Execution) ? BufferBeginStatus.Existing : BufferBeginStatus.OtherExecution;
                }
                if (_closed || scope == null || scope.Execution == null || scope.Terms == null || scope.Grant == null || scope.Grant.Purpose != GrantPurpose.Live
                    || !FrameIdentity.SameExecution(scope.Execution, scope.Grant.Binding) || scope.Terms.EvidenceByteBound <= 0 || scope.Terms.MaxExecutionFrames <= 0
                    || scope.Terms.MaxWindows <= 0 || scope.Terms.RequiredReserveBytes < 0) return BufferBeginStatus.Unavailable;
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
                if (offer == null || _scope == null || _closed || !FrameIdentity.SameExecutionId(offer.ExecutionId, _scope.Execution.ExecutionId)) return Settled(SinkAnswer.Closed);
                ObservationTime point = SampleWindows.SamplePoint(offer.Source);
                NoteDomain(point);
                ObservationTime receipt = Receipt(receiptUnits);
                if (binding == null || binding.Length <= 0 || binding.Length > _scope.Terms.EvidenceByteBound)
                {
                    Lose(point, receipt, offer.Sequence, binding == null || binding.Length <= 0 ? FrameLossReason.WriteFailed : FrameLossReason.OverBound);
                    Settle(offer.Sequence);
                    return Settled(SinkAnswer.OverBound);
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
                if (!_byId.TryGetValue(victim, out chosen) | !_byId.TryGetValue(arrival, out arriving)) return Settled(SinkAnswer.Closed);
                if (status == TemporaryStatus.Done || status == TemporaryStatus.AlreadyAbsent)
                {
                    Release(chosen);
                    return Reserve(arriving);
                }
                chosen.Phase = status == TemporaryStatus.Failed || status == TemporaryStatus.Unfinished ? Phase.Retained : Phase.Dead;
                Drop(arriving, FrameLossReason.OverBound);
                return Settled(SinkAnswer.OverBound);
            }
        }

        internal SinkAnswer Written(string frameId, TemporaryStatus status)
        {
            lock (_gate)
            {
                Entry entry;
                if (!_byId.TryGetValue(frameId, out entry)) return SinkAnswer.Closed;
                if (status == TemporaryStatus.Done)
                {
                    entry.Phase = Phase.Stored;
                    _storedBytes += entry.Bytes;
                    _storedFrames++;
                    Settle(entry.Sequence);
                    return SinkAnswer.Accepted;
                }
                if (status == TemporaryStatus.Expired || status == TemporaryStatus.Cancelled || status == TemporaryStatus.NotAdmitted)
                {
                    Release(entry);
                    Lose(entry.Point, entry.Receipt, entry.Sequence, FrameLossReason.WriteFailed);
                }
                else
                {
                    entry.Phase = status == TemporaryStatus.Unfinished ? Phase.Retained : Phase.Dead;
                    Lose(entry.Point, entry.Receipt, entry.Sequence, FrameLossReason.WriteFailed);
                }
                Settle(entry.Sequence);
                return SinkAnswer.OverBound;
            }
        }

        internal ProtectionAnswer Protect(FrameProtectionRequest request)
        {
            lock (_gate)
            {
                ImmutableArray<FrameProtection> none = ImmutableArray<FrameProtection>.Empty;
                if (_scope == null || _closed || request == null || request.Command == null || request.From == null || request.Cap < TimeSpan.Zero
                    || !FrameIdentity.SameExecutionId(request.Command.ExecutionId, _scope.Execution.ExecutionId)) return new ProtectionAnswer(ProtectionStatus.OverBound, null, none);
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
                        if (other.Ended || other.Windowed || other.Requirement != EvidenceRequirement.Optional) continue;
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
                return new ProtectionAnswer(ProtectionStatus.Open, candidate.Handle, displaced);
            }
        }

        // [Constraint] the first narrowing holds: a later call answers Windowed and changes nothing.
        internal ProtectionAnswer Narrow(FrameProtection protection, FrameWindow window, long admittedThrough)
        {
            lock (_gate)
            {
                ImmutableArray<FrameProtection> none = ImmutableArray<FrameProtection>.Empty;
                Guard guard = Find(protection);
                if (guard == null || guard.Ended) return new ProtectionAnswer(ProtectionStatus.AlreadyEnded, guard == null ? protection : guard.Handle, none);
                if (guard.Windowed) return new ProtectionAnswer(ProtectionStatus.Windowed, guard.Handle, none);
                if (window == null) return new ProtectionAnswer(ProtectionStatus.Open, guard.Handle, none);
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
        //   Unfinished: its return is never reported, so that pin is kept until Finish and the frame is never evicted.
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
            if (_reservedBytes + arriving.Bytes <= _scope.Terms.EvidenceByteBound && _reservedFiles < _scope.Terms.MaxExecutionFrames)
            {
                arriving.Phase = Phase.Writing;
                _reservedBytes += arriving.Bytes;
                _reservedFiles++;
                return new OfferPlan(OfferStep.Write, SinkAnswer.Accepted, _scope.Grant, arriving.FrameId, null);
            }
            Entry victim = Victim();
            if (victim == null)
            {
                Drop(arriving, FrameLossReason.OverBound);
                return Settled(SinkAnswer.OverBound);
            }
            if (victim.Phase == Phase.Stored)
            {
                _storedBytes -= victim.Bytes;
                _storedFrames--;
                _evicted = SampleWindows.Fold(_evicted, victim.Point, arriving.Receipt, victim.Sequence, FrameLossReason.None);
            }
            victim.Phase = Phase.Evicting;
            return new OfferPlan(OfferStep.Evict, SinkAnswer.Accepted, _scope.Grant, arriving.FrameId, victim.FrameId);
        }

        private Entry Victim()
        {
            for (int i = 0; i < _ring.Count; i++) if (_ring[i].Phase == Phase.Dead && _ring[i].Readers == 0) return _ring[i];
            for (int i = 0; i < _ring.Count; i++)
            {
                Entry entry = _ring[i];
                if (entry.Phase == Phase.Stored && entry.Readers == 0 && !CoveredByAny(entry)) return entry;
            }
            return null;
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

        private bool Fits(Guard candidate)
        {
            int windows = 1;
            for (int i = 0; i < _guards.Count; i++) if (!_guards[i].Ended && !_guards[i].Excluded) windows++;
            if (windows > _scope.Terms.MaxWindows) return false;
            long bytes = 0;
            int frames = 0;
            for (int i = 0; i < _ring.Count; i++)
            {
                Entry entry = _ring[i];
                if (entry.Phase != Phase.Writing && entry.Phase != Phase.Stored) continue;
                bool covered = Covers(candidate, entry);
                for (int j = 0; j < _guards.Count && !covered; j++)
                {
                    Guard other = _guards[j];
                    covered = !other.Ended && !other.Excluded && Covers(other, entry);
                }
                if (!covered) continue;
                bytes += entry.Bytes;
                frames++;
            }
            long limit = candidate.Requirement == EvidenceRequirement.Optional ? _scope.Terms.EvidenceByteBound - _scope.Terms.RequiredReserveBytes : _scope.Terms.EvidenceByteBound;
            return bytes <= limit && frames <= _scope.Terms.MaxExecutionFrames;
        }

        private bool CoveredByAny(Entry entry)
        {
            for (int i = 0; i < _guards.Count; i++) if (!_guards[i].Ended && Covers(_guards[i], entry)) return true;
            return false;
        }

        private static bool Covers(Guard guard, Entry entry)
        {
            if (guard.Windowed) return entry.Sequence <= guard.Mark && SampleWindows.Inside(entry.Point, guard.Window.From, guard.Window.To);
            return SampleWindows.InsideSpan(entry.Point, guard.From, guard.Cap);
        }

        private static bool Member(Guard guard, Entry entry)
        {
            return entry.Phase == Phase.Stored && entry.Sequence <= guard.Mark && SampleWindows.Inside(entry.Point, guard.Window.From, guard.Window.To);
        }

        private Guard Find(FrameProtection protection)
        {
            if (protection == null) return null;
            for (int i = 0; i < _guards.Count; i++) if (_guards[i].Handle.Identity == protection.Identity) return _guards[i];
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

        private static OfferPlan Settled(SinkAnswer answer)
        {
            return new OfferPlan(OfferStep.Answer, answer, null, null, null);
        }

        private static StoredFrame Index(Entry entry)
        {
            return new StoredFrame(entry.FrameId, entry.Session, entry.Binding, entry.Source, entry.Held, entry.Sequence);
        }
    }
}
