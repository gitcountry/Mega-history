// ◆ The offline review views' operator text: typed status, readiness, finality, the applied selection and the rows.
using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    // [Constraint] Every view states its typed status first; a missing answer or field is written as "none", never as
    //   an empty success. Identities a later view needs (bindings, continuations, evidence references, series pins)
    //   are written in full, in the same spelling the review grammar accepts.
    internal static class ReviewText
    {
        private const string Line = "\r\n";

        internal static string Locate(LocateAnswer answer)
        {
            if (answer == null) return "locate: no answer" + Line;
            string text = "locate: " + answer.Status + Line + "traversal complete: " + Flag(answer.TraversalComplete) + Line;
            int count = answer.Items.IsDefault ? 0 : answer.Items.Length;
            text += "items: " + Number(count) + Line;
            for (int i = 0; i < count; i++)
            {
                LocatedExecution located = answer.Items[i];
                CatalogItem item = located == null ? null : located.Item;
                text += "execution " + (item == null || item.Binding == null ? "none" : item.Binding.ExecutionId + " " + item.Binding.ActivationId) + Line;
                text += "  references: " + References(item == null ? null : item.ExternalReferences) + Line;
                text += Readiness(located == null ? null : located.Readiness);
            }
            CatalogContinuation next = answer.Continuation;
            text += next == null ? "continuation: none" + Line : "continuation: --after-key " + Text(next.AfterKey) + " --from-start " + Flag(next.FromStart) + " --clean-so-far " + Flag(next.CleanSoFar) + Line;
            return text;
        }

        internal static string Overview(ReviewAnswer answer)
        {
            if (answer == null) return "overview: no answer" + Line;
            string text = "overview: " + answer.Status + Line + "final: " + Flag(answer.Final) + Line + Readiness(answer.Readiness);
            ReviewOverview overview = answer.Overview;
            if (overview != null)
            {
                ExecutionSpine spine = overview.Spine;
                text += "spine: " + (spine == null ? "none" : "execution " + Text(spine.ExecutionId) + ", references " + References(spine.ExternalReferences) +
                    ", terminal " + Terminal(spine.Terminal) + ", completeness " + spine.Completeness + ", policy " + (spine.Policy == null ? "none" : "" + spine.Policy.Kind)) + Line;
                if (spine != null) text += "series: " + Series(spine.Series) + Line;
                if (spine != null && !spine.CoverageLimits.IsDefault)
                    for (int i = 0; i < spine.CoverageLimits.Length; i++) text += "coverage limit: " + Text(spine.CoverageLimits[i]) + Line;
                text += "counts: " + Counts(overview.Counts) + Line + "source manifest digest: " + Text(overview.SourceManifestDigest) + Line + "foundation digest: " + Text(overview.FoundationDigest) + Line;
            }
            LiveSummary live = answer.Live;
            if (live != null)
                text += "live summary (not final): execution " + Text(live.ExecutionId) + ", terminal " + Terminal(live.Terminal) + ", completeness " + live.Completeness + ", counts " + Counts(live.Counts) + Line;
            return text;
        }

        internal static string Slice(ReviewSlice slice)
        {
            if (slice == null) return "rows: no answer" + Line;
            string text = "rows: " + slice.Status + Line + "final: " + Flag(slice.Final) + Line + "applied: " + Filter(slice.Applied) + Line;
            text += "unknown excluded: " + Number(slice.UnknownExcluded) + Line;
            if (!slice.Timeline.IsDefault)
                for (int i = 0; i < slice.Timeline.Length; i++) text += "timeline " + Timeline(slice.Timeline[i]) + Line;
            if (!slice.Index.IsDefault)
                for (int i = 0; i < slice.Index.Length; i++) text += "index " + Index(slice.Index[i]) + Line;
            if (!slice.Jobs.IsDefault)
                for (int i = 0; i < slice.Jobs.Length; i++)
                {
                    SealedJob job = slice.Jobs[i];
                    text += "job " + (job == null ? "none" : Job(job.Job) + " " + job.TriggerClass + " " + job.Disposition + " output " + Reference(job.VerifiedOutput)) + Line;
                }
            if (!slice.Triggers.IsDefault)
                for (int i = 0; i < slice.Triggers.Length; i++)
                {
                    TriggerFact trigger = slice.Triggers[i];
                    text += "trigger " + (trigger == null ? "none" : Text(trigger.TriggerId) + " " + trigger.TriggerClass + " terminal " + Flag(trigger.Terminal) +
                        " footage gap " + Text(trigger.FootageGapId) + " coverage gap " + Text(trigger.CoverageGapId) + " observed " + ObservationTimeText.Format(trigger.Observed)) + Line;
                }
            if (!slice.Gaps.IsDefault)
                for (int i = 0; i < slice.Gaps.Length; i++)
                {
                    EvidenceGap gap = slice.Gaps[i];
                    text += "gap " + (gap == null ? "none" : Text(gap.GapId) + " " + gap.Kind + " " + gap.Requirement + " stage " + Text(gap.Stage) +
                        " from " + ObservationTimeText.Format(gap.From) + " to " + ObservationTimeText.Format(gap.To)) + Line;
                }
            return text + "continuation: " + (string.IsNullOrEmpty(slice.Continuation) ? "none" : "--after " + slice.Continuation) + Line;
        }

        internal static string SeriesPage(SeriesAnswer answer, long fromIndex)
        {
            if (answer == null) return "series: no answer" + Line;
            string text = "series: " + answer.Status + (answer.Unavailable == RetainedDataUnavailableReason.None ? "" : " (" + answer.Unavailable + ")") + Line;
            int count = answer.Samples.IsDefault ? 0 : answer.Samples.Length;
            text += "total: " + Number(answer.Total) + ", exhausted: " + Flag(answer.Exhausted) + ", returned: " + Number(count) + Line;
            for (int i = 0; i < count; i++)
            {
                Mega.TestExecution.Observes_HostMachine.MachineSample sample = answer.Samples[i];
                if (sample == null) { text += "sample " + Number(fromIndex + i) + " none" + Line; continue; }
                text += "sample " + Number(fromIndex + i) + " observed " + ObservationTimeText.Format(sample.Observed) +
                    " cpu-permille " + (sample.CpuPercent.Disposition == Mega.SharedPrimitives.Derives_ObservationTiming.Disposition.Observed ? Number((long)(sample.CpuPercent.Value * 10)) : "" + sample.CpuPercent.Disposition) +
                    " memory-in-use " + Measured(sample.MemoryInUseBytes) + " memory-available " + Measured(sample.MemoryAvailableBytes) + " free-disk " + Measured(sample.FreeDiskBytes) + Line;
            }
            return text;
        }

        internal static string Evidence(ReviewEvidenceAnswer answer)
        {
            if (answer == null) return "evidence: no answer" + Line;
            return "evidence: " + answer.Status + (answer.Unavailable == RetainedDataUnavailableReason.None ? "" : " (" + answer.Unavailable + ")") + Line +
                "returned bytes: " + Number(answer.Bytes.IsDefault ? 0 : answer.Bytes.Length) + ", sha256 " + Text(answer.Sha256) + Line;
        }

        // [Constraint] Lowercase hex SHA-256 of exactly these bytes; null for a missing (default) array.
        internal static string Sha256(ImmutableArray<byte> bytes)
        {
            if (bytes.IsDefault) return null;
            var copy = new byte[bytes.Length];
            for (int i = 0; i < copy.Length; i++) copy[i] = bytes[i];
            byte[] digest;
            using (var sha = new SHA256Managed()) digest = sha.ComputeHash(copy);
            var hex = new char[digest.Length * 2];
            for (int i = 0; i < digest.Length; i++)
            {
                hex[i * 2] = Hex(digest[i] >> 4);
                hex[i * 2 + 1] = Hex(digest[i] & 15);
            }
            return new string(hex);
        }

        private static char Hex(int nibble)
        {
            return (char)(nibble < 10 ? '0' + nibble : 'a' + nibble - 10);
        }

        private static string Readiness(Readiness readiness)
        {
            if (readiness == null) return "  readiness: none" + Line;
            string text = "  readiness: " + readiness.Kind;
            if (!readiness.Pending.IsDefault) for (int i = 0; i < readiness.Pending.Length; i++) text += " pending " + readiness.Pending[i];
            if (!readiness.PendingJobs.IsDefault)
                for (int i = 0; i < readiness.PendingJobs.Length; i++)
                    text += " job " + (readiness.PendingJobs[i] == null ? "none" : Job(readiness.PendingJobs[i].Job) + " " + readiness.PendingJobs[i].Reason);
            if (readiness.Failure != null) text += " failure " + readiness.Failure.Reason;
            if (readiness.Unavailable != ReadinessUnavailable.None) text += " unavailable " + readiness.Unavailable + " " + Text(readiness.UnavailableWhat);
            return text + Line;
        }

        private static string Filter(ReviewFilter filter)
        {
            if (filter == null) return "none";
            string text = "--from-sequence " + Number(filter.FromSequence) + " --to-sequence " + Number(filter.ToSequence);
            if (!filter.Roles.IsDefault) for (int i = 0; i < filter.Roles.Length; i++) text += " --role " + filter.Roles[i];
            text += List(" --producer ", filter.ProducerIds);
            if (!filter.Availability.IsDefault) for (int i = 0; i < filter.Availability.Length; i++) text += " --availability " + filter.Availability[i];
            text += List(" --window ", filter.WindowIds) + List(" --trigger ", filter.TriggerIds) + List(" --session ", filter.SessionIds);
            if (filter.GapsOnly) text += " --gaps-only";
            if (filter.CapturedFrom != null) text += " --captured-from " + ObservationTimeText.Format(filter.CapturedFrom);
            if (filter.CapturedTo != null) text += " --captured-to " + ObservationTimeText.Format(filter.CapturedTo);
            return text;
        }

        private static string List(string flag, ImmutableArray<string> values)
        {
            string text = "";
            if (!values.IsDefault) for (int i = 0; i < values.Length; i++) text += flag + Text(values[i]);
            return text;
        }

        private static string Timeline(TimelineEntry entry)
        {
            if (entry == null) return "none";
            if (entry.Command != null)
            {
                CommandReference reference = entry.Command.Admission == null ? null : entry.Command.Admission.Reference;
                return "command " + (reference == null ? "none" : Number(reference.Sequence) + " " + Text(reference.AdmissionId)) + " stage " + entry.Command.Stage + " continuation " + entry.Command.Continuation + " revision " + Number(entry.Command.Revision);
            }
            if (entry.Lifecycle != null)
                return "lifecycle " + Text(entry.Lifecycle.Identity) + " " + entry.Lifecycle.Kind + " revision " + Number(entry.Lifecycle.Revision) + " observed " + ObservationTimeText.Format(entry.Lifecycle.Observed);
            return entry.Kind + " none";
        }

        private static string Index(IndexEntry entry)
        {
            if (entry == null) return "none";
            string text = Reference(entry.Item) + " producer " + (entry.Producer == null ? "none" : Text(entry.Producer.ProducerId)) + " payload " + entry.Payload + " review-copy " + Flag(entry.ReviewCopy);
            if (entry.Occurrence != null) text += " captured " + ObservationTimeText.Format(entry.Occurrence.Captured);
            if (!entry.Uses.IsDefault)
                for (int i = 0; i < entry.Uses.Length; i++) text += " use " + (entry.Uses[i] == null ? "none" : entry.Uses[i].Role + " window " + Text(entry.Uses[i].WindowId));
            return text;
        }

        // [Constraint] An EvidenceReference in the evidence view's own flag spelling.
        private static string Reference(EvidenceReference item)
        {
            if (item == null) return "none";
            return "--item-id " + Text(item.ItemId) + " --inventory-revision " + Number(item.InventoryRevision) + " --generation " + Text(item.Generation) +
                " --length " + Number(item.Length) + " --sha256 " + Text(item.Sha256);
        }

        private static string Job(JobRef job)
        {
            return job == null ? "none" : Text(job.ExecutionId) + "/" + Text(job.JobId) + " trigger " + Text(job.TriggerId);
        }

        private static string Series(SampleSeriesReference series)
        {
            return series == null ? "none" : "--series-count " + Number(series.Count) + " --series-sha256 " + Text(series.Sha256) + " --series-revision " + Number(series.Revision);
        }

        private static string Counts(ReviewCounts counts)
        {
            return counts == null ? "none" : "timeline " + Number(counts.Timeline) + ", index " + Number(counts.Index) + ", jobs " + Number(counts.Jobs) + ", triggers " + Number(counts.Triggers) + ", gaps " + Number(counts.Gaps);
        }

        private static string Terminal(TerminalSnapshot terminal)
        {
            return terminal == null ? "none" : Text(terminal.Identity) + " " + terminal.Outcome;
        }

        private static string References(ExternalReferences references)
        {
            return references == null ? "none" : "run " + Text(references.Run) + ", test " + Text(references.Test) + ", attempt " + Text(references.Attempt);
        }

        private static string Measured(Mega.SharedPrimitives.Derives_ObservationTiming.Measured<long> value)
        {
            return value.Disposition == Mega.SharedPrimitives.Derives_ObservationTiming.Disposition.Observed ? Number(value.Value) : "" + value.Disposition;
        }

        private static string Text(string value)
        {
            return string.IsNullOrEmpty(value) ? "none" : value;
        }

        private static string Flag(bool value)
        {
            return value ? "true" : "false";
        }

        private static string Number(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
