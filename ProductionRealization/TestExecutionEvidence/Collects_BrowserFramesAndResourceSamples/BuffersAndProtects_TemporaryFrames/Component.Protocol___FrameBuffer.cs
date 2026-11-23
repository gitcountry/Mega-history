//◆ Scope: Own frame delivery, bounded protection, selection, rolling reclamation and final loss reporting.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    internal sealed class FrameBuffer : IFrameSink, IFrameProtection, IWindowFrames, IFramePoolRetirement
    {
        private readonly ITemporaryFrames _files;
        private readonly FramePoolState _state;
        private readonly IJpegFramingRules _jpeg;
        private readonly TimeProvider _time;

        internal FrameBuffer(ITemporaryFrames files, FramePoolState state, IJpegFramingRules jpeg,
            TimeProvider time)
        {
            _files = files;
            _state = state;
            _jpeg = jpeg;
            _time = time;
        }

        //◆ Duty:
        //◆   Actor:      The frame pool.
        //◆   Do:         Reserve count and bytes before allocating the bounded copy. Give the same owned buffer to
        //◆               framing and native storage. Release the reservation only when nothing was submitted.
        //◆ Invariant:    A whole admitted offer stays active through framing, eviction, native write and settlement,
        //◆               ending in a guaranteed finally.
        //◆ BoundInference:
        //◆   From:       Accepted.
        //◆   Warrants:   Promised frame retention is established.
        //◆ BoundInference:
        //◆   From:       OverBound, Closed or Unavailable.
        //◆   Warrants:   OverBound is this pool's capacity or declared-bound refusal. Closed means admission ended.
        //◆               Unavailable leaves retention unestablished, including framing refusal, a duplicate mark or
        //◆               failed reclamation.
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
            if (binding == null || terms == null || offer.Sequence < 0 || offer.Jpeg.IsDefault) return SinkAnswer.Closed;
            if (!string.Equals(binding.ExecutionId, offer.ExecutionId, StringComparison.OrdinalIgnoreCase))
                return SinkAnswer.Closed;
            //◆ Invariant:    Use one derived sample point for the reference and any refusal summary for this frame.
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
                //◆ Invariant:    Count capacity loss only for a frame this pool never retained. A duplicate mark or
                //◆               closed admission is not a lost observation.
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
            //◆ Invariant:    An admitted offer's failed or unfinished native write is a storage loss even if retirement
            //◆               was requested. Native retirement waits for the whole offer to end.
            _state.TallyLoss(FrameLossReason.WriteFailed, represented, offer.Source, bytes.Length);
            return SinkAnswer.Unavailable;
        }

        //◆ Invariant:    Bind once to the accepted execution, frozen terms and execution cut. Refuse a repeat begin,
        //◆               missing terms or retirement.
        public ProtectionAnswer Begin(ActivationSnapshot activation, MonotonicCut executionCut)
        {
            if (activation == null || activation.Binding == null || activation.Policy == null
                || activation.Policy.Terms == null || activation.Policy.Terms.Capture == null)
                return Refused("the activation carries no frozen capture terms");
            if (!_state.Begin(activation.Binding, activation.Policy.Terms.Capture, executionCut))
                return Refused("this frame pool is already begun or retired");
            return new ProtectionAnswer(ProtectionStanding.Protected, null);
        }

        //◆ Invariant:    One bounded active extent per authored command protects all comparable represented sample
        //◆               points it covers, including later frames.
        //◆ BoundInference:
        //◆   From:       Refused protection.
        //◆   Warrants:   Nothing new is held and existing protection is unchanged. Refusal includes a duplicate,
        //◆               missing or unrepresentable extent, or a frozen duration or count limit.
        //◆ Scope:
        //◆   Covers:     The frozen total duration ceiling.
        //◆   Excludes:   Line timeout arithmetic, owned by the window rule.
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

        //◆ Invariant:    Promise all named retained frames or none. A frame shared across memberships retains one
        //◆               reference and charge. Omitting a frame changes neither standing protection nor unknown
        //◆               acceptance.
        //◆ Scope:
        //◆   Covers:     The exact accepted physical membership.
        //◆   Excludes:   Window or still identity stays with its record.
        public ProtectionAnswer MarkPromised(ImmutableArray<FrameReference> acceptedFrames)
        {
            if (acceptedFrames.IsDefault) return Refused("the accepted membership is unestablished");
            if (!_state.Promise(acceptedFrames))
                return Refused("the accepted membership names a frame this pool does not retain");
            return new ProtectionAnswer(ProtectionStanding.Protected, null);
        }

        public FrameReference RetainVerificationImage(CommandReference command, VerificationStillImage image,
            MonotonicCut cut, CancellationToken cancellation)
        {
            if (command == null || command.Sequence < 0 || image == null || image.Jpeg.IsDefaultOrEmpty
                || !_state.EnterOffer()) return null;
            try
            {
                CaptureTerms terms = _state.Terms;
                long sequence = ~command.Sequence;
                if (terms == null || image.Jpeg.Length > terms.MaxJpegBytes
                    || !_state.TryReserve(sequence, image.Jpeg.Length)) return null;
                var bytes = new byte[image.Jpeg.Length];
                for (int at = 0; at < bytes.Length; at++) bytes[at] = image.Jpeg[at];
                JpegFrameCheck check = _jpeg.Inspect(bytes,
                    new RepresentationBounds(terms.MaxJpegBytes, terms.FrameWidth, terms.FrameHeight));
                if (check == null || check.Refusal != QualificationRefusal.None)
                {
                    _state.ReleaseReservation(sequence);
                    return null;
                }
                FrameWriteAnswer written = _files.WriteVerificationImage(_state.Binding, command, image, bytes,
                    cut, cancellation);
                if (written.Standing == FrameWriteStanding.Written)
                {
                    _state.Retain(written.Frame);
                    return written.Frame;
                }
                if (written.Standing != FrameWriteStanding.Unfinished) _state.ReleaseReservation(sequence);
                return null;
            }
            finally { _state.LeaveOffer(); }
        }

        public void ReleaseVerificationImage(FrameReference frame, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (!_state.RequestUnpromisedImageRemoval(frame)) return;
            CaptureAnswer answer = _files.Remove(_state.Binding, frame, cut, cancellation);
            _state.SettleEviction(frame, answer?.Standing == CaptureStanding.Retired);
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

        public ProtectionAnswer ReanchorFailure(CommandReference command, WindowDecision terminal)
        {
            string key = Key(command);
            CaptureTerms terms = _state.Terms;
            if (key == null || terms == null || terminal == null || terminal.Kind != WindowDecisionKind.Window
                || !terminal.EndAnchored || terminal.Clamped || terminal.From == null || terminal.To == null
                || string.IsNullOrEmpty(terminal.From.ClockDomain)
                || terminal.From.ClockDomain != terminal.To.ClockDomain)
                return Refused("the failure names no comparable terminal window");
            long from = terminal.From.ReceiptTick;
            long to = terminal.To.ReceiptTick;
            if (to <= from || (ulong)to - (ulong)from > (ulong)terms.LeadIn.Ticks)
                return Refused("the terminal window exceeds the frozen lead-in");
            ProtectionStanding standing = _state.ReanchorFailure(key, terminal.From.ClockDomain, from, to);
            return new ProtectionAnswer(standing, null);
        }

        public ProtectionAnswer HoldFailureTail(CommandReference command, ObservationTime requestedEnd)
        {
            string key = Key(command);
            CaptureTerms terms = _state.Terms;
            if (key == null || requestedEnd == null || terms == null || terms.FailureTail <= TimeSpan.Zero
                || !_state.HoldFailureTail(key, requestedEnd, terms.FailureTail.Ticks, terms.MaxWindows))
                return Refused("the command extent cannot retain this failure tail while leaving a protection slot free");
            return new ProtectionAnswer(ProtectionStanding.Protected, null);
        }

        //◆ Invariant:    Hold the exact boundary extent while eviction remains open.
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

        //◆ Precondition:
        //◆   Requires:   Establish the frame promise before declaring the extent Selected.
        //◆   By:         The caller.
        //◆ BoundInference:
        //◆   From:       An extent ending.
        //◆   Warrants:   Unresolved preserves protection. Released and Selected are positive endings that free
        //◆               unpromised frames. An absent extent or a non-ending standing is Refused.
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

        //◆ Invariant:    Borrow retained frames up to the frozen admission mark in admission order and the window's own
        //◆               clock domain. Before native custody ends, a frame needs standing protection.
        //◆ BoundInference:
        //◆   From:       The selection before retirement.
        //◆   Warrants:   A narrower standing extent yields its available membership and declares uncovered portions
        //◆               missing. With no standing coverage, or an invalid request, absent mark, unstarted pool or
        //◆               ended cut, Unresolved establishes neither frames nor extents.
        //◆ BoundInference:
        //◆   From:       Selection after actual retirement.
        //◆   Warrants:   The final stable membership can be read without a command or protection.
        //◆ Duty:
        //◆   Actor:      The caller.
        //◆   Do:         Keep the extent through MarkPromised. Selection only borrows and does not pin; the caller's
        //◆               gap owns the reason for an unresolved selection.
        public WindowFrames Select(WindowDecision window, FrameAdmissionSnapshot admission, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (window == null || window.Kind != WindowDecisionKind.Window || window.From == null
                || window.To == null || string.IsNullOrEmpty(window.From.ClockDomain)
                || window.From.ClockDomain != window.To.ClockDomain) return Unresolved();
            if (admission == null || admission.AdmittedThrough < 0
                || window.To.ReceiptTick < window.From.ReceiptTick) return Unresolved();
            if (cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested)
                != CutEnd.None) return Unresolved();
            CaptureTerms terms = _state.Terms;
            if (terms == null) return Unresolved();
            bool truncated;
            bool covered;
            bool endEstablished;
            ImmutableArray<bool> openBefore;
            ImmutableArray<FrameReference> frames = _state.SelectBorrowed(window.From.ClockDomain,
                window.From.ReceiptTick, window.To.ReceiptTick, admission.AdmittedThrough, terms.MaxFramesPerWindow,
                out truncated, out covered, out endEstablished, out openBefore);
            if (!covered) return Unresolved();
            return new WindowFrames(ProtectionStanding.Selected, frames,
                Missing(window, frames, truncated, endEstablished, openBefore, admission.UnnumberedImageMayRemain));
        }

        //◆ Duty:
        //◆   Actor:      The pool.
        //◆   Do:         Close admission and answer Owed while any whole offer acts. Ask for native retirement only
        //◆               after those offers end. Report Retired only after the native owner also establishes its end.
        //◆ Invariant:    Finish joins nothing. An expired cut or withdrawal bounds observation without discarding
        //◆               active custody.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the native owner available while an admitted offer acts.
        //◇   Because:    A normal retirement request cannot make its unfinished write look like a storage refusal.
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

        public ImmutableArray<FrameLoss> ReadLosses()
        {
            return _state.ReadLosses();
        }

        //◆ Duty:
        //◆   Actor:      The pool.
        //◆   Do:         Reserve before allocation. Retry the exact owed removal first, then atomically select an
        //◆               unpromised frame if necessary. Submit removal outside the monitor under the execution cut and
        //◆               free the charge only on established absence.
        //◆ Invariant:    Room-making is bounded by evictable frames. Retry occurs only on a later offer needing room,
        //◆               without whole-folder enumeration.
        //◆ BoundInference:
        //◆   From:       The reservation answer.
        //◆   Warrants:   Accepted holds the charge. Duplicate admission or unestablished removal is Unavailable. No
        //◆               evictable frame is OverBound. Closed admission is Closed.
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
                //◆ BoundInference:
                //◆   From:       A native removal refused because custody already retired.
                //◆   Warrants:   The pool is Closed and no loss is tallied. Other unestablished removals keep their
                //◆               charge.
                if (removed != null && removed.Fault == RecordFault.Closed) return SinkAnswer.Closed;
                if (!established) return SinkAnswer.Unavailable;
            }
            return SinkAnswer.Accepted;
        }

        //◆ BoundInference:
        //◆   From:       The declared missing extents.
        //◆   Warrants:   Empty selection marks the request missing. Otherwise disclose uncovered ends and each
        //◆               unestablished admitted interval; whole-protection knowledge may establish a quiet tail.
        //◆               Pending unnumbered work warns throughout the window while real selected images remain visible.
        //◆   LeavesOpen: Browser source loss, which has its own disclosure, and admissions beyond the supplied mark
        //◆               whose images are no longer retained.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Exclude retained frames that the selection cannot safely borrow.
        //◇   Because:    An unprotected unpromised frame can be reclaimed before Record accepts it.
        private static ImmutableArray<MissingExtent> Missing(WindowDecision window,
            ImmutableArray<FrameReference> frames, bool truncated, bool endEstablished, ImmutableArray<bool> openBefore,
            bool unnumberedImageMayRemain)
        {
            if (frames.IsDefaultOrEmpty)
                return ImmutableArray.Create(new MissingExtent(window.From, window.To,
                    "frames in this extent could not be borrowed"));
            if (unnumberedImageMayRemain)
                return ImmutableArray.Create(new MissingExtent(window.From, window.To,
                    "an arrived image had no number when this window was selected; "
                        + "its place in this window is unestablished"));
            var missing = new MissingExtent[frames.Length + 2];
            int count = 0;
            ObservationTime first = frames[0].Represented;
            ObservationTime last = frames[frames.Length - 1].Represented;
            if (first != null && first.ReceiptTick > window.From.ReceiptTick)
            {
                missing[count] = new MissingExtent(window.From, Before(first),
                    "no borrowable frame covers this window's lead-in");
                count++;
            }
            for (int i = 1; i < frames.Length; i++)
            {
                ObservationTime left = frames[i - 1].Represented;
                ObservationTime right = frames[i].Represented;
                if (!openBefore[i] || right.ReceiptTick <= left.ReceiptTick) continue;
                missing[count++] = new MissingExtent(left, Before(right),
                    "an admitted image between these retained images could not be borrowed");
            }
            if (last != null && truncated)
            {
                missing[count] = new MissingExtent(last, window.To,
                    "this window's frame bound ended its coverage");
                count++;
            }
            else if (last != null && !endEstablished && last.ReceiptTick < window.To.ReceiptTick)
            {
                //◆ BoundInference:
                //◆   From:       The trailing extent's reason.
                //◆   Warrants:   This window's own selection, under its extent and admission mark, holds no image
                //◆               later than its last selected one for this span.
                //◆   LeavesOpen: Whether a later image was received, admitted or remains on disk, and what an
                //◆               overlapping window's selection contributes to the merged video over this span.
                missing[count] = new MissingExtent(last, window.To,
                    "this window selected no later image for this span");
                count++;
            }
            var exact = new MissingExtent[count];
            for (int i = 0; i < count; i++) exact[i] = missing[i];
            return ImmutableArray.Create(exact);
        }

        //◆ Scope:        Derive the inclusive end before an image without inventing a source occurrence or UTC time.
        private static ObservationTime Before(ObservationTime point)
        {
            return new ObservationTime(point.ClockDomain, false, 0L, point.ReceiptTick - 1,
                Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point,
                point.Precision);
        }

        //◆ Invariant:    Derive the represented point from receipt time in the same domain and precision, with UTC
        //◆               unestablished. Keep the original image provenance separately.
        private static ObservationTime Represented(ObservationTime source)
        {
            if (source == null) return null;
            return new ObservationTime(source.ClockDomain, true, source.ReceiptTick, source.ReceiptTick,
                Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point,
                source.Precision);
        }

        private static string Key(CommandReference command)
        {
            if (command == null || string.IsNullOrEmpty(command.ExecutionId)
                || string.IsNullOrEmpty(command.AdmissionId)) return null;
            return "command:" + command.ExecutionId + "/" + command.AdmissionId;
        }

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
