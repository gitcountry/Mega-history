// ◆ A controlled clock whose every timestamp read returns the current reading and then moves it on by one step, with
//   scripted stimuli at chosen reads, for schedules that place a lapse or a withdrawal on a named admission check.
using System;
using System.Collections.Generic;
using System.Threading;

namespace Mega.Tests.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority
{
    // [Constraint] Read n (from 0) returns n steps plus every jump so far; a stimulus registered for read n runs
    //   before that read's value is formed, so the check taking read n already sees it. Elapsed-time questions are
    //   one read each. No timer is supported.
    internal sealed class SteppingClock : TimeProvider
    {
        private readonly long _step;
        private readonly Dictionary<long, Action> _stimuli = new Dictionary<long, Action>();
        private long _reads;
        private long _jumped;

        internal SteppingClock(TimeSpan step)
        {
            _step = step.Ticks;
        }

        internal long Reads { get { return Interlocked.Read(ref _reads); } }

        internal void At(long read, Action stimulus)
        {
            lock (_stimuli) _stimuli[read] = stimulus;
        }

        // [Constraint] Lapses any cut of at most a day from read `read` on.
        internal void LapseAt(long read)
        {
            At(read, () => Interlocked.Add(ref _jumped, TimeSpan.FromDays(1).Ticks));
        }

        public override long TimestampFrequency { get { return TimeSpan.TicksPerSecond; } }

        public override long GetTimestamp()
        {
            long read = Interlocked.Increment(ref _reads) - 1;
            Action stimulus;
            lock (_stimuli)
            {
                if (_stimuli.TryGetValue(read, out stimulus)) _stimuli.Remove(read);
            }
            if (stimulus != null) stimulus();
            return read * _step + Interlocked.Read(ref _jumped);
        }

        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
        {
            throw new NotSupportedException("the stepping clock arms no timer");
        }
    }
}
