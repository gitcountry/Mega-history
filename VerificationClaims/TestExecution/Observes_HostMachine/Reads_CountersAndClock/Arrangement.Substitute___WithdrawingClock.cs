// ◆ The system performance counter as a TimeProvider that withdraws the caller's token at a chosen monotonic reading.
using System;
using System.Diagnostics;
using System.Threading;

namespace Mega.Tests.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    // [Constraint] its timestamps are real counter readings, so a domain can still be named; at reading WithdrawAt it
    //   cancels Token before answering, which places a withdrawal exactly between the subject's native step before that
    //   check and the step after it. It decides no outcome.
    internal sealed class WithdrawingClock : TimeProvider, IDisposable
    {
        private readonly long _withdrawAt;
        private readonly CancellationTokenSource _withdrawal = new CancellationTokenSource();
        private long _readings;

        internal WithdrawingClock(long withdrawAt) { _withdrawAt = withdrawAt; }

        internal CancellationToken Token { get { return _withdrawal.Token; } }

        public override long TimestampFrequency { get { return Stopwatch.Frequency; } }

        public override long GetTimestamp()
        {
            if (Interlocked.Increment(ref _readings) == _withdrawAt) _withdrawal.Cancel();
            return Stopwatch.GetTimestamp();
        }

        public void Dispose() { _withdrawal.Dispose(); }
    }
}
