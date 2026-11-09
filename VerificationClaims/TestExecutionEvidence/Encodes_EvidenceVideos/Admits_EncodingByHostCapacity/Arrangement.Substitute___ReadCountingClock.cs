//◆ Scope:        Places a lapse or stimulus at one selected timestamp reading for exclusion cases.
//◆ Best-known arts: deterministic clock fault injection.
//◇ Minimal sufficiency: one counted reading boundary; no timer scheduler.
using System;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity
{
    //◆ Invariant:    Time stands still until LapseAt, then every reading is one hour later. The action for a numbered
    //◆               read runs as it is taken. The clock and subject use no timer.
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

        internal void LapseAt(long read) { _lapseAt = read; }

        internal void At(long read, Action action)
        {
            _actAt = read;
            _action = action;
        }

        internal void Reset()
        {
            _lapseAt = long.MaxValue;
            _actAt = -1;
            _action = null;
        }
    }
}
