//◆ Frame admission, protection, unique charge, bounded rolling retention on disk and native retirement.
//◆ Best-known arts: explicit resource ownership; boundary-value testing; real resource obstruction.
//◇ Minimal sufficiency: One retained frame replaces pin registries, duplicate files and guessed memory gates.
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
    //◆ Each case composes the real unit over its own isolated storage root with real temporary frame files.
    //◆  The one controlled collaborator is the pure JPEG framing port; the clock, the files and, in the
    //◆  retirement case, the blocking native open are real.
    public sealed class PromisedFrameBufferTest
    {
        //◆ The received pure JPEG port is reached; a digest cannot replace its admission answer.
        [Fact]
        public void Accept_AppliesReceivedJpegRulesAndChargesEachRetainedFrameOnce()
        {
            var arrangement = new FramePoolArrangement("accept");
            arrangement.Run(() =>
            {
                var rules = new FramingRules();
                IFrameSink sink;
                IFrameProtection protection;
                IWindowFrames windows;
                IFramePoolRetirement retirement;
                arrangement.Pool(rules, out sink, out protection, out windows, out retirement);
                //◆ Three forty-byte frames fill a hundred-and-twenty-byte bound exactly, and one standing
                //◆  protection covers all three, so the bound is what must refuse a fourth.
                ActivationSnapshot activation = arrangement.Activation(8, 120L, 400, 100L);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(activation, arrangement.Cut()).Standing);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("adm-1"), arrangement.Protection(1000L, 9000L))
                        .Standing);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(1L, 11L, 1000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(2L, 12L, 2000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(3L, 13L, 3000L, 40)));
                //◇ Admission is decided by the rules port on this pool's own declared bounds and on the exact
                //◇ offered bytes: neither a declared width nor a content digest would establish that.
                Assert.Equal(3, rules.Calls);
                Assert.Equal(100L, rules.LastMaxBytes);
                Assert.Equal(1280, rules.LastMaxWidth);
                Assert.Equal(720, rules.LastMaxHeight);
                Assert.Equal(arrangement.ExpectedBytes(3L, 40), rules.Inspected(2));
                //◆ The written frame carries those same bytes, so framing and storage saw one buffer's content.
                Assert.True(File.Exists(arrangement.FramePath(1L)));
                Assert.Equal(arrangement.ExpectedBytes(1L, 40), arrangement.FrameBytes(1L));
                //◆ Each retained frame is charged once: a fourth forty-byte frame does not fit the exact
                //◆  hundred-and-twenty-byte bound, and that bound refuses it before the rules port is reached.
                Assert.Equal(SinkAnswer.OverBound, sink.Offer(arrangement.Frame(4L, 14L, 4000L, 40)));
                Assert.Equal(3, rules.Calls);
                Assert.Equal(3, arrangement.FrameFileCount());
                Assert.False(File.Exists(arrangement.FramePath(4L)));
                //◆ Once the protection is released the pool can reclaim room again, and a refusal from the
                //◆  rules port is not retention: it writes no file and releases that frame's reservation, so a
                //◆  following admitted frame is still accepted.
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
        public void Select_ForeignProtectionEndsBeforePromise_AllowsEviction()
        {
            var arrangement = new FramePoolArrangement("borrow-race");
            arrangement.Run(() =>
            {
                IFrameSink sink;
                IFrameProtection protection;
                IWindowFrames windows;
                IFramePoolRetirement retirement;
                arrangement.Pool(new FramingRules(), out sink, out protection, out windows, out retirement);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(arrangement.Activation(8, 120L, 400, 100L), arrangement.Cut()).Standing);
                var foreign = arrangement.Command("foreign");
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(foreign, arrangement.Protection(1000L, 2500L)).Standing);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(1L, 11L, 1000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(2L, 12L, 2000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(3L, 13L, 3000L, 40)));

                WindowFrames selected = windows.Select(arrangement.Window(1000L, 1000L), 3L,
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
                IFrameSink sink;
                IFrameProtection protection;
                IWindowFrames windows;
                IFramePoolRetirement retirement;
                arrangement.Pool(new FramingRules(), out sink, out protection, out windows, out retirement);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(arrangement.Activation(8, 120L, 400, 100L), arrangement.Cut()).Standing);
                var foreign = arrangement.Command("foreign");
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(foreign, arrangement.Protection(1000L, 2500L)).Standing);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(1L, 11L, 1000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(2L, 12L, 2000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(3L, 13L, 3000L, 40)));

                Assert.Equal(ProtectionStanding.Protected,
                    protection.ProtectBoundary("boundary", arrangement.Window(1000L, 1000L)).Standing);
                WindowFrames selected = windows.Select(arrangement.Window(1000L, 1000L), 3L,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(new long[] { 1L }, Sequences(selected.Frames));
                Assert.Equal(ProtectionStanding.Released,
                    protection.EndProtection(foreign, ProtectionStanding.Released).Standing);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(4L, 14L, 4000L, 40)));
                Assert.True(File.Exists(arrangement.FramePath(1L)));
                Assert.Equal(ProtectionStanding.Protected, protection.MarkPromised(selected.Frames).Standing);
                Assert.Equal(ProtectionStanding.Selected,
                    protection.EndBoundaryProtection("boundary", ProtectionStanding.Selected).Standing);
            });
        }

        //◆ No capacity policy may evict admitted required/retained facts or bytes under another window.
        [Fact]
        public void Protect_PreventsAcceptedOrUncertainPromiseEviction()
        {
            var arrangement = new FramePoolArrangement("protect");
            arrangement.Run(() =>
            {
                var rules = new FramingRules();
                IFrameSink sink;
                IFrameProtection protection;
                IWindowFrames windows;
                IFramePoolRetirement retirement;
                arrangement.Pool(rules, out sink, out protection, out windows, out retirement);
                ActivationSnapshot activation = arrangement.Activation(8, 120L, 400, 100L);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(activation, arrangement.Cut()).Standing);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("adm-1"), arrangement.Protection(1000L, 2500L))
                        .Standing);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(1L, 11L, 1000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(2L, 12L, 2000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(3L, 13L, 3000L, 40)));
                //◆ Every retained frame lies inside the standing extent, so capacity refuses a new frame
                //◆  rather than evicting protected lead-in or in-progress footage.
                Assert.Equal(SinkAnswer.OverBound, sink.Offer(arrangement.Frame(9L, 19L, 9000L, 40)));
                WindowFrames first = windows.Select(arrangement.Window(1000L, 2000L), 3L, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(ProtectionStanding.Selected, first.Standing);
                Assert.Equal(new long[] { 1L, 2L }, Sequences(first.Frames));
                Assert.Equal(ProtectionStanding.Protected,
                    protection.MarkPromised(ImmutableArray.Create(first.Frames[0])).Standing);
                //◆ Frame 1 is an accepted promise. Frame 2 was borrowed by that window and promised by
                //◆  nothing yet, so its own Record acceptance is unknown: declaring that unknown ending keeps
                //◆  the extent standing, and real disk pressure must then be refused rather than reclaiming
                //◆  either of them. Selecting pinned nothing; the standing extent is what protects them.
                Assert.Equal(ProtectionStanding.Unresolved,
                    protection.EndProtection(arrangement.Command("adm-1"), ProtectionStanding.Unresolved)
                        .Standing);
                Assert.Equal(SinkAnswer.OverBound, sink.Offer(arrangement.Frame(4L, 14L, 4000L, 40)));
                Assert.False(File.Exists(arrangement.FramePath(4L)));
                WindowFrames stillHeld = windows.Select(arrangement.Window(1000L, 3500L), 3L,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(new long[] { 1L, 2L, 3L }, Sequences(stillHeld.Frames));
                //◆ A positive resolution is different: once the caller declares the ending released, the frames
                //◆  it never promised are genuinely reclaimable, and the accepted promise still is not.
                Assert.Equal(ProtectionStanding.Released,
                    protection.EndProtection(arrangement.Command("adm-1"), ProtectionStanding.Released)
                        .Standing);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(4L, 14L, 4000L, 40)));
                Assert.True(File.Exists(arrangement.FramePath(1L)));
                Assert.False(File.Exists(arrangement.FramePath(2L)));
                Assert.Equal(new string[] { arrangement.FramePath(1L), arrangement.FramePath(3L),
                    arrangement.FramePath(4L) }, arrangement.FrameFiles());
                //◆ With every retained frame an accepted promise, capacity refuses the next frame instead of
                //◆  deleting one, and all three are still there and still selectable under a fresh extent.
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("adm-2"), arrangement.Protection(1000L, 9000L))
                        .Standing);
                WindowFrames kept = windows.Select(arrangement.Window(1000L, 5000L), 4L, arrangement.Cut(),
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

        //◆ Delayed arrival is not a new image; boundary inclusion follows observed provenance rather than
        //◆ callback order.
        [Fact]
        public void Select_UsesRepresentedTimeAndExactAdmissionMarkForHeldFrames()
        {
            var arrangement = new FramePoolArrangement("select");
            arrangement.Run(() =>
            {
                var rules = new FramingRules();
                IFrameSink sink;
                IFrameProtection protection;
                IWindowFrames windows;
                IFramePoolRetirement retirement;
                arrangement.Pool(rules, out sink, out protection, out windows, out retirement);
                ActivationSnapshot activation = arrangement.Activation(16, 4000L, 400, 100L);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(activation, arrangement.Cut()).Standing);
                //◆ One extent covers every sample point this case offers, so coverage is not what any
                //◆  assertion below turns on; membership, the admission mark and the clock domain are.
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("adm-1"), arrangement.Protection(1000L, 9000L))
                        .Standing);
                //◆ Frame 1's image provenance lies inside the window while its sample point lies before it;
                //◆  frames 2 and 3 are the reverse, frame 2 being a late sample of a much older image. A rule
                //◆  reading provenance would select frame 1 and drop both of these.
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(1L, 2000L, 1000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Held(2L, 10L, 2000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(3L, 9000L, 3000L, 40)));
                //◆ Frame 4's sample point is inside the window and only the admission mark excludes it; frame
                //◆  5's is inside too, and only its foreign clock domain does.
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(4L, 14L, 3200L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.ForeignDomain(5L, 2500L, 40)));
                WindowFrames selected = windows.Select(arrangement.Window(1500L, 3500L), 3L, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(ProtectionStanding.Selected, selected.Standing);
                Assert.Equal(new long[] { 2L, 3L }, Sequences(selected.Frames));
                //◆ The held frame stays a distinct held occurrence: its represented coordinate is the observed
                //◆  local sampling point with no UTC claimed, while its source keeps the original image's older
                //◆  tick and its observed bracket.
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
                //◆ The extent the selected frames do not cover is declared, never filled in.
                Assert.Equal(2, selected.Missing.Length);
                Assert.Equal(1500L, selected.Missing[0].From.ReceiptTick);
                Assert.Equal(2000L, selected.Missing[0].To.ReceiptTick);
                Assert.Equal(3000L, selected.Missing[1].From.ReceiptTick);
                Assert.Equal(3500L, selected.Missing[1].To.ReceiptTick);
                //◆ An extent nothing was admitted in is an explicit whole-extent gap, never a healthy empty
                //◆  window.
                WindowFrames empty = windows.Select(arrangement.Window(6000L, 7000L), 5L, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(ProtectionStanding.Selected, empty.Standing);
                Assert.True(empty.Frames.IsEmpty);
                Assert.Equal(1, empty.Missing.Length);
                Assert.Equal(6000L, empty.Missing[0].From.ReceiptTick);
                Assert.Equal(7000L, empty.Missing[0].To.ReceiptTick);
                //◆ An unestablished extent and an ended cut establish nothing: frames and extents are both
                //◆  missing rather than empty.
                WindowFrames unestablished = windows.Select(arrangement.UnestablishedWindow(), 5L,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(ProtectionStanding.Unresolved, unestablished.Standing);
                Assert.True(unestablished.Frames.IsDefault);
                Assert.True(unestablished.Missing.IsDefault);
                WindowFrames lapsed = windows.Select(arrangement.Window(1500L, 3500L), 3L, arrangement.Lapsed(),
                    CancellationToken.None);
                Assert.Equal(ProtectionStanding.Unresolved, lapsed.Standing);
                Assert.True(lapsed.Frames.IsDefault);
                //◆ A window no standing extent covers at all establishes nothing before retirement, however
                //◆  many frames the pool holds: unknown, never an empty answer.
                WindowFrames uncovered = windows.Select(arrangement.Window(20000L, 21000L), 5L,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(ProtectionStanding.Unresolved, uncovered.Standing);
                Assert.True(uncovered.Frames.IsDefault);
                Assert.True(uncovered.Missing.IsDefault);
            });
        }

        //◆ Each admitted observation has one canonical retained identity/byte charge across overlapping
        //◆ windows.
        [Fact]
        public void MarkPromised_KeepsExactWindowMembershipWithoutCopyingFrames()
        {
            var arrangement = new FramePoolArrangement("promise");
            arrangement.Run(() =>
            {
                var rules = new FramingRules();
                IFrameSink sink;
                IFrameProtection protection;
                IWindowFrames windows;
                IFramePoolRetirement retirement;
                arrangement.Pool(rules, out sink, out protection, out windows, out retirement);
                //◆ Four forty-byte frames fit the hundred-and-sixty-byte bound exactly, so a promise that
                //◆  charged or copied its frames a second time would leave no room for the fourth.
                ActivationSnapshot activation = arrangement.Activation(4, 160L, 400, 100L);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(activation, arrangement.Cut()).Standing);
                //◆ One extent covers both windows below, so what the overlap proves is the one retained frame
                //◆  and the one charge, not coverage.
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("adm-1"), arrangement.Protection(1000L, 9000L))
                        .Standing);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(1L, 11L, 1000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(2L, 12L, 2000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(3L, 13L, 3000L, 40)));
                WindowFrames wide = windows.Select(arrangement.Window(1000L, 3000L), 3L, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(new long[] { 1L, 2L, 3L }, Sequences(wide.Frames));
                Assert.Equal(ProtectionStanding.Protected,
                    protection.MarkPromised(wide.Frames).Standing);
                WindowFrames narrow = windows.Select(arrangement.Window(2000L, 3000L), 3L, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(new long[] { 2L, 3L }, Sequences(narrow.Frames));
                Assert.Equal(ProtectionStanding.Protected,
                    protection.MarkPromised(narrow.Frames).Standing);
                //◆ The overlapping windows name one retained frame: equal identity, relative path and content
                //◆  binding, with exactly three physical frames under the owned root.
                Assert.Equal(wide.Frames[1].Identity, narrow.Frames[0].Identity);
                Assert.Equal(wide.Frames[1].RelativePath, narrow.Frames[0].RelativePath);
                Assert.Equal(wide.Frames[1].Content.Sha256, narrow.Frames[0].Content.Sha256);
                Assert.Equal(wide.Frames[1].Content.Length, narrow.Frames[0].Content.Length);
                Assert.Equal(3, arrangement.FrameFileCount());
                //◆ Each frame is charged once however many windows promised it, so the fourth frame still fits.
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(4L, 14L, 4000L, 40)));
                //◆ All or nothing: a membership naming a frame this pool never retained promises nothing and
                //◆  leaves the established membership exactly as it was.
                ProtectionAnswer refused = protection.MarkPromised(
                    ImmutableArray.Create(wide.Frames[0], arrangement.ForeignFrame()));
                Assert.Equal(ProtectionStanding.Refused, refused.Standing);
                Assert.False(string.IsNullOrEmpty(refused.Reason));
                Assert.Equal(4, arrangement.FrameFileCount());
                WindowFrames again = windows.Select(arrangement.Window(1000L, 4000L), 4L, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(new long[] { 1L, 2L, 3L, 4L }, Sequences(again.Frames));
            });
        }

        //◆ Expired caller or requested stop cannot authorize cleanup of a still-acting write or callback.
        [Fact]
        public void Finish_StaysOwedUntilActualNativeFrameIoEnds()
        {
            var arrangement = new FramePoolArrangement("finish");
            arrangement.Run(() =>
            {
                var rules = new FramingRules();
                IFrameSink sink;
                IFrameProtection protection;
                IWindowFrames windows;
                IFramePoolRetirement retirement;
                arrangement.Pool(rules, out sink, out protection, out windows, out retirement);
                ActivationSnapshot activation = arrangement.Activation(8, 4000L, 400, 100L);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(activation, arrangement.Cut()).Standing);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("adm-1"), arrangement.Protection(1000L, 1L)).Standing);
                //◆ One ordinary frame first: its observed file name establishes that the obstruction below
                //◆  stands at the exact path this unit's next frame write opens.
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(1L, 11L, 1000L, 40)));
                Assert.Equal(new string[] { arrangement.FramePath(1L) }, arrangement.FrameFiles());
                //◆ A real Windows oplock on the next frame's own path holds that frame's open inside the
                //◆  operating system, so the write is genuinely submitted and unreturned while retirement is
                //◆  asked. No controlled port can establish this.
                //◆ The arrangement owns that hold and the offering thread, so the hold is released and the
                //◆  thread is joined and observed by its own cleanup even if a line below fails first, and no
                //◆  raw frame input is removed before that.
                arrangement.HoldFrameWrite(sink, arrangement.Frame(2L, 12L, 2000L, 40));
                Assert.True(arrangement.AwaitHeldOpen(TimeSpan.FromSeconds(20)),
                    "no real frame open reached the held path, so no native write was in flight");
                //◆ A requested stop is not a join: while that submitted write has not returned, retirement
                //◆  stays Owed however often it is asked and whatever the caller's cut says.
                CaptureAnswer owed = retirement.Finish(arrangement.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Owed, owed.Standing);
                Assert.Equal(RecordFault.Busy, owed.Fault);
                CaptureAnswer stillOwed = retirement.Finish(arrangement.Lapsed(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Owed, stillOwed.Standing);
                WindowDecision extent = arrangement.Window(1000L, 2000L);
                Assert.Equal(ProtectionStanding.EvictionClosed,
                    protection.ProtectBoundary("boundary", extent).Standing);
                WindowFrames selected = windows.Select(extent, 2L, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(new long[] { 1L }, Sequences(selected.Frames));
                Assert.Equal(ProtectionStanding.Protected, protection.MarkPromised(selected.Frames).Standing);
                //◆ Releasing the hold completes the break, so the held write runs to its own end and that
                //◆  frame is accepted; the release reports the actual observed join, not a timeout.
                Assert.Null(arrangement.ReleaseHeldWrite());
                Assert.Equal(SinkAnswer.Accepted, arrangement.HeldAnswer);
                CaptureAnswer ended = retirement.Finish(arrangement.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, ended.Standing);
                Assert.Equal(RecordFault.None, ended.Fault);
                Assert.Equal(arrangement.ExpectedBytes(2L, 40), arrangement.FrameBytes(2L));
                //◆ The latch holds after retirement: nothing further is admitted.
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
                WindowFrames selected = windows.Select(arrangement.Window(1000L, 2000L), 2L,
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

        //◆ A small retention rolls on disk as well as in memory: repeatedly exceeding it leaves the policy's
        //◆ own number of physical frames, and only frames no window claimed.
        [Fact]
        public void Offer_KeepsPhysicalFramesWithinRetentionWhileRollingAndRefusesWhenOnlyPromisesRemain()
        {
            var arrangement = new FramePoolArrangement("rolling");
            arrangement.Run(() =>
            {
                var rules = new FramingRules();
                IFrameSink sink;
                IFrameProtection protection;
                IWindowFrames windows;
                IFramePoolRetirement retirement;
                arrangement.Pool(rules, out sink, out protection, out windows, out retirement);
                //◆ Four forty-byte frames are the whole retention and twenty offers exceed it five times over,
                //◆  so every count below is the frozen policy's own, not a number read back off the pool.
                ActivationSnapshot activation = arrangement.Activation(4, 160L, 400, 100L);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(activation, arrangement.Cut()).Standing);
                for (long sequence = 1L; sequence <= 20L; sequence++)
                {
                    Assert.Equal(SinkAnswer.Accepted,
                        sink.Offer(arrangement.Frame(sequence, sequence, sequence * 1000L, 40)));
                    //◇ The bound holds after every single offer, not only once the run has finished.
                    Assert.True(arrangement.FrameFileCount() <= 4,
                        "temporary frames exceeded the retention after offer " + sequence);
                    if (sequence == 8L)
                        Assert.Equal(new string[] { arrangement.FramePath(5L), arrangement.FramePath(6L),
                            arrangement.FramePath(7L), arrangement.FramePath(8L) }, arrangement.FrameFiles());
                }
                //◆ Exactly the last four admitted frames survive, by identity, on disk and in a selection.
                Assert.Equal(new string[] { arrangement.FramePath(17L), arrangement.FramePath(18L),
                    arrangement.FramePath(19L), arrangement.FramePath(20L) }, arrangement.FrameFiles());
                //◇ The extent is taken only now, after the rolling is over, so it protected none of it.
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("adm-1"), arrangement.Protection(17000L, 5000L))
                        .Standing);
                WindowFrames survivors = windows.Select(arrangement.Window(17000L, 20000L), 20L,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(new long[] { 17L, 18L, 19L, 20L }, Sequences(survivors.Frames));
                //◆ Once those four are promised nothing is evictable, so capacity refuses the next frame
                //◆  rather than deleting an accepted promise, and every promised file is still there.
                Assert.Equal(ProtectionStanding.Protected,
                    protection.MarkPromised(survivors.Frames).Standing);
                Assert.Equal(SinkAnswer.OverBound, sink.Offer(arrangement.Frame(21L, 21L, 21000L, 40)));
                Assert.False(File.Exists(arrangement.FramePath(21L)));
                Assert.Equal(new string[] { arrangement.FramePath(17L), arrangement.FramePath(18L),
                    arrangement.FramePath(19L), arrangement.FramePath(20L) }, arrangement.FrameFiles());
                WindowFrames kept = windows.Select(arrangement.Window(17000L, 21000L), 21L, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(new long[] { 17L, 18L, 19L, 20L }, Sequences(kept.Frames));
            });
        }

        //◆ A refused removal frees nothing and loses nothing: the same candidate is reclaimed once its real
        //◆ obstruction is gone, its capacity is freed exactly once, and no promise is deleted for room.
        [Fact]
        public void Offer_ReclaimsTheSameCandidateAfterARefusedRemovalWithoutFreeingItsCapacityTwice()
        {
            var arrangement = new FramePoolArrangement("refused-removal");
            arrangement.Run(() =>
            {
                var rules = new FramingRules();
                IFrameSink sink;
                IFrameProtection protection;
                IWindowFrames windows;
                IFramePoolRetirement retirement;
                arrangement.Pool(rules, out sink, out protection, out windows, out retirement);
                //◆ The byte bound alone is binding here, at four forty-byte frames of a ten-frame count, so a
                //◆  capacity freed twice would show as room this bound does not have.
                ActivationSnapshot activation = arrangement.Activation(10, 160L, 400, 100L);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(activation, arrangement.Cut()).Standing);
                for (long sequence = 1L; sequence <= 4L; sequence++)
                    Assert.Equal(SinkAnswer.Accepted,
                        sink.Offer(arrangement.Frame(sequence, sequence, sequence * 1000L, 40)));
                Assert.Equal(4, arrangement.FrameFileCount());
                //◆ A real reference to the oldest frame, borrowed while an extent stood and kept by the caller
                //◆  after that extent ends. This is the only way a later caller could name a frame the pool has
                //◆  since chosen for removal, and it is a reference this unit actually issued.
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("adm-0"), arrangement.Protection(1000L, 500L))
                        .Standing);
                WindowFrames borrowed = windows.Select(arrangement.Window(1000L, 1500L), 4L,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(new long[] { 1L }, Sequences(borrowed.Frames));
                FrameReference oldestBorrowed = borrowed.Frames[0];
                Assert.Equal(ProtectionStanding.Released,
                    protection.EndProtection(arrangement.Command("adm-0"), ProtectionStanding.Released)
                        .Standing);
                //◇ An ordinary reader that does not share delete makes the real removal of the oldest
                //◇ candidate fail at the operating system: no fake port and no injected fault.
                using (FileStream held = new FileStream(arrangement.FramePath(1L), FileMode.Open,
                    FileAccess.Read, FileShare.Read))
                {
                    //◆ A refused removal invents no capacity, so this offer is refused too, nothing is
                    //◆  deleted, and that candidate is no longer supplied, because a refused removal cannot
                    //◆  be told apart from a partial one.
                    Assert.Equal(SinkAnswer.Unavailable, sink.Offer(arrangement.Frame(5L, 5L, 5000L, 40)));
                    Assert.True(File.Exists(arrangement.FramePath(1L)));
                    Assert.False(File.Exists(arrangement.FramePath(5L)));
                    Assert.Equal(4, arrangement.FrameFileCount());
                    //◆ Protecting that candidate's own sample point afterwards cannot resurrect it: its
                    //◆  removal is already owed, so the extent is covered and established, and the answer is
                    //◆  an explicit whole-extent gap rather than a frame that may no longer exist.
                    Assert.Equal(ProtectionStanding.Protected,
                        protection.Protect(arrangement.Command("adm-late"),
                            arrangement.Protection(1000L, 500L)).Standing);
                    WindowFrames withoutCandidate = windows.Select(arrangement.Window(1000L, 1500L), 4L,
                        arrangement.Cut(), CancellationToken.None);
                    Assert.Equal(ProtectionStanding.Selected, withoutCandidate.Standing);
                    Assert.True(withoutCandidate.Frames.IsEmpty);
                    Assert.Equal(1, withoutCandidate.Missing.Length);
                    Assert.Equal(1000L, withoutCandidate.Missing[0].From.ReceiptTick);
                    Assert.Equal(1500L, withoutCandidate.Missing[0].To.ReceiptTick);
                    //◆ That frame's bytes are provably still on disk here, so the gap may say only that it
                    //◆  could not be borrowed; claiming it was never admitted or that its bytes are absent
                    //◆  would be a false fact in the consumer's own diagnosis.
                    Assert.Contains("could not be borrowed", withoutCandidate.Missing[0].Reason);
                    //◆ The reference this unit issued earlier now names a frame whose own removal is owed and
                    //◆  whose file may already be partly gone, so promising it is refused whole: an accepted
                    //◆  promise names only bytes this pool can still produce.
                    ProtectionAnswer stale = protection.MarkPromised(ImmutableArray.Create(oldestBorrowed));
                    Assert.Equal(ProtectionStanding.Refused, stale.Standing);
                    Assert.False(string.IsNullOrEmpty(stale.Reason));
                }
                //◆ With the obstruction gone, a later offer retries that same candidate's own removal and
                //◆  reclaims exactly its capacity: that one file is gone, the new frame is retained, and the
                //◆  retention is still the policy's four frames.
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(5L, 5L, 5000L, 40)));
                Assert.False(File.Exists(arrangement.FramePath(1L)));
                Assert.Equal(new string[] { arrangement.FramePath(2L), arrangement.FramePath(3L),
                    arrangement.FramePath(4L), arrangement.FramePath(5L) }, arrangement.FrameFiles());
                //◆ That capacity was freed once, not twice: with the four retained frames promised the next
                //◆  frame is refused, where a second release of the same charge would have left room for it.
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("adm-2"), arrangement.Protection(2000L, 4000L))
                        .Standing);
                WindowFrames reclaimed = windows.Select(arrangement.Window(2000L, 5000L), 5L,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(new long[] { 2L, 3L, 4L, 5L }, Sequences(reclaimed.Frames));
                Assert.Equal(ProtectionStanding.Protected,
                    protection.MarkPromised(reclaimed.Frames).Standing);
                Assert.Equal(SinkAnswer.OverBound, sink.Offer(arrangement.Frame(6L, 6L, 6000L, 40)));
                Assert.False(File.Exists(arrangement.FramePath(6L)));
                Assert.Equal(4, arrangement.FrameFileCount());
            });
        }

        //◆ A window borrows only what a standing protection covers, declares the uncovered portions, and
        //◆ becomes the stable whole membership once the native custody has actually ended.
        [Fact]
        public void Select_BorrowsOnlyProtectedCoverageThenStabilisesAfterActualRetirement()
        {
            var arrangement = new FramePoolArrangement("coverage");
            arrangement.Run(() =>
            {
                var rules = new FramingRules();
                IFrameSink sink;
                IFrameProtection protection;
                IWindowFrames windows;
                IFramePoolRetirement retirement;
                arrangement.Pool(rules, out sink, out protection, out windows, out retirement);
                //◆ Room for every frame, so nothing below turns on capacity.
                ActivationSnapshot activation = arrangement.Activation(16, 4000L, 400, 100L);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(activation, arrangement.Cut()).Standing);
                for (long sequence = 1L; sequence <= 5L; sequence++)
                    Assert.Equal(SinkAnswer.Accepted,
                        sink.Offer(arrangement.Frame(sequence, sequence, sequence * 1000L, 40)));
                //◆ One extent narrower than the window the caller asks about.
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("adm-1"), arrangement.Protection(2000L, 1000L))
                        .Standing);
                WindowFrames clipped = windows.Select(arrangement.Window(1000L, 5000L), 5L, arrangement.Cut(),
                    CancellationToken.None);
                //◆ Only the covered membership comes back, and the two uncovered portions are declared with
                //◆  their own coordinates: frames outside the extent are retained but unprotected, so they
                //◆  could be reclaimed before any record append and are honestly missing from this window.
                Assert.Equal(ProtectionStanding.Selected, clipped.Standing);
                Assert.Equal(new long[] { 2L, 3L }, Sequences(clipped.Frames));
                Assert.Equal(2, clipped.Missing.Length);
                Assert.Equal(1000L, clipped.Missing[0].From.ReceiptTick);
                Assert.Equal(2000L, clipped.Missing[0].To.ReceiptTick);
                Assert.Equal(3000L, clipped.Missing[1].From.ReceiptTick);
                Assert.Equal(5000L, clipped.Missing[1].To.ReceiptTick);
                Assert.True(File.Exists(arrangement.FramePath(1L)));
                Assert.True(File.Exists(arrangement.FramePath(5L)));
                //◆ Those two extents say what is true of them: the frames there were admitted and are on disk,
                //◆  so a reason claiming nothing was admitted or that the bytes are absent would be false, and
                //◆  this reason reaches a consumer's gap diagnosis.
                Assert.Contains("no borrowable frame", clipped.Missing[0].Reason);
                Assert.Contains("no borrowable frame", clipped.Missing[1].Reason);
                //◆ A window no extent covers establishes nothing at all before retirement.
                WindowFrames uncovered = windows.Select(arrangement.Window(8000L, 9000L), 5L,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(ProtectionStanding.Unresolved, uncovered.Standing);
                Assert.True(uncovered.Frames.IsDefault);
                //◆ Once the native custody has actually ended nothing can be admitted or reclaimed, so the
                //◆  same window answers the stable whole membership and needs no extent and no command.
                CaptureAnswer ended = retirement.Finish(arrangement.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, ended.Standing);
                WindowFrames stable = windows.Select(arrangement.Window(1000L, 5000L), 5L, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(ProtectionStanding.Selected, stable.Standing);
                Assert.Equal(new long[] { 1L, 2L, 3L, 4L, 5L }, Sequences(stable.Frames));
                Assert.True(stable.Missing.IsEmpty);
            });
        }

        //◆ A protection beyond the frozen span or beyond the outstanding-extent bound is refused and takes
        //◆ nothing: every prior hold still protects what it did, and the refused span stays honestly unknown.
        [Fact]
        public void Protect_RefusesBeyondFrozenSpanOrExtentBoundAndKeepsPriorHolds()
        {
            var arrangement = new FramePoolArrangement("protect-bounds");
            arrangement.Run(() =>
            {
                var rules = new FramingRules();
                IFrameSink sink;
                IFrameProtection protection;
                IWindowFrames windows;
                IFramePoolRetirement retirement;
                arrangement.Pool(rules, out sink, out protection, out windows, out retirement);
                //◆ Three outstanding extents at most, which is the only bound these assertions turn on.
                ActivationSnapshot activation = arrangement.Activation(16, 4000L, 400, 100L, 3);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(activation, arrangement.Cut()).Standing);
                for (long sequence = 1L; sequence <= 3L; sequence++)
                    Assert.Equal(SinkAnswer.Accepted,
                        sink.Offer(arrangement.Frame(sequence, sequence, sequence * 1000L, 40)));
                //◆ A span of exactly the frozen lead-in plus active maximum is admitted; this one is far from
                //◆  the sample points below, so it covers none of them.
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("adm-ceiling"),
                        arrangement.Protection(10000000L, arrangement.ProtectionCeilingTicks)).Standing);
                //◆ One tick beyond that frozen span is refused, and it consumes no extent, which the next two
                //◆  admitted protections show.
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
                //◆ The bound is reached, so a further extent is refused with its capacity disclosed.
                ProtectionAnswer beyond = protection.Protect(arrangement.Command("adm-4"),
                    arrangement.Protection(2000L, 500L));
                Assert.Equal(ProtectionStanding.Refused, beyond.Standing);
                Assert.False(string.IsNullOrEmpty(beyond.Reason));
                //◆ Both refusals left every prior hold exactly as it was.
                WindowFrames firstHold = windows.Select(arrangement.Window(1000L, 1500L), 3L,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(new long[] { 1L }, Sequences(firstHold.Frames));
                WindowFrames thirdHold = windows.Select(arrangement.Window(3000L, 3500L), 3L,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(new long[] { 3L }, Sequences(thirdHold.Frames));
                //◆ The span whose protection was refused is unknown, not an empty answer.
                WindowFrames refusedSpan = windows.Select(arrangement.Window(2000L, 2500L), 3L,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(ProtectionStanding.Unresolved, refusedSpan.Standing);
                Assert.True(refusedSpan.Frames.IsDefault);
            });
        }

        //◆ The final loss summary is missing until the native custody has actually ended, then names each
        //◆ observed cause once at its represented sample point, with Empty meaning none was observed.
        [Fact]
        public void ReadLosses_StaysDefaultBeforeRetirementThenNamesEachObservedCauseOnce()
        {
            var arrangement = new FramePoolArrangement("losses");
            arrangement.Run(() =>
            {
                var rules = new FramingRules();
                IFrameSink sink;
                IFrameProtection protection;
                IWindowFrames windows;
                IFramePoolRetirement retirement;
                arrangement.Pool(rules, out sink, out protection, out windows, out retirement);
                //◆ Three forty-byte frames of capacity and a hundred-byte declared bound, so each refusal
                //◆  below has exactly one cause.
                ActivationSnapshot activation = arrangement.Activation(3, 120L, 400, 100L);
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Begin(activation, arrangement.Cut()).Standing);
                Assert.True(retirement.ReadLosses().IsDefault);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(1L, 11L, 1000L, 40)));
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(2L, 22L, 2000L, 40)));
                //◆ A declared length beyond the frozen bound, refused before any room is taken.
                Assert.Equal(SinkAnswer.OverBound, sink.Offer(arrangement.Frame(3L, 33L, 3000L, 200)));
                //◆ Bytes this unit's framing rules reject are a distinct cause from either bound.
                rules.RefuseWith(QualificationRefusal.Malformed);
                Assert.Equal(SinkAnswer.Unavailable, sink.Offer(arrangement.Frame(4L, 44L, 4000L, 40)));
                rules.RefuseWith(QualificationRefusal.None);
                //◇ A directory standing at the exact path the next write opens makes that write fail at the
                //◇ operating system, which is a retention failure and no kind of bound.
                arrangement.BlockFrameWritePath(5L);
                Assert.Equal(SinkAnswer.Unavailable, sink.Offer(arrangement.Frame(5L, 55L, 5000L, 40)));
                //◆ Filling the capacity with accepted promises makes the next frame a capacity refusal, which
                //◆  is a further distinct cause.
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("adm-1"), arrangement.Protection(1000L, 1500L))
                        .Standing);
                WindowFrames firstTwo = windows.Select(arrangement.Window(1000L, 2500L), 2L,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(new long[] { 1L, 2L }, Sequences(firstTwo.Frames));
                Assert.Equal(ProtectionStanding.Protected,
                    protection.MarkPromised(firstTwo.Frames).Standing);
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(6L, 66L, 6000L, 40)));
                Assert.Equal(ProtectionStanding.Protected,
                    protection.Protect(arrangement.Command("adm-2"), arrangement.Protection(6000L, 500L))
                        .Standing);
                WindowFrames sixth = windows.Select(arrangement.Window(6000L, 6500L), 6L, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(new long[] { 6L }, Sequences(sixth.Frames));
                Assert.Equal(ProtectionStanding.Protected,
                    protection.MarkPromised(sixth.Frames).Standing);
                Assert.Equal(SinkAnswer.OverBound, sink.Offer(arrangement.Frame(7L, 77L, 7000L, 40)));
                //◆ Nothing is reported while the custody can still change.
                Assert.True(retirement.ReadLosses().IsDefault);
                Assert.Equal(CaptureStanding.Retired,
                    retirement.Finish(arrangement.Cut(), CancellationToken.None).Standing);
                ImmutableArray<FrameLoss> losses = retirement.ReadLosses();
                //◆ One entry per cause actually observed, in a fixed order, each naming its own single cause
                //◆  with the temporary-storage stage rather than one combined integer.
                Assert.Equal(4, losses.Length);
                Assert.Equal(new FrameLossReason[] { FrameLossReason.Full, FrameLossReason.OverBound,
                    FrameLossReason.FramingRefused, FrameLossReason.WriteFailed }, Reasons(losses));
                Assert.Equal(new long[] { 7000L, 3000L, 4000L, 5000L }, SourceTicks(losses));
                for (int i = 0; i < losses.Length; i++)
                {
                    Assert.Equal(FrameLossStage.TemporaryStorage, losses[i].Stage);
                    Assert.Equal(FrameLossGroup.Ordinary, losses[i].Group);
                    Assert.Equal(1L, losses[i].KnownCount);
                    Assert.True(losses[i].CountComplete);
                    Assert.Equal(1L, losses[i].KnownSourceCount);
                    Assert.True(losses[i].SourceComplete);
                }
                //◆ The refused bytes this pool did not retain are counted, not invented: the oversize frame
                //◆  carried two hundred of them and each other refusal forty.
                Assert.Equal(200L, losses[1].OmittedStageBytes);
                Assert.Equal(40L, losses[2].OmittedStageBytes);
                //◆ The represented sample point and the image's own provenance stay separate facts: the first
                //◆  is this local sampling coordinate with no UTC claimed, the second keeps the image's older
                //◆  tick and its observed bracket.
                FrameLoss framing = losses[2];
                Assert.Equal(arrangement.Domain, framing.FirstSource.ClockDomain);
                Assert.True(framing.FirstSource.SourceKnown);
                Assert.Equal(4000L, framing.FirstSource.SourceTick);
                Assert.Equal(Disposition.Unavailable, framing.FirstSource.UtcDisposition);
                Assert.Equal(44L, framing.FirstReceipt.SourceTick);
                Assert.Equal(4000L, framing.FirstReceipt.ReceiptTick);
                Assert.Equal(Disposition.Observed, framing.FirstReceipt.UtcDisposition);
                //◆ The snapshot is final: asking again answers the same summary.
                ImmutableArray<FrameLoss> again = retirement.ReadLosses();
                Assert.Equal(4, again.Length);
                Assert.Equal(new long[] { 7000L, 3000L, 4000L, 5000L }, SourceTicks(again));
                //◆ A pool that observed no refusal answers a stable Empty, which is not the missing answer of
                //◆  a pool whose custody has not ended.
                IFrameSink quietSink;
                IFrameProtection quietProtection;
                IWindowFrames quietWindows;
                IFramePoolRetirement quietRetirement;
                arrangement.Pool(new FramingRules(), out quietSink, out quietProtection, out quietWindows,
                    out quietRetirement);
                Assert.Equal(ProtectionStanding.Protected,
                    quietProtection.Begin(activation, arrangement.Cut()).Standing);
                Assert.True(quietRetirement.ReadLosses().IsDefault);
                Assert.Equal(CaptureStanding.Retired,
                    quietRetirement.Finish(arrangement.Cut(), CancellationToken.None).Standing);
                Assert.False(quietRetirement.ReadLosses().IsDefault);
                Assert.True(quietRetirement.ReadLosses().IsEmpty);
            });
        }

        //◆ A whole offer, not only its native write, is this pool's own activity: a retirement reported while
        //◆ an admitted offer is still inside the received JPEG port would fix a membership and a summary that
        //◆ offer has not contributed to yet.
        [Fact]
        public void Finish_StaysOwedWhileAnAdmittedOfferActsThenFixesTheFinalSnapshot()
        {
            var arrangement = new FramePoolArrangement("offer-finish");
            arrangement.Run(() =>
            {
                //◇ The interleaving is placed by the received framing port itself, which asks for retirement
                //◇ before returning its answer and before any native write exists. That is a controlled
                //◇ reentrant call at a real port boundary on the offering thread: it is not an operating-system
                //◇ stall and not a parallel-thread race, and it establishes only the ordering asserted here.
                var rules = new FramingRules();
                IFrameSink sink;
                IFrameProtection protection;
                IWindowFrames windows;
                IFramePoolRetirement retirement;
                arrangement.Pool(rules, out sink, out protection, out windows, out retirement);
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
                //◆ The offer was admitted, so the frame it carries is still written and retained even though
                //◆  retirement was requested half way through it.
                Assert.Equal(SinkAnswer.Accepted, sink.Offer(arrangement.Frame(1L, 11L, 1000L, 40)));
                //◆ Asked at that boundary, with this offer's bytes received and no native write yet,
                //◆  retirement is Owed and no summary exists.
                Assert.Equal(1, callsWhenAsked);
                Assert.Equal(CaptureStanding.Owed, askedStanding);
                Assert.Equal(RecordFault.Busy, askedFault);
                Assert.True(lossesStillMissing);
                //◆ Once that offer has returned, the next ask retires, and the frame admitted before the
                //◆  request is part of the membership the snapshot then fixes.
                CaptureAnswer ended = retirement.Finish(arrangement.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, ended.Standing);
                Assert.True(File.Exists(arrangement.FramePath(1L)));
                WindowFrames stable = windows.Select(arrangement.Window(1000L, 2000L), 1L, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(new long[] { 1L }, Sequences(stable.Frames));
                //◆ A closure requested during an admitted offer invents no storage failure: that frame was
                //◆  actually written, so the final summary names no cause at all.
                Assert.True(retirement.ReadLosses().IsEmpty);
                //◆ The fixed snapshot answers the same membership and the same summary when asked again.
                WindowFrames again = windows.Select(arrangement.Window(1000L, 2000L), 1L, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(new long[] { 1L }, Sequences(again.Frames));
                Assert.True(retirement.ReadLosses().IsEmpty);
                //◆ A refusal the framing port answers after that same request must still reach the summary
                //◆  exactly once: neither a retirement nor a fixed summary may be reported while an admitted
                //◆  offer still has its own observed refusal to record.
                var refusingRules = new FramingRules();
                IFrameSink refusedSink;
                IFrameProtection refusedProtection;
                IWindowFrames refusedWindows;
                IFramePoolRetirement refusedRetirement;
                arrangement.Pool(refusingRules, out refusedSink, out refusedProtection, out refusedWindows,
                    out refusedRetirement);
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

        //◆ The causes a loss summary names, as a plain comparable value.
        private static FrameLossReason[] Reasons(ImmutableArray<FrameLoss> losses)
        {
            var reasons = new FrameLossReason[losses.Length];
            for (int i = 0; i < losses.Length; i++) reasons[i] = losses[i].Reasons;
            return reasons;
        }

        //◆ The represented sample point each summary begins at, as a plain comparable value.
        private static long[] SourceTicks(ImmutableArray<FrameLoss> losses)
        {
            var ticks = new long[losses.Length];
            for (int i = 0; i < losses.Length; i++) ticks[i] = losses[i].FirstSource.ReceiptTick;
            return ticks;
        }

        //◆ The admission order of a selection, as a plain comparable value.
        private static long[] Sequences(ImmutableArray<FrameReference> frames)
        {
            var sequences = new long[frames.Length];
            for (int i = 0; i < frames.Length; i++) sequences[i] = frames[i].Sequence;
            return sequences;
        }
    }
}
