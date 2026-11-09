//◆ Scope: Owns the original deadline callback through admission closure and actual join.
//◆ Best-known arts: owner-driven shutdown; monotonic original cut; explicit callback custody.
//◇ Minimal sufficiency: one owned deadline callback; no event bus or permanent scheduler.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;


namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal sealed class LiveDeadline : ILiveDeadline
    {
        private readonly TimeProvider _time;
        private readonly object _custody = new object();
        private readonly ManualResetEventSlim _idle = new ManualResetEventSlim(true);
        private ITimer _timer;
        private Action _onLapse;
        private MonotonicCut _executionCut;
        private bool _armed;
        private bool _lapsed;
        private bool _stopped;
        private bool _retired;
        private int _acting;

        internal LiveDeadline(TimeProvider time)
        { _time = time; }

        //◆ Invariant:    The first arming fixes the original cut and callback. Further arming cannot restamp, extend,
        //◆               replace or disable it.
        public void Arm(MonotonicCut executionCut, Action onLapse)
        {
            if (onLapse == null) return;
            lock (_custody)
            {
                if (_armed || _retired) return;
                _armed = true;
                _executionCut = executionCut;
                _onLapse = onLapse;
                _timer = _time.CreateTimer(Wake, null, WakeInterval(executionCut), Timeout.InfiniteTimeSpan);
            }
        }

        //◆ Duty:
        //◆   Actor:      Deadline owner.
        //◆   Do:         Stop further wakes without disposing the timer or waiting for an acting callback.
        public void RequestStop()
        {
            ITimer timer;
            lock (_custody)
            {
                _stopped = true;
                timer = _timer;
            }
            if (timer != null) timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }

        //◆ Duty:
        //◆   Actor:      Deadline owner.
        //◆   Do:         Dispose the timer once and wait for admitted callbacks. An unfinished join retains custody.
        //◆               Answer Cancelled only for withdrawal on a still-live cut.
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
        //◆   Actor:      Deadline owner.
        //◆   Do:         Read elapsed time against the original cut at every wake. Re-arm early wakes and invoke the
        //◆               owner once on the first actual lapse.
        private void Wake(object state)
        {
            Action onLapse = null;
            TimeSpan rearm = TimeSpan.Zero;
            lock (_custody)
            {
                if (_retired || _stopped || _lapsed) return;
                _acting++;
                _idle.Reset();
                TimeSpan elapsed = _time.GetElapsedTime(_executionCut.EntryTimestamp, _time.GetTimestamp());
                if (_executionCut.Lapsed(elapsed))
                {
                    _lapsed = true;
                    onLapse = _onLapse;
                }
                else
                {
                    rearm = MonotonicCut.ArmInterval(_executionCut.Remaining(elapsed));
                }
            }
            try
            {
                if (onLapse != null) onLapse();
                else Rearm(rearm);
            }
            finally
            {
                lock (_custody)
                {
                    _acting--;
                    if (_acting == 0) _idle.Set();
                }
            }
        }

        private void Rearm(TimeSpan interval)
        {
            ITimer timer;
            lock (_custody)
            {
                if (_retired || _stopped) return;
                timer = _timer;
            }
            if (timer != null) timer.Change(interval, Timeout.InfiniteTimeSpan);
        }

        private TimeSpan WakeInterval(MonotonicCut executionCut)
        {
            TimeSpan elapsed = _time.GetElapsedTime(executionCut.EntryTimestamp, _time.GetTimestamp());
            return MonotonicCut.ArmInterval(executionCut.Remaining(elapsed));
        }

        private bool Joined(MonotonicCut cut, CancellationToken cancellation)
        {
            TimeSpan elapsed = _time.GetElapsedTime(cut.EntryTimestamp, _time.GetTimestamp());
            if (cut.Lapsed(elapsed) || cancellation.IsCancellationRequested) return _idle.IsSet;
            try { return _idle.Wait(cut.Remaining(elapsed), cancellation); }
            catch (OperationCanceledException) { return _idle.IsSet; }
        }
    }
}
