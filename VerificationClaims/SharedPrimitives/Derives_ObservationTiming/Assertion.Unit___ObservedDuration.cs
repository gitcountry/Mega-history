//◆ Scope: Tests exact tick conversion and duration between observations.
//◆ Best-known arts: independent oracle; arithmetic boundary testing.
//◇ Minimal sufficiency: Literal integer results need no timing fixture.
using System;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Xunit;

namespace Mega.Tests.SharedPrimitives.Derives_ObservationTiming
{
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Use independent literal results.
    //◇   Because:    Arbitrary-precision floor arithmetic establishes expected ticks without Mega’s conversion.
    public sealed class ObservedDurationUnitTest
    {
        private const long Max = long.MaxValue;
        private const long Min = long.MinValue;

        private static ObservationTime Time(string domain, bool sourceKnown, long sourceTick, long receiptTick)
        {
            return new ObservationTime(domain, sourceKnown, sourceTick, receiptTick, Disposition.Unavailable,
                default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
        }

        [Fact]
        public void ToPersistedUnits_Yields10000000Units_When3579545TicksAt3579545Hz()
        {
            Assert.Equal(10000000L, ObservedDuration.ToPersistedUnits(3579545, 3579545));
            Assert.Equal(9999997L, ObservedDuration.ToPersistedUnits(3579544, 3579545));
            Assert.Equal(0L, ObservedDuration.ToPersistedUnits(0, 3579545));
            Assert.Equal(ObservedDuration.UnitsPerSecond, ObservedDuration.ToPersistedUnits(3579545, 3579545));
        }

        [Fact]
        public void ToPersistedUnits_FloorsExactly_ForFrequenciesThatDoNotDivideTheUnitRate()
        {
            Assert.Equal(3333333L, ObservedDuration.ToPersistedUnits(1, 3));
            Assert.Equal(6666666L, ObservedDuration.ToPersistedUnits(2, 3));
            Assert.Equal(0L, ObservedDuration.ToPersistedUnits(99, 1000000000));
            Assert.Equal(1L, ObservedDuration.ToPersistedUnits(100, 1000000000));
            Assert.Equal(1234567890L, ObservedDuration.ToPersistedUnits(123456789012, 1000000000));
            Assert.Equal(1249999988610L, ObservedDuration.ToPersistedUnits(123456789123456789, 987654321987));
            Assert.Equal(9223372036850000000L, ObservedDuration.ToPersistedUnits(922337203685, 1));
        }

        [Fact]
        public void ToPersistedUnits_FloorsTowardNegativeInfinity_ForNegativeTimestamps()
        {
            Assert.Equal(-3333334L, ObservedDuration.ToPersistedUnits(-1, 3));
            Assert.Equal(-6666667L, ObservedDuration.ToPersistedUnits(-2, 3));
            Assert.Equal(-10000000L, ObservedDuration.ToPersistedUnits(-3579545, 3579545));
            Assert.Equal(-1L, ObservedDuration.ToPersistedUnits(-1, 10000000));
            Assert.Equal(-1L, ObservedDuration.ToPersistedUnits(-99, 1000000000));
            Assert.Equal(-1L, ObservedDuration.ToPersistedUnits(-100, 1000000000));
            Assert.Equal(-2L, ObservedDuration.ToPersistedUnits(-101, 1000000000));
            Assert.Equal(-1249999988611L, ObservedDuration.ToPersistedUnits(-123456789123456789, 987654321987));
            Assert.Equal(-9223372036850000000L, ObservedDuration.ToPersistedUnits(-922337203685, 1));
        }

        [Fact]
        public void ToPersistedUnits_StaysExact_NearTheLongLimitsAtOtherFrequencies()
        {
            Assert.Equal(10000000L, ObservedDuration.ToPersistedUnits(Max, Max));
            Assert.Equal(10000000L, ObservedDuration.ToPersistedUnits(Max, Max - 1));
            Assert.Equal(9999999L, ObservedDuration.ToPersistedUnits(Max - 1, Max));
            Assert.Equal(5000000L, ObservedDuration.ToPersistedUnits(4611686018427387904, Max));
            Assert.Equal(999999L, ObservedDuration.ToPersistedUnits(922337203685477580, Max));
            Assert.Equal(-10000001L, ObservedDuration.ToPersistedUnits(Min, Max));
            Assert.Equal(-10000000L, ObservedDuration.ToPersistedUnits(Min + 1, Max));
            Assert.Equal(-10000001L, ObservedDuration.ToPersistedUnits(Min, Max - 1));
            Assert.Equal(19999999L, ObservedDuration.ToPersistedUnits(Max, 4611686018427387905));
            Assert.Equal(-20000000L, ObservedDuration.ToPersistedUnits(Min, 4611686018427387905));
            Assert.Equal(92233720368547758L, ObservedDuration.ToPersistedUnits(Max, 1000000000));
            Assert.Equal(-92233720368547759L, ObservedDuration.ToPersistedUnits(Min, 1000000000));
            Assert.Equal(-46116860184273880L, ObservedDuration.ToPersistedUnits(Min, 2000000000));
            Assert.Equal(9223372036854775L, ObservedDuration.ToPersistedUnits(Max, 10000000000));
            Assert.Equal(92233720L, ObservedDuration.ToPersistedUnits(Max, 1000000000000000000));
            Assert.Equal(922337203685477580L, ObservedDuration.ToPersistedUnits(Max, 100000000));
        }

        [Fact]
        public void ToPersistedUnits_YieldsTheLongLimits_WhenThoseResultsAreExactlyRepresentable()
        {
            Assert.Equal(Max, ObservedDuration.ToPersistedUnits(Max, 10000000));
            Assert.Equal(Min, ObservedDuration.ToPersistedUnits(Min, 10000000));
            Assert.Equal(9223372036854775806L, ObservedDuration.ToPersistedUnits(4611686018427387903, 5000000));
            Assert.Equal(Min, ObservedDuration.ToPersistedUnits(-4611686018427387904, 5000000));
        }

        [Fact]
        public void ToPersistedUnits_ThrowsOverflow_WhenTheFloorDoesNotFitALong()
        {
            Assert.Throws<OverflowException>(() => ObservedDuration.ToPersistedUnits(4611686018427387904, 5000000));
            Assert.Throws<OverflowException>(() => ObservedDuration.ToPersistedUnits(-4611686018427387905, 5000000));
            Assert.Throws<OverflowException>(() => ObservedDuration.ToPersistedUnits(Max, 1));
            Assert.Throws<OverflowException>(() => ObservedDuration.ToPersistedUnits(Max, 3));
            Assert.Throws<OverflowException>(() => ObservedDuration.ToPersistedUnits(Min, 1));
            Assert.Throws<OverflowException>(() => ObservedDuration.ToPersistedUnits(922337203686, 1));
            Assert.Throws<OverflowException>(() => ObservedDuration.ToPersistedUnits(-922337203686, 1));
            Assert.Equal(9223372036850000000L, ObservedDuration.ToPersistedUnits(922337203685, 1));
        }

        [Fact]
        public void ToPersistedUnits_Throws_WhenFrequencyIsNotPositive()
        {
            foreach (long frequency in new[] { 0L, -1L, Min })
            {
                var refusal = Assert.Throws<ArgumentException>(() => ObservedDuration.ToPersistedUnits(1, frequency));
                Assert.Equal("timestampFrequency", refusal.ParamName);
            }
            Assert.Equal("timestampFrequency",
                Assert.Throws<ArgumentException>(() => ObservedDuration.ToPersistedUnits(0, 0)).ParamName);
        }

        [Fact]
        public void Between_AnswersUnavailable_WhenClockDomainsDiffer()
        {
            var a = Time("boot-1", true, 100, 100);
            var b = Time("boot-2", true, 500, 500);

            foreach (Measured<TimeSpan> answer in new[]
            {
                ObservedDuration.Between(a, b),
                ObservedDuration.Between(b, a),
                ObservedDuration.Between(a, Time("Boot-1", true, 500, 500)),
                ObservedDuration.Between(Time("", true, 100, 100), Time("", true, 500, 500)),
                ObservedDuration.Between(Time(null, true, 100, 100), Time(null, true, 500, 500)),
                ObservedDuration.Between(a, Time("", true, 500, 500)),
                ObservedDuration.Between(Time("", true, 100, 100), a),
                ObservedDuration.Between(Time(null, false, 100, 100), Time(null, false, 500, 500)),
            })
            {
                Assert.Equal(Disposition.Unavailable, answer.Disposition);
                Assert.Equal(TimeSpan.Zero, answer.Value);
            }
            Assert.Equal(Disposition.Observed, ObservedDuration.Between(a, Time("boot-1", true, 500, 500)).Disposition);
        }

        [Fact]
        public void Between_ReturnsLaterMinusEarlierFromSourceTicks_WhenBothSourcesAreKnown()
        {
            var answer = ObservedDuration.Between(Time("boot-1", true, 1000, 7), Time("boot-1", true, 4500, 9));

            Assert.Equal(Disposition.Observed, answer.Disposition);
            Assert.Equal(TimeSpan.FromTicks(3500), answer.Value);
        }

        [Fact]
        public void Between_ReturnsLaterMinusEarlierFromReceiptTicks_WhenEitherSourceIsUnknown()
        {
            var known = Time("boot-1", true, 1000, 50);
            var unknown = Time("boot-1", false, 777777, 80);

            Assert.Equal(TimeSpan.FromTicks(30), ObservedDuration.Between(known, unknown).Value);
            Assert.Equal(TimeSpan.FromTicks(-30), ObservedDuration.Between(unknown, known).Value);
            Assert.Equal(TimeSpan.FromTicks(30),
                ObservedDuration.Between(Time("boot-1", false, 0, 50), Time("boot-1", false, 99999999, 80)).Value);
            Assert.Equal(Disposition.Observed, ObservedDuration.Between(known, unknown).Disposition);
        }

        [Fact]
        public void Between_KeepsTheSignOfTheDelta_AndNeverReadsUtc()
        {
            var earlier = new ObservationTime("boot-1", true, 1000, 1000, Disposition.Observed,
                new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 1, 2, 0, 0, 1, TimeSpan.Zero),
                TimeShape.Point, TimeSpan.FromTicks(1));
            var later = new ObservationTime("boot-1", true, 400, 400, Disposition.Observed,
                new DateTimeOffset(2030, 1, 2, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2030, 1, 2, 0, 0, 1, TimeSpan.Zero),
                TimeShape.Interval, TimeSpan.FromTicks(1));

            Assert.Equal(TimeSpan.FromTicks(-600), ObservedDuration.Between(earlier, later).Value);
            Assert.Equal(TimeSpan.FromTicks(600), ObservedDuration.Between(later, earlier).Value);
            Assert.Equal(TimeSpan.Zero, ObservedDuration.Between(earlier, earlier).Value);
            Assert.Equal(Disposition.Observed, ObservedDuration.Between(earlier, earlier).Disposition);
        }

