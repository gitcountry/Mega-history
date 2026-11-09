//◆ Scope:        Hold one elapsed-time read so retirement can precede stream binding.
//◆ Best-known arts: deterministic rendezvous; controlled time.
//◇ Minimal sufficiency: One held reading avoids sleep-based race selection.
using System;
using System.Threading;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions
{
    //◆ Invariant:    Controlled time only. The held read returns the current tick after release. No timer runs.
    internal sealed class HeldTimestampClock : TimeProvider, IDisposable
    {
        internal static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(10);
        private readonly ManualResetEventSlim _entered = new ManualResetEventSlim(false);
        private readonly ManualResetEventSlim _release = new ManualResetEventSlim(false);
        private long _stamp = 1000;
        private int _armed;
        private int _everArmed;
        private int _enteredOn;

        public override long TimestampFrequency { get { return TimeSpan.TicksPerSecond; } }
        internal long Stamp { get { return Interlocked.Read(ref _stamp); } }
        internal int EnteredOn { get { return Volatile.Read(ref _enteredOn); } }
        internal bool Released { get { return _release.IsSet; } }

        internal void Arm()
        {
            if (Interlocked.Exchange(ref _everArmed, 1) != 0) throw new InvalidOperationException("this clock already held its read");
            Volatile.Write(ref _armed, 1);
        }

        internal void AwaitEntry()
        {
            if (!_entered.Wait(Watchdog)) throw new TimeoutException("the actual start elapsed read was not entered");
        }

        internal void Advance(TimeSpan by) { Interlocked.Add(ref _stamp, by.Ticks); }
        internal void Release() { _release.Set(); }

        public override long GetTimestamp()
        {
            if (Interlocked.Exchange(ref _armed, 0) != 0)
            {
                Volatile.Write(ref _enteredOn, Thread.CurrentThread.ManagedThreadId);
                _entered.Set();
                if (!_release.Wait(Watchdog)) throw new TimeoutException("the held start read was not released");
            }
            return Interlocked.Read(ref _stamp);
        }

        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
        {
            throw new InvalidOperationException("frame binding and delivery must not create a clock timer");
        }

        public void Dispose()
        {
            _entered.Dispose();
            _release.Dispose();
        }
    }
}
