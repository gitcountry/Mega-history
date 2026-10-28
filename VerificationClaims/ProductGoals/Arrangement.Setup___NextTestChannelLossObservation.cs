// ◆ Reads one U06 channel-loss case's lifecycle facts out of the shipping offline review text and judges the
//   conservative loss-observation bracket under the shipping ObservedOrder, keeping every unresolved ordering
//   unresolved.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] Public durable reads only, as the shipping offline review command renders them. This reads the
    //   record's own published text; it repairs nothing, retries nothing into a different answer and never reads a
    //   fact into existence: a missing fact stays missing and an unestablished ordering stays unestablished. It makes
    //   no claim about what a private latch returned or when it returned, which source and the existing controlled
    //   Unit proofs own.
    // [Constraint] The rows view writes every timeline entry with its own "timeline " prefix and then the entry's own
    //   kind prefix, so a lifecycle entry's line begins "timeline lifecycle " and continues IDENTITY KIND revision N
    //   observed NINE-OBSERVATION-FIELDS, then the lifecycle fact's own fields beginning at " identity ". The
    //   identity in the prefix is written raw and the quoted one belongs to those later fields. The clock domain is
    //   the first observation field and is also written raw, so it may hold spaces; every later field cannot. A
    //   reader therefore anchors on " observed " and " identity " and takes the LAST eight tokens between them as the
    //   fields after the domain, exactly as that rendering declares.
    internal static class NextTestChannelLossObservation
    {
        internal const string Established = "established";
        private const string LifecyclePrefix = "timeline lifecycle ";
        private const string ObservedAt = " observed ";
        private const string IdentityAt = " identity ";
        private const int InstantLength = 33;

        // [Constraint] The one published lifecycle line of this kind, or null. Two lines of a kind refuse rather than
        //   letting a caller pick one, and a line that does not carry the rendering's own prefix is not read at all.
        internal static string LifecycleLine(string rows, string kind)
        {
            string marker = " " + kind + " revision ";
            string found = null;
            foreach (string line in rows.Split(new[] { "\r\n" }, StringSplitOptions.None))
            {
                if (!line.StartsWith(LifecyclePrefix, StringComparison.Ordinal) || line.IndexOf(marker, StringComparison.Ordinal) < 0) continue;
                if (found != null) throw new InvalidDataException("the public rows view holds more than one " + kind + " lifecycle line");
                found = line;
            }
            return found;
        }

        // [Constraint] The value of one single-token field of a rendered lifecycle line, by its exact name.
        internal static string Field(string line, string name)
        {
            string marker = " " + name + " ";
            int at = line.IndexOf(marker, StringComparison.Ordinal);
            if (at < 0) throw new InvalidDataException("the lifecycle line has no " + name + " field: " + line);
            int start = at + marker.Length;
            int end = line.IndexOf(' ', start);
            return end < 0 ? line.Substring(start) : line.Substring(start, end - start);
        }

        // [Constraint] The rendered observation of a lifecycle line, rebuilt into the shipping ObservationTime so
        //   the shipping ObservedOrder can judge it. "none" stays null, and any field the rendering did not write
        //   exactly refuses rather than defaulting.
        internal static ObservationTime Observation(string line)
        {
            int start = line.IndexOf(ObservedAt, StringComparison.Ordinal);
            int end = line.IndexOf(IdentityAt, StringComparison.Ordinal);
            if (start < 0 || end <= start) throw new InvalidDataException("the lifecycle line has no rendered observation: " + line);
            string segment = line.Substring(start + ObservedAt.Length, end - start - ObservedAt.Length);
            if (segment == "none") return null;
            string[] parts = segment.Split(' ');
            if (parts.Length < 9) throw new InvalidDataException("the rendered observation has " + parts.Length.ToString(CultureInfo.InvariantCulture) + " fields: " + segment);
            int at = parts.Length - 8;
            string domain = string.Join(" ", parts, 0, at);
            bool known;
            if (parts[at] == "true") known = true;
            else if (parts[at] == "false") known = false;
            else throw new InvalidDataException("the rendered observation's source-known field is " + parts[at]);
            long sourceTick = Signed(parts[at + 1], "source tick");
            long receiptTick = Signed(parts[at + 2], "receipt tick");
            Disposition disposition = Named(parts[at + 3]);
            DateTimeOffset before = Instant(parts[at + 4]);
            DateTimeOffset after = Instant(parts[at + 5]);
            TimeShape shape;
            if (parts[at + 6] == "Point") shape = TimeShape.Point;
            else if (parts[at + 6] == "Interval") shape = TimeShape.Interval;
            else throw new InvalidDataException("the rendered observation's shape field is " + parts[at + 6]);
            long precision = Signed(parts[at + 7], "precision ticks");
            return new ObservationTime(domain, known, sourceTick, receiptTick, disposition, before, after, shape, new TimeSpan(precision));
        }

        // [Constraint] Strictly post-break < retained loss observation < pre-native-release, judged only by the
        //   shipping ObservedOrder over valid disjoint source UTC intervals, as its existing semantics define them.
        //   Any Unordered leg, an observation that is not Observed, an invalid interval, or intervals that touch or
        //   overlap leaves the bracket unresolved with its exact reason. Unresolved is never read as a pass, and no
        //   raw cross-domain tick is ever compared to close the gap. An established bracket says that the host's loss
        //   callback sampled its own clock while this parent's hold existed; it does NOT say that ObserveBoundary
        //   returned Recorded, or finished its latch, before the release.
        internal static string Bracket(ObservationTime postBreak, ObservationTime observed, ObservationTime preRelease)
        {
            if (observed == null) return "unresolved: the published delivery fact carries no observation";
            if (observed.UtcDisposition != Disposition.Observed) return "unresolved: the retained loss observation's UTC is " + observed.UtcDisposition;
            if (observed.UtcBefore > observed.UtcAfter) return "unresolved: the retained loss observation's UTC interval is not valid";
            OccurrenceOrder before = ObservedOrder.Compare(postBreak, observed);
            if (before != OccurrenceOrder.Before) return "unresolved: post-break to retained loss observation is " + before;
            OccurrenceOrder after = ObservedOrder.Compare(observed, preRelease);
            if (after != OccurrenceOrder.Before) return "unresolved: retained loss observation to pre-release is " + after;
            return Established;
        }

        internal static string Describe(ObservationTime time)
        {
            if (time == null) return "none";
            return "( domain " + (string.IsNullOrEmpty(time.ClockDomain) ? "~" : time.ClockDomain)
                + " source-known " + (time.SourceKnown ? "true" : "false")
                + " utc " + time.UtcDisposition + " [" + time.UtcBefore.UtcTicks.ToString(CultureInfo.InvariantCulture)
                + " .. " + time.UtcAfter.UtcTicks.ToString(CultureInfo.InvariantCulture) + "] utc-ticks"
                + " shape " + time.Shape + " precision-ticks " + time.Precision.Ticks.ToString(CultureInfo.InvariantCulture) + " )";
        }

        private static Disposition Named(string text)
        {
            if (text == "Observed") return Disposition.Observed;
            if (text == "Absent") return Disposition.Absent;
            if (text == "Unavailable") return Disposition.Unavailable;
            throw new InvalidDataException("the rendered observation's UTC disposition field is " + text);
        }

        private static long Signed(string text, string what)
        {
            long value;
            if (!long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value))
                throw new InvalidDataException("the rendered observation's " + what + " field is " + text);
            return value;
        }

        // [Constraint] Exactly the fixed instant layout the review text writes, read back by position:
        //   yyyy-MM-ddTHH:mm:ss.fffffff then a signed HH:mm offset, 33 characters, no culture or format provider in
        //   play. Any other text refuses rather than being coerced.
        private static DateTimeOffset Instant(string text)
        {
            if (text == null || text.Length != InstantLength || text[4] != '-' || text[7] != '-' || text[10] != 'T'
                || text[13] != ':' || text[16] != ':' || text[19] != '.' || (text[27] != '+' && text[27] != '-') || text[30] != ':')
                throw new InvalidDataException("the rendered observation holds no fixed-layout instant: " + text);
            int year = Digits(text, 0, 4), month = Digits(text, 5, 2), day = Digits(text, 8, 2);
            int hour = Digits(text, 11, 2), minute = Digits(text, 14, 2), second = Digits(text, 17, 2);
            int fraction = Digits(text, 20, 7), offsetHours = Digits(text, 28, 2), offsetMinutes = Digits(text, 31, 2);
            var offset = new TimeSpan(offsetHours, offsetMinutes, 0);
            if (text[27] == '-') offset = offset.Negate();
            return new DateTimeOffset(year, month, day, hour, minute, second, offset).AddTicks(fraction);
        }

        private static int Digits(string text, int at, int length)
        {
            int value = 0;
            for (int i = at; i < at + length; i++)
            {
                if (text[i] < '0' || text[i] > '9') throw new InvalidDataException("the rendered instant holds a non-digit at " + i.ToString(CultureInfo.InvariantCulture) + ": " + text);
                value = value * 10 + (text[i] - '0');
            }
            return value;
        }

        // [Constraint] Every rendered lifecycle line, so a failure message carries the whole published timeline
        //   rather than only the fact the assertion looked for.
        internal static string DescribeLifecycle(string rows)
        {
            var lines = new List<string>();
            foreach (string line in rows.Split(new[] { "\r\n" }, StringSplitOptions.None))
                if (line.StartsWith(LifecyclePrefix, StringComparison.Ordinal)) lines.Add(line);
            return lines.Count == 0 ? "no lifecycle lines" : string.Join(" | ", lines);
        }
    }
}
