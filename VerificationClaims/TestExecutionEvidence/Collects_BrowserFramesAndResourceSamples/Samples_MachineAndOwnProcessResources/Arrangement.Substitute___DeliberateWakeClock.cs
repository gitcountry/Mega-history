//◆ Supplies one case-local clock whose single wake timer is delivered only when the case decides to deliver it.
//◆ Best-known arts: injected time; deterministic callback delivery; recorded arming requests.
//◇ Minimal sufficiency: the pinned TimeProvider abstraction already models this; no scheduler library is added.
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    //◆ Neutral mechanics only: it holds no product knowledge and each case owns its own instance.
    //◆ Its raw tick is one millisecond, deliberately not the persisted 100 ns unit: a subject that subtracted raw
    //◆ timestamps instead of asking this provider for elapsed time would read every cadence 10 000 times wrong and
    //◆ fail these cases. That differing unit is not itself a check that no raw timestamp reaches a persisted
    //◆ coordinate; the cases establish that separately, by asserting each persisted observation is the very reading
    //◆ its port returned.
    //◆ It admits exactly one timer, because this series owns exactly one wake; a second arming fails the case here
    //◆ rather than being quietly delivered.
    //◇ This is why the existing neutral Controls_TestTime clock is not reused: that facility's timers are silent by
    //◇ design, and these cases must also deliver a chosen wake and read back what the owner asked to be armed.
    internal sealed class DeliberateWakeClock : TimeProvider
    {
        //◆ One raw tick is one millisecond, so raw ticks and persisted 100 ns units differ by 10 000.
        internal const long RawTicksPerSecond = 1000L;
        private readonly object _custody = new object();
        //◆ A nonzero origin, so a body that stamped zero or default cannot match a real reading.
        private long _timestamp = 4000000L;
        private DateTimeOffset _utc = new DateTimeOffset(2026, 10, 31, 18, 0, 0, TimeSpan.Zero);

        public override long TimestampFrequency { get { return RawTicksPerSecond; } }

        public override long GetTimestamp()
        { lock (_custody) { return _timestamp; } }

        public override DateTimeOffset GetUtcNow()
        { lock (_custody) { return _utc; } }

        //◆ The one wake timer the series armed, or absent before it armed one.
        internal WakeTimer ArmedWake { get; private set; }

        internal void Advance(TimeSpan by)
        {
            lock (_custody)
            {
                _timestamp += by.Ticks / (TimeSpan.TicksPerSecond / RawTicksPerSecond);
                _utc = _utc.Add(by);
            }
        }

        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
        {
            if (callback == null) throw new ArgumentNullException(nameof(callback));
            WakeTimer armed;
            lock (_custody)
            {
                if (ArmedWake != null)
                    throw new InvalidOperationException("the series armed a second timer; it owns exactly one wake");
                ArmedWake = new WakeTimer(callback, state);
                armed = ArmedWake;
            }
            armed.Change(dueTime, period);
            return armed;
        }

        //◆ Retains exactly what its owner asked for, so an owner that rearms at a hot interval, gives its timer a
        //◆ period of its own, or stops rearming is visible instead of being hidden behind an eventual fire.
        internal sealed class WakeTimer : ITimer
        {
            private readonly TimerCallback _callback;
            private readonly object _state;
            private bool _enabled;

            internal WakeTimer(TimerCallback callback, object state)
            { _callback = callback; _state = state; }

            internal bool Disposed { get; private set; }
            internal int Disposals { get; private set; }
            internal TimeSpan DueTime { get; private set; }
            internal TimeSpan Period { get; private set; }
            internal int ChangeCount { get; private set; }

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                if (Disposed) return false;
                DueTime = dueTime;
                Period = period;
                ChangeCount++;
                _enabled = dueTime != Timeout.InfiniteTimeSpan;
                return true;
            }

            //◆ Deliver one wake on the calling thread exactly as an enabled timer would, and nothing at all from a
            //◆ disabled or disposed one, which is how an undelivered wake is arranged.
            internal bool Fire()
            {
                if (Disposed || !_enabled) return false;
                Deliver();
                return true;
            }

            //◆ Deliver one wake whatever this timer's state, as the platform may for a callback already queued when
            //◆ Dispose returned. This is the late-callback stimulus, never normal arming.
            internal void Deliver()
            { _callback(_state); }

            public void Dispose()
            {
                Disposals++;
                Disposed = true;
                _enabled = false;
            }

            public ValueTask DisposeAsync()
            {
                Dispose();
                return default(ValueTask);
            }
        }
    }
}
