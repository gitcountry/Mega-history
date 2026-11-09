//◆ Scope:        Supplies scope-specific process identities and cleanup facts to private-host launch cases.
//◆ Best-known arts: coherent neighbor substitute; exact identity separation.
//◇ Minimal sufficiency: models only the public owned-process contract.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Launches_PrivateRuntimeHost
{
    internal sealed class OwnedHost : IOwnedProcessControl, IOwnedProcessRead
    {
        private readonly object _gate = new object();
        private readonly List<MonotonicCut> _retireCuts = new List<MonotonicCut>();
        private readonly List<MonotonicCut> _releaseCuts = new List<MonotonicCut>();
        private int _launchCalls;
        private int _retireCalls;
        private int _releaseCalls;
        private int _interveneCalls;
        internal readonly ManualResetEventSlim LaunchEntered = new ManualResetEventSlim();
        internal readonly ManualResetEventSlim ReadEntered = new ManualResetEventSlim();
        internal readonly ManualResetEventSlim AllowRead = new ManualResetEventSlim(true);
        internal readonly ManualResetEventSlim AllowLaunch = new ManualResetEventSlim(true);
        internal readonly ManualResetEventSlim ReleaseEntered = new ManualResetEventSlim();
        internal readonly ManualResetEventSlim AllowRelease = new ManualResetEventSlim(true);
        internal bool SelfAvailable = true;
        internal bool ThrowRead;
        internal LaunchStatus Status = LaunchStatus.Launched;
        internal OwnedRefusal Refusal = OwnedRefusal.None;
        internal bool UnknownIdentity;
        internal bool ThrowLaunch;
        internal bool ThrowRetireOnce;
        internal bool ThrowReleaseOnce;
        internal volatile bool ScopeSettled = true;
        internal volatile bool Exited;
        internal volatile bool PinAbsent;
        internal Action AfterLaunch;
        internal LaunchRequest Request;
        internal OwnedScope ReadScope;
        internal OwnedScope RetiredScope;
        internal ProcessRef ReturnedHost;
        internal ProcessRef ReleasedHost;
        internal CancellationToken ReleaseCancellation;
        internal int LaunchCalls { get { return Volatile.Read(ref _launchCalls); } }
        internal int RetireCalls { get { return Volatile.Read(ref _retireCalls); } }
        internal int ReleaseCalls { get { return Volatile.Read(ref _releaseCalls); } }
        internal int InterveneCalls { get { return Volatile.Read(ref _interveneCalls); } }
        internal MonotonicCut[] RetireCuts { get { lock (_gate) return _retireCuts.ToArray(); } }
        internal MonotonicCut[] ReleaseCuts { get { lock (_gate) return _releaseCuts.ToArray(); } }

        public OwnedMembers ReadMembers(OwnedScope scope)
        {
            ReadScope = scope;
            ReadEntered.Set();
            if (!AllowRead.Wait(TimeSpan.FromSeconds(10))) throw new InvalidOperationException("Self read hold was not released");
            if (ThrowRead) throw new InvalidOperationException("controlled Self read fault");
            return new OwnedMembers(SelfAvailable ? new ProcessRef(2718,
                new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.FromHours(-4)), scope) : null,
                ImmutableArray<ProcessRef>.Empty);
        }

        public LaunchResult Launch(LaunchRequest request, CancellationToken cancellation)
        {
            Request = request;
            int number = Interlocked.Increment(ref _launchCalls);
            ReturnedHost = UnknownIdentity || Status == LaunchStatus.Unknown || Status == LaunchStatus.Failed || Status == LaunchStatus.Refused
                ? null : new ProcessRef(3140 + number,
                    new DateTimeOffset(2026, 1, 2, 8, 0, 0, TimeSpan.Zero).AddSeconds(number), request.Scope);
            var answer = new LaunchResult(Status, ReturnedHost, Status == LaunchStatus.Failed ? 5 : 0, Refusal);
            LaunchEntered.Set();
            if (!AllowLaunch.Wait(TimeSpan.FromSeconds(10))) throw new InvalidOperationException("launch hold was not released");
            if (AfterLaunch != null) AfterLaunch();
            if (ThrowLaunch) throw new InvalidOperationException("controlled launch fault after possible creation");
            return answer;
        }

        public RetireOwnedResult Retire(RetireOwnedRequest request, CancellationToken cancellation)
        {
            RetiredScope = request.Scope;
            lock (_gate) _retireCuts.Add(request.Cut);
            Interlocked.Increment(ref _retireCalls);
            if (ThrowRetireOnce) { ThrowRetireOnce = false; throw new InvalidOperationException("controlled scope fault"); }
            return new RetireOwnedResult(ScopeSettled ? RetireOwnedStatus.Retired : RetireOwnedStatus.Owed,
                ReturnedHost == null || ScopeSettled ? ImmutableArray<ProcessRef>.Empty : ImmutableArray.Create(ReturnedHost));
        }

        public ContainedMembersResult ObserveContainedMembers(OwnedScope scope, MonotonicCut cut, CancellationToken cancellation) { throw new InvalidOperationException("not reached by this owner's cases"); }

        public ExitPinRelease ReleaseExited(ProcessRef process, MonotonicCut cut, CancellationToken cancellation)
        {
            ReleasedHost = process;
            ReleaseCancellation = cancellation;
            lock (_gate) _releaseCuts.Add(cut);
            Interlocked.Increment(ref _releaseCalls);
            ReleaseEntered.Set();
            if (!AllowRelease.Wait(TimeSpan.FromSeconds(10))) throw new InvalidOperationException("release hold was not released");
            if (ThrowReleaseOnce) { ThrowReleaseOnce = false; throw new InvalidOperationException("controlled passive release fault"); }
            if (cancellation.IsCancellationRequested) return ExitPinRelease.Cancelled;
            return PinAbsent ? ExitPinRelease.NoPin : Exited ? ExitPinRelease.Released : ExitPinRelease.Owed;
        }

        public RegisterResult Register(RegisterRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("private launch must not adopt");
        }

        public InterveneResult Intervene(InterveneRequest request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _interveneCalls);
            throw new InvalidOperationException("private launch must not intervene");
        }

        internal void Dispose()
        {
            LaunchEntered.Dispose();
            ReadEntered.Dispose();
            AllowRead.Dispose();
            AllowLaunch.Dispose();
            ReleaseEntered.Dispose();
            AllowRelease.Dispose();
        }
    }
}
