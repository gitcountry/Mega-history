// ◆ Owns this box's one scope-cleanup activity: the stops every scope retirement requested, carried on under its own
//   budgets until each scope's resources were observed ended and released, and that activity's join.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    // [Constraint] Lifetime: at most one background activity per composed box, started by a request when none runs
    //   and ending by itself once nothing is held and no requested scope remains; construction starts nothing. A
    //   request is a memory step under one monitor and never waits for native work. Each attempt stamps its own
    //   CleanupAttemptBudget on the received clock (never a caller's cut), claims every requested scope's claimable
    //   entries, requests a stop of every held pin (RequestKill) before any wait, then awaits each pin's exit within
    //   the same attempt cut and releases a pin only after its observed exit; a pin not observed exited stays held for
    //   the next attempt. After an attempt that released nothing (nothing held while a pending acquisition keeps a
    //   requested scope open, or every held pin still unexited or failing), the activity pauses CleanupPoll on the
    //   received clock before claiming again, so it never spins. A requested scope is dropped once the registry reads
    //   it Retired. A port call that throws leaves its pin held; one that stalls keeps the activity, and with it every
    //   held pin, owned and owed. Root retirement joins the activity; it refuses no later request, which starts the
    //   activity again and is covered only by a later root retirement.
    internal sealed class ScopeCleanup : IScopeCleanup
    {
        // [Constraint] This owner's own finite bounds for one cleanup attempt and for the pause after an attempt that
        //   released nothing; internal operations of this owner, not configuration knobs.
        private static readonly TimeSpan CleanupAttemptBudget = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan CleanupPoll = TimeSpan.FromMilliseconds(100);
        private readonly IProcessHost _host;
        private readonly OwnedProcessRegistry _registry;
        private readonly TimeProvider _time;
        private readonly object _gate = new object();
        private readonly List<OwnedScope> _requested = new List<OwnedScope>();
        private readonly List<PinnedProcess> _held = new List<PinnedProcess>();
        private Thread _activity;
        private bool _running;
        private long _wakes;
        private long _attemptsStarted;
        private long _attemptsFinished;

        internal ScopeCleanup(IProcessHost host, OwnedProcessRegistry registry, TimeProvider time)
        {
            _host = host;
            _registry = registry;
            _time = time;
        }

        public long Request(OwnedScope scope, ImmutableArray<PinnedProcess> claims)
        {
            bool create = false;
            long ticket;
            lock (_gate)
            {
                foreach (PinnedProcess claim in claims) _held.Add(claim);
                _requested.Add(scope);
                ticket = _attemptsStarted + 1;
                if (!_running)
                {
                    _running = true;
                    create = true;
                }
                _wakes++;
                Monitor.PulseAll(_gate);
            }
            if (!create) return ticket;
            Thread activity;
            try
            {
                activity = new Thread(Run) { IsBackground = true, Name = "Mega owned-process scope cleanup" };
                activity.Start();
            }
            catch (Exception)
            {
                lock (_gate)
                {
                    _running = false;
                    _wakes++;
                    Monitor.PulseAll(_gate);
                }
                throw;
            }
            lock (_gate) _activity = activity;
            return ticket;
        }

        // [Constraint] Each pass notes the wake count and the finished attempts, then reads the cut (elapsed first) and
        //   the registry, and waits only while no wake arrived since that note, so a finished attempt between the
        //   reading and the wait is never lost.
        public void AwaitSettled(OwnedScope scope, long ticket, MonotonicCut cut, CancellationToken cancellation)
        {
            ITimer timer = null;
            CancellationTokenRegistration withdrawal = default(CancellationTokenRegistration);
            try
            {
                timer = _time.CreateTimer(Wake, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                if (cancellation.CanBeCanceled) withdrawal = cancellation.Register(Wake, null);
                while (true)
                {
                    long seen, finished;
                    lock (_gate)
                    {
                        seen = _wakes;
                        finished = _attemptsFinished;
                    }
                    if (Ended(cut, cancellation) != CutEnd.None) return;
                    if (_registry.ReadRetirement(scope).Status == RetireOwnedStatus.Retired) return;
                    if (finished >= ticket) return;
                    timer.Change(MonotonicCut.ArmInterval(cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp))), Timeout.InfiniteTimeSpan);
                    lock (_gate)
                    {
                        if (_wakes == seen) Monitor.Wait(_gate);
                    }
                }
            }
            finally
            {
                withdrawal.Dispose();
                if (timer != null) timer.Dispose();
            }
        }

        public AcquisitionRetirementStatus Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate)
            {
                if (!_running) return _held.Count == 0 && _requested.Count == 0 ? AcquisitionRetirementStatus.Retired : AcquisitionRetirementStatus.Owed;
            }
            if (!AwaitIdle(cut, cancellation)) return AcquisitionRetirementStatus.Owed;
            Thread activity;
            lock (_gate) activity = _activity;
            if (activity != null)
            {
                TimeSpan remaining = cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp));
                if (!activity.Join(remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero)) return AcquisitionRetirementStatus.Owed;
            }
            lock (_gate) return !_running && _held.Count == 0 && _requested.Count == 0 ? AcquisitionRetirementStatus.Retired : AcquisitionRetirementStatus.Owed;
        }

        private void Run()
        {
            while (true)
            {
                OwnedScope[] scopes;
                lock (_gate)
                {
                    if (_requested.Count == 0 && _held.Count == 0)
                    {
                        _running = false;
                        _wakes++;
                        Monitor.PulseAll(_gate);
                        return;
                    }
                    scopes = _requested.ToArray();
                    _attemptsStarted++;
                }
                int released = Attempt(scopes);
                var settled = new List<OwnedScope>();
                foreach (OwnedScope scope in scopes)
                {
                    if (_registry.ReadRetirement(scope).Status == RetireOwnedStatus.Retired) settled.Add(scope);
                }
                bool waitForWork;
                lock (_gate)
                {
                    foreach (OwnedScope scope in settled) Forget(scope);
                    waitForWork = released == 0 && (_held.Count > 0 || _requested.Count > 0);
                    _attemptsFinished++;
                    _wakes++;
                    Monitor.PulseAll(_gate);
                }
                if (waitForWork) Pause(CleanupPoll);
            }
        }

        // [Constraint] One attempt under its own cut: claim, request every stop, then await each exit and release only
        //   an observed one, returning each finished claim to the registry (released or, after a failed Release,
        //   unreleased so the next attempt claims it again). Answers how many were released.
        private int Attempt(OwnedScope[] scopes)
        {
            int finished = 0;
            var cut = new MonotonicCut(_time.GetTimestamp(), CleanupAttemptBudget);
            foreach (OwnedScope scope in scopes)
            {
                ImmutableArray<PinnedProcess> claims = _registry.ClaimRetirement(scope);
                lock (_gate)
                {
                    foreach (PinnedProcess claim in claims) _held.Add(claim);
                }
            }
            PinnedProcess[] held;
            lock (_gate) held = _held.ToArray();
            foreach (PinnedProcess pin in held)
            {
                try
                {
                    _host.RequestKill(pin, cut, CancellationToken.None);
                }
                catch (Exception)
                {
                }
            }
            foreach (PinnedProcess pin in held)
            {
                NativeExitOutcome observed;
                try
                {
                    observed = _host.AwaitExit(pin, cut, CancellationToken.None);
                }
                catch (Exception)
                {
                    continue;
                }
                if (observed.Status != NativeExitStatus.Exited) continue;
                bool released = false;
                try
                {
                    _host.Release(pin);
                    released = true;
                }
                catch (Exception)
                {
                }
                _registry.FinishRetirement(pin, released);
                lock (_gate) Drop(pin);
                if (released) finished++;
            }
            return finished;
        }

        // [Constraint] At most interval on the received clock, waking early on any wake (a new request, a caller).
        private void Pause(TimeSpan interval)
        {
            ITimer timer = null;
            try
            {
                long seen;
                lock (_gate) seen = _wakes;
                timer = _time.CreateTimer(Wake, null, interval, Timeout.InfiniteTimeSpan);
                lock (_gate)
                {
                    if (_wakes == seen) Monitor.Wait(_gate);
                }
            }
            finally
            {
                if (timer != null) timer.Dispose();
            }
        }

        // [Constraint] Wakes a paused activity once, so it attempts again at once, then waits, elapsed first, until no
        //   activity runs, until the cut lapses or the caller withdraws.
        private bool AwaitIdle(MonotonicCut cut, CancellationToken cancellation)
        {
            Wake(null);
            ITimer timer = null;
            CancellationTokenRegistration withdrawal = default(CancellationTokenRegistration);
            try
            {
                timer = _time.CreateTimer(Wake, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                if (cancellation.CanBeCanceled) withdrawal = cancellation.Register(Wake, null);
                while (true)
                {
                    long seen;
                    lock (_gate) seen = _wakes;
                    CutEnd end = Ended(cut, cancellation);
                    lock (_gate)
                    {
                        if (!_running) return true;
                        if (end != CutEnd.None) return false;
                    }
                    timer.Change(MonotonicCut.ArmInterval(cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp))), Timeout.InfiniteTimeSpan);
                    lock (_gate)
                    {
                        if (_wakes == seen && _running) Monitor.Wait(_gate);
                    }
                }
            }
            finally
            {
                withdrawal.Dispose();
                if (timer != null) timer.Dispose();
            }
        }

        private void Drop(PinnedProcess pin)
        {
            for (int at = 0; at < _held.Count; at++)
            {
                if (_held[at] != pin) continue;
                _held.RemoveAt(at);
                return;
            }
        }

        private void Forget(OwnedScope scope)
        {
            for (int at = 0; at < _requested.Count; at++)
            {
                if (_requested[at] != scope) continue;
                _requested.RemoveAt(at);
                return;
            }
        }

        private void Wake(object state)
        {
            lock (_gate)
            {
                _wakes++;
                Monitor.PulseAll(_gate);
            }
        }

        private CutEnd Ended(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }
    }
}
