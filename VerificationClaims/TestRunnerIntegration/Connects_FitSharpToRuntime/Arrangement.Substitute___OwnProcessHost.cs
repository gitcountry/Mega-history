//◆ Reports this process as runner and launched host, without launching or pinning anything.
//◆ Best-known arts: consumer-local identity substitute.
//◇ Minimal sufficiency: exit release has no pin to release; no process-start claim.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    //◆ Launch answers Launched with this process and records the request; ReleaseExited answers NoPin and
    //◆  Retire answers Retired (nothing is owned). Register, Intervene and ObserveContainedMembers are never reached by
    //◆  the fixture side and fail the case if they are.
    internal sealed class OwnProcessHost : IOwnedProcessControl, IOwnedProcessRead
    {
        private readonly ProcessRef _self;
        internal LaunchRequest Launched;
        internal int LaunchCalls;

        internal OwnProcessHost(ProcessRef self)
        {
            _self = self;
        }

        public OwnedMembers ReadMembers(OwnedScope scope)
        {
            return new OwnedMembers(_self, ImmutableArray<ProcessRef>.Empty);
        }

        public LaunchResult Launch(LaunchRequest request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref LaunchCalls);
            Launched = request;
            return new LaunchResult(LaunchStatus.Launched, _self, 0, OwnedRefusal.None);
        }

        public ExitPinRelease ReleaseExited(ProcessRef process, MonotonicCut cut, CancellationToken cancellation)
        {
            return ExitPinRelease.NoPin;
        }

        public RetireOwnedResult Retire(RetireOwnedRequest request, CancellationToken cancellation)
        {
            return new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty);
        }

        public RegisterResult Register(RegisterRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("the fixture side registers no process");
        }

        public InterveneResult Intervene(InterveneRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("the fixture side never intervenes on a host");
        }

        public ContainedMembersResult ObserveContainedMembers(OwnedScope scope, MonotonicCut cut, CancellationToken cancellation)
        {
            throw new InvalidOperationException("the fixture side observes no contained members");
        }
    }
}
