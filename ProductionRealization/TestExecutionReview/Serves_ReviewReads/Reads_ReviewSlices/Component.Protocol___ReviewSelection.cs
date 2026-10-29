// ◆ Same-source bounded selection in public list/key order, including legacy irregular timeline revision keys.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    internal sealed partial class ReviewRetrieval
    {
        // [Constraint] keep only the next matching rows and first omitted KEY. A second qualified pass counts
        //   unknown exclusions before that key. Original ordinal breaks revision/kind ties, including codec-valid
        //   irregular legacy revisions. A lapsed/failed pass exposes no rows; no complete ledger or key table exists.
        public ReviewSlice ReadReview(ReadReviewRequest request, CancellationToken cancellation)
        {
            if (request == null || !HasBinding(request.Binding) || request.Filter == null || request.MaxItems < 1)
                return NoRows(ReviewStatus.Refused, request == null ? null : request.Filter);
            long input = FilterInputBytes(request.Filter, request.Continuation, _room);
            long capacity = input < 0 ? 0 : (_room - input) / _rowBytes;
            int take = (int)Math.Min(Math.Min((long)request.MaxItems, _limits.MaxPageItems), Math.Min(int.MaxValue, capacity));
            if (take < 1 || !_admission.TryEnter()) return NoRows(ReviewStatus.Unavailable, request.Filter);
            try
            {
                string digest = SliceRules.FilterDigest(request.Filter);
                ReviewParseResult parsed = ReviewContinuation.Parse(request.Continuation, request.Binding);
                ReviewResume resume = parsed.Resume;
                if (!parsed.Valid || resume != null && !ReviewBindings.Text(resume.Filter, digest)) return NoRows(ReviewStatus.Refused, request.Filter);
                ReviewSource source;
                ReviewStatus acquired = AcquireSource(request.Binding, resume, request.Cut, cancellation, out source);
                if (acquired != ReviewStatus.Found) return NoRows(acquired, request.Filter);
                var kept = new ReviewRow[take];
                int count = 0;
                ReviewPosition next = null, begin = resume == null ? null : resume.Position;
                for (int list = begin == null ? 0 : begin.List; list < 5; list++)
                {
                    ReviewTraversal traversal = BeginRows(source, list);
                    try
                    {
                        while (!traversal.Complete)
                        {
                            ReviewRow row;
                            ReviewStatus status = NextRow(ref traversal, request.Cut, cancellation, out row);
                            if (status != ReviewStatus.Found) return NoRows(status, request.Filter);
                            if (row == null || begin != null && SliceRules.Compare(row.Position, begin) < 0) continue;
                            int state;
                            status = MatchRow(source, request.Filter, row, request.Cut, cancellation, out state);
                            if (status != ReviewStatus.Found) return NoRows(status, request.Filter);
                            if (state != SliceRules.Match) continue;
                            int at = 0;
                            while (at < count && SliceRules.Compare(kept[at].Position, row.Position) < 0) at++;
                            if (at < count && SliceRules.Compare(kept[at].Position, row.Position) == 0) continue;
                            if (at == take)
                            { if (next == null || SliceRules.Compare(row.Position, next) < 0) next = row.Position; continue; }
                            if (count == take)
                            { if (next == null || SliceRules.Compare(kept[count - 1].Position, next) < 0) next = kept[count - 1].Position; }
                            else count++;
                            for (int move = count - 1; move > at; move--) kept[move] = kept[move - 1];
                            kept[at] = row;
                        }
                    }
                    finally { CloseRows(traversal); }
                }
                int unknown = 0;
                for (int list = begin == null ? 0 : begin.List; list < 5 && (next == null || list <= next.List); list++)
                {
                    ReviewTraversal traversal = BeginRows(source, list);
                    try
                    {
                        while (!traversal.Complete)
                        {
                            ReviewRow row;
                            ReviewStatus status = NextRow(ref traversal, request.Cut, cancellation, out row);
                            if (status != ReviewStatus.Found) return NoRows(status, request.Filter);
                            if (row == null || begin != null && SliceRules.Compare(row.Position, begin) < 0 ||
                                next != null && SliceRules.Compare(row.Position, next) >= 0) continue;
                            int state;
                            status = MatchRow(source, request.Filter, row, request.Cut, cancellation, out state);
                            if (status != ReviewStatus.Found) return NoRows(status, request.Filter);
                            if (state == SliceRules.Unknown)
                            { if (unknown == int.MaxValue) return NoRows(ReviewStatus.Unavailable, request.Filter); unknown++; }
                        }
                    }
                    finally { CloseRows(traversal); }
                }
                if (Ended(request.Cut, cancellation)) return NoRows(EndStatus(request.Cut, cancellation), request.Filter);
                return AnswerRows(request.Filter, source, kept, count, unknown, next == null ? null : ReviewContinuation.Encode(source, digest, next));
            }
            finally { _admission.Leave(); }
        }

        private static ReviewSlice AnswerRows(ReviewFilter filter, ReviewSource source, ReviewRow[] kept, int count, int unknown, string continuation)
        {
            int t = 0, i = 0, r = 0, j = 0, g = 0;
            for (int at = 0; at < count; at++)
                switch (kept[at].Position.List) { case 0: t++; break; case 1: i++; break; case 2: r++; break; case 3: j++; break; case 4: g++; break; }
            var timeline = new TimelineEntry[t]; var index = new IndexEntry[i]; var triggers = new TriggerFact[r];
            var jobs = new SealedJob[j]; var gaps = new EvidenceGap[g];
            t = i = r = j = g = 0;
            for (int at = 0; at < count; at++)
                switch (kept[at].Position.List)
                {
                    case 0: timeline[t++] = kept[at].Timeline; break; case 1: index[i++] = kept[at].Index; break;
                    case 2: triggers[r++] = kept[at].Trigger; break; case 3: jobs[j++] = kept[at].Job; break; case 4: gaps[g++] = kept[at].Gap; break;
                }
            return new ReviewSlice(ReviewStatus.Found, filter, source.Final, ImmutableArray.Create(timeline), ImmutableArray.Create(index),
                ImmutableArray.Create(jobs), ImmutableArray.Create(triggers), ImmutableArray.Create(gaps), unknown, continuation,
                source.Final ? new ReviewItemSource(source.Header.Publication) : new ReviewItemSource(source.Inventory.Pin));
        }

        private ReviewStatus AcquireSource(ExecutionBinding binding, ReviewResume resume, MonotonicCut cut,
            CancellationToken cancellation, out ReviewSource source)
        {
            source = null;
            PublicationAnswer publication = Publication(binding, cut, cancellation);
            Standing standing = StandingOf(publication);
            if (standing == Standing.Published)
            {
                if (resume != null && !resume.Final) return ReviewStatus.Refused;
                FoundationAnswer foundation = Foundation(binding, cut, cancellation);
                ReviewStatus status = Bound(foundation, publication);
                if (status != ReviewStatus.Found) return status;
                if (resume != null && !ReviewBindings.Text(resume.Source, ReviewContinuation.PublicationKey(foundation.Header.Publication)))
                    return ReviewStatus.Refused;
                source = new ReviewSource(binding, foundation.Header, null, null); return ReviewStatus.Found;
            }
            if (standing != Standing.NotPublished) return Unsettled(standing);
            if (resume != null && resume.Final) return ReviewStatus.Refused;
            ReadExecutionResult history = HistorySummary(binding, resume == null ? null : resume.History, cut, cancellation);
            if (history.Status != ReadExecutionStatus.Ready) return HistoryStatus(history);
            EvidenceAnswer evidence = InventoryPage(binding, resume == null ? null : resume.Inventory,
                EvidenceReadSelection.ForSummary(), 0, 1, _limits.MaxPagePayloadBytes, cut, cancellation);
            ReviewStatus live = Live(history, evidence);
            if (live != ReviewStatus.Found) return live;
            if (history.Page.Selection == null || history.Page.Selection.Kind != ExecutionReadKind.Summary ||
                evidence.Page.Selection == null || evidence.Page.Selection.Kind != EvidenceReadKind.Summary ||
                !ReviewBindings.Binding(history.Page.Pin.Binding, binding) || !ReviewBindings.Binding(evidence.Page.Pin.Binding, binding) ||
                resume != null && (!ReviewBindings.History(history.Page.Pin, resume.History) ||
                    !ReviewBindings.Inventory(evidence.Page.Pin, resume.Inventory))) return ReviewStatus.Unavailable;
            source = new ReviewSource(binding, null, history.Page, evidence.Page); return ReviewStatus.Found;
        }

        private ReviewStatus MatchRow(ReviewSource source, ReviewFilter filter, ReviewRow row,
            MonotonicCut cut, CancellationToken cancellation, out int state)
        {
            state = SliceRules.NoMatch;
            if (row.Position.List == 1) return MatchIndex(source, filter, row.Index, cut, cancellation, out state);
            if (row.Position.List == 3) return MatchJob(source, filter, row.Job, cut, cancellation, out state);
            if (row.Position.List == 0)
            {
                bool named = false;
                if (SliceRules.Set(filter.TriggerIds) && row.Timeline != null && row.Timeline.Command != null && row.Timeline.Command.Admission != null)
                {
                    ReviewStatus status = FindTrigger(source, filter, row.Timeline.Command.Admission.Reference, null, null, cut, cancellation, out named);
                    if (status != ReviewStatus.Found) return status;
                }
                state = SliceRules.TimelineState(filter, row.Timeline, named); return ReviewStatus.Found;
            }
            if (row.Position.List == 4)
            {
                bool named = false;
                if (SliceRules.Set(filter.TriggerIds) && row.Gap != null)
                {
                    ReviewStatus status = FindTrigger(source, filter, null, null, row.Gap.GapId, cut, cancellation, out named);
                    if (status != ReviewStatus.Found) return status;
                }
                state = SliceRules.GapState(filter, row.Gap, named); return ReviewStatus.Found;
            }
            TriggerFact trigger = row.Trigger;
            state = SliceRules.TriggerState(filter, trigger);
            if (state == SliceRules.Match || trigger == null || filter.GapsOnly || SliceRules.Set(filter.TriggerIds)) return ReviewStatus.Found;
            ReviewTraversal traversal = BeginRows(source, 0);
            try
            {
                while (!traversal.Complete)
                {
                    ReviewRow candidate;
                    ReviewStatus status = NextRow(ref traversal, cut, cancellation, out candidate);
                    if (status != ReviewStatus.Found) return status;
                    if (candidate == null || candidate.Timeline == null || candidate.Timeline.Command == null ||
                        candidate.Timeline.Command.Admission == null || !ReviewBindings.Command(trigger.Command, candidate.Timeline.Command.Admission.Reference)) continue;
                    int match;
                    status = MatchRow(source, filter, candidate, cut, cancellation, out match);
                    if (status != ReviewStatus.Found) return status;
                    if (match == SliceRules.Match) { state = SliceRules.Match; return ReviewStatus.Found; }
                }
            }
            finally { CloseRows(traversal); }
            traversal = BeginRows(source, 3);
            try
            {
                while (!traversal.Complete)
                {
                    ReviewRow candidate;
                    ReviewStatus status = NextRow(ref traversal, cut, cancellation, out candidate);
                    if (status != ReviewStatus.Found) return status;
                    if (candidate == null || !SliceRules.Names(trigger, candidate.Job)) continue;
                    int match;
                    status = MatchJob(source, filter, candidate.Job, cut, cancellation, out match);
                    if (status != ReviewStatus.Found) return status;
                    if (match == SliceRules.Match) { state = SliceRules.Match; return ReviewStatus.Found; }
                }
            }
            finally { CloseRows(traversal); }
            return ReviewStatus.Found;
        }

        private ReviewStatus MatchIndex(ReviewSource source, ReviewFilter filter, IndexEntry entry,
            MonotonicCut cut, CancellationToken cancellation, out int state)
        {
            state = SliceRules.NoMatch;
            if (entry == null || filter.GapsOnly) return ReviewStatus.Found;
            ItemUseSummary summary = entry.UseSummary;
            if (summary != null && !ReviewBindings.Item(summary.Item, entry.Item)) return ReviewStatus.Unavailable;
            UseSelection uses = SliceRules.StartUses(summary == null ? ItemUseSetStanding.Unknown : summary.Standing);
            if (SliceRules.NeedUses(filter))
            {
                ReviewItemSource origin = source.Final ? new ReviewItemSource(source.Header.Publication) : new ReviewItemSource(source.Inventory.Pin);
                long from = 0;
                bool began = false;
                while (!Ended(cut, cancellation))
                {
                    ReviewItemUsesPage page = KnownItemUsesPage(new ReadReviewItemUsesRequest(source.Binding, origin,
                        entry.Item, from, 1, _limits.MaxPagePayloadBytes, cut), summary, entry.Item, origin, cancellation);
                    if (page.Status == ReviewItemUsesStatus.Missing || page.Status == ReviewItemUsesStatus.Unknown)
                    {
                        if (began) return ReviewStatus.Unavailable;
                        break;
                    }
                    if (page.Status != ReviewItemUsesStatus.Page) return page.Status == ReviewItemUsesStatus.Expired ? ReviewStatus.Expired :
                        page.Status == ReviewItemUsesStatus.Cancelled ? ReviewStatus.Cancelled : ReviewStatus.Unavailable;
                    if (!began) { uses = SliceRules.StartUses(ItemUseSetStanding.Present); began = true; }
                    uses = SliceRules.AccumulateUses(filter, uses, page.ItemUses);
                    if (!page.NextIndex.HasValue) break;
                    if (page.NextIndex.Value <= from) return ReviewStatus.Unavailable;
                    from = page.NextIndex.Value;
                }
                if (Ended(cut, cancellation)) return EndStatus(cut, cancellation);
            }
            bool matching = false;
            if (SliceRules.Set(filter.TriggerIds))
            {
                ReviewTraversal traversal = BeginRows(source, 3);
                try
                {
                    while (!traversal.Complete)
                    {
                        ReviewRow candidate;
                        ReviewStatus status = NextRow(ref traversal, cut, cancellation, out candidate);
                        if (status != ReviewStatus.Found) return status;
                        if (candidate == null || !SliceRules.Pins(candidate.Job, entry.Item)) continue;
                        status = JobMatchesTrigger(source, filter, candidate.Job, cut, cancellation, out matching);
                        if (status != ReviewStatus.Found) return status;
                        if (matching) break;
                    }
                }
                finally { CloseRows(traversal); }
            }
            state = SliceRules.IndexState(filter, !source.Final, entry, uses, matching); return ReviewStatus.Found;
        }

        private ReviewStatus MatchJob(ReviewSource source, ReviewFilter filter, SealedJob job,
            MonotonicCut cut, CancellationToken cancellation, out int state)
        {
            state = SliceRules.NoMatch;
            if (job == null || filter.GapsOnly) return ReviewStatus.Found;
            if (SliceRules.Set(filter.TriggerIds))
            {
                bool related;
                ReviewStatus status = JobMatchesTrigger(source, filter, job, cut, cancellation, out related);
                if (status != ReviewStatus.Found) return status;
                if (related) { state = SliceRules.Match; return ReviewStatus.Found; }
            }
            ReviewTraversal traversal = BeginRows(source, 1);
            try
            {
                while (!traversal.Complete)
                {
                    ReviewRow candidate;
                    ReviewStatus status = NextRow(ref traversal, cut, cancellation, out candidate);
                    if (status != ReviewStatus.Found) return status;
                    if (candidate == null || candidate.Index == null || !SliceRules.Pins(job, candidate.Index.Item)) continue;
                    int match;
                    status = MatchIndex(source, filter, candidate.Index, cut, cancellation, out match);
                    if (status != ReviewStatus.Found) return status;
                    if (match == SliceRules.Match) { state = SliceRules.Match; return ReviewStatus.Found; }
                }
            }
            finally { CloseRows(traversal); }
            return ReviewStatus.Found;
        }
        private ReviewStatus JobMatchesTrigger(ReviewSource source, ReviewFilter filter, SealedJob job,
            MonotonicCut cut, CancellationToken cancellation, out bool related)
        {
            related = job != null && job.Job != null && SliceRules.Contains(filter.TriggerIds, job.Job.TriggerId);
            return related ? ReviewStatus.Found : FindTrigger(source, filter, null, job, null, cut, cancellation, out related);
        }
        private ReviewStatus FindTrigger(ReviewSource source, ReviewFilter filter, CommandReference command, SealedJob job,
            string gap, MonotonicCut cut, CancellationToken cancellation, out bool found)
        {
            found = false;
            ReviewTraversal traversal = BeginRows(source, 2);
            try
            {
                while (!traversal.Complete)
                {
                    ReviewRow candidate;
                    ReviewStatus status = NextRow(ref traversal, cut, cancellation, out candidate);
                    if (status != ReviewStatus.Found) return status;
                    TriggerFact trigger = candidate == null ? null : candidate.Trigger;
                    if (trigger == null || !SliceRules.Contains(filter.TriggerIds, trigger.TriggerId)) continue;
                    found = command != null ? ReviewBindings.Command(trigger.Command, command) : job != null ? SliceRules.Names(trigger, job) :
                        !string.IsNullOrEmpty(gap) && (ReviewBindings.Text(trigger.FootageGapId, gap) || ReviewBindings.Text(trigger.CoverageGapId, gap));
                    if (found) return ReviewStatus.Found;
                }
            }
            finally { CloseRows(traversal); }
            return ReviewStatus.Found;
        }
        private static bool HasBinding(ExecutionBinding binding)
        { return binding != null && binding.Root != null && !string.IsNullOrEmpty(binding.ExecutionId) && !string.IsNullOrEmpty(binding.ActivationId); }

        // [Constraint] account the actual query's copied/sorted references and canonical text before constructing
        //   it. This is caller scratch admission, not an accepted-data/filter-count cap or a CLR measurement claim.
        private static long FilterInputBytes(ReviewFilter filter, string continuation, long room)
        {
            try
            {
                long bytes = checked(8192 + (continuation == null ? 0 : 16L * continuation.Length));
                bytes = checked(bytes + StringListBytes(filter.ProducerIds) + StringListBytes(filter.WindowIds) +
                    StringListBytes(filter.TriggerIds) + StringListBytes(filter.SessionIds));
                bytes = checked(bytes + 256L * (filter.Roles.IsDefault ? 0 : filter.Roles.Length) +
                    256L * (filter.Availability.IsDefault ? 0 : filter.Availability.Length));
                bytes = checked(bytes + (filter.CapturedFrom == null || filter.CapturedFrom.ClockDomain == null ? 0 :
                    16L * filter.CapturedFrom.ClockDomain.Length) + (filter.CapturedTo == null || filter.CapturedTo.ClockDomain == null ? 0 :
                    16L * filter.CapturedTo.ClockDomain.Length));
                return bytes <= room ? bytes : -1;
            }
            catch (OverflowException) { return -1; }
        }
        private static long StringListBytes(ImmutableArray<string> values)
        {
            long bytes = 0;
            if (!values.IsDefault) foreach (string value in values) bytes = checked(bytes + 256 + (value == null ? 0 : 16L * value.Length));
            return bytes;
        }
    }
}
