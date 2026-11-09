//◆ Scope: Apply source-bound continuation and filter meaning to recorded metadata.
//◆ Best-known arts: pure transformations; immutable selection identity.
//◇ Minimal sufficiency: one exact selector, not a query language or reusable cursor framework.
using System;
using System.Globalization;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    internal static class ReviewSelection
    {
        private const string Version = "rs1";
        private const char Separator = '|';
        private const char Address = ':';
        private const string Absent = "-";

        //◆ BoundInference:
        //◆   From:       A derived row's stream and immutable sequence.
        //◆   Warrants:   Together they identify the row within the bound execution without creating a persisted
        //◆               identity or a window link.
        public static string SourceAddress(int stream, long sequence)
        {
            if (stream < 0 || stream > 1 || sequence < 0) return null;
            return (stream == 0 ? "C" : "E") + Address + Digits(sequence);
        }

        //◆ Invariant:    Trigger rows answer trigger and window dimensions. An applicable unknown is excluded and
        //◆               counted. Inapplicable dimensions leave related context.
        public static bool UnknownTrigger(ReviewFilter filter, TriggerFact trigger)
        {
            if (filter == null || trigger == null) return false;
            return !filter.WindowIds.IsDefaultOrEmpty && trigger.WindowIds.IsDefault;
        }

        public static bool MatchesTrigger(ReviewFilter filter, TriggerFact trigger)
        {
            if (filter == null || trigger == null || UnknownTrigger(filter, trigger)) return false;
            if (!filter.TriggerIds.IsDefaultOrEmpty && !Selects(filter.TriggerIds, trigger.Identity)) return false;
            return filter.WindowIds.IsDefaultOrEmpty || Intersects(filter.WindowIds, trigger.WindowIds);
        }

        public static bool Unknown(ReviewFilter filter, IndexEntry item)
        {
            if (filter == null || item == null) return false;
            if (!filter.Availability.IsDefaultOrEmpty && item.Availability == ArtifactAvailability.Unknown) return true;
            if (!filter.WindowIds.IsDefaultOrEmpty && item.WindowIds.IsDefault) return true;
            if (!filter.TriggerIds.IsDefaultOrEmpty && item.TriggerIds.IsDefault) return true;
            if (!filter.SessionIds.IsDefaultOrEmpty)
            {
                ObservedSession session = item.RawFrame == null ? null : item.RawFrame.Session;
                if (session == null || string.IsNullOrEmpty(session.SessionId)) return true;
            }
            if (filter.RepresentedFrom == null && filter.RepresentedTo == null) return false;
            ObservationTime represented = item.RawFrame == null ? null : item.RawFrame.Represented;
            if (represented == null) return true;
            if (filter.RepresentedFrom != null && !Comparable(filter.RepresentedFrom, represented)) return true;
            return filter.RepresentedTo != null && !Comparable(filter.RepresentedTo, represented);
        }

        //◆ Invariant:    Applicable constraints are conjunctive. The caller counts unknown constrained fields. Source
        //◆               ticks are comparable only in one established clock domain.
        public static bool Matches(ReviewFilter filter, IndexEntry item)
        {
            if (filter == null || item == null || Unknown(filter, item)) return false;
            if (!filter.Roles.IsDefaultOrEmpty && !HoldsRole(filter.Roles, item.Role)) return false;
            if (!filter.Availability.IsDefaultOrEmpty && !HoldsAvailability(filter.Availability, item.Availability)) return false;
            if (!filter.WindowIds.IsDefaultOrEmpty && !Intersects(filter.WindowIds, item.WindowIds)) return false;
            if (!filter.TriggerIds.IsDefaultOrEmpty && !Intersects(filter.TriggerIds, item.TriggerIds)) return false;
            if (!filter.SessionIds.IsDefaultOrEmpty && !Selects(filter.SessionIds, item.RawFrame.Session.SessionId)) return false;
            if (filter.RepresentedFrom == null && filter.RepresentedTo == null) return true;
            ObservationTime represented = item.RawFrame.Represented;
            if (filter.RepresentedFrom != null && represented.SourceTick < filter.RepresentedFrom.SourceTick) return false;
            return filter.RepresentedTo == null || represented.SourceTick <= filter.RepresentedTo.SourceTick;
        }

        //◆ BoundInference:
        //◆   From:       A continuation.
        //◆   Warrants:   It binds the view, exact prefixes and filter, then names a stream, sequence and next
        //◆               within-fact ordinal. It carries no authority or clock.
        public static string EncodeAfter(int view, ReviewSource source, ReviewFilter filter, int stream, long sequence, long ordinal)
        {
            if (source == null || view < 0 || stream < 0 || sequence < 0 || ordinal < 0) return null;
            return Binding(view, source, filter) + Digits((long)stream) + Separator + Digits(sequence) + Separator + Digits(ordinal);
        }

        public static int CursorStart(string after, int view, ReviewSource source, ReviewFilter filter)
        {
            if (string.IsNullOrEmpty(after) || source == null || view < 0) return -1;
            string binding = Binding(view, source, filter);
            if (!after.StartsWith(binding, StringComparison.Ordinal) || after.Length == binding.Length) return -1;
            return binding.Length;
        }

        //◆ Precondition: A cursor position must contain exactly three separated nonnegative integers in stream,
        //◆               sequence and ordinal order.
        public static long CursorField(string after, int start, int field)
        {
            if (string.IsNullOrEmpty(after) || start < 0 || start >= after.Length || field < 0 || field > 2) return -1;
            int at = start;
            for (int skipped = 0; skipped < field; skipped++)
            {
                while (at < after.Length && after[at] != Separator) at++;
                if (at >= after.Length) return -1;
                at++;
            }
            long value = 0;
            int digits = 0;
            while (at < after.Length && after[at] != Separator)
            {
                int digit = after[at] - '0';
                if (digit < 0 || digit > 9) return -1;
                if (value > (long.MaxValue - digit) / 10) return -1;
                value = value * 10 + digit;
                digits++;
                at++;
            }
            if (digits == 0) return -1;
            bool ended = at >= after.Length;
            return field == 2 ? (ended ? value : -1) : (ended ? -1 : value);
        }

        private static bool Comparable(ObservationTime bound, ObservationTime observed)
        {
            return bound.SourceKnown && observed.SourceKnown
                && !string.IsNullOrEmpty(bound.ClockDomain)
                && string.Equals(bound.ClockDomain, observed.ClockDomain);
        }
        private static bool HoldsRole(ImmutableArray<ArtifactRole> wanted, ArtifactRole held)
        {
            for (int i = 0; i < wanted.Length; i++) if (wanted[i] == held) return true;
            return false;
        }
        private static bool HoldsAvailability(ImmutableArray<ArtifactAvailability> wanted, ArtifactAvailability held)
        {
            for (int i = 0; i < wanted.Length; i++) if (wanted[i] == held) return true;
            return false;
        }
        public static bool Selects(ImmutableArray<string> wanted, string value)
        {
            for (int i = 0; i < wanted.Length; i++) if (string.Equals(wanted[i], value)) return true;
            return false;
        }
        private static bool Intersects(ImmutableArray<string> wanted, ImmutableArray<string> held)
        {
            for (int i = 0; i < held.Length; i++) if (Selects(wanted, held[i])) return true;
            return false;
        }

        //◆ Invariant:    Variable-length parts carry their own lengths. The view is bound so a position cannot move to
        //◆               another view.
        private static string Binding(int view, ReviewSource source, ReviewFilter filter)
        {
            return Version + Separator + Digits((long)view) + Separator + (source.Final ? "F" : "L") + Separator
                + Prefix(source.Commands) + Prefix(source.Evidence)
                + (filter == null ? Absent + Separator : Selection(filter)) + "#";
        }

        //◆ Invariant:    A view without a filter encodes no filter.
        private static string Selection(ReviewFilter filter)
        {
            return Digits(filter.FromSequence) + Separator + Digits(filter.ToSequence) + Separator
                + (filter.GapsOnly ? "G" : "A") + Separator
                + Roles(filter.Roles) + Availability(filter.Availability)
                + Ids(filter.WindowIds) + Ids(filter.TriggerIds) + Ids(filter.SessionIds)
                + Moment(filter.RepresentedFrom) + Moment(filter.RepresentedTo);
        }
        private static string Prefix(RecordPrefix prefix)
        {
            if (prefix == null) return Absent + Separator;
            return Field(prefix.SourceId) + Digits((long)prefix.Stream) + Separator
                + Digits(prefix.End) + Separator + Digits(prefix.LastSequence) + Separator
                + Field(prefix.ChainDigest);
        }
        private static string Moment(ObservationTime time)
        {
            if (time == null) return Absent + Separator;
            return Field(time.ClockDomain) + (time.SourceKnown ? "K" : "U") + Separator + Digits(time.SourceTick) + Separator;
        }
        private static string Roles(ImmutableArray<ArtifactRole> values)
        {
            if (values.IsDefault) return Absent + Separator;
            string text = Digits((long)values.Length) + Separator;
            for (int i = 0; i < values.Length; i++) text = text + Digits((long)values[i]) + Separator;
            return text;
        }
        private static string Availability(ImmutableArray<ArtifactAvailability> values)
        {
            if (values.IsDefault) return Absent + Separator;
            string text = Digits((long)values.Length) + Separator;
            for (int i = 0; i < values.Length; i++) text = text + Digits((long)values[i]) + Separator;
            return text;
        }
        private static string Ids(ImmutableArray<string> values)
        {
            if (values.IsDefault) return Absent + Separator;
            string text = Digits((long)values.Length) + Separator;
            for (int i = 0; i < values.Length; i++) text = text + Field(values[i]);
            return text;
        }
        private static string Field(string value)
        {
            if (value == null) return Absent + Separator;
            return Digits((long)value.Length) + Separator + value + Separator;
        }
        private static string Digits(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
