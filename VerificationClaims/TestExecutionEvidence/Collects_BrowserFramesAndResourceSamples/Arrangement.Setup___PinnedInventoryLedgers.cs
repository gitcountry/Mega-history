//◆ The inventory's summary series and pin, then the complete producer, item, gap and job ledgers and each item's
//◆  complete use list at that same pin, read through the public bounded selections, so a Pair's assertions keep judging
//◆  one prefix. Not the whole inventory: no open-cleanup ledger, stage, handoff, completeness or payload.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    //◆ a final answer other than Ready, a missing, changed or other-binding pin, or a missing ledger throws; none
    //◆  becomes an empty row list. Every issued cursor is released. The finite call count contains a broken arrangement
    //◆  and is no product row limit.
    internal sealed class PinnedInventoryLedgers
    {
        private readonly Dictionary<ItemSummary, ImmutableArray<ItemUse>> _uses = new Dictionary<ItemSummary, ImmutableArray<ItemUse>>();

        private PinnedInventoryLedgers() { }

        internal SampleSeriesReference Series { get; private set; }
        internal ImmutableArray<ProducerSummary> Producers { get; private set; }
        internal ImmutableArray<ItemSummary> Items { get; private set; }
        internal ImmutableArray<EvidenceGap> Gaps { get; private set; }
        internal ImmutableArray<JobSummary> Jobs { get; private set; }

        internal ImmutableArray<ItemUse> UsesOf(ItemSummary item) { return _uses[item]; }

        internal static PinnedInventoryLedgers ReadFrom(IEvidenceRead read, ExecutionBinding binding, MonotonicCut cut)
        {
            var ledgers = new PinnedInventoryLedgers();
            InventoryReadPin pin = null;
            Pages(read, binding, EvidenceReadSelection.ForSummary(), null, cut, page =>
            {
                if (page.Summary == null) throw new InvalidOperationException("the inventory's summary was missing");
                ledgers.Series = page.Summary.Series;
                if (pin == null) pin = page.Pin;
            });
            ledgers.Producers = Rows(read, binding, EvidenceReadSelection.ForProducers(), page => page.Producers, pin, cut);
            ledgers.Items = Rows(read, binding, EvidenceReadSelection.ForItems(), page => page.Items, pin, cut);
            ledgers.Gaps = Rows(read, binding, EvidenceReadSelection.ForGaps(), page => page.Gaps, pin, cut);
            ledgers.Jobs = Rows(read, binding, EvidenceReadSelection.ForJobs(), page => page.Jobs, pin, cut);
            foreach (ItemSummary item in ledgers.Items)
                ledgers._uses.Add(item, Rows(read, binding, EvidenceReadSelection.ForItemUses(item.Item), page => page.ItemUses, pin, cut));
            return ledgers;
        }

        private static ImmutableArray<T> Rows<T>(IEvidenceRead read, ExecutionBinding binding, EvidenceReadSelection selection,
            Func<EvidenceReadPage, ImmutableArray<T>> select, InventoryReadPin pin, MonotonicCut cut)
        {
            var rows = ImmutableArray.CreateBuilder<T>();
            Pages(read, binding, selection, pin, cut, page =>
            {
                ImmutableArray<T> selected = select(page);
                if (selected.IsDefault) throw new InvalidOperationException("the inventory's " + selection.Kind + " ledger was missing");
                rows.AddRange(selected);
            });
            return rows.ToImmutable();
        }

        private static void Pages(IEvidenceRead read, ExecutionBinding binding, EvidenceReadSelection selection,
            InventoryReadPin pin, MonotonicCut cut, Action<EvidenceReadPage> observe)
        {
            var issued = new List<EvidenceReadCursor>();
            InventoryReadExpectation expected = pin == null ? null : new InventoryReadExpectation(pin, 0);
            EvidenceReadCursor cursor = null;
            Exception primary = null;
            try
            {
                for (int call = 0; call < 256; call++)
                {
                    EvidenceAnswer answer = read.ReadEvidence(new ReadEvidenceRequest(binding, expected, selection, 0,
                        new SourceReadPageBudget(1, 1024 * 1024), new SourceReadWorkBudget(65536), cursor, cut), CancellationToken.None);
                    if (answer != null && answer.Page != null && answer.Page.Continuation != null) issued.Add(answer.Page.Continuation);
                    if (answer != null && answer.Progress != null && answer.Progress.Continuation != null) issued.Add(answer.Progress.Continuation);
                    if (answer != null && answer.Status == EvidenceReadStatus.Scanning && answer.Progress != null && answer.Progress.Continuation != null)
                    {
                        cursor = answer.Progress.Continuation;
                        continue;
                    }
                    if (answer == null || answer.Status != EvidenceReadStatus.Ready || answer.Page == null)
                        throw new InvalidOperationException("the inventory was not read: " + (answer == null ? "no answer" : answer.Status + "/" + answer.Issue));
                    EvidenceReadPage page = answer.Page;
                    if (page.Pin == null || (pin == null ? !SameBinding(binding, page.Pin.Binding) : !SamePin(pin, page.Pin)))
                        throw new InvalidOperationException("the inventory's " + selection.Kind + " page had a missing, changed or other-binding pin");
                    if (pin == null) pin = page.Pin;
                    observe(page);
                    if (page.End == SourcePageEnd.Complete) return;
                    if (page.Continuation == null) throw new InvalidOperationException("the inventory's " + selection.Kind + " page did not continue");
                    cursor = page.Continuation;
                }
                throw new InvalidOperationException("the inventory's finite read did not finish within 256 calls");
            }
            catch (Exception failure) { primary = failure; throw; }
            finally
            {
                var errors = new List<Exception>();
                foreach (EvidenceReadCursor token in issued)
                    try { read.ReleaseEvidenceRead(token); } catch (Exception error) { errors.Add(error); }
                if (errors.Count != 0)
                { if (primary != null) errors.Insert(0, primary); throw new AggregateException("inventory read cursor release failed", errors); }
            }
        }

        //◆ the inventory's own pin identity: ExecutionId ignores ASCII letter case; every other field is exact.
        private static bool SamePin(InventoryReadPin a, InventoryReadPin b)
        {
            return SameBinding(a.Binding, b.Binding) && a.Revision == b.Revision
                && a.CommittedEndOffset == b.CommittedEndOffset && a.TailDigest == b.TailDigest;
        }

        private static bool SameBinding(ExecutionBinding a, ExecutionBinding b)
        {
            return a != null && b != null && a.Root != null && b.Root != null
                && a.Root.Identity == b.Root.Identity && SameExecution(a.ExecutionId, b.ExecutionId)
                && a.ActivationId == b.ActivationId;
        }

        private static bool SameExecution(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int at = 0; at < a.Length; at++)
            { char x = a[at], y = b[at]; if (x >= 'A' && x <= 'Z') x = (char)(x + 32); if (y >= 'A' && y <= 'Z') y = (char)(y + 32); if (x != y) return false; }
            return true;
        }
    }
}
