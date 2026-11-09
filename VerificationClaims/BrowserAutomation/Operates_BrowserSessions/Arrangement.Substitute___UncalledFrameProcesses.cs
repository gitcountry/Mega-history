//◆ Scope:        Refuses every process operation during frame-only binding and retirement.
//◆ Best-known arts: strict test double; forbidden-interaction checks.
//◇ Minimal sufficiency: No child is launched, adopted or retired to prove a frame control.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions
{
    internal sealed class UncalledFrameProcesses : IOwnedProcessControl
    {
        private int _calls;
        internal int Calls { get { return Volatile.Read(ref _calls); } }
        public LaunchResult Launch(LaunchRequest request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _calls);
            throw new InvalidOperationException("unexpected process launch");
        }
        public RegisterResult Register(RegisterRequest request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _calls);
            throw new InvalidOperationException("unexpected process registration");
        }
        public InterveneResult Intervene(InterveneRequest request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _calls);
            throw new InvalidOperationException("unexpected process intervention");
        }
        public RetireOwnedResult Retire(RetireOwnedRequest request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _calls);
            throw new InvalidOperationException("unexpected process retirement");
        }
        public ExitPinRelease ReleaseExited(ProcessRef process, MonotonicCut cut, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _calls);
            throw new InvalidOperationException("unexpected process pin release");
        }
        public ContainedMembersResult ObserveContainedMembers(OwnedScope scope, MonotonicCut cut, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _calls);
            throw new InvalidOperationException("unexpected process census");
        }
    }
}
