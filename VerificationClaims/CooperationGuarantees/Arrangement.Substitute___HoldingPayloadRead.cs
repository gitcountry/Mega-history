// ◆ A consumer-owned wrapper of the real evidence read for the encoder box in a cooperation: it delegates every call
//   to the real inventory and, once, keeps the encoder's first frame payload read before forwarding it, until the case
//   releases it; it records each payload read's cut.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.Tests.CooperationGuarantees
{
    // [Constraint] Not a product hook: the read runs on the encoder's own native owner thread, so keeping it is a slow
    //   storage reply that outlives the encoder's caller, the stand-in for a native call outliving its cut. The kept
    //   read is then answered by the real inventory. Armed once; every hold is bounded (HoldBound) and the case's
    //   cleanup releases it, so a failed case never leaves the encoder blocked; Expired reports that the bound, not
    //   the case, released it.
    internal sealed class HoldingPayloadRead : IEvidenceRead, IDisposable
    {
        internal static readonly TimeSpan HoldBound = TimeSpan.FromSeconds(90);
        private readonly IEvidenceRead _inner;
        private readonly object _gate = new object();
        private readonly List<MonotonicCut> _cuts = new List<MonotonicCut>();
        private readonly ManualResetEventSlim _held = new ManualResetEventSlim(false);
        private readonly ManualResetEventSlim _release = new ManualResetEventSlim(false);
        private int _armed;
        private int _expired;
        private MonotonicCut _heldCut;

        internal HoldingPayloadRead(IEvidenceRead inner)
        {
            _inner = inner;
        }

        internal void Arm()
        {
            Interlocked.Exchange(ref _armed, 1);
        }

        // [Constraint] true once the encoder's first payload read is being kept.
        internal bool AwaitHeld(TimeSpan bound)
        {
            return _held.Wait(bound);
        }

        internal MonotonicCut HeldCut { get { lock (_gate) return _heldCut; } }

        // [Constraint] The cut of every payload read the encoder made, in arrival order, the kept one first.
        internal MonotonicCut[] Cuts()
        {
            lock (_gate) return _cuts.ToArray();
        }

        internal void Release()
        {
            _release.Set();
        }

        internal bool Expired { get { return Volatile.Read(ref _expired) == 1; } }

        // [Constraint] Disposed only after the dispatch joined (or never started), so no kept read can still use them.
        public void Dispose()
        {
            try { _held.Dispose(); }
            finally { _release.Dispose(); }
        }

        public PayloadAnswer ReadPayload(PayloadRequest request, CancellationToken cancellation)
        {
            bool hold = Interlocked.CompareExchange(ref _armed, 0, 1) == 1;
            lock (_gate)
            {
                _cuts.Add(request == null ? default(MonotonicCut) : request.Cut);
                if (hold) _heldCut = request == null ? default(MonotonicCut) : request.Cut;
            }
            if (hold)
            {
                _held.Set();
                if (!_release.Wait(HoldBound)) Interlocked.Exchange(ref _expired, 1);
            }
            return _inner.ReadPayload(request, cancellation);
        }

        public EvidenceAnswer ReadEvidence(ReadEvidenceRequest request, CancellationToken cancellation) { return _inner.ReadEvidence(request, cancellation); }

        public void ReleaseEvidenceRead(EvidenceReadCursor cursor) { _inner.ReleaseEvidenceRead(cursor); }

        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation) { return _inner.ReadSeries(request, cancellation); }

        public SourceAnswer OpenSource(OpenSourceRequest request, CancellationToken cancellation) { return _inner.OpenSource(request, cancellation); }

        public SourcePageAnswer ReadSourcePage(ReadSourcePageRequest request, CancellationToken cancellation) { return _inner.ReadSourcePage(request, cancellation); }

        public void ReleaseSourceRead(SourceReadCursor cursor) { _inner.ReleaseSourceRead(cursor); }
    }
}
