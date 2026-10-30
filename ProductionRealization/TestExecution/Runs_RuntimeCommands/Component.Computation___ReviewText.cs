// ◆ Pure typed text fragments for the offline views; Entry coordinates reads and the output owner stages bytes.
using System.IO;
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
    //   formatting with no I/O, source reads, callbacks or retained global state. Closed carriers cover one record/page without
    //   a whole-history collection. An allocation-free value pass admits child/carrier copies before allocation; the consumer owns the caller reservation, finite encoding buffers and stage.
    internal static class ReviewText
    {
        private const string Line = "\r\n";
        internal static ImmutableArray<string> LocateStart(LocateAnswer answer, long maxBytes)
        {
            TextAllocation allocation = MeasureLocateStart(answer);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (answer == null)
            {
                parts[at++] = "locate: no answer" + Line;
                return ImmutableArray.Create(parts);
            }

            parts[at++] = "locate: " + answer.Status + Line + "traversal complete: " + Flag(answer.TraversalComplete) + Line;
            parts[at++] = "items: " + Number(answer.Items.IsDefault ? 0 : answer.Items.Length) + Line;
            return ImmutableArray.Create(parts);
        }

        internal static TextAllocation MeasureLocateStart(LocateAnswer answer)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (answer == null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(19) + FactValueText.ArrayBytes(2)));
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((37 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(6)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + FactValueText.TextBytes(29) + FactValueText.ArrayBytes(3)));
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        internal static ImmutableArray<string> Located(LocatedExecution located, long maxBytes)
        {
            TextAllocation allocation = MeasureLocated(located);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            CatalogItem item = located == null ? null : located.Item;
            parts[at++] = "execution ";
            if (item == null || item.Binding == null)
                parts[at++] = "none";
            else
            {
                parts[at++] = item.Binding.ExecutionId;
                parts[at++] = " ";
                parts[at++] = item.Binding.ActivationId;
            }

            parts[at++] = Line + "  references: ";
            foreach (string part in References(item == null ? null : item.ExternalReferences, maxBytes))
                parts[at++] = part;
            parts[at++] = Line;
            foreach (string part in Readiness(located == null ? null : located.Readiness, maxBytes))
                parts[at++] = part;
            return ImmutableArray.Create(parts);
        }

        internal static TextAllocation MeasureLocated(LocatedExecution located)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            CatalogItem item = located == null ? null : located.Item;
            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            if (item == null || item.Binding == null)
            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }
            else
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(16) + FactValueText.ArrayBytes(2)));
            }

            {
                TextAllocation child = MeasureReferences(item == null ? null : item.ExternalReferences);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = MeasureReadiness(located == null ? null : located.Readiness);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        internal static ImmutableArray<string> LocateEnd(LocateAnswer answer, long maxBytes)
        {
            TextAllocation allocation = MeasureLocateEnd(answer);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (answer == null)
                return ImmutableArray.Create(parts);
            CatalogContinuation next = answer.Continuation;
            if (next == null)
                parts[at++] = "continuation: none" + Line;
            else
            {
                parts[at++] = "continuation: --after-key ";
                parts[at++] = Text(next.AfterKey);
                parts[at++] = " --from-start " + Flag(next.FromStart) + " --clean-so-far " + Flag(next.CleanSoFar) + Line;
            }

            return ImmutableArray.Create(parts);
        }

        internal static TextAllocation MeasureLocateEnd(LocateAnswer answer)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (answer == null)
                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            CatalogContinuation next = answer.Continuation;
            if (next == null)
            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + FactValueText.ArrayBytes(2)));
            }
            else
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(42) + FactValueText.ArrayBytes(5)));
                }
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        internal static ImmutableArray<string> OverviewStart(ReviewAnswer answer, long maxBytes)
        {
            TextAllocation allocation = MeasureOverviewStart(answer);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (answer == null)
            {
                parts[at++] = "overview: no answer" + Line;
                return ImmutableArray.Create(parts);
            }

            parts[at++] = "overview: " + answer.Status + Line + "final: " + Flag(answer.Final) + Line;
            foreach (string part in Readiness(answer.Readiness, maxBytes))
                parts[at++] = part;
            return ImmutableArray.Create(parts);
        }

        internal static TextAllocation MeasureOverviewStart(ReviewAnswer answer)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (answer == null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(21) + FactValueText.ArrayBytes(2)));
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((26 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(6)));
            }

            {
                TextAllocation child = MeasureReadiness(answer.Readiness);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        internal static ImmutableArray<string> OverviewSpine(ReviewAnswer answer, long maxBytes)
        {
            TextAllocation allocation = MeasureOverviewSpine(answer);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            ReviewOverview overview = answer == null ? null : answer.Overview;
            if (overview == null)
                return ImmutableArray.Create(parts);
            ExecutionSpine spine = overview.Spine;
            parts[at++] = "spine: ";
            if (spine == null)
                parts[at++] = "none";
            else
            {
                parts[at++] = "execution ";
                parts[at++] = Text(spine.ExecutionId);
                parts[at++] = ", references ";
                foreach (string part in References(spine.ExternalReferences, maxBytes))
                    parts[at++] = part;
                parts[at++] = ", terminal ";
                foreach (string part in Terminal(spine.Terminal, maxBytes))
                    parts[at++] = part;
                parts[at++] = ", completeness " + spine.Completeness + ", policy " + (spine.Policy == null ? "none" : ("" + spine.Policy.Kind));
            }

            parts[at++] = Line;
            if (spine != null)
            {
                parts[at++] = "series: ";
                foreach (string part in Series(spine.Series, maxBytes))
                    parts[at++] = part;
                parts[at++] = Line;
            }

            return ImmutableArray.Create(parts);
        }

        internal static TextAllocation MeasureOverviewSpine(ReviewAnswer answer)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            ReviewOverview overview = answer == null ? null : answer.Overview;
            if (overview == null)
                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            ExecutionSpine spine = overview.Spine;
            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            if (spine == null)
            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }
            else
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                {
                    TextAllocation child = MeasureReferences(spine.ExternalReferences);
                    fragmentCount = checked(fragmentCount + child.Count);
                    allocationBytes = checked(allocationBytes + child.Bytes);
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                {
                    TextAllocation child = MeasureTerminal(spine.Terminal);
                    fragmentCount = checked(fragmentCount + child.Count);
                    allocationBytes = checked(allocationBytes + child.Bytes);
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + (spine.Policy == null ? 0 : (40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters))) + FactValueText.TextBytes((24 + FactValueText.MaximumEnumCharacters + (spine.Policy == null ? 4 : FactValueText.MaximumEnumCharacters))) + FactValueText.ArrayBytes(4)));
                }
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            if (spine != null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                {
                    TextAllocation child = MeasureSeries(spine.Series);
                    fragmentCount = checked(fragmentCount + child.Count);
                    allocationBytes = checked(allocationBytes + child.Bytes);
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        internal static ImmutableArray<string> Coverage(ReviewCoveragePage page, long maxBytes)
        {
            TextAllocation allocation = MeasureCoverage(page);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            foreach (string value in page.CoverageLimits)
            {
                parts[at++] = "coverage limit: ";
                parts[at++] = Text(value);
                parts[at++] = Line;
            }

            return ImmutableArray.Create(parts);
        }

        internal static TextAllocation MeasureCoverage(ReviewCoveragePage page)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            foreach (string value in page.CoverageLimits)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        internal static ImmutableArray<string> OverviewEnd(ReviewAnswer answer, long maxBytes)
        {
            TextAllocation allocation = MeasureOverviewEnd(answer);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (answer == null)
                return ImmutableArray.Create(parts);
            ReviewOverview overview = answer.Overview;
            if (overview != null)
            {
                parts[at++] = "counts: ";
                foreach (string part in Counts(overview.Counts, maxBytes))
                    parts[at++] = part;
                parts[at++] = Line + "source manifest digest: ";
                parts[at++] = Text(overview.SourceManifestDigest);
                parts[at++] = Line + "foundation digest: ";
                parts[at++] = Text(overview.FoundationDigest);
                parts[at++] = Line;
            }

            LiveSummary live = answer.Live;
            if (live != null)
            {
                parts[at++] = "live summary (not final): execution ";
                parts[at++] = Text(live.ExecutionId);
                parts[at++] = ", terminal ";
                foreach (string part in Terminal(live.Terminal, maxBytes))
                    parts[at++] = part;
                parts[at++] = ", completeness " + live.Completeness + ", counts ";
                foreach (string part in Counts(live.Counts, maxBytes))
                    parts[at++] = part;
                parts[at++] = Line;
            }

            return ImmutableArray.Create(parts);
        }

        internal static TextAllocation MeasureOverviewEnd(ReviewAnswer answer)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (answer == null)
                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            ReviewOverview overview = answer.Overview;
            if (overview != null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                {
                    TextAllocation child = MeasureCounts(overview.Counts);
                    fragmentCount = checked(fragmentCount + child.Count);
                    allocationBytes = checked(allocationBytes + child.Bytes);
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(26) + FactValueText.ArrayBytes(2)));
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(21) + FactValueText.ArrayBytes(2)));
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }
            }

            LiveSummary live = answer.Live;
            if (live != null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                {
                    TextAllocation child = MeasureTerminal(live.Terminal);
                    fragmentCount = checked(fragmentCount + child.Count);
                    allocationBytes = checked(allocationBytes + child.Bytes);
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((24 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(3)));
                }

                {
                    TextAllocation child = MeasureCounts(live.Counts);
                    fragmentCount = checked(fragmentCount + child.Count);
                    allocationBytes = checked(allocationBytes + child.Bytes);
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        internal static ImmutableArray<string> RowsStart(ReviewSlice slice, long maxBytes)
        {
            TextAllocation allocation = MeasureRowsStart(slice);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (slice == null)
            {
                parts[at++] = "rows: no answer" + Line;
                return ImmutableArray.Create(parts);
            }

            parts[at++] = "rows: " + slice.Status + Line + "final: " + Flag(slice.Final) + Line + "applied: ";
            foreach (string part in Filter(slice.Applied, maxBytes))
                parts[at++] = part;
            parts[at++] = Line + "unknown excluded: " + Number(slice.UnknownExcluded) + Line;
            if (!slice.Timeline.IsDefault)
                foreach (TimelineEntry row in slice.Timeline)
                {
                    parts[at++] = "timeline ";
                    foreach (string part in Timeline(row, maxBytes))
                        parts[at++] = part;
                    parts[at++] = Line;
                }

            return ImmutableArray.Create(parts);
        }

        internal static TextAllocation MeasureRowsStart(ReviewSlice slice)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (slice == null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(17) + FactValueText.ArrayBytes(2)));
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((31 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(7)));
            }

            {
                TextAllocation child = MeasureFilter(slice.Applied);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + FactValueText.TextBytes(42) + FactValueText.ArrayBytes(4)));
            }

            if (!slice.Timeline.IsDefault)
                foreach (TimelineEntry row in slice.Timeline)
                {
                    {
                        fragmentCount = checked(fragmentCount + 1);
                        allocationBytes = checked(allocationBytes + 0);
                    }

                    {
                        TextAllocation child = MeasureTimeline(row);
                        fragmentCount = checked(fragmentCount + child.Count);
                        allocationBytes = checked(allocationBytes + child.Bytes);
                    }

                    {
                        fragmentCount = checked(fragmentCount + 1);
                        allocationBytes = checked(allocationBytes + 0);
                    }
                }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        internal static ImmutableArray<string> IndexStart(IndexEntry entry, long maxBytes)
        {
            TextAllocation allocation = MeasureIndexStart(entry);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            parts[at++] = "index ";
            if (entry == null)
            {
                parts[at++] = "none";
                return ImmutableArray.Create(parts);
            }

            foreach (string part in Reference(entry.Item, maxBytes))
                parts[at++] = part;
            parts[at++] = " producer ";
            parts[at++] = entry.Producer == null ? "none" : Text(entry.Producer.ProducerId);
            parts[at++] = " payload " + entry.Payload + " review-copy " + Flag(entry.ReviewCopy);
            if (entry.Occurrence != null)
            {
                parts[at++] = " captured ";
                foreach (string part in Time(entry.Occurrence.Captured, maxBytes))
                    parts[at++] = part;
            }

            return ImmutableArray.Create(parts);
        }

        internal static TextAllocation MeasureIndexStart(IndexEntry entry)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            if (entry == null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                TextAllocation child = MeasureReference(entry.Item);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + (entry.Producer == null ? 0 : 0));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((27 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(4)));
            }

            if (entry.Occurrence != null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                {
                    TextAllocation child = MeasureTime(entry.Occurrence.Captured);
                    fragmentCount = checked(fragmentCount + child.Count);
                    allocationBytes = checked(allocationBytes + child.Bytes);
                }
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        internal static ImmutableArray<string> ItemUses(ReviewItemUsesPage page, long maxBytes)
        {
            TextAllocation allocation = MeasureItemUses(page);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            foreach (ItemUse use in page.ItemUses)
            {
                parts[at++] = " use ";
                if (use == null)
                    parts[at++] = "none";
                else
                {
                    parts[at++] = use.Role + " window ";
                    parts[at++] = Text(use.WindowId);
                }
            }

            return ImmutableArray.Create(parts);
        }

        internal static TextAllocation MeasureItemUses(ReviewItemUsesPage page)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            foreach (ItemUse use in page.ItemUses)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                if (use == null)
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }
                else
                {
                    {
                        fragmentCount = checked(fragmentCount + 1);
                        allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((8 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(2)));
                    }

                    {
                        fragmentCount = checked(fragmentCount + 1);
                        allocationBytes = checked(allocationBytes + 0);
                    }
                }
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        internal static ImmutableArray<string> RowsEnd(ReviewSlice slice, long maxBytes)
        {
            TextAllocation allocation = MeasureRowsEnd(slice);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (slice == null)
                return ImmutableArray.Create(parts);
            if (!slice.Jobs.IsDefault)
                foreach (SealedJob job in slice.Jobs)
                {
                    parts[at++] = "job ";
                    if (job == null)
                        parts[at++] = "none";
                    else
                    {
                        foreach (string part in Job(job.Job, maxBytes))
                            parts[at++] = part;
                        parts[at++] = " " + job.TriggerClass + " " + job.Disposition + " output ";
                        foreach (string part in Reference(job.VerifiedOutput, maxBytes))
                            parts[at++] = part;
                    }

                    parts[at++] = Line + "job-attempts ";
                    if (job == null)
                        parts[at++] = "none unavailable";
                    else
                    {
                        foreach (string part in Job(job.Job, maxBytes))
                            parts[at++] = part;
                        parts[at++] = " ";
                        foreach (string part in Attempts(job.Attempts, maxBytes))
                            parts[at++] = part;
                    }

                    parts[at++] = Line;
                }

            if (!slice.Triggers.IsDefault)
                foreach (TriggerFact trigger in slice.Triggers)
                {
                    parts[at++] = "trigger ";
                    if (trigger == null)
                        parts[at++] = "none";
                    else
                    {
                        parts[at++] = Text(trigger.TriggerId);
                        parts[at++] = " " + trigger.TriggerClass + " terminal " + Flag(trigger.Terminal) + " footage gap ";
                        parts[at++] = Text(trigger.FootageGapId);
                        parts[at++] = " coverage gap ";
                        parts[at++] = Text(trigger.CoverageGapId);
                        parts[at++] = " observed ";
                        foreach (string part in Time(trigger.Observed, maxBytes))
                            parts[at++] = part;
                    }

                    parts[at++] = Line;
                }

            if (!slice.Gaps.IsDefault)
                foreach (EvidenceGap gap in slice.Gaps)
                {
                    parts[at++] = "gap ";
                    if (gap == null)
                        parts[at++] = "none";
                    else
                    {
                        parts[at++] = Text(gap.GapId);
                        parts[at++] = " " + gap.Kind + " " + gap.Requirement + " stage ";
                        parts[at++] = Text(gap.Stage);
                        parts[at++] = " from ";
                        foreach (string part in Time(gap.From, maxBytes))
                            parts[at++] = part;
                        parts[at++] = " to ";
                        foreach (string part in Time(gap.To, maxBytes))
                            parts[at++] = part;
                    }

                    parts[at++] = Line;
                }

            parts[at++] = "continuation: ";
            if (string.IsNullOrEmpty(slice.Continuation))
                parts[at++] = "none";
            else
            {
                parts[at++] = "--after ";
                parts[at++] = slice.Continuation;
            }

            parts[at++] = Line;
            return ImmutableArray.Create(parts);
        }

        internal static TextAllocation MeasureRowsEnd(ReviewSlice slice)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (slice == null)
                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            if (!slice.Jobs.IsDefault)
                foreach (SealedJob job in slice.Jobs)
                {
                    {
                        fragmentCount = checked(fragmentCount + 1);
                        allocationBytes = checked(allocationBytes + 0);
                    }

                    if (job == null)
                    {
                        fragmentCount = checked(fragmentCount + 1);
                        allocationBytes = checked(allocationBytes + 0);
                    }
                    else
                    {
                        {
                            TextAllocation child = MeasureJob(job.Job);
                            fragmentCount = checked(fragmentCount + child.Count);
                            allocationBytes = checked(allocationBytes + child.Bytes);
                        }

                        {
                            fragmentCount = checked(fragmentCount + 1);
                            allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + (40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((10 + FactValueText.MaximumEnumCharacters + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(5)));
                        }

                        {
                            TextAllocation child = MeasureReference(job.VerifiedOutput);
                            fragmentCount = checked(fragmentCount + child.Count);
                            allocationBytes = checked(allocationBytes + child.Bytes);
                        }
                    }

                    {
                        fragmentCount = checked(fragmentCount + 1);
                        allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(15) + FactValueText.ArrayBytes(2)));
                    }

                    if (job == null)
                    {
                        fragmentCount = checked(fragmentCount + 1);
                        allocationBytes = checked(allocationBytes + 0);
                    }
                    else
                    {
                        {
                            TextAllocation child = MeasureJob(job.Job);
                            fragmentCount = checked(fragmentCount + child.Count);
                            allocationBytes = checked(allocationBytes + child.Bytes);
                        }

                        {
                            fragmentCount = checked(fragmentCount + 1);
                            allocationBytes = checked(allocationBytes + 0);
                        }

                        {
                            TextAllocation child = MeasureAttempts(job.Attempts);
                            fragmentCount = checked(fragmentCount + child.Count);
                            allocationBytes = checked(allocationBytes + child.Bytes);
                        }
                    }

                    {
                        fragmentCount = checked(fragmentCount + 1);
                        allocationBytes = checked(allocationBytes + 0);
                    }
                }

            if (!slice.Triggers.IsDefault)
                foreach (TriggerFact trigger in slice.Triggers)
                {
                    {
                        fragmentCount = checked(fragmentCount + 1);
                        allocationBytes = checked(allocationBytes + 0);
                    }

                    if (trigger == null)
                    {
                        fragmentCount = checked(fragmentCount + 1);
                        allocationBytes = checked(allocationBytes + 0);
                    }
                    else
                    {
                        {
                            fragmentCount = checked(fragmentCount + 1);
                            allocationBytes = checked(allocationBytes + 0);
                        }

                        {
                            fragmentCount = checked(fragmentCount + 1);
                            allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((29 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(5)));
                        }

                        {
                            fragmentCount = checked(fragmentCount + 1);
                            allocationBytes = checked(allocationBytes + 0);
                        }

                        {
                            fragmentCount = checked(fragmentCount + 1);
                            allocationBytes = checked(allocationBytes + 0);
                        }

                        {
                            fragmentCount = checked(fragmentCount + 1);
                            allocationBytes = checked(allocationBytes + 0);
                        }

                        {
                            fragmentCount = checked(fragmentCount + 1);
                            allocationBytes = checked(allocationBytes + 0);
                        }

                        {
                            TextAllocation child = MeasureTime(trigger.Observed);
                            fragmentCount = checked(fragmentCount + child.Count);
                            allocationBytes = checked(allocationBytes + child.Bytes);
                        }
                    }

                    {
                        fragmentCount = checked(fragmentCount + 1);
                        allocationBytes = checked(allocationBytes + 0);
                    }
                }

            if (!slice.Gaps.IsDefault)
                foreach (EvidenceGap gap in slice.Gaps)
                {
                    {
                        fragmentCount = checked(fragmentCount + 1);
                        allocationBytes = checked(allocationBytes + 0);
                    }

                    if (gap == null)
                    {
                        fragmentCount = checked(fragmentCount + 1);
                        allocationBytes = checked(allocationBytes + 0);
                    }
                    else
                    {
                        {
                            fragmentCount = checked(fragmentCount + 1);
                            allocationBytes = checked(allocationBytes + 0);
                        }

                        {
                            fragmentCount = checked(fragmentCount + 1);
                            allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + (40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((9 + FactValueText.MaximumEnumCharacters + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(5)));
                        }

                        {
                            fragmentCount = checked(fragmentCount + 1);
                            allocationBytes = checked(allocationBytes + 0);
                        }

                        {
                            fragmentCount = checked(fragmentCount + 1);
                            allocationBytes = checked(allocationBytes + 0);
                        }

                        {
                            TextAllocation child = MeasureTime(gap.From);
                            fragmentCount = checked(fragmentCount + child.Count);
                            allocationBytes = checked(allocationBytes + child.Bytes);
                        }

                        {
                            fragmentCount = checked(fragmentCount + 1);
                            allocationBytes = checked(allocationBytes + 0);
                        }

                        {
                            TextAllocation child = MeasureTime(gap.To);
                            fragmentCount = checked(fragmentCount + child.Count);
                            allocationBytes = checked(allocationBytes + child.Bytes);
                        }
                    }

                    {
                        fragmentCount = checked(fragmentCount + 1);
                        allocationBytes = checked(allocationBytes + 0);
                    }
                }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            if (string.IsNullOrEmpty(slice.Continuation))
            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }
            else
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        internal static ImmutableArray<string> SeriesPage(SeriesAnswer answer, long fromIndex, long maxBytes)
        {
            TextAllocation allocation = MeasureSeriesPage(answer, fromIndex);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (answer == null)
            {
                parts[at++] = "series: no answer" + Line;
                return ImmutableArray.Create(parts);
            }

            parts[at++] = "series: " + answer.Status + (answer.Unavailable == RetainedDataUnavailableReason.None ? "" : " (" + answer.Unavailable + ")") + Line;
            int count = answer.Samples.IsDefault ? 0 : answer.Samples.Length;
            parts[at++] = "total: " + Number(answer.Total) + ", exhausted: " + Flag(answer.Exhausted) + ", returned: " + Number(count) + Line;
            for (int i = 0; i < count; i++)
            {
                Mega.TestExecution.Observes_HostMachine.MachineSample sample = answer.Samples[i];
                if (sample == null)
                {
                    parts[at++] = "sample " + Number(fromIndex + i) + " none" + Line;
                    continue;
                }

                parts[at++] = "sample " + Number(fromIndex + i) + " observed ";
                foreach (string part in Time(sample.Observed, maxBytes))
                    parts[at++] = part;
                parts[at++] = " cpu-permille " + Permille(sample.CpuPercent) + " memory-in-use " + Measured(sample.MemoryInUseBytes) + " memory-available " + Measured(sample.MemoryAvailableBytes) + " free-disk " + Measured(sample.FreeDiskBytes) + Line;
                foreach (string part in OwnProcesses(sample, fromIndex + i, maxBytes))
                    parts[at++] = part;
            }

            return ImmutableArray.Create(parts);
        }

        internal static TextAllocation MeasureSeriesPage(SeriesAnswer answer, long fromIndex)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (answer == null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(19) + FactValueText.ArrayBytes(2)));
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + (answer.Unavailable == RetainedDataUnavailableReason.None ? 0 : ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((3 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(3))) + FactValueText.TextBytes((10 + FactValueText.MaximumEnumCharacters + (answer.Unavailable == RetainedDataUnavailableReason.None ? 0 : (3 + FactValueText.MaximumEnumCharacters)))) + FactValueText.ArrayBytes(4)));
            }

            int count = answer.Samples.IsDefault ? 0 : answer.Samples.Length;
            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + FactValueText.TextBytes(20) + FactValueText.TextBytes(79) + FactValueText.ArrayBytes(7)));
            }

            for (int i = 0; i < count; i++)
            {
                Mega.TestExecution.Observes_HostMachine.MachineSample sample = answer.Samples[i];
                if (sample == null)
                {
                    {
                        fragmentCount = checked(fragmentCount + 1);
                        allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + FactValueText.TextBytes(34) + FactValueText.ArrayBytes(4)));
                    }

                    continue;
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + FactValueText.TextBytes(37) + FactValueText.ArrayBytes(3)));
                }

                {
                    TextAllocation child = MeasureTime(sample.Observed);
                    fragmentCount = checked(fragmentCount + child.Count);
                    allocationBytes = checked(allocationBytes + child.Bytes);
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + (40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + (40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + (40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((60 + FactValueText.MaximumEnumCharacters + FactValueText.MaximumEnumCharacters + FactValueText.MaximumEnumCharacters + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(9)));
                }

                {
                    TextAllocation child = MeasureOwnProcesses(sample, fromIndex + i);
                    fragmentCount = checked(fragmentCount + child.Count);
                    allocationBytes = checked(allocationBytes + child.Bytes);
                }
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        // [Constraint] Preserve separate own-processes/own-process rows, ordinals, identity and raw dispositions.
        private static ImmutableArray<string> OwnProcesses(Mega.TestExecution.Observes_HostMachine.MachineSample sample, long index, long maxBytes)
        {
            TextAllocation allocation = MeasureOwnProcesses(sample, index);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (sample.Own.IsDefault)
            {
                parts[at++] = "own-processes " + Number(index) + " missing" + Line;
                return ImmutableArray.Create(parts);
            }

            parts[at++] = "own-processes " + Number(index) + " count " + Number(sample.Own.Length) + Line;
            for (int i = 0; i < sample.Own.Length; i++)
            {
                var own = sample.Own[i];
                parts[at++] = "own-process " + Number(index) + " " + Number(i) + " ";
                if (own == null)
                    parts[at++] = "none";
                else
                {
                    parts[at++] = "identity ";
                    foreach (string part in OwnIdentity(own.Process, maxBytes))
                        parts[at++] = part;
                    parts[at++] = " cpu-permille " + Permille(own.CpuPercentOfMachine) + " processor-time-ticks " + Ticks(own.ProcessorTime) + " private-bytes " + Measured(own.PrivateBytes) + " io-read-bytes " + Measured(own.IoReadBytes) + " io-write-bytes " + Measured(own.IoWriteBytes);
                }

                parts[at++] = Line;
            }

            return ImmutableArray.Create(parts);
        }

        private static TextAllocation MeasureOwnProcesses(Mega.TestExecution.Observes_HostMachine.MachineSample sample, long index)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (sample.Own.IsDefault)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + FactValueText.TextBytes(44) + FactValueText.ArrayBytes(4)));
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + FactValueText.TextBytes(20) + FactValueText.TextBytes(63) + FactValueText.ArrayBytes(5)));
            }

            for (int i = 0; i < sample.Own.Length; i++)
            {
                var own = sample.Own[i];
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + FactValueText.TextBytes(20) + FactValueText.TextBytes(54) + FactValueText.ArrayBytes(5)));
                }

                if (own == null)
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }
                else
                {
                    {
                        fragmentCount = checked(fragmentCount + 1);
                        allocationBytes = checked(allocationBytes + 0);
                    }

                    {
                        TextAllocation child = MeasureOwnIdentity(own.Process);
                        fragmentCount = checked(fragmentCount + child.Count);
                        allocationBytes = checked(allocationBytes + child.Bytes);
                    }

                    {
                        fragmentCount = checked(fragmentCount + 1);
                        allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + (40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + (40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + (40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + (40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((82 + FactValueText.MaximumEnumCharacters + FactValueText.MaximumEnumCharacters + FactValueText.MaximumEnumCharacters + FactValueText.MaximumEnumCharacters + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(10)));
                    }
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        private static ImmutableArray<string> OwnIdentity(Mega.TestExecution.Controls_OwnedProcesses.ProcessRef process, long maxBytes)
        {
            TextAllocation allocation = MeasureOwnIdentity(process);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (process == null)
            {
                parts[at++] = "none";
                return ImmutableArray.Create(parts);
            }

            parts[at++] = "( pid " + Number(process.Pid) + " start-ticks " + Number(process.StartTime.Ticks) + " start-offset-ticks " + Number(process.StartTime.Offset.Ticks) + " scope ";
            if (process.Scope == null)
                parts[at++] = "none";
            else
                foreach (string part in FactValueText.QuoteParts(process.Scope.ScopeId, maxBytes))
                    parts[at++] = part;
            parts[at++] = " scope-kind " + (process.Scope == null ? "none" : ("" + process.Scope.Kind)) + " )";
            return ImmutableArray.Create(parts);
        }

        private static TextAllocation MeasureOwnIdentity(Mega.TestExecution.Controls_OwnedProcesses.ProcessRef process)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (process == null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + FactValueText.TextBytes(20) + FactValueText.TextBytes(20) + FactValueText.TextBytes(106) + FactValueText.ArrayBytes(7)));
            }

            if (process.Scope == null)
            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }
            else
            {
                TextAllocation child = FactValueText.MeasureQuoteParts(process.Scope.ScopeId);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + ((process.Scope == null ? 0 : (40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters))) + FactValueText.TextBytes((14 + (process.Scope == null ? 4 : FactValueText.MaximumEnumCharacters))) + FactValueText.ArrayBytes(3)));
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        internal static ImmutableArray<string> Evidence(ReviewEvidenceAnswer answer, long maxBytes)
        {
            TextAllocation allocation = MeasureEvidence(answer);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (answer == null)
            {
                parts[at++] = "evidence: no answer" + Line;
                return ImmutableArray.Create(parts);
            }

            parts[at++] = "evidence: " + answer.Status + (answer.Unavailable == RetainedDataUnavailableReason.None ? "" : " (" + answer.Unavailable + ")") + Line;
            parts[at++] = "returned bytes: " + Number(answer.Bytes.IsDefault ? 0 : answer.Bytes.Length) + ", sha256 ";
            parts[at++] = Text(answer.Sha256);
            parts[at++] = Line;
            return ImmutableArray.Create(parts);
        }

        internal static TextAllocation MeasureEvidence(ReviewEvidenceAnswer answer)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (answer == null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(21) + FactValueText.ArrayBytes(2)));
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + (answer.Unavailable == RetainedDataUnavailableReason.None ? 0 : ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((3 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(3))) + FactValueText.TextBytes((12 + FactValueText.MaximumEnumCharacters + (answer.Unavailable == RetainedDataUnavailableReason.None ? 0 : (3 + FactValueText.MaximumEnumCharacters)))) + FactValueText.ArrayBytes(4)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + FactValueText.TextBytes(45) + FactValueText.ArrayBytes(3)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        private static ImmutableArray<string> Readiness(Readiness readiness, long maxBytes)
        {
            TextAllocation allocation = MeasureReadiness(readiness);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (readiness == null)
            {
                parts[at++] = "  readiness: none" + Line;
                return ImmutableArray.Create(parts);
            }

            parts[at++] = "  readiness: " + readiness.Kind;
            if (!readiness.Pending.IsDefault)
                foreach (PendingWorkReason pending in readiness.Pending)
                    parts[at++] = " pending " + pending;
            if (!readiness.PendingJobs.IsDefault)
                foreach (PendingJob pending in readiness.PendingJobs)
                {
                    parts[at++] = " job ";
                    if (pending == null)
                        parts[at++] = "none";
                    else
                    {
                        foreach (string part in Job(pending.Job, maxBytes))
                            parts[at++] = part;
                        parts[at++] = " " + pending.Reason;
                    }
                }

            if (readiness.Failure != null)
                parts[at++] = " failure " + readiness.Failure.Reason;
            if (readiness.Unavailable != ReadinessUnavailable.None)
            {
                parts[at++] = " unavailable " + readiness.Unavailable + " ";
                parts[at++] = Text(readiness.UnavailableWhat);
            }

            parts[at++] = Line;
            return ImmutableArray.Create(parts);
        }

        private static TextAllocation MeasureReadiness(Readiness readiness)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (readiness == null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(19) + FactValueText.ArrayBytes(2)));
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((13 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(2)));
            }

            if (!readiness.Pending.IsDefault)
                foreach (PendingWorkReason pending in readiness.Pending)
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((9 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(2)));
                }

            if (!readiness.PendingJobs.IsDefault)
                foreach (PendingJob pending in readiness.PendingJobs)
                {
                    {
                        fragmentCount = checked(fragmentCount + 1);
                        allocationBytes = checked(allocationBytes + 0);
                    }

                    if (pending == null)
                    {
                        fragmentCount = checked(fragmentCount + 1);
                        allocationBytes = checked(allocationBytes + 0);
                    }
                    else
                    {
                        {
                            TextAllocation child = MeasureJob(pending.Job);
                            fragmentCount = checked(fragmentCount + child.Count);
                            allocationBytes = checked(allocationBytes + child.Bytes);
                        }

                        {
                            fragmentCount = checked(fragmentCount + 1);
                            allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((1 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(2)));
                        }
                    }
                }

            if (readiness.Failure != null)
            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((9 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(2)));
            }

            if (readiness.Unavailable != ReadinessUnavailable.None)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((14 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(3)));
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        private static ImmutableArray<string> Filter(ReviewFilter filter, long maxBytes)
        {
            TextAllocation allocation = MeasureFilter(filter);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (filter == null)
            {
                parts[at++] = "none";
                return ImmutableArray.Create(parts);
            }

            parts[at++] = "--from-sequence " + Number(filter.FromSequence) + " --to-sequence " + Number(filter.ToSequence);
            if (!filter.Roles.IsDefault)
                foreach (ItemRole role in filter.Roles)
                    parts[at++] = " --role " + role;
            foreach (string part in List(" --producer ", filter.ProducerIds, maxBytes))
                parts[at++] = part;
            if (!filter.Availability.IsDefault)
                foreach (SealedPayload availability in filter.Availability)
                    parts[at++] = " --availability " + availability;
            foreach (string part in List(" --window ", filter.WindowIds, maxBytes))
                parts[at++] = part;
            foreach (string part in List(" --trigger ", filter.TriggerIds, maxBytes))
                parts[at++] = part;
            foreach (string part in List(" --session ", filter.SessionIds, maxBytes))
                parts[at++] = part;
            if (filter.GapsOnly)
                parts[at++] = " --gaps-only";
            if (filter.CapturedFrom != null)
            {
                parts[at++] = " --captured-from ";
                foreach (string part in Time(filter.CapturedFrom, maxBytes))
                    parts[at++] = part;
            }

            if (filter.CapturedTo != null)
            {
                parts[at++] = " --captured-to ";
                foreach (string part in Time(filter.CapturedTo, maxBytes))
                    parts[at++] = part;
            }

            return ImmutableArray.Create(parts);
        }

        private static TextAllocation MeasureFilter(ReviewFilter filter)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (filter == null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + FactValueText.TextBytes(20) + FactValueText.TextBytes(71) + FactValueText.ArrayBytes(4)));
            }

            if (!filter.Roles.IsDefault)
                foreach (ItemRole role in filter.Roles)
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((8 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(2)));
                }

            {
                TextAllocation child = MeasureList(" --producer ", filter.ProducerIds);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            if (!filter.Availability.IsDefault)
                foreach (SealedPayload availability in filter.Availability)
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((16 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(2)));
                }

            {
                TextAllocation child = MeasureList(" --window ", filter.WindowIds);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                TextAllocation child = MeasureList(" --trigger ", filter.TriggerIds);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                TextAllocation child = MeasureList(" --session ", filter.SessionIds);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            if (filter.GapsOnly)
            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            if (filter.CapturedFrom != null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                {
                    TextAllocation child = MeasureTime(filter.CapturedFrom);
                    fragmentCount = checked(fragmentCount + child.Count);
                    allocationBytes = checked(allocationBytes + child.Bytes);
                }
            }

            if (filter.CapturedTo != null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                {
                    TextAllocation child = MeasureTime(filter.CapturedTo);
                    fragmentCount = checked(fragmentCount + child.Count);
                    allocationBytes = checked(allocationBytes + child.Bytes);
                }
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        private static ImmutableArray<string> List(string flag, ImmutableArray<string> values, long maxBytes)
        {
            TextAllocation allocation = MeasureList(flag, values);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (!values.IsDefault)
                foreach (string value in values)
                {
                    parts[at++] = flag;
                    parts[at++] = Text(value);
                }

            return ImmutableArray.Create(parts);
        }

        private static TextAllocation MeasureList(string flag, ImmutableArray<string> values)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (!values.IsDefault)
                foreach (string value in values)
                {
                    {
                        fragmentCount = checked(fragmentCount + 1);
                        allocationBytes = checked(allocationBytes + 0);
                    }

                    {
                        fragmentCount = checked(fragmentCount + 1);
                        allocationBytes = checked(allocationBytes + 0);
                    }
                }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        // [Constraint] Keep the raw timeline prefix and the owning fact formatter's exact suffix and anchor.
        private static ImmutableArray<string> Timeline(TimelineEntry entry, long maxBytes)
        {
            TextAllocation allocation = MeasureTimeline(entry);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (entry == null)
            {
                parts[at++] = "none";
                return ImmutableArray.Create(parts);
            }

            if (entry.Command != null)
            {
                CommandReference reference = entry.Command.Admission == null ? null : entry.Command.Admission.Reference;
                parts[at++] = "command ";
                if (reference == null)
                    parts[at++] = "none";
                else
                {
                    parts[at++] = Number(reference.Sequence);
                    parts[at++] = " ";
                    parts[at++] = Text(reference.AdmissionId);
                }

                parts[at++] = " stage " + entry.Command.Stage + " continuation " + entry.Command.Continuation + " revision " + Number(entry.Command.Revision);
                foreach (string part in CommandFactText.Parts(entry.Command, maxBytes))
                    parts[at++] = part;
            }
            else if (entry.Lifecycle != null)
            {
                parts[at++] = "lifecycle ";
                parts[at++] = Text(entry.Lifecycle.Identity);
                parts[at++] = " " + entry.Lifecycle.Kind + " revision " + Number(entry.Lifecycle.Revision) + " observed ";
                foreach (string part in Time(entry.Lifecycle.Observed, maxBytes))
                    parts[at++] = part;
                foreach (string part in LifecycleFactText.Parts(entry.Lifecycle, maxBytes))
                    parts[at++] = part;
            }
            else
                parts[at++] = entry.Kind + " none";
            return ImmutableArray.Create(parts);
        }

        private static TextAllocation MeasureTimeline(TimelineEntry entry)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (entry == null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            if (entry.Command != null)
            {
                CommandReference reference = entry.Command.Admission == null ? null : entry.Command.Admission.Reference;
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                if (reference == null)
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }
                else
                {
                    {
                        fragmentCount = checked(fragmentCount + 1);
                        allocationBytes = checked(allocationBytes + FactValueText.TextBytes(20));
                    }

                    {
                        fragmentCount = checked(fragmentCount + 1);
                        allocationBytes = checked(allocationBytes + 0);
                    }

                    {
                        fragmentCount = checked(fragmentCount + 1);
                        allocationBytes = checked(allocationBytes + 0);
                    }
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + (40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes(20) + FactValueText.TextBytes((51 + FactValueText.MaximumEnumCharacters + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(6)));
                }

                {
                    TextAllocation child = CommandFactText.MeasureParts(entry.Command);
                    fragmentCount = checked(fragmentCount + child.Count);
                    allocationBytes = checked(allocationBytes + child.Bytes);
                }
            }
            else if (entry.Lifecycle != null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes(20) + FactValueText.TextBytes((41 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(5)));
                }

                {
                    TextAllocation child = MeasureTime(entry.Lifecycle.Observed);
                    fragmentCount = checked(fragmentCount + child.Count);
                    allocationBytes = checked(allocationBytes + child.Bytes);
                }

                {
                    TextAllocation child = LifecycleFactText.MeasureParts(entry.Lifecycle);
                    fragmentCount = checked(fragmentCount + child.Count);
                    allocationBytes = checked(allocationBytes + child.Bytes);
                }
            }
            else
            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((5 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(2)));
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        private static ImmutableArray<string> Reference(EvidenceReference item, long maxBytes)
        {
            TextAllocation allocation = MeasureReference(item);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (item == null)
            {
                parts[at++] = "none";
                return ImmutableArray.Create(parts);
            }

            parts[at++] = "--item-id ";
            parts[at++] = Text(item.ItemId);
            parts[at++] = " --inventory-revision " + Number(item.InventoryRevision) + " --generation ";
            parts[at++] = Text(item.Generation);
            parts[at++] = " --length " + Number(item.Length) + " --sha256 ";
            parts[at++] = Text(item.Sha256);
            return ImmutableArray.Create(parts);
        }

        private static TextAllocation MeasureReference(EvidenceReference item)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (item == null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + FactValueText.TextBytes(56) + FactValueText.ArrayBytes(3)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + FactValueText.TextBytes(40) + FactValueText.ArrayBytes(3)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        private static ImmutableArray<string> Job(JobRef job, long maxBytes)
        {
            TextAllocation allocation = MeasureJob(job);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (job == null)
            {
                parts[at++] = "none";
                return ImmutableArray.Create(parts);
            }

            parts[at++] = Text(job.ExecutionId);
            parts[at++] = "/";
            parts[at++] = Text(job.JobId);
            parts[at++] = " trigger ";
            parts[at++] = Text(job.TriggerId);
            return ImmutableArray.Create(parts);
        }

        private static TextAllocation MeasureJob(JobRef job)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (job == null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        // [Constraint] FoundUnclosed remains a durable attempt observation, never a process exit/stop/cause.
        private static ImmutableArray<string> Attempts(AttemptSummary attempts, long maxBytes)
        {
            TextAllocation allocation = MeasureAttempts(attempts);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (attempts == null)
            {
                parts[at++] = "unavailable";
                return ImmutableArray.Create(parts);
            }

            parts[at++] = "opened " + Number(attempts.AttemptsOpened) + " found-open-count " + Number(attempts.FoundUnclosedCount) + " deferrals-before-first " + Number(attempts.DeferralsBeforeFirstAttempt) + " latest ";
            foreach (string part in Attempt(attempts.Latest, maxBytes))
                parts[at++] = part;
            parts[at++] = " last-found-open ";
            foreach (string part in Attempt(attempts.LastFoundUnclosed, maxBytes))
                parts[at++] = part;
            return ImmutableArray.Create(parts);
        }

        private static TextAllocation MeasureAttempts(AttemptSummary attempts)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (attempts == null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + FactValueText.TextBytes(20) + FactValueText.TextBytes(20) + FactValueText.TextBytes(117) + FactValueText.ArrayBytes(7)));
            }

            {
                TextAllocation child = MeasureAttempt(attempts.Latest);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = MeasureAttempt(attempts.LastFoundUnclosed);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        private static ImmutableArray<string> Attempt(AttemptFact attempt, long maxBytes)
        {
            TextAllocation allocation = MeasureAttempt(attempt);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (attempt == null)
            {
                parts[at++] = "none";
                return ImmutableArray.Create(parts);
            }

            parts[at++] = "number " + Number(attempt.Number) + " id ";
            parts[at++] = Text(attempt.AttemptId);
            parts[at++] = " pid " + Number(attempt.ProcessId) + " birth " + ObservationTimeText.Instant(attempt.ProcessStart) + " " + attempt.State + " opened ";
            foreach (string part in Time(attempt.Opened, maxBytes))
                parts[at++] = part;
            parts[at++] = " found-open ";
            foreach (string part in Time(attempt.FoundAt, maxBytes))
                parts[at++] = part;
            return ImmutableArray.Create(parts);
        }

        private static TextAllocation MeasureAttempt(AttemptFact attempt)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (attempt == null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + FactValueText.TextBytes(31) + FactValueText.ArrayBytes(3)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + FactValueText.InstantPeakBytes + (40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((74 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(7)));
            }

            {
                TextAllocation child = MeasureTime(attempt.Opened);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = MeasureTime(attempt.FoundAt);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        private static ImmutableArray<string> Series(SampleSeriesReference series, long maxBytes)
        {
            TextAllocation allocation = MeasureSeries(series);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (series == null)
            {
                parts[at++] = "none";
                return ImmutableArray.Create(parts);
            }

            parts[at++] = "--series-count " + Number(series.Count) + " --series-sha256 ";
            parts[at++] = Text(series.Sha256);
            parts[at++] = " --series-revision " + Number(series.Revision);
            return ImmutableArray.Create(parts);
        }

        private static TextAllocation MeasureSeries(SampleSeriesReference series)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (series == null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + FactValueText.TextBytes(52) + FactValueText.ArrayBytes(3)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + FactValueText.TextBytes(39) + FactValueText.ArrayBytes(2)));
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        private static ImmutableArray<string> Counts(ReviewCounts counts, long maxBytes)
        {
            TextAllocation allocation = MeasureCounts(counts);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (counts == null)
            {
                parts[at++] = "none";
                return ImmutableArray.Create(parts);
            }

            parts[at++] = "timeline " + Number(counts.Timeline) + ", index " + Number(counts.Index) + ", jobs " + Number(counts.Jobs) + ", triggers " + Number(counts.Triggers) + ", gaps " + Number(counts.Gaps);
            return ImmutableArray.Create(parts);
        }

        private static TextAllocation MeasureCounts(ReviewCounts counts)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (counts == null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + FactValueText.TextBytes(20) + FactValueText.TextBytes(20) + FactValueText.TextBytes(20) + FactValueText.TextBytes(20) + FactValueText.TextBytes(142) + FactValueText.ArrayBytes(10)));
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        private static ImmutableArray<string> Terminal(TerminalSnapshot terminal, long maxBytes)
        {
            TextAllocation allocation = MeasureTerminal(terminal);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (terminal == null)
                parts[at++] = "none";
            else
            {
                parts[at++] = Text(terminal.Identity);
                parts[at++] = " " + terminal.Outcome;
            }

            return ImmutableArray.Create(parts);
        }

        private static TextAllocation MeasureTerminal(TerminalSnapshot terminal)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (terminal == null)
            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }
            else
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((1 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(2)));
                }
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        private static ImmutableArray<string> References(ExternalReferences references, long maxBytes)
        {
            TextAllocation allocation = MeasureReferences(references);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (references == null)
            {
                parts[at++] = "none";
                return ImmutableArray.Create(parts);
            }

            parts[at++] = "run ";
            parts[at++] = Text(references.Run);
            parts[at++] = ", test ";
            parts[at++] = Text(references.Test);
            parts[at++] = ", attempt ";
            parts[at++] = Text(references.Attempt);
            return ImmutableArray.Create(parts);
        }

        private static TextAllocation MeasureReferences(ExternalReferences references)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (references == null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        private static ImmutableArray<string> Time(ObservationTime time, long maxBytes)
        {
            TextAllocation allocation = MeasureTime(time);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (time == null)
            {
                parts[at++] = "none";
                return ImmutableArray.Create(parts);
            }

            parts[at++] = time.ClockDomain;
            parts[at++] = ObservationTimeText.Format(time, string.Empty);
            return ImmutableArray.Create(parts);
        }

        private static TextAllocation MeasureTime(ObservationTime time)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (time == null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + FactValueText.TimePeakBytes(time, string.Empty));
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        private static string Permille(Measured<double> value)
        {
            return value.Disposition == Disposition.Observed ? Number((long)(value.Value * 10)) : ("" + value.Disposition);
        }

        private static string Ticks(Measured<System.TimeSpan> value)
        {
            return value.Disposition == Disposition.Observed ? Number(value.Value.Ticks) : ("" + value.Disposition);
        }

        private static string Measured(Measured<long> value)
        {
            return value.Disposition == Disposition.Observed ? Number(value.Value) : ("" + value.Disposition);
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

        private static string Number(long? value)
        {
            return value.HasValue ? Number(value.Value) : "unknown";
        }
    }
}