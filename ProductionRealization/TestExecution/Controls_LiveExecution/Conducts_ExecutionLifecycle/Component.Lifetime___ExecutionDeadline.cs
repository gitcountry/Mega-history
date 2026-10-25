// ◆ The one independent execution deadline; the timer is only a wake-up, decisions read elapsed time first.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    // [Constraint] Lifetime: one terminal slot for the lifecycle's life: Idle, then Armed (back to Idle only when that
    //   Arm's own first arming fails), then Retired. Retired is published by one atomic transition and no transition
    //   leaves it, so no late Arm, elapsed re-check or callback can create a second timer or revive one (the earlier
    //   RunControl defects: two live timers, a skipped stop wait, a re-check resurrecting the timer after release).
    //   Construction is inert; the ITimer is created from the received TimeProvider only by an Arm that finds the slot
    //   Idle, and it is reachable for Change and disposal only through the slot. An Arm that loses its publication to
    //   Retire disposes the timer it created and arms nothing; Change is applied only to the published timer and never
    //   after Retire has taken it for disposal, so there is no revival and no use after disposal.
    // [Constraint] a callback first admits itself to this owner's running set, then reads the slot; an admitted
    //   callback that reads Retired does nothing. A runtime callback already queued when the timer is disposed may
    //   still begin, but it is not admitted to act, so it performs no consumer wake after retirement.
    // [Constraint] Every decision and publication is a memory step under this owner's monitor; creating, changing and
    //   disposing the timer, reading the clock and calling onExpiry run outside it. A Change in flight is counted:
    //   Retire then hands the timer's disposal to the last such Change, so it is disposed exactly once and after it;
    //   a Retired answer can therefore precede that handed-off disposal, which follows the Change on its caller's
    //   thread. A timer that wakes before the cut lapsed (a timer is not the clock) is re-armed for the remainder.
    // [Constraint] Binding identity is the whole ExecutionBinding: the storage root's identity and the activation id
    //   compared ordinally, the execution id ignoring ASCII letter case (as execution ids are declared).
    internal sealed class ExecutionDeadline : IExecutionDeadline
    {
        private readonly TimeProvider _time;
        private readonly object _gate = new object();
        private Slot _slot;
        private ITimer _timer;
        private ITimer _disposeOwed;
        private int _timerUses;
        private bool _held;
        private ExecutionBinding _binding;
        private MonotonicCut _cut;
        private Action _onExpiry;
        private bool _expiryClaimed;
        private int _running;
        private int _acting;
        private long _wakes;

        internal ExecutionDeadline(TimeProvider time)
        {
            _time = time;
        }

        public bool Arm(ExecutionBinding binding, MonotonicCut cut, Action onExpiry)
        {
            lock (_gate)
            {
                if (_slot == Slot.Retired) return false;
                if (_slot == Slot.Armed) return Holds(binding, cut);
            }
            ITimer created = _time.CreateTimer(Wake, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            bool published = false;
            bool same = false;
            lock (_gate)
            {
                if (_slot == Slot.Idle)
                {
                    _slot = Slot.Armed;
                    _timer = created;
                    _binding = binding;
                    _cut = cut;
                    _held = true;
                    _onExpiry = onExpiry;
                    _timerUses++;
                    published = true;
                }
                else same = _slot == Slot.Armed && Holds(binding, cut);
            }
            if (!published)
            {
                created.Dispose();
                return same;
            }
            try
            {
                ArmFor(created, cut);
            }
            catch (Exception)
            {
                Unpublish(created);
                throw;
            }
            return true;
        }

        public bool Lapsed(ExecutionBinding binding)
        {
            MonotonicCut cut;
            lock (_gate)
            {
                if (!_held || !Same(_binding, binding)) return false;
                cut = _cut;
            }
            return cut.Lapsed(_time.GetElapsedTime(cut.EntryTimestamp));
        }

        // [Constraint] publishes Retired at once, idempotently (admission stops; Arm answers false), disposes the
        //   published timer exactly once (a real disposal of the ITimer, never only a disabled timer), then joins
        //   admitted callbacks: Retired once none is running. Called from inside an admitted callback it never waits:
        //   Retired when no other admitted callback runs (that callback's own end is the last action), otherwise Owed;
        //   a later external Retire performs the final join. From any other caller the join is bounded by that
        //   caller's own cut and token and answers Owed while one still runs; the caller asks again with its own
        //   operation's cut.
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

        // [Constraint] The timer's callback. Re-arms an early wake for the remainder and calls onExpiry at most once,
        //   only after the elapsed reading established the lapse and only while the slot is still Armed when it
        //   decides. A callback that decides after Retired is published acts on nothing; one that decided before it
        //   still runs its onExpiry, and an external Retire joins it.
        private void Wake(object state)
        {
            int self = Thread.CurrentThread.ManagedThreadId;
            MonotonicCut cut;
            lock (_gate)
            {
                _running++;
                cut = _cut;
            }
            try
            {
                bool lapsed = cut.Lapsed(_time.GetElapsedTime(cut.EntryTimestamp));
                Action expire = null;
                ITimer rearm = null;
                lock (_gate)
                {
                    if (_slot == Slot.Armed)
                    {
                        if (lapsed)
                        {
                            if (!_expiryClaimed)
                            {
                                _expiryClaimed = true;
                                expire = _onExpiry;
                                _acting = self;
                            }
                        }
                        else
                        {
                            rearm = _timer;
                            _timerUses++;
                        }
                    }
                }
                if (rearm != null) ArmFor(rearm, cut);
                if (expire != null) expire();
            }
            finally
            {
                lock (_gate) Leave(self);
            }
        }

        // [Constraint] A failed first arming (the timer's Change threw) leaves no unarmed timer behind: the timer is
        //   unpublished and disposed and the slot is Idle again, so a later Arm creates and arms a new one; if Retire
        //   took the timer meanwhile, the slot stays Retired and that Change's own end disposes it.
        private void Unpublish(ITimer created)
        {
            bool dispose = false;
            lock (_gate)
            {
                if (_slot == Slot.Armed && ReferenceEquals(_timer, created))
                {
                    _slot = Slot.Idle;
                    _timer = null;
                    _held = false;
                    _binding = null;
                    _onExpiry = null;
                    dispose = true;
                }
            }
            if (dispose) created.Dispose();
        }

        // [Constraint] One counted Change of a timer taken from the slot, outside the monitor; the last counted use
        //   disposes a timer Retire took meanwhile.
        private void ArmFor(ITimer timer, MonotonicCut cut)
        {
            try
            {
                timer.Change(MonotonicCut.ArmInterval(cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp))), Timeout.InfiniteTimeSpan);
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

        // [Constraint] Waits, elapsed first, until no admitted callback runs, the caller's cut lapses or it withdraws.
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

        private bool Holds(ExecutionBinding binding, MonotonicCut cut)
        {
            return Same(_binding, binding) && _cut.EntryTimestamp == cut.EntryTimestamp && _cut.Bound == cut.Bound;
        }

        private static bool Same(ExecutionBinding held, ExecutionBinding asked)
        {
            if (held == null || asked == null) return false;
            if (ReferenceEquals(held, asked)) return true;
            if (held.Root == null || asked.Root == null) return false;
            return string.Equals(held.Root.Identity, asked.Root.Identity, StringComparison.Ordinal) && string.Equals(held.ExecutionId, asked.ExecutionId, StringComparison.OrdinalIgnoreCase) && string.Equals(held.ActivationId, asked.ActivationId, StringComparison.Ordinal);
        }

        private enum Slot { Idle, Armed, Retired }
    }
}