        [Fact]
        public void Between_AnswersUnavailable_WhenTheDeltaDoesNotFitATimeSpan()
        {
            Assert.Equal(Disposition.Unavailable, ObservedDuration.Between(Time("d", true, Min, 0), Time("d", true, Max, 0)).Disposition);
            Assert.Equal(Disposition.Unavailable, ObservedDuration.Between(Time("d", true, Max, 0), Time("d", true, Min, 0)).Disposition);
            Assert.Equal(Disposition.Unavailable, ObservedDuration.Between(Time("d", true, -1, 0), Time("d", true, Max, 0)).Disposition);
            Assert.Equal(Disposition.Unavailable, ObservedDuration.Between(Time("d", true, 1, 0), Time("d", true, Min, 0)).Disposition);
            Assert.Equal(Disposition.Unavailable, ObservedDuration.Between(Time("d", true, Min, 0), Time("d", true, 0, 0)).Disposition);
            Assert.Equal(Disposition.Unavailable, ObservedDuration.Between(Time("d", false, 0, Min), Time("d", false, 0, 0)).Disposition);

            var largest = ObservedDuration.Between(Time("d", true, 0, 0), Time("d", true, Max, 0));
            Assert.Equal(Disposition.Observed, largest.Disposition);
            Assert.Equal(TimeSpan.MaxValue, largest.Value);
            var smallest = ObservedDuration.Between(Time("d", true, 0, 0), Time("d", true, Min, 0));
            Assert.Equal(Disposition.Observed, smallest.Disposition);
            Assert.Equal(TimeSpan.MinValue, smallest.Value);
            var span = ObservedDuration.Between(Time("d", true, Min, 0), Time("d", true, -1, 0));
            Assert.Equal(Disposition.Observed, span.Disposition);
            Assert.Equal(TimeSpan.FromTicks(Max), span.Value);
            Assert.Equal(TimeSpan.FromTicks(Max - 1), ObservedDuration.Between(Time("d", true, Min + 1, 0), Time("d", true, -1, 0)).Value);
        }
    }
}
