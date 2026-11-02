//◆ Own this execution's autonomous passes: the live evidence drain, then ending, joined before the host exits.
//◆ Best-known arts: explicit activity ownership; event-driven progress; nonblocking stop request.
//◇ Minimal sufficiency: one activity carries both duties without a second scheduler, watcher or queue.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal sealed class LifecycleProgress : ILifecycleProgress
    {
        //◆ The owned pace between two autonomous passes. It bounds how often this one activity retries an owed
        //◆ foreground join and how often it pulls the browser's retained diagnostics; it is neither a product
        //◆ deadline nor a budget for any collaborator's own work, and it is deliberately the single existing
        //◆ cadence rather than a second configured frequency for the live pull.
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

        //◆ Request only: it starts or re-enables this owner's own wake and returns at once, so neither the
        //◆ deadline, the stop callback nor an authored command ever waits for a pass or its collaborators' I/O.
        //◆ The first request fixes the owner; repeated requests re-enable the pace and never add a second activity.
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

        //◆ Dispose the owned timer exactly once, then join the pass this owner actually admitted; a disposed
        //◆ timer alone never establishes that an in-flight pass finished. An optional evidence append still
        //◆ inside the record keeps _acting raised, so this answers Owed rather than a fabricated Retired.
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
            return new RunRetireAnswer(cancellation.IsCancellationRequested
                ? RunRetireStatus.Cancelled : RunRetireStatus.Owed);
        }

        //◆ One pass per wake, outside this owner's custody lock, so a held collaborator blocks no other caller.
        //◆ A pass that reaches release stops the pace; any other answer, progress or none, rearms it, because
        //◆ the live drain and the entered ending both stay this owner's duty without a further caller. Only an
        //◆ actually observed foreground release latches _released, so an empty live pass never ends the pace.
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

        //◇ Elapsed time is read before cancellation, and a withdrawal during the wait answers from the actual
        //◇ join state rather than reporting a join that was never observed.
        private bool Joined(MonotonicCut cut, CancellationToken cancellation)
        {
            TimeSpan elapsed = _time.GetElapsedTime(cut.EntryTimestamp, _time.GetTimestamp());
            if (cut.Lapsed(elapsed) || cancellation.IsCancellationRequested) return _idle.IsSet;
            try { return _idle.Wait(cut.Remaining(elapsed), cancellation); }
            catch (OperationCanceledException) { return _idle.IsSet; }
        }
    }
}
