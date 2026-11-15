//◆ Scope: Track unique frame charges, bounded extents, promises, owed removals and loss tallies under one lock.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.BrowserAutomation.Operates_BrowserSessions;
namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    internal sealed class FramePoolState
    {
        //◆ Invariant:    Every read and write of this representation holds the monitor. No surface, clock or native
        //◆               work crosses that monitor.
        private readonly object _gate = new object();
        //◆ Invariant:    One retained reference per accepted observation, in admission order.
        private readonly List<FrameReference> _retained = new List<FrameReference>();
        //◆ Invariant:    Promises, optional claims and standing extents each block rolling eviction.
        private readonly List<string> _promised = new List<string>();
        //◆ Invariant:    A frame can have one claim per unsettled submission, but uses one charge across claims and
        //◆               promises.
        private readonly List<string> _optionalClaims = new List<string>();
        private long _pinnedBytes;
        private int _pinnedFrames;
        //◆ Invariant:    An owed removal keeps its reference and charge but cannot be selected or promised. Only
        //◆               established absence releases it.
        private readonly List<string> _pendingRemovals = new List<string>();
        //◆ Invariant:    Compare an extent only in its own clock domain.
        private readonly struct ProtectedExtent
        {
            internal ProtectedExtent(string key, string domain, long from, long baseTo, long? tailTo = null)
            { Key = key; Domain = domain; From = from; BaseTo = baseTo; To = tailTo ?? baseTo; }
            internal string Key { get; }
            internal string Domain { get; }
            internal long From { get; }
            internal long BaseTo { get; }
            internal long To { get; }
        }
        private readonly List<ProtectedExtent> _protections = new List<ProtectedExtent>();
        private readonly struct Reservation
        {
            internal Reservation(long sequence, long bytes) { Sequence = sequence; Bytes = bytes; }
            internal long Sequence { get; }
            internal long Bytes { get; }
        }
        private readonly List<Reservation> _reservations = new List<Reservation>();
        //◆ Invariant:    One fixed loss tally per observed refusal cause. Work never refused has no entry.
        private readonly Tally _full = new Tally();
        private readonly Tally _overBound = new Tally();
        private readonly Tally _framingRefused = new Tally();
        private readonly Tally _writeFailed = new Tally();
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Track active offers apart from reservations.
        //◇   Because:    An unfinished reservation may outlive the offer that created it.
        private int _offersActing;
        private ExecutionBinding _binding;
        private CaptureTerms _terms;
        private MonotonicCut _executionCut;
        private long _byteCharge;
        private bool _started;
        private bool _closed;
        private bool _nativeRetired;

        internal bool Begin(ExecutionBinding binding, CaptureTerms terms, MonotonicCut executionCut)
        {
            lock (_gate)
            {
                if (_started || _closed) return false;
                _started = true;
                _binding = binding;
                _terms = terms;
                _executionCut = executionCut;
                return true;
            }
        }

        internal bool Admitting { get { lock (_gate) { return _started && !_closed; } } }

        //◆ Invariant:    Admission and whole-offer activity enter atomically, so retirement cannot overlook an admitted
        //◆               offer.
        //◆ Duty:
        //◆   Actor:      A caller receiving true.
        //◆   Do:         End the whole offer in a finally, including framing and result settlement.
        internal bool EnterOffer()
        {
            lock (_gate)
            {
                if (!_started || _closed) return false;
                _offersActing++;
                return true;
            }
        }

        internal void LeaveOffer()
        {
            lock (_gate)
            {
                if (_offersActing > 0) _offersActing--;
            }
        }

        internal bool OffersActing { get { lock (_gate) { return _offersActing > 0; } } }

        internal ExecutionBinding Binding { get { lock (_gate) { return _binding; } } }

        internal CaptureTerms Terms { get { lock (_gate) { return _terms; } } }

        internal MonotonicCut ExecutionCut { get { lock (_gate) { return _executionCut; } } }

        //◆ Invariant:    Reserve one count and its bytes atomically against the frozen bounds. A duplicate reserved or
        //◆               retained mark cannot charge or overwrite again.
        //◆ Duty:
        //◆   Actor:      The caller.
        //◆   Do:         Perform eviction outside this monitor through ChooseEvictable and SettleEviction before
        //◆               retrying a reservation.
        internal bool TryReserve(FrameOffer frame)
        {
            return frame != null && frame.Sequence >= 0 && !frame.Jpeg.IsDefault
                && TryReserve(frame.Sequence, frame.Jpeg.Length);
        }

        internal bool TryReserve(long sequence, long bytes)
        {
            lock (_gate)
            {
                if (!_started || _closed || _terms == null) return false;
                int maxFrames = _terms.MaxExecutionFrames;
                long maxBytes = _terms.EvidenceByteBound;
                if (maxFrames < 1 || bytes > maxBytes) return false;
                if (Retaining(sequence)) return false;
                if (ChargedCount() >= maxFrames || _byteCharge + bytes > maxBytes) return false;
                _reservations.Add(new Reservation(sequence, bytes));
                _byteCharge += bytes;
                return true;
            }
        }

        internal bool Retains(long sequence)
        {
            lock (_gate) { return Retaining(sequence); }
        }

        //◆ Invariant:    Mark only this retained still image when it has no promise, claim or removal already owed.
        //◆               Its charge stays until the removal is established.
        internal bool RequestUnpromisedImageRemoval(FrameReference frame)
        {
            lock (_gate)
            {
                if (_closed || frame == null || frame.Sequence >= 0) return false;
                int index = IndexOfRetained(frame.Identity);
                if (index < 0 || !ReferenceEquals(_retained[index], frame) || Pinned(frame)) return false;
                if (_pendingRemovals.Contains(frame.Identity)) return false;
                _pendingRemovals.Add(frame.Identity);
                return true;
            }
        }

        //◆ Invariant:    Atomically choose the oldest unprotected frame with no promise, claim or removal debt. Exclude
        //◆               it from selection and promising immediately, keeping its charge.
        internal FrameReference ChooseEvictable()
        {
            lock (_gate)
            {
                if (!_started || _closed) return null;
                for (int i = 0; i < _retained.Count; i++)
                {
                    FrameReference frame = _retained[i];
                    if (!Evictable(frame)) continue;
                    _pendingRemovals.Add(frame.Identity);
                    return frame;
                }
                return null;
            }
        }

        //◆ Duty:
        //◆   Actor:      The pool.
        //◆   Do:         Retry the oldest owed removal on a later offer needing room. Once admission closes, submit
        //◆               neither a new nor an owed removal.
        //◆ BoundInference:
        //◆   From:       A successful repeat removal of the exact file.
        //◆   Warrants:   Absence is established even if the prior removal already deleted it.
        internal FrameReference PendingRemoval()
        {
            lock (_gate)
            {
                if (!_started || _closed) return null;
                for (int i = 0; i < _retained.Count; i++)
                {
                    FrameReference frame = _retained[i];
                    if (_pendingRemovals.Contains(frame.Identity)) return frame;
                }
                return null;
            }
        }

        //◆ Invariant:    An established removal releases its one retained charge and reference exactly once.
        //◆               Unestablished absence releases neither.
        internal void SettleEviction(FrameReference frame, bool removed)
        {
            if (frame == null || !removed) return;
            lock (_gate)
            {
                int at = IndexOfRetained(frame.Identity);
                if (at < 0) return;
                if (_retained[at].Content != null) _byteCharge -= _retained[at].Content.Length;
                _retained.RemoveAt(at);
                _pendingRemovals.Remove(frame.Identity);
            }
        }

        //◆ Invariant:    Only a matching reservation becomes a retained reference. A duplicate retained frame releases
        //◆               the reservation without a second charge.
        internal void Retain(FrameReference frame)
        {
            if (frame == null || frame.Content == null) return;
            lock (_gate)
            {
                int pending = IndexOfPending(frame.Sequence);
                if (pending < 0) return;
                _byteCharge -= _reservations[pending].Bytes;
                _reservations.RemoveAt(pending);
                if (IndexOfRetained(frame.Identity) >= 0) return;
                _retained.Add(frame);
                _byteCharge += frame.Content.Length;
            }
        }

        //◆ Precondition: Release a reservation only if no storage work was submitted.
        internal void ReleaseReservation(long sequence)
        {
            lock (_gate)
            {
                int pending = IndexOfPending(sequence);
                if (pending < 0) return;
                _byteCharge -= _reservations[pending].Bytes;
                _reservations.RemoveAt(pending);
            }
        }

        //◆ Invariant:    Promise the entire retained membership or none. A frame with an owed removal cannot be
        //◆               promised, and sharing a frame never charges it again.
        internal bool Promise(ImmutableArray<FrameReference> frames)
        {
            if (frames.IsDefault) return false;
            lock (_gate)
            {
                for (int i = 0; i < frames.Length; i++)
                {
                    FrameReference frame = frames[i];
                    if (frame == null || IndexOfRetained(frame.Identity) < 0) return false;
                    if (_pendingRemovals.Contains(frame.Identity)) return false;
                }
                for (int i = 0; i < frames.Length; i++)
                {
                    string identity = frames[i].Identity;
                    if (_promised.Contains(identity)) continue;
                    if (!_optionalClaims.Contains(identity))
                        ChargePin(_retained[IndexOfRetained(identity)]);
                    _promised.Add(identity);
                }
                return true;
            }
        }

        //◆ Invariant:    Claim the whole optional group or leave all claims and charges unchanged.
        internal bool ClaimOptional(ImmutableArray<FrameReference> frames)
        {
            if (frames.IsDefault) return false;
            if (frames.Length == 0) return true;
            lock (_gate)
            {
                var identities = new Dictionary<string, byte>();
                long newBytes = 0;
                int newFrames = 0;
                foreach (FrameReference frame in frames)
                {
                    if (frame == null) return false;
                    if (identities.ContainsKey(frame.Identity)) continue;
                    identities.Add(frame.Identity, 0);
                    int at = IndexOfRetained(frame.Identity);
                    if (at < 0 || _pendingRemovals.Contains(frame.Identity)) return false;
                    FrameReference retained = _retained[at];
                    if (Pinned(retained)) continue;
                    newBytes += retained.Content.Length;
                    newFrames++;
                }
                if (newFrames > 0 && !_nativeRetired && !LeavesRequiredReserve(newBytes, newFrames)) return false;
                _pinnedBytes += newBytes;
                _pinnedFrames += newFrames;
                foreach (var identity in identities) _optionalClaims.Add(identity.Key);
                return true;
            }
        }

        internal void ReleaseOptional(ImmutableArray<FrameReference> frames)
        {
            if (frames.IsDefaultOrEmpty) return;
            lock (_gate)
            {
                var identities = new Dictionary<string, byte>();
                foreach (FrameReference frame in frames)
                {
                    if (identities.ContainsKey(frame.Identity)) continue;
                    identities.Add(frame.Identity, 0);
                    if (!_optionalClaims.Remove(frame.Identity) || Pinned(frame)) continue;
                    _pinnedBytes -= _retained[IndexOfRetained(frame.Identity)].Content.Length;
                    _pinnedFrames--;
                }
            }
        }

        private bool LeavesRequiredReserve(long newBytes, int newFrames)
        {
            long reserve = _terms.RequiredReserveBytes;
            if (reserve == 0) return true;
            if (_terms.MaxJpegBytes <= 0) return false;
            long bytes = Math.Min(reserve, _terms.EvidenceByteBound);
            long frames = Math.Min((reserve - 1) / _terms.MaxJpegBytes + 1, _terms.MaxExecutionFrames);
            return _pinnedBytes <= _terms.EvidenceByteBound - bytes - newBytes
                && _pinnedFrames <= _terms.MaxExecutionFrames - frames - newFrames;
        }

        private bool Pinned(FrameReference frame)
        {
            return _promised.Contains(frame.Identity) || _optionalClaims.Contains(frame.Identity);
        }

        private void ChargePin(FrameReference frame)
        {
            _pinnedBytes += frame.Content.Length;
            _pinnedFrames++;
        }

        internal int ActiveProtections { get { lock (_gate) { return _protections.Count; } } }

        //◆ Invariant:    One extent per command within the outstanding count bound. Refusal adds nothing and leaves
        //◆               every prior extent intact.
        internal bool Protect(string key, string clockDomain, long fromTick, long toTick, int maxExtents)
        {
            lock (_gate)
            {
                if (!_started || _closed) return false;
                if (toTick < fromTick) return false;
                if (_protections.Count >= maxExtents) return false;
                if (IndexOfProtection(key) >= 0) return false;
                _protections.Add(new ProtectedExtent(key, clockDomain, fromTick, toTick));
                return true;
            }
        }

        internal bool HoldFailureTail(string key, ObservationTime requestedEnd, long maximumTail, int maxExtents)
        {
            lock (_gate)
            {
                int at = IndexOfProtection(key);
                if (!_started || _closed || at < 0 || _protections.Count >= maxExtents) return false;
                ProtectedExtent extent = _protections[at];
                long to = requestedEnd.ReceiptTick;
                if (requestedEnd.ClockDomain != extent.Domain || to < extent.From) return false;
                if (to > extent.BaseTo && (ulong)to - (ulong)extent.BaseTo > (ulong)maximumTail) return false;
                if (to > extent.To)
                    _protections[at] = new ProtectedExtent(extent.Key, extent.Domain, extent.From, extent.BaseTo, to);
                return true;
            }
        }

        internal ProtectionStanding ProtectBoundary(string key, string clockDomain, long fromTick,
            long toTick, int maxExtents)
        {
            lock (_gate)
            {
                if (!_started) return ProtectionStanding.Refused;
                if (_closed) return ProtectionStanding.EvictionClosed;
                return Protect(key, clockDomain, fromTick, toTick, maxExtents)
                    ? ProtectionStanding.Protected : ProtectionStanding.Refused;
            }
        }

        //◆ BoundInference:
        //◆   From:       The accepted end standing.
        //◆   Warrants:   Unresolved keeps an extent. Positive settlement drops it so unpromised frames may be
        //◆               reclaimed. False means the command has no active extent.
        internal bool EndProtection(string key, bool keepUnresolved)
        {
            lock (_gate)
            {
                int at = IndexOfProtection(key);
                if (at < 0) return false;
                if (keepUnresolved) return true;
                _protections.RemoveAt(at);
                return true;
            }
        }

        //◆ Invariant:    Before retirement each borrowed frame needs standing same-domain protection. A promise
        //◆               keeps the frame retained without extending its protection. Retirement ends this filter.
        //◆ BoundInference:
        //◆   From:       Truncated selection.
        //◆   Warrants:   The window's own frame bound stopped borrowing before the requested extent ended.
        internal ImmutableArray<FrameReference> SelectBorrowed(string clockDomain, long fromTick, long toTick,
            long admissionMark, int maxFrames, out bool truncated, out bool covered)
        {
            bool bound = false;
            lock (_gate)
            {
                bool stable = _nativeRetired;
                covered = stable || Overlapping(clockDomain, fromTick, toTick);
                var chosen = new List<FrameReference>();
                for (int i = 0; covered && i < _retained.Count; i++)
                {
                    FrameReference frame = _retained[i];
                    if (_pendingRemovals.Contains(frame.Identity)) continue;
                    ObservationTime represented = frame.Represented;
                    if (represented == null || represented.ClockDomain != clockDomain) continue;
                    if (frame.Sequence < 0 || frame.Sequence > admissionMark) continue;
                    long tick = represented.ReceiptTick;
                    if (tick < fromTick || tick > toTick) continue;
                    if (!stable && !WithinProtection(frame)) continue;
                    if (chosen.Count >= maxFrames)
                    {
                        bound = true;
                        break;
                    }
                    chosen.Add(frame);
                }
                truncated = bound;
                return ImmutableArray.Create(chosen.ToArray());
            }
        }

        //◆ Invariant:    Count only observed storage refusals, with represented sample points and receipt coordinates.
        //◆               Counts and bytes saturate, and count saturation makes completeness unestablished.
        //◆ Invariant:    The summary is immutable after both owners end. Each admitted offer settles its loss before
        //◆               that boundary.
        //◆ Scope:
        //◆   Covers:     Temporary storage refusal.
        //◆   Excludes:   Ordinary eviction, owed removal and expected cleanup.
        internal void TallyLoss(FrameLossReason reason, ObservationTime represented, ObservationTime receipt,
            long bytes)
        {
            lock (_gate)
            {
                if (_nativeRetired) return;
                Tally tally = Of(reason);
                if (tally != null) tally.Record(represented, receipt, bytes);
            }
        }

        //◆ BoundInference:
        //◆   From:       A final loss snapshot.
        //◆   Warrants:   Before native retirement it is missing. Afterwards it has one fixed entry per observed refusal
        //◆               cause, in stable order, with Empty meaning none.
        internal ImmutableArray<FrameLoss> ReadLosses()
        {
            lock (_gate)
            {
                if (!_nativeRetired) return default(ImmutableArray<FrameLoss>);
                var summaries = new List<FrameLoss>();
                if (_full.Count > 0) summaries.Add(_full.Summarise(FrameLossReason.Full));
                if (_overBound.Count > 0) summaries.Add(_overBound.Summarise(FrameLossReason.OverBound));
                if (_framingRefused.Count > 0)
                    summaries.Add(_framingRefused.Summarise(FrameLossReason.FramingRefused));
                if (_writeFailed.Count > 0) summaries.Add(_writeFailed.Summarise(FrameLossReason.WriteFailed));
                if (summaries.Count == 0) return ImmutableArray<FrameLoss>.Empty;
                return ImmutableArray.Create(summaries.ToArray());
            }
        }

        internal bool LatchClosed()
        {
            lock (_gate)
            {
                bool first = !_closed;
                _closed = true;
                return first;
            }
        }

        //◆ Invariant:    Fix final membership and losses only after native retirement is observed and no whole offer
        //◆               still acts. Only that observed end authorizes cleanup.
        internal bool MarkNativeRetired()
        {
            lock (_gate)
            {
                if (_offersActing > 0) return false;
                _nativeRetired = true;
                return true;
            }
        }

        internal bool NativeRetired { get { lock (_gate) { return _nativeRetired; } } }

        private int ChargedCount()
        {
            return _retained.Count + _reservations.Count;
        }

        private bool Evictable(FrameReference frame)
        {
            if (frame.Sequence < 0 || Pinned(frame)) return false;
            if (_pendingRemovals.Contains(frame.Identity)) return false;
            return !WithinProtection(frame);
        }

        private bool Overlapping(string clockDomain, long fromTick, long toTick)
        {
            for (int i = 0; i < _protections.Count; i++)
            {
                ProtectedExtent extent = _protections[i];
                if (extent.Domain != clockDomain) continue;
                if (extent.From <= toTick && fromTick <= extent.To) return true;
            }
            return false;
        }

        private Tally Of(FrameLossReason reason)
        {
            if (reason == FrameLossReason.Full) return _full;
            if (reason == FrameLossReason.OverBound) return _overBound;
            if (reason == FrameLossReason.FramingRefused) return _framingRefused;
            if (reason == FrameLossReason.WriteFailed) return _writeFailed;
            return null;
        }

        private sealed class Tally
        {
            private bool _countComplete = true;
            private long _knownSource;
            private long _bytes;
            private ObservationTime _firstSource;
            private ObservationTime _lastSource;
            private ObservationTime _firstReceipt;
            private ObservationTime _lastReceipt;

            internal long Count { get; private set; }

            internal void Record(ObservationTime represented, ObservationTime receipt, long bytes)
            {
                if (Count == long.MaxValue)
                {
                    _countComplete = false;
                    return;
                }
                Count++;
                _bytes = bytes > 0 && _bytes > long.MaxValue - bytes ? long.MaxValue : _bytes + bytes;
                if (represented != null)
                {
                    _knownSource++;
                    if (_firstSource == null) _firstSource = represented;
                    _lastSource = represented;
                }
                if (receipt == null) return;
                if (_firstReceipt == null) _firstReceipt = receipt;
                _lastReceipt = receipt;
            }

            //◆ BoundInference:
            //◆   From:       One temporary-storage loss entry.
            //◆   Warrants:   One observed cause with its comparable represented sample envelope, receipt bracket and
            //◆               refused bytes.
            internal FrameLoss Summarise(FrameLossReason reason)
            {
                return new FrameLoss(FrameLossStage.TemporaryStorage, FrameLossGroup.Ordinary, reason, Count,
                    _countComplete, Count, 0L, _knownSource, _knownSource == Count, _firstSource, _lastSource,
                    _firstReceipt, _lastReceipt, _bytes);
            }
        }

        private bool Retaining(long sequence)
        {
            if (IndexOfPending(sequence) >= 0) return true;
            for (int i = 0; i < _retained.Count; i++) if (_retained[i].Sequence == sequence) return true;
            return false;
        }

        private bool WithinProtection(FrameReference frame)
        {
            ObservationTime represented = frame.Represented;
            if (represented == null) return false;
            long tick = represented.ReceiptTick;
            for (int i = 0; i < _protections.Count; i++)
            {
                ProtectedExtent extent = _protections[i];
                if (extent.Domain != represented.ClockDomain) continue;
                if (tick >= extent.From && tick <= extent.To) return true;
            }
            return false;
        }

        private int IndexOfRetained(string identity)
        {
            for (int i = 0; i < _retained.Count; i++) if (_retained[i].Identity == identity) return i;
            return -1;
        }

        private int IndexOfPending(long sequence)
        {
            for (int i = 0; i < _reservations.Count; i++) if (_reservations[i].Sequence == sequence) return i;
            return -1;
        }

        private int IndexOfProtection(string key)
        {
            for (int i = 0; i < _protections.Count; i++) if (_protections[i].Key == key) return i;
            return -1;
        }
    }
}
