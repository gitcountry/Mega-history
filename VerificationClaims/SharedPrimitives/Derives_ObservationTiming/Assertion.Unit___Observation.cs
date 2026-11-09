//◆ Scope: Tests observation ordering across precision, clock domains and uncertain readings.
//◆ Best-known arts: equivalence partitions; boundary-value testing.
//◇ Minimal sufficiency: Literal observations cover order without a live clock or browser.
using System;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Xunit;

namespace Mega.Tests.SharedPrimitives.Derives_ObservationTiming
{
    public sealed class ObservationUnitTest
    {
        private const long Max = long.MaxValue;
        private const long Min = long.MinValue;
        private static readonly DateTimeOffset Noon = new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero);

        private static ObservationTime Ticks(string domain, bool sourceKnown, long sourceTick, long precisionTicks, long receiptTick = 0)
        {
            return new ObservationTime(domain, sourceKnown, sourceTick, receiptTick, Disposition.Unavailable,
                default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(precisionTicks));
        }

        private static ObservationTime Utc(DateTimeOffset before, DateTimeOffset after, Disposition disposition = Disposition.Observed,
            TimeShape shape = TimeShape.Interval)
        {
            return new ObservationTime("d", false, 0, 0, disposition, before, after, shape, TimeSpan.FromTicks(1));
        }

        private static ObservationTime Both(long sourceTick, long precisionTicks, DateTimeOffset before, DateTimeOffset after)
        {
            return new ObservationTime("d", true, sourceTick, 0, Disposition.Observed, before, after, TimeShape.Interval,
                TimeSpan.FromTicks(precisionTicks));
        }

        [Fact]
        public void Compare_OrdersBySourceTicks_WhenTheirDifferenceExceedsTheCombinedPrecision()
        {
            var early = Ticks("boot", true, 1000, 10);
            var late = Ticks("boot", true, 1021, 10);

            Assert.Equal(OccurrenceOrder.Before, ObservedOrder.Compare(early, late));
            Assert.Equal(OccurrenceOrder.After, ObservedOrder.Compare(late, early));
            Assert.Equal(OccurrenceOrder.Before, ObservedOrder.Compare(Ticks("boot", true, -500, 1), Ticks("boot", true, 500, 1)));
            Assert.Equal(OccurrenceOrder.After, ObservedOrder.Compare(Ticks("boot", true, 500, 1), Ticks("boot", true, -500, 1)));
            Assert.Equal(OccurrenceOrder.Before, ObservedOrder.Compare(Ticks("boot", true, 1000, 3), Ticks("boot", true, 1005, 1)));
        }

