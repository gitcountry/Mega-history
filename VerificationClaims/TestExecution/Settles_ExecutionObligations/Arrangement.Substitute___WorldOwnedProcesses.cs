// ◆ Consumer-local owned-process neighbour: adoption (every recorded participant has exited, so Register answers
//   AlreadyExited and Retire Retired) and an independent launch that records each vector and can hold a call until
//   the case releases it (bounded); journaled.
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
        private readonly ManualResetEventSlim _entered = new ManualResetEventSlim(false);
        private readonly ManualResetEventSlim _released = new ManualResetEventSlim(true);

        internal WorldOwnedProcesses(ObligationsWorld world) { _world = world; }

        internal IReadOnlyList<IndependentLaunchRequest> Launches { get { lock (_world.Gate) return _launches.ToArray(); } }
        internal IReadOnlyList<CancellationToken> LaunchTokens { get { lock (_world.Gate) return _tokens.ToArray(); } }

        // [Constraint] while held, a launch call waits (bounded by the watchdog) until Release.
        internal void Hold() { _released.Reset(); }
        internal void Release() { _released.Set(); }
        internal bool AwaitLaunch() { return _entered.Wait(Watchdog); }

        public RegisterResult Register(RegisterRequest request, CancellationToken cancellation)
        {
            _world.Note("Register " + request.Scope.ScopeId + " pid " + request.Pid);
            return new RegisterResult(RegisterStatus.AlreadyExited, null, OwnedRefusal.None);
        }

        public RetireOwnedResult Retire(RetireOwnedRequest request, CancellationToken cancellation)
        {
            _world.Note("RetireScope " + request.Scope.ScopeId);
            return new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty);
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
        public ExitPinRelease ReleaseExited(ProcessRef process, MonotonicCut cut, CancellationToken cancellation) { throw Unreached("ReleaseExited"); }

        public void Dispose() { _released.Set(); }

        private static Exception Unreached(string operation) { return new InvalidOperationException(operation + " is not part of this box's use of the process owner"); }
    }
}
