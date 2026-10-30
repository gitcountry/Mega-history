// ◆ Conservative retained cursor/request and native-context graphs, independent of encoded page budgets.
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal static class InventoryReadMemoryCharge
    {
        internal static long Text(string text) { return text == null ? 0 : 32 + 2L * text.Length; }
        internal static long Binding(ExecutionBinding binding)
        {
            return binding == null ? 0 : 64 + Text(binding.ExecutionId) + Text(binding.ActivationId) +
                (binding.Root == null ? 0 : 32 + Text(binding.Root.Identity));
        }
        internal static long Item(EvidenceReference item)
        {
            return item == null ? 0 : 96 + Text(item.ExecutionId) + Text(item.ItemId) +
                Text(item.Generation) + Text(item.Sha256);
        }
        internal static long Job(JobRef job)
        { return job == null ? 0 : 64 + Text(job.ExecutionId) + Text(job.JobId) + Text(job.TriggerId); }
        internal static long Producer(ProducerRef producer)
        { return producer == null ? 0 : 80 + Text(producer.ExecutionId) + Text(producer.ProducerId); }
        internal static long Use(ItemUse use)
        {
            return use == null ? 0 : 96 + Text(use.WindowId) + (use.Command == null ? 0 :
                80 + Text(use.Command.ExecutionId) + Text(use.Command.AdmissionId));
        }
        internal static long History(InventoryHistoryPageState history)
        { return history == null ? 0 : 256 + Text(history.Cursor == null ? null : history.Cursor.Token); }
        internal static long NativeContext(ExecutionBinding binding)
        {
            return 8192 + 2L * (32 + 65536) +
                12L * Text(binding == null || binding.Root == null ? null : binding.Root.Identity) +
                12L * Text(binding == null ? null : binding.ExecutionId) +
                4L * Text(binding == null ? null : binding.ActivationId);
        }
        // [Constraint] the exact payload output/native overlap law is shared by optional-fact admission and the
        //   actual native allocation. MaxBytes is only a request ceiling; the remaining item bytes determine length.
        internal static bool PayloadFits(ExecutionBinding binding, EvidenceReference item, long offset,
            long maxBytes, long maxStateBytes, long maxDecodedRowBytes)
        {
            long length = offset >= item.Length ? 0 : System.Math.Min(maxBytes, item.Length - offset);
            long control = NativeContext(binding) + 8L * Text(item.Generation);
            long output = 256 + Text(item.Sha256);
            return length <= int.MaxValue && output <= maxDecodedRowBytes && length <= maxDecodedRowBytes - output &&
                maxStateBytes >= 64 && control <= maxStateBytes - 64 && length <= (maxStateBytes - control - 64) / 2;
        }
        internal static long Query(InventoryCursorQuery query)
        {
            if (query == null) return 0;
            long bytes = 8192 + Binding(query.Binding) + Text(query.Digest) + Item(query.Parent) + Producer(query.ExactProducer);
            if (query.Selection != null) bytes += 64 + Item(query.Selection.Item) + Job(query.Selection.Job);
            if (query.WriteKey != null) bytes += 80 + Text(query.WriteKey.Identity) + Producer(query.WriteKey.Producer) + Use(query.WriteKey.CandidateUse);
            if (query.Source != null) bytes += 64 + Binding(query.Source.Binding) + Text(query.Source.ManifestDigest);
            if (query.ExpectedSeries != null) bytes += 64 + Text(query.ExpectedSeries.Sha256);
            if (query.Expected != null)
            {
                bytes += 32;
                InventoryReadPin pin = query.Expected.ExactPin;
                if (pin != null) bytes += 64 + Binding(pin.Binding) + Text(pin.TailDigest);
            }
            return bytes;
        }
        internal static long Rows(InventoryCursorQuery query, InventoryCursorState state)
        {
            return Query(query) + (state.Census == null ? 0 : state.Census.HeaderBytes) + state.PageBytes +
                (state.Candidate == null ? 0 : state.Candidate.RetainedBytes) +
                (state.Latest == null ? 0 : state.Latest.RetainedBytes) +
                (state.SelectedParent == null ? 0 : state.SelectedParent.RetainedBytes) +
                InventoryUseCensusRules.Charge(state.UseFacts);
        }
    }
}
