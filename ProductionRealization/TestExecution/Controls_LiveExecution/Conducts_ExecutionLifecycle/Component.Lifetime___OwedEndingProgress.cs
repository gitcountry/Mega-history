// ◆ The private trigger that keeps an owed ending or abandonment progressing when no public call arrives.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    // [Constraint] Lifetime: one terminal slot for the lifecycle's life: Idle, then Scheduled, then Retired, with the
    //   same publication, admission and disposal rules as ExecutionDeadline (one ITimer created by the first Schedule
    //   that finds the slot not Retired, changed only while published, disposed exactly once by Retire). It exists
    //   because after runner loss and a transient storage failure no End, AwaitRelease or host retirement may ever
    //   arrive, while this host still holds authority, so a later writer sees Busy. It wakes only; ExecutionLifecycle
    //   decides and performs every step. One private timer, never a thread per attempt, a new process or a supervisor;
    //   it settles only this live execution and never polls video. A wake-up arriving while an admitted attempt still
    //   runs is coalesced into that attempt's own Schedule at its end, so there are never two attempts at once.
    // [Constraint] Every decision and publication is a memory step under this owner's monitor; creating, changing and
    //   disposing the timer, reading the clock and calling the attempt run outside it. A coalesced wake-up is not
    //   lost: if no Schedule followed it by the time the running attempt ends, one wake-up is re-armed at once. A
    //   Change in flight is counted and Retire hands it the timer's disposal, so a Retired answer can precede that
    //   handed-off disposal, which follows the Change on its caller's thread.
    internal sealed class OwedEndingProgress : IOwedEndingProgress
    {
        private static readonly TimeSpan FirstDelay = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan LongestDelay = TimeSpan.FromSeconds(60);
        private readonly TimeProvider _time;
        private readonly object _gate = new object();
        private Slot _slot;
        private ITimer _timer;
        private ITimer _disposeOwed;
        private int _timerUses;
        private TimeSpan _delay;
        private Action _attempt;
        private bool _attemptRunning;
        private long _coalescedAt = -1;
        private long _schedules;
        private int _running;
        private int _acting;
        private long _wakes;

        internal OwedEndingProgress(TimeProvider time)
        {
            _time = time;
        }

        // [Constraint] Idle or Scheduled to Scheduled: one wake-up after the next delay of a fixed bounded backoff,
        //   replacing any pending wake-up; never two pending, never a busy loop. The delay is 1 s when `established` is
        //   true (the caller's attempt established at least one step), otherwise double the previous delay, at most 60
        //   s; the first Schedule, having no previous delay, waits 1 s. The Worker learns progress only from that
        //   argument; it never reads its owner's standing or infers it from `attempt`. Retired: false and nothing
        //   scheduled. Precondition: Schedule calls never overlap; the lifecycle schedules only from the attempt that
        //   holds its lifecycle attempt slot, so the newest call's delay and attempt are the ones pending.
        public bool Schedule(ExecutionBinding binding, bool established, Action attempt)
        {
            TimeSpan delay;
            ITimer timer;
            lock (_gate)
            {
                if (_slot == Slot.Retired) return false;
                delay = established || _delay == TimeSpan.Zero ? FirstDelay : Doubled(_delay);
                _delay = delay;
                _attempt = attempt;
                _schedules++;
                _slot = Slot.Scheduled;
                timer = _timer;
                if (timer != null) _timerUses++;
            }
            if (timer == null)
            {
                ITimer created = _time.CreateTimer(Wake, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                bool published = false;
                lock (_gate)
                {
                    if (_slot != Slot.Retired)
                    {
                        _timer = created;
                        _timerUses++;
                        published = true;
                    }
                }
                if (!published)
                {
                    created.Dispose();
                    return false;
                }
                timer = created;
            }
            ChangeTo(timer, delay);
            return true;
        }

        // [Constraint] as ExecutionDeadline.Retire: Retired published at once, the timer disposed exactly once,
        //   admitted attempts joined within the caller's own cut and token (Owed while one runs). From inside the
        //   running attempt it never waits: Retired when no other admitted callback runs, otherwise Owed. Here no
        //   other can be running then, since a callback that runs no attempt leaves within its admission step.
        public WorkerRetireAnswer Retire(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            ITimer dispose = null;
            bool inside;
            int others;
            lock (_gate)
            {
                if (_slot != Slot.Retired)
                {
                    _slot = Slot.Retired;
                    if (_timer != null)
                    {
                        if (_timerUses == 0) dispose = _timer;
                        else _disposeOwed = _timer;
                        _timer = null;
                    }
                    _wakes++;
                    Monitor.PulseAll(_gate);
                }
                inside = _acting != 0 && _acting == Thread.CurrentThread.ManagedThreadId;
                others = inside ? _running - 1 : _running;
            }
            if (dispose != null) dispose.Dispose();
            if (others == 0) return WorkerRetireAnswer.Retired;
            if (inside) return WorkerRetireAnswer.Owed;
            return AwaitIdle(cut, cancellation) ? WorkerRetireAnswer.Retired : WorkerRetireAnswer.Owed;
        }

        // [Constraint] The timer's callback: runs the latest attempt once for this due, unless an attempt is already
        //   running, which coalesces it. Once a callback can run, the slot holds the timer until Retire takes it.
        private void Wake(object state)
        {
            int self = Thread.CurrentThread.ManagedThreadId;
            Action attempt;
            lock (_gate)
            {
                _running++;
                if (_slot != Slot.Scheduled || _attempt == null)
                {
                    Leave(self);
                    return;
                }
                if (_attemptRunning)
                {
                    _coalescedAt = _schedules;
                    Leave(self);
                    return;
                }
                _attemptRunning = true;
                _coalescedAt = -1;
                _acting = self;
                attempt = _attempt;
            }
            ITimer rearm = null;
            try
            {
                attempt();
            }
            finally
            {
                lock (_gate)
                {
                    _attemptRunning = false;
                    if (_schedules == _coalescedAt && _timer != null)
                    {
                        rearm = _timer;
                        _timerUses++;
                    }
                    _coalescedAt = -1;
                    Leave(self);
                }
                if (rearm != null) ChangeTo(rearm, TimeSpan.Zero);
            }
        }

        // [Constraint] One counted Change of a timer taken from the slot, outside the monitor; the last counted use
        //   disposes a timer Retire took meanwhile.
        private void ChangeTo(ITimer timer, TimeSpan delay)
        {
            try
            {
                timer.Change(MonotonicCut.ArmInterval(delay), Timeout.InfiniteTimeSpan);
            }
            finally
            {
                ITimer dispose = null;
                lock (_gate)
                {
                    _timerUses--;
                    if (_timerUses == 0 && _disposeOwed != null)
                    {
                        dispose = _disposeOwed;
                        _disposeOwed = null;
                    }
                }
                if (dispose != null) dispose.Dispose();
            }
        }

        // [Constraint] Waits, elapsed first, until no admitted attempt runs, the caller's cut lapses or it withdraws.
        private bool AwaitIdle(MonotonicCut cut, CancellationToken cancellation)
        {
            ITimer wake = null;
            CancellationTokenRegistration withdrawal = default(CancellationTokenRegistration);
            try
            {
                wake = _time.CreateTimer(Pulse, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                if (cancellation.CanBeCanceled) withdrawal = cancellation.Register(Pulse, null);
                while (true)
                {
                    long seen;
                    lock (_gate) seen = _wakes;
                    CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                    lock (_gate)
                    {
                        if (_running == 0) return true;
                        if (end != CutEnd.None) return false;
                    }
                    wake.Change(MonotonicCut.ArmInterval(cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp))), Timeout.InfiniteTimeSpan);
                    lock (_gate)
                    {
                        if (_wakes == seen && _running > 0) Monitor.Wait(_gate);
                    }
                }
            }
            finally
            {
                withdrawal.Dispose();
                if (wake != null) wake.Dispose();
            }
        }

        private void Pulse(object state)
        {
            lock (_gate)
            {
                _wakes++;
                Monitor.PulseAll(_gate);
            }
        }

        // [Constraint] Under the monitor: this callback leaves the running set.
        private void Leave(int self)
        {
            if (_acting == self) _acting = 0;
            _running--;
            _wakes++;
            Monitor.PulseAll(_gate);
        }

        private static TimeSpan Doubled(TimeSpan delay)
        {
            return delay >= LongestDelay || delay.Ticks > LongestDelay.Ticks / 2 ? LongestDelay : TimeSpan.FromTicks(delay.Ticks * 2);
        }

        private enum Slot { Idle, Scheduled, Retired }
    }
}
