// ◆ Consumer-local single-writer neighbour over the world's state: Acquire, Release and ReadTenure by the authority's
//   public Contract (one holder at a time, a new epoch per grant, a released epoch's tenure Ended), journaled.
using System;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations
{
    internal sealed class WorldWriter : IExecutionAuthority, IAuthorityRead
    {
        private readonly ObligationsWorld _world;

        internal WorldWriter(ObligationsWorld world) { _world = world; }

        // [Constraint] another holder's live grant is Busy; the same holder's is Existing; a free exclusion grants the
        //   next epoch.
        public AcquireResult Acquire(AcquireRequest request, CancellationToken cancellation)
        {
            lock (_world.Gate)
            {
                WorldExecution execution = _world.Find(request.Binding);
                _world.Note("Acquire " + request.Binding.ExecutionId);
                _world.NoteAcquire(request.Binding.ExecutionId, request.Cut);
                if (_world.Lapsed(request.Cut)) return new AcquireResult(AcquireStatus.Expired, null, AuthorityRefusal.None);
                if (execution == null) return new AcquireResult(AcquireStatus.Refused, null, AuthorityRefusal.None);
                if (execution.Holder != null) return execution.Holder.Holder == request.Holder ? new AcquireResult(AcquireStatus.Existing, execution.Holder, AuthorityRefusal.None) : new AcquireResult(AcquireStatus.Busy, null, AuthorityRefusal.None);
                execution.Epoch++;
                execution.Holder = new WriterGrant(execution.Binding, request.Holder, execution.Epoch, "fence-" + execution.Epoch, request.Purpose);
                return new AcquireResult(AcquireStatus.Acquired, execution.Holder, AuthorityRefusal.None);
            }
        }

        public ReleaseResult Release(ReleaseRequest request, CancellationToken cancellation)
        {
            lock (_world.Gate)
            {
                WorldExecution execution = _world.Find(request.Grant.Binding);
                _world.Note("Release " + request.Grant.Binding.ExecutionId + " epoch " + request.Grant.Epoch);
                if (_world.Lapsed(request.Cut)) return new ReleaseResult(AuthorityReleaseStatus.Expired, 0);
                if (!ObligationsWorld.Current(execution, request.Grant)) return new ReleaseResult(AuthorityReleaseStatus.StaleAuthority, 0);
                execution.Ended.Add(execution.Holder.Epoch);
                execution.Holder = null;
                return new ReleaseResult(AuthorityReleaseStatus.Released, 0);
            }
        }

        // [Constraint] the current holder's epoch is Held; a released (or superseded) epoch Ended; one never issued is
        //   Unavailable.
        public TenureAnswer ReadTenure(ReadTenureRequest request, CancellationToken cancellation)
        {
            lock (_world.Gate)
            {
                WorldExecution execution = _world.Find(request.Binding);
                _world.Note("ReadTenure " + request.Binding.ExecutionId + " epoch " + request.Epoch);
                if (_world.Lapsed(request.Cut)) return new TenureAnswer(TenureStanding.Expired, 0);
                if (execution == null) return new TenureAnswer(TenureStanding.Unavailable, 0);
                if (execution.Holder != null && execution.Holder.Epoch == request.Epoch) return new TenureAnswer(TenureStanding.Held, execution.Epoch);
                if (execution.Ended.Contains(request.Epoch) || request.Epoch < execution.Epoch) return new TenureAnswer(TenureStanding.Ended, execution.Epoch);
                return new TenureAnswer(TenureStanding.Unavailable, execution.Epoch);
            }
        }

        public ReadAuthorityResult ReadAuthority(ReadAuthorityRequest request, CancellationToken cancellation) { throw new InvalidOperationException("ReadAuthority is not part of this box's use of the authority"); }
    }
}
