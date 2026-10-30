// ◆ Complete original-series batch lookup with one scalar match; no process-growing batch identity index.
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_EvidenceIntake;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        private SamplesAnswer RecordSamplesBounded(SamplesRequest request, CancellationToken cancellation)
        {
            if (request == null || !ValidGrant(request.Grant) || request.Producer == null || request.BatchSequence < 0 ||
                request.Samples.IsDefault || request.Samples.Length == 0)
                return SamplesOf(AcceptStatus.Refused, 0, EvidenceRefusal.Invalid);
            ExecutionBinding binding = request.Grant.Binding;
            if (!_gate.Enter(binding, request.Cut, cancellation))
                return SamplesOf(AcceptStatusOf(Lapse(request.Cut, cancellation)), 0, EvidenceRefusal.None);
            try
            {
                InventoryCensusRead read = WriteCensus(binding, null, EvidenceReadSelection.ForProducers(),
                    0, request.Producer, request.Cut, cancellation);
                try
                {
                    Outcome outcome = WriteReadOutcome(read.Status);
                    if (outcome != Outcome.Done) return SamplesOf(AcceptStatusOf(outcome), 0,
                        outcome == Outcome.Refused ? EvidenceRefusal.Foreign : EvidenceRefusal.None);
                    InventoryCensus census = read.Census;
                    ProducerSummary producer = read.Row == null ? null : read.Row.Producer;
                    if (producer == null && !census.Producers.HasValue) return SamplesOf(AcceptStatus.Unavailable, 0, EvidenceRefusal.None);
                    ProducerRef original = producer == null ? request.Producer : producer.Producer;
                    long held = InventorySeriesMemory.Peak(original, request.Samples);
                    if (!ProjectionFits(read, held)) return SamplesOf(AcceptStatus.Unavailable, 0, EvidenceRefusal.None);
                    byte[] body = InventoryFormat.EncodeSeriesBody(original, request.BatchSequence, request.Samples);
                    if (body == null) return SamplesOf(AcceptStatus.Refused, 0, EvidenceRefusal.Invalid);
                    string bodyDigest = InventoryFormat.Sha256Hex(body);
                    SeriesTail tail = census.Series;
                    if (tail != null)
                    {
                        long allowance = _readLimits.MaxStateBytesPerRead - read.HeldBytes - held;
                        if (allowance <= 0) return SamplesOf(AcceptStatus.Unavailable, 0, EvidenceRefusal.None);
                        StoredSeriesPage lookup = _store.ReadSeriesPage(binding, tail.End,
                            new SampleSeriesReference(census.Samples, tail.Digest, tail.Revision), true, 0, 0,
                            allowance, _readLimits.MaxDecodedRowBytes, request.Cut, cancellation,
                            new SeriesBatchQuery(request.Producer, request.BatchSequence));
                        outcome = Late(request.Cut, cancellation);
                        if (outcome != Outcome.Done) return SamplesOf(AcceptStatusOf(outcome), 0, EvidenceRefusal.None);
                        if (lookup.Status != StoredSeriesPageStatus.Found || lookup.Batches != tail.Batches)
                            return SamplesOf(AcceptStatus.Unavailable, 0, EvidenceRefusal.None);
                        if (lookup.Batch != null)
                        {
                            if (!string.Equals(lookup.Batch.BodyDigest, bodyDigest)) return SamplesOf(AcceptStatus.Refused, 0, EvidenceRefusal.Conflict);
                            outcome = Late(request.Cut, cancellation);
                            return SamplesOf(outcome == Outcome.Done ? AcceptStatus.Existing : AcceptStatusOf(outcome),
                                outcome == Outcome.Done ? lookup.Batch.Count : 0, EvidenceRefusal.None);
                        }
                    }
                    var view = new IntakeView(binding.ExecutionId, census.Revision,
                        producer == null ? Producers() : ImmutableArray.Create(producer), Items(), census.AcceptedBytes,
                        census.AcceptedFrames, census.Handoff != null, Gaps(), census.Items, null, null);
                    IntakeDecision decision = _intake.Samples(view, request.Producer, null, request.Samples.Length);
                    if (decision.Kind != IntakeDecisionKind.Proposed) return SamplesOf(AcceptStatus.Refused, 0,
                        decision.Kind == IntakeDecisionKind.Refused ? decision.Refusal : EvidenceRefusal.Invalid);
                    if (request.Samples.Length > int.MaxValue - census.Samples || tail != null && tail.Batches == long.MaxValue)
                        return SamplesOf(AcceptStatus.Unavailable, 0, EvidenceRefusal.None);
                    long end = tail == null ? 0 : tail.End;
                    byte[] record = InventoryFormat.EncodeSeriesRecord(census.Revision + 1, tail == null ? 0 : tail.Batches,
                        census.Samples, request.Samples.Length, tail == null ? InventoryFormat.SeriesGenesis(binding) : tail.Digest, body);
                    if (record.Length > long.MaxValue - end) return SamplesOf(AcceptStatus.Unavailable, 0, EvidenceRefusal.None);
                    var delta = new InventoryDelta(Producers(), Items(), Qualifications(), Gaps(), request.Samples.Length,
                        ImmutableArray<JobSummary>.Empty, null, null, ImmutableArray<CleanupDuty>.Empty,
                        new SeriesStep(end + record.Length, InventoryFormat.SeriesRecordDigest(record)));
                    if (!DeltaFits(read, binding, delta, held)) return SamplesOf(AcceptStatus.Unavailable, 0, EvidenceRefusal.None);
                    InventoryCommitStatus appended = _store.AppendSeries(request.Grant, binding, read.Head, end, record, request.Cut, cancellation);
                    if (appended != InventoryCommitStatus.Committed)
                    {
                        outcome = appended == InventoryCommitStatus.Stale || appended == InventoryCommitStatus.Closed ? Outcome.Stale :
                            appended == InventoryCommitStatus.Conflict || appended == InventoryCommitStatus.EndedUnestablished ? Outcome.Uncertain :
                            Late(request.Cut, cancellation);
                        return SamplesOf(AcceptStatusOf(outcome == Outcome.Done ? Outcome.Unavailable : outcome), 0, EvidenceRefusal.None);
                    }
                    outcome = CommitBoundedDelta(request.Grant, binding, read, delta, held, request.Cut, cancellation);
                    return SamplesOf(outcome == Outcome.Done ? AcceptStatus.Accepted : AcceptStatusOf(outcome),
                        outcome == Outcome.Done ? request.Samples.Length : 0, EvidenceRefusal.None);
                }
                finally { CloseCensus(read.Ticket); }
            }
            finally { _gate.Exit(binding); }
        }
    }
}
