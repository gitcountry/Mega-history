// ◆ Pure per-row predicates, exact relations and the existing canonical filter digest; no source acquisition.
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
    // [Constraint] conjunction: any known non-match wins, otherwise any unknown excludes/counts the row once.
    //   Use predicates accumulate over the complete same-parent set; relations are supplied by same-source paging.
    internal static class SliceRules
    {
        internal const int Match = 0, NoMatch = 1, Unknown = 2;
        internal static UseSelection StartUses(ItemUseSetStanding standing)
        {
            bool unknown = standing != ItemUseSetStanding.Present;
            return new UseSelection(false, unknown, false, unknown, false, false);
        }

        // [Constraint] each constrained predicate is existential over the COMPLETE same-parent set, independently
        //   of the other predicates. Missing/unknown or malformed role/window knowledge is not a known negative;
        //   one later known match suffices. Empty has no role/window, while no command context remains Unknown.
        internal static UseSelection AccumulateUses(ReviewFilter filter, UseSelection previous,
            ImmutableArray<ItemUse> page)
        {
            bool roleMatch = previous.RoleMatch, roleUnknown = previous.RoleUnknown;
            bool windowMatch = previous.WindowMatch, windowUnknown = previous.WindowUnknown;
            bool context = previous.CommandContext, sequence = previous.SequenceMatch;
            if (page.IsDefault) return new UseSelection(roleMatch, true, windowMatch, true, context, sequence);
            foreach (ItemUse use in page)
            {
                if (use == null) { roleUnknown = windowUnknown = true; continue; }
                bool knownRole = use.Role == ItemRole.VideoInput || use.Role == ItemRole.AdmittedStill ||
                    use.Role == ItemRole.Diagnostic || use.Role == ItemRole.Lifecycle || use.Role == ItemRole.VideoOutput;
                if (!knownRole) roleUnknown = true;
                else if (!filter.Roles.IsDefault)
                    foreach (ItemRole wanted in filter.Roles)
                        if (use.Role == wanted) roleMatch = true;
                if (use.WindowId == null) windowUnknown = true;
                else if (use.WindowId.Length != 0 && Contains(filter.WindowIds, use.WindowId)) windowMatch = true;
                if (use.Command != null)
                {
                    context = true;
                    if (use.Command.Sequence >= filter.FromSequence && use.Command.Sequence <= filter.ToSequence)
                        sequence = true;
                }
            }
            return new UseSelection(roleMatch, roleUnknown, windowMatch, windowUnknown, context, sequence);
        }

        internal static int RoleState(UseSelection uses)
        { return uses.RoleMatch ? Match : uses.RoleUnknown ? Unknown : NoMatch; }
        internal static int WindowState(UseSelection uses)
        { return uses.WindowMatch ? Match : uses.WindowUnknown ? Unknown : NoMatch; }
        internal static int UsesSequenceState(UseSelection uses)
        { return uses.SequenceMatch ? Match : uses.CommandContext ? NoMatch : Unknown; }

        internal static int TimelineState(ReviewFilter filter, TimelineEntry entry, bool namedByMatchingTrigger)
        {
            if (entry == null || filter.GapsOnly || IndexOnly(filter)) return NoMatch;
            CommandFact command = entry.Kind == TimelineEntryKind.Command ? entry.Command : null;
            LifecycleFact fact = entry.Kind == TimelineEntryKind.Lifecycle ? entry.Lifecycle : null;
            CommandReference context = command == null ? (fact == null ? null : fact.Command) :
                command.Admission == null ? null : command.Admission.Reference;
            int state = Set(filter.TriggerIds) ? (command != null && context != null && namedByMatchingTrigger ? Match : NoMatch) : Match;
            if (Narrowed(filter)) state = Combine(state, SequenceState(filter, context));
            if (Set(filter.SessionIds)) state = Combine(state, SessionState(filter, command == null ?
                (fact == null ? null : fact.Session) : CommandSession(command)));
            if (TimeSet(filter)) state = Combine(state, PointState(filter, command == null ?
                (fact == null ? null : fact.Observed) : command.Admission == null ? null : command.Admission.Started));
            return state;
        }
        internal static int IndexState(ReviewFilter filter, bool live, IndexEntry entry, UseSelection uses, bool matchingTrigger)
        {
            if (entry == null || filter.GapsOnly) return NoMatch;
            int state = Match;
            if (Narrowed(filter)) state = Combine(state, UsesSequenceState(uses));
            if (Set(filter.SessionIds)) state = Combine(state, SessionState(filter, entry.Occurrence == null ? null : entry.Occurrence.Session));
            if (TimeSet(filter)) state = Combine(state, PointState(filter, entry.Occurrence == null ? null : entry.Occurrence.Captured));
            if (Set(filter.Roles)) state = Combine(state, RoleState(uses));
            if (Set(filter.ProducerIds)) state = Combine(state, entry.Producer == null ? Unknown :
                Contains(filter.ProducerIds, entry.Producer.ProducerId) ? Match : NoMatch);
            if (Set(filter.Availability)) state = Combine(state, live ? Unknown : ContainsPayload(filter.Availability, entry.Payload) ? Match : NoMatch);
            if (Set(filter.WindowIds)) state = Combine(state, WindowState(uses));
            if (Set(filter.TriggerIds)) state = Combine(state, matchingTrigger ? Match : NoMatch);
            return state;
        }
        internal static int TriggerState(ReviewFilter filter, TriggerFact trigger)
        {
            if (trigger == null || filter.GapsOnly) return NoMatch;
            int state = Set(filter.TriggerIds) ? (Contains(filter.TriggerIds, trigger.TriggerId) ? Match : NoMatch) : Match;
            if (Narrowed(filter)) state = Combine(state, SequenceState(filter, trigger.Command));
            if (Set(filter.SessionIds)) state = Combine(state, Unknown);
            if (TimeSet(filter)) state = Combine(state, PointState(filter, trigger.Observed));
            return state;
        }
        internal static int GapState(ReviewFilter filter, EvidenceGap gap, bool namedByMatchingTrigger)
        {
            if (gap == null || IndexOnly(filter)) return NoMatch;
            int state = Set(filter.TriggerIds) ? (namedByMatchingTrigger ? Match : NoMatch) : Match;
            if (Narrowed(filter) || Set(filter.SessionIds)) state = Combine(state, Unknown);
            if (TimeSet(filter)) state = Combine(state, IntervalState(filter, gap.From, gap.To));
            return state;
        }
        internal static bool Pins(SealedJob job, EvidenceReference item)
        {
            if (job == null || item == null) return false;
            if (ReviewBindings.Item(job.VerifiedOutput, item)) return true;
            if (!job.Windows.IsDefault)
                foreach (JobWindow window in job.Windows)
                    if (window != null && !window.Frames.IsDefault)
                        foreach (JobFrame frame in window.Frames)
                            if (frame != null && ReviewBindings.Item(frame.Item, item)) return true;
            return false;
        }
        internal static bool Names(TriggerFact trigger, SealedJob job)
        {
            if (trigger == null || job == null || job.Job == null) return false;
            if (ReviewBindings.Text(job.Job.TriggerId, trigger.TriggerId)) return true;
            if (!trigger.Jobs.IsDefault)
                foreach (JobRef named in trigger.Jobs)
                    if (ReviewBindings.Job(named, job.Job)) return true;
            return false;
        }
        internal static int Compare(ReviewPosition a, ReviewPosition b)
        {
            int comparison = CompareNumber(a.List, b.List);
            if (comparison == 0) comparison = CompareNumber(a.Revision, b.Revision);
            if (comparison == 0) comparison = CompareNumber(a.Kind, b.Kind);
            return comparison == 0 ? CompareNumber(a.Ordinal, b.Ordinal) : comparison;
        }
        private static int CompareNumber(long a, long b) { return a == b ? 0 : a < b ? -1 : 1; }
        internal static bool IndexOnly(ReviewFilter filter)
        { return Set(filter.Roles) || Set(filter.ProducerIds) || Set(filter.Availability) || Set(filter.WindowIds); }
        internal static bool TriggerIdsOnly(ReviewFilter filter)
        { return Set(filter.TriggerIds) && !filter.GapsOnly && !IndexOnly(filter) && !Narrowed(filter) && !Set(filter.SessionIds) && !TimeSet(filter); }
        internal static bool Narrowed(ReviewFilter filter) { return filter.FromSequence > 0 || filter.ToSequence < long.MaxValue; }
        internal static bool NeedUses(ReviewFilter filter) { return Narrowed(filter) || Set(filter.Roles) || Set(filter.WindowIds); }
        internal static bool Set<T>(ImmutableArray<T> values) { return !values.IsDefault && values.Length != 0; }
        internal static bool Contains(ImmutableArray<string> values, string value)
        {
            if (values.IsDefault) return false;
            foreach (string wanted in values) if (ReviewBindings.Text(wanted, value)) return true;
            return false;
        }
        private static bool ContainsPayload(ImmutableArray<SealedPayload> values, SealedPayload value)
        {
            if (values.IsDefault) return false;
            foreach (SealedPayload wanted in values) if (wanted == value) return true;
            return false;
        }
        private static int Combine(int a, int b) { return a == NoMatch || b == NoMatch ? NoMatch : a == Unknown || b == Unknown ? Unknown : Match; }
        private static bool TimeSet(ReviewFilter filter) { return filter.CapturedFrom != null || filter.CapturedTo != null; }
        private static int SequenceState(ReviewFilter filter, CommandReference command)
        { return command == null ? Unknown : command.Sequence >= filter.FromSequence && command.Sequence <= filter.ToSequence ? Match : NoMatch; }
        private static ObservedSession CommandSession(CommandFact command)
        { return command.Result != null && command.Result.Observations != null ? command.Result.Observations.Session :
            command.Observations == null ? null : command.Observations.Session; }
        private static int SessionState(ReviewFilter filter, ObservedSession session)
        { return session == null || string.IsNullOrEmpty(session.SessionId) ? Unknown : Contains(filter.SessionIds, session.SessionId) ? Match : NoMatch; }
        private static bool SameDomain(ObservationTime point, ObservationTime bound)
        { return !string.IsNullOrEmpty(point.ClockDomain) && !string.IsNullOrEmpty(bound.ClockDomain) && ReviewBindings.Text(point.ClockDomain, bound.ClockDomain); }
        private static int PointState(ReviewFilter filter, ObservationTime point)
        {
            if (point == null) return Unknown;
            int state = Match;
            if (filter.CapturedFrom != null) state = Combine(state, !SameDomain(point, filter.CapturedFrom) ? Unknown : point.ReceiptTick >= filter.CapturedFrom.ReceiptTick ? Match : NoMatch);
            if (filter.CapturedTo != null) state = Combine(state, !SameDomain(point, filter.CapturedTo) ? Unknown : point.ReceiptTick <= filter.CapturedTo.ReceiptTick ? Match : NoMatch);
            return state;
        }
        private static int IntervalState(ReviewFilter filter, ObservationTime from, ObservationTime to)
        {
            if (from == null) return Unknown;
            ObservationTime end = to ?? from;
            int state = Match;
            if (filter.CapturedFrom != null) state = Combine(state, !SameDomain(end, filter.CapturedFrom) ? Unknown : end.ReceiptTick >= filter.CapturedFrom.ReceiptTick ? Match : NoMatch);
            if (filter.CapturedTo != null) state = Combine(state, !SameDomain(from, filter.CapturedTo) ? Unknown : from.ReceiptTick <= filter.CapturedTo.ReceiptTick ? Match : NoMatch);
            return state;
        }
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

    }
}
