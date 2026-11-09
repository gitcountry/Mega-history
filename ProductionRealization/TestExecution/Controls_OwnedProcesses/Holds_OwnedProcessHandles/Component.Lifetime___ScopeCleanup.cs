//◆ Scope:        Owns requested scope stops until resources are observed ended and released.
//◆ Best-known arts: cooperative shutdown; exact resource ownership.
//◇ Minimal sufficiency: one cleanup course; no process supervision service.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    //◆ Duty:
    //◆   Actor:      The scope-cleanup activity
    //◆   Do:         Lifetime: at most one background activity per composed box, started by a request when none runs
    //◆               and ending by itself once nothing is held and no requested scope remains; construction starts
    //◆               nothing. A request is a memory step under one monitor and never waits for native work. Each
    //◆               attempt stamps its own CleanupAttemptBudget on the received clock (never a caller's cut), claims
    //◆               every requested scope's claimable entries and its owned Job (or, while a membership round holds
    //◆               that Job, takes it lent for stop requests and readings only), requests a stop of every held or
    //◆               lent Job (RequestContainmentStop) and every held pin (RequestKill) before any wait, then, within
    //◆               the same attempt cut, awaits each Job's emptiness (TerminateContainment) and releases a Job only
    //◆               after it was observed Empty, then awaits each pin's exit and releases a pin only after its
    //◆               observed exit; a Job or pin not yet observed ended stays held for the next attempt. After an
    //◆               attempt that released nothing (nothing held while a pending acquisition keeps a requested scope
    //◆               open, or every held pin still unexited or failing), the activity pauses CleanupPoll on the
    //◆               received clock before claiming again, so it never spins. A requested scope is dropped once the
    //◆               registry reads it Retired. A port call that throws leaves its pin held; one that stalls keeps the
    //◆               activity, and with it every held pin, owned and owed. Root retirement joins the activity; it
    //◆               refuses no later request, which starts the activity again and is covered only by a later root
    //◆               retirement.
    internal sealed class ScopeCleanup : IScopeCleanup
    {
        //◆ Scope:        This owner's own finite bounds for one cleanup attempt and for the pause after an attempt that
        //◆               released nothing; internal operations of this owner, not configuration knobs.
        private static readonly TimeSpan CleanupAttemptBudget = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan CleanupPoll = TimeSpan.FromMilliseconds(100);
        private readonly IProcessHost _host;
        private readonly OwnedProcessRegistry _registry;
        private readonly TimeProvider _time;
        private readonly object _gate = new object();
        private readonly List<OwnedScope> _requested = new List<OwnedScope>();
        private readonly List<PinnedProcess> _held = new List<PinnedProcess>();
        private readonly List<HeldJob> _heldJobs = new List<HeldJob>();
        //◆ Invariant:    Each started activity stays retained until its actual Join, including an idle activity's
        //◆               ending tail while a later request starts another. Startup is counted until Start's outcome is
        //◆               published.
        private readonly List<Thread> _activities = new List<Thread>();
        private int _starting;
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
                if (_starting == 0) ReapJoinedActivities();
                if (!_running)
                {
                    _running = true;
                    _starting++;
                    create = true;
                }
                _wakes++;
                Monitor.PulseAll(_gate);
            }
            if (!create) return ticket;
            Thread activity = null;
            try
            {
                activity = new Thread(Run) { IsBackground = true, Name = "Mega owned-process scope cleanup" };
                lock (_gate) _activities.Add(activity);
                activity.Start();
            }
            catch (Exception)
            {
                lock (_gate)
                {
                    _running = false;
                    _starting--;
                    DropActivity(activity);
                    _wakes++;
                    Monitor.PulseAll(_gate);
                }
                throw;
            }
            lock (_gate)
            {
                _starting--;
                _wakes++;
                Monitor.PulseAll(_gate);
            }
            return ticket;
        }

        //◆ Duty:
        //◆   Actor:      The scope-cleanup activity
        //◆   Do:         Each pass notes the wake count and the finished attempts, then reads the cut (elapsed first)
        //◆               and the registry, and waits only while no wake arrived since that note, so a finished attempt
        //◆               between the reading and the wait is never lost.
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
                if (!_running && _starting == 0 && _activities.Count == 0)
                    return Idle() ? AcquisitionRetirementStatus.Retired : AcquisitionRetirementStatus.Owed;
            }
            if (!AwaitIdle(cut, cancellation)) return AcquisitionRetirementStatus.Owed;
            Thread[] activities;
            lock (_gate)
            {
                if (_running || _starting != 0) return AcquisitionRetirementStatus.Owed;
                activities = _activities.ToArray();
            }
            foreach (Thread activity in activities)
            {
                TimeSpan remaining = cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp));
                if (!activity.Join(remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero)) return AcquisitionRetirementStatus.Owed;
                lock (_gate) DropActivity(activity);
            }
            lock (_gate) return !_running && _starting == 0 && _activities.Count == 0 && Idle() ? AcquisitionRetirementStatus.Retired : AcquisitionRetirementStatus.Owed;
        }

        private void Run()
        {
            while (true)
            {
                OwnedScope[] scopes;
                long seen;
                lock (_gate)
                {
                    if (Idle())
                    {
                        _running = false;
                        _wakes++;
                        Monitor.PulseAll(_gate);
                        return;
                    }
                    scopes = _requested.ToArray();
                    _attemptsStarted++;
                    seen = _wakes;
                }
                int released = Attempt(scopes);
                var settled = new List<OwnedScope>();
                foreach (OwnedScope scope in scopes)
                {
                    if (_registry.ReadRetirement(scope).Status == RetireOwnedStatus.Retired) settled.Add(scope);
                }
                bool waitForWork;
                long pauseSeen;
                lock (_gate)
                {
                    foreach (OwnedScope scope in settled) Forget(scope);
                    waitForWork = released == 0 && !Idle() && _wakes == seen;
                    _attemptsFinished++;
                    _wakes++;
                    pauseSeen = _wakes;
                    Monitor.PulseAll(_gate);
                }
                if (waitForWork) Pause(CleanupPoll, pauseSeen);
            }
        }

        //◆ Duty:
        //◆   Actor:      The scope-cleanup activity
        //◆   Do:         One attempt under its own cut: claim, request every stop (Jobs first, then pins), then await
        //◆               each Job's emptiness and each pin's exit and release only an observed one, returning each
        //◆               finished claim to the registry (released or, after a failed Release, unreleased so the next
        //◆               attempt claims it again). A Job lent to a membership round in flight is stopped and read the
        //◆               same way but never released or held: a later attempt claims it once the round returned its
        //◆               claim. Answers how many were released.
        private int Attempt(OwnedScope[] scopes)
        {
            int finished = 0;
            var cut = new MonotonicCut(_time.GetTimestamp(), CleanupAttemptBudget);
            var lent = new List<ContainmentJob>();
            foreach (OwnedScope scope in scopes)
            {
                ImmutableArray<PinnedProcess> claims = _registry.ClaimRetirement(scope);
                ContainmentJob lentJob;
                ContainmentJob job = _registry.ClaimContainmentRetirement(scope, out lentJob);
                if (lentJob != null) lent.Add(lentJob);
                lock (_gate)
                {
                    foreach (PinnedProcess claim in claims) _held.Add(claim);
                    if (job != null) _heldJobs.Add(new HeldJob(scope, job));
                }
            }
            PinnedProcess[] held;
            HeldJob[] jobs;
            lock (_gate)
            {
                held = _held.ToArray();
                jobs = _heldJobs.ToArray();
            }
            foreach (HeldJob job in jobs)
            {
                try
                {
                    _host.RequestContainmentStop(job.Job, cut, CancellationToken.None);
                }
                catch (Exception)
                {
                }
            }
            foreach (ContainmentJob job in lent)
            {
                try
                {
                    _host.RequestContainmentStop(job, cut, CancellationToken.None);
                }
                catch (Exception)
                {
                }
            }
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
            foreach (HeldJob job in jobs)
            {
                if (EndJob(job, cut)) finished++;
            }
            foreach (ContainmentJob job in lent)
            {
                try
                {
                    _host.TerminateContainment(job, cut, CancellationToken.None);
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

        //◆ Duty:
        //◆   Actor:      The scope-cleanup activity
        //◆   Do:         Awaits the held Job's emptiness under the attempt cut and releases it only after it was
        //◆               observed Empty, returning the scope's containment claim with the Job dropped; anything else
        //◆               (not yet empty, a refused reading, a throw) keeps it held, claimed, for the next attempt.
        private bool EndJob(HeldJob job, MonotonicCut cut)
        {
            try
            {
                if (_host.TerminateContainment(job.Job, cut, CancellationToken.None).Status != ContainmentEndStatus.Empty) return false;
                _host.ReleaseContainment(job.Job);
            }
            catch (Exception)
            {
                return false;
            }
            _registry.FinishContainment(job.Scope, true);
            lock (_gate)
            {
                for (int at = 0; at < _heldJobs.Count; at++)
                {
                    if (_heldJobs[at] != job) continue;
                    _heldJobs.RemoveAt(at);
                    break;
                }
            }
            return true;
        }

        //◆ Duty:
        //◆   Actor:      The scope-cleanup activity
        //◆   Do:         At most interval on the received clock, only if no wake arrived after the completed attempt's
        //◆               monitor step. A request during the attempt or before this wait must reach another attempt
        //◆               without a pause.
        private void Pause(TimeSpan interval, long seen)
        {
            ITimer timer = null;
            try
            {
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

        //◆ Duty:
        //◆   Actor:      The scope-cleanup activity
        //◆   Do:         Wakes a paused activity once, so it attempts again at once, then waits, elapsed first, until
        //◆               no activity runs, until the cut lapses or the caller withdraws.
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
                        if (!_running && _starting == 0) return true;
                        if (end != CutEnd.None) return false;
                    }
                    timer.Change(MonotonicCut.ArmInterval(cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp))), Timeout.InfiniteTimeSpan);
                    lock (_gate)
                    {
                        if (_wakes == seen && (_running || _starting != 0)) Monitor.Wait(_gate);
                    }
                }
            }
            finally
            {
                withdrawal.Dispose();
                if (timer != null) timer.Dispose();
            }
        }

        private bool Idle()
        {
            return _requested.Count == 0 && _held.Count == 0 && _heldJobs.Count == 0;
        }

        private void DropActivity(Thread activity)
        {
            for (int at = 0; at < _activities.Count; at++)
            {
                if (_activities[at] != activity) continue;
                _activities.RemoveAt(at);
                return;
            }
        }

        //◆ Precondition: Called under the monitor only with no startup in flight: every retained thread was started.
        //◆               Nonwaiting joins reclaim ended bursts during a shared box's lifetime; an active tail remains
        //◆               retained.
        private void ReapJoinedActivities()
        {
            for (int at = _activities.Count - 1; at >= 0; at--)
            {
                if (_activities[at].Join(TimeSpan.Zero)) _activities.RemoveAt(at);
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

        private sealed class HeldJob
        {
            internal HeldJob(OwnedScope scope, ContainmentJob job) { Scope = scope; Job = job; }
            internal OwnedScope Scope { get; }
            internal ContainmentJob Job { get; }
        }
    }
}
