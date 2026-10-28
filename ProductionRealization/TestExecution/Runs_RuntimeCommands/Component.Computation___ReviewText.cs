// ◆ The offline review views' operator text: typed status, readiness, finality, the applied selection and the rows.
using System.Collections.Immutable;
using System.Globalization;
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
                    text += "job-attempts " + (job == null ? "none unavailable" : Job(job.Job) + " " + Attempts(job.Attempts)) + Line;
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
                    " cpu-permille " + Permille(sample.CpuPercent) +
                    " memory-in-use " + Measured(sample.MemoryInUseBytes) + " memory-available " + Measured(sample.MemoryAvailableBytes) + " free-disk " + Measured(sample.FreeDiskBytes) + Line;
                text += OwnProcesses(sample, fromIndex + i);
            }
            return text;
        }

        // [Constraint] the sample's recorded own-process resources (REQ-016) on their own prefixes, so a consumer of
        //   the "sample " rows neither sees nor double-counts them: one own-processes row stating the recorded array
        //   (missing when never set, else its count, so a recorded empty array is not collapsed with a missing one),
        //   then one own-process row per entry in recorded order, qualified by sample index and ordinal. A null entry,
        //   an unrecorded identity or scope is none, and a value that is not Observed prints its own disposition;
        //   nothing is substituted, measured, looked up, rated or inferred here. CPU is the whole-machine share in
        //   thousandths, the unit the machine row above states, and processor time is its own recorded ticks.
        private static string OwnProcesses(Mega.TestExecution.Observes_HostMachine.MachineSample sample, long index)
        {
            if (sample.Own.IsDefault) return "own-processes " + Number(index) + " missing" + Line;
            string text = "own-processes " + Number(index) + " count " + Number(sample.Own.Length) + Line;
            for (int i = 0; i < sample.Own.Length; i++)
            {
                Mega.TestExecution.Observes_HostMachine.OwnProcessSample own = sample.Own[i];
                text += "own-process " + Number(index) + " " + Number(i) + " " +
                    (own == null ? "none" : "identity " + OwnIdentity(own.Process) +
                        " cpu-permille " + Permille(own.CpuPercentOfMachine) + " processor-time-ticks " + Ticks(own.ProcessorTime) +
                        " private-bytes " + Measured(own.PrivateBytes) + " io-read-bytes " + Measured(own.IoReadBytes) +
                        " io-write-bytes " + Measured(own.IoWriteBytes)) + Line;
            }
            return text;
        }

        // [Constraint] the participant spelling this unit already uses (LifecycleFactText): the start instant as its
        //   own ticks and offset ticks, never converted.
        private static string OwnIdentity(Mega.TestExecution.Controls_OwnedProcesses.ProcessRef process)
        {
            if (process == null) return "none";
            return "( pid " + Number(process.Pid) + " start-ticks " + Number(process.StartTime.Ticks) +
                " start-offset-ticks " + Number(process.StartTime.Offset.Ticks) +
                " scope " + (process.Scope == null ? "none" : FactValueText.Quote(process.Scope.ScopeId)) +
                " scope-kind " + (process.Scope == null ? "none" : "" + process.Scope.Kind) + " )";
        }

        private static string Permille(Mega.SharedPrimitives.Derives_ObservationTiming.Measured<double> value)
        {
            return value.Disposition == Mega.SharedPrimitives.Derives_ObservationTiming.Disposition.Observed ? Number((long)(value.Value * 10)) : "" + value.Disposition;
        }

        private static string Ticks(Mega.SharedPrimitives.Derives_ObservationTiming.Measured<System.TimeSpan> value)
        {
            return value.Disposition == Mega.SharedPrimitives.Derives_ObservationTiming.Disposition.Observed ? Number(value.Value.Ticks) : "" + value.Disposition;
        }

        internal static string Evidence(ReviewEvidenceAnswer answer)
        {
            if (answer == null) return "evidence: no answer" + Line;
            return "evidence: " + answer.Status + (answer.Unavailable == RetainedDataUnavailableReason.None ? "" : " (" + answer.Unavailable + ")") + Line +
                "returned bytes: " + Number(answer.Bytes.IsDefault ? 0 : answer.Bytes.Length) + ", sha256 " + Text(answer.Sha256) + Line;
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

        // [Constraint] A command line keeps its display prefix and ends with CommandFactText's exact fields
        //   (REQ-022, REQ-038); a lifecycle line ends with LifecycleFactText's (REQ-040). A prefix writes its identity
        //   raw, so only the appended admission or identity token is exact: a reader anchors on " execution " or
        //   " identity ".
        private static string Timeline(TimelineEntry entry)
        {
            if (entry == null) return "none";
            if (entry.Command != null)
            {
                CommandReference reference = entry.Command.Admission == null ? null : entry.Command.Admission.Reference;
                return "command " + (reference == null ? "none" : Number(reference.Sequence) + " " + Text(reference.AdmissionId)) + " stage " + entry.Command.Stage + " continuation " + entry.Command.Continuation + " revision " + Number(entry.Command.Revision) + CommandFactText.Format(entry.Command);
            }
            if (entry.Lifecycle != null)
                return "lifecycle " + Text(entry.Lifecycle.Identity) + " " + entry.Lifecycle.Kind + " revision " + Number(entry.Lifecycle.Revision) + " observed " + ObservationTimeText.Format(entry.Lifecycle.Observed) + LifecycleFactText.Format(entry.Lifecycle);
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

        // [Constraint] a distinct bounded diagnostic line, never part of the "job " grammar: the same qualified job
        //   identity its "job " line carries, then counts, the latest attempt and the last found-unclosed one, so the
        //   line is read on its own and no consumer infers the job from an adjacent line. A job the reading did not
        //   name, and a null row, print none and never a made-up identity. "unavailable" is the whole summary not
        //   being available, which is not zero attempts; an absent attempt or instant prints none.
        private static string Attempts(AttemptSummary attempts)
        {
            if (attempts == null) return "unavailable";
            return "opened " + Number(attempts.AttemptsOpened) + " found-open-count " + Number(attempts.FoundUnclosedCount) +
                " deferrals-before-first " + Number(attempts.DeferralsBeforeFirstAttempt) +
                " latest " + Attempt(attempts.Latest) + " last-found-open " + Attempt(attempts.LastFoundUnclosed);
        }

        // [Constraint] FoundOpen is printed as the instant a later opener found this attempt still open; it is never
        //   an exit, a stop time or a cause, and it is unavailable except for a found-open attempt.
        private static string Attempt(AttemptFact attempt)
        {
            if (attempt == null) return "none";
            return "number " + Number(attempt.Number) + " id " + Text(attempt.AttemptId) + " pid " + Number(attempt.ProcessId) +
                " birth " + ObservationTimeText.Instant(attempt.ProcessStart) + " " + attempt.State +
                " opened " + ObservationTimeText.Format(attempt.Opened) + " found-open " + ObservationTimeText.Format(attempt.FoundAt);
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
