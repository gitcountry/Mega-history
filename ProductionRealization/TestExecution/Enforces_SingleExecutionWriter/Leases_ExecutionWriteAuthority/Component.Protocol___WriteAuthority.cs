// ◆ Grants, release and native-work admission over the ledger and the process-held lock file.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority
{
    // [Constraint] Protocol: Acquire: refuse a malformed request (Invalid) or a binding of another storage root
    //   (Foreign); then the cut; then the ledger: Existing hands back the same live holder's grant with no store call,
    //   Busy or Pending (Unavailable) touch nothing. Reserved: TakeExclusion (Busy retried, below) -> ReadEpoch (Absent
    //   is 0) -> the cut again -> WriteEpoch(current + 1, a fresh fence, expected current) -> install the grant.
    //   Anything short of a committed write grants nothing and abandons the exclusion the store may hold (Abandon).
    // [Constraint] Every answer is classified elapsed-first at the end of its call (Expired, then Cancelled), whatever
    //   the store established. A grant installed by a call answered Expired stays live, so the holder's retry answers
    //   Existing with it, as for any lost reply.
    // [Constraint] Protocol: Release: the ledger closes admission and reads the acting count in one step; Owed while
    //   any tail acts; otherwise ReleaseExclusion, and only its Released confirms the release. Any other outcome of
    //   that native attempt (it may have closed the handle and still lapsed) leaves the tenure Retained until a later
    //   Release confirms it, while the answer itself stays elapsed-first.
    internal sealed class WriteAuthority : IExecutionAuthority, IAuthorityRead, IExecutionWriteTail
    {
        // [Constraint] A store Busy can be a reader's momentary exclusive probe (IAuthorityStore.ProbeExclusion), so a
        //   take is retried back to back while the cut allows, at most this many attempts, before Busy is answered.
        private const int TakeAttempts = 4;

        private static readonly TimeSpan AbandonmentBudget = TimeSpan.FromSeconds(5);

        private readonly StorageRoot _root;
        private readonly IAuthorityStore _store;
        private readonly TimeProvider _time;
        private readonly AuthorityLedger _ledger;

        internal WriteAuthority(StorageRoot root, IAuthorityStore store, TimeProvider time)
        {
            _root = root;
            _store = store;
            _time = time;
            _ledger = new AuthorityLedger();
        }

        public AcquireResult Acquire(AcquireRequest request, CancellationToken cancellation)
        {
            string key = null;
            AuthorityRefusal refusal = request == null ? AuthorityRefusal.Invalid : Check(request.Binding, out key);
            if (refusal == AuthorityRefusal.None && (string.IsNullOrEmpty(request.Holder) || !Defined(request.Purpose))) refusal = AuthorityRefusal.Invalid;
            if (refusal != AuthorityRefusal.None) return new AcquireResult(AcquireStatus.Refused, null, refusal);
            MonotonicCut cut = request.Cut;
            CutEnd end = End(cut, cancellation);
            if (end != CutEnd.None) return Acquired(end, AcquireStatus.Expired, null);
            WriterGrant existing;
            LedgerAcquire reservation = _ledger.ReserveAcquire(key, request.Binding, request.Holder, request.Purpose, out existing);
            if (reservation == LedgerAcquire.Existing) return Acquired(End(cut, cancellation), AcquireStatus.Existing, existing);
            if (reservation == LedgerAcquire.Busy) return Acquired(End(cut, cancellation), AcquireStatus.Busy, null);
            if (reservation == LedgerAcquire.Pending) return Acquired(End(cut, cancellation), AcquireStatus.Unavailable, null);
            WriterGrant grant = null;
            AcquireStatus status;
            try
            {
                status = TakeAndAdvance(key, request, cut, cancellation, out grant);
            }
            finally
            {
                if (grant == null) _ledger.AbandonAcquire(key);
            }
            return Acquired(End(cut, cancellation), status, grant);
        }

        public ReleaseResult Release(ReleaseRequest request, CancellationToken cancellation)
        {
            WriterGrant grant = request == null ? null : request.Grant;
            string key;
            if (!WellFormed(grant, out key)) return new ReleaseResult(AuthorityReleaseStatus.StaleAuthority, 0);
            MonotonicCut cut = request.Cut;
            CutEnd end = End(cut, cancellation);
            if (end != CutEnd.None) return Released(end, AuthorityReleaseStatus.Expired, 0);
            int acting;
            LedgerRelease step = _ledger.CloseAdmission(key, grant, out acting);
            if (step == LedgerRelease.Stale) return Released(End(cut, cancellation), AuthorityReleaseStatus.StaleAuthority, 0);
            if (step == LedgerRelease.Released) return Released(End(cut, cancellation), AuthorityReleaseStatus.Released, 0);
            if (step == LedgerRelease.Pending) return Released(End(cut, cancellation), AuthorityReleaseStatus.Retained, 0);
            if (step == LedgerRelease.Acting) return Released(End(cut, cancellation), AuthorityReleaseStatus.Owed, acting);
            AuthorityReleaseStatus status = AuthorityReleaseStatus.Retained;
            LedgerSettle settle = LedgerSettle.Retained;
            try
            {
                ExclusionStatus native = _store.ReleaseExclusion(grant.Binding, cut, cancellation).Status;
                if (native == ExclusionStatus.Released) status = AuthorityReleaseStatus.Released;
                else if (native == ExclusionStatus.Expired) status = AuthorityReleaseStatus.Expired;
                else if (native == ExclusionStatus.Unavailable && cancellation.IsCancellationRequested) status = AuthorityReleaseStatus.Cancelled;
                if (status == AuthorityReleaseStatus.Released) settle = LedgerSettle.Released;
            }
            finally
            {
                _ledger.Settle(key, grant, settle);
            }
            return Released(End(cut, cancellation), status, 0);
        }

        // [Constraint] ReadAuthority reads no exclusion: while this process's tenure surely keeps it (Live or Closing)
        //   its epoch is the durable one; otherwise the durable epoch is read. A grant this process never installed is
        //   Stale. A failed epoch read answers Unavailable with the standing this process knows, so Retained survives.
        public ReadAuthorityResult ReadAuthority(ReadAuthorityRequest request, CancellationToken cancellation)
        {
            string key = null;
            AuthorityRefusal refusal = request == null ? AuthorityRefusal.Invalid : Check(request.Binding, out key);
            WriterGrant grant = request == null ? null : request.Grant;
            if (refusal == AuthorityRefusal.None && grant != null)
            {
                string grantKey;
                if (!WellFormed(grant, out grantKey)) refusal = AuthorityRefusal.Invalid;
                else if (!SameBinding(grant.Binding, request.Binding)) refusal = AuthorityRefusal.Foreign;
            }
            if (refusal != AuthorityRefusal.None) return new ReadAuthorityResult(AuthorityReadStatus.Refused, AuthorityStanding.Absent, 0, refusal);
            long epoch;
            bool holdsExclusion;
            LedgerStanding known = _ledger.Standing(key, grant, out epoch, out holdsExclusion);
            AuthorityStanding standing = known == LedgerStanding.Valid ? AuthorityStanding.Valid : known == LedgerStanding.Retained ? AuthorityStanding.Retained : known == LedgerStanding.Released ? AuthorityStanding.Released : known == LedgerStanding.Stale ? AuthorityStanding.Stale : grant != null ? AuthorityStanding.Stale : AuthorityStanding.Absent;
            MonotonicCut cut = request.Cut;
            CutEnd end = End(cut, cancellation);
            if (end != CutEnd.None) return Read(end, AuthorityReadStatus.Found, standing, holdsExclusion ? epoch : 0);
            if (holdsExclusion) return Read(End(cut, cancellation), AuthorityReadStatus.Found, standing, epoch);
            EpochRead durable = _store.ReadEpoch(request.Binding, cut, cancellation);
            if (durable.Status == EpochReadStatus.Found || durable.Status == EpochReadStatus.Absent)
            {
                long current = durable.Status == EpochReadStatus.Found ? durable.Epoch : 0;
                return Read(End(cut, cancellation), AuthorityReadStatus.Found, standing, current);
            }
            AuthorityReadStatus failed = durable.Status == EpochReadStatus.Expired ? AuthorityReadStatus.Expired : cancellation.IsCancellationRequested ? AuthorityReadStatus.Cancelled : AuthorityReadStatus.Unavailable;
            return Read(End(cut, cancellation), failed, standing, 0);
        }

        // [Constraint] Protocol: ReadTenure: this process's own tenure answers first (Held while unreleased, Ended once
        //   Released or superseded by a later grant here); otherwise ReadEpoch: an epoch past the named one is Ended
        //   without touching the exclusion; else ProbeExclusion decides: free is Ended, held is Held. Nothing waits.
        //   CurrentEpoch is the durable epoch; an own Ended answer whose exclusion is not surely kept reads it, and
        //   keeps the own epoch when it cannot.
        public TenureAnswer ReadTenure(ReadTenureRequest request, CancellationToken cancellation)
        {
            string key = null;
            if (request == null || Check(request.Binding, out key) != AuthorityRefusal.None || request.Epoch < 1) return new TenureAnswer(TenureStanding.Unavailable, 0);
            MonotonicCut cut = request.Cut;
            CutEnd end = End(cut, cancellation);
            if (end != CutEnd.None) return Tenure(end, TenureStanding.Unavailable, 0);
            long own;
            bool holdsExclusion;
            LedgerTenure tenure = _ledger.Tenure(key, request.Epoch, out own, out holdsExclusion);
            if (tenure == LedgerTenure.Held) return Tenure(End(cut, cancellation), TenureStanding.Held, own);
            if (tenure == LedgerTenure.Ended && holdsExclusion) return Tenure(End(cut, cancellation), TenureStanding.Ended, own);
            if (tenure == LedgerTenure.Ended)
            {
                EpochRead advanced = _store.ReadEpoch(request.Binding, cut, cancellation);
                long latest = advanced.Status == EpochReadStatus.Found && advanced.Epoch > own ? advanced.Epoch : own;
                return Tenure(End(cut, cancellation), TenureStanding.Ended, latest);
            }
            EpochRead durable = _store.ReadEpoch(request.Binding, cut, cancellation);
            if (durable.Status != EpochReadStatus.Found && durable.Status != EpochReadStatus.Absent) return Tenure(End(cut, cancellation), Unestablished(durable.Status == EpochReadStatus.Expired, cancellation), 0);
            long current = durable.Status == EpochReadStatus.Found ? durable.Epoch : 0;
            if (current > request.Epoch) return Tenure(End(cut, cancellation), TenureStanding.Ended, current);
            ExclusionStatus probe = _store.ProbeExclusion(request.Binding, cut, cancellation).Status;
            if (probe == ExclusionStatus.Released) return Tenure(End(cut, cancellation), TenureStanding.Ended, current);
            if (probe == ExclusionStatus.Held) return Tenure(End(cut, cancellation), TenureStanding.Held, current);
            return Tenure(End(cut, cancellation), Unestablished(probe == ExclusionStatus.Expired, cancellation), current);
        }

        public BeginTailStatus BeginTail(BeginTailRequest request, out IWriteTail tail)
        {
            tail = null;
            WriterGrant grant = request == null ? null : request.Grant;
            string key;
            if (!WellFormed(grant, out key)) return BeginTailStatus.Stale;
            long identity;
            BeginTailStatus status = _ledger.TryAdmit(key, grant, out identity);
            if (status == BeginTailStatus.Admitted) tail = new WriteTail(_ledger, identity);
            return status;
        }

        private AcquireStatus TakeAndAdvance(string key, AcquireRequest request, MonotonicCut cut, CancellationToken cancellation, out WriterGrant grant)
        {
            grant = null;
            ExclusionStatus taken = ExclusionStatus.Busy;
            for (int attempt = 0; attempt < TakeAttempts; attempt++)
            {
                if (attempt > 0 && End(cut, cancellation) != CutEnd.None) break;
                taken = _store.TakeExclusion(request.Binding, cut, cancellation).Status;
                if (taken != ExclusionStatus.Busy) break;
            }
            if (taken == ExclusionStatus.Busy) return AcquireStatus.Busy;
            if (taken != ExclusionStatus.Held)
            {
                Abandon(request.Binding);
                return taken == ExclusionStatus.Expired ? AcquireStatus.Expired : cancellation.IsCancellationRequested ? AcquireStatus.Cancelled : AcquireStatus.Unavailable;
            }
            EpochRead durable = _store.ReadEpoch(request.Binding, cut, cancellation);
            long current = durable.Status == EpochReadStatus.Found ? durable.Epoch : 0;
            bool readable = durable.Status == EpochReadStatus.Found || durable.Status == EpochReadStatus.Absent;
            // [Constraint] A durable epoch below one this process already granted, or at the end of the range, means
            //   the record was replaced or damaged: no epoch is advanced over it.
            if (!readable || current < _ledger.GrantedEpoch(key) || current == long.MaxValue)
            {
                Abandon(request.Binding);
                return durable.Status == EpochReadStatus.Expired ? AcquireStatus.Expired : cancellation.IsCancellationRequested ? AcquireStatus.Cancelled : AcquireStatus.Unavailable;
            }
            CutEnd beforeWrite = End(cut, cancellation);
            if (beforeWrite != CutEnd.None)
            {
                Abandon(request.Binding);
                return beforeWrite == CutEnd.Expired ? AcquireStatus.Expired : AcquireStatus.Cancelled;
            }
            long epoch = current + 1;
            string fence = GrantFence.Text(epoch, _time.GetTimestamp(), _ledger.NextSerial());
            EpochWrite written = _store.WriteEpoch(request.Binding, epoch, fence, current, cut, cancellation);
            if (written.Status != EpochWriteStatus.Committed)
            {
                Abandon(request.Binding);
                return written.Status == EpochWriteStatus.Expired ? AcquireStatus.Expired : cancellation.IsCancellationRequested ? AcquireStatus.Cancelled : AcquireStatus.Unavailable;
            }
            grant = new WriterGrant(request.Binding, request.Holder, epoch, fence, request.Purpose);
            _ledger.CompleteAcquire(key, grant);
            return AcquireStatus.Acquired;
        }

        // [Constraint] ExclusionAbandonment: after a failed acquisition the store may still hold the lock file (taken,
        //   or admitted just before a lapse), and no tenure records it, so it is released at once, without the
        //   caller's cancellation and never extending or replacing the caller's cut, which still classifies the
        //   answer. The store's Release is unconditional owned cleanup (IAuthorityStore), so AbandonmentBudget no
        //   longer governs whether or when the close is admitted and is no completion limit; it only classifies the
        //   release answer that Abandon discards. If even this release is not confirmed, the store keeps the handle
        //   and hands it to this execution's next take here.
        private void Abandon(ExecutionBinding binding)
        {
            _store.ReleaseExclusion(binding, new MonotonicCut(_time.GetTimestamp(), AbandonmentBudget), CancellationToken.None);
        }

        private AuthorityRefusal Check(ExecutionBinding binding, out string key)
        {
            key = null;
            if (binding == null || binding.Root == null || string.IsNullOrEmpty(binding.Root.Identity) || string.IsNullOrEmpty(binding.ActivationId)) return AuthorityRefusal.Invalid;
            string name = ExecutionDirectory.Name(binding.ExecutionId);
            if (name == null) return AuthorityRefusal.Invalid;
            if (_root == null || binding.Root.Identity != _root.Identity) return AuthorityRefusal.Foreign;
            key = name;
            return AuthorityRefusal.None;
        }

        private bool WellFormed(WriterGrant grant, out string key)
        {
            key = null;
            return grant != null && Check(grant.Binding, out key) == AuthorityRefusal.None && !string.IsNullOrEmpty(grant.Holder) && !string.IsNullOrEmpty(grant.Fence) && grant.Epoch > 0 && Defined(grant.Purpose);
        }

        private static bool Defined(GrantPurpose purpose)
        {
            return purpose == GrantPurpose.Live || purpose == GrantPurpose.Recovery;
        }

        // [Constraint] only the ExecutionId ignores ASCII case (its declared identity, as the directory name key does);
        //   Root and ActivationId stay exact.
        private static bool SameBinding(ExecutionBinding a, ExecutionBinding b)
        {
            return a.Root.Identity == b.Root.Identity && string.Equals(a.ExecutionId, b.ExecutionId, StringComparison.OrdinalIgnoreCase) && a.ActivationId == b.ActivationId;
        }

        private CutEnd End(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }

        private static AcquireResult Acquired(CutEnd end, AcquireStatus status, WriterGrant grant)
        {
            if (end == CutEnd.Expired) return new AcquireResult(AcquireStatus.Expired, null, AuthorityRefusal.None);
            if (end == CutEnd.Withdrawn) return new AcquireResult(AcquireStatus.Cancelled, null, AuthorityRefusal.None);
            bool granted = status == AcquireStatus.Acquired || status == AcquireStatus.Existing;
            return new AcquireResult(status, granted ? grant : null, AuthorityRefusal.None);
        }

        private static ReleaseResult Released(CutEnd end, AuthorityReleaseStatus status, int acting)
        {
            if (end == CutEnd.Expired) return new ReleaseResult(AuthorityReleaseStatus.Expired, 0);
            if (end == CutEnd.Withdrawn) return new ReleaseResult(AuthorityReleaseStatus.Cancelled, 0);
            return new ReleaseResult(status, status == AuthorityReleaseStatus.Owed ? acting : 0);
        }

        private static ReadAuthorityResult Read(CutEnd end, AuthorityReadStatus status, AuthorityStanding standing, long epoch)
        {
            if (end == CutEnd.Expired) return new ReadAuthorityResult(AuthorityReadStatus.Expired, standing, epoch, AuthorityRefusal.None);
            if (end == CutEnd.Withdrawn) return new ReadAuthorityResult(AuthorityReadStatus.Cancelled, standing, epoch, AuthorityRefusal.None);
            return new ReadAuthorityResult(status, standing, epoch, AuthorityRefusal.None);
        }

        private static TenureAnswer Tenure(CutEnd end, TenureStanding standing, long epoch)
        {
            if (end == CutEnd.Expired) return new TenureAnswer(TenureStanding.Expired, epoch);
            if (end == CutEnd.Withdrawn) return new TenureAnswer(TenureStanding.Cancelled, epoch);
            return new TenureAnswer(standing, epoch);
        }

        private static TenureStanding Unestablished(bool expired, CancellationToken cancellation)
        {
            return expired ? TenureStanding.Expired : cancellation.IsCancellationRequested ? TenureStanding.Cancelled : TenureStanding.Unavailable;
        }

        // [Constraint] One admitted Adapter operation: disposal ends exactly this tail's acting registration, once.
        private sealed class WriteTail : IWriteTail
        {
            private readonly AuthorityLedger _ledger;
            private readonly long _identity;

            internal WriteTail(AuthorityLedger ledger, long identity)
            {
                _ledger = ledger;
                _identity = identity;
            }

            public void Dispose()
            {
                _ledger.EndActing(_identity);
            }
        }
    }
}
