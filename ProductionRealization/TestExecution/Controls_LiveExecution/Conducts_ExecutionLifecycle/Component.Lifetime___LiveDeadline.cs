//◆ Own the deadline callback until admission closes and the actual callback joins.
//◆ Best-known arts: owner-driven shutdown; monotonic original cut; explicit callback custody.
//◇ Minimal sufficiency: one owned deadline callback; no event bus or permanent scheduler.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;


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

        //◆ The first arming fixes this execution's one original cut and its callback. A second arming is ignored,
        //◆ so no later caller can restamp, extend, replace or disable the deadline.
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

        //◆ Request only: it disables further wakes without disposing the timer and without waiting for an
        //◆ in-flight callback, so no stop request is postponed by record I/O or a blocked line attempt.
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

        //◆ Dispose the owned timer exactly once, then join the callbacks this owner actually admitted: a disposed
        //◆ timer alone never establishes that an in-flight lapse callback finished.
        //◆ Retired requires that join; otherwise the answer is elapsed-first Expired, Cancelled or Owed, and this
        //◆ owner keeps its remaining duty.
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

        //◆ A wake is not the deadline: every wake rereads elapsed time against the one original cut and only an
        //◆ actually lapsed cut calls the owner. An early wake rearms; a late wake lapses at its first read.
        //◆ The owner is called at most once, so a delayed callback cannot elect a second deadline.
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
