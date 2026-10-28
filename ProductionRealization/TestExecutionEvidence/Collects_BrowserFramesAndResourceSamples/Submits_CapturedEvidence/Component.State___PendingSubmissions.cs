// ◆ One submission scope's owed records: pending samples, the formed batch, owed gap and still records, each producer's
//   standing and final gaps, and the bounded disclosures of what will not be stored.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence
{
    // [Constraint] Owns: one scope's owed records in process memory, under one lock: pending samples, the one formed
    //   batch, owed gaps of both producers, FrameProducer's owed stills, each producer's registration and retirement
    //   standing, its fixed final gaps and the coalesced disclosures. Every decision below is one atomic step; no
    //   collaborator is called here.
    // [Constraint] Bound: pending samples, the formed batch's samples, owed gaps of both producers and owed stills
    //   together never exceed MaxOwedRecords: each retained sample counts once, pending or frozen in the one batch,
    //   each owed gap record once (a coalesced sampling fact is one record) and each owed still once. To admit a record
    //   when full, the victim is the oldest eligible record of the lowest class present, when that class is not above
    //   the new record's (Required before Optional); otherwise the new record is the one dropped. Eligible are pending
    //   samples and never-attempted owed gaps and stills: a formed batch and a gap or still whose attempt began are
    //   never victims (any may be stored already). Every drop is counted and disclosed at retirement: samples in the
    //   producer's Degraded interval, gaps and stills per obligation and requirement.
    internal sealed class PendingSubmissions
    {
        private readonly object _sync = new object();
        private SubmissionScope _scope;
        private readonly ProducerStanding _frame = new ProducerStanding();
        private readonly ProducerStanding _resource = new ProducerStanding();
        private readonly List<OwedSample> _samples = new List<OwedSample>();
        private readonly List<OwedGap> _gaps = new List<OwedGap>();
        private readonly List<OwedStill> _stills = new List<OwedStill>();
        private readonly List<DroppedGroup> _droppedGaps = new List<DroppedGroup>();
        private readonly SpanBuilder _degraded = new SpanBuilder();
        private readonly SpanBuilder _unconfirmed = new SpanBuilder();
        private PendingBatch _batch;
        private readonly List<long> _batchArrivals = new List<long>();
        private PendingBatch _claimed;
        private bool _sampleAuthorityLost;
        private long _nextSequence;
        private long _arrivals;
        private int _dropped;


        // [Constraint] binds the scope: an equal scope (both producers) is no change; a scope naming other producers
        //   starts fresh state (BatchSequence 0, nothing owed) only when no scope is bound or every applicable producer
        //   of the bound one is retired; otherwise false and nothing changes.
        internal bool Begin(SubmissionScope scope)
        {
            lock (_sync)
            {
                if (_scope != null)
                {
                    if (SameRef(_scope.FrameProducer, scope.FrameProducer) && SameRef(_scope.ResourceProducer, scope.ResourceProducer)) return true;
                    if (!_resource.Retired || (_scope.FrameProducer != null && !_frame.Retired)) return false;
                }
                _scope = scope;
                _frame.Reset();
                _resource.Reset();
                _samples.Clear();
                _gaps.Clear();
                _stills.Clear();
                _droppedGaps.Clear();
                _degraded.Reset();
                _unconfirmed.Reset();
                _batch = null;
                _claimed = null;
                _sampleAuthorityLost = false;
                _nextSequence = 0;
                _arrivals = 0;
                _dropped = 0;
                return true;
            }
        }

        internal SubmissionScope Scope() { lock (_sync) return _scope; }

        // [Constraint] which Begin-bound producer `producer` exactly is (every ProducerRef field equal); None
        //   otherwise.
        internal ScopeProducer Which(ProducerRef producer)
        {
            lock (_sync)
            {
                if (_scope == null || producer == null) return ScopeProducer.None;
                if (SameRef(_scope.ResourceProducer, producer)) return ScopeProducer.Resource;
                if (_scope.FrameProducer != null && SameRef(_scope.FrameProducer, producer)) return ScopeProducer.Frame;
                return ScopeProducer.None;
            }
        }

        internal ProducerRef RefOf(ScopeProducer which)
        {
            lock (_sync) return RefOfLocked(which);
        }

        private ProducerRef RefOfLocked(ScopeProducer which)
        {
            if (_scope == null) return null;
            if (which == ScopeProducer.Resource) return _scope.ResourceProducer;
            return which == ScopeProducer.Frame ? _scope.FrameProducer : null;
        }

        internal bool Registered(ScopeProducer which) { lock (_sync) return Standing(which).Registered; }
        internal void MarkRegistered(ScopeProducer which) { lock (_sync) Standing(which).Registered = true; }
        internal bool Retired(ScopeProducer which) { lock (_sync) return Standing(which).Retired; }

        // [Constraint] the producer is fenced: its owed gaps and stills travelled in its final gaps, so they leave the
        //   shared bound.
        internal void MarkRetired(ScopeProducer which)
        {
            lock (_sync)
            {
                Standing(which).Retired = true;
                for (int i = _gaps.Count - 1; i >= 0; i--)
                {
                    if (_gaps[i].Which == which) _gaps.RemoveAt(i);
                }
                if (which == ScopeProducer.Frame) _stills.Clear();
            }
        }

        // [Constraint] admits each tick's samples for the resource producer within the bound (oldest first dropped);
        //   ignored with no scope or once that producer is closed for retirement.
        internal void QueueSamples(ImmutableArray<MachineSample> samples)
        {
            lock (_sync)
            {
                if (_scope == null || _resource.Closed || samples.IsDefault) return;
                for (int i = 0; i < samples.Length; i++)
                {
                    MachineSample sample = samples[i];
                    if (sample == null) continue;
                    long arrival = ++_arrivals;
                    if (OwedCount() >= _scope.MaxOwedRecords && !MakeRoom(_scope.Samples))
                    {
                        _degraded.Add(arrival, sample.Observed);
                        _dropped++;
                        continue;
                    }
                    _samples.Add(new OwedSample(arrival, sample));
                }
            }
        }

        // [Constraint] forms one sample batch from the pending samples: the next BatchSequence of the scope's
        //   ResourceProducer (0 first, one per formed batch, never wrapped or reused; exhausting it is a defect, never
        //   batch 0 again), with the samples frozen as they are now. The batch is retained, identity and samples
        //   together, until it is established or ends as a gap; it is never derived from time, content, grant or cut.
        //   An already formed batch is returned unchanged; null when none is formed and no sample is pending.
        internal PendingBatch AdmitBatch()
        {
            lock (_sync)
            {
                if (_batch != null) return _batch;
                if (_scope == null || _samples.Count == 0) return null;
                if (_nextSequence == long.MaxValue) return null;
                MachineSample[] frozen = new MachineSample[_samples.Count];
                for (int i = 0; i < frozen.Length; i++) frozen[i] = _samples[i].Sample;
                _batchArrivals.Clear();
                for (int i = 0; i < _samples.Count; i++) _batchArrivals.Add(_samples[i].Arrival);
                _batch = new PendingBatch(_scope.ResourceProducer, _nextSequence, ImmutableArray.Create(frozen));
                _nextSequence++;
                _samples.Clear();
                return _batch;
            }
        }

        // [Constraint] the formed batch still owed a delivery attempt, unchanged since AdmitBatch; null when none.
        internal PendingBatch OwedBatch() { lock (_sync) return _batch; }

        // [Constraint] claims the one attempt in flight for QueueSamples: the owed batch first, else one formed now
        //   from the pending samples; null while the resource producer is unregistered, closed, its authority was lost,
        //   an attempt is in flight, or nothing is owed.
        //   The claim answers the scope it was taken under, in the same step, so the attempt's grant, cadence and
        //   producer (PendingBatch.Producer) never come from a later scope.
        internal PendingBatch ClaimBatch(out SubmissionScope scope)
        {
            lock (_sync)
            {
                scope = _scope;
                if (_scope == null || !_resource.Registered || _resource.Closed || _sampleAuthorityLost || _claimed != null) return null;
                PendingBatch batch = AdmitBatch();
                if (batch == null) return null;
                _claimed = batch;
                return batch;
            }
        }

        // [Constraint] claims Flush's last attempt: only an already formed batch, never one formed now.
        internal PendingBatch ClaimOwedBatch()
        {
            lock (_sync)
            {
                if (_scope == null || !_resource.Registered || _resource.Closed || _sampleAuthorityLost || _claimed != null || _batch == null) return null;
                _claimed = _batch;
                return _batch;
            }
        }

        // [Constraint] ends the claim on exactly the batch claimed: a settlement for any other claim (a batch of an
        //   earlier scope) changes nothing, and a claimed batch already closed for retirement keeps its disclosure.
        internal void SettleBatch(PendingBatch claimed, BatchSettlement settlement)
        {
            lock (_sync)
            {
                if (_claimed != claimed) return;
                _claimed = null;
                if (_batch != claimed) return;
                switch (settlement)
                {
                    case BatchSettlement.Established:
                        _batch = null;
                        break;
                    case BatchSettlement.Refused:
                        EndBatch(_degraded);
                        break;
                    case BatchSettlement.AuthorityLost:
                        EndBatch(_degraded);
                        _sampleAuthorityLost = true;
                        break;
                    case BatchSettlement.Unconfirmed:
                        EndBatch(_unconfirmed);
                        break;
                }
            }
        }

        // [Constraint] the formed batch of `batchSequence` is established; a claim on it ends.
        internal void EstablishBatch(long batchSequence)
        {
            lock (_sync)
            {
                if (_batch == null || _batch.BatchSequence != batchSequence) return;
                if (_claimed == _batch) _claimed = null;
                _batch = null;
            }
        }

        // [Constraint] `which` is closed for retirement: its final gaps are being or have been fixed.
        internal bool Closed(ScopeProducer which) { lock (_sync) return Standing(which).Closed; }

        // [Constraint] admits one gap record of `which` by its GapId within the shared bound. A recorded gap is not
        //   remembered here (no growing record of GapIds): an exact repeat after recording is sent again and the
        //   intake answers it Existing.
        internal GapAdmission AdmitGap(ScopeProducer which, EvidenceGap gap)
        {
            lock (_sync) return Admit(which, gap, null);
        }

        // [Constraint] admits one sampling fact of ResourceProducer, coalescing it into the owed fact it continues:
        //   that fact never attempted, of the same cause, whose due interval ends exactly where this one begins (so no
        //   handled due time lies between them). The merged fact keeps the first FirstDue (so the same GapId) and From,
        //   adds the DueCount and takes the new fact's Finding; it uses no further record of the bound. Any other fact
        //   is admitted as its own record. Once any attempt for a fact began it is frozen: identity and content never
        //   change again, and a continuing interval is a new fact.
        internal GapAdmission AdmitSamplingGap(ResourceSamplingGap fact)
        {
            lock (_sync)
            {
                if (_scope == null || _resource.Closed || _resource.Retired) return GapAdmission.Ignored;
                for (int i = _gaps.Count - 1; i >= 0; i--)
                {
                    OwedGap owed = _gaps[i];
                    if (owed.Which != ScopeProducer.Resource || owed.Fact == null || owed.Attempted || owed.Fact.Cause != fact.Cause) continue;
                    if (owed.Fact.FirstDue > long.MaxValue - owed.Fact.DueCount || owed.Fact.FirstDue + owed.Fact.DueCount != fact.FirstDue) break;
                    if (owed.Fact.DueCount > long.MaxValue - fact.DueCount) break;
                    var merged = new ResourceSamplingGap(fact.Cause, owed.Fact.FirstDue, owed.Fact.DueCount + fact.DueCount, owed.Fact.From, fact.Finding);
                    owed.Fact = merged;
                    owed.Gap = SubmissionGapRecords.SamplingGap(_scope, merged);
                    return GapAdmission.Merged;
                }
                return Admit(ScopeProducer.Resource, SubmissionGapRecords.SamplingGap(_scope, fact), fact);
            }
        }

        // [Constraint] an attempt for `which`'s owed `gapId` begins: it is frozen from now on (never merged into) and
        //   its current content is answered, the exact bytes this and every later attempt send; null when not owed.
        internal EvidenceGap ClaimGapAttempt(ScopeProducer which, string gapId)
        {
            lock (_sync)
            {
                int at = FindGap(which, gapId);
                if (at < 0) return null;
                _gaps[at].Attempted = true;
                return _gaps[at].Gap;
            }
        }

        // [Constraint] the producer whose owed records hold `gapId`; None when neither does. An owed record's
        //   producer is fixed when first admitted.
        internal ScopeProducer OwnerOf(string gapId)
        {
            lock (_sync)
            {
                if (FindGap(ScopeProducer.Resource, gapId) >= 0) return ScopeProducer.Resource;
                if (FindGap(ScopeProducer.Frame, gapId) >= 0) return ScopeProducer.Frame;
                return ScopeProducer.None;
            }
        }

        // [Constraint] one in-run course step: `which`'s owed gaps (Required first) when `scope` is still the bound
        //   scope, that producer's registration is established and its retirement has not closed it; else empty.
        internal ImmutableArray<EvidenceGap> CourseGaps(SubmissionScope scope, ScopeProducer which)
        {
            lock (_sync)
            {
                ProducerStanding standing = Standing(which);
                if (_scope == null || _scope != scope || which == ScopeProducer.None || RefOfLocked(which) == null
                    || !standing.Registered || standing.Closed || standing.Retired) return ImmutableArray.Create(new EvidenceGap[0]);
                return OrderedGaps(which);
            }
        }

        // [Constraint] whether an in-run course owes `which` a registration attempt: `scope` is still the bound scope,
        //   the producer applies, is neither registered nor closed nor retired, and no attempt was definitively
        //   refused.
        internal bool RegistrationOwed(SubmissionScope scope, ScopeProducer which)
        {
            lock (_sync)
            {
                ProducerStanding standing = Standing(which);
                return _scope != null && _scope == scope && which != ScopeProducer.None && RefOfLocked(which) != null
                    && !standing.Registered && !standing.Closed && !standing.Retired && !standing.RegistrationRefused;
            }
        }

        // [Constraint] a registration attempt for `which` was definitively refused: in-run courses stop attempting it
        //   (an explicit Register or Flush still may).
        internal void MarkRegistrationRefused(ScopeProducer which) { lock (_sync) Standing(which).RegistrationRefused = true; }

        // [Constraint] the owed gaps of `which`, Required before Optional, each class in admission order.
        internal ImmutableArray<EvidenceGap> OwedGaps(ScopeProducer which)
        {
            lock (_sync) return OrderedGaps(which);
        }

        internal void GapRecorded(ScopeProducer which, string gapId)
        {
            lock (_sync)
            {
                int at = FindGap(which, gapId);
                if (at >= 0) _gaps.RemoveAt(at);
            }
        }

        // [Constraint] the gap ended without a record (a definitive refusal or a lost authority); it is not retained.
        internal void GapEnded(ScopeProducer which, string gapId)
        {
            lock (_sync)
            {
                int at = FindGap(which, gapId);
                if (at >= 0) _gaps.RemoveAt(at);
            }
        }

        // [Constraint] admits one selected still of FrameProducer by its identity, before any send: an owed still of
        //   the same identity answers AlreadyOwed and keeps the first admitted bytes (an exact retry precedes the
        //   bound); otherwise it takes one record of the shared bound, priority its obligation's requirement. Once
        //   FrameProducer is closed for retirement nothing new is admitted.
        internal StillAdmission AdmitStill(PendingStill still)
        {
            lock (_sync)
            {
                if (FindStill(still) >= 0) return StillAdmission.AlreadyOwed;
                if (_scope == null || _scope.FrameProducer == null || _frame.Closed || _frame.Retired) return StillAdmission.Ignored;
                if (OwedCount() >= _scope.MaxOwedRecords && !MakeRoom(still.Still.Requirement))
                {
                    DropRecord(ScopeProducer.Frame, still.Still, still.Still.Requirement);
                    return StillAdmission.Dropped;
                }
                _stills.Add(new OwedStill(still, ++_arrivals));
                return StillAdmission.Admitted;
            }
        }

        // [Constraint] an attempt for the owed still of `still`'s identity begins: it is never a victim from now on,
        //   and its first admitted record is answered, the exact bytes this and every later attempt send; null when not
        //   owed.
        internal PendingStill ClaimStillAttempt(PendingStill still)
        {
            lock (_sync)
            {
                int at = FindStill(still);
                if (at < 0) return null;
                _stills[at].Attempted = true;
                return _stills[at].Still;
            }
        }

        // [Constraint] the owed still of `still`'s identity is settled (recorded, definitively refused or its authority
        //   lost) and is not retained.
        internal void StillEnded(PendingStill still)
        {
            lock (_sync)
            {
                int at = FindStill(still);
                if (at >= 0) _stills.RemoveAt(at);
            }
        }

        // [Constraint] the owed stills of `wanted` requirement, in admission order.
        internal ImmutableArray<PendingStill> OwedStills(EvidenceRequirement wanted)
        {
            lock (_sync)
            {
                int count = 0;
                for (int i = 0; i < _stills.Count; i++) if (_stills[i].Still.Still.Requirement == wanted) count++;
                PendingStill[] owed = new PendingStill[count];
                int at = 0;
                for (int i = 0; i < _stills.Count; i++) if (_stills[i].Still.Still.Requirement == wanted) owed[at++] = _stills[i].Still;
                return ImmutableArray.Create(owed);
            }
        }

        // [Constraint] closes `which` for retirement (idempotent): nothing new is admitted for it. For the resource
        //   producer the formed batch, sent and still unknown or in flight, becomes DeliveryUnconfirmed, and samples
        //   that never formed a sent batch become Degraded; for FrameProducer its owed stills are answered, Required
        //   first, each with whether an attempt began. Answers its facts for the final gaps.
        internal RetirementFacts Close(ScopeProducer which)
        {
            lock (_sync)
            {
                ProducerStanding standing = Standing(which);
                standing.Closed = true;
                SampleSpan degraded = null, unconfirmed = null;
                if (which == ScopeProducer.Resource)
                {
                    if (_batch != null) EndBatch(_unconfirmed);
                    for (int i = 0; i < _samples.Count; i++) _degraded.Add(_samples[i].Arrival, _samples[i].Sample.Observed);
                    _samples.Clear();
                    degraded = _degraded.Snapshot();
                    unconfirmed = _unconfirmed.Snapshot();
                }
                UndeliveredStill[] stills = new UndeliveredStill[which == ScopeProducer.Frame ? _stills.Count : 0];
                int next = 0;
                for (int pass = 0; pass < 2 && stills.Length > 0; pass++)
                {
                    EvidenceRequirement wanted = pass == 0 ? EvidenceRequirement.Required : EvidenceRequirement.Optional;
                    for (int i = 0; i < _stills.Count; i++)
                    {
                        if (_stills[i].Still.Still.Requirement == wanted) stills[next++] = new UndeliveredStill(_stills[i].Still, _stills[i].Attempted);
                    }
                }
                int groups = 0;
                for (int i = 0; i < _droppedGaps.Count; i++)
                {
                    if (_droppedGaps[i].Which == which) groups++;
                }
                DroppedRecords[] dropped = new DroppedRecords[groups];
                int at = 0;
                for (int i = 0; i < _droppedGaps.Count; i++)
                {
                    DroppedGroup group = _droppedGaps[i];
                    if (group.Which == which) dropped[at++] = new DroppedRecords(group.Obligation, group.Requirement, group.Count);
                }
                return new RetirementFacts(OrderedGaps(which), degraded, unconfirmed, ImmutableArray.Create(stills), ImmutableArray.Create(dropped));
            }
        }

        // [Constraint] fixes `which`'s final gaps once: the first fixed set is kept and answered for every retry.
        internal ImmutableArray<EvidenceGap> FixFinal(ScopeProducer which, ImmutableArray<EvidenceGap> finalGaps)
        {
            lock (_sync)
            {
                ProducerStanding standing = Standing(which);
                if (standing.Final.IsDefault) standing.Final = finalGaps;
                return standing.Final;
            }
        }

        // [Constraint] the fixed final gaps of `which`; default (missing) until fixed.
        internal ImmutableArray<EvidenceGap> Final(ScopeProducer which) { lock (_sync) return Standing(which).Final; }

        // [Constraint] records owed now across both producers: pending samples, the formed batch's samples, owed gaps
        //   and owed stills.
        internal int Pending() { lock (_sync) return OwedCount(); }

        // [Constraint] records dropped for MaxOwedRecords since Begin, each disclosed at its producer's retirement.
        internal int Dropped() { lock (_sync) return _dropped; }

        private ProducerStanding Standing(ScopeProducer which)
        {
            return which == ScopeProducer.Frame ? _frame : _resource;
        }

        private int OwedCount()
        {
            return _samples.Count + (_batch == null ? 0 : _batch.Samples.Length) + _gaps.Count + _stills.Count;
        }

        private void EndBatch(SpanBuilder span)
        {
            for (int i = 0; i < _batch.Samples.Length; i++) span.Add(_batchArrivals[i], _batch.Samples[i].Observed);
            _batch = null;
        }

        // [Constraint] evicts one record so a record of class `incoming` fits; false when no record may be evicted.
        private bool MakeRoom(EvidenceRequirement incoming)
        {
            int sampleRank = Rank(_scope.Samples);
            int bestRank = int.MaxValue, bestGap = -1, bestStill = -1;
            long bestArrival = long.MaxValue;
            bool bestIsSample = false;
            if (_samples.Count > 0)
            {
                bestRank = sampleRank;
                bestArrival = _samples[0].Arrival;
                bestIsSample = true;
            }
            for (int i = 0; i < _gaps.Count; i++)
            {
                OwedGap owed = _gaps[i];
                if (owed.Attempted) continue;
                int rank = Rank(owed.Gap.Requirement);
                if (rank < bestRank || (rank == bestRank && owed.Arrival < bestArrival))
                {
                    bestRank = rank;
                    bestArrival = owed.Arrival;
                    bestGap = i;
                    bestStill = -1;
                    bestIsSample = false;
                }
            }
            for (int i = 0; i < _stills.Count; i++)
            {
                OwedStill owed = _stills[i];
                if (owed.Attempted) continue;
                int rank = Rank(owed.Still.Still.Requirement);
                if (rank < bestRank || (rank == bestRank && owed.Arrival < bestArrival))
                {
                    bestRank = rank;
                    bestArrival = owed.Arrival;
                    bestStill = i;
                    bestGap = -1;
                    bestIsSample = false;
                }
            }
            if (bestRank == int.MaxValue || bestRank > Rank(incoming)) return false;
            if (bestIsSample)
            {
                OwedSample oldest = _samples[0];
                _samples.RemoveAt(0);
                _degraded.Add(oldest.Arrival, oldest.Sample.Observed);
                _dropped++;
                return true;
            }
            if (bestStill >= 0)
            {
                PendingStill still = _stills[bestStill].Still;
                _stills.RemoveAt(bestStill);
                DropRecord(ScopeProducer.Frame, still.Still, still.Still.Requirement);
                return true;
            }
            OwedGap victim = _gaps[bestGap];
            _gaps.RemoveAt(bestGap);
            DropGap(victim.Which, victim.Gap);
            return true;
        }

        private void DropGap(ScopeProducer which, EvidenceGap gap)
        {
            DropRecord(which, gap.Obligation, gap.Requirement);
        }

        private void DropRecord(ScopeProducer which, EvidenceObligation o, EvidenceRequirement requirement)
        {
            _dropped++;
            for (int i = 0; i < _droppedGaps.Count; i++)
            {
                DroppedGroup group = _droppedGaps[i];
                if (group.Which == which && group.Requirement == requirement && group.Obligation.Source == o.Source
                    && group.Obligation.Requirement == o.Requirement && SameClass(group.Obligation.TriggerClass, o.TriggerClass))
                {
                    group.Count++;
                    return;
                }
            }
            _droppedGaps.Add(new DroppedGroup(which, o, requirement));
        }

        // [Constraint] an owed still of the same identity: FrameId, command (execution ignoring ASCII letter case,
        //   AdmissionId and Sequence), obligation source and trigger class.
        private int FindStill(PendingStill still)
        {
            for (int i = 0; i < _stills.Count; i++)
            {
                PendingStill owed = _stills[i].Still;
                if (string.Equals(owed.Frame.FrameId, still.Frame.FrameId)
                    && string.Equals(owed.Command.ExecutionId, still.Command.ExecutionId, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(owed.Command.AdmissionId, still.Command.AdmissionId) && owed.Command.Sequence == still.Command.Sequence
                    && owed.Still.Source == still.Still.Source && SameClass(owed.Still.TriggerClass, still.Still.TriggerClass)) return i;
            }
            return -1;
        }

        private ImmutableArray<EvidenceGap> OrderedGaps(ScopeProducer which)
        {
            int count = 0;
            for (int i = 0; i < _gaps.Count; i++)
            {
                if (_gaps[i].Which == which) count++;
            }
            EvidenceGap[] ordered = new EvidenceGap[count];
            int at = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                EvidenceRequirement wanted = pass == 0 ? EvidenceRequirement.Required : EvidenceRequirement.Optional;
                for (int i = 0; i < _gaps.Count; i++)
                {
                    if (_gaps[i].Which == which && _gaps[i].Gap.Requirement == wanted) ordered[at++] = _gaps[i].Gap;
                }
            }
            return ImmutableArray.Create(ordered);
        }

        private GapAdmission Admit(ScopeProducer which, EvidenceGap gap, ResourceSamplingGap fact)
        {
            ProducerStanding standing = Standing(which);
            if (_scope == null || which == ScopeProducer.None || standing.Closed || standing.Retired) return GapAdmission.Ignored;
            if (FindGap(which, gap.GapId) >= 0) return GapAdmission.AlreadyOwed;
            if (OwedCount() >= _scope.MaxOwedRecords && !MakeRoom(gap.Requirement))
            {
                DropGap(which, gap);
                return GapAdmission.Dropped;
            }
            _gaps.Add(new OwedGap(which, gap, fact, ++_arrivals));
            return GapAdmission.Admitted;
        }

        private int FindGap(ScopeProducer which, string gapId)
        {
            for (int i = 0; i < _gaps.Count; i++)
            {
                if (_gaps[i].Which == which && string.Equals(_gaps[i].Gap.GapId, gapId)) return i;
            }
            return -1;
        }

        private static int Rank(EvidenceRequirement requirement) { return requirement == EvidenceRequirement.Required ? 1 : 0; }

        private static bool SameClass(TriggerClass? a, TriggerClass? b)
        {
            if (a.HasValue != b.HasValue) return false;
            return !a.HasValue || a.Value == b.Value;
        }

        private static bool SameRef(ProducerRef a, ProducerRef b)
        {
            if (a == null || b == null) return a == null && b == null;
            return string.Equals(a.ExecutionId, b.ExecutionId, StringComparison.OrdinalIgnoreCase) && string.Equals(a.ProducerId, b.ProducerId) && a.Source == b.Source && a.Generation == b.Generation;
        }

        private sealed class ProducerStanding
        {
            internal bool Registered;
            internal bool Closed;
            internal bool Retired;
            internal bool RegistrationRefused;
            internal ImmutableArray<EvidenceGap> Final;

            internal void Reset()
            {
                Registered = false;
                Closed = false;
                Retired = false;
                RegistrationRefused = false;
                Final = default(ImmutableArray<EvidenceGap>);
            }
        }

        private sealed class OwedSample
        {
            internal OwedSample(long arrival, MachineSample sample) { Arrival = arrival; Sample = sample; }
            internal readonly long Arrival;
            internal readonly MachineSample Sample;
        }

        // [Constraint] one owed gap record; Fact is the sampling fact it was converted from (null for a caller's gap),
        //   and Attempted freezes it once any delivery attempt began.
        private sealed class OwedGap
        {
            internal OwedGap(ScopeProducer which, EvidenceGap gap, ResourceSamplingGap fact, long arrival) { Which = which; Gap = gap; Fact = fact; Arrival = arrival; }
            internal readonly long Arrival;
            internal readonly ScopeProducer Which;
            internal EvidenceGap Gap;
            internal ResourceSamplingGap Fact;
            internal bool Attempted;
        }

        // [Constraint] one owed still; Attempted keeps it from being a victim once any delivery attempt began.
        private sealed class OwedStill
        {
            internal OwedStill(PendingStill still, long arrival) { Still = still; Arrival = arrival; }
            internal readonly long Arrival;
            internal readonly PendingStill Still;
            internal bool Attempted;
        }

        private sealed class DroppedGroup
        {
            internal DroppedGroup(ScopeProducer which, EvidenceObligation obligation, EvidenceRequirement requirement) { Which = which; Obligation = obligation; Requirement = requirement; Count = 1; }
            internal readonly ScopeProducer Which;
            internal readonly EvidenceObligation Obligation;
            internal readonly EvidenceRequirement Requirement;
            internal int Count;
        }

        // [Constraint] the earliest and latest arrival seen, with their Observed, and how many.
        private sealed class SpanBuilder
        {
            private int _count;
            private long _first, _last;
            private ObservationTime _from, _to;

            internal void Reset()
            {
                _count = 0;
                _from = null;
                _to = null;
            }

            internal void Add(long arrival, ObservationTime observed)
            {
                if (_count == 0 || arrival < _first) { _first = arrival; _from = observed; }
                if (_count == 0 || arrival > _last) { _last = arrival; _to = observed; }
                _count++;
            }

            internal SampleSpan Snapshot() { return _count == 0 ? null : new SampleSpan(_count, _from, _to); }
        }
    }
}
