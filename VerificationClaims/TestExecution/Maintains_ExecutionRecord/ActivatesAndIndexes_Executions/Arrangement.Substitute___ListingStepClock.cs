// ◆ Per-case logical time that advances at each listing observation, optionally withdrawing that case's token.
using System;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    internal sealed class ListingStepClock : TimeProvider
    {
        private readonly Action<int> _onReading;
        internal ListingStepClock(Action<int> onReading) { _onReading = onReading; }
        internal int Readings { get; private set; }
        public override long TimestampFrequency { get { return TimeSpan.TicksPerSecond; } }
        public override long GetTimestamp()
        {
            Readings++;
            if (_onReading != null) _onReading(Readings);
            return Readings * TimeSpan.TicksPerSecond;
        }
    }
}
