// ◆ One exact auxiliary duty and, only when required, its same-pin terminal job witness.
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        private CleanupAnswer RecordCleanupBounded(CleanupRequest request, CancellationToken cancellation)
        {
            if (request == null || !ValidGrant(request.Grant) || string.IsNullOrEmpty(request.DutyId))
                return new CleanupAnswer(CleanupStatus.Refused, EvidenceRefusal.Invalid);
            ExecutionBinding binding = request.Grant.Binding;
            if (!_gate.Enter(binding, request.Cut, cancellation))
                return new CleanupAnswer(CleanupStatusOf(Lapse(request.Cut, cancellation)), EvidenceRefusal.None);
            try
            {
                InventoryCensusRead read = WriteKeyCensus(binding, null,
                    new InventoryWriteKey(InventoryLogRowKind.Cleanup, request.DutyId), request.Cut, cancellation);
                try
                {
                    Outcome outcome = WriteReadOutcome(read.Status);
                    if (outcome != Outcome.Done) return new CleanupAnswer(CleanupStatusOf(outcome),
                        outcome == Outcome.Refused ? EvidenceRefusal.Foreign : EvidenceRefusal.None);
                    CleanupDuty duty = read.Row == null ? null : read.Row.Cleanup;
                    if (duty == null) return new CleanupAnswer(CleanupStatus.Refused, EvidenceRefusal.Invalid);
                    if (duty.Done || request.Outcome == CleanupOutcome.Remaining)
                    {
                        outcome = Late(request.Cut, cancellation);
                        return new CleanupAnswer(outcome == Outcome.Done ? duty.Done ? CleanupStatus.Existing : CleanupStatus.Owed :
                            CleanupStatusOf(outcome), EvidenceRefusal.None);
                    }
                    long held = 1024;
                    if (duty.Kind == CleanupKind.EncoderScratch)
                    {
                        if (duty.Job == null) return new CleanupAnswer(CleanupStatus.Refused, EvidenceRefusal.Conflict);
                        InventoryCensusRead jobRead = WriteKeyCensus(binding, WritePin(binding, read),
                            new InventoryWriteKey(InventoryLogRowKind.Job, duty.Job.JobId), request.Cut, cancellation);
                        try
                        {
                            outcome = WriteReadOutcome(jobRead.Status);
                            if (outcome != Outcome.Done) return new CleanupAnswer(CleanupStatusOf(outcome), EvidenceRefusal.None);
                            JobSummary job = jobRead.Row == null ? null : jobRead.Row.Job;
                            if (job == null && !read.Census.Jobs.HasValue) return new CleanupAnswer(CleanupStatus.Unavailable, EvidenceRefusal.None);
                            // [Constraint] preserve the original recorded JobId terminal predicate; this auxiliary
                            //   close does not strengthen it into a second job identity/retirement decision.
                            if (job == null || job.Disposition != JobDisposition.Completed && job.Disposition != JobDisposition.Irrecoverable)
                                return new CleanupAnswer(CleanupStatus.Refused, EvidenceRefusal.Conflict);
                            if (jobRead.Row.RetainedBytes > _readLimits.MaxStateBytesPerRead - held)
                                return new CleanupAnswer(CleanupStatus.Unavailable, EvidenceRefusal.None);
                            held += jobRead.Row.RetainedBytes;
                            if (!ProjectionFits(read, held)) return new CleanupAnswer(CleanupStatus.Unavailable, EvidenceRefusal.None);
                        }
                        finally { CloseCensus(jobRead.Ticket); }
                    }
                    var closed = new CleanupDuty(duty.DutyId, duty.Kind, duty.Job, duty.Locator, true);
                    var delta = new InventoryDelta(Producers(), Items(), Qualifications(), Gaps(), 0,
                        ImmutableArray<JobSummary>.Empty, null, null, ImmutableArray.Create(closed));
                    outcome = CommitBoundedDelta(request.Grant, binding, read, delta, held, request.Cut, cancellation);
                    return new CleanupAnswer(outcome == Outcome.Done ? CleanupStatus.Done : CleanupStatusOf(outcome), EvidenceRefusal.None);
                }
                finally { CloseCensus(read.Ticket); }
            }
            finally { _gate.Exit(binding); }
        }
    }
}
