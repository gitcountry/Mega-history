// ◆ A clock that never moves for the calling test thread and lets a case end the cut at an exact native step of the
//   store's worker thread, with a test action run at that step.
using System;
using System.Threading;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    // [Constraint] Readings on the constructing thread are always 0, so the caller's wait never lapses by itself. Each
    //   reading on any other thread is that thread's next admission step (1-based): `step` sees its ordinal, may act
    //   (open a holder handle, remove a directory) and answers whether the cut has lapsed from then on (one hour).
    internal sealed class WorkerStepClock : TimeProvider
    {
        private readonly int _caller = Thread.CurrentThread.ManagedThreadId;
        private readonly Func<int, bool> _step;
        private readonly object _gate = new object();
        private int _readings;
        private bool _lapsed;

        internal WorkerStepClock(Func<int, bool> step)
        {
            _step = step;
        }

        internal int WorkerReadings
        {
            get { lock (_gate) return _readings; }
        }

        public override long TimestampFrequency
        {
            get { return TimeSpan.TicksPerSecond; }
        }

        public override long GetTimestamp()
        {
            if (Thread.CurrentThread.ManagedThreadId == _caller) return 0;
            lock (_gate)
            {
                _readings++;
                if (!_lapsed && _step(_readings)) _lapsed = true;
                return _lapsed ? TimeSpan.TicksPerHour : 0;
            }
        }
    }
}
