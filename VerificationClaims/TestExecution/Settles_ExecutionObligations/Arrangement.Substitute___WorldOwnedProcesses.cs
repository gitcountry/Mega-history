// ◆ Consumer-local owned-process neighbour: adoption (Register and the scope Retire answer as the case sets them; by
//   default the participant has exited and the scope retires) and an independent launch that records each vector and
//   can hold a call until the case releases it (bounded); journaled.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations
{
    internal sealed class WorldOwnedProcesses : IOwnedProcessControl, IIndependentLaunch, IDisposable
    {
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(30);
        private readonly ObligationsWorld _world;
        private readonly List<IndependentLaunchRequest> _launches = new List<IndependentLaunchRequest>();
        private readonly List<CancellationToken> _tokens = new List<CancellationToken>();
        private readonly List<RegisterRequest> _registrations = new List<RegisterRequest>();
        private readonly ManualResetEventSlim _entered = new ManualResetEventSlim(false);
        private readonly ManualResetEventSlim _released = new ManualResetEventSlim(true);

        internal WorldOwnedProcesses(ObligationsWorld world) { _world = world; }

        internal IReadOnlyList<IndependentLaunchRequest> Launches { get { lock (_world.Gate) return _launches.ToArray(); } }
        internal IReadOnlyList<CancellationToken> LaunchTokens { get { lock (_world.Gate) return _tokens.ToArray(); } }

        // [Constraint] what adoption answers: Register (AlreadyExited by default, the participant gone) and the scope's
        //   Retire (Retired by default); every Register request is kept.
        internal RegisterStatus RegisterAnswer { get; set; } = RegisterStatus.AlreadyExited;
        internal RetireOwnedStatus RetireAnswer { get; set; } = RetireOwnedStatus.Retired;
        internal IReadOnlyList<RegisterRequest> Registrations { get { lock (_world.Gate) return _registrations.ToArray(); } }

        // [Constraint] while held, a launch call waits (bounded by the watchdog) until Release.
        internal void Hold() { _released.Reset(); }
        internal void Release() { _released.Set(); }
        internal bool AwaitLaunch() { return _entered.Wait(Watchdog); }

        public RegisterResult Register(RegisterRequest request, CancellationToken cancellation)
        {
            _world.Note("Register " + request.Scope.ScopeId + " pid " + request.Pid);
            lock (_world.Gate) _registrations.Add(request);
            RegisterStatus status = RegisterAnswer;
            return new RegisterResult(status, status == RegisterStatus.Registered ? new ProcessRef(request.Pid, request.ExpectedStartTime, request.Scope) : null, OwnedRefusal.None);
        }

        public RetireOwnedResult Retire(RetireOwnedRequest request, CancellationToken cancellation)
        {
            _world.Note("RetireScope " + request.Scope.ScopeId);
            return new RetireOwnedResult(RetireAnswer, ImmutableArray<ProcessRef>.Empty);
        }

        public IndependentLaunchResult LaunchIndependent(IndependentLaunchRequest request, CancellationToken cancellation)
        {
            lock (_world.Gate)
            {
                _launches.Add(request);
                _tokens.Add(cancellation);
            }
            _world.Note("LaunchIndependent");
            _entered.Set();
            if (!_released.Wait(Watchdog)) throw new TimeoutException("the case never released the held launch");
            return new IndependentLaunchResult(IndependentLaunchDisposition.Launched, IndependentCreation.Created, new ProcessRef(6300, ObligationsWorld.Start, null), 0, OwnedRefusal.None);
        }

        public LaunchResult Launch(LaunchRequest request, CancellationToken cancellation) { throw Unreached("Launch"); }
        public InterveneResult Intervene(InterveneRequest request, CancellationToken cancellation) { throw Unreached("Intervene"); }
        public ContainedMembersResult ObserveContainedMembers(OwnedScope scope, MonotonicCut cut, CancellationToken cancellation) { throw new InvalidOperationException("not reached by this owner's cases"); }
        public ExitPinRelease ReleaseExited(ProcessRef process, MonotonicCut cut, CancellationToken cancellation) { throw Unreached("ReleaseExited"); }

        public void Dispose() { _released.Set(); }

        private static Exception Unreached(string operation) { return new InvalidOperationException(operation + " is not part of this box's use of the process owner"); }
    }
}
