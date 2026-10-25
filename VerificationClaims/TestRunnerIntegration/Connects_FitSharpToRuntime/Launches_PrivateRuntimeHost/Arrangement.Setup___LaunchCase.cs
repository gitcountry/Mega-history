// ◆ Owns the launch tests' clock, controlled wake/disposal, callers and unconditional drain after assertion failure.
using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Launches_PrivateRuntimeHost;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Launches_PrivateRuntimeHost
{
    internal sealed class LaunchCase : IDisposable
    {
        private readonly List<StartCall> _callers = new List<StartCall>();
        private Thread _delivery;
        private ExceptionDispatchInfo _deliveryFault;
        internal readonly LaunchClock Clock = new LaunchClock();
        internal readonly OwnedHost Host = new OwnedHost();
        internal readonly IRuntimeLaunch Subject;
        internal bool ExpectUnjoinedWake;
        internal readonly LaunchBootstrap Bootstrap = new LaunchBootstrap("pipe-private-47", "private-credential", "entry-digest");

        internal LaunchCase()
        {
            Subject = UnitFactory.Create(Host, Host, "C:\\Runtime\\host.exe", Clock);
        }

        internal MonotonicCut Cut() { return new MonotonicCut(Clock.GetTimestamp(), TimeSpan.FromSeconds(10)); }
        internal MonotonicCut EndedCut() { return new MonotonicCut(Clock.GetTimestamp(), TimeSpan.Zero); }
        internal RuntimeLaunchAnswer Start() { return Subject.Start("reused-script-label", Bootstrap, Cut(), CancellationToken.None); }
        internal StartCall BeginStart(MonotonicCut cut, CancellationToken cancellation)
        {
            var call = new StartCall(() => Subject.Start("reused-script-label", Bootstrap, cut, cancellation));
            _callers.Add(call);
            call.Begin();
            return call;
        }
        internal void BeginDelivery(TimeSpan amount)
        {
            _delivery = new Thread(() =>
            {
                try { Clock.Advance(amount); }
                catch (Exception error) { _deliveryFault = ExceptionDispatchInfo.Capture(error); }
            }) { IsBackground = true };
            _delivery.Start();
        }
        internal static void Until(Func<bool> condition, string observation)
        {
            var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);
            while (!condition())
            {
                if (DateTime.UtcNow >= deadline) throw new InvalidOperationException("missing observation: " + observation);
                Thread.Sleep(1);
            }
        }
        internal void JoinRetirement(IRuntimeLaunch subject)
        {
            using (var withdrawal = new CancellationTokenSource())
            {
                RuntimeLaunchRetireAnswer answer = RuntimeLaunchRetireAnswer.Owed;
                ExceptionDispatchInfo fault = null;
                var caller = new Thread(() =>
                {
                    try
                    {
                        while (!withdrawal.IsCancellationRequested)
                        {
                            answer = subject.Retire(Cut(), withdrawal.Token);
                            if (answer == RuntimeLaunchRetireAnswer.Retired) return;
                        }
                    }
                    catch (Exception error) { fault = ExceptionDispatchInfo.Capture(error); }
                }) { IsBackground = true };
                caller.Start();
                var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);
                while (!caller.Join(TimeSpan.FromMilliseconds(1)))
                {
                    Clock.Advance(TimeSpan.FromMilliseconds(100));
                    if (DateTime.UtcNow >= deadline) { withdrawal.Cancel(); break; }
                }
                if (!caller.Join(TimeSpan.FromSeconds(10))) throw new InvalidOperationException("owned retirement caller did not join");
                if (fault != null) fault.Throw();
                if (answer != RuntimeLaunchRetireAnswer.Retired)
                    throw new InvalidOperationException("launch arrangement retained an unfinished activity");
            }
        }
        public void Dispose()
        {
            Host.AllowLaunch.Set();
            Host.AllowRead.Set();
            Host.AllowRelease.Set();
            Host.Exited = true;
            Host.ScopeSettled = true;
            Clock.AllowCreate.Set();
            Clock.AllowCallback.Set();
            Clock.AllowDispose();
            foreach (StartCall call in _callers) call.Join();
            if (_delivery != null && !_delivery.Join(TimeSpan.FromSeconds(10)))
                throw new InvalidOperationException("owned callback delivery did not join");
            if (ExpectUnjoinedWake)
            {
                Clock.DrainFaultedDisposal();
                if (Subject.Retire(Cut(), CancellationToken.None) != RuntimeLaunchRetireAnswer.Owed)
                    throw new InvalidOperationException("faulted original wake completion lost its unjoined standing");
            }
            else JoinRetirement(Subject);
            if (Clock.ActiveTimers != 0) throw new InvalidOperationException("launch arrangement retained an undisposed timer");
            foreach (StartCall call in _callers) call.Dispose();
            Host.Dispose();
            Clock.Dispose();
            if (_deliveryFault != null) _deliveryFault.Throw();
        }
    }

    internal sealed class StartCall : IDisposable
    {
        private readonly Thread _thread;
        private ExceptionDispatchInfo _fault;
        private RuntimeLaunchAnswer _answer;
        internal StartCall(Func<RuntimeLaunchAnswer> start)
        {
            _thread = new Thread(() =>
            {
                try { _answer = start(); }
                catch (Exception error) { _fault = ExceptionDispatchInfo.Capture(error); }
            }) { IsBackground = true };
        }
        internal void Begin() { _thread.Start(); }
        internal void Join()
        {
            if (!_thread.Join(TimeSpan.FromSeconds(10))) throw new InvalidOperationException("owned Start caller did not join");
        }
        internal RuntimeLaunchAnswer Answer()
        {
            Join();
            if (_fault != null) _fault.Throw();
            return _answer;
        }
        public void Dispose() { Join(); }
    }

    internal sealed class LaunchClock : TimeProvider, IDisposable
    {
        private readonly object _gate = new object();
        private readonly List<WakeTimer> _timers = new List<WakeTimer>();
        private long _ticks;
        private int _arms;
        private int _armFailures;
        private int _falseArms;
        private int _disposeCalls;
        private int _joined;
        private int _disposalFaults;
        private readonly TaskCompletionSource<bool> _disposeRelease = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        internal readonly ManualResetEventSlim CreateEntered = new ManualResetEventSlim();
        internal readonly ManualResetEventSlim AllowCreate = new ManualResetEventSlim(true);
        internal readonly ManualResetEventSlim CallbackEntered = new ManualResetEventSlim();
        internal readonly ManualResetEventSlim AllowCallback = new ManualResetEventSlim(true);
        internal bool ThrowCreate;
        internal bool ThrowTimestampOnce;
        internal bool LapseAfterNextRead;
        internal bool ThrowChangeOnce;
        internal bool FalseChangeOnce;
        internal bool ThrowDisposeOnce;
        internal bool HoldDispose;
        internal bool HoldCallback;
        internal Action ArmFailureEffect;
        internal int Arms { get { return Volatile.Read(ref _arms); } }
        internal int ArmFailures { get { return Volatile.Read(ref _armFailures); } }
        internal int FalseArms { get { return Volatile.Read(ref _falseArms); } }
        internal int DisposeCalls { get { return Volatile.Read(ref _disposeCalls); } }
        internal int Joined { get { return Volatile.Read(ref _joined); } }
        internal int DisposalFaults { get { return Volatile.Read(ref _disposalFaults); } }
        internal int ActiveTimers
        {
            get { lock (_gate) { int count = 0; foreach (WakeTimer timer in _timers) if (!timer.ResourcesGone) count++; return count; } }
        }
        public override long TimestampFrequency { get { return TimeSpan.TicksPerSecond; } }
        public override long GetTimestamp()
        {
            lock (_gate)
            {
                if (ThrowTimestampOnce) { ThrowTimestampOnce = false; throw new InvalidOperationException("controlled clock fault"); }
                long timestamp = _ticks;
                if (LapseAfterNextRead) { LapseAfterNextRead = false; _ticks += TimeSpan.FromSeconds(11).Ticks; }
                return timestamp;
            }
        }
        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
        {
            CreateEntered.Set();
            if (!AllowCreate.Wait(TimeSpan.FromSeconds(10))) throw new InvalidOperationException("timer setup hold was not released");
            if (ThrowCreate) throw new InvalidOperationException("controlled wake setup fault");
            var timer = new WakeTimer(this, callback, state);
            lock (_gate) _timers.Add(timer);
            timer.Change(dueTime, period);
            return timer;
        }
        internal void Advance(TimeSpan amount)
        {
            var due = new List<WakeTimer>();
            lock (_gate)
            {
                _ticks += amount.Ticks;
                foreach (WakeTimer timer in _timers)
                {
                    if (!timer.Stopped && timer.Due.HasValue && timer.Due.Value <= _ticks)
                    {
                        timer.Due = null;
                        due.Add(timer);
                    }
                }
            }
            foreach (WakeTimer timer in due) timer.Deliver();
        }
        internal void AllowDispose() { _disposeRelease.TrySetResult(true); }
        internal void DrainFaultedDisposal()
        {
            WakeTimer[] timers;
            lock (_gate) timers = _timers.ToArray();
            foreach (WakeTimer timer in timers) timer.DrainFaultedDisposal();
        }
        internal void DeliverEarly()
        {
            WakeTimer[] timers;
            lock (_gate) timers = _timers.ToArray();
            foreach (WakeTimer timer in timers) if (!timer.Stopped && timer.Due.HasValue) timer.Deliver();
        }
        public void Dispose()
        {
            CreateEntered.Dispose();
            AllowCreate.Dispose();
            CallbackEntered.Dispose();
            AllowCallback.Dispose();
        }
        private sealed class WakeTimer : ITimer
        {
            private readonly LaunchClock _clock;
            private readonly TimerCallback _callback;
            private readonly object _state;
            private readonly TaskCompletionSource<bool> _callbacksGone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            private int _callbacks;
            private Task _disposal;
            private bool _disposalEnded;
            internal long? Due;
            internal bool Stopped;
            internal bool Joined;
            internal bool ResourcesGone { get { return Stopped && _callbacks == 0 && _disposalEnded; } }
            internal WakeTimer(LaunchClock clock, TimerCallback callback, object state) { _clock = clock; _callback = callback; _state = state; }
            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                lock (_clock._gate)
                {
                    if (_clock.ThrowChangeOnce && dueTime != Timeout.InfiniteTimeSpan)
                    {
                        _clock.ThrowChangeOnce = false;
                        if (_clock.ArmFailureEffect != null) _clock.ArmFailureEffect();
                        Interlocked.Increment(ref _clock._armFailures);
                        throw new InvalidOperationException("controlled wake arming fault");
                    }
                    if (_clock.FalseChangeOnce && dueTime != Timeout.InfiniteTimeSpan)
                    {
                        _clock.FalseChangeOnce = false;
                        if (_clock.ArmFailureEffect != null) _clock.ArmFailureEffect();
                        Interlocked.Increment(ref _clock._falseArms);
                        return false;
                    }
                    if (Stopped) return false;
                    Due = dueTime == Timeout.InfiniteTimeSpan ? (long?)null : _clock._ticks + dueTime.Ticks;
                    if (Due.HasValue) Interlocked.Increment(ref _clock._arms);
                    return true;
                }
            }
            internal void Deliver()
            {
                lock (_clock._gate)
                {
                    if (Stopped) return;
                    _callbacks++;
                }
                try
                {
                    _callback(_state);
                    if (_clock.HoldCallback)
                    {
                        _clock.CallbackEntered.Set();
                        if (!_clock.AllowCallback.Wait(TimeSpan.FromSeconds(10)))
                            throw new InvalidOperationException("callback hold was not released");
                    }
                }
                finally
                {
                    lock (_clock._gate)
                    {
                        _callbacks--;
                        if (Stopped && _callbacks == 0) _callbacksGone.TrySetResult(true);
                    }
                }
            }
            public void Dispose()
            {
                lock (_clock._gate)
                {
                    Stopped = true;
                    Due = null;
                    if (_callbacks == 0) _callbacksGone.TrySetResult(true);
                }
            }
            public ValueTask DisposeAsync()
            {
                Interlocked.Increment(ref _clock._disposeCalls);
                lock (_clock._gate)
                {
                    if (_disposal != null) return new ValueTask(Task.CompletedTask);
                    _disposal = Finish();
                    return new ValueTask(_disposal);
                }
            }
            internal void DrainFaultedDisposal()
            {
                Dispose();
                Task original;
                lock (_clock._gate) original = _disposal;
                try
                {
                    if (original == null || !original.Wait(TimeSpan.FromSeconds(10)))
                        throw new InvalidOperationException("arrangement-owned original wake disposal did not end");
                }
                catch (AggregateException error)
                {
                    if (error.InnerExceptions.Count != 1 || !(error.InnerException is InvalidOperationException)) throw;
                }
            }
            private async Task Finish()
            {
                try
                {
                    Dispose();
                    await _callbacksGone.Task;
                    if (_clock.HoldDispose) await _clock._disposeRelease.Task;
                    lock (_clock._gate)
                    {
                        if (_clock.ThrowDisposeOnce)
                        {
                            _clock.ThrowDisposeOnce = false;
                            Interlocked.Increment(ref _clock._disposalFaults);
                            throw new InvalidOperationException("controlled disposed-wake fault");
                        }
                        if (!Joined) { Joined = true; Interlocked.Increment(ref _clock._joined); }
                    }
                }
                finally { lock (_clock._gate) _disposalEnded = true; }
            }
        }
    }
}
