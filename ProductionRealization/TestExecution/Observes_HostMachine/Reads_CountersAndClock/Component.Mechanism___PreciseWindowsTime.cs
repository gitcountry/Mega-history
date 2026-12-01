//◆ Scope: Reads precise Windows UTC and preserves the supplied provider's timestamp and timer behavior.
using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    internal sealed class PreciseWindowsTime : TimeProvider
    {
        private readonly TimeProvider _system;

        internal PreciseWindowsTime(TimeProvider system)
        {
            _system = system ?? throw new ArgumentNullException(nameof(system));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Read UTC from the precise Windows clock.
        //◇   Because:    Coarse Framework UTC can precede an exit that Windows has already stamped.
        public override DateTimeOffset GetUtcNow()
        {
            GetSystemTimePreciseAsFileTime(out long stamp);
            return new DateTimeOffset(DateTime.FromFileTimeUtc(stamp));
        }

        public override long GetTimestamp() { return _system.GetTimestamp(); }

        public override long TimestampFrequency { get { return _system.TimestampFrequency; } }

        public override TimeZoneInfo LocalTimeZone { get { return _system.LocalTimeZone; } }

        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
        {
            return _system.CreateTimer(callback, state, dueTime, period);
        }

        [DllImport("kernel32.dll", ExactSpelling = true)]
        private static extern void GetSystemTimePreciseAsFileTime(out long stamp);
    }
}
