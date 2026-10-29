// ◆ Pure typed text fragments for the offline views; Entry coordinates reads and the output owner stages bytes.
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    // [Constraint] Preserve the existing text grammar, order and none/empty distinctions. Fragments are pure data
    //   formatting with no I/O, source reads, callbacks or retained global state. Scalar text is yielded without
    //   concatenating it into a row/document. The consumer owns finite encoding buffers and the complete stage.
    internal static class ReviewText
    {
        private const string Line = "\r\n";
        internal static IEnumerable<string> LocateStart(LocateAnswer answer)
        {
            if (answer == null) { yield return "locate: no answer" + Line; yield break; }
            yield return "locate: " + answer.Status + Line + "traversal complete: " + Flag(answer.TraversalComplete) + Line;
            yield return "items: " + Number(answer.Items.IsDefault ? 0 : answer.Items.Length) + Line;
        }
        internal static IEnumerable<string> Located(LocatedExecution located)
        {
            CatalogItem item = located == null ? null : located.Item;
            yield return "execution ";
            if (item == null || item.Binding == null) yield return "none";
            else { yield return item.Binding.ExecutionId; yield return " "; yield return item.Binding.ActivationId; }
            yield return Line + "  references: ";
            foreach (string part in References(item == null ? null : item.ExternalReferences)) yield return part;
            yield return Line;
            foreach (string part in Readiness(located == null ? null : located.Readiness)) yield return part;
        }
        internal static IEnumerable<string> LocateEnd(LocateAnswer answer)
        {
            if (answer == null) yield break;
            CatalogContinuation next = answer.Continuation;
            if (next == null) yield return "continuation: none" + Line;
            else
            {
                yield return "continuation: --after-key "; yield return Text(next.AfterKey);
                yield return " --from-start " + Flag(next.FromStart) + " --clean-so-far " + Flag(next.CleanSoFar) + Line;
            }
        }
        internal static IEnumerable<string> OverviewStart(ReviewAnswer answer)
        {
            if (answer == null) { yield return "overview: no answer" + Line; yield break; }
            yield return "overview: " + answer.Status + Line + "final: " + Flag(answer.Final) + Line;
            foreach (string part in Readiness(answer.Readiness)) yield return part;
        }
        internal static IEnumerable<string> OverviewSpine(ReviewAnswer answer)
        {
            ReviewOverview overview = answer == null ? null : answer.Overview;
            if (overview == null) yield break;
            ExecutionSpine spine = overview.Spine; yield return "spine: ";
            if (spine == null) yield return "none";
            else
            {
                yield return "execution "; yield return Text(spine.ExecutionId); yield return ", references ";
                foreach (string part in References(spine.ExternalReferences)) yield return part;
                yield return ", terminal "; foreach (string part in Terminal(spine.Terminal)) yield return part;
                yield return ", completeness " + spine.Completeness + ", policy " + (spine.Policy == null ? "none" : spine.Policy.Kind.ToString());
            }
            yield return Line;
            if (spine != null) { yield return "series: "; foreach (string part in Series(spine.Series)) yield return part; yield return Line; }
        }
        internal static IEnumerable<string> Coverage(ReviewCoveragePage page)
        {
            foreach (string value in page.CoverageLimits) { yield return "coverage limit: "; yield return Text(value); yield return Line; }
        }
        internal static IEnumerable<string> OverviewEnd(ReviewAnswer answer)
        {
            if (answer == null) yield break;
            ReviewOverview overview = answer.Overview;
            if (overview != null)
            {
                yield return "counts: "; foreach (string part in Counts(overview.Counts)) yield return part;
                yield return Line + "source manifest digest: "; yield return Text(overview.SourceManifestDigest);
                yield return Line + "foundation digest: "; yield return Text(overview.FoundationDigest); yield return Line;
            }
            LiveSummary live = answer.Live;
            if (live != null)
            {
                yield return "live summary (not final): execution "; yield return Text(live.ExecutionId); yield return ", terminal ";
                foreach (string part in Terminal(live.Terminal)) yield return part;
                yield return ", completeness " + live.Completeness + ", counts "; foreach (string part in Counts(live.Counts)) yield return part;
                yield return Line;
            }
        }
        internal static IEnumerable<string> RowsStart(ReviewSlice slice)
        {
            if (slice == null) { yield return "rows: no answer" + Line; yield break; }
            yield return "rows: " + slice.Status + Line + "final: " + Flag(slice.Final) + Line + "applied: ";
            foreach (string part in Filter(slice.Applied)) yield return part;
            yield return Line + "unknown excluded: " + Number(slice.UnknownExcluded) + Line;
            if (!slice.Timeline.IsDefault)
                foreach (TimelineEntry row in slice.Timeline)
                { yield return "timeline "; foreach (string part in Timeline(row)) yield return part; yield return Line; }
        }
        internal static IEnumerable<string> IndexStart(IndexEntry entry)
        {
            yield return "index ";
            if (entry == null) { yield return "none"; yield break; }
            foreach (string part in Reference(entry.Item)) yield return part;
            yield return " producer "; yield return entry.Producer == null ? "none" : Text(entry.Producer.ProducerId);
            yield return " payload " + entry.Payload + " review-copy " + Flag(entry.ReviewCopy);
            if (entry.Occurrence != null) { yield return " captured "; foreach (string part in Time(entry.Occurrence.Captured)) yield return part; }
        }
        internal static IEnumerable<string> ItemUses(ReviewItemUsesPage page)
        {
            foreach (ItemUse use in page.ItemUses)
            {
                yield return " use ";
                if (use == null) yield return "none";
                else { yield return use.Role + " window "; yield return Text(use.WindowId); }
            }
        }
        internal static IEnumerable<string> RowsEnd(ReviewSlice slice)
        {
            if (slice == null) yield break;
            if (!slice.Jobs.IsDefault)
                foreach (SealedJob job in slice.Jobs)
                {
                    yield return "job ";
                    if (job == null) yield return "none";
                    else
                    {
                        foreach (string part in Job(job.Job)) yield return part;
                        yield return " " + job.TriggerClass + " " + job.Disposition + " output ";
                        foreach (string part in Reference(job.VerifiedOutput)) yield return part;
                    }
                    yield return Line + "job-attempts ";
                    if (job == null) yield return "none unavailable";
                    else { foreach (string part in Job(job.Job)) yield return part; yield return " "; foreach (string part in Attempts(job.Attempts)) yield return part; }
                    yield return Line;
                }
            if (!slice.Triggers.IsDefault)
                foreach (TriggerFact trigger in slice.Triggers)
                {
                    yield return "trigger ";
                    if (trigger == null) yield return "none";
                    else
                    {
                        yield return Text(trigger.TriggerId); yield return " " + trigger.TriggerClass + " terminal " + Flag(trigger.Terminal) + " footage gap ";
                        yield return Text(trigger.FootageGapId); yield return " coverage gap "; yield return Text(trigger.CoverageGapId);
                        yield return " observed "; foreach (string part in Time(trigger.Observed)) yield return part;
                    }
                    yield return Line;
                }
            if (!slice.Gaps.IsDefault)
                foreach (EvidenceGap gap in slice.Gaps)
                {
                    yield return "gap ";
                    if (gap == null) yield return "none";
                    else
                    {
                        yield return Text(gap.GapId); yield return " " + gap.Kind + " " + gap.Requirement + " stage "; yield return Text(gap.Stage);
                        yield return " from "; foreach (string part in Time(gap.From)) yield return part;
                        yield return " to "; foreach (string part in Time(gap.To)) yield return part;
                    }
                    yield return Line;
                }
            yield return "continuation: ";
            if (string.IsNullOrEmpty(slice.Continuation)) yield return "none";
            else { yield return "--after "; yield return slice.Continuation; }
            yield return Line;
        }
        internal static IEnumerable<string> SeriesPage(SeriesAnswer answer, long fromIndex)
        {
            if (answer == null) { yield return "series: no answer" + Line; yield break; }
            yield return "series: " + answer.Status + (answer.Unavailable == RetainedDataUnavailableReason.None ? "" : " (" + answer.Unavailable + ")") + Line;
            int count = answer.Samples.IsDefault ? 0 : answer.Samples.Length;
            yield return "total: " + Number(answer.Total) + ", exhausted: " + Flag(answer.Exhausted) + ", returned: " + Number(count) + Line;
            for (int i = 0; i < count; i++)
            {
                Mega.TestExecution.Observes_HostMachine.MachineSample sample = answer.Samples[i];
                if (sample == null) { yield return "sample " + Number(fromIndex + i) + " none" + Line; continue; }
                yield return "sample " + Number(fromIndex + i) + " observed "; foreach (string part in Time(sample.Observed)) yield return part;
                yield return " cpu-permille " + Permille(sample.CpuPercent) + " memory-in-use " + Measured(sample.MemoryInUseBytes) +
                    " memory-available " + Measured(sample.MemoryAvailableBytes) + " free-disk " + Measured(sample.FreeDiskBytes) + Line;
                foreach (string part in OwnProcesses(sample, fromIndex + i)) yield return part;
            }
        }
        // [Constraint] Preserve separate own-processes/own-process rows, ordinals, identity and raw dispositions.
        private static IEnumerable<string> OwnProcesses(Mega.TestExecution.Observes_HostMachine.MachineSample sample, long index)
        {
            if (sample.Own.IsDefault) { yield return "own-processes " + Number(index) + " missing" + Line; yield break; }
            yield return "own-processes " + Number(index) + " count " + Number(sample.Own.Length) + Line;
            for (int i = 0; i < sample.Own.Length; i++)
            {
                var own = sample.Own[i]; yield return "own-process " + Number(index) + " " + Number(i) + " ";
                if (own == null) yield return "none";
                else
                {
                    yield return "identity "; foreach (string part in OwnIdentity(own.Process)) yield return part;
                    yield return " cpu-permille " + Permille(own.CpuPercentOfMachine) + " processor-time-ticks " + Ticks(own.ProcessorTime) +
                        " private-bytes " + Measured(own.PrivateBytes) + " io-read-bytes " + Measured(own.IoReadBytes) + " io-write-bytes " + Measured(own.IoWriteBytes);
                }
                yield return Line;
            }
        }
        private static IEnumerable<string> OwnIdentity(Mega.TestExecution.Controls_OwnedProcesses.ProcessRef process)
        {
            if (process == null) { yield return "none"; yield break; }
            yield return "( pid " + Number(process.Pid) + " start-ticks " + Number(process.StartTime.Ticks) +
                " start-offset-ticks " + Number(process.StartTime.Offset.Ticks) + " scope ";
            if (process.Scope == null) yield return "none";
            else foreach (string part in FactValueText.QuoteParts(process.Scope.ScopeId)) yield return part;
            yield return " scope-kind " + (process.Scope == null ? "none" : process.Scope.Kind.ToString()) + " )";
        }
        internal static IEnumerable<string> Evidence(ReviewEvidenceAnswer answer)
        {
            if (answer == null) { yield return "evidence: no answer" + Line; yield break; }
            yield return "evidence: " + answer.Status + (answer.Unavailable == RetainedDataUnavailableReason.None ? "" : " (" + answer.Unavailable + ")") + Line;
            yield return "returned bytes: " + Number(answer.Bytes.IsDefault ? 0 : answer.Bytes.Length) + ", sha256 "; yield return Text(answer.Sha256); yield return Line;
        }
        private static IEnumerable<string> Readiness(Readiness readiness)
        {
            if (readiness == null) { yield return "  readiness: none" + Line; yield break; }
            yield return "  readiness: " + readiness.Kind;
            if (!readiness.Pending.IsDefault) foreach (PendingWorkReason pending in readiness.Pending) yield return " pending " + pending;
            if (!readiness.PendingJobs.IsDefault)
                foreach (PendingJob pending in readiness.PendingJobs)
                {
                    yield return " job ";
                    if (pending == null) yield return "none";
                    else { foreach (string part in Job(pending.Job)) yield return part; yield return " " + pending.Reason; }
                }
            if (readiness.Failure != null) yield return " failure " + readiness.Failure.Reason;
            if (readiness.Unavailable != ReadinessUnavailable.None)
            { yield return " unavailable " + readiness.Unavailable + " "; yield return Text(readiness.UnavailableWhat); }
            yield return Line;
        }
        private static IEnumerable<string> Filter(ReviewFilter filter)
        {
            if (filter == null) { yield return "none"; yield break; }
            yield return "--from-sequence " + Number(filter.FromSequence) + " --to-sequence " + Number(filter.ToSequence);
            if (!filter.Roles.IsDefault) foreach (ItemRole role in filter.Roles) yield return " --role " + role;
            foreach (string part in List(" --producer ", filter.ProducerIds)) yield return part;
            if (!filter.Availability.IsDefault) foreach (SealedPayload availability in filter.Availability) yield return " --availability " + availability;
            foreach (string part in List(" --window ", filter.WindowIds)) yield return part;
            foreach (string part in List(" --trigger ", filter.TriggerIds)) yield return part;
            foreach (string part in List(" --session ", filter.SessionIds)) yield return part;
            if (filter.GapsOnly) yield return " --gaps-only";
            if (filter.CapturedFrom != null) { yield return " --captured-from "; foreach (string part in Time(filter.CapturedFrom)) yield return part; }
            if (filter.CapturedTo != null) { yield return " --captured-to "; foreach (string part in Time(filter.CapturedTo)) yield return part; }
        }
        private static IEnumerable<string> List(string flag, ImmutableArray<string> values)
        { if (!values.IsDefault) foreach (string value in values) { yield return flag; yield return Text(value); } }
        // [Constraint] Keep the raw timeline prefix and the owning fact formatter's exact suffix and anchor.
        private static IEnumerable<string> Timeline(TimelineEntry entry)
        {
            if (entry == null) { yield return "none"; yield break; }
            if (entry.Command != null)
            {
                CommandReference reference = entry.Command.Admission == null ? null : entry.Command.Admission.Reference;
                yield return "command ";
                if (reference == null) yield return "none";
                else { yield return Number(reference.Sequence); yield return " "; yield return Text(reference.AdmissionId); }
                yield return " stage " + entry.Command.Stage + " continuation " + entry.Command.Continuation + " revision " + Number(entry.Command.Revision);
                foreach (string part in CommandFactText.Parts(entry.Command)) yield return part;
            }
            else if (entry.Lifecycle != null)
            {
                yield return "lifecycle "; yield return Text(entry.Lifecycle.Identity);
                yield return " " + entry.Lifecycle.Kind + " revision " + Number(entry.Lifecycle.Revision) + " observed ";
                foreach (string part in Time(entry.Lifecycle.Observed)) yield return part;
                foreach (string part in LifecycleFactText.Parts(entry.Lifecycle)) yield return part;
            }
            else yield return entry.Kind + " none";
        }
        private static IEnumerable<string> Reference(EvidenceReference item)
        {
            if (item == null) { yield return "none"; yield break; }
            yield return "--item-id "; yield return Text(item.ItemId); yield return " --inventory-revision " + Number(item.InventoryRevision) + " --generation ";
            yield return Text(item.Generation); yield return " --length " + Number(item.Length) + " --sha256 "; yield return Text(item.Sha256);
        }
        private static IEnumerable<string> Job(JobRef job)
        {
            if (job == null) { yield return "none"; yield break; }
            yield return Text(job.ExecutionId); yield return "/"; yield return Text(job.JobId); yield return " trigger "; yield return Text(job.TriggerId);
        }
        // [Constraint] FoundUnclosed remains a durable attempt observation, never a process exit/stop/cause.
        private static IEnumerable<string> Attempts(AttemptSummary attempts)
        {
            if (attempts == null) { yield return "unavailable"; yield break; }
            yield return "opened " + Number(attempts.AttemptsOpened) + " found-open-count " + Number(attempts.FoundUnclosedCount) +
                " deferrals-before-first " + Number(attempts.DeferralsBeforeFirstAttempt) + " latest ";
            foreach (string part in Attempt(attempts.Latest)) yield return part;
            yield return " last-found-open "; foreach (string part in Attempt(attempts.LastFoundUnclosed)) yield return part;
        }
        private static IEnumerable<string> Attempt(AttemptFact attempt)
        {
            if (attempt == null) { yield return "none"; yield break; }
            yield return "number " + Number(attempt.Number) + " id "; yield return Text(attempt.AttemptId);
            yield return " pid " + Number(attempt.ProcessId) + " birth " + ObservationTimeText.Instant(attempt.ProcessStart) + " " + attempt.State + " opened ";
            foreach (string part in Time(attempt.Opened)) yield return part;
            yield return " found-open "; foreach (string part in Time(attempt.FoundAt)) yield return part;
        }
        private static IEnumerable<string> Series(SampleSeriesReference series)
        {
            if (series == null) { yield return "none"; yield break; }
            yield return "--series-count " + Number(series.Count) + " --series-sha256 "; yield return Text(series.Sha256);
            yield return " --series-revision " + Number(series.Revision);
        }
        private static IEnumerable<string> Counts(ReviewCounts counts)
        {
            if (counts == null) { yield return "none"; yield break; }
            yield return "timeline " + Number(counts.Timeline) + ", index " + Number(counts.Index) + ", jobs " + Number(counts.Jobs) +
                ", triggers " + Number(counts.Triggers) + ", gaps " + Number(counts.Gaps);
        }
        private static IEnumerable<string> Terminal(TerminalSnapshot terminal)
        { if (terminal == null) yield return "none"; else { yield return Text(terminal.Identity); yield return " " + terminal.Outcome; } }
        private static IEnumerable<string> References(ExternalReferences references)
        {
            if (references == null) { yield return "none"; yield break; }
            yield return "run "; yield return Text(references.Run); yield return ", test "; yield return Text(references.Test);
            yield return ", attempt "; yield return Text(references.Attempt);
        }
        private static IEnumerable<string> Time(ObservationTime time)
        {
            if (time == null) { yield return "none"; yield break; }
            yield return time.ClockDomain; yield return ObservationTimeText.Format(time, string.Empty);
        }
        private static string Permille(Measured<double> value)
        { return value.Disposition == Disposition.Observed ? Number((long)(value.Value * 10)) : value.Disposition.ToString(); }
        private static string Ticks(Measured<System.TimeSpan> value)
        { return value.Disposition == Disposition.Observed ? Number(value.Value.Ticks) : value.Disposition.ToString(); }
        private static string Measured(Measured<long> value)
        { return value.Disposition == Disposition.Observed ? Number(value.Value) : value.Disposition.ToString(); }
        private static string Text(string value) { return string.IsNullOrEmpty(value) ? "none" : value; }
        private static string Flag(bool value) { return value ? "true" : "false"; }
        private static string Number(long value) { return value.ToString(CultureInfo.InvariantCulture); }
        private static string Number(long? value) { return value.HasValue ? Number(value.Value) : "unknown"; }
    }
}