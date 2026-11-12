//◆ Scope: Advances encoder-check time when a case moves it, from any thread, including one armed read-triggered step.
//◆ Best-known arts: manual clock injection; deterministic timing.
//◇ Minimal sufficiency: no timer or background scheduler.
using System;
using System.Threading;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    //◆ Invariant:    Timestamps are 100 ns units from zero. Neither the clock nor the subject creates a timer.
    internal sealed class ManualClock : TimeProvider
    {
        private readonly object _gate = new object();
        private long _ticks;
        private TimeSpan _armed;
        private bool _armedPending;

        public override long TimestampFrequency { get { return TimeSpan.TicksPerSecond; } }

        public override long GetTimestamp()
        {
            long value = Interlocked.Read(ref _ticks);
            TimeSpan due;
            lock (_gate)
            {
                if (!_armedPending) return value;
                due = _armed;
                _armedPending = false;
            }
            Interlocked.Add(ref _ticks, due.Ticks);
            return value;
        }

        internal void Advance(TimeSpan by) { Interlocked.Add(ref _ticks, by.Ticks); }

        //◆ Invariant:    One pending advance fires after the read that observes it returns, never before. It is
        //◆               consumed by exactly one read.
        internal void ArmAfterNextRead(TimeSpan by)
        {
            lock (_gate) { _armed = by; _armedPending = true; }
        }
    }
}
