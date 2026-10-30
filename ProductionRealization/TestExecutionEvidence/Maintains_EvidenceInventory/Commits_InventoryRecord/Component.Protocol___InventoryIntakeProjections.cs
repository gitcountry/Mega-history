// ◆ Complete same-pin candidate facts, retaining one parent and one matched original use, never its use ledger.
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_EvidenceIntake;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        // [Constraint] the returned master ticket stays Active through the caller's last fact/byte/hash use. Child
        //   reads independently reserve their overlap; only a graph admitted into the still-held master allowance is
        //   transferred out of a child read. Every lookup is at the master's exact pin and completes its full prefix.
        private Outcome CandidateProjection(CandidateRequest request, bool qualificationIdentity,
            CancellationToken cancellation, out InventoryCensusRead master, out IntakeView view,
            out ItemQualification qualification, out long held)
        {
            view = null; qualification = null; held = 2048L + request.Bytes.Length;
            ExecutionBinding binding = request.Grant.Binding;
            master = WriteCensus(binding, null, EvidenceReadSelection.ForProducers(), 0, request.Producer, request.Cut, cancellation);
            Outcome outcome = WriteReadOutcome(master.Status);
            if (outcome != Outcome.Done) return outcome;
            if (!ProjectionFits(master, held)) return Outcome.Unavailable;
            InventoryCensus census = master.Census;
            InventoryReadPin pin = WritePin(binding, master);
            ProducerSummary producer = master.Row == null ? null : master.Row.Producer;
            if (producer == null && !census.Producers.HasValue) return Outcome.Unavailable;
            InventoryCensusRead itemRead = WriteKeyCensus(binding, pin,
                new InventoryWriteKey(InventoryLogRowKind.Item, request.Occurrence.OccurrenceId,
                    request.Producer, request.Use), request.Cut, cancellation);
            ItemSummary item;
            OccurrenceUseFacts facts = null;
            try
            {
                outcome = WriteReadOutcome(itemRead.Status);
                if (outcome != Outcome.Done) return outcome;
                InventoryLogRow row = itemRead.Row;
                item = row == null ? null : row.Item;
                if (item == null && !census.Items.HasValue) return Outcome.Unavailable;
                if (row != null)
                {
                    if (row.RetainedBytes > _readLimits.MaxStateBytesPerRead - held) return Outcome.Unavailable;
                    held += row.RetainedBytes;
                    if (!ProjectionFits(master, held)) return Outcome.Unavailable;
                    InventoryUseCensus uses = row.UseFacts;
                    if (uses == null || !InventoryUseCensusRules.Consistent(uses) ||
                        !InventoryCensusRules.SameItem(uses.Parent, item.Item) ||
                        uses.UnknownMember && uses.MatchedUse == null) return Outcome.Unavailable;
                    facts = new OccurrenceUseFacts(item.Item, uses.MatchedUse, uses.VideoInputs,
                        uses.VideoWindowRecorded, uses.NextOrdinal);
                }
            }
            finally { CloseCensus(itemRead.Ticket); }
            bool? nextExists = null;
            string nextId = item == null ? InventoryWriteKeys.NextItemId(census.Items) : null;
            if (nextId != null)
            {
                InventoryCensusRead collision = WriteKeyCensus(binding, pin,
                    new InventoryWriteKey(InventoryLogRowKind.Item, nextId), request.Cut, cancellation);
                try
                {
                    outcome = WriteReadOutcome(collision.Status);
                    if (outcome != Outcome.Done) return outcome;
                    nextExists = collision.Row != null;
                }
                finally { CloseCensus(collision.Ticket); }
                // [Constraint] qualification identities append once even in an old prefix containing an orphan
                //   identity. An occupied append key cannot be overwritten by accepting a new item of that id.
                if (nextExists == false)
                {
                    InventoryCensusRead oldQualification = WriteKeyCensus(binding, pin,
                        new InventoryWriteKey(InventoryLogRowKind.Qualification, nextId), request.Cut, cancellation);
                    try
                    {
                        outcome = WriteReadOutcome(oldQualification.Status);
                        if (outcome != Outcome.Done) return outcome;
                        if (oldQualification.Row != null) return Outcome.Unavailable;
                    }
                    finally { CloseCensus(oldQualification.Ticket); }
                }
            }
            if (qualificationIdentity && item != null)
            {
                InventoryCensusRead identity = WriteKeyCensus(binding, pin,
                    new InventoryWriteKey(InventoryLogRowKind.Qualification, item.Item.ItemId), request.Cut, cancellation);
                try
                {
                    outcome = WriteReadOutcome(identity.Status);
                    if (outcome != Outcome.Done) return outcome;
                    if (identity.Row != null)
                    {
                        if (identity.Row.RetainedBytes > _readLimits.MaxStateBytesPerRead - held) return Outcome.Unavailable;
                        held += identity.Row.RetainedBytes;
                        if (!ProjectionFits(master, held)) return Outcome.Unavailable;
                        qualification = identity.Row.Qualification;
                    }
                }
                finally { CloseCensus(identity.Ticket); }
            }
            view = new IntakeView(binding.ExecutionId, census.Revision,
                producer == null ? Producers() : ImmutableArray.Create(producer),
                item == null ? Items() : ImmutableArray.Create(item), census.AcceptedBytes,
                census.AcceptedFrames, census.Handoff != null, Gaps(), census.Items, nextExists, facts);
            return Late(request.Cut, cancellation);
        }

        private bool ProjectionFits(InventoryCensusRead master, long held)
        {
            return _readLimits != null && master.HeldBytes >= 0 && held >= 0 &&
                master.HeldBytes <= _readLimits.MaxStateBytesPerRead &&
                held <= _readLimits.MaxStateBytesPerRead - master.HeldBytes;
        }
    }
}
