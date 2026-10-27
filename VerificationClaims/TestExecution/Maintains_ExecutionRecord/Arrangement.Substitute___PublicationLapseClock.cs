// ◆ Logical clock for the lost-reply case: readings move only when the case moves them, except that once armed it jumps
//   at the first reading taken after a written temporary head file has gone (renamed over the head), then disarms.
using System;
using System.IO;
using System.Threading;
using Mega.Tests.TestFacilities.Controls_TestTime;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord
{
    // [Constraint] it decides no outcome: it places one jump of logical time at the first elapsed reading after the
    //   publication's rename has landed, observed only as the written temporary head no longer being present. It
    //   knows the box's temporary-head file name only. Timers are never delivered (UndeliveredTimerClock).
    internal sealed class PublicationLapseClock : TimeProvider
    {
        private readonly UndeliveredTimerClock _timers = new UndeliveredTimerClock();
        private readonly object _sync = new object();
        private long _now = 1000;
        private string _temporaryHead;
        private TimeSpan _jump;
        private bool _written;

        internal int Lapses { get; private set; }

        internal void Advance(TimeSpan by) { lock (_sync) _now += (long)(by.TotalSeconds * TimestampFrequency); }

        // [Constraint] arms one jump of `jump` for the publication that writes and then renames `temporaryHead`.
        internal void ArmLapseAfterPublication(string temporaryHead, TimeSpan jump)
        {
            lock (_sync) { _temporaryHead = temporaryHead; _jump = jump; _written = false; }
        }

        public override long GetTimestamp()
        {
            lock (_sync)
            {
                if (_temporaryHead != null)
                {
                    var file = new FileInfo(_temporaryHead);
                    if (file.Exists && file.Length > 0) _written = true;
                    else if (_written && !file.Exists)
                    {
                        _now += (long)(_jump.TotalSeconds * TimestampFrequency);
                        _temporaryHead = null;
                        Lapses++;
                    }
                }
                return _now;
            }
        }

        public override DateTimeOffset GetUtcNow() { return _timers.GetUtcNow(); }

        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period) { return _timers.CreateTimer(callback, state, dueTime, period); }
    }
}
