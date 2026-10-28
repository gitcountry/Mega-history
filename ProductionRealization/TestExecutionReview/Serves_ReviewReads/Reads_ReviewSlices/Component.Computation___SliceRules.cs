// ◆ Filters, relates and pages the five review lists into one bounded slice; builds the live lists from snapshots.
using System;
using System.Collections.Immutable;
using System.Globalization;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    // [Constraint] each row is Match, NoMatch (a known non-match, left out silently) or Unknown (a constrained field is
    //   unknown for it: left out and counted in UnknownExcluded); a row with any NoMatch is a NoMatch, else any Unknown
    //   makes it Unknown. The per-list mapping is the ReviewFilter Constraint's table. Jobs are derived (pinning a
    //   returned entry or belonging to a matching trigger) and triggers add those relating to a returned command or
    //   job, over the whole filtered lists, never over one page.
    // [Constraint] paging: one MaxItems bound across Timeline, Index, Triggers, Jobs, Gaps in that order; the
    //   continuation "rr1|<source>|<filter digest>|<list>|<row>" names the next matching row by its unfiltered index,
    //   which stays valid while live lists only append (a row appended to an earlier list than the continuation's is
    //   not revisited). UnknownExcluded counts the rows this page scanned, so pages sum to the whole. A continuation
    //   that is not this format is Malformed; another filter's digest is ForeignFilter; another source (live versus
    //   published, another manifest, another execution) is ForeignSource.
    internal static class SliceRules
    {
        internal enum ContinuationCheck { Fresh, Resume, Malformed, ForeignFilter, ForeignSource }

        private const int Match = 0;
        private const int NoMatch = 1;
        private const int Unknown = 2;
        private const int ListCount = 5;

        internal static string PublishedSource(string manifestDigest)
        {
            return "F:" + manifestDigest;
        }

        // [Constraint] a live continuation names its execution (the execution and activation ids, digested so the token
        //   stays "|"-separated), so a continuation of one execution is ForeignSource for another.
        internal static string LiveSource(ExecutionBinding binding)
        {
            return "L:" + ValueDigest.Of(ImmutableArray.Create("live-source-1", binding.ExecutionId, binding.ActivationId));
        }

        internal static ImmutableArray<TimelineEntry> LiveTimeline(ImmutableArray<CommandFact> commands, ImmutableArray<LifecycleFact> events)
        {
            int commandCount = commands.IsDefault ? 0 : commands.Length;
            int eventCount = events.IsDefault ? 0 : events.Length;
            int[] commandOrder = Ordered(commandCount, commands, events, true);
            int[] eventOrder = Ordered(eventCount, commands, events, false);
            var timeline = new TimelineEntry[commandCount + eventCount];
            int c = 0;
            int e = 0;
            for (int t = 0; t < timeline.Length; t++)
            {
                bool takeCommand = e == eventCount || (c < commandCount && commands[commandOrder[c]].Admission.Revision <= events[eventOrder[e]].Revision);
                timeline[t] = takeCommand ? new TimelineEntry(TimelineEntryKind.Command, commands[commandOrder[c++]], null) : new TimelineEntry(TimelineEntryKind.Lifecycle, null, events[eventOrder[e++]]);
            }
            return ImmutableArray.Create(timeline);
        }

        // [Constraint] a stable insertion order by the writer-stamped revision (a command's Admission.Revision, a
        //   fact's own Revision), as the published foundation orders them; equal keys keep their record order.
        private static int[] Ordered(int count, ImmutableArray<CommandFact> commands, ImmutableArray<LifecycleFact> events, bool ofCommands)
        {
            var order = new int[count];
            for (int i = 0; i < count; i++)
            {
                long key = ofCommands ? commands[i].Admission.Revision : events[i].Revision;
                int at = i;
                while (at > 0 && (ofCommands ? commands[order[at - 1]].Admission.Revision : events[order[at - 1]].Revision) > key)
                {
                    order[at] = order[at - 1];
                    at--;
                }
                order[at] = i;
            }
            return order;
        }

        // [Constraint] live entries carry Payload Retired when deletion is established and Present otherwise, which
        //   means only "not retired", never a sealed verification; ReviewCopy is false. The slice says so by Final
        //   false, and the Availability constraint treats a live entry's availability as Unknown.
        internal static ImmutableArray<IndexEntry> LiveIndex(ImmutableArray<ItemSummary> items)
        {
            int count = items.IsDefault ? 0 : items.Length;
            var index = new IndexEntry[count];
            for (int i = 0; i < count; i++)
            {
                ItemSummary item = items[i];
                index[i] = new IndexEntry(item.Item, item.Producer, item.Occurrence, item.Uses, item.DeletionEstablished ? SealedPayload.Retired : SealedPayload.Present, false);
            }
            return ImmutableArray.Create(index);
        }

        // [Constraint] the live view maps each JobSummary's own bounded attempt summary through unchanged, including a
        //   null one; it reads no other source for it and never substitutes a zero summary.
        internal static ImmutableArray<SealedJob> LiveJobs(ImmutableArray<JobSummary> jobs)
        {
            int count = jobs.IsDefault ? 0 : jobs.Length;
            var sealedJobs = new SealedJob[count];
            for (int i = 0; i < count; i++)
            {
                JobSummary job = jobs[i];
                sealedJobs[i] = new SealedJob(job.Job, job.Producer, job.TriggerClass, job.Disposition, job.VerifiedOutput, job.Failure, job.Windows, job.Attempts);
            }
            return ImmutableArray.Create(sealedJobs);
        }

        // [Constraint] the canonical filter: each field in a fixed order, a null or empty list and a null time as the
        //   same "unconstrained" text, list members sorted ordinally, so the same selection always has one digest.
        internal static string FilterDigest(ReviewFilter filter)
        {
            var parts = new string[12];
            parts[0] = "review-filter-1";
            parts[1] = Text(filter.FromSequence);
            parts[2] = Text(filter.ToSequence);
            parts[3] = Joined(RoleNames(filter.Roles));
            parts[4] = filter.GapsOnly ? "gaps-only" : "all";
            parts[5] = TimeText(filter.CapturedFrom);
            parts[6] = TimeText(filter.CapturedTo);
            parts[7] = Joined(Copy(filter.ProducerIds));
            parts[8] = Joined(AvailabilityNames(filter.Availability));
            parts[9] = Joined(Copy(filter.WindowIds));
            parts[10] = Joined(Copy(filter.TriggerIds));
            parts[11] = Joined(Copy(filter.SessionIds));
            return ValueDigest.Of(ImmutableArray.Create(parts));
        }

        internal static ContinuationCheck Check(string continuation, string source, string filterDigest)
        {
            if (string.IsNullOrEmpty(continuation)) return ContinuationCheck.Fresh;
            string[] fields = Split(continuation);
            if (fields == null || fields.Length != 5 || !string.Equals(fields[0], "rr1")) return ContinuationCheck.Malformed;
            long parsedList = Natural(fields[3]);
            long parsedRow = Natural(fields[4]);
            if (parsedList < 0 || parsedRow < 0 || parsedList >= ListCount || parsedRow > int.MaxValue) return ContinuationCheck.Malformed;
            if (!string.Equals(fields[2], filterDigest)) return ContinuationCheck.ForeignFilter;
            if (!string.Equals(fields[1], source)) return ContinuationCheck.ForeignSource;
            return ContinuationCheck.Resume;
        }

        // [Constraint] the list and unfiltered row a continuation Check answered Resume for; 0 for a fresh slice.
        internal static int ResumeList(string continuation)
        {
            return string.IsNullOrEmpty(continuation) ? 0 : (int)Natural(Split(continuation)[3]);
        }

        internal static int ResumeRow(string continuation)
        {
            return string.IsNullOrEmpty(continuation) ? 0 : (int)Natural(Split(continuation)[4]);
        }

        internal static ReviewSlice Slice(ReviewStatus status, bool final, string source, string filterDigest, ReviewFilter filter, int maxItems, int fromList, int fromRow,
            ImmutableArray<TimelineEntry> timeline, ImmutableArray<IndexEntry> index, ImmutableArray<SealedJob> jobs, ImmutableArray<TriggerFact> triggers, ImmutableArray<EvidenceGap> gaps)
        {
            int[] timelineState = TimelineStates(filter, timeline, triggers);
            int[] indexState = IndexStates(filter, !final, index, jobs, triggers);
            int[] jobState = JobStates(filter, jobs, index, indexState, triggers);
            int[] triggerState = TriggerStates(filter, triggers, timeline, timelineState, jobs, jobState);
            int[] gapState = GapStates(filter, gaps, triggers);
            int[][] states = { timelineState, indexState, triggerState, jobState, gapState };

            var offsets = new int[ListCount + 1];
            for (int l = 0; l < ListCount; l++) offsets[l + 1] = offsets[l] + states[l].Length;
            var taken = new bool[offsets[ListCount]];
            int count = 0;
            int unknown = 0;
            string next = null;
            for (int l = fromList; l < ListCount && next == null; l++)
            {
                for (int r = l == fromList ? fromRow : 0; r < states[l].Length; r++)
                {
                    if (states[l][r] == Unknown) { unknown++; continue; }
                    if (states[l][r] != Match) continue;
                    if (count == maxItems)
                    {
                        next = "rr1|" + source + "|" + filterDigest + "|" + Text(l) + "|" + Text(r);
                        break;
                    }
                    taken[offsets[l] + r] = true;
                    count++;
                }
            }
            return new ReviewSlice(status, filter, final, Taken(timeline, taken, offsets[0]), Taken(index, taken, offsets[1]), Taken(jobs, taken, offsets[3]), Taken(triggers, taken, offsets[2]), Taken(gaps, taken, offsets[4]), unknown, next);
        }

        private static int[] TimelineStates(ReviewFilter filter, ImmutableArray<TimelineEntry> timeline, ImmutableArray<TriggerFact> triggers)
        {
            int count = timeline.IsDefault ? 0 : timeline.Length;
            var state = new int[count];
            bool excluded = filter.GapsOnly || IndexOnly(filter);
            for (int i = 0; i < count; i++)
            {
                TimelineEntry entry = timeline[i];
                if (excluded || entry == null) { state[i] = NoMatch; continue; }
                CommandFact command = entry.Kind == TimelineEntryKind.Command ? entry.Command : null;
                LifecycleFact fact = entry.Kind == TimelineEntryKind.Lifecycle ? entry.Lifecycle : null;
                CommandReference context = command != null ? (command.Admission == null ? null : command.Admission.Reference) : fact == null ? null : fact.Command;
                int s = Match;
                if (Set(filter.TriggerIds)) s = Combine(s, command != null && context != null && TriggerNamesCommand(filter, triggers, context) ? Match : NoMatch);
                if (Narrowed(filter)) s = Combine(s, SequenceState(filter, context));
                if (Set(filter.SessionIds)) s = Combine(s, SessionState(filter, command != null ? CommandSession(command) : fact == null ? null : fact.Session));
                if (TimeSet(filter)) s = Combine(s, PointState(filter, command != null ? (command.Admission == null ? null : command.Admission.Started) : fact == null ? null : fact.Observed));
                state[i] = s;
            }
            return state;
        }

        private static int[] IndexStates(ReviewFilter filter, bool live, ImmutableArray<IndexEntry> index, ImmutableArray<SealedJob> jobs, ImmutableArray<TriggerFact> triggers)
        {
            int count = index.IsDefault ? 0 : index.Length;
            var state = new int[count];
            for (int i = 0; i < count; i++)
            {
                IndexEntry entry = index[i];
                if (filter.GapsOnly || entry == null) { state[i] = NoMatch; continue; }
                int s = Match;
                if (Narrowed(filter)) s = Combine(s, UsesSequenceState(filter, entry.Uses));
                if (Set(filter.SessionIds)) s = Combine(s, SessionState(filter, entry.Occurrence == null ? null : entry.Occurrence.Session));
                if (TimeSet(filter)) s = Combine(s, PointState(filter, entry.Occurrence == null ? null : entry.Occurrence.Captured));
                if (Set(filter.Roles)) s = Combine(s, RoleState(filter, entry.Uses));
                if (Set(filter.ProducerIds)) s = Combine(s, entry.Producer == null ? Unknown : Contains(filter.ProducerIds, entry.Producer.ProducerId) ? Match : NoMatch);
                if (Set(filter.Availability)) s = Combine(s, AvailabilityState(filter, entry, live));
                if (Set(filter.WindowIds)) s = Combine(s, WindowState(filter, entry.Uses));
                if (Set(filter.TriggerIds)) s = Combine(s, PinnedByMatchingTrigger(filter, entry.Item, jobs, triggers) ? Match : NoMatch);
                state[i] = s;
            }
            return state;
        }

        private static int[] JobStates(ReviewFilter filter, ImmutableArray<SealedJob> jobs, ImmutableArray<IndexEntry> index, int[] indexState, ImmutableArray<TriggerFact> triggers)
        {
            int count = jobs.IsDefault ? 0 : jobs.Length;
            var state = new int[count];
            for (int i = 0; i < count; i++)
            {
                SealedJob job = jobs[i];
                bool related = false;
                if (job != null && !filter.GapsOnly)
                {
                    if (Set(filter.TriggerIds)) related = JobOfMatchingTrigger(filter, job, triggers);
                    for (int e = 0; e < indexState.Length && !related; e++)
                        if (indexState[e] == Match && Pins(job, index[e].Item)) related = true;
                }
                state[i] = related ? Match : NoMatch;
            }
            return state;
        }

        private static int[] TriggerStates(ReviewFilter filter, ImmutableArray<TriggerFact> triggers, ImmutableArray<TimelineEntry> timeline, int[] timelineState, ImmutableArray<SealedJob> jobs, int[] jobState)
        {
            int count = triggers.IsDefault ? 0 : triggers.Length;
            var state = new int[count];
            for (int i = 0; i < count; i++)
            {
                TriggerFact trigger = triggers[i];
                if (filter.GapsOnly || trigger == null) { state[i] = NoMatch; continue; }
                int s;
                if (Set(filter.TriggerIds)) s = Contains(filter.TriggerIds, trigger.TriggerId) ? Match : NoMatch;
                else if (IndexOnly(filter)) s = NoMatch;
                else
                {
                    s = Match;
                    if (Narrowed(filter)) s = Combine(s, SequenceState(filter, trigger.Command));
                    if (Set(filter.SessionIds)) s = Combine(s, Unknown);
                    if (TimeSet(filter)) s = Combine(s, PointState(filter, trigger.Observed));
                }
                if (s != Match && !Set(filter.TriggerIds) && RelatesToReturned(trigger, timeline, timelineState, jobs, jobState)) s = Match;
                state[i] = s;
            }
            return state;
        }

        private static int[] GapStates(ReviewFilter filter, ImmutableArray<EvidenceGap> gaps, ImmutableArray<TriggerFact> triggers)
        {
            int count = gaps.IsDefault ? 0 : gaps.Length;
            var state = new int[count];
            for (int i = 0; i < count; i++)
            {
                EvidenceGap gap = gaps[i];
                if (gap == null || IndexOnly(filter)) { state[i] = NoMatch; continue; }
                int s = Match;
                if (Set(filter.TriggerIds)) s = Combine(s, GapOfMatchingTrigger(filter, gap.GapId, triggers) ? Match : NoMatch);
                if (Narrowed(filter)) s = Combine(s, Unknown);
                if (Set(filter.SessionIds)) s = Combine(s, Unknown);
                if (TimeSet(filter)) s = Combine(s, IntervalState(filter, gap.From, gap.To));
                state[i] = s;
            }
            return state;
        }

        private static int Combine(int current, int next)
        {
            if (current == NoMatch || next == NoMatch) return NoMatch;
            if (current == Unknown || next == Unknown) return Unknown;
            return Match;
        }

        private static bool IndexOnly(ReviewFilter filter)
        {
            return Set(filter.Roles) || Set(filter.ProducerIds) || Set(filter.Availability) || Set(filter.WindowIds);
        }

        private static bool Narrowed(ReviewFilter filter)
        {
            return filter.FromSequence > 0 || filter.ToSequence < long.MaxValue;
        }

        private static bool TimeSet(ReviewFilter filter)
        {
            return filter.CapturedFrom != null || filter.CapturedTo != null;
        }

        private static bool Set(ImmutableArray<string> values) { return !values.IsDefault && values.Length > 0; }
        private static bool Set(ImmutableArray<ItemRole> values) { return !values.IsDefault && values.Length > 0; }
        private static bool Set(ImmutableArray<SealedPayload> values) { return !values.IsDefault && values.Length > 0; }

        private static int SequenceState(ReviewFilter filter, CommandReference context)
        {
            if (context == null) return Unknown;
            return context.Sequence >= filter.FromSequence && context.Sequence <= filter.ToSequence ? Match : NoMatch;
        }

        private static int UsesSequenceState(ReviewFilter filter, ImmutableArray<ItemUse> uses)
        {
            bool anyContext = false;
            if (!uses.IsDefault)
                foreach (ItemUse use in uses)
                {
                    if (use == null || use.Command == null) continue;
                    anyContext = true;
                    if (SequenceState(filter, use.Command) == Match) return Match;
                }
            return anyContext ? NoMatch : Unknown;
        }

        private static ObservedSession CommandSession(CommandFact command)
        {
            if (command.Result != null && command.Result.Observations != null) return command.Result.Observations.Session;
            return command.Observations == null ? null : command.Observations.Session;
        }

        private static int SessionState(ReviewFilter filter, ObservedSession session)
        {
            if (session == null || string.IsNullOrEmpty(session.SessionId)) return Unknown;
            return Contains(filter.SessionIds, session.SessionId) ? Match : NoMatch;
        }

        // [Constraint] the row's represented point (ReceiptTick) against each set bound's ReceiptTick, only within one
        //   non-empty clock domain; no point, another domain or a bound of unestablished domain is Unknown.
        private static int PointState(ReviewFilter filter, ObservationTime point)
        {
            if (point == null) return Unknown;
            int s = Match;
            if (filter.CapturedFrom != null) s = Combine(s, !SameDomain(point, filter.CapturedFrom) ? Unknown : point.ReceiptTick >= filter.CapturedFrom.ReceiptTick ? Match : NoMatch);
            if (filter.CapturedTo != null) s = Combine(s, !SameDomain(point, filter.CapturedTo) ? Unknown : point.ReceiptTick <= filter.CapturedTo.ReceiptTick ? Match : NoMatch);
            return s;
        }

        // [Constraint] a gap's interval From..To (To absent: the point From) overlaps the bounds.
        private static int IntervalState(ReviewFilter filter, ObservationTime from, ObservationTime to)
        {
            if (from == null) return Unknown;
            ObservationTime end = to ?? from;
            int s = Match;
            if (filter.CapturedFrom != null) s = Combine(s, !SameDomain(end, filter.CapturedFrom) ? Unknown : end.ReceiptTick >= filter.CapturedFrom.ReceiptTick ? Match : NoMatch);
            if (filter.CapturedTo != null) s = Combine(s, !SameDomain(from, filter.CapturedTo) ? Unknown : from.ReceiptTick <= filter.CapturedTo.ReceiptTick ? Match : NoMatch);
            return s;
        }

        private static bool SameDomain(ObservationTime point, ObservationTime bound)
        {
            return !string.IsNullOrEmpty(bound.ClockDomain) && !string.IsNullOrEmpty(point.ClockDomain) && string.Equals(point.ClockDomain, bound.ClockDomain);
        }

        private static int RoleState(ReviewFilter filter, ImmutableArray<ItemUse> uses)
        {
            if (uses.IsDefault || uses.Length == 0) return Unknown;
            foreach (ItemUse use in uses)
                if (use != null)
                    foreach (ItemRole role in filter.Roles)
                        if (use.Role == role) return Match;
            return NoMatch;
        }

        private static int AvailabilityState(ReviewFilter filter, IndexEntry entry, bool live)
        {
            if (live) return Unknown;
            foreach (SealedPayload payload in filter.Availability)
                if (entry.Payload == payload) return Match;
            return NoMatch;
        }

        private static int WindowState(ReviewFilter filter, ImmutableArray<ItemUse> uses)
        {
            if (!uses.IsDefault)
                foreach (ItemUse use in uses)
                    if (use != null && !string.IsNullOrEmpty(use.WindowId) && Contains(filter.WindowIds, use.WindowId)) return Match;
            return NoMatch;
        }

        private static bool TriggerNamesCommand(ReviewFilter filter, ImmutableArray<TriggerFact> triggers, CommandReference command)
        {
            if (triggers.IsDefault) return false;
            foreach (TriggerFact trigger in triggers)
                if (trigger != null && Contains(filter.TriggerIds, trigger.TriggerId) && SameCommand(trigger.Command, command)) return true;
            return false;
        }

        private static bool PinnedByMatchingTrigger(ReviewFilter filter, EvidenceReference item, ImmutableArray<SealedJob> jobs, ImmutableArray<TriggerFact> triggers)
        {
            if (jobs.IsDefault) return false;
            foreach (SealedJob job in jobs)
                if (job != null && JobOfMatchingTrigger(filter, job, triggers) && Pins(job, item)) return true;
            return false;
        }

        private static bool JobOfMatchingTrigger(ReviewFilter filter, SealedJob job, ImmutableArray<TriggerFact> triggers)
        {
            if (job.Job == null) return false;
            if (Contains(filter.TriggerIds, job.Job.TriggerId)) return true;
            if (triggers.IsDefault) return false;
            foreach (TriggerFact trigger in triggers)
                if (trigger != null && Contains(filter.TriggerIds, trigger.TriggerId) && !trigger.Jobs.IsDefault)
                    foreach (JobRef named in trigger.Jobs)
                        if (named != null && string.Equals(named.JobId, job.Job.JobId)) return true;
            return false;
        }

        private static bool GapOfMatchingTrigger(ReviewFilter filter, string gapId, ImmutableArray<TriggerFact> triggers)
        {
            if (triggers.IsDefault || string.IsNullOrEmpty(gapId)) return false;
            foreach (TriggerFact trigger in triggers)
                if (trigger != null && Contains(filter.TriggerIds, trigger.TriggerId) && (string.Equals(trigger.FootageGapId, gapId) || string.Equals(trigger.CoverageGapId, gapId))) return true;
            return false;
        }

        private static bool RelatesToReturned(TriggerFact trigger, ImmutableArray<TimelineEntry> timeline, int[] timelineState, ImmutableArray<SealedJob> jobs, int[] jobState)
        {
            for (int t = 0; t < timelineState.Length; t++)
                if (timelineState[t] == Match && timeline[t].Kind == TimelineEntryKind.Command && timeline[t].Command != null && timeline[t].Command.Admission != null && SameCommand(trigger.Command, timeline[t].Command.Admission.Reference)) return true;
            for (int j = 0; j < jobState.Length; j++)
            {
                if (jobState[j] != Match || jobs[j].Job == null) continue;
                if (string.Equals(jobs[j].Job.TriggerId, trigger.TriggerId)) return true;
                if (!trigger.Jobs.IsDefault)
                    foreach (JobRef named in trigger.Jobs)
                        if (named != null && string.Equals(named.JobId, jobs[j].Job.JobId)) return true;
            }
            return false;
        }

        private static bool Pins(SealedJob job, EvidenceReference item)
        {
            if (item == null) return false;
            if (SameItem(job.VerifiedOutput, item)) return true;
            if (job.Windows.IsDefault) return false;
            foreach (JobWindow window in job.Windows)
                if (window != null && !window.Frames.IsDefault)
                    foreach (JobFrame frame in window.Frames)
                        if (frame != null && SameItem(frame.Item, item)) return true;
            return false;
        }

        private static bool SameItem(EvidenceReference a, EvidenceReference b)
        {
            if (a == null || b == null) return false;
            return string.Equals(a.ItemId, b.ItemId) && a.InventoryRevision == b.InventoryRevision && string.Equals(a.Sha256, b.Sha256);
        }

        private static bool SameCommand(CommandReference a, CommandReference b)
        {
            if (a == null || b == null) return false;
            return string.Equals(a.AdmissionId, b.AdmissionId);
        }

        private static bool Contains(ImmutableArray<string> values, string value)
        {
            if (values.IsDefault || value == null) return false;
            foreach (string candidate in values)
                if (string.Equals(candidate, value)) return true;
            return false;
        }

        private static ImmutableArray<T> Taken<T>(ImmutableArray<T> rows, bool[] taken, int offset)
        {
            int length = rows.IsDefault ? 0 : rows.Length;
            int count = 0;
            for (int i = 0; i < length; i++) if (taken[offset + i]) count++;
            var kept = new T[count];
            int at = 0;
            for (int i = 0; i < length; i++) if (taken[offset + i]) kept[at++] = rows[i];
            return ImmutableArray.Create(kept);
        }

        private static string Text(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static string TimeText(ObservationTime time)
        {
            if (time == null) return "unconstrained";
            return (time.ClockDomain ?? "") + "@" + Text(time.ReceiptTick);
        }

        private static string[] Copy(ImmutableArray<string> values)
        {
            int count = values.IsDefault ? 0 : values.Length;
            var copy = new string[count];
            for (int i = 0; i < count; i++) copy[i] = values[i] ?? "";
            return copy;
        }

        private static string[] RoleNames(ImmutableArray<ItemRole> roles)
        {
            int count = roles.IsDefault ? 0 : roles.Length;
            var names = new string[count];
            for (int i = 0; i < count; i++) names[i] = Text((long)roles[i]);
            return names;
        }

        private static string[] AvailabilityNames(ImmutableArray<SealedPayload> availability)
        {
            int count = availability.IsDefault ? 0 : availability.Length;
            var names = new string[count];
            for (int i = 0; i < count; i++) names[i] = Text((long)availability[i]);
            return names;
        }

        private static string Joined(string[] given)
        {
            if (given.Length == 0) return "unconstrained";
            var values = new string[given.Length];
            for (int i = 0; i < given.Length; i++)
            {
                string value = given[i];
                int at = i;
                while (at > 0 && Ordinal(values[at - 1], value) > 0) { values[at] = values[at - 1]; at--; }
                values[at] = value;
            }
            string joined = "";
            for (int i = 0; i < values.Length; i++) joined += Text(values[i].Length) + ":" + values[i] + ";";
            return joined;
        }

        private static int Ordinal(string a, string b)
        {
            int shorter = Math.Min(a.Length, b.Length);
            for (int i = 0; i < shorter; i++)
                if (a[i] != b[i]) return a[i] < b[i] ? -1 : 1;
            return a.Length == b.Length ? 0 : a.Length < b.Length ? -1 : 1;
        }

        private static string[] Split(string text)
        {
            int parts = 1;
            for (int i = 0; i < text.Length; i++) if (text[i] == '|') parts++;
            if (parts != 5) return null;
            var fields = new string[parts];
            int start = 0;
            int field = 0;
            for (int i = 0; i <= text.Length; i++)
            {
                if (i < text.Length && text[i] != '|') continue;
                var chars = new char[i - start];
                for (int c = 0; c < chars.Length; c++) chars[c] = text[start + c];
                fields[field++] = new string(chars);
                start = i + 1;
            }
            return fields;
        }

        private static long Natural(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > 10) return -1;
            long value = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] < '0' || text[i] > '9') return -1;
                value = value * 10 + (text[i] - '0');
            }
            return value;
        }
    }
}
