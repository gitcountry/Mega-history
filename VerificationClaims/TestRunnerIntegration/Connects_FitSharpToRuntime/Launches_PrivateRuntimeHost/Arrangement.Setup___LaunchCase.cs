//◆ Owns launch-case clocks, held wake/disposal, callers and drain after assertion failure.
//◆ Best-known arts: failure-safe resource ownership; independent joins.
//◇ Minimal sufficiency: one case lifetime; no shared live launch state.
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
}
