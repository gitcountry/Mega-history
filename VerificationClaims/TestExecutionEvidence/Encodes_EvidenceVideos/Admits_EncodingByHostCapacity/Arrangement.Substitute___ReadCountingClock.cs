//◆ Places a lapse or stimulus at one selected timestamp reading for exclusion cases.
//◆ Best-known arts: deterministic clock fault injection.
//◇ Minimal sufficiency: one counted reading boundary; no timer scheduler.
using System;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity
{
    //◆ Time stands still except that from read LapseAt onward every reading is one hour later, and the
    //◆  action registered for read n runs as that read is taken. No timer exists here; the exclusion creates none.
    internal sealed class ReadCountingClock : TimeProvider
    {
        private static readonly long Hour = TimeSpan.FromHours(1).Ticks;
        private long _lapseAt = long.MaxValue;
        private long _actAt = -1;
        private Action _action;

        internal long Reads { get; private set; }

        public override long TimestampFrequency { get { return TimeSpan.TicksPerSecond; } }

        public override long GetTimestamp()
        {
            long read = Reads++;
            if (read == _actAt)
            {
                Action action = _action;
                _actAt = -1;
                _action = null;
                action();
            }
            return read >= _lapseAt ? Hour : 0;
        }

        //◆ Reading `read` and every later one fall one hour after a cut stamped earlier.
        internal void LapseAt(long read) { _lapseAt = read; }

        internal void At(long read, Action action)
        {
            _actAt = read;
            _action = action;
        }

        //◆ Readings return to the cut's own instant, for the next call's own arrangement.
        internal void Reset()
        {
            _lapseAt = long.MaxValue;
            _actAt = -1;
            _action = null;
        }
    }
}
