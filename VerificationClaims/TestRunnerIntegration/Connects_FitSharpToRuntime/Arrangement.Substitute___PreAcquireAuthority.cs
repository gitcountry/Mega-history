// ◆ Local grant metadata for the pre-acquisition Pair; this owns no native writer exclusion or durable epoch.
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    internal sealed class PreAcquireAuthority : IExecutionAuthority
    {
        private readonly object _gate = new object();
        private WriterGrant _grant;
        private bool _released;
        private readonly PreAcquireOrder _order;
        private long _releaseOrder;
        internal readonly List<AcquireRequest> Acquires = new List<AcquireRequest>();
        internal PreAcquireAuthority(PreAcquireOrder order) { _order = order; }
        internal bool Released { get { lock (_gate) return _released; } }
        internal long ReleaseOrder { get { lock (_gate) return _releaseOrder; } }
        internal WriterGrant Grant { get { lock (_gate) return _grant; } }
        internal bool Active(WriterGrant grant) { lock (_gate) return ReferenceEquals(_grant, grant) && !_released; }

        public AcquireResult Acquire(AcquireRequest request, CancellationToken cancellation)
        {
            CutEnd end = PreAcquireCase.End(request.Cut, cancellation);
            if (end != CutEnd.None) return new AcquireResult(end == CutEnd.Expired ? AcquireStatus.Expired : AcquireStatus.Cancelled, null, AuthorityRefusal.None);
            lock (_gate)
            {
                Acquires.Add(request);
                if (_released) return new AcquireResult(AcquireStatus.Refused, null, AuthorityRefusal.Foreign);
                if (_grant != null)
                {
                    bool same = PreAcquireCase.Same(_grant.Binding, request.Binding) && _grant.Holder == request.Holder && _grant.Purpose == request.Purpose;
                    return new AcquireResult(same ? AcquireStatus.Existing : AcquireStatus.Refused, same ? _grant : null, same ? AuthorityRefusal.None : AuthorityRefusal.Foreign);
                }
                _grant = new WriterGrant(request.Binding, request.Holder, 1, "local-pair-fence", request.Purpose);
                return new AcquireResult(AcquireStatus.Acquired, _grant, AuthorityRefusal.None);
            }
        }

        public ReleaseResult Release(ReleaseRequest request, CancellationToken cancellation)
        {
            CutEnd end = PreAcquireCase.End(request.Cut, cancellation);
            if (end != CutEnd.None) return new ReleaseResult(end == CutEnd.Expired ? AuthorityReleaseStatus.Expired : AuthorityReleaseStatus.Cancelled, 0);
            lock (_gate)
            {
                PreAcquireCase.Require(_grant != null && ReferenceEquals(request.Grant, _grant), "foreign local grant release");
                if (!_released)
                {
                    _released = true;
                    _releaseOrder = _order.Next();
                }
                return new ReleaseResult(AuthorityReleaseStatus.Released, 0);
            }
        }
    }
}
