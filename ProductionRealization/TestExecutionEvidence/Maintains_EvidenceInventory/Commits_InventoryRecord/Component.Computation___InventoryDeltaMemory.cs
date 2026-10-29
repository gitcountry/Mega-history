// ◆ Ordinary request-bounded delta graphs and conservative overlapping codec arrays, never a whole stored inventory.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal static class InventoryDeltaMemory
    {
        private static long Add(long a, long b) { return a > long.MaxValue - b ? long.MaxValue : a + b; }
        private static long Text(string value) { return InventoryReadMemoryCharge.Text(value); }
        private static long Time(ObservationTime value) { return value == null ? 0 : Add(128, Text(value.ClockDomain)); }
        private static long Reference(EvidenceReference value) { return InventoryReadMemoryCharge.Item(value); }
        private static long Producer(ProducerRef value) { return InventoryReadMemoryCharge.Producer(value); }
        private static long Occurrence(SourceOccurrence value)
        {
            if (value == null) return 0;
            long bytes = Add(128, Add(Text(value.OccurrenceId), Time(value.Captured)));
            if (value.Session != null) bytes = Add(bytes, Add(64, Text(value.Session.SessionId)));
            if (value.Binding != null) bytes = Add(bytes, Add(64, Text(value.Binding.Sha256)));
            return bytes;
        }
        private static long Use(ItemUse value)
        {
            if (value == null) return 0;
            long bytes = Add(96, Text(value.WindowId));
            if (value.Command != null) bytes = Add(bytes, Add(80, Add(Text(value.Command.ExecutionId), Text(value.Command.AdmissionId))));
            return bytes;
        }
        private static long Item(ItemSummary value)
        {
            if (value == null) return 0;
            long bytes = Add(128, Add(Reference(value.Item), Add(Producer(value.Producer), Occurrence(value.Occurrence))));
            return value.UseSummary == null ? bytes : Add(bytes, Add(128, Reference(value.UseSummary.Item)));
        }
        private static long Gap(EvidenceGap value)
        {
            if (value == null) return 0;
            return Add(256, Add(Text(value.GapId), Add(Text(value.Stage), Add(Text(value.Diagnostics),
                Add(Time(value.From), Time(value.To))))));
        }
        private static long Attempt(AttemptFact value)
        { return value == null ? 0 : Add(160, Add(Text(value.AttemptId), Add(Time(value.Opened), Time(value.FoundAt)))); }
        private static long Job(JobSummary value)
        {
            if (value == null) return 0;
            long bytes = Add(256, Add(InventoryReadMemoryCharge.Job(value.Job), Producer(value.Producer)));
            if (value.Attempts != null) bytes = Add(bytes, Add(80, Add(Attempt(value.Attempts.Latest), Attempt(value.Attempts.LastFoundUnclosed))));
            if (value.Failure != null) bytes = Add(bytes, Add(80, Add(Text(value.Failure.Reason), Time(value.Failure.Observed))));
            if (!value.Windows.IsDefault)
            {
                bytes = Add(bytes, 32 + 8L * value.Windows.Length);
                foreach (JobWindow window in value.Windows)
                {
                    if (window == null) continue;
                    bytes = Add(bytes, Add(128, Add(Text(window.WindowId), Add(Time(window.From), Time(window.To)))));
                    if (!window.Frames.IsDefault)
                    {
                        bytes = Add(bytes, 32 + 8L * window.Frames.Length);
                        foreach (JobFrame frame in window.Frames)
                            if (frame != null) bytes = Add(bytes, Add(64, Add(Reference(frame.Item), Occurrence(frame.Occurrence))));
                    }
                    if (!window.Missing.IsDefault)
                    {
                        bytes = Add(bytes, 32 + 8L * window.Missing.Length);
                        foreach (EvidenceGap gap in window.Missing) bytes = Add(bytes, Gap(gap));
                    }
                }
            }
            return Add(bytes, Reference(value.VerifiedOutput));
        }
        private static long Array(long count) { return 32 + 8 * count; }

        internal static long Graph(InventoryDelta delta)
        {
            if (delta == null) return long.MaxValue;
            long bytes = 1024;
            if (!delta.Producers.IsDefault)
            { bytes = Add(bytes, Array(delta.Producers.Length)); foreach (ProducerSummary p in delta.Producers) if (p != null) bytes = Add(bytes, Add(80, Producer(p.Producer))); }
            if (!delta.Items.IsDefault)
            { bytes = Add(bytes, Array(delta.Items.Length)); foreach (ItemSummary item in delta.Items) bytes = Add(bytes, Item(item)); }
            if (!delta.UseAppends.IsDefault)
            { bytes = Add(bytes, Array(delta.UseAppends.Length)); foreach (InventoryUseAppend use in delta.UseAppends) if (use != null) bytes = Add(bytes, Add(80, Add(Reference(use.Parent), Use(use.Use)))); }
            if (!delta.Qualifications.IsDefault)
            { bytes = Add(bytes, Array(delta.Qualifications.Length)); foreach (ItemQualification q in delta.Qualifications) if (q != null) bytes = Add(bytes, Add(80, Add(Text(q.ItemId), Text(q.RuleId)))); }
            if (!delta.Gaps.IsDefault)
            { bytes = Add(bytes, Array(delta.Gaps.Length)); foreach (EvidenceGap gap in delta.Gaps) bytes = Add(bytes, Gap(gap)); }
            if (!delta.Jobs.IsDefault)
            { bytes = Add(bytes, Array(delta.Jobs.Length)); foreach (JobSummary job in delta.Jobs) bytes = Add(bytes, Job(job)); }
            if (!delta.Cleanup.IsDefault)
            { bytes = Add(bytes, Array(delta.Cleanup.Length)); foreach (CleanupDuty duty in delta.Cleanup) if (duty != null) bytes = Add(bytes,
                Add(96, Add(Text(duty.DutyId), Add(Text(duty.Locator), InventoryReadMemoryCharge.Job(duty.Job))))); }
            if (delta.Series != null) bytes = Add(bytes, Add(80, Text(delta.Series.Digest)));
            if (delta.HandoffBasis != null) bytes = Add(bytes, Add(384,
                Add(Text(delta.HandoffBasis.Handoff == null ? null : delta.HandoffBasis.Handoff.TerminalIdentity),
                    Text(delta.HandoffBasis.Before == null ? null : delta.HandoffBasis.Before.TailDigest))));
            return bytes;
        }
        internal static long EncodingPeak(InventoryDelta delta, long bindingBytes)
        {
            long graph = Add(Graph(delta), bindingBytes);
            // [Constraint] raw UTF16 encoding fits the graph charge. Six such extents cover the ordinary codec's
            //   body/content/final arrays and growing old/new stream overlap; a source seal uses native row streaming.
            return graph > (long.MaxValue - 8192) / 6 ? long.MaxValue : 8192 + graph * 6;
        }
    }
}
