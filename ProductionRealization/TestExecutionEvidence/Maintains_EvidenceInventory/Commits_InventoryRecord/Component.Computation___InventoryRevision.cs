// ◆ Applies one revision's delta to the record before it; the one fold rule for writers, readers and restarts.
using System.Collections.Immutable;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal static class InventoryRevision
    {
        // [Constraint] the record at `revision` from the record at revision - 1 (null before the first revision), or
        //   null when the delta breaks a fold rule of InventoryDelta (then the region is Corrupt). The binding is the
        //   one the frame carried, already checked by the caller.
        internal static InventoryRecord Apply(InventoryRecord prior, ExecutionBinding binding, long revision, InventoryDelta delta)
        {
            if (delta == null || delta.Producers.IsDefault || delta.Items.IsDefault || delta.Qualifications.IsDefault || delta.Gaps.IsDefault
                || delta.Jobs.IsDefault || delta.Cleanup.IsDefault || delta.Samples < 0) return null;
            InventoryRecord before = prior ?? Empty(binding);
            if (revision != before.Revision + 1) return null;
            if (before.Samples > int.MaxValue - delta.Samples) return null;
            SeriesTail series = before.Series;
            if ((delta.Samples > 0) != (delta.Series != null)) return null;
            if (delta.Series != null)
            {
                long end = before.Series == null ? 0 : before.Series.End;
                long batches = before.Series == null ? 0 : before.Series.Batches;
                if (delta.Series.End <= end || !InventoryFormat.ValidDigest(delta.Series.Digest)) return null;
                series = new SeriesTail(delta.Series.End, batches + 1, delta.Series.Digest, revision);
            }
            if (delta.Handoff != null && before.Handoff != null || delta.Seal != null && before.Seal != null) return null;
            if (delta.Seal != null && before.Handoff == null && delta.Handoff == null) return null;
            ImmutableArray<ProducerSummary> producers = before.Producers;
            for (int i = 0; i < delta.Producers.Length; i++)
            {
                ProducerSummary p = delta.Producers[i];
                if (p == null || p.Producer == null) return null;
                producers = Put(producers, p, IndexOfProducer(producers, p.Producer));
            }
            ImmutableArray<ItemSummary> items = before.Items;
            for (int i = 0; i < delta.Items.Length; i++)
            {
                ItemSummary item = delta.Items[i];
                if (item == null || item.Item == null) return null;
                items = Put(items, item, IndexOfItem(items, item.Item.ItemId));
            }
            ImmutableArray<ItemQualification> qualifications = before.Qualifications;
            for (int i = 0; i < delta.Qualifications.Length; i++)
            {
                ItemQualification q = delta.Qualifications[i];
                if (q == null || IndexOfQualification(qualifications, q.ItemId) >= 0) return null;
                qualifications = Put(qualifications, q, -1);
            }
            ImmutableArray<EvidenceGap> gaps = before.Gaps;
            for (int i = 0; i < delta.Gaps.Length; i++)
            {
                EvidenceGap gap = delta.Gaps[i];
                if (gap == null || IndexOfGap(gaps, gap.GapId) >= 0) return null;
                gaps = Put(gaps, gap, -1);
            }
            ImmutableArray<JobSummary> jobs = before.Jobs;
            for (int i = 0; i < delta.Jobs.Length; i++)
            {
                JobSummary job = delta.Jobs[i];
                if (job == null || job.Job == null) return null;
                jobs = Put(jobs, job, IndexOfJob(jobs, job.Job.JobId));
            }
            ImmutableArray<CleanupDuty> cleanup = before.Cleanup;
            for (int i = 0; i < delta.Cleanup.Length; i++)
            {
                CleanupDuty duty = delta.Cleanup[i];
                if (duty == null) return null;
                cleanup = Put(cleanup, duty, IndexOfDuty(cleanup, duty.DutyId));
            }
            return new InventoryRecord(before.Binding, revision, producers, items, qualifications, gaps, before.Samples + delta.Samples, jobs,
                delta.Handoff ?? before.Handoff, delta.Seal ?? before.Seal, cleanup, series);
        }

        // [Constraint] the record before any revision: every section present and empty.
        internal static InventoryRecord Empty(ExecutionBinding binding)
        {
            return new InventoryRecord(binding, 0, ImmutableArray<ProducerSummary>.Empty, ImmutableArray<ItemSummary>.Empty, ImmutableArray<ItemQualification>.Empty,
                ImmutableArray<EvidenceGap>.Empty, 0, ImmutableArray<JobSummary>.Empty, null, null, ImmutableArray<CleanupDuty>.Empty);
        }

        // [Constraint] a copy with `value` at `index`, or appended when index is negative.
        private static ImmutableArray<T> Put<T>(ImmutableArray<T> values, T value, int index)
        {
            T[] copy = new T[index < 0 ? values.Length + 1 : values.Length];
            for (int i = 0; i < values.Length; i++) copy[i] = values[i];
            copy[index < 0 ? values.Length : index] = value;
            return ImmutableArray.Create(copy);
        }

        private static int IndexOfProducer(ImmutableArray<ProducerSummary> values, ProducerRef p)
        {
            for (int i = 0; i < values.Length; i++)
            {
                ProducerRef q = values[i].Producer;
                if (string.Equals(q.ExecutionId, p.ExecutionId, System.StringComparison.OrdinalIgnoreCase) && string.Equals(q.ProducerId, p.ProducerId) && q.Source == p.Source && q.Generation == p.Generation) return i;
            }
            return -1;
        }

        private static int IndexOfItem(ImmutableArray<ItemSummary> values, string id)
        {
            for (int i = 0; i < values.Length; i++) if (string.Equals(values[i].Item.ItemId, id)) return i;
            return -1;
        }

        private static int IndexOfQualification(ImmutableArray<ItemQualification> values, string id)
        {
            for (int i = 0; i < values.Length; i++) if (string.Equals(values[i].ItemId, id)) return i;
            return -1;
        }

        private static int IndexOfGap(ImmutableArray<EvidenceGap> values, string id)
        {
            for (int i = 0; i < values.Length; i++) if (string.Equals(values[i].GapId, id)) return i;
            return -1;
        }

        private static int IndexOfJob(ImmutableArray<JobSummary> values, string id)
        {
            for (int i = 0; i < values.Length; i++) if (string.Equals(values[i].Job.JobId, id)) return i;
            return -1;
        }

        private static int IndexOfDuty(ImmutableArray<CleanupDuty> values, string id)
        {
            for (int i = 0; i < values.Length; i++) if (string.Equals(values[i].DutyId, id)) return i;
            return -1;
        }
    }
}
