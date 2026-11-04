//◆ Keep delivery, bounded protection, borrowed selection, rolling reclamation and final loss truth in one owner.
//◆ Best-known arts: single resource owner; atomic promise/charge; two-phase reclaim with I/O outside the lock.
//◇ Minimal sufficiency: one charged frame per observation; no pin list, payload copy or reclaim activity.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    internal sealed class FrameBuffer : IFrameSink, IFrameProtection, IWindowFrames,
        IFramePoolRetirement, ITemporaryFrameCleanup
    {
        private readonly ITemporaryFrames _files;
        private readonly FramePoolState _state;
        private readonly IJpegFramingRules _jpeg;
        //◆ Supplied clock, read only to check whether an original cut has already ended before submitting or
        //◆  answering.
        private readonly TimeProvider _time;

        internal FrameBuffer(ITemporaryFrames files, FramePoolState state, IJpegFramingRules jpeg,
            TimeProvider time)
        {
            _files = files;
            _state = state;
            _jpeg = jpeg;
            _time = time;
        }

        //◆ Accepted only once this offer's promised retention is established. Count and bytes are reserved
        //◆  before anything is allocated, the declared length is bounded before the one copy of the bytes, and
        //◆  that same owned buffer is what the framing rules inspect and what the native write submits.
        //◆ Outcomes: OverBound is this unit's own capacity or declared-bound refusal; Closed is a pool that is
        //◆  not admitting this execution, whose own execution cut has ended, or that is retired; Unavailable is
        //◆  retention that failed or stays unestablished, which includes bytes the framing rules refuse, an
        //◆  admission mark this pool already holds, and room that no established file removal could free. A
        //◆  reservation is released only when nothing was submitted: unreturned native work keeps its charge.
        //◆ One atomic admission covers this whole offer, not only its native write: the framing answer, the
        //◆  eviction turns, the write and the application of all their results happen inside it, and it ends in
        //◆  a guaranteed finally. A retirement is therefore never reported while any of that is still to come.
        public SinkAnswer Offer(FrameOffer offer)
        {
            if (offer == null) return SinkAnswer.Closed;
            if (!_state.EnterOffer()) return SinkAnswer.Closed;
            try
            {
                return AdmittedOffer(offer);
            }
            finally { _state.LeaveOffer(); }
        }

        private SinkAnswer AdmittedOffer(FrameOffer offer)
        {
            ExecutionBinding binding = _state.Binding;
            CaptureTerms terms = _state.Terms;
            if (binding == null || terms == null || offer.Jpeg.IsDefault) return SinkAnswer.Closed;
            if (!string.Equals(binding.ExecutionId, offer.ExecutionId, StringComparison.OrdinalIgnoreCase))
                return SinkAnswer.Closed;
            //◆ The local sample point is derived once here and used for every answer about this frame, so the
            //◆  written reference and any refusal summary state the same rule over the same coordinate.
            ObservationTime represented = Represented(offer.Source);
            if (offer.Jpeg.Length > terms.MaxJpegBytes)
            {
                _state.TallyLoss(FrameLossReason.OverBound, represented, offer.Source, offer.Jpeg.Length);
                return SinkAnswer.OverBound;
            }
            MonotonicCut cut = _state.ExecutionCut;
            if (cut.End(_time.GetElapsedTime(cut.EntryTimestamp), false) != CutEnd.None) return SinkAnswer.Closed;
            SinkAnswer reserved = Reserve(offer, binding, cut);
            if (reserved != SinkAnswer.Accepted)
            {
                //◆ Only this pool's own capacity refusal of a frame it does not already hold is a loss of that
                //◆  observation. A duplicate admission mark keeps its own retained frame, and a pool that
                //◆  stopped admitting is a retirement, not a capacity shortage: neither is tallied, so no
                //◆  retirement race reaches the final summary, or a consumer's diagnosis, as a capacity loss.
                bool ownCapacity = reserved != SinkAnswer.Closed && !_state.Retains(offer.Sequence);
                if (ownCapacity)
                    _state.TallyLoss(FrameLossReason.Full, represented, offer.Source, offer.Jpeg.Length);
                return reserved;
            }
            byte[] bytes = new byte[offer.Jpeg.Length];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = offer.Jpeg[i];
            JpegFrameCheck check = _jpeg.Inspect(bytes,
                new RepresentationBounds(terms.MaxJpegBytes, terms.FrameWidth, terms.FrameHeight));
            if (check == null || check.Refusal != QualificationRefusal.None)
            {
                _state.ReleaseReservation(offer.Sequence);
                bool declaredBound = check != null && check.Refusal == QualificationRefusal.OverBound;
                _state.TallyLoss(declaredBound ? FrameLossReason.OverBound : FrameLossReason.FramingRefused,
                    represented, offer.Source, bytes.Length);
                return declaredBound ? SinkAnswer.OverBound : SinkAnswer.Unavailable;
            }
            FrameWriteAnswer written = _files.Write(binding, offer, represented, bytes, cut,
                CancellationToken.None);
            if (written != null && written.Standing == FrameWriteStanding.Written && written.Frame != null)
            {
                _state.Retain(written.Frame);
                return SinkAnswer.Accepted;
            }
            if (written == null || written.Standing != FrameWriteStanding.Unfinished)
                _state.ReleaseReservation(offer.Sequence);
            //◆ A failed or unfinished write of an admitted offer is always this pool's own storage failure and
            //◆  never a normal closure, so it is recorded even when a retirement was requested meanwhile: the
            //◆  native owner is asked to retire only once no admitted offer is acting, so this write cannot
            //◆  have been refused merely because that request arrived.
            _state.TallyLoss(FrameLossReason.WriteFailed, represented, offer.Source, bytes.Length);
            return SinkAnswer.Unavailable;
        }

        //◆ Binds this pool to exactly one accepted execution, its frozen capture terms and the execution's own
        //◆  cut. Protected means this pool is admitting that execution; a second begin, an activation without
        //◆  frozen capture terms, or a begin after retirement is Refused.
        public ProtectionAnswer Begin(ActivationSnapshot activation, MonotonicCut executionCut)
        {
            if (activation == null || activation.Binding == null || activation.Policy == null
                || activation.Policy.Terms == null || activation.Policy.Terms.Capture == null)
                return Refused("the activation carries no frozen capture terms");
            if (!_state.Begin(activation.Binding, activation.Policy.Terms.Capture, executionCut))
                return Refused("this frame pool is already begun or retired");
            return new ProtectionAnswer(ProtectionStanding.Protected, null);
        }

        //◆ Holds one active extent for this authored command: while it stands, every frame whose represented
        //◆  sample point lies in [From, From+Cap] of the extent's own clock domain survives rolling eviction
        //◆  and is what a window may borrow, frames admitted after this call included. Protected means it
        //◆  stands.
        //◆ Refused: a second extent for the same command, a missing coordinate or domain, a cap no tick
        //◆  coordinate can carry, a span above the frozen ceiling of LeadIn plus the active maximum, or one
        //◆  beyond MaxWindows outstanding extents. A refusal holds nothing new, so every standing extent keeps
        //◆  protecting exactly what it did, and the unprotected span is then honestly unknown: a later window
        //◆  over it is Unresolved rather than an empty answer.
        //◇ The ceiling is the frozen terms' own total, not a second copy of the window rule's
        //◇ min(lineTimeout, active maximum) arithmetic, which stays with its owner.
        public ProtectionAnswer Protect(CommandReference command, ProtectionSpec protection)
        {
            string key = Key(command);
            if (key == null || protection == null || protection.From == null
                || string.IsNullOrEmpty(protection.From.ClockDomain))
                return Refused("the protection names no command and extent");
            CaptureTerms terms = _state.Terms;
            if (terms == null) return Refused("this frame pool was never begun");
            long from = protection.From.ReceiptTick;
            long capTicks = protection.Cap.Ticks;
            if (capTicks < 0 || from > long.MaxValue - capTicks)
                return Refused("the protected extent does not fit one tick coordinate");
            if (capTicks > terms.LeadIn.Ticks + terms.ActiveProtectionMaximum.Ticks)
                return Refused("the requested span exceeds the frozen lead-in plus active protection maximum");
            if (!_state.Protect(key, protection.From.ClockDomain, from, from + capTicks, terms.MaxWindows))
                return Refused(_state.ActiveProtections >= terms.MaxWindows
                    ? "the frozen maximum of outstanding protected extents already stands"
                    : "this command already holds an active protection");
            return new ProtectionAnswer(ProtectionStanding.Protected, null);
        }

        //◆ Retains exactly the accepted membership. Protected means every named frame is now an accepted
        //◆  promise that no capacity policy may evict; each stays the one retained reference and the one charge
        //◆  it already is, so a frame accepted by several windows or stills is neither copied nor charged
        //◆  again. All or nothing: an unestablished membership, or a frame this pool does not retain, is
        //◆  Refused and promises nothing.
        //◆ Omission is not rejection: a frame this call leaves out keeps whatever standing extent covers it and
        //◆  loses nothing here, so unknown acceptance is never cleared by an incomplete membership.
        //◆ Excludes: the window or still identity that accepted these frames stays with the caller's own
        //◆  record. This unit protects physical frames and holds no identity of its consumers' evidence.
        public ProtectionAnswer MarkPromised(ImmutableArray<FrameReference> acceptedFrames)
        {
            if (acceptedFrames.IsDefault) return Refused("the accepted membership is unestablished");
            if (!_state.Promise(acceptedFrames))
                return Refused("the accepted membership names a frame this pool does not retain");
            return new ProtectionAnswer(ProtectionStanding.Protected, null);
        }

        public ProtectionAnswer ClaimOptional(ImmutableArray<FrameReference> frames)
        {
            return _state.ClaimOptional(frames)
                ? new ProtectionAnswer(ProtectionStanding.Protected, null)
                : Refused("an optional frame is unavailable or the required reserve leaves no room for this group");
        }

        public void ReleaseOptional(ImmutableArray<FrameReference> frames)
        {
            _state.ReleaseOptional(frames);
        }

        //◆ Hold this boundary's exact extent unless eviction is already closed.
        public ProtectionAnswer ProtectBoundary(string windowId, WindowDecision extent)
        {
            CaptureTerms terms = _state.Terms;
            if (string.IsNullOrEmpty(windowId) || terms == null || extent == null
                || extent.Kind != WindowDecisionKind.Window || extent.From == null || extent.To == null
                || string.IsNullOrEmpty(extent.From.ClockDomain)
                || extent.From.ClockDomain != extent.To.ClockDomain)
                return Refused("the boundary names no comparable window");
            long from = extent.From.ReceiptTick;
            long to = extent.To.ReceiptTick;
            long maximum = terms.LeadIn.Ticks + terms.ActiveProtectionMaximum.Ticks;
            if (to < from || (ulong)to - (ulong)from > (ulong)maximum)
                return Refused("the boundary exceeds the frozen protection span");
            ProtectionStanding standing = _state.ProtectBoundary("boundary:" + windowId,
                extent.From.ClockDomain, from, to, terms.MaxWindows);
            return new ProtectionAnswer(standing, null);
        }

        public ProtectionAnswer EndBoundaryProtection(string windowId, ProtectionStanding standing)
        {
            return EndProtection(string.IsNullOrEmpty(windowId) ? null : "boundary:" + windowId, standing);
        }

        //◆ The caller declares how the protected line ended, and the answer repeats that standing. Unresolved
        //◆  keeps the extent standing, because Record acceptance that is unknown must stay protected. Released
        //◆  and Selected are positive resolutions and drop it: nothing was requested or the membership was
        //◆  already promised, so frames this pool does not hold as accepted promises become reclaimable.
        //◆  Protected and Refused are not endings, and a command holding no active extent is Refused.
        //◆ Precondition: the accepted promise for this command's frames precedes this call. Ending an extent
        //◆  ends the borrowing that let them be selected, and this unit cannot observe a caller that ends first.
        public ProtectionAnswer EndProtection(CommandReference command, ProtectionStanding standing)
        {
            return EndProtection(Key(command), standing);
        }

        private ProtectionAnswer EndProtection(string key, ProtectionStanding standing)
        {
            if (key == null) return Refused("the ending names no command");
            bool ending = standing == ProtectionStanding.Released || standing == ProtectionStanding.Selected
                || standing == ProtectionStanding.Unresolved;
            if (!ending) return Refused("standing " + standing + " is not an ending");
            if (!_state.EndProtection(key, standing == ProtectionStanding.Unresolved))
                return Refused("this command holds no active protection");
            return new ProtectionAnswer(standing, null);
        }

        //◆ One window's membership, borrowed from the retained frames only: those admitted up to and including
        //◆  the frozen admission mark whose represented sample point lies inside the extent, in admission order
        //◆  and only in the extent's own clock domain. Before this pool's native custody has actually ended a
        //◆  frame is borrowable only while it is an accepted promise or a standing protection covers it, so a
        //◆  narrower protection yields the covered membership and the uncovered portions are declared missing.
        //◆  Once that custody has actually ended nothing can be admitted or evicted, so the answer is the
        //◆  stable final membership and needs no extent or command at all.
        //◆ Unresolved means nothing was established: a decision that is not a Window, a missing or mismatched
        //◆  coordinate, an extent that ends before it begins, an unestablished admission mark, a pool never
        //◆  begun, a cut that has ended, or, before retirement, no standing extent covering any of this window.
        //◆  It carries missing frames and missing extents, never a healthy empty selection, and no reason:
        //◆  WindowFrames has no reason field, so the caller's own gap fact owns why.
        //◆ Selecting borrows and pins nothing: the caller keeps its extent until MarkPromised settles the
        //◆  membership, which is what protects an unknown Record outcome.
        public WindowFrames Select(WindowDecision window, long admissionMark, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (window == null || window.Kind != WindowDecisionKind.Window || window.From == null
                || window.To == null || string.IsNullOrEmpty(window.From.ClockDomain)
                || window.From.ClockDomain != window.To.ClockDomain) return Unresolved();
            if (admissionMark < 0 || window.To.ReceiptTick < window.From.ReceiptTick) return Unresolved();
            if (cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested)
                != CutEnd.None) return Unresolved();
            CaptureTerms terms = _state.Terms;
            if (terms == null) return Unresolved();
            bool truncated;
            bool covered;
            ImmutableArray<FrameReference> frames = _state.SelectBorrowed(window.From.ClockDomain,
                window.From.ReceiptTick, window.To.ReceiptTick, admissionMark, terms.MaxFramesPerWindow,
                out truncated, out covered);
            if (!covered) return Unresolved();
            return new WindowFrames(ProtectionStanding.Selected, frames, Missing(window, frames, truncated));
        }

        //◆ Admission closes first. Then this pool's own admitted offers must have ended before the native owner
        //◆  is asked to retire at all: an admitted offer still has its framing answer, its write and the
        //◆  application of those results to come, and none of that may land after a reported retirement.
        //◆  Retired therefore requires both ownerships ended, the native custody as its owner reports it and
        //◆  this pool's whole-offer activity; anything else is Owed with that fact.
        //◆ This call waits for nothing and joins nothing, exactly as before: a lapsed cut, a withdrawn caller
        //◆  or a requested stop bounds a wait, never the custody, and a later call answers Retired once the
        //◆  offer and the native work have actually ended.
        //◇ Not asking the native owner to retire while an offer acts is also what keeps a failed write honest:
        //◇ a write of an admitted offer can never be refused merely because retirement was requested, so a
        //◇ normal closure is never recorded as a storage failure.
        public CaptureAnswer Finish(MonotonicCut cut, CancellationToken cancellation)
        {
            _state.LatchClosed();
            if (_state.OffersActing) return StillOffering();
            CaptureAnswer ended = _files.Finish(cut, cancellation);
            if (ended == null)
                return new CaptureAnswer(CaptureStanding.Owed, null, RecordFault.Unestablished,
                    "the temporary frame custody gave no answer");
            if (ended.Standing == CaptureStanding.Retired && !_state.MarkNativeRetired()) return StillOffering();
            return ended;
        }

        //◆ This execution's own final temporary-storage losses, as the retirement contract states: missing
        //◆  until that custody has actually ended, then the fixed tally of what was actually refused. Only a
        //◆  refusal of an observation this pool never retained appears; ordinary rolling eviction, an owed
        //◆  removal and expected cleanup are not losses, and no frame nobody offered is counted.
        public ImmutableArray<FrameLoss> ReadLosses()
        {
            return _state.ReadLosses();
        }

        //◆ Only after this pool's own native retirement: while a frame write may still be acting, no deletion
        //◆  is authorized and the answer stays Owed. The caller supplies the exact promised membership to
        //◆  retain; this unit decides none of it and never removes a folder.
        public CaptureAnswer RemoveUnpromisedFrames(ActivationSnapshot activation,
            ImmutableArray<FrameReference> promised,
            MonotonicCut cut, CancellationToken cancellation)
        {
            if (!_state.NativeRetired)
                return new CaptureAnswer(CaptureStanding.Owed, null, RecordFault.PrerequisiteMissing,
                    "this pool's native frame custody has not ended");
            return _files.RemoveUnpromised(activation, promised, cut, cancellation);
        }

        //◆ Reserves this offer's count and bytes before anything is allocated, making room by rolling eviction
        //◆  of one unpromised frame at a time: the pool chooses that frame atomically and the removal of its
        //◆  own file is submitted to the native owner outside the pool monitor. Only an established removal
        //◆  frees that frame's charge and lets the reservation be tried again, so an unestablished removal can
        //◆  never turn into capacity and the frame's custody keeps counting against the same bound.
        //◆ A removal this pool already owes is retried first, with that same exact frame, before anything
        //◆  further is chosen: deleting that previously owned candidate again is idempotent, so its capacity is
        //◆  recoverable rather than monotonically lost. The retry happens only on a later offer that needs the
        //◆  room, never on a loop or a background activity of its own, and it is bound by the execution cut
        //◆  this offer has just rechecked, the only cut the sink contract supplies.
        //◆ Accepted means the reservation stands. A duplicate admission mark is Unavailable before any frame is
        //◆  chosen, so a repeated offer evicts nothing; an unestablished removal is Unavailable; nothing
        //◆  evictable is OverBound; a pool that stopped admitting meanwhile is Closed.
        //◇ Each turn either answers or removes one frame of a finite retained set, so the loop is bounded by
        //◇ the actually evictable frames and the steady state is one removal per accepted frame. No folder is
        //◇ enumerated here: the whole-folder sweep keeps only a caller's promised set and would refuse while
        //◇ native work acts, so it can neither run during capture nor spare an uncertain frame.
        private SinkAnswer Reserve(FrameOffer offer, ExecutionBinding binding, MonotonicCut cut)
        {
            while (!_state.TryReserve(offer))
            {
                if (_state.Retains(offer.Sequence)) return SinkAnswer.Unavailable;
                FrameReference owed = _state.PendingRemoval();
                FrameReference evicting = owed ?? _state.ChooseEvictable();
                if (evicting == null) return _state.Admitting ? SinkAnswer.OverBound : SinkAnswer.Closed;
                CaptureAnswer removed = _files.Remove(binding, evicting, cut, CancellationToken.None);
                bool established = removed != null && removed.Standing == CaptureStanding.Retired;
                _state.SettleEviction(evicting, established);
                //◆ The port's own closure evidence decides this, never a guess about timing: a removal refused
                //◆  because this execution's frames are retired is a closed pool, answered Closed and tallied
                //◆  as nothing, which also covers a closure that arrives after the candidate was handed over.
                //◆  Any other unestablished removal is this pool's own capacity still unfreed.
                if (removed != null && removed.Fault == RecordFault.Closed) return SinkAnswer.Closed;
                if (!established) return SinkAnswer.Unavailable;
            }
            return SinkAnswer.Accepted;
        }

        //◆ What this window could not safely borrow is declared, and each reason says exactly that and no more:
        //◆  a selection with nothing in it misses the whole extent, and one with frames misses the part before
        //◆  its first and after its last. The same wording is therefore true whether no frame was admitted
        //◆  there or one was admitted and no standing extent covered it, so a clipped protection needs no
        //◆  second rule and this unit forms no interval union. These reasons reach a consumer's own gap
        //◆  diagnosis, so none of them claims an absence that was never observed. A frame omitted by this
        //◆  window's own frame bound ends the declared coverage at the last borrowed frame.
        //◇ A retained frame outside the covered portion is deliberately declared unborrowable: nothing protects
        //◇ it, so it may be reclaimed at any moment before the caller's record append and cannot be promised,
        //◇ even while its bytes are still on disk.
        private static ImmutableArray<MissingExtent> Missing(WindowDecision window,
            ImmutableArray<FrameReference> frames, bool truncated)
        {
            if (frames.IsDefaultOrEmpty)
                return ImmutableArray.Create(new MissingExtent(window.From, window.To,
                    "frames in this extent could not be borrowed"));
            var missing = new MissingExtent[2];
            int count = 0;
            ObservationTime first = frames[0].Represented;
            ObservationTime last = frames[frames.Length - 1].Represented;
            if (first != null && first.ReceiptTick > window.From.ReceiptTick)
            {
                missing[count] = new MissingExtent(window.From, first,
                    "no borrowable frame covers this window's lead-in");
                count++;
            }
            if (last != null && truncated)
            {
                missing[count] = new MissingExtent(last, window.To,
                    "this window's frame bound ended its coverage");
                count++;
            }
            else if (last != null && last.ReceiptTick < window.To.ReceiptTick)
            {
                missing[count] = new MissingExtent(last, window.To,
                    "no borrowable frame covers this window's end");
                count++;
            }
            var exact = new MissingExtent[count];
            for (int i = 0; i < count; i++) exact[i] = missing[i];
            return ImmutableArray.Create(exact);
        }

        //◆ This frame's own local sample point: the receipt tick becomes the known source tick in the same
        //◆  domain and precision, as a point, and no UTC is claimed for it. The offer's original tuple is never
        //◆  altered, so the image's own provenance, which may be old or unknown, travels separately.
        private static ObservationTime Represented(ObservationTime source)
        {
            if (source == null) return null;
            return new ObservationTime(source.ClockDomain, true, source.ReceiptTick, source.ReceiptTick,
                Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point,
                source.Precision);
        }

        //◆ The command's own identity is the protection key; this unit mints no second identifier.
        private static string Key(CommandReference command)
        {
            if (command == null || string.IsNullOrEmpty(command.ExecutionId)
                || string.IsNullOrEmpty(command.AdmissionId)) return null;
            return "command:" + command.ExecutionId + "/" + command.AdmissionId;
        }

        //◆ An admitted offer has not returned, so this pool's own custody is owed whatever the native owner
        //◆  would answer; Busy is that same unreturned-work fault the native custody reports.
        private static CaptureAnswer StillOffering()
        {
            return new CaptureAnswer(CaptureStanding.Owed, null, RecordFault.Busy,
                "a frame offer has not returned");
        }

        private static ProtectionAnswer Refused(string reason)
        {
            return new ProtectionAnswer(ProtectionStanding.Refused, reason);
        }

        private static WindowFrames Unresolved()
        {
            return new WindowFrames(ProtectionStanding.Unresolved, default(ImmutableArray<FrameReference>),
                default(ImmutableArray<MissingExtent>));
        }
    }
}
