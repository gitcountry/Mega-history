// ◆ A controlled clock whose every timestamp read returns the current reading and then moves it on by one step, for
//   schedules that place a cut's lapse between named reads of one call.
using System;
using System.Threading;

namespace Mega.Tests.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority
{
    // [Constraint] Read n (from 0) returns n steps; elapsed-time questions are one read each. No timer is supported.
    internal sealed class SteppingClock : TimeProvider
    {
        private readonly long _step;
        private long _reads;

        internal SteppingClock(TimeSpan step)
        {
            _step = step.Ticks;
        }

        internal long Reads { get { return Interlocked.Read(ref _reads); } }

        public override long TimestampFrequency { get { return TimeSpan.TicksPerSecond; } }

        public override long GetTimestamp()
        {
            return (Interlocked.Increment(ref _reads) - 1) * _step;
        }

        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
        {
            throw new NotSupportedException("the stepping clock arms no timer");
        }
    }
}
