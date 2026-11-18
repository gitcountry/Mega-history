//◆ Scope: Bounds callers of acquisition-slot operations with independent threads and test watchdogs.
using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    //◆ Invariant:    The watchdog is real time, independent of the clock under test and of the product's own cut, and
    //◆               far above any answer these cases expect. A call that throws rethrows its own exception on the
    //◆               case's thread. LastCaller is the thread that made the last bounded call, the caller the product
    //◆               saw.
    internal sealed class BoundedOwnedProcesses : IOwnedProcessControl, IOwnedProcessRead, IIndependentLaunch
    {
        private readonly OwnedProcesses _inner;
        private readonly Action<OwnedScope> _rememberScope;
        private int _lastCaller;

        internal BoundedOwnedProcesses(OwnedProcesses inner, Action<OwnedScope> rememberScope)
        {
            _inner = inner;
            _rememberScope = rememberScope;
        }

        internal int LastCaller { get { return Volatile.Read(ref _lastCaller); } }

        public LaunchResult Launch(LaunchRequest request, CancellationToken cancellation)
        {
            if (request != null) _rememberScope(request.Scope);
            return BoundedCall.Within(() => { Volatile.Write(ref _lastCaller, Environment.CurrentManagedThreadId); return _inner.Launch(request, cancellation); }, "Launch");
        }

        public RegisterResult Register(RegisterRequest request, CancellationToken cancellation)
        {
            if (request != null) _rememberScope(request.Scope);
            return BoundedCall.Within(() => { Volatile.Write(ref _lastCaller, Environment.CurrentManagedThreadId); return _inner.Register(request, cancellation); }, "Register");
        }

        public IndependentLaunchResult LaunchIndependent(IndependentLaunchRequest request, CancellationToken cancellation)
        {
            return BoundedCall.Within(() => { Volatile.Write(ref _lastCaller, Environment.CurrentManagedThreadId); return _inner.LaunchIndependent(request, cancellation); }, "LaunchIndependent");
        }

        public InterveneResult Intervene(InterveneRequest request, CancellationToken cancellation)
        {
            return _inner.Intervene(request, cancellation);
        }

        public RetireOwnedResult Retire(RetireOwnedRequest request, CancellationToken cancellation)
        {
            if (request != null) _rememberScope(request.Scope);
            return _inner.Retire(request, cancellation);
        }

        public ExitPinRelease ReleaseExited(ProcessRef process, MonotonicCut cut, CancellationToken cancellation)
        {
            return _inner.ReleaseExited(process, cut, cancellation);
        }

        public ContainedMembersResult ObserveContainedMembers(OwnedScope scope, MonotonicCut cut, CancellationToken cancellation)
        {
            _rememberScope(scope);
            return BoundedCall.Within(() => _inner.ObserveContainedMembers(scope, cut, cancellation), "ObserveContainedMembers");
        }

        public OwnedMembers ReadMembers(OwnedScope scope)
        {
            return _inner.ReadMembers(scope);
        }
    }

    //◆ Duty:
    //◆   Actor:      The watchdog arrangement
    //◆   Do:         One call on a dedicated background thread, joined for at most its watchdog (Watchdog unless the
    //◆               call names a longer one); a call still running then fails the case and is left parked on its own
    //◆               thread, so the run goes on to the next case.
    internal static class BoundedCall
    {
        internal static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(10);

        internal static T Within<T>(Func<T> call, string what)
        {
            return Within(call, what, Watchdog);
        }

        internal static T Within<T>(Func<T> call, string what, TimeSpan watchdog)
        {
            T answer = default(T);
            ExceptionDispatchInfo failure = null;
            var thread = new Thread(() =>
            {
                try { answer = call(); }
                catch (Exception thrown) { failure = ExceptionDispatchInfo.Capture(thrown); }
            }) { IsBackground = true, Name = "bounded test call" };
            thread.Start();
            Assert.True(thread.Join(watchdog), what + " did not answer within the test's watchdog");
            if (failure != null) failure.Throw();
            return answer;
        }
    }
}
