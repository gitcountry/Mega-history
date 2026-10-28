// ◆ The system clock with one explicitly armed timestamp failure, used to fail the sampler's first start without
//   replacing its time domain, cadence origin, timers or original execution cut.
using System;
using System.Threading;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    internal sealed class SeriesStartClock : TimeProvider
    {
        private int _failNext, _faults;
        internal int Faults { get { return Volatile.Read(ref _faults); } }
        internal void FailNextTimestamp() { Interlocked.Exchange(ref _failNext, 1); }
        public override long TimestampFrequency { get { return TimeProvider.System.TimestampFrequency; } }
        public override DateTimeOffset GetUtcNow() { return TimeProvider.System.GetUtcNow(); }
        public override long GetTimestamp()
        {
            if (Interlocked.Exchange(ref _failNext, 0) != 0)
            {
                Interlocked.Increment(ref _faults);
                throw new InvalidOperationException("the first series-start timestamp was unavailable");
            }
            return TimeProvider.System.GetTimestamp();
        }
        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
        {
            return TimeProvider.System.CreateTimer(callback, state, dueTime, period);
        }
    }
}
