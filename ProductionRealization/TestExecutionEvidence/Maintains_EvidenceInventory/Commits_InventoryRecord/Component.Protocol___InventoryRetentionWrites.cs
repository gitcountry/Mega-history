// ◆ Mark-before-delete and same-revision confirmation from bounded requested-input projections.
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_InputRetention;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        private RetireInputsAnswer RetireInputsBounded(RetireInputsRequest request, CancellationToken cancellation)
        {
            if (request == null || !ValidGrant(request.Grant) || request.Job == null || request.VerifiedOutput == null ||
                request.Inputs.IsDefault) return RetireOf(RetireInputsStatus.Refused, EvidenceRefusal.Invalid);
            ExecutionBinding binding = request.Grant.Binding;
            Outcome outcome = Late(request.Cut, cancellation);
            if (outcome != Outcome.Done) return RetireOf(RetireStatusOf(outcome), EvidenceRefusal.None);
            // [Constraint] this reservation remains held across closing/replacing native census tickets: the decision
            //   and requested rows still exist while the mark is re-read and deletion observations are assembled.
            InventoryReadAdmission operation = _terms.BeginOperation(binding);
            if (operation == null) return RetireOf(RetireInputsStatus.Unavailable, EvidenceRefusal.None);
            try
            {
                if (!_gate.Enter(binding, request.Cut, cancellation))
                    return RetireOf(RetireStatusOf(Lapse(request.Cut, cancellation)), EvidenceRefusal.None);
                InventoryCensusRead master = null;
                try
                {
                    RetentionView view;
                    long held;
                    outcome = RetentionProjection(request, cancellation, out master, out view, out held);
                    if (outcome != Outcome.Done) return RetireOf(RetireStatusOf(outcome), EvidenceRefusal.None);
                    // [Constraint] request/result reference arrays, both original/reloaded views, the pure owner's
                    //   bounded decision arrays and the mark/confirmation delta may overlap. Charge before creating
                    //   them.
                    long arrays = 8192 + 512L * request.Inputs.Length + InventoryDeltaMemory.GrantInput(request.Grant) +
                        InventoryReadMemoryCharge.Job(request.Job) + InventoryReadMemoryCharge.Item(request.VerifiedOutput);
                    if (held > _readLimits.MaxStateBytesPerRead || arrays > _readLimits.MaxStateBytesPerRead - held)
                        return RetireOf(RetireInputsStatus.Unavailable, EvidenceRefusal.None);
                    held += arrays;
                    if (!ProjectionFits(master, held)) return RetireOf(RetireInputsStatus.Unavailable, EvidenceRefusal.None);
                    RetentionDecision decision = _retention.Decide(view, request.Job, request.VerifiedOutput, request.Inputs);
                    if (decision.Proposal == null) return RetireOf(RetireInputsStatus.Refused, decision.Refusal);
                    ImmutableArray<EvidenceReference> eligible = decision.Proposal.Marked;
                    var retired = new EvidenceReference[request.Inputs.Length];
                    var owed = new EvidenceReference[request.Inputs.Length];
                    var marks = new ItemSummary[eligible.Length];
                    int retiredCount = 0, owedCount = 0, markCount = 0;
                    foreach (EvidenceReference established in decision.Proposal.Established) retired[retiredCount++] = established;
                    foreach (EvidenceReference input in eligible)
                    {
                        ItemSummary item = RetentionItem(view, input);
                        if (item == null) return RetireOf(RetireInputsStatus.Unavailable, EvidenceRefusal.None);
                        if (!item.RetirementMarked) marks[markCount++] = RetentionHeader(item, false);
                    }
                    if (markCount != 0)
                    {
                        var delta = Delta(Producers(), ExactItems(marks, markCount), Qualifications(), Gaps());
                        outcome = CommitBoundedDelta(request.Grant, binding, master, delta, held, request.Cut, cancellation);
                        if (outcome != Outcome.Done) return RetireOf(RetireStatusOf(outcome), EvidenceRefusal.None);
                        CloseCensus(master.Ticket); master = null;
                        master = WriteCensus(binding, null, EvidenceReadSelection.ForSummary(), 0, null, request.Cut, cancellation);
                        outcome = WriteReadOutcome(master.Status);
                        if (outcome != Outcome.Done) return RetireOf(RetireStatusOf(outcome), EvidenceRefusal.None);
                        if (!ProjectionFits(master, held)) return RetireOf(RetireInputsStatus.Unavailable, EvidenceRefusal.None);
                    }
                    // [Constraint] ConfirmDeletion needs only these marked parents at this one revision. It does not
                    //   need a second global pin/job census and does not turn an incomplete census into a caller error.
                    var marked = new ItemSummary[eligible.Length];
                    InventoryReadPin pin = WritePin(binding, master);
                    for (int i = 0; i < eligible.Length; i++)
                    {
                        InventoryCensusRead row = WriteKeyCensus(binding, pin,
                            new InventoryWriteKey(InventoryLogRowKind.Item, eligible[i].ItemId), request.Cut, cancellation);
                        try
                        {
                            outcome = WriteReadOutcome(row.Status);
                            if (outcome != Outcome.Done) return RetireOf(RetireStatusOf(outcome), EvidenceRefusal.None);
                            ItemSummary item = row.Row == null ? null : row.Row.Item;
                            if (item == null || !InventoryCensusRules.SameItem(item.Item, eligible[i]) || !item.RetirementMarked)
                                return RetireOf(RetireInputsStatus.Unavailable, EvidenceRefusal.None);
                            if (row.Row.RetainedBytes > _readLimits.MaxStateBytesPerRead - held)
                                return RetireOf(RetireInputsStatus.Unavailable, EvidenceRefusal.None);
                            held += row.Row.RetainedBytes;
                            if (!ProjectionFits(master, held)) return RetireOf(RetireInputsStatus.Unavailable, EvidenceRefusal.None);
                            marked[i] = item;
                        }
                        finally { CloseCensus(row.Ticket); }
                    }
                    var confirmView = new RetentionView(binding.ExecutionId, master.Census.Revision,
                        ImmutableArray.Create(marked), ImmutableArray<JobSummary>.Empty,
                        ImmutableArray<ProducerSummary>.Empty, ImmutableArray<InputPinFacts>.Empty);
                    var deleted = new ItemSummary[eligible.Length];
                    int deletedCount = 0;
                    for (int i = 0; i < eligible.Length; i++)
                    {
                        StoreOutcome removal = _store.DeletePayload(request.Grant, binding, eligible[i].Generation, request.Cut, cancellation);
                        if (removal.Status == StoreOutcomeStatus.Stale || removal.Status == StoreOutcomeStatus.Closed)
                            return RetireOf(RetireInputsStatus.StaleAuthority, EvidenceRefusal.None);
                        outcome = Late(request.Cut, cancellation);
                        if (outcome != Outcome.Done) return RetireOf(RetireStatusOf(outcome), EvidenceRefusal.None);
                        bool absent = removal.Status == StoreOutcomeStatus.Committed || removal.Status == StoreOutcomeStatus.AlreadyAbsent;
                        RetentionDecision confirmed = _retention.ConfirmDeletion(confirmView,
                            new RemovalObservation(eligible[i], absent ? RemovalStatus.Absent : RemovalStatus.Unknown, confirmView.Revision));
                        if (confirmed.Proposal == null) return RetireOf(RetireInputsStatus.Refused, confirmed.Refusal);
                        foreach (EvidenceReference established in confirmed.Proposal.Established)
                        {
                            ItemSummary item = RetentionItem(confirmView, established);
                            if (item == null) return RetireOf(RetireInputsStatus.Unavailable, EvidenceRefusal.None);
                            if (!item.DeletionEstablished) deleted[deletedCount++] = RetentionHeader(item, true);
                            retired[retiredCount++] = established;
                        }
                        foreach (EvidenceReference pending in confirmed.Proposal.Marked) owed[owedCount++] = pending;
                    }
                    outcome = deletedCount == 0 ? Late(request.Cut, cancellation) :
                        CommitBoundedDelta(request.Grant, binding, master,
                            Delta(Producers(), ExactItems(deleted, deletedCount), Qualifications(), Gaps()), held, request.Cut, cancellation);
                    if (outcome != Outcome.Done) return RetireOf(RetireStatusOf(outcome), EvidenceRefusal.None);
                    var retiredExact = new EvidenceReference[retiredCount];
                    var owedExact = new EvidenceReference[owedCount];
                    for (int i = 0; i < retiredCount; i++) retiredExact[i] = retired[i];
                    for (int i = 0; i < owedCount; i++) owedExact[i] = owed[i];
                    return new RetireInputsAnswer(owedCount == 0 && decision.Kept.Length == 0 ?
                        RetireInputsStatus.Retired : RetireInputsStatus.Partial,
                        ImmutableArray.Create(retiredExact), ImmutableArray.Create(owedExact), decision.Kept, EvidenceRefusal.None);
                }
                finally { if (master != null) CloseCensus(master.Ticket); _gate.Exit(binding); }
            }
            finally { _terms.EndOperation(operation); }
        }

        private static ItemSummary RetentionHeader(ItemSummary item, bool deleted)
        { return new ItemSummary(item.Item, item.Producer, item.Occurrence, item.UseSummary, true, deleted); }

        private static ImmutableArray<ItemSummary> ExactItems(ItemSummary[] values, int count)
        {
            var exact = new ItemSummary[count];
            for (int i = 0; i < count; i++) exact[i] = values[i];
            return ImmutableArray.Create(exact);
        }
    }
}
