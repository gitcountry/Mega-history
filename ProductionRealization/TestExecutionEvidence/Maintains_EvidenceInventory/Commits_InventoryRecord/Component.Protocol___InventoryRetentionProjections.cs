// ◆ One requested completed job, exact requested parents and complete same-pin nonterminal-pin facts.
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_InputRetention;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        private Outcome RetentionProjection(RetireInputsRequest request, CancellationToken cancellation,
            out InventoryCensusRead master, out RetentionView view, out long held)
        {
            view = null; held = 4096 + 6 * (32 + 8L * request.Inputs.Length) + 192L * request.Inputs.Length;
            ExecutionBinding binding = request.Grant.Binding;
            foreach (EvidenceReference input in request.Inputs) held += InventoryReadMemoryCharge.Item(input);
            master = WriteKeyCensus(binding, null, new InventoryWriteKey(InventoryLogRowKind.Job, request.Job.JobId),
                request.Cut, cancellation);
            Outcome outcome = WriteReadOutcome(master.Status);
            if (outcome != Outcome.Done) return outcome;
            if (!ProjectionFits(master, held)) return Outcome.Unavailable;
            JobSummary job = master.Row == null ? null : master.Row.Job;
            if (job == null && !master.Census.Jobs.HasValue) return Outcome.Unavailable;
            InventoryReadPin pin = WritePin(binding, master);
            var items = new ItemSummary[request.Inputs.Length];
            var producers = new ProducerSummary[request.Inputs.Length];
            for (int i = 0; i < request.Inputs.Length; i++)
            {
                EvidenceReference input = request.Inputs[i];
                if (input == null) continue;
                InventoryCensusRead itemRead = WriteKeyCensus(binding, pin,
                    new InventoryWriteKey(InventoryLogRowKind.Item, input.ItemId), request.Cut, cancellation);
                try
                {
                    outcome = WriteReadOutcome(itemRead.Status);
                    if (outcome != Outcome.Done) return outcome;
                    InventoryLogRow row = itemRead.Row;
                    if (row == null)
                    {
                        if (!master.Census.Items.HasValue) return Outcome.Unavailable;
                        continue;
                    }
                    if (row.RetainedBytes > _readLimits.MaxStateBytesPerRead - held) return Outcome.Unavailable;
                    held += row.RetainedBytes;
                    if (!ProjectionFits(master, held)) return Outcome.Unavailable;
                    items[i] = row.Item;
                }
                finally { CloseCensus(itemRead.Ticket); }
                if (items[i].Producer != null)
                {
                    InventoryCensusRead producer = WriteCensus(binding, pin, EvidenceReadSelection.ForProducers(), 0,
                        items[i].Producer, request.Cut, cancellation);
                    try
                    {
                        outcome = WriteReadOutcome(producer.Status);
                        if (outcome != Outcome.Done) return outcome;
                        if (producer.Row == null)
                        {
                            if (!master.Census.Producers.HasValue) return Outcome.Unavailable;
                        }
                        else
                        {
                            if (producer.Row.RetainedBytes > _readLimits.MaxStateBytesPerRead - held) return Outcome.Unavailable;
                            held += producer.Row.RetainedBytes;
                            if (!ProjectionFits(master, held)) return Outcome.Unavailable;
                            producers[i] = producer.Row.Producer;
                        }
                    }
                    finally { CloseCensus(producer.Ticket); }
                }
            }
            ImmutableArray<InputPinFacts> facts;
            outcome = NonterminalPinFacts(binding, master, items, held, request.Cut, cancellation, out facts);
            if (outcome != Outcome.Done) return outcome;
            view = new RetentionView(binding.ExecutionId, master.Census.Revision, ImmutableArray.Create(items),
                job == null ? ImmutableArray<JobSummary>.Empty : ImmutableArray.Create(job),
                ImmutableArray.Create(producers), facts);
            return Late(request.Cut, cancellation);
        }

        private Outcome NonterminalPinFacts(ExecutionBinding binding, InventoryCensusRead master, ItemSummary[] items,
            long held, MonotonicCut cut, CancellationToken cancellation, out ImmutableArray<InputPinFacts> facts)
        {
            facts = ImmutableArray<InputPinFacts>.Empty;
            if (!ProjectionFits(master, held)) return Outcome.Unavailable;
            var found = new bool[items.Length];
            var contradictory = new bool[items.Length];
            bool needed = false;
            foreach (ItemSummary item in items) if (item != null && !item.DeletionEstablished) needed = true;
            long seen = 0;
            if (needed)
                while (true)
                {
                    InventoryCensusRead read = WriteCensus(binding, WritePin(binding, master), EvidenceReadSelection.ForJobs(),
                        seen, null, cut, cancellation);
                    try
                    {
                        Outcome outcome = WriteReadOutcome(read.Status);
                        if (outcome != Outcome.Done) return outcome;
                        if (read.Row == null) break;
                        JobSummary job = read.Row.Job;
                        bool nonterminal = job.Disposition == JobDisposition.Pending || job.Disposition == JobDisposition.Processing;
                        if (!job.Windows.IsDefault)
                            foreach (JobWindow window in job.Windows)
                            {
                                if (window == null || window.Frames.IsDefault) continue;
                                foreach (JobFrame frame in window.Frames)
                                {
                                    if (frame == null || frame.Item == null) continue;
                                    for (int i = 0; i < items.Length; i++)
                                    {
                                        ItemSummary item = items[i];
                                        if (item == null || item.DeletionEstablished || !string.Equals(item.Item.ItemId, frame.Item.ItemId)) continue;
                                        if (!InventoryCensusRules.SameItem(item.Item, frame.Item)) contradictory[i] = true;
                                        else if (nonterminal) found[i] = true;
                                    }
                                }
                            }
                        if (seen == long.MaxValue) return Outcome.Unavailable;
                        seen++;
                    }
                    finally { CloseCensus(read.Ticket); }
                }
            if (needed && master.Census.Jobs.HasValue && seen != master.Census.Jobs.Value) return Outcome.Unavailable;
            var exact = new InputPinFacts[items.Length];
            for (int i = 0; i < items.Length; i++)
            {
                ItemSummary item = items[i];
                if (item == null) continue;
                bool? any = item.DeletionEstablished ? (bool?)null : found[i] ? true :
                    master.Census.Jobs.HasValue && !contradictory[i] ? (bool?)false : null;
                // [Constraint] a witnessed exact pin can safely keep even with another contradictory legacy row. A
                //   negative needs the full qualified family and the original same-id/full-reference equivalence
                //   domain.
                if (!item.DeletionEstablished && !any.HasValue) return Outcome.Unavailable;
                exact[i] = new InputPinFacts(item.Item, any);
            }
            facts = ImmutableArray.Create(exact);
            return Late(cut, cancellation);
        }

        private static ItemSummary RetentionItem(RetentionView view, EvidenceReference item)
        {
            for (int i = 0; i < view.Items.Length; i++)
                if (view.Items[i] != null && InventoryCensusRules.SameItem(view.Items[i].Item, item)) return view.Items[i];
            return null;
        }
    }
}
