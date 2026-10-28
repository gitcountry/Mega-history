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
    // [Constraint] the Protocol launches and observes nothing itself (its provider does), so Launch, Register,
    //   Intervene, ReleaseExited and ObserveContainedMembers fail the case if reached. Each Retire is recorded with its
    //   exact request and whether its cut was live when it arrived; B1 requests its cleanup whatever that cut, so a
    //   case checks the original cut was passed, not that it was live.
    internal sealed class ScriptedOwnedProcessControl : IOwnedProcessControl
    {
        private readonly object _gate = new object();
        private readonly List<RetireOwnedRequest> _retires = new List<RetireOwnedRequest>();
        private readonly List<bool> _live = new List<bool>();
        private readonly List<int> _threads = new List<int>();
        private readonly List<CancellationToken> _tokens = new List<CancellationToken>();
        private readonly TimeProvider _clock;

        internal ScriptedOwnedProcessControl(TimeProvider clock)
        {
            _clock = clock;
            RetireResult = new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty);
        }

        internal RetireOwnedResult RetireResult { get; set; }
        internal Func<RetireOwnedRequest, CancellationToken, RetireOwnedResult> OnRetire { get; set; }
        internal Func<LaunchRequest, CancellationToken, LaunchResult> OnLaunch { get; set; }

        internal RetireOwnedRequest[] RetiresOn(int thread)
        {
            var found = new List<RetireOwnedRequest>();
            lock (_gate)
                for (int at = 0; at < _retires.Count; at++)
                    if (_threads[at] == thread) found.Add(_retires[at]);
            return found.ToArray();
        }

        internal CancellationToken[] TokensOn(int thread)
        {
            var found = new List<CancellationToken>();
            lock (_gate)
                for (int at = 0; at < _tokens.Count; at++)
                    if (_threads[at] == thread) found.Add(_tokens[at]);
            return found.ToArray();
        }

        internal bool[] LiveOn(int thread)
        {
            var found = new List<bool>();
            lock (_gate)
                for (int at = 0; at < _live.Count; at++)
                    if (_threads[at] == thread) found.Add(_live[at]);
            return found.ToArray();
        }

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
                _threads.Add(Thread.CurrentThread.ManagedThreadId);
                _tokens.Add(cancellation);
            }
            return OnRetire == null ? RetireResult : OnRetire(request, cancellation);
        }

        public LaunchResult Launch(LaunchRequest request, CancellationToken cancellation)
        {
            if (OnLaunch != null) return OnLaunch(request, cancellation);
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

        public ContainedMembersResult ObserveContainedMembers(OwnedScope scope, MonotonicCut cut, CancellationToken cancellation)
        {
            throw new NotSupportedException("the Protocol never observes contained members");
        }
    }
}
