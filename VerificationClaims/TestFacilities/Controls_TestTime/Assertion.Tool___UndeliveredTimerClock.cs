//◆ Scope: Calibrates the test clock and its deliberately undelivered callbacks.
//◆ Best-known arts: positive and negative calibration; controlled time.
//◇ Minimal sufficiency: The firing control distinguishes silence from a timer that was never armed.
using System;
using System.Threading;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Mega.Tests.TestFacilities.Controls_TestTime
{
    public sealed class UndeliveredTimerClockToolTest
    {
        [Fact]
        public void UndeliveredTimerClock_NeverFiresArmedTimer_WhenTimeAdvances()
        {
            var clock = new UndeliveredTimerClock();
            int fired = 0;
            using (clock.CreateTimer(_ => Interlocked.Increment(ref fired), null, TimeSpan.FromSeconds(1), Timeout.InfiniteTimeSpan))
            {
                clock.Advance(TimeSpan.FromSeconds(30));
                Assert.Equal(0, Volatile.Read(ref fired));
                Assert.Equal(1, clock.ArmedTimers);
            }
        }

        [Fact]
        public void UndeliveredTimerClock_ReadingsMoveOnlyWhenTheTestMovesThem()
        {
            var clock = new UndeliveredTimerClock();
            long start = clock.GetTimestamp();
            DateTimeOffset utc = clock.GetUtcNow();
            Assert.Equal(TimeSpan.Zero, clock.GetElapsedTime(start));
            clock.Advance(TimeSpan.FromMilliseconds(1500));
            Assert.Equal(TimeSpan.FromMilliseconds(1500), clock.GetElapsedTime(start));
            Assert.Equal(utc + TimeSpan.FromMilliseconds(1500), clock.GetUtcNow());
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Arm the same callback on a plain FakeTimeProvider.
        //◇   Because:    It fires at the due time, distinguishing silent delivery from an unarmed timer.
        [Fact]
        public void FakeTimeProvider_FiresTheSameArming_WhenDueTimeIsReached()
        {
            var clock = new FakeTimeProvider();
            int fired = 0;
            using (clock.CreateTimer(_ => Interlocked.Increment(ref fired), null, TimeSpan.FromSeconds(1), Timeout.InfiniteTimeSpan))
            {
                clock.Advance(TimeSpan.FromMilliseconds(999));
                Assert.Equal(0, Volatile.Read(ref fired));
                clock.Advance(TimeSpan.FromMilliseconds(1));
                Assert.Equal(1, Volatile.Read(ref fired));
            }
        }

        [Fact]
        public void UndeliveredTimerClock_RefusesMissingCallback()
        {
            Assert.Throws<ArgumentNullException>(() => new UndeliveredTimerClock().CreateTimer(null, null, TimeSpan.Zero, Timeout.InfiniteTimeSpan));
        }
    }
}
