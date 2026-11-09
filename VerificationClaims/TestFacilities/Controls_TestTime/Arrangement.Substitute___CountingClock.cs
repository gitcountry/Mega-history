//◆ Places a lapse or outside stimulus at one counted timestamp reading.
//◆ Best-known arts: deterministic clock fault injection.
//◇ Minimal sufficiency: one controlled threshold and step callback; no background timer.
using System;
using System.Threading;

namespace Mega.Tests.TestFacilities.Controls_TestTime
{
    //◆ reading n (1-based) is lapsed when n > LapseAfter; the lapsed timestamp is one hour past 0, beyond
    //◆  any cut a case stamps at 0. The stimulus runs once, inside reading StimulusAt, before it returns.
    public sealed class CountingClock : TimeProvider
    {
        public const long Never = long.MaxValue;

        private readonly long _lapseAfter;
        private readonly long _stimulusAt;
        private readonly Action _stimulus;
        private long _readings;

        public CountingClock(long lapseAfter) : this(lapseAfter, 0, null) { }

        public CountingClock(long lapseAfter, long stimulusAt, Action stimulus)
        {
            _lapseAfter = lapseAfter;
            _stimulusAt = stimulusAt;
            _stimulus = stimulus;
        }

        public long Readings { get { return Interlocked.Read(ref _readings); } }

        public override long GetTimestamp()
        {
            long reading = Interlocked.Increment(ref _readings);
            if (reading == _stimulusAt && _stimulus != null) _stimulus();
            return reading > _lapseAfter ? TimestampFrequency * 3600 : 0;
        }
    }
}
