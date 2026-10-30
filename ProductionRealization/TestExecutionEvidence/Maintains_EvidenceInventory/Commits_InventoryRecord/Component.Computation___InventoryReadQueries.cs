// ◆ Complete request bindings for the existing bounded read selections and their issued memory tokens.
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal static class InventoryReadQueries
    {
        internal static bool Binding(ExecutionBinding binding)
        { return binding != null && binding.Root != null && !string.IsNullOrEmpty(binding.ExecutionId) && binding.ExecutionId.Length <= 96; }
        internal static bool Page(SourceReadPageBudget budget)
        { return budget != null && budget.MaxItems > 0 && budget.MaxPayloadBytes > 0; }
        internal static bool Work(SourceReadWorkBudget budget)
        { return budget != null && budget.MaxInputBytes > 0; }
        internal static bool Item(EvidenceReference item, ExecutionBinding binding)
        {
            return item != null && InventoryFormat.SameExecution(item.ExecutionId, binding.ExecutionId) &&
                !string.IsNullOrEmpty(item.ItemId) && !string.IsNullOrEmpty(item.Generation) &&
                item.InventoryRevision > 0 && item.Length >= 0 && InventoryFormat.ValidDigest(item.Sha256);
        }
        internal static bool Job(JobRef job, ExecutionBinding binding)
        {
            return job != null && InventoryFormat.SameExecution(job.ExecutionId, binding.ExecutionId) &&
                !string.IsNullOrEmpty(job.JobId) && job.AcceptedRevision > 0;
        }
        internal static bool Expectation(InventoryReadExpectation expected, ExecutionBinding binding)
        {
            if (expected == null) return true;
            if (expected.MinimumRevision < 0) return false;
            InventoryReadPin pin = expected.ExactPin;
            if (pin == null) return true;
            if (!InventoryFormat.SameBinding(pin.Binding, binding) || pin.Revision < expected.MinimumRevision ||
                pin.Revision < 0 || pin.CommittedEndOffset < 0 || !InventoryFormat.ValidDigest(pin.TailDigest)) return false;
            return pin.Revision == 0 ? pin.CommittedEndOffset == 0 && string.Equals(pin.TailDigest, InventoryFormat.GenesisDigest)
                : pin.CommittedEndOffset > 0;
        }
        internal static bool Evidence(ReadEvidenceRequest request)
        {
            if (request == null || !Binding(request.Binding) || request.Selection == null ||
                !Page(request.PageBudget) || !Work(request.WorkBudget) || request.FromIndex < 0 ||
                !Expectation(request.Expected, request.Binding)) return false;
            EvidenceReadSelection selection = request.Selection;
            if (selection.Kind == EvidenceReadKind.Item || selection.Kind == EvidenceReadKind.ItemUsesPage)
            { if (!Item(selection.Item, request.Binding) || selection.Job != null) return false; }
            else if (selection.Kind == EvidenceReadKind.Job || selection.Kind == EvidenceReadKind.JobCleanup)
            { if (!Job(selection.Job, request.Binding) || selection.Item != null) return false; }
            else if (selection.Job != null || selection.Item != null) return false;
            if ((int)selection.Kind < 0 || selection.Kind > EvidenceReadKind.ItemUsesPage) return false;
            return request.FromIndex == 0 || selection.Kind != EvidenceReadKind.Summary &&
                selection.Kind != EvidenceReadKind.Item && selection.Kind != EvidenceReadKind.Job &&
                selection.Kind != EvidenceReadKind.JobCleanup;
        }
        internal static bool Source(SealedSourceReference source)
        {
            return source != null && Binding(source.Binding) && source.InventoryRevision > 0 &&
                source.ManifestEncoding >= 1 && source.ManifestEncoding <= SealedSourceEncoding.PinnedManifest &&
                InventoryFormat.ValidDigest(source.ManifestDigest);
        }
        internal static bool SourcePage(ReadSourcePageRequest request)
        {
            return request != null && Source(request.Source) && request.FromIndex >= 0 &&
                (int)request.List >= 0 && request.List <= SealedSourceList.ItemUses && Page(request.PageBudget) &&
                Work(request.WorkBudget) && (request.List == SealedSourceList.ItemUses
                ? Item(request.ParentItem, request.Source.Binding) : request.ParentItem == null);
        }
        internal static bool Open(OpenSourceRequest request)
        {
            return request != null && Binding(request.Binding) && Work(request.WorkBudget) &&
                (request.ManifestDigest == null || InventoryFormat.ValidDigest(request.ManifestDigest));
        }
        internal static bool SameSource(SealedSourceReference a, SealedSourceReference b)
        {
            return a == null || b == null ? a == null && b == null :
                InventoryFormat.SameBinding(a.Binding, b.Binding) && string.Equals(a.ManifestDigest, b.ManifestDigest) &&
                a.InventoryRevision == b.InventoryRevision && a.ManifestEncoding == b.ManifestEncoding;
        }
        internal static bool SameExpectation(InventoryReadExpectation a, InventoryReadExpectation b)
        {
            if (a == null || b == null) return a == null && b == null;
            if (a.MinimumRevision != b.MinimumRevision) return false;
            InventoryReadPin x = a.ExactPin, y = b.ExactPin;
            return x == null || y == null ? x == null && y == null :
                InventoryFormat.SameBinding(x.Binding, y.Binding) && x.Revision == y.Revision &&
                x.CommittedEndOffset == y.CommittedEndOffset && string.Equals(x.TailDigest, y.TailDigest);
        }
        internal static bool SameSelection(EvidenceReadSelection a, EvidenceReadSelection b)
        {
            if (a == null || b == null) return a == null && b == null;
            return a.Kind == b.Kind && SameOptionalItem(a.Item, b.Item) &&
                (a.Job == null || b.Job == null ? a.Job == null && b.Job == null : InventoryCensusRules.SameJob(a.Job, b.Job));
        }
        internal static bool SameOptionalItem(EvidenceReference a, EvidenceReference b)
        { return a == null || b == null ? a == null && b == null : InventoryCensusRules.SameItem(a, b); }
        internal static bool SamePage(SourceReadPageBudget a, SourceReadPageBudget b)
        { return a == null || b == null ? a == null && b == null : a.MaxItems == b.MaxItems && a.MaxPayloadBytes == b.MaxPayloadBytes; }
        internal static bool Same(InventoryCursorQuery a, InventoryCursorQuery b)
        {
            return a.Operation == b.Operation && InventoryFormat.SameBinding(a.Binding, b.Binding) &&
                SameExpectation(a.Expected, b.Expected) && SameSelection(a.Selection, b.Selection) &&
                SameSource(a.Source, b.Source) && a.List == b.List && SameOptionalItem(a.Parent, b.Parent) &&
                string.Equals(a.Digest, b.Digest) && a.FromIndex == b.FromIndex && SamePage(a.PageBudget, b.PageBudget) &&
                SameSeries(a.ExpectedSeries, b.ExpectedSeries) && a.RetainEmpty == b.RetainEmpty &&
                (a.ExactProducer == null || b.ExactProducer == null ? a.ExactProducer == null && b.ExactProducer == null :
                    InventoryCensusRules.SameProducer(a.ExactProducer, b.ExactProducer));
        }
        internal static bool SameSeries(SampleSeriesReference a, SampleSeriesReference b)
        { return a == null || b == null ? a == null && b == null :
            a.Count == b.Count && a.Revision == b.Revision && string.Equals(a.Sha256, b.Sha256); }
    }
}
