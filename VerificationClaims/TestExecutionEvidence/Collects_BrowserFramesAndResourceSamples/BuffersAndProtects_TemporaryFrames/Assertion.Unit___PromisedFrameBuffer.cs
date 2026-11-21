//◆ Scope: Frame admission, protection, unique charge, bounded rolling retention on disk and native retirement.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    //◆ Scope:
    //◆   Covers:     Actual pool and temporary files in a case-owned root, with real time and a native open hold where
    //◆               used.
    //◆   Excludes:   The framing port is scripted, so the JPEG grammar is outside these claims.
    public sealed class PromisedFrameBufferTest
    {
        //◆ Scope:        The pool forwards declared bounds and exact bytes to framing before accepting storage.
        [Fact]
        public void Accept_AppliesReceivedJpegRulesAndChargesEachRetainedFrameOnce()
        {
            var arrangement = new FramePoolArrangement("accept");
            arrangement.Run(() =>
            {
                var rules = new FramingRules();
                arrangement.Pool(rules, out IFrameSink sink, out IFrameProtection protection, out IWindowFrames windows,
                    out IFramePoolRetirement retirement);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Fill the byte bound exactly while one extent protects all three frames.
                //◇   Because:    A fourth frame must be refused by capacity before reaching framing.
                ActivationSnapshot activation = arrangement.Activation(8, 120L, 400, 100L);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(activation, arrangement.Cut()).Standing);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("adm-1"), arrangement.Protection(1000L, 9000L))
                        .Standing);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(1L, 11L, 1000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(2L, 12L, 2000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(3L, 13L, 3000L, 40)));
                Assert.Equal(3, rules.Calls);
                Assert.Equal(100L, rules.LastMaxBytes);
                Assert.Equal(1280, rules.LastMaxWidth);
                Assert.Equal(720, rules.LastMaxHeight);
                Assert.Equal(arrangement.ExpectedBytes(3L, 40), rules.Inspected(2));
                //◆ BoundInference:
                //◆   From:       Framing bytes match the bytes read from disk.
                //◆   Warrants:   The two ports observed the same content.
                //◆   LeavesOpen: Array reference identity.
                Assert.True(File.Exists(arrangement.FramePath(1L)));
                Assert.Equal(arrangement.ExpectedBytes(1L, 40), arrangement.FrameBytes(1L));
                Assert.Equal(SinkAnswer.OverBound, sink.Offer(arrangement.Frame(4L, 14L, 4000L, 40)));
                Assert.Equal(3, rules.Calls);
                Assert.Equal(3, arrangement.FrameFileCount());
                Assert.False(File.Exists(arrangement.FramePath(4L)));
                //◆ BoundInference:
                //◆   From:       A refused framing call leaves no file and the following valid offer is accepted.
                //◆   Warrants:   The refusal left its reservation reusable.
                Assert.Equal(ProtectionStanding.Released,
                    protection.EndProtection(arrangement.Command("adm-1"), ProtectionStanding.Released)
                        .Standing);
                rules.RefuseWith(QualificationRefusal.Malformed);
                Assert.Equal(SinkAnswer.Unavailable, sink.Offer(arrangement.Frame(5L, 15L, 5000L, 40)));
                Assert.Equal(4, rules.Calls);
                Assert.False(File.Exists(arrangement.FramePath(5L)));
                rules.RefuseWith(QualificationRefusal.None);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(6L, 16L, 6000L, 40)));
                Assert.True(File.Exists(arrangement.FramePath(6L)));
            });
        }

        [Fact]
        public void VerificationImage_StaysOutsideWindowSelection_AndReturnsItsCapacityAndFileWhenUnpromised()
        {
            var arrangement = new FramePoolArrangement("still-image-removal");
            arrangement.Run(() =>
            {
                arrangement.Pool(new FramingRules(), out IFrameSink sink, out IFrameProtection protection,
                    out IWindowFrames windows, out IFramePoolRetirement retirement);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(arrangement.Activation(1, 40L, 5, 40L), arrangement.Cut()).Standing);
                CommandReference command = arrangement.Command("still-location");
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(command, arrangement.Protection(1000L, 9000L)).Standing);
                var image = new VerificationStillImage(new ObservedSession("session-1", 1),
                    arrangement.Derived(2000L), ImmutableArray.Create(arrangement.ExpectedBytes(1L, 40)));
                FrameReference saved = protection.RetainVerificationImage(command, image, arrangement.Cut(),
                    CancellationToken.None);
                Assert.NotNull(saved);
                string path = Path.Combine(arrangement.RootPath, arrangement.ExecutionId, saved.RelativePath);
                Assert.True(File.Exists(path));
                WindowFrames selected = windows.Select(arrangement.Window(1000L, 3000L), new FrameAdmissionSnapshot(8L, false),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(ProtectionStanding.Selected, selected.Standing);
                Assert.Empty(selected.Frames);
                Assert.Null(protection.RetainVerificationImage(command, image, arrangement.Cut(),
                    CancellationToken.None));
                Assert.Equal(SinkAnswer.OverBound, sink.Offer(arrangement.Frame(3L, 20L, 2400L, 40)));

                protection.ReleaseVerificationImage(saved, arrangement.Cut(), CancellationToken.None);

                Assert.False(File.Exists(path));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(4L, 25L, 2450L, 40)));
            });
        }

        [Fact]
        public void Select_ForeignProtectionEndsBeforePromise_AllowsEviction()
        {
            var arrangement = new FramePoolArrangement("borrow-race");
            arrangement.Run(() =>
            {
                arrangement.Pool(new FramingRules(), out IFrameSink sink, out IFrameProtection protection,
                    out IWindowFrames windows, out IFramePoolRetirement retirement);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(arrangement.Activation(8, 120L, 400, 100L), arrangement.Cut()).Standing);
                var foreign = arrangement.Command("foreign");
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(foreign, arrangement.Protection(1000L, 2500L)).Standing);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(1L, 11L, 1000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(2L, 12L, 2000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(3L, 13L, 3000L, 40)));

                WindowFrames selected = windows.Select(arrangement.Window(1000L, 1000L), new FrameAdmissionSnapshot(3L, false),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(new long[] { 1L }, Sequences(selected.Frames));
                Assert.Equal(ProtectionStanding.Released,
                    protection.EndProtection(foreign, ProtectionStanding.Released).Standing);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(4L, 14L, 4000L, 40)));
                Assert.False(File.Exists(arrangement.FramePath(1L)));
                Assert.Equal(ProtectionStanding.Refused, protection.MarkPromised(selected.Frames).Standing);
            });
        }

        [Fact]
        public void ProtectBoundary_HoldsSelectedFrameAcrossForeignReleaseAndEviction()
        {
            var arrangement = new FramePoolArrangement("boundary-hold");
            arrangement.Run(() =>
            {
                arrangement.Pool(new FramingRules(), out IFrameSink sink, out IFrameProtection protection,
                    out IWindowFrames windows, out IFramePoolRetirement retirement);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(arrangement.Activation(8, 120L, 400, 100L), arrangement.Cut()).Standing);
                var foreign = arrangement.Command("foreign");
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(foreign, arrangement.Protection(1000L, 2500L)).Standing);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(1L, 11L, 1000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(2L, 12L, 2000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(3L, 13L, 3000L, 40)));

                Assert.Equal(ProtectionStanding.Protected,
                    protection.ProtectBoundary("boundary", arrangement.Window(1500L, 1500L)).Standing);
                WindowFrames selected = windows.Select(arrangement.Window(1500L, 1500L), new FrameAdmissionSnapshot(3L, false),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(new long[] { 1L }, Sequences(selected.Frames));
                Assert.Empty(selected.Missing);
                Assert.Equal(ProtectionStanding.Released,
                    protection.EndProtection(foreign, ProtectionStanding.Released).Standing);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(4L, 14L, 4000L, 40)));
                Assert.True(File.Exists(arrangement.FramePath(1L)));
                Assert.Equal(ProtectionStanding.Protected, protection.MarkPromised(selected.Frames).Standing);
                Assert.Equal(ProtectionStanding.Selected,
                    protection.EndBoundaryProtection("boundary", ProtectionStanding.Selected).Standing);
            });
        }

        //◆ Scope:        Rolling eviction protects accepted promises and unresolved standing extents.
        [Fact]
        public void Protect_PreventsAcceptedOrUncertainPromiseEviction()
        {
            var arrangement = new FramePoolArrangement("protect");
            arrangement.Run(() =>
            {
                var rules = new FramingRules();
                arrangement.Pool(rules, out IFrameSink sink, out IFrameProtection protection, out IWindowFrames windows,
                    out IFramePoolRetirement retirement);
                ActivationSnapshot activation = arrangement.Activation(8, 120L, 400, 100L);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(activation, arrangement.Cut()).Standing);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("adm-1"), arrangement.Protection(1000L, 2500L))
                        .Standing);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(1L, 11L, 1000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(2L, 12L, 2000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(3L, 13L, 3000L, 40)));
                Assert.Equal(SinkAnswer.OverBound, sink.Offer(arrangement.Frame(9L, 19L, 9000L, 40)));
                WindowFrames first = windows.Select(arrangement.Window(1000L, 2000L), new FrameAdmissionSnapshot(3L, false), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(ProtectionStanding.Selected, first.Standing);
                Assert.Equal(new long[] { 1L, 2L }, Sequences(first.Frames));
                Assert.Equal(ProtectionStanding.Protected,
                    protection.MarkPromised(ImmutableArray.Create(first.Frames[0])).Standing);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Promise the first frame and leave the second frame's Record acceptance unresolved.
                //◇   Because:    Real capacity pressure must preserve both through different custody paths. Selection
                //◇               itself pins nothing.
                Assert.Equal(ProtectionStanding.Unresolved,
                    protection.EndProtection(arrangement.Command("adm-1"), ProtectionStanding.Unresolved)
                        .Standing);
                Assert.Equal(SinkAnswer.OverBound, sink.Offer(arrangement.Frame(4L, 14L, 4000L, 40)));
                Assert.False(File.Exists(arrangement.FramePath(4L)));
                WindowFrames stillHeld = windows.Select(arrangement.Window(1000L, 3500L), new FrameAdmissionSnapshot(3L, false),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(new long[] { 1L, 2L, 3L }, Sequences(stillHeld.Frames));
                Assert.Equal(ProtectionStanding.Released,
                    protection.EndProtection(arrangement.Command("adm-1"), ProtectionStanding.Released)
                        .Standing);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(4L, 14L, 4000L, 40)));
                Assert.True(File.Exists(arrangement.FramePath(1L)));
                Assert.False(File.Exists(arrangement.FramePath(2L)));
                Assert.Equal(new string[] { arrangement.FramePath(1L), arrangement.FramePath(3L),
                    arrangement.FramePath(4L) }, arrangement.FrameFiles());
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("adm-2"), arrangement.Protection(1000L, 9000L))
                        .Standing);
                WindowFrames kept = windows.Select(arrangement.Window(1000L, 5000L), new FrameAdmissionSnapshot(4L, false), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(new long[] { 1L, 3L, 4L }, Sequences(kept.Frames));
                Assert.Equal(ProtectionStanding.Protected,
                    protection.MarkPromised(kept.Frames).Standing);
                Assert.Equal(SinkAnswer.OverBound, sink.Offer(arrangement.Frame(5L, 15L, 5000L, 40)));
                Assert.False(File.Exists(arrangement.FramePath(5L)));
                Assert.Equal(new string[] { arrangement.FramePath(1L), arrangement.FramePath(3L),
                    arrangement.FramePath(4L) }, arrangement.FrameFiles());
            });
        }

        //◆ Scope:        Boundary inclusion by the local represented sample point, separate from the image's own
        //◆               provenance and callback order.
        [Fact]
        public void Select_UsesRepresentedTimeAndExactAdmissionMarkForHeldFrames()
        {
            var arrangement = new FramePoolArrangement("select");
            arrangement.Run(() =>
            {
                var rules = new FramingRules();
                arrangement.Pool(rules, out IFrameSink sink, out IFrameProtection protection, out IWindowFrames windows,
                    out IFramePoolRetirement retirement);
                ActivationSnapshot activation = arrangement.Activation(16, 4000L, 400, 100L);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(activation, arrangement.Cut()).Standing);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("adm-1"), arrangement.Protection(1000L, 9000L))
                        .Standing);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Put the image and represented points on opposite sides of the window for different
                //◇               offers.
                //◇   Because:    Using the image's source point would select the wrong membership.
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(1L, 2000L, 1000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Held(2L, 10L, 2000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(3L, 9000L, 3000L, 40)));
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Add comparable frames beyond the mark and a frame from another domain.
                //◇   Because:    Each must be excluded even when its numeric sample point is within the window.
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(4L, 14L, 3200L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.ForeignDomain(5L, 2500L, 40)));
                WindowFrames selected = windows.Select(arrangement.Window(1500L, 3500L), new FrameAdmissionSnapshot(3L, false), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(ProtectionStanding.Selected, selected.Standing);
                Assert.Equal(new long[] { 2L, 3L }, Sequences(selected.Frames));
                //◆ BoundInference:
                //◆   From:       The held frame's separate represented and original observations.
                //◆   Warrants:   Local sample time carries no UTC claim; image provenance keeps its old point and UTC
                //◆               bracket.
                FrameReference held = selected.Frames[0];
                Assert.Equal(FrameRepresentation.Held, held.Representation);
                Assert.Equal(FrameRepresentation.Observed, selected.Frames[1].Representation);
                Assert.Equal(arrangement.Domain, held.Represented.ClockDomain);
                Assert.True(held.Represented.SourceKnown);
                Assert.Equal(2000L, held.Represented.SourceTick);
                Assert.Equal(2000L, held.Represented.ReceiptTick);
                Assert.Equal(Disposition.Unavailable, held.Represented.UtcDisposition);
                Assert.Equal(10L, held.Source.SourceTick);
                Assert.Equal(Disposition.Observed, held.Source.UtcDisposition);
                Assert.Equal(2, selected.Missing.Length);
                Assert.Equal(1500L, selected.Missing[0].From.ReceiptTick);
                Assert.Equal(1999L, selected.Missing[0].To.ReceiptTick);
                Assert.Equal(3000L, selected.Missing[1].From.ReceiptTick);
                Assert.Equal(3500L, selected.Missing[1].To.ReceiptTick);
                //◆ BoundInference:
                //◆   From:       A covered extent with no borrowed frame.
                //◆   Warrants:   A whole-extent gap rather than a healthy empty result.
                WindowFrames empty = windows.Select(arrangement.Window(6000L, 7000L), new FrameAdmissionSnapshot(5L, false), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(ProtectionStanding.Selected, empty.Standing);
                Assert.True(empty.Frames.IsEmpty);
                Assert.Equal(1, empty.Missing.Length);
                Assert.Equal(6000L, empty.Missing[0].From.ReceiptTick);
                Assert.Equal(7000L, empty.Missing[0].To.ReceiptTick);
                //◆ BoundInference:
                //◆   From:       An unestablished extent or ended cut.
                //◆   Warrants:   Missing frames and extents rather than established emptiness.
                WindowFrames unestablished = windows.Select(arrangement.UnestablishedWindow(), new FrameAdmissionSnapshot(5L, false),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(ProtectionStanding.Unresolved, unestablished.Standing);
                Assert.True(unestablished.Frames.IsDefault);
                Assert.True(unestablished.Missing.IsDefault);
                WindowFrames lapsed = windows.Select(arrangement.Window(1500L, 3500L), new FrameAdmissionSnapshot(3L, false), arrangement.Lapsed(),
                    CancellationToken.None);
                Assert.Equal(ProtectionStanding.Unresolved, lapsed.Standing);
                Assert.True(lapsed.Frames.IsDefault);
                //◆ BoundInference:
                //◆   From:       No covering protection before retirement.
                //◆   Warrants:   Unresolved even when the pool has retained frames.
                WindowFrames uncovered = windows.Select(arrangement.Window(20000L, 21000L), new FrameAdmissionSnapshot(5L, false),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(ProtectionStanding.Unresolved, uncovered.Standing);
                Assert.True(uncovered.Frames.IsDefault);
                Assert.True(uncovered.Missing.IsDefault);
            });
        }

        //◆ Scope:        One retained identity and charge across overlapping accepted memberships.
        [Fact]
        public void MarkPromised_KeepsExactWindowMembershipWithoutCopyingFrames()
        {
            var arrangement = new FramePoolArrangement("promise");
            arrangement.Run(() =>
            {
                var rules = new FramingRules();
                arrangement.Pool(rules, out IFrameSink sink, out IFrameProtection protection, out IWindowFrames windows,
                    out IFramePoolRetirement retirement);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Set four forty-byte frames against a 160-byte bound.
                //◇   Because:    Double-charging a shared promise would make the fourth offer fail.
                ActivationSnapshot activation = arrangement.Activation(4, 160L, 400, 100L);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(activation, arrangement.Cut()).Standing);
                //◆ Scope:        One retained frame and charge across two windows with coverage held constant.
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("adm-1"), arrangement.Protection(1000L, 9000L))
                        .Standing);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(1L, 11L, 1000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(2L, 12L, 2000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(3L, 13L, 3000L, 40)));
                WindowFrames wide = windows.Select(arrangement.Window(1000L, 3000L), new FrameAdmissionSnapshot(3L, false), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(new long[] { 1L, 2L, 3L }, Sequences(wide.Frames));
                Assert.Equal(ProtectionStanding.Protected,
                    protection.MarkPromised(wide.Frames).Standing);
                WindowFrames narrow = windows.Select(arrangement.Window(2000L, 3000L), new FrameAdmissionSnapshot(3L, false), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(new long[] { 2L, 3L }, Sequences(narrow.Frames));
                Assert.Equal(ProtectionStanding.Protected,
                    protection.MarkPromised(narrow.Frames).Standing);
                Assert.Equal(wide.Frames[1].Identity, narrow.Frames[0].Identity);
                Assert.Equal(wide.Frames[1].RelativePath, narrow.Frames[0].RelativePath);
                Assert.Equal(wide.Frames[1].Content.Sha256, narrow.Frames[0].Content.Sha256);
                Assert.Equal(wide.Frames[1].Content.Length, narrow.Frames[0].Content.Length);
                Assert.Equal(3, arrangement.FrameFileCount());
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(4L, 14L, 4000L, 40)));
                ProtectionAnswer refused = protection.MarkPromised(
                    ImmutableArray.Create(wide.Frames[0], arrangement.ForeignFrame()));
                Assert.Equal(ProtectionStanding.Refused, refused.Standing);
                Assert.False(string.IsNullOrEmpty(refused.Reason));
                Assert.Equal(4, arrangement.FrameFileCount());
                WindowFrames again = windows.Select(arrangement.Window(1000L, 4000L), new FrameAdmissionSnapshot(4L, false), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(new long[] { 1L, 2L, 3L, 4L }, Sequences(again.Frames));
            });
        }

        //◆ Scope:        Expired or requested retirement while a native write still acts.
        [Fact]
        public void Finish_StaysOwedUntilActualNativeFrameIoEnds()
        {
            var arrangement = new FramePoolArrangement("finish");
            arrangement.Run(() =>
            {
                var rules = new FramingRules();
                arrangement.Pool(rules, out IFrameSink sink, out IFrameProtection protection, out IWindowFrames windows,
                    out IFramePoolRetirement retirement);
                ActivationSnapshot activation = arrangement.Activation(8, 4000L, 400, 100L);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(activation, arrangement.Cut()).Standing);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("adm-1"), arrangement.Protection(1000L, 1L)).Standing);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Check the ordinary frame's observed name first.
                //◇   Because:    The next obstruction must affect the actual write path.
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(1L, 11L, 1000L, 40)));
                Assert.Equal(new string[] { arrangement.FramePath(1L) }, arrangement.FrameFiles());
                //◆ BoundInference:
                //◆   From:       A real Windows oplock is reached by the next open.
                //◆   Warrants:   The native submission is acting and unreturned. The arrangement owns the hold and
                //◆               joins its writer before removing inputs.
                arrangement.HoldFrameWrite(sink, arrangement.Frame(2L, 12L, 2000L, 40));
                Assert.True(arrangement.AwaitHeldOpen(TimeSpan.FromSeconds(20)),
                    "no real frame open reached the held path, so no native write was in flight");
                //◆ BoundInference:
                //◆   From:       Retirement while the native open is held.
                //◆   Warrants:   Owed until the submitted write actually returns regardless of the caller cut.
                CaptureAnswer owed = retirement.Finish(arrangement.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Owed, owed.Standing);
                Assert.Equal(RecordFault.Busy, owed.Fault);
                CaptureAnswer stillOwed = retirement.Finish(arrangement.Lapsed(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Owed, stillOwed.Standing);
                WindowDecision extent = arrangement.Window(1000L, 2000L);
                Assert.Equal(ProtectionStanding.EvictionClosed,
                    protection.ProtectBoundary("boundary", extent).Standing);
                WindowFrames selected = windows.Select(extent, new FrameAdmissionSnapshot(2L, false), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(new long[] { 1L }, Sequences(selected.Frames));
                Assert.Equal(ProtectionStanding.Protected, protection.MarkPromised(selected.Frames).Standing);
                Assert.Null(arrangement.ReleaseHeldWrite());
                Assert.Equal(SinkAnswer.Accepted, arrangement.HeldAnswer);
                CaptureAnswer ended = retirement.Finish(arrangement.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, ended.Standing);
                Assert.Equal(RecordFault.None, ended.Fault);
                Assert.Equal(arrangement.ExpectedBytes(2L, 40), arrangement.FrameBytes(2L));
                Assert.Equal(SinkAnswer.Closed, sink.Offer(arrangement.Frame(3L, 13L, 3000L, 40)));
                Assert.False(File.Exists(arrangement.FramePath(3L)));
            });
        }

        [Fact]
        public void OptionalClaims_ChargeSharedFramesOnceAndReleaseOnlyUnpromisedCustody()
        {
            var arrangement = new FramePoolArrangement("optional-claims");
            arrangement.Run(() =>
            {
                arrangement.Pool(new FramingRules(), out IFrameSink sink, out IFrameProtection protection,
                    out IWindowFrames windows, out IFramePoolRetirement retirement);
                Assert.Equal(ProtectionStanding.Protected, protection.Begin(
                    arrangement.Activation(2, 160L, 4, 80L, 4, 80L), arrangement.Cut()).Standing);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(1L, 1000L, 1000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(2L, 2000L, 2000L, 40)));
                Assert.Equal(ProtectionStanding.Protected, protection.Protect(arrangement.Command("adm-1"),
                    arrangement.Protection(1000L, 5000L)).Standing);
                WindowFrames selected = windows.Select(arrangement.Window(1000L, 2000L), new FrameAdmissionSnapshot(2L, false),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(new long[] { 1L, 2L }, Sequences(selected.Frames));
                FrameReference first = selected.Frames[0];
                FrameReference second = selected.Frames[1];

                Assert.Equal(ProtectionStanding.Protected,
                    protection.ClaimOptional(ImmutableArray<FrameReference>.Empty).Standing);
                Assert.Equal(ProtectionStanding.Refused, protection.ClaimOptional(selected.Frames).Standing);
                Assert.Equal(ProtectionStanding.Protected, protection.ClaimOptional(ImmutableArray.Create(second)).Standing);
                protection.ReleaseOptional(ImmutableArray.Create(second));

                var duplicate = ImmutableArray.Create(first, first);
                Assert.Equal(ProtectionStanding.Protected, protection.ClaimOptional(duplicate).Standing);
                Assert.Equal(ProtectionStanding.Refused, protection.ClaimOptional(selected.Frames).Standing);
                Assert.Equal(ProtectionStanding.Protected, protection.ClaimOptional(ImmutableArray.Create(first)).Standing);
                protection.ReleaseOptional(ImmutableArray.Create(first));
                Assert.Equal(ProtectionStanding.Refused, protection.ClaimOptional(ImmutableArray.Create(second)).Standing);
                protection.ReleaseOptional(duplicate);
                Assert.Equal(ProtectionStanding.Protected, protection.ClaimOptional(ImmutableArray.Create(second)).Standing);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.MarkPromised(ImmutableArray.Create(second)).Standing);
                protection.ReleaseOptional(ImmutableArray.Create(second));
                protection.ReleaseOptional(ImmutableArray.Create(second));
                Assert.Equal(ProtectionStanding.Refused, protection.ClaimOptional(ImmutableArray.Create(first)).Standing);
                Assert.Equal(ProtectionStanding.Protected, protection.ClaimOptional(ImmutableArray.Create(second)).Standing);
                protection.ReleaseOptional(ImmutableArray.Create(second));
                Assert.Equal(CaptureStanding.Retired,
                    retirement.Finish(arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Equal(ProtectionStanding.Protected, protection.ClaimOptional(ImmutableArray.Create(first)).Standing);
                protection.ReleaseOptional(ImmutableArray.Create(first));
            });
        }

        //◆ Scope:        Rolling retention on disk as well as in selection under repeated pressure.
        [Fact]
        public void Offer_KeepsPhysicalFramesWithinRetentionWhileRollingAndRefusesWhenOnlyPromisesRemain()
        {
            var arrangement = new FramePoolArrangement("rolling");
            arrangement.Run(() =>
            {
                var rules = new FramingRules();
                arrangement.Pool(rules, out IFrameSink sink, out IFrameProtection protection, out IWindowFrames windows,
                    out IFramePoolRetirement retirement);
                ActivationSnapshot activation = arrangement.Activation(4, 160L, 400, 100L);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(activation, arrangement.Cut()).Standing);
                for (long sequence = 1L; sequence <= 20L; sequence++)
                {
                    Assert.Equal(SinkAnswer.Accepted,
                        sink.Offer(arrangement.Frame(sequence, sequence, sequence * 1000L, 40)));
                    Assert.True(arrangement.FrameFileCount() <= 4,
                        "temporary frames exceeded the retention after offer " + sequence);
                    if (sequence == 8L)
                        Assert.Equal(new string[] { arrangement.FramePath(5L), arrangement.FramePath(6L),
                            arrangement.FramePath(7L), arrangement.FramePath(8L) }, arrangement.FrameFiles());
                }
                Assert.Equal(new string[] { arrangement.FramePath(17L), arrangement.FramePath(18L),
                    arrangement.FramePath(19L), arrangement.FramePath(20L) }, arrangement.FrameFiles());
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Take the extent after the rolling offers.
                //◇   Because:    Protection did not determine which files survived eviction.
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("adm-1"), arrangement.Protection(17000L, 5000L))
                        .Standing);
                WindowFrames survivors = windows.Select(arrangement.Window(17000L, 20000L), new FrameAdmissionSnapshot(20L, false),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(new long[] { 17L, 18L, 19L, 20L }, Sequences(survivors.Frames));
                Assert.Equal(ProtectionStanding.Protected,
                    protection.MarkPromised(survivors.Frames).Standing);
                Assert.Equal(SinkAnswer.OverBound, sink.Offer(arrangement.Frame(21L, 21L, 21000L, 40)));
                Assert.False(File.Exists(arrangement.FramePath(21L)));
                Assert.Equal(new string[] { arrangement.FramePath(17L), arrangement.FramePath(18L),
                    arrangement.FramePath(19L), arrangement.FramePath(20L) }, arrangement.FrameFiles());
                WindowFrames kept = windows.Select(arrangement.Window(17000L, 21000L), new FrameAdmissionSnapshot(21L, false), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(new long[] { 17L, 18L, 19L, 20L }, Sequences(kept.Frames));
            });
        }

        //◆ Scope:        Retry the exact owed eviction and release its capacity only after established removal.
        [Fact]
        public void Offer_ReclaimsTheSameCandidateAfterARefusedRemovalWithoutFreeingItsCapacityTwice()
        {
            var arrangement = new FramePoolArrangement("refused-removal");
            arrangement.Run(() =>
            {
                var rules = new FramingRules();
                arrangement.Pool(rules, out IFrameSink sink, out IFrameProtection protection, out IWindowFrames windows,
                    out IFramePoolRetirement retirement);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Make the byte bound bind before the frame count.
                //◇   Because:    A duplicated release would make room the byte policy does not allow.
                ActivationSnapshot activation = arrangement.Activation(10, 160L, 400, 100L);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(activation, arrangement.Cut()).Standing);
                for (long sequence = 1L; sequence <= 4L; sequence++)
                    Assert.Equal(SinkAnswer.Accepted,
                        sink.Offer(arrangement.Frame(sequence, sequence, sequence * 1000L, 40)));
                Assert.Equal(4, arrangement.FrameFileCount());
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Keep the original borrowed reference after the extent ends.
                //◇   Because:    A later promise can then address the exact candidate whose removal becomes owed.
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("adm-0"), arrangement.Protection(1000L, 500L))
                        .Standing);
                WindowFrames borrowed = windows.Select(arrangement.Window(1000L, 1500L), new FrameAdmissionSnapshot(4L, false),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(new long[] { 1L }, Sequences(borrowed.Frames));
                FrameReference oldestBorrowed = borrowed.Frames[0];
                Assert.Equal(ProtectionStanding.Released,
                    protection.EndProtection(arrangement.Command("adm-0"), ProtectionStanding.Released)
                        .Standing);
                //◆ BoundInference:
                //◆   From:       An ordinary reader holding the file without delete sharing.
                //◆   Warrants:   The operating system refuses the actual rolling removal.
                using (FileStream held = new FileStream(arrangement.FramePath(1L), FileMode.Open,
                    FileAccess.Read, FileShare.Read))
                {
                    Assert.Equal(SinkAnswer.Unavailable, sink.Offer(arrangement.Frame(5L, 5L, 5000L, 40)));
                    Assert.True(File.Exists(arrangement.FramePath(1L)));
                    Assert.False(File.Exists(arrangement.FramePath(5L)));
                    Assert.Equal(4, arrangement.FrameFileCount());
                    //◆ BoundInference:
                    //◆   From:       Newly protecting an extent after its frame removal became owed.
                    //◆   Warrants:   Coverage is established, but the frame remains unborrowable and the window is a
                    //◆               whole-extent gap.
                    Assert.Equal(ProtectionStanding.Protected,
                        protection.Protect(arrangement.Command("adm-late"),
                            arrangement.Protection(1000L, 500L)).Standing);
                    WindowFrames withoutCandidate = windows.Select(arrangement.Window(1000L, 1500L), new FrameAdmissionSnapshot(4L, false),
                        arrangement.Cut(), CancellationToken.None);
                    Assert.Equal(ProtectionStanding.Selected, withoutCandidate.Standing);
                    Assert.True(withoutCandidate.Frames.IsEmpty);
                    Assert.Equal(1, withoutCandidate.Missing.Length);
                    Assert.Equal(1000L, withoutCandidate.Missing[0].From.ReceiptTick);
                    Assert.Equal(1500L, withoutCandidate.Missing[0].To.ReceiptTick);
                    //◆ BoundInference:
                    //◆   From:       The admitted frame remains on disk while its removal is owed.
                    //◆   Warrants:   The gap describes a failed borrow of that frame.
                    Assert.Contains("could not be borrowed", withoutCandidate.Missing[0].Reason);
                    ProtectionAnswer stale = protection.MarkPromised(ImmutableArray.Create(oldestBorrowed));
                    Assert.Equal(ProtectionStanding.Refused, stale.Standing);
                    Assert.False(string.IsNullOrEmpty(stale.Reason));
                }
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(5L, 5L, 5000L, 40)));
                Assert.False(File.Exists(arrangement.FramePath(1L)));
                Assert.Equal(new string[] { arrangement.FramePath(2L), arrangement.FramePath(3L),
                    arrangement.FramePath(4L), arrangement.FramePath(5L) }, arrangement.FrameFiles());
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("adm-2"), arrangement.Protection(2000L, 4000L))
                        .Standing);
                WindowFrames reclaimed = windows.Select(arrangement.Window(2000L, 5000L), new FrameAdmissionSnapshot(5L, false),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(new long[] { 2L, 3L, 4L, 5L }, Sequences(reclaimed.Frames));
                Assert.Equal(ProtectionStanding.Protected,
                    protection.MarkPromised(reclaimed.Frames).Standing);
                Assert.Equal(SinkAnswer.OverBound, sink.Offer(arrangement.Frame(6L, 6L, 6000L, 40)));
                Assert.False(File.Exists(arrangement.FramePath(6L)));
                Assert.Equal(4, arrangement.FrameFileCount());
            });
        }

        //◆ Scope:        A promise preserves a frame across protection release. A new window still borrows only its
        //◆               covered frames until retirement.
        [Fact]
        public void Select_BorrowsOnlyProtectedCoverageThenStabilisesAfterActualRetirement()
        {
            var arrangement = new FramePoolArrangement("coverage");
            arrangement.Run(() =>
            {
                var rules = new FramingRules();
                arrangement.Pool(rules, out IFrameSink sink, out IFrameProtection protection, out IWindowFrames windows,
                    out IFramePoolRetirement retirement);
                ActivationSnapshot activation = arrangement.Activation(16, 4000L, 400, 100L);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(activation, arrangement.Cut()).Standing);
                for (long sequence = 1L; sequence <= 5L; sequence++)
                    Assert.Equal(SinkAnswer.Accepted,
                        sink.Offer(arrangement.Frame(sequence, sequence, sequence * 1000L, 40)));
                CommandReference earlier = arrangement.Command("adm-earlier");
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(earlier, arrangement.Protection(1000L, 500L)).Standing);
                WindowFrames first = windows.Select(arrangement.Window(1000L, 1000L), new FrameAdmissionSnapshot(5L, false), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(ProtectionStanding.Selected, first.Standing);
                Assert.Equal(1L, Assert.Single(first.Frames).Sequence);
                Assert.Equal(ProtectionStanding.Protected, protection.MarkPromised(first.Frames).Standing);
                Assert.Equal(ProtectionStanding.Selected,
                    protection.EndProtection(earlier, ProtectionStanding.Selected).Standing);

                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("adm-1"), arrangement.Protection(2000L, 1000L))
                        .Standing);
                WindowFrames clipped = windows.Select(arrangement.Window(1000L, 5000L), new FrameAdmissionSnapshot(5L, false), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(ProtectionStanding.Selected, clipped.Standing);
                Assert.Equal(new long[] { 2L, 3L }, Sequences(clipped.Frames));
                Assert.Equal(2, clipped.Missing.Length);
                Assert.Equal(1000L, clipped.Missing[0].From.ReceiptTick);
                Assert.Equal(1999L, clipped.Missing[0].To.ReceiptTick);
                Assert.Equal(3000L, clipped.Missing[1].From.ReceiptTick);
                Assert.Equal(5000L, clipped.Missing[1].To.ReceiptTick);
                Assert.True(File.Exists(arrangement.FramePath(1L)));
                Assert.True(File.Exists(arrangement.FramePath(5L)));
                //◆ BoundInference:
                //◆   From:       The clipped extents and the admitted frames still on disk.
                //◆   Warrants:   Outside the standing protection, those frames are present but cannot be borrowed.
                //◆               The lead-in says so, and the trailing extent speaks only of this window's own
                //◆               selection, never of what was received or of the merged video's displayed image.
                Assert.Contains("no borrowable frame", clipped.Missing[0].Reason);
                Assert.Equal("this window selected no later image for this span", clipped.Missing[1].Reason);
                WindowFrames uncovered = windows.Select(arrangement.Window(8000L, 9000L), new FrameAdmissionSnapshot(5L, false),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(ProtectionStanding.Unresolved, uncovered.Standing);
                Assert.True(uncovered.Frames.IsDefault);
                CaptureAnswer ended = retirement.Finish(arrangement.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, ended.Standing);
                WindowFrames stable = windows.Select(arrangement.Window(1000L, 5000L), new FrameAdmissionSnapshot(5L, false), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(ProtectionStanding.Selected, stable.Standing);
                Assert.Equal(new long[] { 1L, 2L, 3L, 4L, 5L }, Sequences(stable.Frames));
                Assert.True(stable.Missing.IsEmpty);
            });
        }

        //◆ Scope:        Refused frozen-span and extent-count boundaries preserve prior protections.
        [Fact]
        public void Protect_RefusesBeyondFrozenSpanOrExtentBoundAndKeepsPriorHolds()
        {
            var arrangement = new FramePoolArrangement("protect-bounds");
            arrangement.Run(() =>
            {
                var rules = new FramingRules();
                arrangement.Pool(rules, out IFrameSink sink, out IFrameProtection protection, out IWindowFrames windows,
                    out IFramePoolRetirement retirement);
                ActivationSnapshot activation = arrangement.Activation(16, 4000L, 400, 100L, 3);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(activation, arrangement.Cut()).Standing);
                for (long sequence = 1L; sequence <= 3L; sequence++)
                    Assert.Equal(SinkAnswer.Accepted,
                        sink.Offer(arrangement.Frame(sequence, sequence, sequence * 1000L, 40)));
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Place the exact-limit span away from sample points.
                //◇   Because:    It calibrates span admission without changing their coverage.
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("adm-ceiling"),
                        arrangement.Protection(10000000L, arrangement.ProtectionCeilingTicks)).Standing);
                ProtectionAnswer tooWide = protection.Protect(arrangement.Command("adm-wide"),
                    arrangement.Protection(2000L, arrangement.ProtectionCeilingTicks + 1L));
                Assert.Equal(ProtectionStanding.Refused, tooWide.Standing);
                Assert.False(string.IsNullOrEmpty(tooWide.Reason));
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("adm-1"), arrangement.Protection(1000L, 500L))
                        .Standing);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("adm-3"), arrangement.Protection(3000L, 500L))
                        .Standing);
                ProtectionAnswer beyond = protection.Protect(arrangement.Command("adm-4"),
                    arrangement.Protection(2000L, 500L));
                Assert.Equal(ProtectionStanding.Refused, beyond.Standing);
                Assert.False(string.IsNullOrEmpty(beyond.Reason));
                WindowFrames firstHold = windows.Select(arrangement.Window(1000L, 1500L), new FrameAdmissionSnapshot(3L, false),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(new long[] { 1L }, Sequences(firstHold.Frames));
                WindowFrames thirdHold = windows.Select(arrangement.Window(3000L, 3500L), new FrameAdmissionSnapshot(3L, false),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(new long[] { 3L }, Sequences(thirdHold.Frames));
                WindowFrames refusedSpan = windows.Select(arrangement.Window(2000L, 2500L), new FrameAdmissionSnapshot(3L, false),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(ProtectionStanding.Unresolved, refusedSpan.Standing);
                Assert.True(refusedSpan.Frames.IsDefault);
            });
        }

        [Fact]
        public void HoldFailureTail_LeavesANextCommandSlotAndCannotExtendItsOriginalCapTwice()
        {
            var arrangement = new FramePoolArrangement("failure-tail-protection");
            arrangement.Run(() =>
            {
                arrangement.Pool(new FramingRules(), out IFrameSink sink, out IFrameProtection protection,
                    out IWindowFrames windows, out IFramePoolRetirement retirement);
                var activation = arrangement.Activation(16, 4000L, 400, 100L, 2,
                    failureTail: TimeSpan.FromMilliseconds(1));
                Assert.Equal(ProtectionStanding.Protected, protection.Begin(activation, arrangement.Cut()).Standing);
                CommandReference failed = arrangement.Command("failed");
                CommandReference blocker = arrangement.Command("blocker");
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(failed, arrangement.Protection(1000L, 500L)).Standing);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(blocker, arrangement.Protection(7000L, 1000L)).Standing);
                Assert.Equal(ProtectionStanding.Refused,
                    protection.HoldFailureTail(failed, arrangement.Derived(11500L)).Standing);
                Assert.Equal(ProtectionStanding.Released,
                    protection.EndProtection(blocker, ProtectionStanding.Released).Standing);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.HoldFailureTail(failed, arrangement.Derived(11500L)).Standing);
                Assert.Equal(ProtectionStanding.Refused,
                    protection.HoldFailureTail(failed, arrangement.Derived(11501L)).Standing);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("next"), arrangement.Protection(12000L, 1000L)).Standing);

                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(1L, 1000L, 1000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(2L, 11000L, 11000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(3L, 11501L, 11501L, 40)));
                WindowFrames retained = windows.Select(arrangement.Window(1000L, 11501L), new FrameAdmissionSnapshot(3L, false),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(new long[] { 1L, 2L }, Sequences(retained.Frames));
            });
        }

        //◆ Scope:        A fixed storage-group loss summary keeps all observed causes, counts and provenance while
        //◆               distinguishing unjoined custody from no observed refusal.
        [Fact]
        public void ReadLosses_StaysDefaultUntilRetirementThenCombinesTheStorageGroupWithoutLosingCauses()
        {
            var arrangement = new FramePoolArrangement("losses");
            arrangement.Run(() =>
            {
                var rules = new FramingRules();
                arrangement.Pool(rules, out IFrameSink sink, out IFrameProtection protection, out IWindowFrames windows,
                    out IFramePoolRetirement retirement);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Choose independent capacity and declared-length limits.
                //◇   Because:    Each refusal has one identifiable cause.
                ActivationSnapshot activation = arrangement.Activation(3, 120L, 400, 100L);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(activation, arrangement.Cut()).Standing);
                Assert.True(retirement.ReadLosses().IsDefault);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(1L, 11L, 1000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(2L, 22L, 2000L, 40)));
                Assert.Equal(SinkAnswer.OverBound, sink.Offer(arrangement.Frame(3L, 33L, 3000L, 200)));
                rules.RefuseWith(QualificationRefusal.Malformed);
                Assert.Equal(SinkAnswer.Unavailable, sink.Offer(arrangement.Frame(4L, 44L, 4000L, 40)));
                rules.RefuseWith(QualificationRefusal.None);
                //◆ BoundInference:
                //◆   From:       A directory at the exact next file path.
                //◆   Warrants:   The actual native write cannot open its file, distinguishing storage from a bound
                //◆               refusal.
                arrangement.BlockFrameWritePath(5L);
                Assert.Equal(SinkAnswer.Unavailable, sink.Offer(arrangement.Frame(5L, 55L, 5000L, 40)));
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("adm-1"), arrangement.Protection(1000L, 1500L))
                        .Standing);
                WindowFrames firstTwo = windows.Select(arrangement.Window(1000L, 2500L), new FrameAdmissionSnapshot(2L, false),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(new long[] { 1L, 2L }, Sequences(firstTwo.Frames));
                Assert.Equal(ProtectionStanding.Protected,
                    protection.MarkPromised(firstTwo.Frames).Standing);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(6L, 66L, 6000L, 40)));
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("adm-2"), arrangement.Protection(6000L, 500L))
                        .Standing);
                WindowFrames sixth = windows.Select(arrangement.Window(6000L, 6500L), new FrameAdmissionSnapshot(6L, false), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(new long[] { 6L }, Sequences(sixth.Frames));
                Assert.Equal(ProtectionStanding.Protected,
                    protection.MarkPromised(sixth.Frames).Standing);
                Assert.Equal(SinkAnswer.OverBound, sink.Offer(arrangement.Frame(7L, 77L, 7000L, 40)));
                Assert.True(retirement.ReadLosses().IsDefault);
                Assert.Equal(CaptureStanding.Retired,
                    retirement.Finish(arrangement.Cut(), CancellationToken.None).Standing);
                ImmutableArray<FrameLoss> losses = retirement.ReadLosses();
                FrameLoss storage = Assert.Single(losses);
                Assert.Equal(FrameLossReason.Full | FrameLossReason.OverBound | FrameLossReason.FramingRefused
                    | FrameLossReason.WriteFailed, storage.Reasons);
                Assert.Equal(FrameLossStage.TemporaryStorage, storage.Stage);
                Assert.Equal(FrameLossGroup.Ordinary, storage.Group);
                Assert.Equal(4L, storage.KnownCount);
                Assert.True(storage.CountComplete);
                Assert.Equal(4L, storage.KnownSourceCount);
                Assert.True(storage.SourceComplete);
                Assert.Equal(320L, storage.OmittedStageBytes);
                Assert.Equal(3000L, storage.FirstSource.ReceiptTick);
                Assert.Equal(7000L, storage.LastSource.ReceiptTick);
                //◆ BoundInference:
                //◆   From:       The loss extent and accompanying original frame provenance.
                //◆   Warrants:   The local represented envelope has no UTC claim, while the first and last original
                //◆               observations keep their own points and UTC brackets.
                Assert.Equal(arrangement.Domain, storage.FirstSource.ClockDomain);
                Assert.True(storage.FirstSource.SourceKnown);
                Assert.Equal(3000L, storage.FirstSource.SourceTick);
                Assert.Equal(Disposition.Unavailable, storage.FirstSource.UtcDisposition);
                Assert.Equal(33L, storage.FirstReceipt.SourceTick);
                Assert.Equal(3000L, storage.FirstReceipt.ReceiptTick);
                Assert.Equal(Disposition.Observed, storage.FirstReceipt.UtcDisposition);
                Assert.Equal(77L, storage.LastReceipt.SourceTick);
                Assert.Equal(7000L, storage.LastReceipt.ReceiptTick);
                ImmutableArray<FrameLoss> again = retirement.ReadLosses();
                FrameLoss repeated = Assert.Single(again);
                Assert.Equal(storage.Reasons, repeated.Reasons);
                Assert.Equal(storage.KnownCount, repeated.KnownCount);
                Assert.Equal(storage.FirstSource.ReceiptTick, repeated.FirstSource.ReceiptTick);
                Assert.Equal(storage.LastSource.ReceiptTick, repeated.LastSource.ReceiptTick);
                arrangement.Pool(new FramingRules(), out IFrameSink quietSink, out IFrameProtection quietProtection,
                    out IWindowFrames quietWindows, out IFramePoolRetirement quietRetirement);
                Assert.Equal(ProtectionStanding.Protected,
                    quietProtection.Begin(activation, arrangement.Cut()).Standing);
                Assert.True(quietRetirement.ReadLosses().IsDefault);
                Assert.Equal(CaptureStanding.Retired,
                    quietRetirement.Finish(arrangement.Cut(), CancellationToken.None).Standing);
                Assert.False(quietRetirement.ReadLosses().IsDefault);
                Assert.True(quietRetirement.ReadLosses().IsEmpty);
            });
        }

        //◆ Scope:        Whole-offer custody before native submission and final summary stability after the offer
        //◆               settles.
        [Fact]
        public void Finish_StaysOwedWhileAnAdmittedOfferActsThenFixesTheFinalSnapshot()
        {
            var arrangement = new FramePoolArrangement("offer-finish");
            arrangement.Run(() =>
            {
                //◆ BoundInference:
                //◆   From:       A reentrant retirement requested inside the scripted framing port.
                //◆   Warrants:   The offer still acts before native storage. The reentrant retirement call runs on the
                //◆               offering thread.
                var rules = new FramingRules();
                arrangement.Pool(rules, out IFrameSink sink, out IFrameProtection protection, out IWindowFrames windows,
                    out IFramePoolRetirement retirement);
                ActivationSnapshot activation = arrangement.Activation(8, 4000L, 400, 100L);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(activation, arrangement.Cut()).Standing);
                int callsWhenAsked = 0;
                CaptureStanding askedStanding = CaptureStanding.Started;
                RecordFault askedFault = RecordFault.None;
                bool lossesStillMissing = false;
                rules.DuringInspect(delegate ()
                {
                    callsWhenAsked = rules.Calls;
                    CaptureAnswer asked = retirement.Finish(arrangement.Cut(), CancellationToken.None);
                    askedStanding = asked.Standing;
                    askedFault = asked.Fault;
                    lossesStillMissing = retirement.ReadLosses().IsDefault;
                });
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(1L, 11L, 1000L, 40)));
                Assert.Equal(1, callsWhenAsked);
                Assert.Equal(CaptureStanding.Owed, askedStanding);
                Assert.Equal(RecordFault.Busy, askedFault);
                Assert.True(lossesStillMissing);
                CaptureAnswer ended = retirement.Finish(arrangement.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, ended.Standing);
                Assert.True(File.Exists(arrangement.FramePath(1L)));
                WindowFrames stable = windows.Select(arrangement.Window(1000L, 2000L), new FrameAdmissionSnapshot(1L, false), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(new long[] { 1L }, Sequences(stable.Frames));
                Assert.True(retirement.ReadLosses().IsEmpty);
                WindowFrames again = windows.Select(arrangement.Window(1000L, 2000L), new FrameAdmissionSnapshot(1L, false), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(new long[] { 1L }, Sequences(again.Frames));
                Assert.True(retirement.ReadLosses().IsEmpty);
                //◆ Scope:        A framing refusal after retirement was requested still appears in the final loss
                //◆               summary exactly once.
                var refusingRules = new FramingRules();
                arrangement.Pool(refusingRules, out IFrameSink refusedSink, out IFrameProtection refusedProtection,
                    out IWindowFrames refusedWindows, out IFramePoolRetirement refusedRetirement);
                Assert.Equal(ProtectionStanding.Protected,
                    refusedProtection.Begin(activation, arrangement.Cut()).Standing);
                CaptureStanding refusedAsk = CaptureStanding.Started;
                refusingRules.RefuseWith(QualificationRefusal.Malformed);
                refusingRules.DuringInspect(delegate ()
                {
                    refusedAsk = refusedRetirement.Finish(arrangement.Cut(), CancellationToken.None).Standing;
                });
                Assert.Equal(SinkAnswer.Unavailable, refusedSink.Offer(arrangement.Frame(2L, 22L, 2000L, 40)));
                Assert.Equal(CaptureStanding.Owed, refusedAsk);
                Assert.Equal(CaptureStanding.Retired,
                    refusedRetirement.Finish(arrangement.Cut(), CancellationToken.None).Standing);
                ImmutableArray<FrameLoss> refused = refusedRetirement.ReadLosses();
                Assert.Equal(1, refused.Length);
                Assert.Equal(FrameLossReason.FramingRefused, refused[0].Reasons);
                Assert.Equal(1L, refused[0].KnownCount);
                Assert.Equal(2000L, refused[0].FirstSource.ReceiptTick);
                Assert.False(File.Exists(arrangement.FramePath(2L)));
            });
        }

        private static long[] Sequences(ImmutableArray<FrameReference> frames)
        {
            var sequences = new long[frames.Length];
            for (int i = 0; i < frames.Length; i++) sequences[i] = frames[i].Sequence;
            return sequences;
        }
    }
}
