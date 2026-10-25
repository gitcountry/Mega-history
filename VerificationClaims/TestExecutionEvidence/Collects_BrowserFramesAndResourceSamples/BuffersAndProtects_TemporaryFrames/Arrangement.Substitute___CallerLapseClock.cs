// ◆ A clock whose readings lapse the cut only for the calling test thread, while the store's worker thread stays
//   admitted and can be held at an exact admission step: a late call that genuinely completes.
using System;
using System.Threading;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    // [Constraint] Worker readings are always 0 (admitted). At the worker's `holdAt` admission step the clock marks
    //   the caller lapsed and holds that worker until Release, at most 20 s (then HoldTimedOut). Caller readings are 0
    //   until marked, then one hour; the caller's bounded wait wakes on its own interval and answers Unfinished.
    internal sealed class CallerLapseClock : TimeProvider
    {
        private static readonly TimeSpan HoldBound = TimeSpan.FromSeconds(20);
        private readonly int _caller = Thread.CurrentThread.ManagedThreadId;
        private readonly int _holdAt;
        private readonly ManualResetEventSlim _held = new ManualResetEventSlim(false);
        private readonly ManualResetEventSlim _release = new ManualResetEventSlim(false);
        private int _readings;
        private volatile bool _lapsed;

        internal CallerLapseClock(int holdAt)
        {
            _holdAt = holdAt;
        }

        internal bool HoldTimedOut { get; private set; }

        public override long TimestampFrequency
        {
            get { return TimeSpan.TicksPerSecond; }
        }

        internal bool WaitHeld(TimeSpan bound)
        {
            return _held.Wait(bound);
        }

        internal void Release()
        {
            _release.Set();
        }

        public override long GetTimestamp()
        {
            if (Thread.CurrentThread.ManagedThreadId == _caller) return _lapsed ? TimeSpan.TicksPerHour : 0;
            if (Interlocked.Increment(ref _readings) == _holdAt)
            {
                _lapsed = true;
                _held.Set();
                if (!_release.Wait(HoldBound)) HoldTimedOut = true;
            }
            return 0;
        }
    }
}
