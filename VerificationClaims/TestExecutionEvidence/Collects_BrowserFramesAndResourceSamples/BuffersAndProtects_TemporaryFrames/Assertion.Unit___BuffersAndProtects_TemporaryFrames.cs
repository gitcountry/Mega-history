// ◆ ProtectedFrameBuffer over a scripted store on controlled time: sink mapping, represented-sample membership,
//   admission marks, frozen reads, Begin's own reading, fixed loss envelopes, eviction, priority and Finish.
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;
using static Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames.FrameFacts;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    // [Constraint] Expected extents and selections come from FrameOffer.Source's sample convention and
    //   JobWindow.Missing's rules, written as literal ticks relative to Begin's reading (t0), never recomputed by the
    //   subject's helpers.
    public sealed class BuffersAndProtects_TemporaryFramesUnitTest
    {
        private static readonly TimeSpan Span = TimeSpan.FromSeconds(100);
        private readonly UndeliveredTimerClock _clock = new UndeliveredTimerClock();
        private readonly ScriptedTemporaryFrames _store = new ScriptedTemporaryFrames();
        private readonly TemporaryFramePool _pool = new TemporaryFramePool();
        private readonly ProtectedFrameBuffer _buffer;
        private long _t0;

        public BuffersAndProtects_TemporaryFramesUnitTest()
        {
            _buffer = new ProtectedFrameBuffer(_store, _pool, _clock);
        }

        [Fact]
        public void Offer_MapsSessionsAndKeepsSequenceSourceAndBytes_WithIncreasingFrameIdsAcrossSessions()
        {
            Begin();
            var first = new SessionRef(Execution, "session-1", 1);
            var second = new SessionRef(Execution, "session-2", 2);
            FrameOffer a = Offer(1, Source(_t0 + 2 * Second, true, _t0 + 1 * Second), 11, false, first);
            FrameOffer b = Offer(2, Source(_t0 + 3 * Second, false, 0), 12, true, null);
            FrameOffer c = Offer(3, Source(_t0 + 4 * Second, true, _t0 + 4 * Second), 13, false, second);
            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(a));
            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(b));
            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(c));

            FramesRead read = ReadWindow(_t0, _t0 + 10 * Second, 3);

            Assert.Equal(FramesReadStatus.Read, read.Status);
            Assert.Equal(3, read.Frames.Length);
            Assert.True(string.CompareOrdinal(read.Frames[0].FrameId, read.Frames[1].FrameId) < 0 && string.CompareOrdinal(read.Frames[1].FrameId, read.Frames[2].FrameId) < 0);
            Assert.Equal("session-1", read.Frames[0].Session.SessionId);
            Assert.Equal(1, read.Frames[0].Session.Occurrence);
            Assert.Null(read.Frames[1].Session);
            Assert.Equal("session-2", read.Frames[2].Session.SessionId);
            Assert.Equal(2, read.Frames[2].Session.Occurrence);
            Assert.Equal(new long[] { 1, 2, 3 }, read.Frames.Select(f => f.Sequence).ToArray());
            Assert.Equal(new[] { false, true, false }, read.Frames.Select(f => f.Held).ToArray());
            Assert.Same(a.Source, read.Frames[0].Source);
            Assert.Same(b.Source, read.Frames[1].Source);
            Assert.Equal(a.Jpeg.ToArray(), read.Frames[0].Jpeg.ToArray());
            Assert.Equal(16, read.Frames[2].Binding.Length);
            Assert.Equal(64, read.Frames[2].Binding.Sha256.Length);
        }

        [Fact]
        public void Offer_BeforeBeginOrForAnotherExecution_IsAClosedDiscard_ThatChangesNoLossOrStanding()
        {
            Assert.Equal(SinkAnswer.Closed, _buffer.Offer(Fresh(1, 5 * Second)));
            Begin();
            Assert.Equal(SinkAnswer.Closed, _buffer.Offer(Offer(1, Source(_t0 + 1 * Second, true, _t0 + 1 * Second), 1, false, null, "exec-other")));

            Assert.Empty(_store.Calls);
            Assert.True(_buffer.Losses().IsEmpty);
            FrameProtection protection = Open(1, _t0);
            Narrow(protection, _t0, _t0 + 10 * Second, 1);
            Assert.Equal(FramesReadStatus.Pending, _buffer.Read(protection, Cut(), CancellationToken.None).Status);

            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(1, _t0 + 2 * Second)));
            Assert.Equal(FramesReadStatus.Read, _buffer.Read(protection, Cut(), CancellationToken.None).Status);
        }

        // [Constraint] the window is t0+10s..t0+20s; each frame's image provenance differs from its sample point.
        [Fact]
        public void Read_Membership_UsesTheRepresentedSamplePoint_NotTheImageSourceTime()
        {
            Begin();
            FrameOffer heldOld = Offer(1, Source(_t0 + 12 * Second, true, _t0 + 2 * Second), 1, true);
            FrameOffer freshOlder = Offer(2, Source(_t0 + 15 * Second, true, _t0 + 8 * Second), 2);
            FrameOffer sampledAfter = Offer(3, Source(_t0 + 25 * Second, true, _t0 + 14 * Second), 3);
            FrameOffer unknownImage = Offer(4, Source(_t0 + 18 * Second, false, 0), 4);
            FrameProtection protection = Open(1, _t0);
            foreach (FrameOffer offer in new[] { heldOld, freshOlder, sampledAfter, unknownImage }) Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(offer));
            Narrow(protection, _t0 + 10 * Second, _t0 + 20 * Second, 4);

            FramesRead read = _buffer.Read(protection, Cut(), CancellationToken.None);

            Assert.Equal(FramesReadStatus.Read, read.Status);
            Assert.Equal(new long[] { 1, 2, 4 }, read.Frames.Select(f => f.Sequence).ToArray());
            Assert.Same(heldOld.Source, read.Frames[0].Source);
            Assert.Equal(_t0 + 2 * Second, read.Frames[0].Source.SourceTick);
            Assert.True(read.Frames[0].Held);
            Assert.False(read.Frames[2].Source.SourceKnown);
            Assert.Empty(read.Missing);
        }

        [Fact]
        public void Read_ExcludesASequenceAboveTheMark_EvenWithAnOlderSourceAndSample()
        {
            Begin();
            FrameProtection protection = Open(1, _t0);
            _buffer.Offer(Fresh(1, _t0 + 14 * Second));
            _buffer.Offer(Fresh(2, _t0 + 15 * Second));
            _buffer.Offer(Offer(3, Source(_t0 + 12 * Second, true, _t0 + 1 * Second), 3, true));
            Narrow(protection, _t0 + 10 * Second, _t0 + 20 * Second, 2);

            FramesRead read = _buffer.Read(protection, Cut(), CancellationToken.None);

            Assert.Equal(new long[] { 1, 2 }, read.Frames.Select(f => f.Sequence).ToArray());
        }

        [Fact]
        public void Read_IsPendingUntilTheMarkIsProcessed_ThenItsMembershipAndMissingAreFrozenForRetries()
        {
            Begin();
            FrameProtection protection = Open(1, _t0);
            _buffer.Offer(Fresh(1, _t0 + 11 * Second));
            _buffer.Offer(Fresh(2, _t0 + 12 * Second));
            Narrow(protection, _t0 + 10 * Second, _t0 + 20 * Second, 3);
            Assert.Equal(FramesReadStatus.Pending, _buffer.Read(protection, Cut(), CancellationToken.None).Status);

            _store.WriteAnswers(FrameIdentity.FrameId(3), TemporaryStatus.Failed);
            Assert.Equal(SinkAnswer.Unavailable, _buffer.Offer(Fresh(3, _t0 + 13 * Second)));
            FramesRead first = _buffer.Read(protection, Cut(), CancellationToken.None);
            Assert.Equal(FramesReadStatus.PartiallyMissing, first.Status);

            _buffer.Offer(Fresh(4, _t0 + 14 * Second));
            _store.WriteAnswers(FrameIdentity.FrameId(5), TemporaryStatus.Failed);
            _buffer.Offer(Offer(5, Source(_t0 + 2 * Second, false, 0, ""), 5));
            FramesRead retry = _buffer.Read(protection, Cut(), CancellationToken.None);

            Assert.Equal(first.Status, retry.Status);
            Assert.Equal(first.Frames.Select(f => f.FrameId).ToArray(), retry.Frames.Select(f => f.FrameId).ToArray());
            Assert.Equal(new long[] { 1, 2 }, retry.Frames.Select(f => f.Sequence).ToArray());
            Assert.Single(retry.Missing);
            Assert.Same(first.Missing[0], retry.Missing[0]);
            Assert.True(retry.Missing[0].From.SourceKnown);
            Assert.Equal(_t0 + 13 * Second, retry.Missing[0].From.SourceTick);
        }

        [Fact]
        public void ReadStill_SelectsTheNearestBeforeBySamplePoint_AHeldFrameIsValid_AndAboveMarkIsExcluded()
        {
            Begin();
            FrameProtection protection = Open(1, _t0);
            _buffer.Offer(Fresh(1, _t0 + 5 * Second));
            _buffer.Offer(Offer(2, Source(_t0 + 9 * Second, true, _t0 + 1 * Second), 2, true));
            _buffer.Offer(Fresh(3, _t0 + 11 * Second));
            _buffer.Offer(Offer(4, Source(_t0 + 9 * Second + 5000000, true, _t0 + 9 * Second + 5000000), 4));

            FramesRead still = _buffer.ReadStill(protection, Point(_t0 + 10 * Second), 3, Cut(), CancellationToken.None);

            Assert.Equal(FramesReadStatus.Read, still.Status);
            Assert.Equal(2, Assert.Single(still.Frames).Sequence);
            Assert.True(still.Frames[0].Held);
            Assert.Empty(still.Missing);
        }

        [Fact]
        public void ReadStill_IsPendingBeforeTheMark_ThenEstablishedEmpty_WhenNoFrameIsAtOrBefore()
        {
            Begin();
            FrameProtection protection = Open(1, _t0);
            _buffer.Offer(Fresh(1, _t0 + 11 * Second));
            Assert.Equal(FramesReadStatus.Pending, _buffer.ReadStill(protection, Point(_t0 + 10 * Second), 2, Cut(), CancellationToken.None).Status);
            _buffer.Offer(Fresh(2, _t0 + 12 * Second));

            FramesRead still = _buffer.ReadStill(protection, Point(_t0 + 10 * Second), 2, Cut(), CancellationToken.None);

            Assert.Equal(FramesReadStatus.Read, still.Status);
            Assert.Empty(still.Frames);
        }

        // [Constraint] Begin precedes the window; the first frame arrives 5 s after Begin, inside the window. Treating
        //   the first sample as the start would invent t0+1s..t0+5s.
        [Fact]
        public void Read_DelayedFirstFrame_HasNoHeadGap_WhenBeginPrecedesTheWindow()
        {
            Begin();
            FrameProtection protection = Open(1, _t0);
            _clock.Advance(TimeSpan.FromSeconds(5));
            _buffer.Offer(Fresh(1, _t0 + 5 * Second));
            _buffer.Offer(Fresh(2, _t0 + 6 * Second));
            Narrow(protection, _t0 + 1 * Second, _t0 + 10 * Second, 2);

            FramesRead read = _buffer.Read(protection, Cut(), CancellationToken.None);

            Assert.Equal(FramesReadStatus.Read, read.Status);
            Assert.Equal(2, read.Frames.Length);
            Assert.Empty(read.Missing);
        }

        [Fact]
        public void Read_WindowFromBeforeBegin_DisclosesFromThroughBeginsOwnReading_NotTheFirstSample()
        {
            Begin();
            FrameProtection protection = Open(1, _t0 - 3 * Second);
            _clock.Advance(TimeSpan.FromSeconds(2));
            _buffer.Offer(Fresh(1, _t0 + 2 * Second));
            Narrow(protection, _t0 - 3 * Second, _t0 + 4 * Second, 1);

            FramesRead read = _buffer.Read(protection, Cut(), CancellationToken.None);

            Assert.Equal(FramesReadStatus.PartiallyMissing, read.Status);
            FrameWindow head = Assert.Single(read.Missing);
            Assert.Equal("window-1", head.WindowId);
            Assert.False(head.Clamped);
            Assert.Equal(_t0 - 3 * Second, head.From.SourceTick);
            Assert.True(head.To.SourceKnown);
            Assert.Equal(Domain, head.To.ClockDomain);
            Assert.Equal(_t0, head.To.SourceTick);
        }

        [Fact]
        public void Read_HeldAndUnknownImageSourceFrames_EstablishBeginsDomain()
        {
            Begin();
            FrameProtection protection = Open(1, _t0 - 4 * Second);
            _buffer.Offer(Offer(1, Source(_t0 + 1 * Second, false, 0), 1, true));
            _buffer.Offer(Offer(2, Source(_t0 + 2 * Second, false, 0), 2));
            Narrow(protection, _t0 - 4 * Second, _t0 + 3 * Second, 2);

            FramesRead read = _buffer.Read(protection, Cut(), CancellationToken.None);

            FrameWindow head = Assert.Single(read.Missing);
            Assert.True(head.To.SourceKnown);
            Assert.Equal(_t0, head.To.SourceTick);
            Assert.Equal(2, read.Frames.Length);
        }

        [Fact]
        public void Read_ContradictoryOfferDomains_DiscloseAnUnestablishedBeginRelation()
        {
            Begin();
            FrameProtection protection = Open(1, _t0 - 4 * Second);
            _buffer.Offer(Fresh(1, _t0 + 1 * Second));
            _buffer.Offer(Fresh(2, _t0 + 2 * Second, 0, OtherDomain));
            Narrow(protection, _t0 - 4 * Second, _t0 + 3 * Second, 2);

            FramesRead read = _buffer.Read(protection, Cut(), CancellationToken.None);

            Assert.Equal(1, Assert.Single(read.Frames).Sequence);
            FrameWindow head = Assert.Single(read.Missing);
            Assert.True(head.From.SourceKnown);
            Assert.Equal(_t0 - 4 * Second, head.From.SourceTick);
            Assert.False(head.To.SourceKnown);
            Assert.Equal("", head.To.ClockDomain);
            Assert.Equal(_t0, head.To.ReceiptTick);
            Assert.Equal(FramesReadStatus.Unavailable, _buffer.ReadStill(protection, Point(_t0 + 3 * Second), 2, Cut(), CancellationToken.None).Status);
        }

        [Fact]
        public void Read_NoRetainedMember_IsExactlyTheDecidedWindow()
        {
            Begin();
            FrameProtection protection = Open(1, _t0);
            _buffer.Offer(Fresh(1, _t0 + 30 * Second));
            FrameWindow window = Window("window-1", _t0 + 10 * Second, _t0 + 20 * Second);
            Assert.Equal(ProtectionStatus.Windowed, _buffer.NarrowToWindow(protection, window, 1).Status);

            FramesRead read = _buffer.Read(protection, Cut(), CancellationToken.None);

            Assert.Equal(FramesReadStatus.PartiallyMissing, read.Status);
            Assert.Empty(read.Frames);
            FrameWindow all = Assert.Single(read.Missing);
            Assert.Equal("window-1", all.WindowId);
            Assert.Same(window.From, all.From);
            Assert.Same(window.To, all.To);
            Assert.False(all.Clamped);
        }

        [Fact]
        public void Read_AFailedMemberWriteInsideTheWindow_IsAKnownStorageExtentAtItsSamplePoint()
        {
            Begin();
            FrameProtection protection = Open(1, _t0);
            _buffer.Offer(Fresh(1, _t0 + 12 * Second));
            _store.WriteAnswers(FrameIdentity.FrameId(2), TemporaryStatus.Failed);
            Assert.Equal(SinkAnswer.Unavailable, _buffer.Offer(Offer(2, Source(_t0 + 14 * Second, true, _t0 + 3 * Second), 2)));
            _buffer.Offer(Fresh(3, _t0 + 16 * Second));
            Narrow(protection, _t0 + 10 * Second, _t0 + 20 * Second, 3);

            FramesRead read = _buffer.Read(protection, Cut(), CancellationToken.None);

            Assert.Equal(new long[] { 1, 3 }, read.Frames.Select(f => f.Sequence).ToArray());
            FrameWindow lost = Assert.Single(read.Missing);
            Assert.True(lost.From.SourceKnown && lost.To.SourceKnown);
            Assert.Equal(_t0 + 14 * Second, lost.From.SourceTick);
            Assert.Equal(_t0 + 14 * Second, lost.To.SourceTick);
            FrameLoss summary = Assert.Single(_buffer.Losses());
            Assert.Equal(FrameLossStage.TemporaryStorage, summary.Stage);
            Assert.Equal(FrameLossGroup.Ordinary, summary.Group);
            Assert.Equal(FrameLossReason.WriteFailed, summary.Reasons);
            Assert.Equal(1, summary.KnownCount);
            Assert.True(summary.SourceComplete);
            Assert.Equal(_t0 + 14 * Second, summary.FirstSource.SourceTick);
        }

        [Fact]
        public void Read_ALossWhollyBeforeTheWindow_IsIrrelevant()
        {
            Begin();
            _store.WriteAnswers(FrameIdentity.FrameId(1), TemporaryStatus.Failed);
            _buffer.Offer(Fresh(1, _t0 + 2 * Second));
            FrameProtection protection = Open(1, _t0);
            _buffer.Offer(Fresh(2, _t0 + 12 * Second));
            Narrow(protection, _t0 + 10 * Second, _t0 + 20 * Second, 2);

            FramesRead read = _buffer.Read(protection, Cut(), CancellationToken.None);

            Assert.Equal(FramesReadStatus.Read, read.Status);
            Assert.Empty(read.Missing);
            Assert.Single(_buffer.Losses());
        }

        [Fact]
        public void Read_ACrossingLossEnvelope_IsUnestablished_WithReceiptBracketEnds()
        {
            Begin();
            _store.WriteAnswers(FrameIdentity.FrameId(1), TemporaryStatus.Failed);
            _buffer.Offer(Fresh(1, _t0 + 5 * Second));
            FrameProtection protection = Open(1, _t0);
            _clock.Advance(TimeSpan.FromSeconds(10));
            _buffer.Offer(Fresh(2, _t0 + 11 * Second));
            _store.WriteAnswers(FrameIdentity.FrameId(3), TemporaryStatus.Failed);
            _clock.Advance(TimeSpan.FromSeconds(5));
            _buffer.Offer(Fresh(3, _t0 + 15 * Second));
            Narrow(protection, _t0 + 10 * Second, _t0 + 20 * Second, 3);

            FramesRead read = _buffer.Read(protection, Cut(), CancellationToken.None);

            FrameWindow lost = Assert.Single(read.Missing);
            Assert.False(lost.From.SourceKnown);
            Assert.False(lost.To.SourceKnown);
            Assert.Equal(_t0, lost.From.ReceiptTick);
            Assert.Equal(_t0 + 15 * Second, lost.To.ReceiptTick);
        }

        // [Constraint] the loss was folded while the protection was Open, after the boundary's mark was read, so it
        //   may not be a member: never a known extent.
        [Fact]
        public void Read_ALossAboveTheMarkFoldedWhileOpen_IsUnestablished()
        {
            Begin();
            FrameProtection protection = Open(1, _t0);
            _buffer.Offer(Fresh(1, _t0 + 11 * Second));
            _buffer.Offer(Fresh(2, _t0 + 12 * Second));
            _store.WriteAnswers(FrameIdentity.FrameId(3), TemporaryStatus.Failed);
            _buffer.Offer(Fresh(3, _t0 + 13 * Second));
            Narrow(protection, _t0 + 10 * Second, _t0 + 20 * Second, 2);

            FramesRead read = _buffer.Read(protection, Cut(), CancellationToken.None);

            Assert.Equal(new long[] { 1, 2 }, read.Frames.Select(f => f.Sequence).ToArray());
            FrameWindow lost = Assert.Single(read.Missing);
            Assert.False(lost.From.SourceKnown);
            Assert.False(lost.To.SourceKnown);
        }

        // [Constraint] one window with every absence source: From before Begin, a member evicted before Protect and a
        //   member never stored. JobWindow.Missing's order is (1) not yet begun, (2) evicted, (3) never stored.
        [Fact]
        public void Read_EveryAbsenceSource_IsOneExtentEach_InJobWindowMissingOrder()
        {
            Begin(Terms(1000000, 2));
            _buffer.Offer(Fresh(1, _t0 + 1 * Second));
            _buffer.Offer(Fresh(2, _t0 + 2 * Second));
            _buffer.Offer(Fresh(3, _t0 + 3 * Second));
            FrameProtection protection = Open(1, _t0 - 5 * Second);
            Assert.Equal(SinkAnswer.OverBound, _buffer.Offer(Fresh(4, _t0 + 4 * Second)));
            Narrow(protection, _t0 - 5 * Second, _t0 + 10 * Second, 4);

            FramesRead read = _buffer.Read(protection, Cut(), CancellationToken.None);

            Assert.Equal(new long[] { 2, 3 }, read.Frames.Select(f => f.Sequence).ToArray());
            Assert.Equal(3, read.Missing.Length);
            Assert.Equal(new[] { _t0 - 5 * Second, _t0 + 1 * Second, _t0 + 4 * Second }, read.Missing.Select(m => m.From.SourceTick).ToArray());
            Assert.Equal(new[] { _t0, _t0 + 1 * Second, _t0 + 4 * Second }, read.Missing.Select(m => m.To.SourceTick).ToArray());
            Assert.True(read.Missing.All(m => m.From.SourceKnown && m.To.SourceKnown && m.WindowId == "window-1" && !m.Clamped));
        }

        // [Constraint] a sample point observed Before Begin's own reading contradicts the one-clock mapping.
        [Fact]
        public void Read_ASampleBeforeBeginsReading_LeavesTheBeginRelationUnestablished()
        {
            Begin();
            FrameProtection protection = Open(1, _t0 - 6 * Second);
            _buffer.Offer(Fresh(1, _t0 - 2 * Second));
            _buffer.Offer(Fresh(2, _t0 + 1 * Second));
            Narrow(protection, _t0 - 6 * Second, _t0 + 3 * Second, 2);

            FramesRead read = _buffer.Read(protection, Cut(), CancellationToken.None);

            Assert.Equal(2, read.Frames.Length);
            FrameWindow head = Assert.Single(read.Missing);
            Assert.False(head.To.SourceKnown);
            Assert.Equal(_t0, head.To.ReceiptTick);
        }

        [Fact]
        public void Losses_IsOneFixedSummary_HoweverManyFramesAreLost()
        {
            Begin();
            _store.AllWrites = TemporaryStatus.Failed;
            for (int i = 1; i <= 50; i++) Assert.Equal(SinkAnswer.Unavailable, _buffer.Offer(Fresh(i, _t0 + i * Second)));

            FrameLoss summary = Assert.Single(_buffer.Losses());

            Assert.Equal(50, summary.KnownCount);
            Assert.Equal(50, summary.Reports);
            Assert.True(summary.CountComplete);
            Assert.Equal(_t0 + 1 * Second, summary.FirstSource.SourceTick);
            Assert.Equal(_t0 + 50 * Second, summary.LastSource.SourceTick);
        }

        [Fact]
        public void Offer_EvictsTheOldestUnprotectedFrameInRingOrder()
        {
            Begin(Terms(1000000, 2));
            _buffer.Offer(Fresh(1, _t0 + 1 * Second));
            _buffer.Offer(Fresh(2, _t0 + 2 * Second));

            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(3, _t0 + 3 * Second)));

            Assert.Equal(1, _store.Count("Delete"));
            Assert.Contains("Delete " + FrameIdentity.FrameId(1), _store.Calls);
            Assert.False(_store.Holds(FrameIdentity.FrameId(1)));
            BufferOccupancy occupancy = _buffer.Occupancy();
            Assert.Equal(2, occupancy.Frames);
            Assert.Equal(32, occupancy.Bytes);
            Assert.Equal(32, occupancy.ReservedBytes);
        }

        [Fact]
        public void Offer_WhenOnlyProtectedFramesHoldTheSpace_IsAnOverBoundLoss_AndDeletesNothing()
        {
            Begin(Terms(32, 10));
            FrameProtection protection = Open(1, _t0);
            _buffer.Offer(Fresh(1, _t0 + 1 * Second));
            _buffer.Offer(Fresh(2, _t0 + 2 * Second));

            Assert.Equal(SinkAnswer.OverBound, _buffer.Offer(Offer(3, Source(_t0 + 3 * Second, true, _t0 - 50 * Second), 3, true)));

            Assert.Equal(0, _store.Count("Delete"));
            Assert.True(_store.Holds(FrameIdentity.FrameId(1)) && _store.Holds(FrameIdentity.FrameId(2)));
            Assert.Equal(FrameLossReason.OverBound, Assert.Single(_buffer.Losses()).Reasons);
            Narrow(protection, _t0, _t0 + 10 * Second, 3);
            FramesRead read = _buffer.Read(protection, Cut(), CancellationToken.None);
            Assert.Equal(2, read.Frames.Length);
            Assert.Equal(_t0 + 3 * Second, Assert.Single(read.Missing).From.SourceTick);
        }

        [Fact]
        public void Read_FramesEvictedBeforeTheProtectionBegan_AreDisclosedAsTheirKnownEnvelope()
        {
            Begin(Terms(1000000, 2));
            _buffer.Offer(Fresh(1, _t0 + 11 * Second));
            _buffer.Offer(Fresh(2, _t0 + 12 * Second));
            _buffer.Offer(Fresh(3, _t0 + 13 * Second));
            _buffer.Offer(Fresh(4, _t0 + 14 * Second));
            FrameProtection protection = Open(1, _t0 + 10 * Second);
            Narrow(protection, _t0 + 10 * Second, _t0 + 20 * Second, 4);

            FramesRead read = _buffer.Read(protection, Cut(), CancellationToken.None);

            Assert.Equal(new long[] { 3, 4 }, read.Frames.Select(f => f.Sequence).ToArray());
            FrameWindow evicted = Assert.Single(read.Missing);
            Assert.True(evicted.From.SourceKnown && evicted.To.SourceKnown);
            Assert.Equal(_t0 + 11 * Second, evicted.From.SourceTick);
            Assert.Equal(_t0 + 12 * Second, evicted.To.SourceTick);
        }

        [Fact]
        public void Offer_NeverEvictsAFrameWhileAReadOfItIsInProgress()
        {
            Begin(Terms(1000000, 2));
            FrameProtection protection = Open(1, _t0 + 50 * Second);
            _buffer.Offer(Fresh(1, _t0 + 1 * Second));
            _buffer.Offer(Fresh(2, _t0 + 2 * Second));
            _store.HoldRead(FrameIdentity.FrameId(2));
            Task<FramesRead> still = Task.Factory.StartNew(() => _buffer.ReadStill(protection, Point(_t0 + 3 * Second), 2, Cut(), CancellationToken.None), TaskCreationOptions.LongRunning);
            try
            {
                Assert.True(_store.WaitHeld(TimeSpan.FromSeconds(10)), "the still read never reached the store");
                Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(3, _t0 + 3 * Second)));
                Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(4, _t0 + 4 * Second)));
                Assert.Contains("Delete " + FrameIdentity.FrameId(1), _store.Calls);
                Assert.Contains("Delete " + FrameIdentity.FrameId(3), _store.Calls);
                Assert.True(_store.Holds(FrameIdentity.FrameId(2)));
                Assert.DoesNotContain("Delete " + FrameIdentity.FrameId(2), _store.Calls);
            }
            finally
            {
                _store.ReleaseRead();
                Assert.True(still.Wait(TimeSpan.FromSeconds(10)), "the held still read did not return");
            }
            Assert.False(_store.ReadHoldTimedOut);
            Assert.Equal(2, Assert.Single(still.Result.Frames).Sequence);
            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(5, _t0 + 5 * Second)));
            Assert.Contains("Delete " + FrameIdentity.FrameId(2), _store.Calls);
        }

        [Fact]
        public void End_ReleasesOnlyFramesNoOtherUnendedProtectionCovers_AndEndsOnce()
        {
            Begin(Terms(1000000, 4));
            FrameProtection early = _buffer.Protect(Request(1, _t0, TimeSpan.FromSeconds(4))).Protection;
            FrameProtection late = _buffer.Protect(Request(2, _t0 + 2 * Second, TimeSpan.FromSeconds(4))).Protection;
            _buffer.Offer(Fresh(1, _t0 + 1 * Second));
            _buffer.Offer(Fresh(2, _t0 + 3 * Second));
            _buffer.Offer(Fresh(3, _t0 + 5 * Second));
            _buffer.Offer(Fresh(4, _t0 + 7 * Second));

            ProtectionEndAnswer ended = _buffer.End(early, ProtectionEnd.Released);

            Assert.True(ended.Ended);
            Assert.Equal(1, ended.DeletionsOwed);
            Assert.False(_buffer.End(early, ProtectionEnd.Released).Ended);
            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(5, _t0 + 9 * Second)));
            Assert.Contains("Delete " + FrameIdentity.FrameId(1), _store.Calls);
            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(6, _t0 + 10 * Second)));
            Assert.Contains("Delete " + FrameIdentity.FrameId(4), _store.Calls);
            Assert.True(_store.Holds(FrameIdentity.FrameId(2)) && _store.Holds(FrameIdentity.FrameId(3)));
            Assert.Equal(1, _buffer.Occupancy().OpenProtections);
        }

        [Fact]
        public void Protect_RequiredDisplacesTheNewestOpenOptional_WhichIsAlreadyEnded()
        {
            Begin(Terms(1000000, 100, 2));
            FrameProtection older = _buffer.Protect(Request(1, _t0, Span, EvidenceRequirement.Optional)).Protection;
            FrameProtection newer = _buffer.Protect(Request(2, _t0, Span, EvidenceRequirement.Optional)).Protection;

            ProtectionAnswer required = _buffer.Protect(Request(3, _t0, Span));

            Assert.Equal(ProtectionStatus.Open, required.Status);
            Assert.Equal(newer.Identity, Assert.Single(required.Displaced).Identity);
            Assert.False(_buffer.End(newer, ProtectionEnd.Abandoned).Ended);
            Assert.Equal(ProtectionStatus.AlreadyEnded, _buffer.NarrowToWindow(newer, Window("w", _t0, _t0 + Second), 0).Status);
            Assert.Equal(ProtectionStatus.Windowed, _buffer.NarrowToWindow(older, Window("w", _t0, _t0 + Second), 0).Status);
            Assert.Equal(2, _buffer.Occupancy().OpenProtections);
            Assert.Empty(_buffer.TakeDisplaced());
            Assert.True(_buffer.End(older, ProtectionEnd.Released).Ended);
            Assert.Equal(ProtectionStatus.Open, _buffer.Protect(Request(4, _t0, Span, EvidenceRequirement.Optional)).Status);
        }

        [Fact]
        public void Protect_OptionalBeyondTheBound_AndRequiredWhereOnlyRequiredHold_AreOverBound()
        {
            Begin(Terms(1000000, 100, 1));
            Assert.Equal(ProtectionStatus.Open, _buffer.Protect(Request(1, _t0, Span)).Status);

            ProtectionAnswer optional = _buffer.Protect(Request(2, _t0, Span, EvidenceRequirement.Optional));
            ProtectionAnswer required = _buffer.Protect(Request(3, _t0, Span));

            Assert.Equal(ProtectionStatus.OverBound, optional.Status);
            Assert.Null(optional.Protection);
            Assert.Equal(ProtectionStatus.OverBound, required.Status);
            Assert.Empty(required.Displaced);
            Assert.Equal(1, _buffer.Occupancy().OpenProtections);
        }

        [Fact]
        public void Protect_AnOptionalProtectionCannotUseTheRequiredReserve()
        {
            Begin(Terms(64, 100, 8, 40));
            FrameProtection required = Open(9, _t0);
            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(1, _t0 + 1 * Second)));
            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(2, _t0 + 2 * Second)));

            Assert.True(_buffer.End(required, ProtectionEnd.Released).Ended);
            Assert.Equal(ProtectionStatus.OverBound, _buffer.Protect(Request(1, _t0, Span, EvidenceRequirement.Optional)).Status);
            Assert.Equal(ProtectionStatus.Open, _buffer.Protect(Request(2, _t0, Span)).Status);
        }

        [Fact]
        public void Protect_TheSameCommandAgain_ReturnsItsExistingProtection()
        {
            Begin();
            FrameProtection first = Open(1, _t0);

            ProtectionAnswer again = _buffer.Protect(Request(1, _t0 + Second, Span));

            Assert.Equal(ProtectionStatus.Open, again.Status);
            Assert.Same(first, again.Protection);
            Assert.Equal(1, _buffer.Occupancy().OpenProtections);
        }

        [Fact]
        public void Finish_IsUnavailableWhileAProtectionIsUnended_ThenRemovesAndClosesTheSink()
        {
            Begin();
            FrameProtection protection = Open(1, _t0);
            _buffer.Offer(Fresh(1, _t0 + 1 * Second));
            Assert.Equal(BufferFinishStatus.Unavailable, _buffer.Finish(Cut(), CancellationToken.None).Status);
            Assert.Equal(0, _store.Count("Remove"));
            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(2, _t0 + 2 * Second)));
            _buffer.End(protection, ProtectionEnd.Transferred);

            BufferFinish finished = _buffer.Finish(Cut(), CancellationToken.None);

            Assert.Equal(BufferFinishStatus.Removed, finished.Status);
            Assert.Equal(1, _store.Count("Remove " + Execution));
            Assert.Equal(SinkAnswer.Closed, _buffer.Offer(Fresh(3, _t0 + 3 * Second)));
            BufferOccupancy occupancy = _buffer.Occupancy();
            Assert.Equal(0, occupancy.Frames);
            Assert.Equal(0, occupancy.ReservedBytes);
            Assert.Equal(BufferFinishStatus.Removed, _buffer.Finish(Cut(), CancellationToken.None).Status);
            Assert.Equal(1, _store.Count("Remove"));
        }

        [Fact]
        public void Finish_ReportsDeferredFailuresAndStillActingCalls()
        {
            Begin();
            _buffer.Offer(Fresh(1, _t0 + 1 * Second));
            _store.Removal = new DirectoryRemoval(DirectoryRemovalStatus.Unfinished, 1, 2);
            BufferFinish acting = _buffer.Finish(Cut(), CancellationToken.None);
            _store.Removal = new DirectoryRemoval(DirectoryRemovalStatus.Incomplete, 3, 0);
            BufferFinish deferred = _buffer.Finish(Cut(), CancellationToken.None);

            Assert.Equal(BufferFinishStatus.Unfinished, acting.Status);
            Assert.Equal(2, acting.StillActing);
            Assert.Equal(BufferFinishStatus.FailedDeferred, deferred.Status);
            Assert.Equal(3, deferred.RemainingFiles);
            Assert.Equal(SinkAnswer.Closed, _buffer.Offer(Fresh(2, _t0 + 2 * Second)));
        }

        [Fact]
        public void Offer_AnUnfinishedWrite_IsALoss_ThatKeepsItsReservationAndIsNeverEvicted()
        {
            Begin(Terms(1000000, 2));
            _store.WriteAnswers(FrameIdentity.FrameId(1), TemporaryStatus.Unfinished);
            Assert.Equal(SinkAnswer.Unavailable, _buffer.Offer(Fresh(1, _t0 + 1 * Second)));
            _buffer.Offer(Fresh(2, _t0 + 2 * Second));

            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(3, _t0 + 3 * Second)));

            Assert.DoesNotContain("Delete " + FrameIdentity.FrameId(1), _store.Calls);
            Assert.Contains("Delete " + FrameIdentity.FrameId(2), _store.Calls);
            BufferOccupancy occupancy = _buffer.Occupancy();
            Assert.Equal(1, occupancy.Frames);
            Assert.Equal(32, occupancy.ReservedBytes);
            Assert.Equal(FrameLossReason.WriteFailed, Assert.Single(_buffer.Losses()).Reasons);
        }

        [Fact]
        public void Offer_AFailedWritesFileIsEvictedFirst_AndReleasedOnlyByAnEstablishedDeletion()
        {
            Begin(Terms(1000000, 2));
            _buffer.Offer(Fresh(1, _t0 + 1 * Second));
            _store.WriteAnswers(FrameIdentity.FrameId(2), TemporaryStatus.Failed);
            _buffer.Offer(Fresh(2, _t0 + 2 * Second));
            _store.DeleteAnswers(FrameIdentity.FrameId(2), TemporaryStatus.Failed);

            Assert.Equal(SinkAnswer.Unavailable, _buffer.Offer(Fresh(3, _t0 + 3 * Second)));
            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(4, _t0 + 4 * Second)));

            Assert.Equal(new[] { "Delete " + FrameIdentity.FrameId(2), "Delete " + FrameIdentity.FrameId(1) }, _store.Calls.Where(c => c.StartsWith("Delete", StringComparison.Ordinal)).ToArray());
            Assert.Equal(32, _buffer.Occupancy().ReservedBytes);
            Assert.Equal(FrameLossReason.WriteFailed, Assert.Single(_buffer.Losses()).Reasons);
        }

        // [Constraint] two stored victims whose deletions would both stall: one offer attempts one deletion only.
        [Fact]
        public void Offer_StopsEvictingAfterItsFirstUnfinishedDeletion_AsAStorageLoss()
        {
            Begin(Terms(1000000, 2));
            _buffer.Offer(Fresh(1, _t0 + 1 * Second));
            _buffer.Offer(Fresh(2, _t0 + 2 * Second));
            _store.DeleteAnswers(FrameIdentity.FrameId(1), TemporaryStatus.Unfinished);
            _store.DeleteAnswers(FrameIdentity.FrameId(2), TemporaryStatus.Unfinished);

            Assert.Equal(SinkAnswer.Unavailable, _buffer.Offer(Fresh(3, _t0 + 3 * Second)));

            Assert.Equal(new[] { "Delete " + FrameIdentity.FrameId(1) }, _store.Calls.Where(c => c.StartsWith("Delete", StringComparison.Ordinal)).ToArray());
            Assert.Equal(0, _store.Count("Write " + FrameIdentity.FrameId(3)));
            Assert.Equal(FrameLossReason.WriteFailed, Assert.Single(_buffer.Losses()).Reasons);
            Assert.Equal(32, _buffer.Occupancy().ReservedBytes);
        }

        [Fact]
        public void Offer_ANeverSubmittedDeletion_LeavesItsVictimDeletable_AndTheArrivalIsAStorageLoss()
        {
            Begin(Terms(1000000, 2));
            _buffer.Offer(Fresh(1, _t0 + 1 * Second));
            _buffer.Offer(Fresh(2, _t0 + 2 * Second));
            _store.DeleteAnswers(FrameIdentity.FrameId(1), TemporaryStatus.NotAdmitted);
            Assert.Equal(SinkAnswer.Unavailable, _buffer.Offer(Fresh(3, _t0 + 3 * Second)));
            _store.DeleteAnswers(FrameIdentity.FrameId(1), TemporaryStatus.Done);

            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(4, _t0 + 4 * Second)));

            Assert.Equal(new[] { "Delete " + FrameIdentity.FrameId(1), "Delete " + FrameIdentity.FrameId(1) }, _store.Calls.Where(c => c.StartsWith("Delete", StringComparison.Ordinal)).ToArray());
            Assert.Equal(2, _buffer.Occupancy().Frames);
        }

        // [Constraint] Expired, Cancelled and NotAdmitted writes were never submitted (the port's promise): the
        //   reservation is released at once and the frame is a WriteFailed loss.
        [Fact]
        public void Offer_ANeverSubmittedWrite_ReleasesItsReservation_AsAWriteFailedLoss()
        {
            Begin(Terms(1000000, 2));
            _store.WriteAnswers(FrameIdentity.FrameId(1), TemporaryStatus.Expired);
            _store.WriteAnswers(FrameIdentity.FrameId(2), TemporaryStatus.Cancelled);
            _store.WriteAnswers(FrameIdentity.FrameId(3), TemporaryStatus.NotAdmitted);

            for (int i = 1; i <= 3; i++) Assert.Equal(SinkAnswer.Unavailable, _buffer.Offer(Fresh(i, _t0 + i * Second)));

            BufferOccupancy occupancy = _buffer.Occupancy();
            Assert.Equal(0, occupancy.ReservedBytes);
            Assert.Equal(0, occupancy.Frames);
            FrameLoss summary = Assert.Single(_buffer.Losses());
            Assert.Equal(FrameLossReason.WriteFailed, summary.Reasons);
            Assert.Equal(3, summary.KnownCount);
            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(4, _t0 + 4 * Second)));
            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(5, _t0 + 5 * Second)));
            Assert.Equal(0, _store.Count("Delete"));
        }

        [Fact]
        public void Offer_WritesAndEvictsUnderTheScopesGrant_WithTheOffersOwnFiveSecondBudgets()
        {
            CaptureScope scope = Scope(Terms(1000000, 1));
            _t0 = _clock.GetTimestamp();
            Assert.Equal(BufferBeginStatus.Begun, _buffer.Begin(scope).Status);

            _buffer.Offer(Fresh(1, _t0 + 1 * Second));
            Assert.Same(scope.Grant, _store.LastGrant);
            Assert.Equal(TimeSpan.FromSeconds(5), _store.LastWriteBound);
            _buffer.Offer(Fresh(2, _t0 + 2 * Second));

            Assert.Same(scope.Grant, _store.LastGrant);
            Assert.Equal(TimeSpan.FromSeconds(5), _store.LastDeleteBound);
            Assert.Equal(TimeSpan.FromSeconds(5), _store.LastWriteBound);
        }

        [Fact]
        public void Read_AnUnfinishedRead_KeepsItsFramePinned_SoItIsNeverEvicted()
        {
            Begin(Terms(1000000, 2));
            FrameProtection protection = Open(1, _t0 + 50 * Second);
            _buffer.Offer(Fresh(1, _t0 + 1 * Second));
            _buffer.Offer(Fresh(2, _t0 + 2 * Second));
            _store.ReadAnswers(FrameIdentity.FrameId(1), TemporaryStatus.Unfinished);

            Assert.Equal(FramesReadStatus.Unavailable, _buffer.ReadStill(protection, Point(_t0 + 1 * Second), 2, Cut(), CancellationToken.None).Status);
            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(3, _t0 + 3 * Second)));
            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(4, _t0 + 4 * Second)));

            Assert.DoesNotContain("Delete " + FrameIdentity.FrameId(1), _store.Calls);
            Assert.Contains("Delete " + FrameIdentity.FrameId(2), _store.Calls);
            Assert.Contains("Delete " + FrameIdentity.FrameId(3), _store.Calls);
        }

        [Fact]
        public void ReadStill_TwoFramesAtOneSamplePoint_SelectsTheGreaterSequence()
        {
            Begin();
            FrameProtection protection = Open(1, _t0);
            _buffer.Offer(Fresh(1, _t0 + 5 * Second));
            _buffer.Offer(Offer(2, Source(_t0 + 5 * Second, true, _t0 + 1 * Second), 2, true));

            FramesRead still = _buffer.ReadStill(protection, Point(_t0 + 6 * Second), 2, Cut(), CancellationToken.None);

            Assert.Equal(2, Assert.Single(still.Frames).Sequence);
        }

        [Fact]
        public void Finish_AWithdrawnOrUnadmittedRemoval_IsUnavailable_AndCanBeRetried()
        {
            Begin();
            _store.Removal = new DirectoryRemoval(DirectoryRemovalStatus.Cancelled, 1, 0);
            Assert.Equal(BufferFinishStatus.Unavailable, _buffer.Finish(Cut(), CancellationToken.None).Status);
            _store.Removal = new DirectoryRemoval(DirectoryRemovalStatus.NotAdmitted, 0, 0);
            Assert.Equal(BufferFinishStatus.Unavailable, _buffer.Finish(Cut(), CancellationToken.None).Status);
            _store.Removal = new DirectoryRemoval(DirectoryRemovalStatus.Removed, 0, 0);

            Assert.Equal(BufferFinishStatus.Removed, _buffer.Finish(Cut(), CancellationToken.None).Status);
            Assert.Equal(3, _store.Count("Remove"));
        }

        // [Constraint] a clock of 1000 timestamps per second at timestamp 5000: Begin's reading is 5 s in persisted
        //   units (ObservedDuration), with a 1 ms precision.
        [Fact]
        public void Begin_ConvertsItsReadingFromTheClocksOwnFrequency()
        {
            var buffer = new ProtectedFrameBuffer(_store, new TemporaryFramePool(), new MillisecondClock(5000));
            Assert.Equal(BufferBeginStatus.Begun, buffer.Begin(Scope()).Status);
            ProtectionAnswer opened = buffer.Protect(Request(1, 1 * Second, Span));
            buffer.Offer(Fresh(1, 6 * Second));
            Assert.Equal(ProtectionStatus.Windowed, buffer.NarrowToWindow(opened.Protection, Window("window-1", 1 * Second, 9 * Second), 1).Status);

            FramesRead read = buffer.Read(opened.Protection, new MonotonicCut(5000, TimeSpan.FromSeconds(30)), CancellationToken.None);

            FrameWindow head = Assert.Single(read.Missing);
            Assert.Equal(5 * Second, head.To.SourceTick);
            Assert.Equal(TimeSpan.FromMilliseconds(1), head.To.Precision);
        }

        [Fact]
        public void Protect_RequiredDisplacesAnOpenOptional_NeverAWindowedOne()
        {
            Begin(Terms(1000000, 100, 2));
            FrameProtection older = _buffer.Protect(Request(1, _t0, Span, EvidenceRequirement.Optional)).Protection;
            FrameProtection windowed = _buffer.Protect(Request(2, _t0, Span, EvidenceRequirement.Optional)).Protection;
            Assert.Equal(ProtectionStatus.Windowed, _buffer.NarrowToWindow(windowed, Window("w", _t0, _t0 + Second), 0).Status);

            ProtectionAnswer required = _buffer.Protect(Request(3, _t0, Span));

            Assert.Equal(ProtectionStatus.Open, required.Status);
            Assert.Equal(older.Identity, Assert.Single(required.Displaced).Identity);
            Assert.Equal(FramesReadStatus.PartiallyMissing, _buffer.Read(windowed, Cut(), CancellationToken.None).Status);
            Assert.True(_buffer.End(windowed, ProtectionEnd.Transferred).Ended);
        }

        // [Constraint] With this bound policy a Required protection is limited only by MaxWindows: its covered bytes
        //   and frames never exceed the store's reservations, which never exceed the same bounds. So displacement is
        //   insufficient exactly when no Open Optional protection exists, the case below.
        [Fact]
        public void Protect_WhenOnlyWindowedOptionalsHoldTheWindows_RequiredIsOverBound_AndNothingEnds()
        {
            Begin(Terms(1000000, 100, 1));
            FrameProtection windowed = _buffer.Protect(Request(1, _t0, Span, EvidenceRequirement.Optional)).Protection;
            Assert.Equal(ProtectionStatus.Windowed, _buffer.NarrowToWindow(windowed, Window("w", _t0, _t0 + Second), 0).Status);

            ProtectionAnswer required = _buffer.Protect(Request(2, _t0, Span));

            Assert.Equal(ProtectionStatus.OverBound, required.Status);
            Assert.Empty(required.Displaced);
            Assert.Equal(1, _buffer.Occupancy().OpenProtections);
            Assert.True(_buffer.End(windowed, ProtectionEnd.Released).Ended);
        }

        [Fact]
        public void Read_AChangedTemporaryFile_IsUnavailable_NeverAFabricatedFrame()
        {
            Begin();
            FrameProtection protection = Open(1, _t0);
            _buffer.Offer(Fresh(1, _t0 + 1 * Second));
            Narrow(protection, _t0, _t0 + 10 * Second, 1);
            _store.Corrupt(FrameIdentity.FrameId(1));

            FramesRead read = _buffer.Read(protection, Cut(), CancellationToken.None);

            Assert.Equal(FramesReadStatus.Unavailable, read.Status);
            Assert.Empty(read.Frames);
        }

        [Fact]
        public void Read_ALapsedCut_IsExpired_AndAnOpenOrEndedProtectionIsUnavailable()
        {
            Begin();
            FrameProtection protection = Open(1, _t0);
            _buffer.Offer(Fresh(1, _t0 + 1 * Second));
            Assert.Equal(FramesReadStatus.Unavailable, _buffer.Read(protection, Cut(), CancellationToken.None).Status);
            Narrow(protection, _t0, _t0 + 10 * Second, 1);

            Assert.Equal(FramesReadStatus.Expired, _buffer.Read(protection, new MonotonicCut(_clock.GetTimestamp(), TimeSpan.Zero), CancellationToken.None).Status);
            _buffer.End(protection, ProtectionEnd.Released);
            Assert.Equal(FramesReadStatus.Unavailable, _buffer.Read(protection, Cut(), CancellationToken.None).Status);
            Assert.Equal(0, _store.Count("Read"));
        }

        [Fact]
        public void Begin_OnceForItsExecution_ThenExistingOrOtherExecution()
        {
            Assert.Equal(BufferBeginStatus.Unavailable, _buffer.Begin(new CaptureScope(Binding(), Terms(), Grant("exec-other"))).Status);
            Assert.Equal(BufferBeginStatus.Begun, _buffer.Begin(Scope()).Status);
            Assert.Equal(BufferBeginStatus.Existing, _buffer.Begin(Scope()).Status);
            Assert.Equal(BufferBeginStatus.OtherExecution, _buffer.Begin(Scope(null, "exec-other")).Status);
            var unbegun = new ProtectedFrameBuffer(new ScriptedTemporaryFrames(), new TemporaryFramePool(), _clock);
            Assert.Equal(BufferFinishStatus.Removed, unbegun.Finish(Cut(), CancellationToken.None).Status);
            Assert.Equal(BufferBeginStatus.Unavailable, unbegun.Begin(Scope()).Status);
            Assert.Equal(SinkAnswer.Closed, unbegun.Offer(Fresh(1, _t0 + Second)));
        }

        private void Begin(CaptureTerms terms = null)
        {
            _t0 = _clock.GetTimestamp();
            Assert.Equal(BufferBeginStatus.Begun, _buffer.Begin(Scope(terms)).Status);
        }

        private FrameProtection Open(long command, long fromTick)
        {
            ProtectionAnswer answer = _buffer.Protect(Request(command, fromTick, Span));
            Assert.Equal(ProtectionStatus.Open, answer.Status);
            return answer.Protection;
        }

        private void Narrow(FrameProtection protection, long fromTick, long toTick, long mark)
        {
            Assert.Equal(ProtectionStatus.Windowed, _buffer.NarrowToWindow(protection, Window("window-1", fromTick, toTick), mark).Status);
        }

        private FramesRead ReadWindow(long fromTick, long toTick, long mark)
        {
            FrameProtection protection = Open(99, fromTick);
            Narrow(protection, fromTick, toTick, mark);
            return _buffer.Read(protection, Cut(), CancellationToken.None);
        }

        private MonotonicCut Cut()
        {
            return new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30));
        }
    }
}
