//◆ Checks this channel's lifecycle-fault custody, enum bounds and bounded strict decoding.
//◆ Best-known arts: golden-vector regression tests; boundary-value decoding.
//◇ Minimal sufficiency: one payload grammar; no lifecycle execution claim.
using System;
using System.Collections.Immutable;
using System.Linq;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests;
using Xunit;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    public sealed class LifecycleFaultPayloadUnitTest
    {
        private static readonly IPayloadCodec Codec = new PayloadCodec(4096);

        [Fact]
        public void Blockers_RoundTripEveryDeclaredValue_WithoutDroppingLifecycleFault()
        {
            for (int value = 0; value <= (int)ReleaseBlocker.LifecycleFault; value++)
            {
                var blockers = ImmutableArray.Create((ReleaseBlocker)value);
                ImmutableArray<byte> end = Codec.EncodeEndAnswer(new EndAnswer(EndStatus.Owed, null, true, blockers, null));
                ImmutableArray<byte> release = Codec.EncodeReleaseAnswer(new ReleaseAnswer(ReleaseStatus.Owed, blockers, null));
                Assert.False(end.IsDefault);
                Assert.False(release.IsDefault);
                Assert.Equal((ReleaseBlocker)value, Assert.Single(Codec.DecodeEndAnswer(end).Blockers));
                Assert.Equal((ReleaseBlocker)value, Assert.Single(Codec.DecodeReleaseAnswer(release).Blockers));
                Assert.Null(Codec.DecodeEndAnswer(end).LastFault);
                Assert.Null(Codec.DecodeReleaseAnswer(release).LastFault);
            }
        }

        [Fact]
        public void LastFault_RoundTripsEveryCategoryNullablePhaseAndStep_AndActualOrUnknownObservation()
        {
            var actual = new ObservationTime("clock-\uD800", true, 12, 19, Disposition.Observed,
                new DateTimeOffset(2026, 10, 29, 3, 4, 5, TimeSpan.FromHours(2)),
                new DateTimeOffset(2026, 10, 29, 3, 4, 6, TimeSpan.FromHours(2)), TimeShape.Interval, TimeSpan.FromTicks(7));
            var unknown = new ObservationTime(null, false, -7, 8, Disposition.Unavailable,
                default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.Zero);
            foreach (ObservationTime observed in new[] { null, actual, unknown })
            for (int category = 0; category <= (int)LifecycleFaultCategory.Unexpected; category++)
            for (int phase = -1; phase <= (int)LifecycleFaultPhase.Released; phase++)
            for (int step = -1; step <= (int)LifecycleFaultStep.CaptureBoundary; step++)
            {
                var fault = new LifecycleFaultObservation((LifecycleFaultCategory)category,
                    phase < 0 ? (LifecycleFaultPhase?)null : (LifecycleFaultPhase)phase,
                    step < 0 ? (LifecycleFaultStep?)null : (LifecycleFaultStep)step, observed);
                var end = Codec.DecodeEndAnswer(Codec.EncodeEndAnswer(new EndAnswer(EndStatus.Owed, null, true, ImmutableArray<ReleaseBlocker>.Empty, fault)));
                var release = Codec.DecodeReleaseAnswer(Codec.EncodeReleaseAnswer(new ReleaseAnswer(ReleaseStatus.Owed, ImmutableArray<ReleaseBlocker>.Empty, fault)));
                Assert.NotNull(end);
                Assert.NotNull(release);
                Same(fault, end.LastFault);
                Same(fault, release.LastFault);
            }
        }

        [Fact]
        public void FaultWire_UsesTheDeclaredVector_AndRefusesMalformedUnknownOversizeAndPriorVersion()
        {
            //◆ v6 ReleaseAnswer: Owed, [LifecycleFault (9)], present Unexpected (3)/Ending (2)/Kick (14),
            //◆  no observation. Only the version byte moved with the channel: this answer's own body is the
            //◆  same as version 3's, because what versions 4, 5 and 6 appended belongs to the line answer and to
            //◆  the Execute line's read selection, neither of which this direction carries.
            byte[] vector = { 6, 132, 1, 0, 0, 0, 1, 0, 0, 0, 9, 0, 0, 0,
                1, 3, 0, 0, 0, 1, 2, 0, 0, 0, 1, 14, 0, 0, 0, 0 };
            var fault = new LifecycleFaultObservation(LifecycleFaultCategory.Unexpected, LifecycleFaultPhase.Ending, LifecycleFaultStep.Kick, null);
            var answer = new ReleaseAnswer(ReleaseStatus.Owed, ImmutableArray.Create(ReleaseBlocker.LifecycleFault), fault);
            Assert.Equal(vector, Codec.EncodeReleaseAnswer(answer).ToArray());
            Same(fault, Codec.DecodeReleaseAnswer(ImmutableArray.Create(vector)).LastFault);
            foreach (int at in new[] { 14, 19, 24, 29 }) Assert.Null(Codec.DecodeReleaseAnswer(Change(vector, at, 2)));
            foreach (int at in new[] { 10, 15, 20, 25 }) Assert.Null(Codec.DecodeReleaseAnswer(Change(vector, at, 99)));
            //◆ The retired header is refused as its own control, not merely absent: this channel speaks exactly
            //◆  one version, so the prior 5 and the older 4 and 3 are each no release answer at all, and a peer
            //◆  still sending any of them is refused at the head rather than read with a defaulted field.
            Assert.Null(Codec.DecodeReleaseAnswer(Change(vector, 0, 5)));
            Assert.Null(Codec.DecodeReleaseAnswer(Change(vector, 0, 4)));
            Assert.Null(Codec.DecodeReleaseAnswer(Change(vector, 0, 3)));
            for (int length = 0; length < vector.Length; length++)
            {
                byte[] cut = new byte[length]; Array.Copy(vector, cut, length);
                Assert.Null(Codec.DecodeReleaseAnswer(ImmutableArray.Create(cut)));
            }
            byte[] extra = new byte[vector.Length + 1]; Array.Copy(vector, extra, vector.Length);
            Assert.Null(Codec.DecodeReleaseAnswer(ImmutableArray.Create(extra)));
            Assert.Equal(vector.Length, new PayloadCodec(vector.Length).EncodeReleaseAnswer(answer).Length);
            Assert.True(new PayloadCodec(vector.Length - 1).EncodeReleaseAnswer(answer).IsDefault);
            Assert.Null(new PayloadCodec(vector.Length - 1).DecodeReleaseAnswer(ImmutableArray.Create(vector)));

            //◇ Each enum sentinel is one past its last declared member, so appending a member moves it; a stale
            //◇ sentinel would keep refusing a value that is now declared and stop guarding the top of the range.
            foreach (LifecycleFaultObservation invalid in new[] {
                new LifecycleFaultObservation((LifecycleFaultCategory)(-1), null, null, null),
                new LifecycleFaultObservation((LifecycleFaultCategory)4, null, null, null),
                new LifecycleFaultObservation(LifecycleFaultCategory.Argument, (LifecycleFaultPhase)(-1), null, null),
                new LifecycleFaultObservation(LifecycleFaultCategory.Argument, (LifecycleFaultPhase)5, null, null),
                new LifecycleFaultObservation(LifecycleFaultCategory.Argument, null, (LifecycleFaultStep)(-1), null),
                new LifecycleFaultObservation(LifecycleFaultCategory.Argument, null, (LifecycleFaultStep)16, null) })
            {
                Assert.True(Codec.EncodeEndAnswer(new EndAnswer(EndStatus.Owed, null, true, ImmutableArray<ReleaseBlocker>.Empty, invalid)).IsDefault);
                Assert.True(Codec.EncodeReleaseAnswer(new ReleaseAnswer(ReleaseStatus.Owed, ImmutableArray<ReleaseBlocker>.Empty, invalid)).IsDefault);
            }
            var observed = new ObservationTime("c", false, 0, 9, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.Zero);
            var timed = new LifecycleFaultObservation(LifecycleFaultCategory.Argument, null, null, observed);
            byte[] clock = Codec.EncodeReleaseAnswer(new ReleaseAnswer(ReleaseStatus.Owed, ImmutableArray<ReleaseBlocker>.Empty, timed)).ToArray();
            //◆ Empty blockers then present fault/category, absent phase/step, present time, one UTF16
            //◆  character.
            Assert.Null(Codec.DecodeReleaseAnswer(Change(clock, 24, 2)));
            Assert.Null(Codec.DecodeReleaseAnswer(Change(clock, 41, 3)));
            Assert.Null(Codec.DecodeReleaseAnswer(Change(clock, 77, 2)));
            Array.Copy(BitConverter.GetBytes(int.MaxValue), 0, clock, 18, 4);
            Assert.Null(Codec.DecodeReleaseAnswer(ImmutableArray.Create(clock)));
            var large = new ObservationTime(new string('x', 4096), false, 0, 0, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.Zero);
            Assert.True(Codec.EncodeReleaseAnswer(new ReleaseAnswer(ReleaseStatus.Owed, ImmutableArray<ReleaseBlocker>.Empty,
                new LifecycleFaultObservation(LifecycleFaultCategory.Argument, null, null, large))).IsDefault);
        }

        private static ImmutableArray<byte> Change(byte[] source, int at, byte value)
        { byte[] bytes = (byte[])source.Clone(); bytes[at] = value; return ImmutableArray.Create(bytes); }

        private static void Same(LifecycleFaultObservation expected, LifecycleFaultObservation actual)
        {
            Assert.NotNull(actual);
            Assert.Equal(expected.Category, actual.Category); Assert.Equal(expected.Phase, actual.Phase); Assert.Equal(expected.Step, actual.Step);
            if (expected.Observed == null) { Assert.Null(actual.Observed); return; }
            Assert.NotNull(actual.Observed);
            Assert.Equal(expected.Observed.ClockDomain, actual.Observed.ClockDomain); Assert.Equal(expected.Observed.SourceKnown, actual.Observed.SourceKnown);
            Assert.Equal(expected.Observed.SourceTick, actual.Observed.SourceTick); Assert.Equal(expected.Observed.ReceiptTick, actual.Observed.ReceiptTick);
            Assert.Equal(expected.Observed.UtcDisposition, actual.Observed.UtcDisposition); Assert.Equal(expected.Observed.UtcBefore, actual.Observed.UtcBefore);
            Assert.Equal(expected.Observed.UtcAfter, actual.Observed.UtcAfter); Assert.Equal(expected.Observed.Shape, actual.Observed.Shape);
            Assert.Equal(expected.Observed.Precision, actual.Observed.Precision);
        }
    }
}
