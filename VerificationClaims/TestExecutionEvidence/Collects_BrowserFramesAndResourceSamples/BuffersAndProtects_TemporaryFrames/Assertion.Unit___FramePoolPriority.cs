// ◆ ProtectedFrameBuffer's pool at actual arrivals over a scripted store: reserve priority, arrival displacement and
//   its hand-back, the per-window frame bound, subset narrowing and progress driven by physical completion.
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;
using static Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames.FrameFacts;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    // [Constraint] Every frame is 16 bytes, so pool bounds below are written as frame counts times 16. Physical returns
    //   are reported to the buffer's own FrameReservations the way the store's worker reports them.
    public sealed class FramePoolPriorityUnitTest
    {
        private static readonly TimeSpan Span = TimeSpan.FromSeconds(100);
        private readonly UndeliveredTimerClock _clock = new UndeliveredTimerClock();
        private readonly ScriptedTemporaryFrames _store = new ScriptedTemporaryFrames();
        private readonly FrameReservations _ledger = new FrameReservations();
        private readonly ProtectedFrameBuffer _buffer;
        private long _t0;

        public FramePoolPriorityUnitTest()
        {
            _buffer = new ProtectedFrameBuffer(_store, _ledger, _clock);
        }

        [Fact]
        public void Arrival_OnlyCoveredByAnOptionalProtection_CannotSpendTheRequiredReserve()
        {
            Begin(Terms(64, 100, 8, 32));
            Protect(1, _t0, EvidenceRequirement.Optional);
            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(1, _t0 + 1 * Second)));
            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(2, _t0 + 2 * Second)));

            Assert.Equal(SinkAnswer.OverBound, _buffer.Offer(Fresh(3, _t0 + 3 * Second)));

            Protect(2, _t0 + 10 * Second, EvidenceRequirement.Required);
            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(4, _t0 + 11 * Second)));
            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(5, _t0 + 12 * Second)));
            Assert.Equal(64, _buffer.Occupancy().ReservedBytes);
            Assert.Equal(0, _store.Count("Delete"));
            Assert.Equal(FrameLossReason.OverBound, Assert.Single(_buffer.Losses()).Reasons);
            Assert.Empty(_buffer.TakeDisplaced());
        }

        [Fact]
        public void Arrival_RequiredWhenReclaimDoesNotSuffice_DisplacesAnOpenOptional_HandedBackOnce()
        {
            Begin(Terms(32));
            FrameProtection optional = Protect(1, _t0, EvidenceRequirement.Optional);
            _buffer.Offer(Fresh(1, _t0 + 1 * Second));
            _buffer.Offer(Fresh(2, _t0 + 2 * Second));
            Protect(2, _t0 + 50 * Second, EvidenceRequirement.Required);

            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(3, _t0 + 60 * Second)));

            Assert.Equal(new[] { "Delete " + FrameIdentity.FrameId(1) }, _store.Calls.Where(c => c.StartsWith("Delete", StringComparison.Ordinal)).ToArray());
            Assert.Equal(optional.Identity, Assert.Single(_buffer.TakeDisplaced()).Identity);
            Assert.Empty(_buffer.TakeDisplaced());
            Assert.False(_buffer.End(optional, ProtectionEnd.Abandoned).Ended);
            Assert.Equal(ProtectionStatus.AlreadyEnded, _buffer.NarrowToWindow(optional, Window("w", _t0, _t0 + Second), 0).Status);
            Assert.Equal(1, _buffer.Occupancy().OpenProtections);
        }

        [Fact]
        public void Arrival_WhenDisplacingEveryOpenOptionalWouldNotSuffice_DisplacesNone()
        {
            Begin(Terms(32));
            Protect(1, _t0, EvidenceRequirement.Required);
            FrameProtection optional = Protect(2, _t0, EvidenceRequirement.Optional);
            _buffer.Offer(Fresh(1, _t0 + 1 * Second));
            _buffer.Offer(Fresh(2, _t0 + 2 * Second));
            Protect(3, _t0 + 50 * Second, EvidenceRequirement.Required);

            Assert.Equal(SinkAnswer.OverBound, _buffer.Offer(Fresh(3, _t0 + 60 * Second)));

            Assert.Empty(_buffer.TakeDisplaced());
            Assert.Equal(3, _buffer.Occupancy().OpenProtections);
            Assert.Equal(0, _store.Count("Delete"));
            Assert.True(_buffer.End(optional, ProtectionEnd.Released).Ended);
        }

        [Fact]
        public void Arrival_NeverDisplacesAWindowedOptional()
        {
            Begin(Terms(32));
            FrameProtection optional = Protect(1, _t0, EvidenceRequirement.Optional);
            _buffer.Offer(Fresh(1, _t0 + 1 * Second));
            _buffer.Offer(Fresh(2, _t0 + 2 * Second));
            Assert.Equal(ProtectionStatus.Windowed, _buffer.NarrowToWindow(optional, Window("w", _t0, _t0 + 10 * Second), 2).Status);
            Protect(2, _t0 + 50 * Second, EvidenceRequirement.Required);

            Assert.Equal(SinkAnswer.OverBound, _buffer.Offer(Fresh(3, _t0 + 60 * Second)));

            Assert.Empty(_buffer.TakeDisplaced());
            Assert.Equal(2, _buffer.Read(optional, Cut(), CancellationToken.None).Frames.Length);
        }

        [Fact]
        public void Arrival_NeverDisplacesAnOptionalWhoseFrameAReadPins()
        {
            Begin(Terms(32));
            FrameProtection optional = Protect(1, _t0, EvidenceRequirement.Optional);
            _buffer.Offer(Fresh(1, _t0 + 1 * Second));
            _buffer.Offer(Fresh(2, _t0 + 2 * Second));
            Protect(2, _t0 + 50 * Second, EvidenceRequirement.Required);
            _store.HoldRead(FrameIdentity.FrameId(1));
            Task<FramesRead> still = Task.Factory.StartNew(() => _buffer.ReadStill(optional, Point(_t0 + 1 * Second), 2, Cut(), CancellationToken.None), TaskCreationOptions.LongRunning);
            try
            {
                Assert.True(_store.WaitHeld(TimeSpan.FromSeconds(10)), "the still read never reached the store");
                Assert.Equal(SinkAnswer.OverBound, _buffer.Offer(Fresh(3, _t0 + 60 * Second)));
                Assert.Empty(_buffer.TakeDisplaced());
            }
            finally
            {
                _store.ReleaseRead();
                Assert.True(still.Wait(TimeSpan.FromSeconds(10)), "the held still read did not return");
            }
            Assert.Equal(1, Assert.Single(still.Result.Frames).Sequence);
            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(4, _t0 + 61 * Second)));
            Assert.Equal(optional.Identity, Assert.Single(_buffer.TakeDisplaced()).Identity);
        }

        [Fact]
        public void TakeDisplaced_AnUntakenDisplacementKeepsItsWindowSlot_UntilTaken()
        {
            Begin(Terms(32, 100, 2));
            Protect(1, _t0, EvidenceRequirement.Optional);
            _buffer.Offer(Fresh(1, _t0 + 1 * Second));
            _buffer.Offer(Fresh(2, _t0 + 2 * Second));
            Protect(2, _t0 + 50 * Second, EvidenceRequirement.Required);
            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(3, _t0 + 60 * Second)));

            Assert.Equal(ProtectionStatus.OverBound, _buffer.Protect(Request(3, _t0 + 200 * Second, Span, EvidenceRequirement.Optional)).Status);
            Assert.Single(_buffer.TakeDisplaced());
            Assert.Equal(ProtectionStatus.Open, _buffer.Protect(Request(3, _t0 + 200 * Second, Span, EvidenceRequirement.Optional)).Status);
        }

        [Fact]
        public void TakeDisplaced_AnUntakenDisplacementAlsoRefusesARequiredProtect_UntilTaken()
        {
            Begin(Terms(32, 100, 2));
            Protect(1, _t0, EvidenceRequirement.Optional);
            _buffer.Offer(Fresh(1, _t0 + 1 * Second));
            _buffer.Offer(Fresh(2, _t0 + 2 * Second));
            Protect(2, _t0 + 50 * Second, EvidenceRequirement.Required);
            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(3, _t0 + 60 * Second)));

            Assert.Equal(ProtectionStatus.OverBound, _buffer.Protect(Request(3, _t0 + 200 * Second, Span, EvidenceRequirement.Required)).Status);
            Assert.Single(_buffer.TakeDisplaced());
            Assert.Equal(ProtectionStatus.Open, _buffer.Protect(Request(3, _t0 + 200 * Second, Span, EvidenceRequirement.Required)).Status);
        }

        // [Constraint] Optional ceiling is 64 - 32 = 32 bytes. A Required protection holding 48 bytes leaves a fully
        //   overlapping Optional nothing new to add, yet its total pledged union exceeds the ceiling.
        [Fact]
        public void Protect_AFullyOverlappingOptional_IsRefusedWhenTheTotalPledgedUnionExceedsTheOptionalCeiling()
        {
            Begin(Terms(64, 100, 8, 32));
            Protect(1, _t0, EvidenceRequirement.Required);
            for (int i = 1; i <= 3; i++) Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(i, _t0 + i * Second)));

            Assert.Equal(ProtectionStatus.OverBound, _buffer.Protect(Request(2, _t0, Span, EvidenceRequirement.Optional)).Status);
        }

        // [Constraint] the healthy neighbor: the Required protection holds exactly the 32-byte ceiling; the fully
        //   overlapping Optional's union counts each shared file once and fits.
        [Fact]
        public void Protect_AFullyOverlappingOptional_OpensAtTheOptionalCeiling_CountingSharedFilesOnce()
        {
            Begin(Terms(64, 100, 8, 32));
            Protect(1, _t0, EvidenceRequirement.Required);
            for (int i = 1; i <= 2; i++) Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(i, _t0 + i * Second)));

            Assert.Equal(ProtectionStatus.Open, _buffer.Protect(Request(2, _t0, Span, EvidenceRequirement.Optional)).Status);
            Assert.Equal(32, _buffer.Occupancy().ReservedBytes);
        }

        // [Constraint] 48 Required-covered bytes and one 16-byte uncovered rolling frame fill the 64-byte pool; a
        //   32-byte Required arrival cannot fit even after every permitted eviction, so nothing is deleted.
        [Fact]
        public void Arrival_ThatNoPermittedReclaimCanAdmit_IsOverBound_AndDeletesNoRollingFrame()
        {
            Begin(Terms(64));
            FrameProtection protection = Protect(1, _t0, EvidenceRequirement.Required);
            for (int i = 1; i <= 3; i++) _buffer.Offer(Fresh(i, _t0 + i * Second));
            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(4, _t0 + 200 * Second)));

            SinkAnswer answer = _buffer.Offer(Offer(5, Source(_t0 + 4 * Second, true, _t0 + 4 * Second), 5, false, null, Execution, 32));

            Assert.Equal(0, _store.Count("Delete"));
            Assert.Equal(SinkAnswer.OverBound, answer);
            Assert.Empty(_buffer.TakeDisplaced());
            Assert.Equal(64, _buffer.Occupancy().ReservedBytes);
            Assert.Equal(4, Assert.Single(_buffer.ReadStill(protection, Point(_t0 + 200 * Second), 5, Cut(), CancellationToken.None).Frames).Sequence);
        }

        [Fact]
        public void Arrival_ThatOrdinaryReclaimCanAdmit_EvictsTheRollingFramesAndIsAccepted()
        {
            Begin(Terms(64));
            Protect(1, _t0, EvidenceRequirement.Required);
            for (int i = 1; i <= 2; i++) _buffer.Offer(Fresh(i, _t0 + i * Second));
            _buffer.Offer(Fresh(3, _t0 + 200 * Second));
            _buffer.Offer(Fresh(4, _t0 + 201 * Second));

            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Offer(5, Source(_t0 + 4 * Second, true, _t0 + 4 * Second), 5, false, null, Execution, 32)));

            Assert.Equal(new[] { "Delete " + FrameIdentity.FrameId(3), "Delete " + FrameIdentity.FrameId(4) }, _store.Calls.Where(c => c.StartsWith("Delete", StringComparison.Ordinal)).ToArray());
            Assert.Empty(_buffer.TakeDisplaced());
        }

        // [Constraint] ordinary reclaim (the one 16-byte rolling frame) is not enough for the 32-byte Required arrival;
        //   displacing the Open Optional makes the combined reclaim fit, and its frames go first in ring order.
        [Fact]
        public void Arrival_RequiredNeedingReclaimPlusDisplacement_TakesTheCombinedRoute()
        {
            Begin(Terms(64));
            FrameProtection optional = Protect(1, _t0, EvidenceRequirement.Optional);
            _buffer.Offer(Fresh(1, _t0 + 1 * Second));
            _buffer.Offer(Fresh(2, _t0 + 2 * Second));
            _buffer.Offer(Fresh(3, _t0 + 200 * Second));
            Protect(2, _t0 + 50 * Second, EvidenceRequirement.Required);
            _buffer.Offer(Fresh(4, _t0 + 60 * Second));

            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Offer(5, Source(_t0 + 61 * Second, true, _t0 + 61 * Second), 5, false, null, Execution, 32)));

            Assert.Equal(optional.Identity, Assert.Single(_buffer.TakeDisplaced()).Identity);
            Assert.Equal(new[] { "Delete " + FrameIdentity.FrameId(1), "Delete " + FrameIdentity.FrameId(2) }, _store.Calls.Where(c => c.StartsWith("Delete", StringComparison.Ordinal)).ToArray());
            Assert.True(_store.Holds(FrameIdentity.FrameId(3)));
            Assert.Equal(64, _buffer.Occupancy().ReservedBytes);
        }

        // [Constraint] MaxFramesPerWindow is 2: the third frame in the span is not the protection's member; it stays
        //   stored but is disclosed in that window as a known member not retained.
        [Fact]
        public void Protect_ClaimsAtMostMaxFramesPerWindow_AndDisclosesTheRest()
        {
            Begin(Terms(1000000, 100, 8, 0, 2));
            FrameProtection protection = Protect(1, _t0, EvidenceRequirement.Required);
            _buffer.Offer(Fresh(1, _t0 + 1 * Second));
            _buffer.Offer(Fresh(2, _t0 + 2 * Second));
            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(3, _t0 + 3 * Second)));
            Assert.Equal(ProtectionStatus.Windowed, _buffer.NarrowToWindow(protection, Window("w", _t0, _t0 + 10 * Second), 3).Status);

            FramesRead read = _buffer.Read(protection, Cut(), CancellationToken.None);

            Assert.Equal(new long[] { 1, 2 }, read.Frames.Select(f => f.Sequence).ToArray());
            FrameWindow rest = Assert.Single(read.Missing);
            Assert.True(rest.From.SourceKnown);
            Assert.Equal(_t0 + 3 * Second, rest.From.SourceTick);
            Assert.True(_buffer.Losses().IsEmpty);
        }

        [Fact]
        public void NarrowToWindow_OutsideTheSpanOrInAnotherClock_StaysOpenAndUnchanged()
        {
            Begin();
            FrameProtection protection = Protect(1, _t0, EvidenceRequirement.Required);

            Assert.Equal(ProtectionStatus.Open, _buffer.NarrowToWindow(protection, Window("w", _t0 - Second, _t0 + 5 * Second), 0).Status);
            Assert.Equal(ProtectionStatus.Open, _buffer.NarrowToWindow(protection, Window("w", _t0, _t0 + 101 * Second), 0).Status);
            Assert.Equal(ProtectionStatus.Open, _buffer.NarrowToWindow(protection, Window("w", _t0, _t0 + 5 * Second, OtherDomain), 0).Status);
            Assert.Equal(ProtectionStatus.Open, _buffer.NarrowToWindow(protection, Window("w", _t0 + 5 * Second, _t0 + 4 * Second), 0).Status);
            Assert.Equal(FramesReadStatus.Unavailable, _buffer.Read(protection, Cut(), CancellationToken.None).Status);

            Assert.Equal(ProtectionStatus.Windowed, _buffer.NarrowToWindow(protection, Window("first", _t0, _t0 + 100 * Second), 0).Status);
            Assert.Equal(ProtectionStatus.Windowed, _buffer.NarrowToWindow(protection, Window("second", _t0, _t0 + 5 * Second), 0).Status);
            Assert.Equal("first", Assert.Single(_buffer.Read(protection, Cut(), CancellationToken.None).Missing).WindowId);
        }

        [Fact]
        public void Offer_AnUnfinishedWritesPhysicalReturn_ReleasesItsReservation_WithNoLaterCaller()
        {
            Begin(Terms(1000000, 2));
            _store.WriteAnswers(FrameIdentity.FrameId(1), TemporaryStatus.Unfinished);
            Assert.Equal(SinkAnswer.Unavailable, _buffer.Offer(Fresh(1, _t0 + 1 * Second)));
            Assert.Equal(16, _buffer.Occupancy().ReservedBytes);

            _ledger.Completed(FrameIdentity.FrameId(1), CompletionKind.Write, TemporaryStatus.Done);

            Assert.Equal(0, _buffer.Occupancy().ReservedBytes);
            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(2, _t0 + 2 * Second)));
            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(3, _t0 + 3 * Second)));
            Assert.Equal(0, _store.Count("Delete"));
            Assert.Equal(1, Assert.Single(_buffer.Losses()).KnownCount);
        }

        [Fact]
        public void Offer_APhysicalReturnReportedBeforeTheUnfinishedAnswer_IsAppliedWhenThatAnswerArrives()
        {
            Begin(Terms(1000000, 2));
            _store.WriteAnswers(FrameIdentity.FrameId(1), TemporaryStatus.Unfinished);
            _store.BeforeWriteAnswer = frameId => _ledger.Completed(frameId, CompletionKind.Write, TemporaryStatus.Done);

            Assert.Equal(SinkAnswer.Unavailable, _buffer.Offer(Fresh(1, _t0 + 1 * Second)));

            Assert.Equal(0, _buffer.Occupancy().ReservedBytes);
        }

        // [Constraint] the late write's own cleanup failed: the file stays charged as Residual, the later writer's
        //   cleanup, and eviction never retries it.
        [Fact]
        public void Offer_AnUnfinishedWriteWhoseCleanupFailed_StaysCharged_AndIsNeverEvicted()
        {
            Begin(Terms(1000000, 2));
            _store.WriteAnswers(FrameIdentity.FrameId(1), TemporaryStatus.Unfinished);
            _buffer.Offer(Fresh(1, _t0 + 1 * Second));
            _ledger.Completed(FrameIdentity.FrameId(1), CompletionKind.Write, TemporaryStatus.Failed);
            _buffer.Offer(Fresh(2, _t0 + 2 * Second));

            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(3, _t0 + 3 * Second)));

            Assert.Equal(new[] { "Delete " + FrameIdentity.FrameId(2) }, _store.Calls.Where(c => c.StartsWith("Delete", StringComparison.Ordinal)).ToArray());
            Assert.Equal(32, _buffer.Occupancy().ReservedBytes);
        }

        [Fact]
        public void Offer_AnUnfinishedDeletionsPhysicalReturn_ReleasesItsReservation()
        {
            Begin(Terms(1000000, 2));
            _buffer.Offer(Fresh(1, _t0 + 1 * Second));
            _buffer.Offer(Fresh(2, _t0 + 2 * Second));
            _store.DeleteAnswers(FrameIdentity.FrameId(1), TemporaryStatus.Unfinished);
            Assert.Equal(SinkAnswer.Unavailable, _buffer.Offer(Fresh(3, _t0 + 3 * Second)));
            Assert.Equal(32, _buffer.Occupancy().ReservedBytes);

            _ledger.Completed(FrameIdentity.FrameId(1), CompletionKind.Delete, TemporaryStatus.Done);

            Assert.Equal(16, _buffer.Occupancy().ReservedBytes);
            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(4, _t0 + 4 * Second)));
            Assert.Equal(1, _store.Count("Delete"));
        }

        [Fact]
        public void Offer_ALateDeletionThatWasNeverSubmitted_LeavesItsVictimDeletable_ByALaterEviction()
        {
            Begin(Terms(1000000, 2));
            _buffer.Offer(Fresh(1, _t0 + 1 * Second));
            _buffer.Offer(Fresh(2, _t0 + 2 * Second));
            _store.DeleteAnswers(FrameIdentity.FrameId(1), TemporaryStatus.Unfinished);
            Assert.Equal(SinkAnswer.Unavailable, _buffer.Offer(Fresh(3, _t0 + 3 * Second)));
            _ledger.Completed(FrameIdentity.FrameId(1), CompletionKind.Delete, TemporaryStatus.Expired);
            _store.DeleteAnswers(FrameIdentity.FrameId(1), TemporaryStatus.Done);

            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(4, _t0 + 4 * Second)));

            Assert.Equal(new[] { "Delete " + FrameIdentity.FrameId(1), "Delete " + FrameIdentity.FrameId(1) }, _store.Calls.Where(c => c.StartsWith("Delete", StringComparison.Ordinal)).ToArray());
            Assert.Equal(32, _buffer.Occupancy().ReservedBytes);
        }

        [Fact]
        public void Read_AnUnfinishedReadsPhysicalReturn_ReleasesItsPin_SoTheFrameBecomesEvictable()
        {
            Begin(Terms(1000000, 2));
            FrameProtection protection = Protect(1, _t0 + 50 * Second, EvidenceRequirement.Required);
            _buffer.Offer(Fresh(1, _t0 + 1 * Second));
            _buffer.Offer(Fresh(2, _t0 + 2 * Second));
            _store.ReadAnswers(FrameIdentity.FrameId(1), TemporaryStatus.Unfinished);
            Assert.Equal(FramesReadStatus.Unavailable, _buffer.ReadStill(protection, Point(_t0 + 1 * Second), 2, Cut(), CancellationToken.None).Status);
            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(3, _t0 + 3 * Second)));
            Assert.DoesNotContain("Delete " + FrameIdentity.FrameId(1), _store.Calls);

            _ledger.Completed(FrameIdentity.FrameId(1), CompletionKind.Read, TemporaryStatus.Done);

            Assert.Equal(SinkAnswer.Accepted, _buffer.Offer(Fresh(4, _t0 + 4 * Second)));
            Assert.Contains("Delete " + FrameIdentity.FrameId(1), _store.Calls);
        }

        private void Begin(CaptureTerms terms = null)
        {
            _t0 = _clock.GetTimestamp();
            Assert.Equal(BufferBeginStatus.Begun, _buffer.Begin(Scope(terms)).Status);
        }

        private FrameProtection Protect(long command, long fromTick, EvidenceRequirement requirement)
        {
            ProtectionAnswer answer = _buffer.Protect(Request(command, fromTick, Span, requirement));
            Assert.Equal(ProtectionStatus.Open, answer.Status);
            return answer.Protection;
        }

        private MonotonicCut Cut()
        {
            return new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30));
        }
    }
}
