//◆ Scope: Owns one native acquisition through bounded handoff, late settlement and join.
//◆ Best-known arts: single resource owner; explicit uncertain completion.
//◇ Minimal sufficiency: one reusable acquisition activity; no thread per retry.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    //◆ Invariant:    One activity per box starts on first Begin, parks between acquisitions and joins at root
    //◆               retirement. The caller and activity transfer custody only at delivery or abandonment. An abandoned
    //◆               result and any unsettled unissued creation stay owned until the slot settles them.
    internal sealed class AcquisitionSlot : IAcquisitionSlot, IOwnedProcessesRetirement
    {
        private static readonly TimeSpan UnpublishedCleanupBudget = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan UnsettledRetryPause = TimeSpan.FromMilliseconds(100);
        private readonly IProcessHost _host;
        private readonly OwnedProcessRegistry _registry;
        private readonly TimeProvider _time;
        private readonly IScopeCleanup _cleanup;
        private readonly object _gate = new object();
        private readonly List<PinnedProcess> _unreleased = new List<PinnedProcess>();
        //◆ Invariant:    Keep reservations of unissued owned and contained creations until the host reports Settled. A
        //◆               contained reservation then settles with no Job.
        private readonly List<Reservation> _unsettled = new List<Reservation>();
        private readonly List<Reservation> _unsettledContained = new List<Reservation>();
        private Thread _activity;
        private bool _creating;
        private bool _activityEnded;
        private bool _closed;
        private bool _settlingRetirement;
        private bool _retryArmed;
        private bool _retryDue;
        private ITimer _retryTimer;
        private long _numbers;
        private long _wakes;
        private Course _course;

        internal AcquisitionSlot(IProcessHost host, OwnedProcessRegistry registry, TimeProvider time, IScopeCleanup cleanup)
        {
            _host = host;
            _registry = registry;
            _time = time;
            _cleanup = cleanup;
        }

        public AcquisitionStart BeginCreate(Reservation reservation, NativeLaunchSpec spec, MonotonicCut cut, CancellationToken cancellation)
        {
            return Begin(new Course(CourseKind.Create, reservation, spec, 0, cut, cancellation));
        }

        public AcquisitionStart BeginPin(Reservation reservation, int pid, MonotonicCut cut, CancellationToken cancellation)
        {
            return Begin(new Course(CourseKind.Pin, reservation, null, pid, cut, cancellation));
        }

        public AcquisitionStart BeginIndependent(NativeLaunchSpec spec, MonotonicCut cut, CancellationToken cancellation)
        {
            return Begin(new Course(CourseKind.Independent, null, spec, 0, cut, cancellation));
        }

        public AcquisitionStart BeginCreateContained(Reservation reservation, NativeLaunchSpec spec, MonotonicCut cut, CancellationToken cancellation)
        {
            return Begin(new Course(CourseKind.CreateContained, reservation, spec, 0, cut, cancellation));
        }

        public AcquisitionStart BeginObserve(OwnedScope scope, ContainmentJob job, ImmutableArray<PinnedProcess> held, MonotonicCut cut, CancellationToken cancellation)
        {
            return Begin(new Course(CourseKind.Observe, null, null, 0, cut, cancellation) { Scope = scope, Job = job, Held = held });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Read the wake count before checking the cut.
        //◇   Because:    A wake between checking and waiting cannot be lost.
        public AcquisitionHandoff Await(AcquisitionTicket ticket)
        {
            Course course;
            lock (_gate) course = _course;
            if (ticket == null || course == null || course.Number != ticket.Number) throw new ArgumentException("no acquisition of this slot matches the ticket", nameof(ticket));
            ITimer timer = null;
            CancellationTokenRegistration withdrawal = default(CancellationTokenRegistration);
            bool released = false;
            try
            {
                timer = _time.CreateTimer(Wake, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                if (course.Token.CanBeCanceled) withdrawal = course.Token.Register(Wake, null);
                while (true)
                {
                    long seen;
                    lock (_gate) seen = _wakes;
                    CutEnd end = Ended(course.Cut, course.Token);
                    lock (_gate)
                    {
                        AcquisitionHandoff lost = AbandonIfLost(course, end);
                        if (lost != null) return lost;
                        if (course.Ready) break;
                    }
                    timer.Change(MonotonicCut.ArmInterval(course.Cut.Remaining(_time.GetElapsedTime(course.Cut.EntryTimestamp))), Timeout.InfiniteTimeSpan);
                    lock (_gate)
                    {
                        if (_wakes == seen && !course.Ready && !_closed) Monitor.Wait(_gate);
                    }
                }
                released = true;
                ReleaseWait(timer, withdrawal);
                CutEnd last = Ended(course.Cut, course.Token);
                lock (_gate)
                {
                    AcquisitionHandoff lost = AbandonIfLost(course, last);
                    if (lost != null) return lost;
                    AcquisitionHandoff delivered = new AcquisitionHandoff(HandoffStatus.Delivered, course.Created, course.Pinned, course.Contained, course.Membership, course.Fault);
                    course.Owner = CourseOwner.Delivered;
                    _course = null;
                    _wakes++;
                    Monitor.PulseAll(_gate);
                    return delivered;
                }
            }
            catch (Exception)
            {
                lock (_gate)
                {
                    if (course.Owner == CourseOwner.Waiting) Abandon(course);
                }
                throw;
            }
            finally
            {
                if (!released) ReleaseWait(timer, withdrawal);
            }
        }

        public bool SettleUnpublished(Reservation reservation, PinnedProcess created)
        {
            bool released = false;
            try
            {
                var cleanup = new MonotonicCut(_time.GetTimestamp(), UnpublishedCleanupBudget);
                if (_host.Terminate(created, InterventionKind.Kill, cleanup, CancellationToken.None).Status == NativeExitStatus.Exited)
                {
                    _host.Release(created);
                    released = true;
                }
            }
            finally
            {
                if (!released) _registry.Retain(reservation, created);
                _registry.EndAcquisition(reservation);
            }
            return released;
        }

        public bool SettleUnpublishedContained(Reservation reservation, NativeContainedLaunch created)
        {
            bool jobReleased = false, rootReleased = false;
            try
            {
                var cleanup = new MonotonicCut(_time.GetTimestamp(), UnpublishedCleanupBudget);
                if (_host.TerminateContainment(created.Containment, cleanup, CancellationToken.None).Status == ContainmentEndStatus.Empty)
                {
                    _host.ReleaseContainment(created.Containment);
                    jobReleased = true;
                }
                else _host.RequestKill(created.Process, cleanup, CancellationToken.None);
                if (_host.AwaitExit(created.Process, cleanup, CancellationToken.None).Status == NativeExitStatus.Exited)
                {
                    _host.Release(created.Process);
                    rootReleased = true;
                }
            }
            finally
            {
                _registry.SettleContained(reservation, jobReleased ? null : created.Containment, rootReleased ? null : created.Process);
            }
            return rootReleased;
        }

        public void ReleaseNeverOwned(Reservation reservation, PinnedProcess pin)
        {
            _host.Release(pin);
            _registry.EndAcquisition(reservation);
        }

        //◆ Invariant:    A throwing independent pin release remains owed without a reservation or retry.
        public void ReleaseTemporary(PinnedProcess created)
        {
            bool released = false;
            try
            {
                _host.Release(created);
                released = true;
            }
            finally
            {
                if (!released)
                {
                    lock (_gate) _unreleased.Add(created);
                }
            }
        }

        //◆ Invariant:    After actual join, settle the host’s kept owned creations under the same cut, then join
        //◆               requested scope cleanup. Any unfinished operation or unreleased independent pin keeps
        //◆               retirement Owed.
        public AcquisitionRetirementStatus Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            bool started;
            lock (_gate)
            {
                _closed = true;
                _wakes++;
                Monitor.PulseAll(_gate);
                started = _activity != null || _creating;
            }
            if (started && !RetireActivity(cut, cancellation)) return AcquisitionRetirementStatus.Owed;
            if (_cleanup.Retire(cut, cancellation) != AcquisitionRetirementStatus.Retired) return AcquisitionRetirementStatus.Owed;
            lock (_gate) return Unreleased();
        }

        //◆ Invariant:    One retirement turn joins the acquisition and settles its remaining host and registry custody.
        //◆               A concurrent caller reports Owed. A later caller retries only while that custody remains.
        private bool RetireActivity(MonotonicCut cut, CancellationToken cancellation)
        {
            if (!AwaitActivityEnd(cut, cancellation)) return false;
            Thread activity;
            lock (_gate)
            {
                activity = _activity;
                if (activity == null) return true;
                if (_settlingRetirement) return false;
                _settlingRetirement = true;
            }
            bool settledAll = false;
            try
            {
                TimeSpan remaining = cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp));
                if (!activity.Join(remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero)) return false;
                if (!HostSettled(UnissuedCourse.Continue, cut, cancellation)) return false;
                Reservation[] settled, contained;
                lock (_gate)
                {
                    settled = _unsettled.ToArray();
                    _unsettled.Clear();
                    contained = _unsettledContained.ToArray();
                    _unsettledContained.Clear();
                }
                foreach (Reservation reservation in settled) _registry.EndAcquisition(reservation);
                foreach (Reservation reservation in contained) _registry.SettleContained(reservation, null, null);
                settledAll = true;
                return true;
            }
            finally
            {
                lock (_gate)
                {
                    if (settledAll) _activity = null;
                    _settlingRetirement = false;
                }
            }
        }

        //◆ Invariant:    Publish activity startup in progress before leaving the monitor. A thread construction or
        //◆               start failure frees the slot before submission.
        private AcquisitionStart Begin(Course course)
        {
            bool create = false;
            AcquisitionStart started;
            lock (_gate)
            {
                if (_closed) return new AcquisitionStart(AcquisitionStartStatus.Closed, null);
                if (_course != null) return new AcquisitionStart(AcquisitionStartStatus.Busy, null);
                course.Number = ++_numbers;
                started = new AcquisitionStart(AcquisitionStartStatus.Started, new AcquisitionTicket(course.Number));
                _course = course;
                if (_activity == null && !_creating)
                {
                    _creating = true;
                    create = true;
                }
                else Monitor.PulseAll(_gate);
            }
            if (create)
            {
                Thread activity;
                try
                {
                    activity = new Thread(Run) { IsBackground = true, Name = "Mega owned-process acquisition" };
                    activity.Start();
                }
                catch (Exception)
                {
                    lock (_gate)
                    {
                        _course = null;
                        _creating = false;
                        _wakes++;
                        Monitor.PulseAll(_gate);
                    }
                    throw;
                }
                lock (_gate)
                {
                    _activity = activity;
                    _creating = false;
                    _wakes++;
                    Monitor.PulseAll(_gate);
                }
            }
            return started;
        }

        //◆ Invariant:    Outside the monitor run one admitted acquisition. Keep the slot busy until delivery or
        //◆               settlement of an abandoned result. While idle, pace unissued-creation retries on the supplied
        //◆               clock. Root retirement closes admission and disposes any retry timer on exit.
        private void Run()
        {
            while (true)
            {
                Course course = null;
                ITimer ended = null;
                bool exit = false, arm = false, retry = false;
                lock (_gate)
                {
                    while (true)
                    {
                        if (_course != null && !_course.Started)
                        {
                            course = _course;
                            course.Started = true;
                            break;
                        }
                        if (_closed && _course == null)
                        {
                            ended = _retryTimer;
                            _retryTimer = null;
                            _activityEnded = true;
                            Monitor.PulseAll(_gate);
                            exit = true;
                            break;
                        }
                        if (_course == null && (_unsettled.Count > 0 || _unsettledContained.Count > 0))
                        {
                            if (_retryDue)
                            {
                                _retryDue = false;
                                retry = true;
                                break;
                            }
                            if (!_retryArmed)
                            {
                                _retryArmed = true;
                                arm = true;
                                break;
                            }
                        }
                        Monitor.Wait(_gate);
                    }
                }
                if (exit)
                {
                    DisposeQuietly(ended);
                    return;
                }
                if (arm) ArmRetry();
                else if (retry) RetryUnsettled();
                else Acquire(course);
            }
        }

        //◆ Invariant:    Arm at most one retry timer outside the gate on the supplied clock.
        private void ArmRetry()
        {
            ITimer timer;
            try
            {
                timer = _time.CreateTimer(RetryDue, null, UnsettledRetryPause, Timeout.InfiniteTimeSpan);
            }
            catch (Exception)
            {
                return;
            }
            lock (_gate) _retryTimer = timer;
        }

        private void RetryDue(object state)
        {
            lock (_gate)
            {
                _retryDue = true;
                _wakes++;
                Monitor.PulseAll(_gate);
            }
        }

        //◆ Invariant:    Run retries on the slot activity to serialize SettleUnissued. Only a Settled answer ends the
        //◆               held reservations.
        private void RetryUnsettled()
        {
            ITimer fired;
            lock (_gate)
            {
                fired = _retryTimer;
                _retryTimer = null;
            }
            DisposeQuietly(fired);
            bool settled = HostSettled(UnissuedCourse.Continue, new MonotonicCut(_time.GetTimestamp(), UnpublishedCleanupBudget), CancellationToken.None);
            Reservation[] ended = new Reservation[0], contained = new Reservation[0];
            lock (_gate)
            {
                if (settled)
                {
                    ended = _unsettled.ToArray();
                    _unsettled.Clear();
                    contained = _unsettledContained.ToArray();
                    _unsettledContained.Clear();
                }
                _retryArmed = false;
            }
            foreach (Reservation reservation in ended) _registry.EndAcquisition(reservation);
            foreach (Reservation reservation in contained) _registry.SettleContained(reservation, null, null);
        }

        private static void DisposeQuietly(ITimer timer)
        {
            if (timer == null) return;
            try
            {
                timer.Dispose();
            }
            catch (Exception)
            {
            }
        }

        private void Acquire(Course course)
        {
            NativeLaunchOutcome created = null;
            NativePin pinned = null;
            NativeContainedLaunch contained = null;
            NativeMembership membership = null;
            Exception fault = null;
            if (Submittable(course))
            {
                try
                {
                    if (course.Kind == CourseKind.Pin) pinned = _host.Pin(course.Pid, course.Cut, course.Token);
                    else if (course.Kind == CourseKind.CreateContained) contained = _host.CreateContained(course.Spec, course.Cut, course.Token);
                    else if (course.Kind == CourseKind.Observe) membership = _host.ObserveMembers(course.Job, course.Held, course.Cut, course.Token);
                    else created = _host.Create(course.Spec, course.Cut, course.Token);
                }
                catch (Exception failure)
                {
                    fault = failure;
                }
            }
            if (fault != null) SettleFault(course);
            bool abandoned;
            lock (_gate)
            {
                course.Created = created;
                course.Pinned = pinned;
                course.Contained = contained;
                course.Membership = membership;
                course.Fault = fault;
                course.Ready = true;
                _wakes++;
                Monitor.PulseAll(_gate);
                while (course.Owner == CourseOwner.Waiting) Monitor.Wait(_gate);
                abandoned = course.Owner == CourseOwner.Abandoned;
            }
            if (!abandoned) return;
            try
            {
                Settle(course);
            }
            finally
            {
                lock (_gate)
                {
                    _course = null;
                    _wakes++;
                    Monitor.PulseAll(_gate);
                }
            }
        }

        //◆ Invariant:    The final elapsed-first check precedes the monitor decision. Closure or abandonment before
        //◆               that decision prevents native submission.
        private bool Submittable(Course course)
        {
            CutEnd end = Ended(course.Cut, course.Token);
            lock (_gate) return end == CutEnd.None && !_closed && course.Owner == CourseOwner.Waiting;
        }

        //◆ Invariant:    Settle a faulted course before delivering its original exception. Return a membership claim,
        //◆               end an unissued pin reservation, or retain the owned creation’s reservation until host
        //◆               settlement. Independent fault cleanup releases without killing.
        private void SettleFault(Course course)
        {
            if (course.Kind == CourseKind.Pin)
            {
                _registry.EndAcquisition(course.Reservation);
                return;
            }
            if (course.Kind == CourseKind.Observe)
            {
                _registry.FinishObservation(course.Scope, default(ImmutableArray<PinnedProcess>), false);
                return;
            }
            var cleanup = new MonotonicCut(_time.GetTimestamp(), UnpublishedCleanupBudget);
            bool settled = HostSettled(course.Kind == CourseKind.Independent ? UnissuedCourse.Release : UnissuedCourse.Stop, cleanup, CancellationToken.None);
            if (course.Reservation == null) return;
            if (course.Kind == CourseKind.CreateContained)
            {
                if (settled) _registry.SettleContained(course.Reservation, null, null);
                else
                {
                    lock (_gate) _unsettledContained.Add(course.Reservation);
                }
                return;
            }
            if (settled) _registry.EndAcquisition(course.Reservation);
            else
            {
                lock (_gate) _unsettled.Add(course.Reservation);
            }
        }

        private bool HostSettled(UnissuedCourse course, MonotonicCut cut, CancellationToken cancellation)
        {
            try
            {
                return _host.SettleUnissued(course, cut, cancellation).Status == UnissuedStatus.Settled;
            }
            catch (Exception)
            {
                return false;
            }
        }

        //◆ Invariant:    Only the slot settles an abandoned result. Take unpublished cleanup for owned creation, return
        //◆               a membership claim without admission, release an unadopted pin without termination, or release
        //◆               only the independent temporary pin.
        private void Settle(Course course)
        {
            try
            {
                if (course.Fault != null) return;
                if (course.Kind == CourseKind.Pin)
                {
                    if (course.Pinned != null && course.Pinned.Process != null) ReleaseNeverOwned(course.Reservation, course.Pinned.Process);
                    else _registry.EndAcquisition(course.Reservation);
                    return;
                }
                if (course.Kind == CourseKind.Observe)
                {
                    _registry.FinishObservation(course.Scope, course.Membership != null ? course.Membership.Pinned : default(ImmutableArray<PinnedProcess>), false);
                    return;
                }
                if (course.Kind == CourseKind.CreateContained)
                {
                    if (course.Contained != null && course.Contained.Status == NativeLaunchStatus.Created) SettleUnpublishedContained(course.Reservation, course.Contained);
                    else _registry.SettleContained(course.Reservation, null, null);
                    return;
                }
                PinnedProcess capability = course.Created != null && course.Created.Status == NativeLaunchStatus.Created ? course.Created.Process : null;
                if (course.Kind == CourseKind.Independent)
                {
                    if (capability != null) ReleaseTemporary(capability);
                    return;
                }
                if (capability != null) SettleUnpublished(course.Reservation, capability);
                else _registry.EndAcquisition(course.Reservation);
            }
            catch (Exception)
            {
            }
        }

        private AcquisitionHandoff AbandonIfLost(Course course, CutEnd end)
        {
            if (end != CutEnd.None)
            {
                Abandon(course);
                return new AcquisitionHandoff(end == CutEnd.Expired ? HandoffStatus.Lapsed : HandoffStatus.Withdrawn, null, null, null, null, null);
            }
            if (!_closed) return null;
            Abandon(course);
            return new AcquisitionHandoff(HandoffStatus.Closed, null, null, null, null, null);
        }

        private AcquisitionRetirementStatus Unreleased()
        {
            return _unreleased.Count == 0 ? AcquisitionRetirementStatus.Retired : AcquisitionRetirementStatus.Owed;
        }

        private void Abandon(Course course)
        {
            course.Owner = CourseOwner.Abandoned;
            _wakes++;
            Monitor.PulseAll(_gate);
        }

        private bool AwaitActivityEnd(MonotonicCut cut, CancellationToken cancellation)
        {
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
                        if (ActivityGone()) return true;
                        if (end != CutEnd.None) return false;
                    }
                    timer.Change(MonotonicCut.ArmInterval(cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp))), Timeout.InfiniteTimeSpan);
                    lock (_gate)
                    {
                        if (_wakes == seen && !ActivityGone()) Monitor.Wait(_gate);
                    }
                }
            }
            finally
            {
                ReleaseWait(timer, withdrawal);
            }
        }

        private bool ActivityGone()
        {
            return !_creating && (_activity == null || _activityEnded);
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

        private static void ReleaseWait(ITimer timer, CancellationTokenRegistration withdrawal)
        {
            withdrawal.Dispose();
            if (timer != null) timer.Dispose();
        }

        private enum CourseKind { Create, Pin, Independent, CreateContained, Observe }

        private enum CourseOwner { Waiting, Delivered, Abandoned }

        private sealed class Course
        {
            internal Course(CourseKind kind, Reservation reservation, NativeLaunchSpec spec, int pid, MonotonicCut cut, CancellationToken token)
            {
                Kind = kind;
                Reservation = reservation;
                Spec = spec;
                Pid = pid;
                Cut = cut;
                Token = token;
            }

            internal CourseKind Kind { get; }
            internal Reservation Reservation { get; }
            internal NativeLaunchSpec Spec { get; }
            internal int Pid { get; }
            internal MonotonicCut Cut { get; }
            internal CancellationToken Token { get; }
            internal OwnedScope Scope { get; set; }
            internal ContainmentJob Job { get; set; }
            internal ImmutableArray<PinnedProcess> Held { get; set; }
            internal long Number { get; set; }
            internal bool Started { get; set; }
            internal bool Ready { get; set; }
            internal CourseOwner Owner { get; set; }
            internal NativeLaunchOutcome Created { get; set; }
            internal NativePin Pinned { get; set; }
            internal NativeContainedLaunch Contained { get; set; }
            internal NativeMembership Membership { get; set; }
            internal Exception Fault { get; set; }
        }
    }
}
