//◆ Scope: Owns autonomous live evidence and ending passes until foreground release and host retirement.
//◆ Best-known arts: explicit activity ownership; event-driven progress; nonblocking stop request.
//◇ Minimal sufficiency: one activity carries both duties without a second scheduler, watcher or queue.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal sealed class LifecycleProgress : ILifecycleProgress
    {
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Share one pace for diagnostic pulls and foreground join retries.
        //◇   Because:    Pace is independent of the execution deadline and collaborator budgets.
        private static readonly TimeSpan AdvancePace = TimeSpan.FromMilliseconds(250);
        private readonly TimeProvider _time;
        private readonly object _custody = new object();
        private readonly ManualResetEventSlim _idle = new ManualResetEventSlim(true);
        private ITimer _timer;
        private ILifecycleAdvance _owner;
        private bool _released;
        private bool _retired;
        private int _acting;

        internal LifecycleProgress(TimeProvider time)
        { _time = time; }

        //◆ Duty:
        //◆   Actor:      Progress owner.
        //◆   Do:         Keep the owner from the first request. Start or re-enable its one wake and return without
        //◆               waiting for the pass or its I/O.
        public void RequestAdvance(ILifecycleAdvance owner)
        {
            if (owner == null) return;
            ITimer timer;
            lock (_custody)
            {
                if (_retired || _released) return;
                if (_owner == null) _owner = owner;
                if (_timer == null)
                {
                    _timer = _time.CreateTimer(Wake, null, TimeSpan.Zero, Timeout.InfiniteTimeSpan);
                    return;
                }
                timer = _timer;
            }
            if (timer != null) timer.Change(TimeSpan.Zero, Timeout.InfiniteTimeSpan);
        }

        //◆ Duty:
        //◆   Actor:      Progress owner.
        //◆   Do:         Dispose the timer once and wait for admitted pass bodies. An Evidence append still acting
        //◆               keeps retirement owed.
        public RunRetireAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            ITimer timer;
            lock (_custody)
            {
                timer = _retired ? null : _timer;
                _retired = true;
                _timer = null;
            }
            if (timer != null) timer.Dispose();
            if (Joined(cut, cancellation)) return new RunRetireAnswer(RunRetireStatus.Retired);
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp, _time.GetTimestamp()),
                cancellation.IsCancellationRequested);
            return new RunRetireAnswer(end == CutEnd.Withdrawn
                ? RunRetireStatus.Cancelled : RunRetireStatus.Owed);
        }

        //◆ Duty:
        //◆   Actor:      Progress owner.
        //◆   Do:         Run one pass per wake outside the custody lock. Re-arm unless the pass reports observed
        //◆               foreground release. An empty live pass leaves the pace active.
        private void Wake(object state)
        {
            ILifecycleAdvance owner;
            lock (_custody)
            {
                if (_retired || _released || _owner == null) return;
                _acting++;
                _idle.Reset();
                owner = _owner;
            }
            bool released = false;
            try
            {
                LifecycleAdvanceAnswer advanced = owner.AdvanceLifecycle();
                released = advanced != null && advanced.Released;
            }
            finally
            {
                ITimer timer = null;
                lock (_custody)
                {
                    if (released) _released = true;
                    else timer = _retired ? null : _timer;
                    _acting--;
                    if (_acting == 0) _idle.Set();
                }
                if (timer != null) timer.Change(AdvancePace, Timeout.InfiniteTimeSpan);
            }
        }

        //◆ Invariant:    A lapsed cut or withdrawal permits only an immediate observation of the pass bodies’ idle
        //◆               signal.
        private bool Joined(MonotonicCut cut, CancellationToken cancellation)
        {
            TimeSpan elapsed = _time.GetElapsedTime(cut.EntryTimestamp, _time.GetTimestamp());
            if (cut.Lapsed(elapsed) || cancellation.IsCancellationRequested) return _idle.IsSet;
            try { return _idle.Wait(cut.Remaining(elapsed), cancellation); }
            catch (OperationCanceledException) { return _idle.IsSet; }
        }
    }
}
