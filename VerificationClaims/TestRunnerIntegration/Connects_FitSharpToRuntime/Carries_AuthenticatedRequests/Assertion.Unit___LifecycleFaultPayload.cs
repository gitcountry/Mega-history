//◆ Scope: Checks this channel's lifecycle-fault custody, enum bounds and bounded strict decoding.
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
                RoundTrips(new LifecycleFaultObservation(LifecycleFaultCategory.Unexpected,
                    LifecycleFaultPhase.Ending, LifecycleFaultStep.Kick, observed));
            for (int category = 0; category <= (int)LifecycleFaultCategory.Unexpected; category++)
                RoundTrips(new LifecycleFaultObservation((LifecycleFaultCategory)category,
                    LifecycleFaultPhase.Ending, LifecycleFaultStep.Kick, actual));
            for (int phase = -1; phase <= (int)LifecycleFaultPhase.Released; phase++)
                RoundTrips(new LifecycleFaultObservation(LifecycleFaultCategory.Unexpected,
                    phase < 0 ? (LifecycleFaultPhase?)null : (LifecycleFaultPhase)phase,
                    LifecycleFaultStep.Kick, actual));
            for (int step = -1; step <= (int)LifecycleFaultStep.CaptureBoundary; step++)
                RoundTrips(new LifecycleFaultObservation(LifecycleFaultCategory.Unexpected,
                    LifecycleFaultPhase.Ending, step < 0 ? (LifecycleFaultStep?)null : (LifecycleFaultStep)step, actual));
            RoundTrips(new LifecycleFaultObservation(LifecycleFaultCategory.Unexpected, null, null, null));
        }

        private static void RoundTrips(LifecycleFaultObservation fault)
        {
            var end = Codec.DecodeEndAnswer(Codec.EncodeEndAnswer(new EndAnswer(EndStatus.Owed, null, true,
                ImmutableArray<ReleaseBlocker>.Empty, fault)));
            var release = Codec.DecodeReleaseAnswer(Codec.EncodeReleaseAnswer(new ReleaseAnswer(ReleaseStatus.Owed,
                ImmutableArray<ReleaseBlocker>.Empty, fault)));
            Assert.NotNull(end);
            Assert.NotNull(release);
            Same(fault, end.LastFault);
            Same(fault, release.LastFault);
        }

        [Fact]
        public void FaultWire_UsesTheDeclaredVector_AndRefusesMalformedUnknownOversizeAndPriorVersion()
        {
            //◇ CiteReliedOnFact:
            //◇   Source:     Independent v7 ReleaseAnswer bytes.
            //◇   Fact:       Owed, LifecycleFault blocker (9), then present Unexpected (3), Ending (2) and Kick (14)
            //◇               with absent observation.
            byte[] vector = { 7, 132, 1, 0, 0, 0, 1, 0, 0, 0, 9, 0, 0, 0,
                1, 3, 0, 0, 0, 1, 2, 0, 0, 0, 1, 14, 0, 0, 0, 0 };
            var fault = new LifecycleFaultObservation(LifecycleFaultCategory.Unexpected, LifecycleFaultPhase.Ending, LifecycleFaultStep.Kick, null);
            var answer = new ReleaseAnswer(ReleaseStatus.Owed, ImmutableArray.Create(ReleaseBlocker.LifecycleFault), fault);
            Assert.Equal(vector, Codec.EncodeReleaseAnswer(answer).ToArray());
            Same(fault, Codec.DecodeReleaseAnswer(ImmutableArray.Create(vector)).LastFault);
            foreach (int at in new[] { 14, 19, 24, 29 }) Assert.Null(Codec.DecodeReleaseAnswer(Change(vector, at, 2)));
            foreach (int at in new[] { 10, 15, 20, 25 }) Assert.Null(Codec.DecodeReleaseAnswer(Change(vector, at, 99)));
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Substitute retired headers 6, 5, 4 and 3 into the literal reply.
            //◇   Because:    The current decoder must refuse each old version rather than supply a defaulted field.
            Assert.Null(Codec.DecodeReleaseAnswer(Change(vector, 0, 6)));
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

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Use one past each enum's current declared maximum.
            //◇   Because:    A stale sentinel could stop controlling rejection if a later member occupies it.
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
            //◇ CiteReliedOnFact:
            //◇   Source:     Hand-written lifecycle-fault reply.
            //◇   Fact:       Empty blockers, present fault/category, absent phase/step, present time and one UTF-16
            //◇               character.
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
