//◆ Scope: Checks window membership and unknown extents with physical storage and a framing substitute.
using System.Linq;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    public sealed class WindowFrameSelectionTest
    {
        //◆ Scope: Pending source work cannot replace the stronger explanation that no image could be borrowed.
        [Fact]
        public void Select_EmptyPendingWindow_KeepsItsWholeMissingExtentAndNoBorrowedImageReason()
        {
            var arranged = new FramePoolArrangement("empty-pending-window");
            arranged.Run(() =>
            {
                arranged.Pool(new FramingRules(), out _, out IFrameProtection protection,
                    out IWindowFrames windows, out IFramePoolRetirement retirement);
                protection.Begin(arranged.Activation(4, 160L, 400, 100L), arranged.Cut());
                protection.ProtectBoundary("window", arranged.Window(1000L, 2000L));
                WindowFrames selected = windows.Select(arranged.Window(1000L, 2000L),
                    new FrameAdmissionSnapshot(0L, true), arranged.Cut(), CancellationToken.None);
                Assert.Equal(ProtectionStanding.Selected, selected.Standing);
                Assert.Empty(selected.Frames);
                var span = Assert.Single(selected.Missing);
                Assert.Equal(1000L, span.From.ReceiptTick);
                Assert.Equal(2000L, span.To.ReceiptTick);
                Assert.Equal("frames in this extent could not be borrowed", span.Reason);
                Assert.Equal(CaptureStanding.Retired,
                    retirement.Finish(arranged.Cut(), CancellationToken.None).Standing);
            });
        }

        //◆ Scope:        Without a receipt-order guarantee, an unnumbered arrival can precede the last known image.
        [Fact]
        public void Select_LeavesTheWindowUncertain_WhenAnUnnumberedArrivalCouldPrecedeTheLastKnownImage()
        {
            var arranged = new FramePoolArrangement("pending-before-last-image");
            arranged.Run(() =>
            {
                arranged.Pool(new FramingRules(), out IFrameSink sink, out IFrameProtection protection,
                    out IWindowFrames windows, out IFramePoolRetirement retirement);
                protection.Begin(arranged.Activation(4, 160L, 400, 100L), arranged.Cut());
                protection.ProtectBoundary("window", arranged.Window(1000L, 2000L));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(1L, 11L, 1000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(2L, 22L, 2000L, 40)));
                WindowFrames selected = windows.Select(arranged.Window(1000L, 2000L),
                    new FrameAdmissionSnapshot(2L, true), arranged.Cut(), CancellationToken.None);
                Assert.Equal(new long[] { 1L, 2L }, selected.Frames.Select(frame => frame.Sequence).ToArray());
                var missing = Assert.Single(selected.Missing);
                Assert.Equal(1000L, missing.From.ReceiptTick);
                Assert.Equal(2000L, missing.To.ReceiptTick);
                Assert.Equal("an arrived image had no number when this window was selected; "
                    + "its place in this window is unestablished", missing.Reason);
                WindowFrames quiet = windows.Select(arranged.Window(1000L, 2000L),
                    new FrameAdmissionSnapshot(2L, false), arranged.Cut(), CancellationToken.None);
                Assert.Equal(selected.Frames.ToArray(), quiet.Frames.ToArray());
                Assert.Empty(quiet.Missing);
                Assert.Equal(CaptureStanding.Retired,
                    retirement.Finish(arranged.Cut(), CancellationToken.None).Standing);
            });
        }

        //◆ Scope:        A saved pending snapshot keeps its warning; only a fresh settled snapshot clears it.
        [Fact]
        public void Select_UsesTheGivenSnapshotForAWholeWindowWarning_EvenAfterRetirement()
        {
            foreach (bool pending in new[] { false, true })
            foreach (bool future in new[] { false, true })
            {
                var arranged = new FramePoolArrangement("pending-tail-" + pending + "-" + future);
                arranged.Run(() =>
                {
                    arranged.Pool(new FramingRules(), out IFrameSink sink, out IFrameProtection protection,
                        out IWindowFrames windows, out IFramePoolRetirement retirement);
                    Assert.Equal(ProtectionStanding.Protected,
                        protection.Begin(arranged.Activation(4, 160L, 400, 100L), arranged.Cut()).Standing);
                    Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(1L, 11L, 1000L, 40)));
                    protection.ProtectBoundary("window", arranged.Window(1000L, 2000L));
                    if (future) Assert.Equal(SinkAnswer.Accepted,
                        sink.Offer(arranged.Frame(2L, 22L, 3000L, 40)));
                    var admission = new FrameAdmissionSnapshot(future ? 2L : 1L, pending);
                    WindowFrames live = windows.Select(arranged.Window(1000L, 2000L), admission,
                        arranged.Cut(), CancellationToken.None);
                    Assert.Equal(1L, Assert.Single(live.Frames).Sequence);
                    if (pending)
                    {
                        var missing = Assert.Single(live.Missing);
                        Assert.Equal(1000L, missing.From.ReceiptTick);
                        Assert.Equal(2000L, missing.To.ReceiptTick);
                    }
                    else Assert.Empty(live.Missing);
                    Assert.Equal(CaptureStanding.Retired,
                        retirement.Finish(arranged.Cut(), CancellationToken.None).Standing);
                    WindowFrames stale = windows.Select(arranged.Window(1000L, 2000L), admission,
                        arranged.Cut(), CancellationToken.None);
                    Assert.Equal(pending ? 1 : 0, stale.Missing.Length);
                    Assert.Empty(windows.Select(arranged.Window(1000L, 2000L),
                        new FrameAdmissionSnapshot(admission.AdmittedThrough, false),
                        arranged.Cut(), CancellationToken.None).Missing);
                });
            }
        }

        //◆ Scope:        An owned as-of image remains borrowable while uncertainty bands only the requested window.
        [Fact]
        public void Select_KeepsTheAsOfImageUnderAWholeWindowBand_WhileAdmissionIsPending()
        {
            var arranged = new FramePoolArrangement("pending-as-of");
            arranged.Run(() =>
            {
                arranged.Pool(new FramingRules(), out IFrameSink sink, out IFrameProtection protection,
                    out IWindowFrames windows, out IFramePoolRetirement retirement);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(arranged.Activation(4, 160L, 400, 100L), arranged.Cut()).Standing);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(1L, 11L, 1000L, 40)));
                protection.ProtectBoundary("window", arranged.Window(1500L, 2000L));
                WindowFrames live = windows.Select(arranged.Window(1500L, 2000L),
                    new FrameAdmissionSnapshot(1L, true), arranged.Cut(), CancellationToken.None);
                Assert.Equal(1L, Assert.Single(live.Frames).Sequence);
                var missing = Assert.Single(live.Missing);
                Assert.Equal(1500L, missing.From.ReceiptTick);
                Assert.Equal(2000L, missing.To.ReceiptTick);
                Assert.Equal(CaptureStanding.Retired,
                    retirement.Finish(arranged.Cut(), CancellationToken.None).Standing);
            });
        }

        //◆ Scope:        A consecutive in-window image admits its held prior only within the same frame bound.
        [Fact]
        public void Select_BorrowsTheConsecutivePriorOnlyWhenTheWindowHasRoomForIt()
        {
            for (int bound = 1; bound <= 2; bound++)
            {
                var arranged = new FramePoolArrangement("as-of-capacity-" + bound);
                arranged.Run(() =>
                {
                    arranged.Pool(new FramingRules(), out IFrameSink sink, out IFrameProtection protection,
                        out IWindowFrames windows, out IFramePoolRetirement retirement);
                    Assert.Equal(ProtectionStanding.Protected,
                        protection.Begin(arranged.Activation(4, 160L, bound, 100L), arranged.Cut()).Standing);
                    Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(1L, 11L, 1000L, 40)));
                    Assert.Equal(ProtectionStanding.Protected,
                        protection.ProtectBoundary("window", arranged.Window(1500L, 2000L)).Standing);
                    Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(2L, 22L, 2000L, 40)));
                    WindowFrames selected = windows.Select(arranged.Window(1500L, 2000L), new FrameAdmissionSnapshot(2L, false),
                        arranged.Cut(), CancellationToken.None);
                    Assert.Equal(bound == 2 ? new long[] { 1L, 2L } : new long[] { 2L },
                        selected.Frames.Select(frame => frame.Sequence).ToArray());
                    if (bound == 2) Assert.Empty(selected.Missing);
                    else
                    {
                        var missing = Assert.Single(selected.Missing);
                        Assert.Equal(1500L, missing.From.ReceiptTick);
                        Assert.Equal(1999L, missing.To.ReceiptTick);
                    }
                    Assert.Equal(CaptureStanding.Retired,
                        retirement.Finish(arranged.Cut(), CancellationToken.None).Standing);
                });
            }
        }

        //◆ Scope:        A one-place pool keeps its held prior, refuses a new sample and discloses the lost window.
        [Fact]
        public void Offer_RefusesAnInWindowImage_WhenTheOnlyPlaceHoldsTheProtectedPrior()
        {
            var arranged = new FramePoolArrangement("one-place-prior");
            arranged.Run(() =>
            {
                arranged.Pool(new FramingRules(), out IFrameSink sink, out IFrameProtection protection,
                    out IWindowFrames windows, out IFramePoolRetirement retirement);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(arranged.Activation(1, 80L, 400, 100L), arranged.Cut()).Standing);
                FrameOffer earlier = arranged.Frame(1L, 11L, 1000L, 40);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(earlier));
                Assert.Equal(ProtectionStanding.Protected,
                    protection.ProtectBoundary("window", arranged.Window(1500L, 2000L)).Standing);
                Assert.Equal(SinkAnswer.OverBound, sink.Offer(arranged.Frame(2L, 22L, 2000L, 40)));
                Assert.Equal(earlier.Jpeg.ToArray(), System.IO.File.ReadAllBytes(arranged.FramePath(1L)));
                Assert.False(System.IO.File.Exists(arranged.FramePath(2L)));

                WindowFrames selected = windows.Select(arranged.Window(1500L, 2000L),
                    new FrameAdmissionSnapshot(2L, false), arranged.Cut(), CancellationToken.None);
                Assert.Equal(ProtectionStanding.Selected, selected.Standing);
                Assert.Empty(selected.Frames);
                var missing = Assert.Single(selected.Missing);
                Assert.Equal(1500L, missing.From.ReceiptTick);
                Assert.Equal(2000L, missing.To.ReceiptTick);
                Assert.Equal(CaptureStanding.Retired,
                    retirement.Finish(arranged.Cut(), CancellationToken.None).Standing);
                FrameLoss loss = Assert.Single(retirement.ReadLosses());
                Assert.Equal(FrameLossStage.TemporaryStorage, loss.Stage);
                Assert.Equal(FrameLossGroup.Ordinary, loss.Group);
                Assert.Equal(FrameLossReason.Full, loss.Reasons);
                Assert.True(loss.CountComplete);
                Assert.Equal(1L, loss.KnownCount);
                Assert.Equal(2000L, loss.FirstSource.ReceiptTick);
                Assert.Equal(2000L, loss.LastSource.ReceiptTick);
            });
        }

        //◆ Scope:        An evicted admission between the prior and first in-window image prevents that borrow.
        [Fact]
        public void Select_LeavesTheLeadUnknown_WhenThePriorAndFirstImageHaveAMissingAdmissionBetweenThem()
        {
            var arranged = new FramePoolArrangement("as-of-discontinuity");
            arranged.Run(() =>
            {
                arranged.Pool(new FramingRules(), out IFrameSink sink, out IFrameProtection protection,
                    out IWindowFrames windows, out IFramePoolRetirement retirement);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(arranged.Activation(3, 120L, 400, 100L), arranged.Cut()).Standing);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(1L, 11L, 1000L, 40)));
                Assert.Equal(ProtectionStanding.Protected,
                    protection.ProtectBoundary("first", arranged.Window(1000L, 1000L)).Standing);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(2L, 22L, 1250L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(3L, 33L, 2000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(4L, 44L, 4000L, 40)));
                Assert.False(System.IO.File.Exists(arranged.FramePath(2L)));
                Assert.Equal(ProtectionStanding.Protected,
                    protection.ProtectBoundary("window", arranged.Window(1500L, 2000L)).Standing);
                WindowFrames selected = windows.Select(arranged.Window(1500L, 2000L), new FrameAdmissionSnapshot(4L, false),
                    arranged.Cut(), CancellationToken.None);
                Assert.Equal(3L, Assert.Single(selected.Frames).Sequence);
                var missing = Assert.Single(selected.Missing);
                Assert.Equal(1500L, missing.From.ReceiptTick);
                Assert.Equal(1999L, missing.To.ReceiptTick);
                Assert.Equal(CaptureStanding.Retired,
                    retirement.Finish(arranged.Cut(), CancellationToken.None).Standing);
            });
        }

        //◆ Scope: Moving a command's extent preserves its new prior image and permits its existing tail.
        [Fact]
        public void ReanchorFailure_HoldsTheNewPriorAndTail_AndMakesTheOldExtentEvictable()
        {
            var arranged = new FramePoolArrangement("as-of-reanchored");
            arranged.Run(() =>
            {
                arranged.Pool(new FramingRules(), out IFrameSink sink, out IFrameProtection protection,
                    out IWindowFrames windows, out IFramePoolRetirement retirement);
                Assert.Equal(ProtectionStanding.Protected, protection.Begin(arranged.Activation(3, 120L, 400, 100L,
                    2, failureTail: System.TimeSpan.FromTicks(500L)), arranged.Cut()).Standing);
                var command = arranged.Command("long-failure");
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(command, arranged.Protection(1000L, 1000L)).Standing);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(1L, 11L, 1000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(2L, 22L, 2500L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(3L, 33L, 3500L, 40)));

                var backward = new WindowDecision(WindowDecisionKind.Window, arranged.Derived(500L),
                    arranged.Derived(4000L), false, true);
                Assert.Equal(ProtectionStanding.Refused, protection.ReanchorFailure(command, backward).Standing);
                WindowFrames original = windows.Select(arranged.Window(1000L, 2000L),
                    new FrameAdmissionSnapshot(3L, false), arranged.Cut(), CancellationToken.None);
                Assert.Equal(1L, Assert.Single(original.Frames).Sequence);

                var terminal = new WindowDecision(WindowDecisionKind.Window, arranged.Derived(3000L),
                    arranged.Derived(4000L), false, true);
                Assert.Equal(ProtectionStanding.Protected, protection.ReanchorFailure(command, terminal).Standing);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.HoldFailureTail(command, arranged.Derived(4500L)).Standing);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(4L, 44L, 4500L, 40)));
                Assert.False(System.IO.File.Exists(arranged.FramePath(1L)));
                WindowFrames late = windows.Select(arranged.Window(3000L, 4500L),
                    new FrameAdmissionSnapshot(4L, false), arranged.Cut(), CancellationToken.None);
                Assert.Equal(new long[] { 2L, 3L, 4L }, late.Frames.Select(frame => frame.Sequence));
                Assert.Empty(late.Missing);
                Assert.Equal(CaptureStanding.Retired,
                    retirement.Finish(arranged.Cut(), CancellationToken.None).Standing);
                var afterRetirement = new WindowDecision(WindowDecisionKind.Window, arranged.Derived(4200L),
                    arranged.Derived(5100L), false, true);
                Assert.Equal(ProtectionStanding.EvictionClosed,
                    protection.ReanchorFailure(command, afterRetirement).Standing);
            });
        }

        //◆ Scope:        Extending a failure tail preserves the exact prior image under later eviction pressure.
        [Fact]
        public void HoldFailureTail_KeepsItsPriorIdentity_WhenLaterOffersForceEviction()
        {
            var arranged = new FramePoolArrangement("as-of-tail-hold");
            arranged.Run(() =>
            {
                arranged.Pool(new FramingRules(), out IFrameSink sink, out IFrameProtection protection,
                    out IWindowFrames windows, out IFramePoolRetirement retirement);
                Assert.Equal(ProtectionStanding.Protected, protection.Begin(arranged.Activation(3, 120L, 400, 100L,
                    4, failureTail: System.TimeSpan.FromTicks(500L)), arranged.Cut()).Standing);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(1L, 11L, 1000L, 40)));
                var command = arranged.Command("tail");
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(command, arranged.Protection(1500L, 500L)).Standing);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.HoldFailureTail(command, arranged.Derived(2500L)).Standing);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(2L, 22L, 3000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(3L, 33L, 4000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(4L, 44L, 5000L, 40)));
                Assert.True(System.IO.File.Exists(arranged.FramePath(1L)));
                //◆ Scope:        Select at the saved pre-pressure mark, not the later stream's complete membership.
                WindowFrames selected = windows.Select(arranged.Window(1500L, 2500L), new FrameAdmissionSnapshot(1L, false),
                    arranged.Cut(), CancellationToken.None);
                Assert.Equal(1L, Assert.Single(selected.Frames).Sequence);
                Assert.Empty(selected.Missing);
                Assert.Equal(CaptureStanding.Retired,
                    retirement.Finish(arranged.Cut(), CancellationToken.None).Standing);
            });
        }

        //◆ Scope:
        //◆   Covers:     A known future image closes a quiet selection tail only under complete standing protection.
        //◆   Excludes:   Whether the browser delivered every source image; source losses have separate disclosures.
        [Fact]
        public void Select_ProvesAQuietTailOnlyInsideCompleteProtection()
        {
            foreach (bool complete in new[] { true, false })
            {
                var arranged = new FramePoolArrangement("quiet-tail-" + complete);
                arranged.Run(() =>
                {
                    arranged.Pool(new FramingRules(), out IFrameSink sink, out IFrameProtection protection,
                        out IWindowFrames windows, out IFramePoolRetirement retirement);
                    Assert.Equal(ProtectionStanding.Protected,
                        protection.Begin(arranged.Activation(8, 120L, 400, 100L), arranged.Cut()).Standing);
                    Assert.Equal(ProtectionStanding.Protected,
                        protection.ProtectBoundary("window", arranged.Window(1000L, complete ? 3000L : 1000L)).Standing);
                    Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(1L, 11L, 1000L, 40)));
                    Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(2L, 22L, 4000L, 40)));

                    WindowFrames selected = windows.Select(arranged.Window(1000L, 3000L), new FrameAdmissionSnapshot(2L, false),
                        arranged.Cut(), CancellationToken.None);
                    Assert.Equal(new long[] { 1L }, selected.Frames.Select(frame => frame.Sequence).ToArray());
                    if (complete) Assert.Empty(selected.Missing);
                    else
                    {
                        var missing = Assert.Single(selected.Missing);
                        Assert.Equal(1000L, missing.From.ReceiptTick);
                        Assert.Equal(3000L, missing.To.ReceiptTick);
                    }
                });
            }
        }

        //◆ Scope:
        //◆   Covers:     Actual rolling eviction leaves an interior unknown despite retained images on both sides.
        //◆   Excludes:   A storage refusal: every offered image is accepted and storage loss remains empty.
        [Fact]
        public void Select_ExposesAnEvictedAdmittedImageBetweenSelectedImages_WithoutInventingATailLoss()
        {
            var arranged = new FramePoolArrangement("interior-eviction");
            arranged.Run(() =>
            {
                arranged.Pool(new FramingRules(), out IFrameSink sink, out IFrameProtection protection,
                    out IWindowFrames windows, out IFramePoolRetirement retirement);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(arranged.Activation(8, 120L, 400, 100L), arranged.Cut()).Standing);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.ProtectBoundary("earliest", arranged.Window(1000L, 1000L)).Standing);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(1L, 11L, 1000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(2L, 22L, 2000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(3L, 33L, 3000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(4L, 44L, 5000L, 40)));
                Assert.False(System.IO.File.Exists(arranged.FramePath(2L)));
                Assert.Equal(ProtectionStanding.Protected,
                    protection.ProtectBoundary("window", arranged.Window(1000L, 4000L)).Standing);

                WindowFrames selected = windows.Select(arranged.Window(1000L, 4000L), new FrameAdmissionSnapshot(4L, false),
                    arranged.Cut(), CancellationToken.None);
                Assert.Equal(new long[] { 1L, 3L }, selected.Frames.Select(frame => frame.Sequence).ToArray());
                var missing = Assert.Single(selected.Missing);
                Assert.Equal(1000L, missing.From.ReceiptTick);
                Assert.Equal(2999L, missing.To.ReceiptTick);
                Assert.Contains("admitted", missing.Reason);
                Assert.Equal(CaptureStanding.Retired,
                    retirement.Finish(arranged.Cut(), CancellationToken.None).Standing);
                Assert.Empty(retirement.ReadLosses());
            });
        }

        [Fact]
        public void Select_AlignsLeadAndTruncationExtentsWithRepresentedDisplayIntervals()
        {
            var arranged = new FramePoolArrangement("selected-points");
            arranged.Run(() =>
            {
                arranged.Pool(new FramingRules(), out IFrameSink sink, out IFrameProtection protection,
                    out IWindowFrames windows, out IFramePoolRetirement retirement);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(arranged.Activation(8, 120L, 1, 100L), arranged.Cut()).Standing);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.ProtectBoundary("window", arranged.Window(1000L, 5000L)).Standing);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(1L, 11L, 2000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(2L, 22L, 3000L, 40)));
                WindowFrames selected = windows.Select(arranged.Window(1000L, 5000L), new FrameAdmissionSnapshot(2L, false),
                    arranged.Cut(), CancellationToken.None);
                Assert.Single(selected.Frames);
                Assert.Equal(2, selected.Missing.Length);
                Assert.Equal(1000L, selected.Missing[0].From.ReceiptTick);
                Assert.Equal(1999L, selected.Missing[0].To.ReceiptTick);
                Assert.Equal(2000L, selected.Missing[1].From.ReceiptTick);
                Assert.Equal(5000L, selected.Missing[1].To.ReceiptTick);
            });
        }

        //◆ Scope:        A missing or refused admitted image cannot prove a quiet tail.
        [Fact]
        public void Select_KeepsAnUnretainedAdmissionUnknown_AndPreservesAnActualStorageRefusal()
        {
            foreach (bool refused in new[] { false, true })
            {
                var arranged = new FramePoolArrangement("unretained-tail-" + refused);
                arranged.Run(() =>
                {
                    arranged.Pool(new FramingRules(), out IFrameSink sink, out IFrameProtection protection,
                        out IWindowFrames windows, out IFramePoolRetirement retirement);
                    protection.Begin(arranged.Activation(8, 120L, 400, 100L), arranged.Cut());
                    protection.ProtectBoundary("window", arranged.Window(1000L, 3000L));
                    Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(1L, 11L, 1000L, 40)));
                    if (refused)
                        Assert.Equal(SinkAnswer.OverBound, sink.Offer(arranged.Frame(2L, 22L, 2000L, 200)));
                    WindowFrames selected = windows.Select(arranged.Window(1000L, 3000L), new FrameAdmissionSnapshot(2L, false),
                        arranged.Cut(), CancellationToken.None);
                    Assert.Equal(new long[] { 1L }, selected.Frames.Select(frame => frame.Sequence).ToArray());
                    var missing = Assert.Single(selected.Missing);
                    Assert.Equal(1000L, missing.From.ReceiptTick);
                    Assert.Equal(3000L, missing.To.ReceiptTick);
                    Assert.Equal(CaptureStanding.Retired,
                        retirement.Finish(arranged.Cut(), CancellationToken.None).Standing);
                    if (refused)
                        Assert.Equal(FrameLossReason.OverBound, Assert.Single(retirement.ReadLosses()).Reasons);
                    else Assert.Empty(retirement.ReadLosses());
                });
            }
        }

        [Fact]
        public void Select_AllowsAKnownFutureImageBeyondTheMark_WithoutInventingTailLoss()
        {
            var arranged = new FramePoolArrangement("future-beyond-mark");
            arranged.Run(() =>
            {
                arranged.Pool(new FramingRules(), out IFrameSink sink, out IFrameProtection protection,
                    out IWindowFrames windows, out IFramePoolRetirement retirement);
                protection.Begin(arranged.Activation(8, 120L, 400, 100L), arranged.Cut());
                protection.ProtectBoundary("window", arranged.Window(1000L, 3000L));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(1L, 11L, 1000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arranged.Frame(2L, 22L, 4000L, 40)));
                WindowFrames selected = windows.Select(arranged.Window(1000L, 3000L), new FrameAdmissionSnapshot(1L, false),
                    arranged.Cut(), CancellationToken.None);
                Assert.Equal(new long[] { 1L }, selected.Frames.Select(frame => frame.Sequence).ToArray());
                Assert.Empty(selected.Missing);
            });
        }
    }
}
