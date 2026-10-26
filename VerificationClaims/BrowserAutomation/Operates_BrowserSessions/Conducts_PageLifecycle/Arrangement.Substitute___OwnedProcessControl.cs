// ◆ Scripted IOwnedProcessControl for this unit's Protocol cases: only scope retirement is reached; it is recorded with
//   whether its cut was still live on the case's clock, and answers the case's scripted result.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    // [Constraint] the Protocol launches nothing itself (its provider does), so Launch, Register, Intervene and
    //   ReleaseExited fail the case if reached. B1 submits no termination under a lapsed cut or withdrawn caller, so
    //   whether the cut was live at the call is the fact a case checks.
    internal sealed class ScriptedOwnedProcessControl : IOwnedProcessControl
    {
        private readonly object _gate = new object();
        private readonly List<RetireOwnedRequest> _retires = new List<RetireOwnedRequest>();
        private readonly List<bool> _live = new List<bool>();
        private readonly TimeProvider _clock;

        internal ScriptedOwnedProcessControl(TimeProvider clock)
        {
            _clock = clock;
            RetireResult = new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty);
        }

        internal RetireOwnedResult RetireResult { get; set; }

        internal RetireOwnedRequest[] Retires()
        {
            lock (_gate) return _retires.ToArray();
        }

        // [Constraint] per Retire call: its cut not lapsed and its caller not withdrawn when it arrived.
        internal bool[] LiveAtRetire()
        {
            lock (_gate) return _live.ToArray();
        }

        public RetireOwnedResult Retire(RetireOwnedRequest request, CancellationToken cancellation)
        {
            bool live = request.Cut.End(_clock.GetElapsedTime(request.Cut.EntryTimestamp), cancellation.IsCancellationRequested) == CutEnd.None;
            lock (_gate)
            {
                _retires.Add(request);
                _live.Add(live);
            }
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
