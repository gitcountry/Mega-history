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

                    WindowFrames selected = windows.Select(arranged.Window(1000L, 3000L), 2L,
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

                WindowFrames selected = windows.Select(arranged.Window(1000L, 4000L), 4L,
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
                WindowFrames selected = windows.Select(arranged.Window(1000L, 5000L), 2L,
                    arranged.Cut(), CancellationToken.None);
                Assert.Single(selected.Frames);
                Assert.Equal(2, selected.Missing.Length);
                Assert.Equal(1000L, selected.Missing[0].From.ReceiptTick);
                Assert.Equal(1999L, selected.Missing[0].To.ReceiptTick);
                Assert.Equal(2000L, selected.Missing[1].From.ReceiptTick);
                Assert.Equal(5000L, selected.Missing[1].To.ReceiptTick);
            });
        }

        //◆ Scope:        A mark can include an image not yet offered or refused by storage. Neither proves a quiet tail.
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
                    WindowFrames selected = windows.Select(arranged.Window(1000L, 3000L), 2L,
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
                WindowFrames selected = windows.Select(arranged.Window(1000L, 3000L), 1L,
                    arranged.Cut(), CancellationToken.None);
                Assert.Equal(new long[] { 1L }, selected.Frames.Select(frame => frame.Sequence).ToArray());
                Assert.Empty(selected.Missing);
            });
        }
    }
}
