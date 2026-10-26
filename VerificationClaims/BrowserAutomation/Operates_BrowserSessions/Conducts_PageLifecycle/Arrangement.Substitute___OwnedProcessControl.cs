// ◆ Scripted IOwnedProcessControl for this unit's Protocol cases: only scope retirement is reached; it is recorded and
//   answers the case's scripted result.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    // [Constraint] the Protocol launches nothing itself (its provider does), so Launch, Register, Intervene and
    //   ReleaseExited fail the case if reached.
    internal sealed class ScriptedOwnedProcessControl : IOwnedProcessControl
    {
        private readonly object _gate = new object();
        private readonly List<RetireOwnedRequest> _retires = new List<RetireOwnedRequest>();

        internal ScriptedOwnedProcessControl()
        {
            RetireResult = new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty);
        }

        internal RetireOwnedResult RetireResult { get; set; }

        internal RetireOwnedRequest[] Retires()
        {
            lock (_gate) return _retires.ToArray();
        }

        public RetireOwnedResult Retire(RetireOwnedRequest request, CancellationToken cancellation)
        {
            lock (_gate) _retires.Add(request);
            return RetireResult;
        }

        public LaunchResult Launch(LaunchRequest request, CancellationToken cancellation)
        {
            throw new NotSupportedException("the Protocol never launches");
        }

        public RegisterResult Register(RegisterRequest request, CancellationToken cancellation)
        {
            throw new NotSupportedException("the Protocol never registers");
        }

        public InterveneResult Intervene(InterveneRequest request, CancellationToken cancellation)
        {
            throw new NotSupportedException("the Protocol never intervenes on a process");
        }

        public ExitPinRelease ReleaseExited(ProcessRef process, MonotonicCut cut, CancellationToken cancellation)
        {
            throw new NotSupportedException("the Protocol never releases a pin");
        }
    }
}
