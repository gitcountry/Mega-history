// ◆ A scripted single-writer authority (IExecutionAuthority): Acquire and Release answers as the case queues them.
using System.Collections.Generic;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    // [Constraint] Acquired or Existing carries one grant per binding (epoch GrantEpoch); queued statuses answer
    //   first, then Acquired and Released. AcquireHold parks Acquire after its request is recorded, so a case can
    //   act while the acquisition is in flight.
    internal sealed class ScriptedAuthority : IExecutionAuthority
    {
        internal const long GrantEpoch = 7;
        private readonly object _gate = new object();
        private readonly CallJournal _journal;
        private readonly Queue<AcquireStatus> _acquires = new Queue<AcquireStatus>();
        private readonly Queue<AuthorityReleaseStatus> _releases = new Queue<AuthorityReleaseStatus>();
        private readonly List<AcquireRequest> _acquireRequests = new List<AcquireRequest>();
        private readonly List<ReleaseRequest> _releaseRequests = new List<ReleaseRequest>();

        internal ScriptedAuthority(CallJournal journal) { _journal = journal; }

        // [Constraint] runs inside each Release call before it answers, so a case observes what preceded it.
        internal System.Action OnRelease { get; set; }

        internal Hold AcquireHold { get; set; }

        internal AcquireRequest[] AcquireRequests { get { lock (_gate) return _acquireRequests.ToArray(); } }
        internal ReleaseRequest[] ReleaseRequests { get { lock (_gate) return _releaseRequests.ToArray(); } }

        internal void QueueAcquire(params AcquireStatus[] answers)
        {
            lock (_gate) foreach (AcquireStatus answer in answers) _acquires.Enqueue(answer);
        }

        internal void QueueRelease(params AuthorityReleaseStatus[] answers)
        {
            lock (_gate) foreach (AuthorityReleaseStatus answer in answers) _releases.Enqueue(answer);
        }

        public AcquireResult Acquire(AcquireRequest request, CancellationToken cancellation)
        {
            _journal.Add("Acquire");
            AcquireStatus status;
            lock (_gate)
            {
                _acquireRequests.Add(request);
                status = _acquires.Count > 0 ? _acquires.Dequeue() : AcquireStatus.Acquired;
            }
            Hold hold = AcquireHold;
            if (hold != null) hold.Pass();
            bool granted = status == AcquireStatus.Acquired || status == AcquireStatus.Existing;
            WriterGrant grant = granted ? new WriterGrant(request.Binding, request.Holder, GrantEpoch, "fence-7", request.Purpose) : null;
            return new AcquireResult(status, grant, status == AcquireStatus.Refused ? AuthorityRefusal.Foreign : AuthorityRefusal.None);
        }

        public ReleaseResult Release(ReleaseRequest request, CancellationToken cancellation)
        {
            _journal.Add("Release");
            System.Action before = OnRelease;
            if (before != null) before();
            lock (_gate)
            {
                _releaseRequests.Add(request);
                AuthorityReleaseStatus status = _releases.Count > 0 ? _releases.Dequeue() : AuthorityReleaseStatus.Released;
                return new ReleaseResult(status, status == AuthorityReleaseStatus.Owed ? 1 : 0);
            }
        }
    }
}