        [Fact]
        public void Compare_ReturnsUnordered_WhenTheTickDifferenceIsAtMostTheCombinedPrecision()
        {
            var early = Ticks("boot", true, 1000, 10);

            Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(early, Ticks("boot", true, 1020, 10)));
            Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(Ticks("boot", true, 1020, 10), early));
            Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(early, Ticks("boot", true, 1019, 10)));
            Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(early, early));
            Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(Ticks("boot", true, 1000, 3), Ticks("boot", true, 1004, 1)));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep receipt ticks far apart in the first three cases.
        //◇   Because:    Substituting receipt for occurrence would invent an order and fail these cases.
        [Fact]
        public void Compare_ReturnsUnordered_WhenSourceCoordinatesCannotBeCompared()
        {
            Assert.Equal(OccurrenceOrder.Unordered,
                ObservedOrder.Compare(Ticks("boot", false, 1000, 1, 0), Ticks("boot", true, 9000, 1, 90000)));
            Assert.Equal(OccurrenceOrder.Unordered,
                ObservedOrder.Compare(Ticks("boot", true, 1000, 1, 0), Ticks("boot", false, 9000, 1, 90000)));
            Assert.Equal(OccurrenceOrder.Unordered,
                ObservedOrder.Compare(Ticks("boot", false, 1000, 1, 0), Ticks("boot", false, 9000, 1, 90000)));
            Assert.Equal(OccurrenceOrder.Unordered,
                ObservedOrder.Compare(Ticks("boot-1", true, 1000, 1), Ticks("boot-2", true, 9000, 1)));
            Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(Ticks("", true, 1000, 1), Ticks("", true, 9000, 1)));
            Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(Ticks(null, true, 1000, 1), Ticks(null, true, 9000, 1)));
            Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(Ticks("boot", true, 1000, 1), Ticks("", true, 9000, 1)));
            Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(Ticks("boot", true, 1000, 1), Ticks("Boot", true, 9000, 1)));
        }

        [Fact]
        public void Compare_DoesNotWrapIntoAnOrder_AtTheLongLimits()
        {
            Assert.Equal(OccurrenceOrder.Before, ObservedOrder.Compare(Ticks("b", true, Min, 1), Ticks("b", true, Max, 1)));
            Assert.Equal(OccurrenceOrder.After, ObservedOrder.Compare(Ticks("b", true, Max, 1), Ticks("b", true, Min, 1)));
            Assert.Equal(OccurrenceOrder.Before, ObservedOrder.Compare(Ticks("b", true, Min, Max), Ticks("b", true, Max, Max)));
            Assert.Equal(OccurrenceOrder.After, ObservedOrder.Compare(Ticks("b", true, Max, Max), Ticks("b", true, Min, Max)));
            Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(Ticks("b", true, Min, Max), Ticks("b", true, Max - 1, Max)));
            Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(Ticks("b", true, Max - 1, Max), Ticks("b", true, Min, Max)));
            Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(Ticks("b", true, 0, Max), Ticks("b", true, Max, Max)));
            Assert.Equal(OccurrenceOrder.Before, ObservedOrder.Compare(Ticks("b", true, -1, 1), Ticks("b", true, Max - 1, 1)));
            Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(Ticks("b", true, Max - 1, 1), Ticks("b", true, Max, 1)));
        }

        [Fact]
        public void Compare_DoesNotUseAPrecisionBelowOneUnit_ToDecideATickOrder()
        {
            Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(Ticks("b", true, 100, 0), Ticks("b", true, 105, 0)));
            Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(Ticks("b", true, 100, -100), Ticks("b", true, 105, 200)));
            Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(Ticks("b", true, 100, 1), Ticks("b", true, 105, 0)));
            Assert.Equal(OccurrenceOrder.Before, ObservedOrder.Compare(Ticks("b", true, 100, 1), Ticks("b", true, 105, 1)));
        }

        [Fact]
        public void Compare_OrdersByDisjointObservedUtc_WhenAPrecisionBelowOneUnitSkipsTheTickRule()
        {
            var utcFirst = new[] { Noon, Noon.AddSeconds(1) };
            var utcSecond = new[] { Noon.AddSeconds(2), Noon.AddSeconds(3) };

            Assert.Equal(OccurrenceOrder.Before,
                ObservedOrder.Compare(Both(9000, 0, utcFirst[0], utcFirst[1]), Both(4000, 1, utcSecond[0], utcSecond[1])));
            Assert.Equal(OccurrenceOrder.After,
                ObservedOrder.Compare(Both(9000, -5, utcSecond[0], utcSecond[1]), Both(4000, 1, utcFirst[0], utcFirst[1])));
            Assert.Equal(OccurrenceOrder.Before,
                ObservedOrder.Compare(Both(4000, 1, utcFirst[0], utcFirst[1]), Both(9000, 0, utcSecond[0], utcSecond[1])));
            Assert.Equal(OccurrenceOrder.Unordered,
                ObservedOrder.Compare(Both(9000, 0, Noon, Noon.AddSeconds(2)), Both(4000, 1, Noon.AddSeconds(1), Noon.AddSeconds(3))));
        }

        [Fact]
        public void Compare_OrdersDisjointObservedUtcIntervals_WhenTicksCannotDecide()
        {
            var first = Utc(Noon, Noon.AddSeconds(1));
            var second = Utc(Noon.AddSeconds(2), Noon.AddSeconds(3));

            Assert.Equal(OccurrenceOrder.Before, ObservedOrder.Compare(first, second));
            Assert.Equal(OccurrenceOrder.After, ObservedOrder.Compare(second, first));
            Assert.Equal(OccurrenceOrder.Before,
                ObservedOrder.Compare(Utc(Noon, Noon.AddSeconds(1), shape: TimeShape.Point), Utc(Noon.AddSeconds(2), Noon.AddSeconds(3), shape: TimeShape.Point)));
            Assert.Equal(OccurrenceOrder.Before, ObservedOrder.Compare(Utc(Noon, Noon), Utc(Noon.AddTicks(1), Noon.AddTicks(1))));

            var offsetAfter = new DateTimeOffset(2026, 3, 1, 14, 0, 0, TimeSpan.FromHours(2));
            Assert.Equal(OccurrenceOrder.Before,
                ObservedOrder.Compare(Utc(offsetAfter.AddMinutes(-5), offsetAfter), Utc(Noon.AddMinutes(30), Noon.AddMinutes(31))));
            Assert.Equal(OccurrenceOrder.After,
                ObservedOrder.Compare(Utc(Noon.AddMinutes(30), Noon.AddMinutes(31)), Utc(offsetAfter.AddMinutes(-5), offsetAfter)));
        }

        [Fact]
        public void Compare_ReturnsUnordered_WhenUtcIntervalsTouchOverlapOrAreNotValid()
        {
            var first = Utc(Noon, Noon.AddSeconds(1));

            Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(first, Utc(Noon.AddSeconds(1), Noon.AddSeconds(2))));
            Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(Utc(Noon.AddSeconds(1), Noon.AddSeconds(2)), first));
            Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(first, Utc(Noon.AddMilliseconds(500), Noon.AddSeconds(2))));
            Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(first, first));
            Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(Utc(Noon, Noon), Utc(Noon, Noon)));

            var later = Utc(Noon.AddSeconds(5), Noon.AddSeconds(6));
            Assert.Equal(OccurrenceOrder.Before, ObservedOrder.Compare(first, later));
            Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(first, Utc(Noon.AddSeconds(6), Noon.AddSeconds(5))));
            Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(Utc(Noon.AddSeconds(1), Noon), later));
            Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(first, Utc(later.UtcBefore, later.UtcAfter, Disposition.Absent)));
            Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(first, Utc(later.UtcBefore, later.UtcAfter, Disposition.Unavailable)));
            Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(Utc(first.UtcBefore, first.UtcAfter, Disposition.Unavailable), later));
            Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(Utc(first.UtcBefore, first.UtcAfter, Disposition.Absent), later));
        }

        [Fact]
        public void Compare_PrefersTheTickOrder_AndFallsBackToUtc_WhenTicksAreWithinPrecision()
        {
            var utcBefore = Utc(Noon, Noon.AddSeconds(1));
            var utcAfter = Utc(Noon.AddSeconds(2), Noon.AddSeconds(3));

            Assert.Equal(OccurrenceOrder.Before,
                ObservedOrder.Compare(Both(1000, 1, utcAfter.UtcBefore, utcAfter.UtcAfter), Both(2000, 1, utcBefore.UtcBefore, utcBefore.UtcAfter)));
            Assert.Equal(OccurrenceOrder.Before,
                ObservedOrder.Compare(Both(1000, 10, utcBefore.UtcBefore, utcBefore.UtcAfter), Both(1005, 10, utcAfter.UtcBefore, utcAfter.UtcAfter)));
            Assert.Equal(OccurrenceOrder.After,
                ObservedOrder.Compare(Both(1000, 10, utcAfter.UtcBefore, utcAfter.UtcAfter), Both(1005, 10, utcBefore.UtcBefore, utcBefore.UtcAfter)));
            Assert.Equal(OccurrenceOrder.Unordered,
                ObservedOrder.Compare(Both(1000, 10, Noon, Noon.AddSeconds(5)), Both(1005, 10, Noon.AddSeconds(2), Noon.AddSeconds(3))));
        }
    }
}
