//◆ Scope:        Owns one native acquisition through bounded handoff, late settlement and join.
//◆ Best-known arts: single resource owner; explicit uncertain completion.
//◇ Minimal sufficiency: one reusable acquisition activity; no thread per retry.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    //◆ Invariant:    Lifetime: one background activity per composed box, started by the first Begin and parked between
    //◆               acquisitions; construction starts nothing, and a box never used retires without an activity. At
    //◆               most one acquisition acts at a time, from Begin until it is delivered to its caller or, when that
    //◆               caller lost to its lapse, its withdrawal or root closure, settled here. The native result stays
    //◆               this owner's until the caller's own handoff check passes; only then may the caller admit or
    //◆               publish. The handoff, admission to the slot and closure are memory steps under one monitor; no
    //◆               native, cancellation, timer, thread or disposal call runs under it. Root retirement closes
    //◆               admission for good, releases waiting callers, keeps a course it reaches before submission from
    //◆               being submitted, and the activity ends once idle and is joined. A background thread never keeps a
    //◆               host alive by accident: the root decides process exit from Retired or Owed.
    internal sealed class AcquisitionSlot : IAcquisitionSlot, IOwnedProcessesRetirement
    {
        //◆ Scope:        The private bound of one unpublished process's cleanup (Kill, then Release on an observed
        //◆               exit), an internal operation of this owner with its own cut, never a caller's; not a
        //◆               configuration knob.
        private static readonly TimeSpan UnpublishedCleanupBudget = TimeSpan.FromSeconds(5);
        //◆ Scope:        The pause, on the received clock, before the idle activity retries the host's kept creations
        //◆               (SettleUnissued(Continue)) while a faulted creation's reservation is still owed; not a
        //◆               configuration knob.
        private static readonly TimeSpan UnsettledRetryPause = TimeSpan.FromMilliseconds(100);
        private readonly IProcessHost _host;
        private readonly OwnedProcessRegistry _registry;
        private readonly TimeProvider _time;
        private readonly IScopeCleanup _cleanup;
        private readonly object _gate = new object();
        private readonly List<PinnedProcess> _unreleased = new List<PinnedProcess>();
        //◆ Invariant:    Reservations of faulted owned creations whose created process the host still keeps (its Stop
        //◆               answered Owed): owed by this slot, never ended, until its activity's paced retry or its
        //◆               retirement observes the host Settled.
        private readonly List<Reservation> _unsettled = new List<Reservation>();
        //◆ Invariant:    The same for faulted contained creations: settled with no Job, never ended, until then.
        private readonly List<Reservation> _unsettledContained = new List<Reservation>();
        private Thread _activity;
        private bool _creating;
        private bool _activityEnded;
        private bool _closed;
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

        //◆ Duty:
        //◆   Actor:      The acquisition slot
        //◆   Do:         The caller's handoff, whose outcomes IAcquisitionSlot.Await states: each pass notes the wake
        //◆               count, reads the cut's elapsed time, then the caller's token, then decides under the monitor;
        //◆               it waits only while no wake arrived since that note, so a wake between the reading and the
        //◆               decision is never lost.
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
                    course.Owner = CourseOwner.Delivered;
                    _course = null;
                    _wakes++;
                    Monitor.PulseAll(_gate);
                    return new AcquisitionHandoff(HandoffStatus.Delivered, course.Created, course.Pinned, course.Contained, course.Membership, course.Fault);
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

        //◆ Invariant:    An independent creation's temporary pin has no reservation, so a pin whose Release threw stays
        //◆               held by this owner, never retried, and retirement answers Owed while one is held.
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

        //◆ Invariant:    Retired when no activity ever started (also after its setup failed), or once the activity
        //◆               ended and was joined within the cut and then the host answered SettleUnissued(Continue)
        //◆               Settled under this cut (each faulted owned creation it kept killed again and observed exited
        //◆               before its handle closed, a contained one's Job read empty first), and only while no temporary
        //◆               pin whose Release threw is held; Owed otherwise. Only that Settled ends the reservations held
        //◆               for those creations; a later Retire tries again. Then the scope-cleanup activity's own root
        //◆               retirement (IScopeCleanup.Retire) must answer Retired under the same cut, else Owed. A result
        //◆               delivered before closure is its caller's, and that caller's own retirement covers what it then
        //◆               does.
        public AcquisitionRetirementStatus Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            Thread activity;
            bool started;
            lock (_gate)
            {
                _closed = true;
                _wakes++;
                Monitor.PulseAll(_gate);
                started = _activity != null || _creating;
            }
            if (started)
            {
                if (!AwaitActivityEnd(cut, cancellation)) return AcquisitionRetirementStatus.Owed;
                lock (_gate) activity = _activity;
                if (activity != null)
                {
                    TimeSpan remaining = cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp));
                    if (!activity.Join(remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero)) return AcquisitionRetirementStatus.Owed;
                }
                if (!HostSettled(UnissuedCourse.Continue, cut, cancellation)) return AcquisitionRetirementStatus.Owed;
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
            }
            if (_cleanup.Retire(cut, cancellation) != AcquisitionRetirementStatus.Retired) return AcquisitionRetirementStatus.Owed;
            lock (_gate) return Unreleased();
        }

        //◆ Duty:
        //◆   Actor:      The acquisition slot
        //◆   Do:         Admission to the slot is decided under the monitor; the first admission creates and starts the
        //◆               activity outside it, marked creating meanwhile so retirement waits for that outcome. A failed
        //◆               creation or start frees the slot before the failure is thrown, with nothing submitted.
        private AcquisitionStart Begin(Course course)
        {
            bool create = false;
            lock (_gate)
            {
                if (_closed) return new AcquisitionStart(AcquisitionStartStatus.Closed, null);
                if (_course != null) return new AcquisitionStart(AcquisitionStartStatus.Busy, null);
                course.Number = ++_numbers;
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
            return new AcquisitionStart(AcquisitionStartStatus.Started, new AcquisitionTicket(course.Number));
        }

        //◆ Duty:
        //◆   Actor:      The acquisition slot
        //◆   Do:         The activity: take the one started course, run its native call outside the monitor unless the
        //◆               last check before submission refuses it, publish the result and keep it until the caller takes
        //◆               delivery (which frees the slot in the same monitor step) or abandons it; an abandoned result
        //◆               is settled here before the slot is freed, so the slot stays busy while that settlement acts.
        //◆               While idle with a faulted creation's reservation still owed, it retries the host's kept
        //◆               creations every UnsettledRetryPause (RetryUnsettled); a new course waits for a retry in
        //◆               progress, as for any course. It ends once root retirement closed admission and no course is
        //◆               left; the ending activity disposes its pending retry timer.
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

        //◆ Duty:
        //◆   Actor:      The acquisition slot
        //◆   Do:         Arms one retry of the kept creations after UnsettledRetryPause on the received clock, outside
        //◆               the monitor. A timer that cannot be created leaves the retry unarmed for good: those
        //◆               reservations stay owed until root retirement's own Continue.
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

        //◆ Duty:
        //◆   Actor:      The acquisition slot
        //◆   Do:         One paced retry on this activity, so SettleUnissued keeps its single caller (this activity,
        //◆               then root retirement after the join): Continue under this owner's own budget, and on Settled
        //◆               the owed reservations end (a contained one with no Job) exactly as root retirement would end
        //◆               them. Otherwise the next pause re-arms it while any stays owed.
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

        //◆ Invariant:    The last check before a native submission: the caller's cut is read outside the monitor,
        //◆               elapsed first, then the monitor decides. A course whose caller already lost (cut ended,
        //◆               withdrawn, or the handoff abandoned on an exception), or that root closure reached before this
        //◆               point, is not submitted: it is published ready with no result and settles by ending its
        //◆               reservation. Only a closure after this check finds the call already submitted, then acting at
        //◆               closure.
        private bool Submittable(Course course)
        {
            CutEnd end = Ended(course.Cut, course.Token);
            lock (_gate) return end == CutEnd.None && !_closed && course.Owner == CourseOwner.Waiting;
        }

        //◆ Duty:
        //◆   Actor:      The acquisition slot
        //◆   Do:         A faulted course, settled before it is published, delivered or abandoned. A Pin's reservation
        //◆               ends (the port closed its unissued handle and owns no process). A creation's port may have
        //◆               kept the created process it could not issue, so the host is asked once, under this owner's own
        //◆               cleanup budget: an owned creation takes Stop (killed, then closed only after its observed
        //◆               exit), and Settled ends the reservation while anything else (Owed, or a throw) keeps it owed
        //◆               in _unsettled for the activity's paced retry (RetryUnsettled) and this owner's retirement; an
        //◆               independent creation takes Release (its handle closed, the process never killed) and has no
        //◆               reservation. A contained creation's port may have kept a created root with its Job: it takes
        //◆               Stop exactly as an owned creation does, and Settled settles its reservation with no Job while
        //◆               anything else keeps it pending, owed in _unsettledContained (no second OwnedJob, observation
        //◆               Unknown, the scope's Retire Owed) until the paced retry or this owner's retirement observes
        //◆               the host Settled. An observation's claim returns with no pin. The fault itself is published
        //◆               unchanged.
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

        //◆ Invariant:    Whether the host keeps no created process it could not issue, after one SettleUnissued; a
        //◆               throwing port counts as not settled.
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

        //◆ Duty:
        //◆   Actor:      The acquisition slot
        //◆   Do:         An abandoned result, settled once by this owner alone: a created owned process takes the
        //◆               unpublished cleanup and is never admitted; a pin is released untouched; an independent
        //◆               creation's temporary pin is released and the process is never killed; a reservation with
        //◆               nothing created just ends; a created contained launch takes the unpublished contained cleanup;
        //◆               a late observation returns its claim, keeping each new pin owned and never admitted, and stops
        //◆               nothing; a faulted course was already settled by SettleFault. A throwing port leaves the
        //◆               resource retained, the reservation owed, or an independent pin held here, and is not rethrown,
        //◆               so the activity keeps serving its box; the scope's Retire or this owner's retirement still
        //◆               shows what stays owed.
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

        //◆ Duty:
        //◆   Actor:      The acquisition slot
        //◆   Do:         Under the monitor: abandons the course and answers its loss when the cut ended, the caller
        //◆               withdrew or root closure began, in that order; null while none of these holds.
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

        //◆ Duty:
        //◆   Actor:      The acquisition slot
        //◆   Do:         Waits, elapsed first, for the activity to end (or for its setup to have failed), until the cut
        //◆               lapses or the caller withdraws.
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
