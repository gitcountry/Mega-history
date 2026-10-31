//◆ Owns operation cancellation through actual callback and resource join.
//◆ Best-known arts: structured concurrency; explicit resource lifetime.
//◇ Minimal sufficiency: retains acting callbacks until join; no detached cancellation task.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Owns: this host execution's start/stop latch, one current/pending registration and its exact issued
    //◆  capability, cancellation sources, caller-registration handles, admitted delivery/callback counts and cleanup
    //◆  until quiescent. The small memory ledger is private representation here; no State forwards cancellation or owns
    //◆  a raw source.
    //◆ Excludes: provider effects, issuance, session identity allocation and interpreting cancellation as
    //◆  observed stop.
    //◆ Lifetime: construction is inert. Register reserves setup before external callback registration can
    //◆  run inline. Caller callbacks capture their exact registration identity and only request owned delivery; they do
    //◆  not call the binding-level stop or run Cancel inline. One delivery at most per registration runs Cancel outside
    //◆  memory locks; a blocked/throwing callback and queue/registration/disposal failure remain owed until actual
    //◆  completion/retry. CancellationTokenRegistration.Dispose may wait: its admitted cleanup remains owned too. A
    //◆  linked source must not transfer provider Cancel execution onto the caller. A protocol return, Chrome exit,
    //◆  disabled token or requested Dispose does not prove this join. No new same-slot registration while the earlier
    //◆  tail can still affect it.
    //◆ Bound: the existing private host serves one invocation/derived execution binding; no unbounded
    //◆  cross-run registry. PageLifecycle validates the current host/session binding before use. First stop of that
    //◆  binding latches closure before registration; a different known binding is refused without changing the owned
    //◆  one.
    //◆ Lifetime: the one slot is free only after its use finished or was refused, its delivery thread has
    //◆  ended (or none was started), its caller registration was disposed and its source was disposed; whichever of
    //◆  Register's refusal, Finish, the delivery's own end or Retire reaches that point frees it, so cleanup a call
    //◆  started progresses without a further call. A Cancel whose provider callback threw has still ended. Waits read
    //◆  the received clock outside the gate and sleep on a wake count; a wake timer firing after its wait only counts.
    internal sealed class OutstandingOperations : IOutstandingOperations
    {
        private readonly TimeProvider _time;
        private readonly object _gate = new object();
        private ExecutionBinding _binding;
        private bool _closed;
        private Operation _slot;
        private long _wakes;

        internal OutstandingOperations(TimeProvider time)
        {
            if (time == null) throw new ArgumentNullException(nameof(time));
            _time = time;
        }

        public OperationRegistrationStatus Register(ExecutionBinding binding, MonotonicCut operationCut, CancellationToken caller, out IOutstandingOperation operation)
        {
            operation = null;
            if (!Valid(binding)) return OperationRegistrationStatus.Invalid;
            CutEnd before = operationCut.End(_time.GetElapsedTime(operationCut.EntryTimestamp), caller.IsCancellationRequested);
            if (before == CutEnd.Expired) return OperationRegistrationStatus.Expired;
            if (before == CutEnd.Withdrawn) return OperationRegistrationStatus.Cancelled;
            Operation reserved;
            lock (_gate)
            {
                if (_binding == null) _binding = binding;
                else if (!Same(_binding, binding)) return OperationRegistrationStatus.Foreign;
                if (_closed) return OperationRegistrationStatus.Closed;
                if (_slot != null) return OperationRegistrationStatus.Busy;
                reserved = new Operation(this, operationCut, caller);
                _slot = reserved;
            }
            OperationRegistrationStatus status = reserved.SetUp() ? OperationRegistrationStatus.Registered : OperationRegistrationStatus.Unavailable;
            CutEnd after = operationCut.End(_time.GetElapsedTime(operationCut.EntryTimestamp), caller.IsCancellationRequested);
            bool deliver = false;
            lock (_gate)
            {
                if (status == OperationRegistrationStatus.Registered)
                {
                    if (after == CutEnd.Expired) status = OperationRegistrationStatus.Expired;
                    else if (after == CutEnd.Withdrawn) status = OperationRegistrationStatus.Cancelled;
                    else if (_closed) status = OperationRegistrationStatus.Closed;
                }
                if (status == OperationRegistrationStatus.Registered) deliver = reserved.PublishLocked();
                else reserved.RefuseLocked();
                ChangedLocked();
            }
            if (status != OperationRegistrationStatus.Registered)
            {
                reserved.ReleaseRegistration();
                return status;
            }
            if (deliver) reserved.StartDelivery();
            operation = reserved;
            return status;
        }

        public OperationStopStatus RequestStop(ExecutionBinding binding)
        {
            if (!Valid(binding)) return OperationStopStatus.Invalid;
            Operation deliver = null;
            OperationStopStatus answer;
            lock (_gate)
            {
                if (_binding == null) _binding = binding;
                else if (!Same(_binding, binding)) return OperationStopStatus.Foreign;
                _closed = true;
                Operation current = _slot;
                if (current == null || !current.CurrentLocked()) answer = OperationStopStatus.NothingRegistered;
                else
                {
                    answer = current.AdmittedLocked() ? OperationStopStatus.MayHaveStarted : OperationStopStatus.ClosedBeforeAdmission;
                    if (current.RequestDeliveryLocked()) deliver = current;
                }
                ChangedLocked();
            }
            if (deliver != null) deliver.StartDelivery();
            return answer;
        }

        public BrowserRetireStatus Retire(ExecutionBinding binding, MonotonicCut cut, CancellationToken caller, out int outstandingOperations)
        {
            if (!Valid(binding)) throw new ArgumentException("Retire needs a well-formed execution binding", nameof(binding));
            Operation current;
            bool deliver = false;
            lock (_gate)
            {
                if (_binding == null) _binding = binding;
                else if (!Same(_binding, binding)) throw new ArgumentException("Retire names another execution binding than the owned one", nameof(binding));
                _closed = true;
                current = _slot;
                if (current != null) deliver = current.RequestDeliveryLocked();
                ChangedLocked();
            }
            if (current != null)
            {
                if (deliver) current.StartDelivery();
                current.RetryCleanup();
            }
            CutEnd end = CutEnd.None;
            using (ITimer wake = Unarmed())
            using (CancellationTokenRegistration withdrawn = caller.Register(Wake, null))
            {
                while (true)
                {
                    long seen;
                    lock (_gate)
                    {
                        if (_slot == null) break;
                        seen = _wakes;
                    }
                    TimeSpan elapsed = _time.GetElapsedTime(cut.EntryTimestamp);
                    end = cut.End(elapsed, caller.IsCancellationRequested);
                    if (end != CutEnd.None) break;
                    wake.Change(MonotonicCut.ArmInterval(cut.Remaining(elapsed)), Timeout.InfiniteTimeSpan);
                    lock (_gate)
                    {
                        if (_slot != null && _wakes == seen) Monitor.Wait(_gate);
                    }
                }
            }
            lock (_gate) outstandingOperations = _slot == null ? 0 : 1;
            if (outstandingOperations == 0) return BrowserRetireStatus.Retired;
            if (end == CutEnd.Expired) return BrowserRetireStatus.Expired;
            if (end == CutEnd.Withdrawn) return BrowserRetireStatus.Cancelled;
            return BrowserRetireStatus.Owed;
        }

        public BindingStanding ReadBinding(ExecutionBinding binding)
        {
            if (!Valid(binding)) return BindingStanding.Invalid;
            lock (_gate)
            {
                if (_binding == null) return BindingStanding.Unbound;
                return Same(_binding, binding) ? BindingStanding.Owned : BindingStanding.Foreign;
            }
        }

        //◆ a wake timer created inactive; each waiter re-arms it before every wait from that wait's own
        //◆  remaining time, so a wake arriving early on the received clock is followed by a fresh arm, never by a wait
        //◆  with nothing left to wake it (MonotonicCut.ArmInterval).
        private ITimer Unarmed()
        {
            return _time.CreateTimer(Wake, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }

        private void Wake(object state)
        {
            lock (_gate) ChangedLocked();
        }

        private void ChangedLocked()
        {
            _wakes++;
            Monitor.PulseAll(_gate);
        }

        private static bool Valid(ExecutionBinding binding)
        {
            return binding != null && binding.Root != null && !string.IsNullOrEmpty(binding.Root.Identity) && !string.IsNullOrEmpty(binding.ExecutionId);
        }

        private static bool Same(ExecutionBinding owned, ExecutionBinding other)
        {
            return string.Equals(owned.Root.Identity, other.Root.Identity) && string.Equals(owned.ExecutionId, other.ExecutionId, StringComparison.OrdinalIgnoreCase) && string.Equals(owned.ActivationId, other.ActivationId);
        }

        private enum Use { Pending, Active, Finished, Refused }
        private enum Delivery { None, Starting, Ended, StartFailed }

        //◆ one registration: its source, caller registration and delivery thread. Every field is guarded by
        //◆  the owner's gate, except the token, source and caller registration SetUp writes once before publication.
        private sealed class Operation : IOutstandingOperation
        {
            private readonly OutstandingOperations _owner;
            private readonly MonotonicCut _cut;
            private readonly CancellationToken _caller;
            private CancellationTokenSource _source;
            private CancellationToken _token;
            private CancellationTokenRegistration _callerRegistration;
            private bool _callerRegistered;
            private Use _use = Use.Pending;
            private bool _admitted;
            private bool _deliveryWanted;
            private Delivery _delivery = Delivery.None;
            private bool _releasing;
            private bool _released;
            private bool _settled;

            internal Operation(OutstandingOperations owner, MonotonicCut cut, CancellationToken caller)
            {
                _owner = owner;
                _cut = cut;
                _caller = caller;
            }

            public CancellationToken Token { get { return _token; } }

            public ProviderUseAdmission TryAdmitProviderUse()
            {
                if (_cut.Lapsed(_owner._time.GetElapsedTime(_cut.EntryTimestamp))) return ProviderUseAdmission.Expired;
                if (_caller.IsCancellationRequested) return ProviderUseAdmission.Cancelled;
                lock (_owner._gate)
                {
                    if (_use != Use.Active || _owner._closed) return ProviderUseAdmission.Closed;
                    _admitted = true;
                    return ProviderUseAdmission.Admitted;
                }
            }

            public void AwaitNextPoll(TimeSpan interval)
            {
                TimeProvider time = _owner._time;
                long begun = time.GetTimestamp();
                using (ITimer wake = _owner.Unarmed())
                {
                    while (true)
                    {
                        long seen;
                        lock (_owner._gate)
                        {
                            if (_use != Use.Active || _owner._closed) return;
                            seen = _owner._wakes;
                        }
                        TimeSpan waited = time.GetElapsedTime(begun);
                        TimeSpan elapsed = time.GetElapsedTime(_cut.EntryTimestamp);
                        if (waited >= interval || _cut.Lapsed(elapsed) || _caller.IsCancellationRequested) return;
                        TimeSpan left = interval - waited;
                        TimeSpan remaining = _cut.Remaining(elapsed);
                        wake.Change(MonotonicCut.ArmInterval(left < remaining ? left : remaining), Timeout.InfiniteTimeSpan);
                        lock (_owner._gate)
                        {
                            if (_owner._wakes == seen) Monitor.Wait(_owner._gate);
                        }
                    }
                }
            }

            public OperationFinishStatus Finish(MonotonicCut cut, CancellationToken caller)
            {
                lock (_owner._gate)
                {
                    if (_use == Use.Active) _use = Use.Finished;
                    _owner.ChangedLocked();
                }
                ReleaseRegistration();
                CutEnd end = CutEnd.None;
                bool releaseFailed = false;
                using (ITimer wake = _owner.Unarmed())
                using (CancellationTokenRegistration withdrawn = caller.Register(_owner.Wake, null))
                {
                    while (true)
                    {
                        long seen;
                        lock (_owner._gate)
                        {
                            if (SettleLocked()) return OperationFinishStatus.Finished;
                            releaseFailed = !_released && !_releasing;
                            seen = _owner._wakes;
                        }
                        if (releaseFailed) break;
                        TimeSpan elapsed = _owner._time.GetElapsedTime(cut.EntryTimestamp);
                        end = cut.End(elapsed, caller.IsCancellationRequested);
                        if (end != CutEnd.None) break;
                        wake.Change(MonotonicCut.ArmInterval(cut.Remaining(elapsed)), Timeout.InfiniteTimeSpan);
                        lock (_owner._gate)
                        {
                            if (!_settled && _owner._wakes == seen) Monitor.Wait(_owner._gate);
                        }
                    }
                }
                if (end == CutEnd.Expired) return OperationFinishStatus.Expired;
                if (end == CutEnd.Withdrawn) return OperationFinishStatus.Cancelled;
                return OperationFinishStatus.Owed;
            }

            //◆ creates the source and the caller registration outside the gate; a caller already withdrawn
            //◆  runs the callback inline here, which only marks delivery wanted on this pending registration.
            internal bool SetUp()
            {
                try
                {
                    _source = new CancellationTokenSource();
                    _token = _source.Token;
                }
                catch (Exception)
                {
                    return false;
                }
                try
                {
                    _callerRegistration = _caller.Register(OnCallerWithdrawn);
                }
                catch (Exception)
                {
                    return false;
                }
                lock (_owner._gate) _callerRegistered = true;
                return true;
            }

            internal bool PublishLocked()
            {
                _use = Use.Active;
                if (!_deliveryWanted || _delivery != Delivery.None) return false;
                _delivery = Delivery.Starting;
                return true;
            }

            internal void RefuseLocked()
            {
                _use = Use.Refused;
            }

            internal bool CurrentLocked()
            {
                return _use == Use.Pending || _use == Use.Active;
            }

            internal bool AdmittedLocked()
            {
                return _admitted;
            }

            //◆ at most one delivery per registration: wanted while pending, started once active, retried
            //◆  only after a failed thread start, and never for a finished or refused use (nothing acts on its token).
            internal bool RequestDeliveryLocked()
            {
                if (_use == Use.Pending)
                {
                    _deliveryWanted = true;
                    return false;
                }
                if (_use != Use.Active || _delivery == Delivery.Starting || _delivery == Delivery.Ended) return false;
                _delivery = Delivery.Starting;
                return true;
            }

            internal void StartDelivery()
            {
                try
                {
                    var activity = new Thread(Deliver) { IsBackground = true, Name = "Mega browser operation cancellation" };
                    activity.Start();
                }
                catch (Exception)
                {
                    lock (_owner._gate)
                    {
                        _delivery = Delivery.StartFailed;
                        SettleLocked();
                        _owner.ChangedLocked();
                    }
                }
            }

            //◆ Retire's retry of a release or disposal that failed earlier; an active use keeps its caller
            //◆  registration.
            internal void RetryCleanup()
            {
                lock (_owner._gate)
                {
                    if (_use == Use.Pending || _use == Use.Active) return;
                }
                ReleaseRegistration();
            }

            //◆ disposes the caller registration once, outside the gate: the wait it may impose is only for
            //◆  this owner's own short callback. A throwing disposal keeps the registration owed for a retry.
            internal void ReleaseRegistration()
            {
                lock (_owner._gate)
                {
                    if (_releasing) return;
                    if (_released || !_callerRegistered)
                    {
                        _released = true;
                        SettleLocked();
                        _owner.ChangedLocked();
                        return;
                    }
                    _releasing = true;
                }
                bool released = false;
                try
                {
                    _callerRegistration.Dispose();
                    released = true;
                }
                catch (Exception)
                {
                }
                lock (_owner._gate)
                {
                    _releasing = false;
                    _released = released;
                    SettleLocked();
                    _owner.ChangedLocked();
                }
            }

            private void OnCallerWithdrawn()
            {
                bool deliver;
                lock (_owner._gate)
                {
                    deliver = RequestDeliveryLocked();
                    _owner.ChangedLocked();
                }
                if (deliver) StartDelivery();
            }

            private void Deliver()
            {
                try
                {
                    _source.Cancel();
                }
                catch (Exception)
                {
                }
                finally
                {
                    lock (_owner._gate)
                    {
                        _delivery = Delivery.Ended;
                        SettleLocked();
                        _owner.ChangedLocked();
                    }
                }
            }

            //◆ frees the slot once nothing of this registration can act; the source is disposed under the
            //◆  gate (its Dispose runs no callback), so a freed slot never has an undisposed source behind it.
            private bool SettleLocked()
            {
                if (_settled) return true;
                if (_use == Use.Pending || _use == Use.Active || _delivery == Delivery.Starting || !_released) return false;
                if (_source != null)
                {
                    try
                    {
                        _source.Dispose();
                    }
                    catch (Exception)
                    {
                        return false;
                    }
                }
                _settled = true;
                if (_owner._slot == this) _owner._slot = null;
                return true;
            }
        }
    }
}
