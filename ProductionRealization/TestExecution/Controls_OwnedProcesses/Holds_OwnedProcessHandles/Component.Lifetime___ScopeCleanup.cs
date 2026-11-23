//◆ Scope: Owns requested scope stops until resources are observed ended and released.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    //◆ Invariant:    One background activity per box owns requested scopes until their ledger is Retired. Each attempt
    //◆               uses its own cut. Claim resources, request every Job and pin stop, note each accepted Job stop,
    //◆               look at every pin once, end the Jobs, then wait on pins outside an owned Job first. Each
    //◆               successful pin release wakes the waiters. A lent Job can be stopped and read. Release requires
    //◆               the observation to return it and retirement to claim it. Keep any throwing, stalled or
    //◆               unobserved resource owed. Pause on the supplied clock after a pass that released nothing. Root
    //◆               retirement joins this activity without refusing a later request.
    internal sealed class ScopeCleanup : IScopeCleanup
    {
        private static readonly TimeSpan CleanupAttemptBudget = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan CleanupPoll = TimeSpan.FromMilliseconds(100);
        private readonly IProcessHost _host;
        private readonly OwnedProcessRegistry _registry;
        private readonly TimeProvider _time;
        private readonly object _gate = new object();
        private readonly List<OwnedScope> _requested = new List<OwnedScope>();
        private readonly List<PinnedProcess> _held = new List<PinnedProcess>();
        private readonly List<HeldJob> _heldJobs = new List<HeldJob>();
        //◆ Invariant:    Keep every started thread reachable until an actual join, even if idle work ended.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Read wake and attempt counters before the ledger and cut.
        //◇   Because:    A completed attempt between the observation and wait must not be lost.
        public void AwaitSettled(OwnedScope scope, long ticket, bool stopAcceptedEndsWait, MonotonicCut cut, CancellationToken cancellation)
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
                    RetireOwnedResult ledger = _registry.ReadRetirement(scope);
                    if (ledger.Status == RetireOwnedStatus.Retired || (stopAcceptedEndsWait && ledger.StopAccepted)) return;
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

        private int Attempt(OwnedScope[] scopes)
        {
            int finished = 0;
            var cut = new MonotonicCut(_time.GetTimestamp(), CleanupAttemptBudget);
            var lent = new List<HeldJob>();
            foreach (OwnedScope scope in scopes)
            {
                ImmutableArray<PinnedProcess> claims = _registry.ClaimRetirement(scope);
                ContainmentJob lentJob;
                ContainmentJob job = _registry.ClaimContainmentRetirement(scope, out lentJob);
                if (lentJob != null) lent.Add(new HeldJob(scope, lentJob));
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
            //◆ Invariant:    The attempt cut bounds this stop's submission and this attempt's observation. A true
            //◆               answer for the closed scope's exact Job is a fact about that Job and is kept whenever it
            //◆               returns, even after the cut. It claims no timely acceptance, empty Job, observed exit or
            //◆               completed retirement. Each public caller's own cut decides what that caller receives.
            foreach (HeldJob job in jobs)
            {
                try
                {
                    if (_host.RequestContainmentStop(job.Job, cut, CancellationToken.None) && _registry.NoteContainmentStop(job.Scope, job.Job)) Wake(null);
                }
                catch (Exception)
                {
                }
            }
            //◆ Invariant:    A Job lent to a membership round follows the same rule. The attempt cut bounds
            //◆               submission and observation, and a true answer for the exact Job is kept whenever it
            //◆               returns. It claims no timely acceptance, empty Job, observed exit or completed
            //◆               retirement. Each public caller's own cut decides what that caller receives.
            foreach (HeldJob job in lent)
            {
                try
                {
                    if (_host.RequestContainmentStop(job.Job, cut, CancellationToken.None) && _registry.NoteContainmentStop(job.Scope, job.Job)) Wake(null);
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
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Look at every claimed pin once without waiting, and note each pin outside an owned Job
            //◇               while the registry still owns it. End the Jobs, then await the noted pins first.
            //◇   Because:    The exact driver witness need not wait for Chrome's exit. A driver that signals late is
            //◇               awaited ahead of Chrome's pins, and a later attempt's look finds it after the Job's
            //◇               release. Every blocking await follows the Job duty, so a driver that never signals costs
            //◇               only what remains of the cut.
            var awaited = new List<PinnedProcess>();
            var others = new List<PinnedProcess>();
            foreach (PinnedProcess pin in held)
            {
                bool exited = false;
                try
                {
                    exited = _host.ObserveExit(pin, cut, CancellationToken.None).Status == NativeExitStatus.Exited;
                }
                catch (Exception)
                {
                }
                if (exited)
                {
                    if (Settle(pin)) finished++;
                }
                else if (_registry.OutsideOwnedJob(pin)) awaited.Add(pin);
                else others.Add(pin);
            }
            foreach (PinnedProcess pin in others) awaited.Add(pin);
            foreach (HeldJob job in jobs)
            {
                if (EndJob(job, cut)) finished++;
            }
            foreach (HeldJob job in lent)
            {
                try
                {
                    _host.TerminateContainment(job.Job, cut, CancellationToken.None);
                }
                catch (Exception)
                {
                }
            }
            foreach (PinnedProcess pin in awaited)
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
                if ((observed.Status == NativeExitStatus.Exited || observed.Status == NativeExitStatus.StillRunning) && Settle(pin)) finished++;
            }
            return finished;
        }

        //◆ Invariant:    Release one pin observed exited and publish the outcome to the registry. A successful release
        //◆               is published, then wakes every waiter. An unsuccessful one is published as still owed and
        //◆               wakes nobody, so it cannot skip the no-progress pause. True only when the native release
        //◆               returned.
        private bool Settle(PinnedProcess pin)
        {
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
            if (released) Wake(null);
            return released;
        }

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

        //◆ Precondition: Hold the monitor with no startup in flight before reaping started threads.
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
