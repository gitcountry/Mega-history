// ◆ A scripted owned-process box: scope retirement and the actual Self offered by the separate read capability.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    // [Constraint] queued Retire statuses first, then Retired; nothing is launched, adopted or killed here.
    internal sealed class ScriptedProcesses : IOwnedProcessControl, IOwnedProcessRead
    {
        private readonly object _gate = new object();
        private readonly CallJournal _journal;
        private readonly Queue<RetireOwnedStatus> _retires = new Queue<RetireOwnedStatus>();
        private readonly List<RetireOwnedRequest> _requests = new List<RetireOwnedRequest>();
        private readonly List<OwnedScope> _reads = new List<OwnedScope>();

        internal ScriptedProcesses(CallJournal journal) { _journal = journal; }

        internal RetireOwnedRequest[] Requests { get { lock (_gate) return _requests.ToArray(); } }
        internal ProcessRef Self { get; set; }
        internal Func<OwnedScope, OwnedMembers> OnReadMembers { get; set; }
        internal OwnedScope[] Reads { get { lock (_gate) return _reads.ToArray(); } }

        public OwnedMembers ReadMembers(OwnedScope scope)
        {
            _journal.Add("ReadMembers");
            lock (_gate) _reads.Add(scope);
            Func<OwnedScope, OwnedMembers> read = OnReadMembers;
            return read == null ? new OwnedMembers(Self, ImmutableArray<ProcessRef>.Empty) : read(scope);
        }

        internal void QueueRetire(params RetireOwnedStatus[] answers)
        {
            lock (_gate) foreach (RetireOwnedStatus answer in answers) _retires.Enqueue(answer);
        }

        public RetireOwnedResult Retire(RetireOwnedRequest request, CancellationToken cancellation)
        {
            _journal.Add("RetireOwned");
            lock (_gate)
            {
                _requests.Add(request);
                RetireOwnedStatus status = _retires.Count > 0 ? _retires.Dequeue() : RetireOwnedStatus.Retired;
                return new RetireOwnedResult(status, ImmutableArray<ProcessRef>.Empty);
            }
        }

        public LaunchResult Launch(LaunchRequest request, CancellationToken cancellation) { throw new NotSupportedException("the lifecycle launches nothing"); }
        public RegisterResult Register(RegisterRequest request, CancellationToken cancellation) { throw new NotSupportedException("the lifecycle adopts nothing"); }
        public InterveneResult Intervene(InterveneRequest request, CancellationToken cancellation) { throw new NotSupportedException("the lifecycle kills no process itself"); }
        public ExitPinRelease ReleaseExited(ProcessRef process, MonotonicCut cut, CancellationToken cancellation) { throw new NotSupportedException("the lifecycle releases no pin"); }
        public ContainedMembersResult ObserveContainedMembers(OwnedScope scope, MonotonicCut cut, CancellationToken cancellation) { throw new InvalidOperationException("not reached by this owner's cases"); }
    }
}
