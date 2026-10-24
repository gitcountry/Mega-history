// ◆ Unit cases for MonotonicCut: lapse at the bound, remaining time, elapsed-first end precedence and the timer wake
//   interval, with elapsed time read from a controlled TimeProvider.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.SharedPrimitives.Calculates_MonotonicCuts
{
    public sealed class TimingUnitTest
    {
        private static readonly TimeSpan Bound = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan Tick = TimeSpan.FromTicks(1);

        [Fact]
        public void Lapsed_IsTrue_ExactlyFromTheBound()
        {
            var clock = new UndeliveredTimerClock();
            clock.Advance(TimeSpan.FromHours(3));
            var cut = new MonotonicCut(clock.GetTimestamp(), Bound);

            Assert.False(cut.Lapsed(clock.GetElapsedTime(cut.EntryTimestamp)));
            clock.Advance(TimeSpan.FromMilliseconds(4999));
            Assert.Equal(TimeSpan.FromMilliseconds(4999), clock.GetElapsedTime(cut.EntryTimestamp));
            Assert.False(cut.Lapsed(clock.GetElapsedTime(cut.EntryTimestamp)));
            clock.Advance(TimeSpan.FromMilliseconds(1));
            Assert.Equal(Bound, clock.GetElapsedTime(cut.EntryTimestamp));
            Assert.True(cut.Lapsed(clock.GetElapsedTime(cut.EntryTimestamp)));
            clock.Advance(TimeSpan.FromMilliseconds(1));
            Assert.True(cut.Lapsed(clock.GetElapsedTime(cut.EntryTimestamp)));

            Assert.False(cut.Lapsed(Bound - Tick));
            Assert.True(cut.Lapsed(Bound));
            Assert.True(cut.Lapsed(Bound + Tick));
            Assert.True(cut.Lapsed(TimeSpan.MaxValue));

            var late = new MonotonicCut(long.MaxValue, Bound);
            Assert.False(late.Lapsed(Bound - Tick));
            Assert.True(late.Lapsed(Bound));
            Assert.False(new MonotonicCut(0, Bound).Lapsed(TimeSpan.Zero));
        }

        [Fact]
        public void Lapsed_CountsNegativeElapsedAsZero()
        {
            var cut = new MonotonicCut(0, Bound);

            Assert.False(cut.Lapsed(-Tick));
            Assert.False(cut.Lapsed(-Bound));
            Assert.False(cut.Lapsed(TimeSpan.MinValue));
            Assert.True(new MonotonicCut(0, TimeSpan.Zero).Lapsed(-Tick));
            Assert.True(new MonotonicCut(0, TimeSpan.Zero).Lapsed(TimeSpan.MinValue));
        }

        [Fact]
        public void Lapsed_IsImmediate_WhenBoundIsNotPositive()
        {
            var zero = new MonotonicCut(0, TimeSpan.Zero);
            var negative = new MonotonicCut(0, -Bound);

            Assert.True(zero.Lapsed(TimeSpan.Zero));
            Assert.True(zero.Lapsed(Tick));
            Assert.True(negative.Lapsed(TimeSpan.Zero));
            Assert.True(negative.Lapsed(-Tick));
            Assert.True(negative.Lapsed(-Bound));
            Assert.True(negative.Lapsed(-Bound - Bound));
            Assert.True(negative.Lapsed(TimeSpan.MinValue));
            Assert.True(new MonotonicCut(0, TimeSpan.MinValue).Lapsed(TimeSpan.MinValue));
            Assert.Equal(CutEnd.Expired, zero.End(TimeSpan.Zero, false));
            Assert.Equal(CutEnd.Expired, zero.End(TimeSpan.Zero, true));
            Assert.Equal(CutEnd.Expired, negative.End(TimeSpan.MinValue, true));
        }

        [Fact]
        public void Remaining_CountsDownAndNeverGoesNegative()
        {
            var clock = new UndeliveredTimerClock();
            var cut = new MonotonicCut(clock.GetTimestamp(), Bound);

            Assert.Equal(Bound, cut.Remaining(clock.GetElapsedTime(cut.EntryTimestamp)));
            clock.Advance(TimeSpan.FromSeconds(2));
            Assert.Equal(TimeSpan.FromSeconds(3), cut.Remaining(clock.GetElapsedTime(cut.EntryTimestamp)));
            clock.Advance(TimeSpan.FromMilliseconds(2999));
            Assert.Equal(TimeSpan.FromMilliseconds(1), cut.Remaining(clock.GetElapsedTime(cut.EntryTimestamp)));
            clock.Advance(TimeSpan.FromMilliseconds(1));
            Assert.Equal(TimeSpan.Zero, cut.Remaining(clock.GetElapsedTime(cut.EntryTimestamp)));
            clock.Advance(TimeSpan.FromSeconds(30));
            Assert.Equal(TimeSpan.Zero, cut.Remaining(clock.GetElapsedTime(cut.EntryTimestamp)));

            Assert.Equal(Tick, cut.Remaining(Bound - Tick));
            Assert.Equal(TimeSpan.Zero, cut.Remaining(Bound));
            Assert.Equal(TimeSpan.Zero, cut.Remaining(Bound + Tick));
            Assert.Equal(TimeSpan.Zero, cut.Remaining(TimeSpan.MaxValue));
            Assert.Equal(Bound, cut.Remaining(TimeSpan.Zero));
        }

        [Fact]
        public void Remaining_NeverExceedsBound_WhenElapsedIsNegativeOrAtAnExtreme()
        {
            var cut = new MonotonicCut(0, Bound);
            Assert.Equal(Bound, cut.Remaining(-Tick));
            Assert.Equal(Bound, cut.Remaining(TimeSpan.MinValue));

            var huge = new MonotonicCut(0, TimeSpan.MaxValue);
            Assert.Equal(TimeSpan.MaxValue, huge.Remaining(TimeSpan.MinValue));
            Assert.Equal(TimeSpan.MaxValue - TimeSpan.FromSeconds(1), huge.Remaining(TimeSpan.FromSeconds(1)));
            Assert.Equal(TimeSpan.Zero, huge.Remaining(TimeSpan.MaxValue));
        }

        [Fact]
        public void Remaining_IsZero_WhenBoundIsNotPositive()
        {
            Assert.Equal(TimeSpan.Zero, new MonotonicCut(0, TimeSpan.Zero).Remaining(TimeSpan.Zero));
            Assert.Equal(TimeSpan.Zero, new MonotonicCut(0, -Bound).Remaining(TimeSpan.Zero));
            Assert.Equal(TimeSpan.Zero, new MonotonicCut(0, -Bound).Remaining(-Bound - Bound));
            Assert.Equal(TimeSpan.Zero, new MonotonicCut(0, -Bound).Remaining(TimeSpan.MinValue));
            Assert.Equal(TimeSpan.Zero, new MonotonicCut(0, TimeSpan.MinValue).Remaining(TimeSpan.MinValue));
        }

        // [Constraint] Both happened: the lapse is reported, whatever the token says.
        [Fact]
        public void End_ReadsElapsedTimeBeforeCancellation()
        {
            var cut = new MonotonicCut(0, Bound);

            Assert.Equal(CutEnd.None, cut.End(TimeSpan.Zero, false));
            Assert.Equal(CutEnd.None, cut.End(Bound - Tick, false));
            Assert.Equal(CutEnd.Withdrawn, cut.End(TimeSpan.Zero, true));
            Assert.Equal(CutEnd.Withdrawn, cut.End(Bound - Tick, true));
            Assert.Equal(CutEnd.Expired, cut.End(Bound, false));
            Assert.Equal(CutEnd.Expired, cut.End(Bound + TimeSpan.FromSeconds(1), false));

            Assert.Equal(CutEnd.Expired, cut.End(Bound, true));
            Assert.Equal(CutEnd.Expired, cut.End(Bound + Tick, true));
            Assert.Equal(CutEnd.Expired, cut.End(TimeSpan.MaxValue, true));
        }

        [Fact]
        public void ArmInterval_IsFinitePositiveAndRoundedUpToWholeMilliseconds()
        {
            var ms = TimeSpan.FromMilliseconds(1);

            Assert.Equal(ms, MonotonicCut.ArmInterval(ms));
            Assert.Equal(TimeSpan.FromMilliseconds(2), MonotonicCut.ArmInterval(ms + Tick));
            Assert.Equal(TimeSpan.FromMilliseconds(3), MonotonicCut.ArmInterval(TimeSpan.FromTicks(25000)));
            Assert.Equal(TimeSpan.FromMilliseconds(3), MonotonicCut.ArmInterval(TimeSpan.FromTicks(30000)));
            Assert.Equal(TimeSpan.FromMilliseconds(30), MonotonicCut.ArmInterval(TimeSpan.FromTicks(290001)));
            Assert.Equal(ms, MonotonicCut.ArmInterval(Tick));
            Assert.Equal(ms, MonotonicCut.ArmInterval(TimeSpan.FromTicks(9999)));
            Assert.Equal(TimeSpan.FromSeconds(10), MonotonicCut.ArmInterval(TimeSpan.FromSeconds(10)));

            for (long ticks = 1; ticks <= 50000; ticks += 7)
            {
                TimeSpan armed = MonotonicCut.ArmInterval(TimeSpan.FromTicks(ticks));
                Assert.Equal(0, armed.Ticks % TimeSpan.TicksPerMillisecond);
                Assert.True(armed.Ticks >= ticks, "never earlier than wanted: " + ticks);
                Assert.True(armed.Ticks - ticks < TimeSpan.TicksPerMillisecond, "rounded up: " + ticks);
            }
        }

        [Fact]
        public void ArmInterval_IsOneMillisecond_WhenWantIsNotPositive()
        {
            var ms = TimeSpan.FromMilliseconds(1);

            Assert.Equal(ms, MonotonicCut.ArmInterval(TimeSpan.Zero));
            Assert.Equal(ms, MonotonicCut.ArmInterval(-Tick));
            Assert.Equal(ms, MonotonicCut.ArmInterval(-TimeSpan.FromSeconds(1)));
            Assert.Equal(ms, MonotonicCut.ArmInterval(TimeSpan.MinValue));
            Assert.Equal(ms, MonotonicCut.ArmInterval(Timeout.InfiniteTimeSpan));
            using (new Timer(_ => { }, null, MonotonicCut.ArmInterval(TimeSpan.Zero), Timeout.InfiniteTimeSpan)) { }
        }

        [Fact]
        public void ArmInterval_IsCappedAtTheTimerMaximum_WhenWantExceedsIt()
        {
            var ms = TimeSpan.FromMilliseconds(1);
            const long TimerMaximumMilliseconds = 4294967294L;
            var cap = TimeSpan.FromMilliseconds(TimerMaximumMilliseconds);

            Assert.Equal(cap - ms, MonotonicCut.ArmInterval(cap - ms));
            Assert.Equal(cap, MonotonicCut.ArmInterval(cap));
            Assert.Equal(cap, MonotonicCut.ArmInterval(cap + Tick));
            Assert.Equal(cap, MonotonicCut.ArmInterval(cap + ms));
            Assert.Equal(cap, MonotonicCut.ArmInterval(TimeSpan.FromDays(100)));
            Assert.Equal(cap, MonotonicCut.ArmInterval(TimeSpan.MaxValue));

            using (new Timer(_ => { }, null, MonotonicCut.ArmInterval(TimeSpan.MaxValue), Timeout.InfiniteTimeSpan)) { }
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new Timer(_ => { }, null, cap + ms, Timeout.InfiniteTimeSpan));
        }
    }
}
