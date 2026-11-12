//◆ Scope: Own operation cancellation through actual callback and resource join.
//◆ Best-known arts: structured concurrency; explicit resource lifetime.
//◇ Minimal sufficiency: retains acting callbacks until join; no detached cancellation task.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Scope:
    //◆   Covers:     One current or pending operation, exact capability, source, registration and cancellation delivery
    //◆               through join.
    //◆   Excludes:   Issuance, provider effects, session identity or an observed provider stop.
    //◆ Invariant:    Reserve before registration can call back inline. Callbacks request delivery for their exact
    //◆               registration only. Run Cancel on an owned thread outside memory gates. Failed setup, callback or
    //◆               disposal remains owned through cleanup. Free the slot only after use, delivery, caller
    //◆               registration and source are finished. No caller return or process exit proves that join.
    //◆ Invariant:    An exact first stop can latch before registration. A foreign binding changes nothing. Cleanup
    //◆               advances from whichever owner reaches quiescence, without a re-ask.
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

        //◆ Invariant:    Rearm before every wait from its remaining cut, including after an early wake.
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
            return binding != null && binding.Root != null && !string.IsNullOrEmpty(binding.Root.Identity)
                && ExecutionIdentity.IsAsciiExecutionId(binding.ExecutionId);
        }

        private static bool Same(ExecutionBinding owned, ExecutionBinding other)
        {
            return string.Equals(owned.Root.Identity, other.Root.Identity) && string.Equals(owned.ExecutionId, other.ExecutionId, StringComparison.OrdinalIgnoreCase) && string.Equals(owned.ActivationId, other.ActivationId);
        }

        private enum Use { Pending, Active, Finished, Refused }
        private enum Delivery { None, Starting, Ended, StartFailed }

        //◆ Invariant:    The gate owns fields except the source, token and registration written once before
        //◆               publication.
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

            //◆ Invariant:    An already withdrawn caller can invoke registration inline. It marks only the pending
            //◆               registration’s delivery request.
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

            //◆ Invariant:    Deliver once after setup activates the registration. Retry only failed delivery-thread
            //◆               start. A finished or refused use never receives delivery.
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

            internal void RetryCleanup()
            {
                lock (_owner._gate)
                {
                    if (_use == Use.Pending || _use == Use.Active) return;
                }
                ReleaseRegistration();
            }

            //◆ Invariant:    Dispose caller registration outside the gate. A throwing dispose retains the registration
            //◆               for retry.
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

            //◆ Invariant:    Free the slot only after source disposal. Its Dispose invokes no callback and can run
            //◆               under the gate.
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
