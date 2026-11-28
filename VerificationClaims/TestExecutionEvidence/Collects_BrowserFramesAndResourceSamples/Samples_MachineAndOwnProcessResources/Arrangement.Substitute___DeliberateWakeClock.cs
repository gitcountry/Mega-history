//◆ Scope: Provide a case-local clock whose single wake timer fires only when the case delivers it.
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    //◆ Scope:
    //◆   Covers:     A case-local clock, one timer and explicit wake delivery.
    //◆   Excludes:   Persisted coordinates, which the test reads from the separate observation port.
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Use a deliberate wake clock rather than the neutral silent timer.
    //◇   Because:    This case needs explicit delivery and recorded arming. Millisecond raw ticks differ from persisted
    //◇               100 ns units, exposing raw-timestamp cadence arithmetic.
    internal sealed class DeliberateWakeClock : TimeProvider
    {
        internal const long RawTicksPerSecond = 1000L;
        private readonly object _custody = new object();
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a nonzero raw origin.
        //◇   Because:    Default timestamps cannot pass as real observations.
        private long _timestamp = 4000000L;
        private DateTimeOffset _utc = new DateTimeOffset(2026, 10, 31, 18, 0, 0, TimeSpan.Zero);

        public override long TimestampFrequency { get { return RawTicksPerSecond; } }

        //◆ Scope:        Deliver one interleaved action before the next timestamp, outside the clock lock.
        internal Action BeforeNextTimestamp { get; set; }

        public override long GetTimestamp()
        {
            Action before;
            lock (_custody)
            {
                before = BeforeNextTimestamp;
                if (before == null) return _timestamp;
                BeforeNextTimestamp = null;
            }
            before();
            lock (_custody) { return _timestamp; }
        }

        public override DateTimeOffset GetUtcNow()
        { lock (_custody) { return _utc; } }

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
            //◆ Scope:        Run on the caller's thread after a disabling Change or Dispose takes effect.
            internal Action AfterDisable { get; set; }
            //◆ Scope:        Pauses one enabled Change after its scheduled firing can be delivered.
            internal Action AfterNextArm { get; set; }

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                if (Disposed) return false;
                DueTime = dueTime;
                Period = period;
                ChangeCount++;
                _enabled = dueTime != Timeout.InfiniteTimeSpan;
                if (!_enabled) AfterDisable?.Invoke();
                else
                {
                    Action after = AfterNextArm;
                    AfterNextArm = null;
                    after?.Invoke();
                }
                return true;
            }

            //◆ Invariant:    An enabled timer can deliver a deliberate wake. A disabled or disposed timer cannot.
            internal bool Fire()
            {
                if (Disposed || !_enabled) return false;
                Deliver();
                return true;
            }

            //◆ Scope:        Consumes one arm on a caller that is separate from Change, after the due time.
            internal bool FireOneShot()
            {
                if (Disposed || !_enabled) return false;
                _enabled = false;
                Deliver();
                return true;
            }

            //◆ Scope:        Delivers a normal wake or simulates a wake queued before disposal.
            internal void Deliver()
            { _callback(_state); }

            public void Dispose()
            {
                Disposals++;
                Disposed = true;
                _enabled = false;
                AfterDisable?.Invoke();
            }

            public ValueTask DisposeAsync()
            {
                Dispose();
                return default(ValueTask);
            }
        }
    }
}
