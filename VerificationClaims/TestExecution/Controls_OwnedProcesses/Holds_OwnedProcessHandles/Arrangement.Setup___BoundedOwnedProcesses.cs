//◆ Scope: Measures acquisition callers on their own threads under the run's owned watchdog.
using System;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    //◆ Invariant:    The returned-duration check uses real time, independent of the clock under test and the product
    //◆               cut. Ordinary throws keep their original stack. LastCaller records the actual Launch, Register
    //◆               and independent-launch caller. A stalled call stays under the acceptance run's owned watchdog.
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
    //◆   Do:         Run on the actual caller and check elapsed time after return. Preserve a fault and an elapsed
    //◆               overrun together. A stalled call remains in the owned acceptance run until its outer watchdog
    //◆               ends that whole run.
    internal static class BoundedCall
    {
        internal static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(10);

        internal static T Within<T>(Func<T> call, string what)
        {
            return Within(call, what, Watchdog);
        }

        internal static T Within<T>(Func<T> call, string what, TimeSpan watchdog)
        {
            var watch = Stopwatch.StartNew();
            T answer = default(T);
            ExceptionDispatchInfo failure = null;
            try { answer = call(); }
            catch (Exception thrown) { failure = ExceptionDispatchInfo.Capture(thrown); }
            watch.Stop();
            bool timely = watch.Elapsed <= watchdog;
            if (!timely && failure != null)
                throw new AggregateException(failure.SourceException,
                    new TimeoutException(what + " threw after the test's watchdog elapsed"));
            Assert.True(timely, what + " answered after the test's watchdog elapsed");
            if (failure != null) failure.Throw();
            return answer;
        }
    }
}
