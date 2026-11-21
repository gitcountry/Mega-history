//◆ Scope: Owns launch-case clocks, held wake/disposal, callers and drain after assertion failure.
using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Launches_PrivateRuntimeHost;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Launches_PrivateRuntimeHost
{
    internal sealed class LaunchCase
    {
        internal static void Run(Action<LaunchCase> body)
        {
            var test = new LaunchCase();
            Exception primary = null;
            try { body(test); }
            catch (Exception error) { primary = error; }
            try { test.End(); }
            catch (Exception cleanup)
            {
                if (primary != null) throw new AggregateException(primary, cleanup);
                throw;
            }
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
        }

        private readonly List<StartCall> _callers = new List<StartCall>();
        private readonly List<IRuntimeLaunch> _subjects = new List<IRuntimeLaunch>();
        private bool _ended;
        private Thread _delivery;
        private ExceptionDispatchInfo _deliveryFault;
        internal readonly LaunchClock Clock = new LaunchClock();
        internal readonly OwnedHost Host = new OwnedHost();
        internal readonly IRuntimeLaunch Subject;
        internal bool ExpectUnjoinedWake;
        internal readonly LaunchBootstrap Bootstrap = new LaunchBootstrap("pipe-private-47", "private-credential", "entry-digest");

        internal LaunchCase()
        {
            Subject = CreateSubject();
        }

        internal IRuntimeLaunch CreateSubject()
        {
            IRuntimeLaunch subject = UnitFactory.Create(Host, Host, "C:\\Runtime\\host.exe", Clock);
            _subjects.Add(subject);
            return subject;
        }

        internal MonotonicCut Cut() { return new MonotonicCut(Clock.GetTimestamp(), TimeSpan.FromSeconds(10)); }
        internal MonotonicCut EndedCut() { return new MonotonicCut(Clock.GetTimestamp(), TimeSpan.Zero); }
        internal RuntimeLaunchAnswer Start() { return Subject.Start(Bootstrap, Cut(), CancellationToken.None); }
        internal StartCall BeginStart(MonotonicCut cut, CancellationToken cancellation)
        {
            var call = new StartCall(() => Subject.Start(Bootstrap, cut, cancellation));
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
        //◆ Duty:
        //◆   Actor:      The arrangement.
        //◆   Do:         Release holds and attempt each caller, delivery and subject join independently. Keep faults
        //◆               together and retain gates while any actual user or timer remains unjoined.
        internal void End()
        {
            if (_ended) return;
            var failures = new List<Exception>();
            Attempt(Host.AllowLaunch.Set, failures);
            Attempt(Host.AllowRead.Set, failures);
            Attempt(Host.AllowRelease.Set, failures);
            Host.Exited = true;
            Host.ScopeSettled = true;
            Attempt(Clock.AllowCreate.Set, failures);
            Attempt(Clock.AllowCallback.Set, failures);
            Attempt(Clock.AllowDispose, failures);
            bool callersJoined = true;
            foreach (StartCall call in _callers)
            {
                try
                {
                    call.Join();
                    Exception fault = call.TakeUnobservedFault();
                    if (fault != null) failures.Add(fault);
                }
                catch (Exception error) { callersJoined = false; failures.Add(error); }
            }
            bool deliveryJoined = true;
            try
            {
                if (_delivery != null && !_delivery.Join(TimeSpan.FromSeconds(10)))
                    throw new InvalidOperationException("owned callback delivery did not join; its gates are retained");
                if (_deliveryFault != null)
                {
                    failures.Add(_deliveryFault.SourceException);
                    _deliveryFault = null;
                }
            }
            catch (Exception error) { deliveryJoined = false; failures.Add(error); }
            bool subjectsJoined = true;
            for (int index = _subjects.Count - 1; index >= 0; index--)
            {
                try
                {
                    IRuntimeLaunch subject = _subjects[index];
                    if (ExpectUnjoinedWake && ReferenceEquals(subject, Subject))
                    {
                        Clock.DrainFaultedDisposal();
                        MonotonicCut cut = Cut();
                        RuntimeLaunchRetireAnswer answer = subject.Retire(cut, CancellationToken.None);
                        if (answer != RuntimeLaunchRetireAnswer.Owed
                            || cut.End(Clock.GetElapsedTime(cut.EntryTimestamp), false) != CutEnd.None)
                            throw new InvalidOperationException("faulted wake did not join on a live retirement cut");
                    }
                    else JoinRetirement(subject);
                }
                catch (Exception error) { subjectsJoined = false; failures.Add(error); }
            }
            bool timersGone = Clock.ActiveTimers == 0;
            if (!timersGone)
                failures.Add(new InvalidOperationException("launch arrangement retained an undisposed timer and its gates"));
            if (callersJoined && deliveryJoined && subjectsJoined && timersGone)
            {
                int beforeDisposal = failures.Count;
                Attempt(Host.Dispose, failures);
                Attempt(Clock.Dispose, failures);
                if (failures.Count == beforeDisposal) _ended = true;
            }
            if (failures.Count != 0) throw new AggregateException("launch arrangement cleanup failed", failures);
        }

        private static void Attempt(Action step, List<Exception> failures)
        {
            try { step(); }
            catch (Exception error) { failures.Add(error); }
        }
    }

    internal sealed class StartCall
    {
        private readonly Thread _thread;
        private ExceptionDispatchInfo _fault;
        private RuntimeLaunchAnswer _answer;
        private bool _answerTaken;
        private bool _faultReported;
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
            _answerTaken = true;
            if (_fault != null) _fault.Throw();
            return _answer;
        }
        internal Exception TakeUnobservedFault()
        {
            if (_answerTaken || _faultReported || _fault == null) return null;
            _faultReported = true;
            return _fault.SourceException;
        }
    }
}
