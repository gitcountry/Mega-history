//◆ Keep unique charge, bounded protections, promised retention, owed removals and one loss tally under a monitor.
//◆ Best-known arts: explicit state invariants; bounded memory; unique ownership; reclaim only what is established.
//◇ Minimal sufficiency: pending optional claims and two totals share the existing frame custody.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.BrowserAutomation.Operates_BrowserSessions;
namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    internal sealed class FramePoolState
    {
        //◆ Every read and write of the representation below happens inside this one monitor, and nothing inside
        //◆  it calls a surface, reads a clock or submits native work, so no caller is blocked behind another
        //◆  execution's I/O.
        private readonly object _gate = new object();
        //◆ One retained reference per accepted observation, in admission order: index 0 is the rolling end, and
        //◆  the same frame is never held twice however many windows promise it.
        private readonly List<FrameReference> _retained = new List<FrameReference>();
        //◆ Accepted promises block eviction, as do outstanding optional claims and standing extents.
        private readonly List<string> _promised = new List<string>();
        //◆ One claim per frame per unsettled submission. Totals count each frame once across claims and promises.
        private readonly List<string> _optionalClaims = new List<string>();
        private long _pinnedBytes;
        private int _pinnedFrames;
        //◆ Frames whose own file removal is owed: chosen for eviction and not established. Their reference and
        //◆  charge stay in this pool, so the custody still counts against the same bound and is never
        //◆  forgotten, and they are never selected or supplied again, because a refused removal cannot be told
        //◆  from a partial one. Only an established removal takes a frame out of the retained set.
        private readonly List<string> _pendingRemovals = new List<string>();
        //◆ One protected extent's own row: the authored command's key, the clock domain its ticks are
        //◆  compared only within, and its tick range. A foreign domain protects nothing and is never
        //◆  measured against.
        private readonly struct ProtectedExtent
        {
            internal ProtectedExtent(string key, string domain, long from, long to)
            { Key = key; Domain = domain; From = from; To = to; }
            internal string Key { get; }
            internal string Domain { get; }
            internal long From { get; }
            internal long To { get; }
        }
        //◆ Active protected extents: one row per authored command.
        private readonly List<ProtectedExtent> _protections = new List<ProtectedExtent>();
        //◆ One reservation's own row: the admitted sequence and its charged bytes, kept until the frame is
        //◆  either retained or released. The bytes stay charged, because those bytes may still reach the disk.
        private readonly struct Reservation
        {
            internal Reservation(long sequence, long bytes) { Sequence = sequence; Bytes = bytes; }
            internal long Sequence { get; }
            internal long Bytes { get; }
        }
        //◆ Reservations whose frame is submitted and not yet retained or released: one row per sequence.
        private readonly List<Reservation> _reservations = new List<Reservation>();
        //◆ One fixed tally per actually observed refusal cause, in the order the final snapshot reports them.
        //◆  Four causes, constant space, no growing list and no entry for work that was never refused.
        private readonly Tally _full = new Tally();
        private readonly Tally _overBound = new Tally();
        private readonly Tally _framingRefused = new Tally();
        private readonly Tally _writeFailed = new Tally();
        //◆ Whole offers admitted and not yet returned. It counts offers, never reservations: an Unfinished
        //◆  reservation deliberately outlives its call, so it could never report activity ending.
        private int _offersActing;
        private ExecutionBinding _binding;
        private CaptureTerms _terms;
        private MonotonicCut _executionCut;
        private long _byteCharge;
        private bool _started;
        private bool _closed;
        private bool _nativeRetired;

        //◆ Binds this pool to exactly one accepted execution, its frozen capture terms and its execution cut.
        //◆  A second begin, or a begin after the latch, answers false: a pool is never re-begun or adopted.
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

        //◆ Admits one whole offer atomically while this pool is open, so the admission test and the
        //◆  still-acting fact are one transition: no offer is admitted after admission closed, and no
        //◆  admitted offer can be overlooked by a retirement. False means this pool is not admitting.
        //◆ Precondition: a caller that receives true ends it in a guaranteed finally around its whole body,
        //◆  the framing answer and the application of its results included, not only the native call.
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

        //◆ One atomic admission of this frame's count and bytes against the frozen bounds, and the only place a
        //◆  charge is taken. It evicts nothing: making room needs an established file removal, which is native
        //◆  work and happens outside this monitor, so the caller frees room through ChooseEvictable and
        //◆  SettleEviction and reserves again. A granted reservation holds its charge until Retain or
        //◆  ReleaseReservation.
        //◆ An admission mark this pool already reserves or retains, a frame owed for removal included, is
        //◆  refused here, so a repeated sequence can neither charge twice nor overwrite that mark's live frame.
        internal bool TryReserve(FrameOffer frame)
        {
            if (frame == null || frame.Jpeg.IsDefault) return false;
            long bytes = frame.Jpeg.Length;
            lock (_gate)
            {
                if (!_started || _closed || _terms == null) return false;
                int maxFrames = _terms.MaxExecutionFrames;
                long maxBytes = _terms.EvidenceByteBound;
                if (maxFrames < 1 || bytes > maxBytes) return false;
                if (Retaining(frame.Sequence)) return false;
                if (ChargedCount() >= maxFrames || _byteCharge + bytes > maxBytes) return false;
                _reservations.Add(new Reservation(frame.Sequence, bytes));
                _byteCharge += bytes;
                return true;
            }
        }

        //◆ True once this admission mark has a reservation or a retained frame, one owed for removal included,
        //◆  so the caller tells a duplicate offer from a capacity refusal and never evicts a frame for it.
        internal bool Retains(long sequence)
        {
            lock (_gate) { return Retaining(sequence); }
        }

        //◆ Atomically marks the oldest frame with no promise, claim, standing extent or removal debt.
        //◆  It hands the frame back for file removal. The frame keeps its charge and
        //◆  leaves selection at once, so from this moment nothing can be supplied a frame whose file is being
        //◆  removed, and nothing can promise it. Null means nothing is evictable, a pool that stopped
        //◆  admitting included.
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

        //◆ The oldest frame of this pool whose own file removal is still owed, so one later offer needing room
        //◆  can retry that same exact removal before choosing anything further. Null means none is owed, or
        //◆  that this pool stopped admitting: once admission is closed no fresh native removal is submitted
        //◆  through the retry either, exactly as choosing a candidate refuses, so the offer can answer the
        //◆  closed pool honestly instead of reporting the retirement as unavailable retention.
        //◇ Deleting this exact previously owned candidate again is idempotent, and a successful return when
        //◇ the file is already absent establishes that it is gone, so no separate probe is needed and a
        //◇ refused removal is not a permanent loss of its capacity.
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

        //◆ The one place a retained charge is released: an established removal drops the reference and exactly
        //◆  its bytes, once, and forgets the owed removal. It is idempotent, so a repeated settlement of an
        //◆  already removed frame frees nothing a second time.
        //◆ An unestablished removal frees nothing and keeps both the reference and its charge owed, so the
        //◆  custody is never forgotten, the capacity is never invented and a later offer can retry it.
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

        //◆ Turns this frame's own reservation into its one retained reference. Without that reservation nothing
        //◆  is retained, so a late or foreign write never enters the pool; a frame already retained releases
        //◆  the duplicate reservation instead of charging the observation twice.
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

        //◆ Releases a reservation whose frame reached no storage at all. Unreturned native work keeps its
        //◆  reservation instead, so its bytes stay charged while they may still land.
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

        //◆ All or nothing: every named frame must already be a retained frame of this pool whose own removal is
        //◆  not owed, or nothing is promised. A frame promised again stays the one retained reference with the
        //◆  one charge it already has, so overlapping memberships share it rather than copying it.
        //◆ A frame already chosen for removal is refused with the whole membership: its file may already be
        //◆  partly gone, and an accepted promise must name only bytes this pool can still produce.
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

        //◆ One optional submission claims its whole group, or leaves every prior claim and charge intact.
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

        //◆ Only a new optional pin spends headroom. Already pinned frames add no bytes or slot.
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

        //◆ Holds one extent per authored command; a second extent for the same command is refused rather than
        //◆  widening or replacing the standing one, and so is one beyond maxExtents outstanding. A refusal adds
        //◆  nothing at all, so every extent already standing keeps protecting exactly what it did.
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

        //◆ Dropping the extent lets rolling eviction reclaim the frames no window claimed. An unresolved
        //◆  ending keeps it standing instead, because footage whose membership is unestablished is never
        //◆  evicted; false means this command holds no active extent.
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

        //◆ This window's borrowed membership: the retained frames admitted up to and including the mark whose
        //◆  represented sample point lies inside the extent, in admission order and only in that extent's own
        //◆  clock domain. Nothing is pinned by being selected: a frame stays borrowable only while a standing
        //◆  protection covers it or it is already promised, which is why covered reports whether any standing
        //◆  extent of that domain overlaps this window at all.
        //◆ Once this pool's native custody has actually ended no further frame can be admitted or evicted, so
        //◆  the protection filter is dropped and the answer is the stable final membership, covered always.
        //◆ truncated means this window's own frame bound ended the coverage before the extent did.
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
                    if (frame.Sequence > admissionMark) continue;
                    long tick = represented.ReceiptTick;
                    if (tick < fromTick || tick > toTick) continue;
                    if (!stable && !_promised.Contains(frame.Identity) && !WithinProtection(frame)) continue;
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

        //◆ Records one actually observed refusal of this pool's own temporary storage, at its represented
        //◆  sample point with the offer's own receipt observation beside it. Counts and bytes saturate rather
        //◆  than wrap, and a saturated count stops being complete.
        //◆ Nothing is recorded once both ownerships have actually ended, which is what makes the final snapshot
        //◆  immutable. It discards nothing to get there: retirement requires that no admitted offer is acting,
        //◆  so an offer's own observed refusal is always recorded before the summary can be fixed, and a pool
        //◆  that actually refused a frame can never answer a confident Empty.
        //◆ Ordinary eviction, an owed removal and expected cleanup are never refusals.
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

        //◆ The final loss summary: missing until this pool's native custody has actually ended, then one fixed
        //◆  entry per cause actually observed, in a stable order, and Empty exactly when none was. Each entry
        //◆  carries its own single cause with the temporary-storage stage, so no reader has to read a combined
        //◆  integer as a diagnosis.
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

        //◆ The first latch refuses every later offer. It ends no native custody: that answer belongs to the
        //◆  temporary-frame owner's own retirement.
        internal bool LatchClosed()
        {
            lock (_gate)
            {
                bool first = !_closed;
                _closed = true;
                return first;
            }
        }

        //◆ Records that both ownerships have actually ended: the native custody as its owner reported it, and
        //◆  this pool's own whole-offer activity, re-read atomically here. False means an admitted offer still
        //◆  acts, so nothing is retired and the caller stays owed.
        //◆ Native ownership and whole-offer ownership are distinct. The final membership and loss summary are
        //◆  fixed only once both have ended, so an admitted offer still applies its written frame and still
        //◆  records its observed refusal before anything is frozen; nothing is dropped to freeze an Empty.
        //◆ Only this observed fact, never a latch or a requested stop, authorizes the later selective cleanup.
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

        //◆ Every helper below reads or writes the representation and is called only inside the monitor.
        private int ChargedCount()
        {
            return _retained.Count + _reservations.Count;
        }

        private bool Evictable(FrameReference frame)
        {
            if (Pinned(frame)) return false;
            if (_pendingRemovals.Contains(frame.Identity)) return false;
            return !WithinProtection(frame);
        }

        //◆ True when some standing extent of that same clock domain shares any tick with this window, which is
        //◆  what makes a borrowed selection established rather than unknown. Ticks of other domains are never
        //◆  measured against it.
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

        //◆ This pool's own private representation of one cause's running total. It owns its own update and its
        //◆  own summary, so the totals leave the monitor only as an immutable value.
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

            //◆ One refused frame. The count and the refused bytes saturate rather than wrap, and a saturated
            //◆  count stops being complete instead of reporting a smaller total than was observed.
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

            //◆ One summary of this one cause at the temporary-storage stage: ordinary pipeline loss, one report
            //◆  per refused frame, the known-source envelope over represented sample points with the offers'
            //◆  own receipt bracket beside it, and the refused bytes this pool did not retain.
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
