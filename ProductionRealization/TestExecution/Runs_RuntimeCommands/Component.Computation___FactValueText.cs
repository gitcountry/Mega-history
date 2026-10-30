// ◆ The exact text values of the rows timeline's fact lines: strings, lists, times, numbers and sessions.
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    // [Constraint] A fact line is space separated key/value tokens. A reader tokenizes outside double quotes; an
    //   unquoted token is a key, number, enum name, true/false, none, ( ) [ ] or a nine-field time.
    //   String: none is null; otherwise a double-quoted ASCII text. Only space and the printable ASCII other than
    //   the double quote and the backslash stand for themselves. \" \\ \t \n \r name those characters; every other
    //   UTF-16 unit is \u{HEX}, uppercase and without leading zeros: one code point for a valid surrogate pair, the
    //   lone unit for an unpaired surrogate. Empty is "", never none, and nothing is trimmed or normalized.
    //   Array: none is a missing array; [ ] is present and empty; otherwise [ item item ].
    //   A group is ( key value ... ). A session is ( id STRING occurrence NUMBER ).
    //   Time: none, or the ObservationTimeText nine fields with the clock domain quoted as a string (never null;
    //   an unknown domain is ""). Which keys hold a time is stated by each fact line's own Constraint.
    //   Numbers are signed invariant decimals; TimeSpan values are Int64 ticks; an unmeasured duration is none.
    internal static class FactValueText
    {
        // [Constraint] Current nonflags Mega enum spellings have at most 26 characters (the two longest are
        //   InterruptionOrBoundaryLoss and TerminalFailedOrIncomplete); undefined integral values need at most 20.
        //   This is a source grammar bound, not a deployment capacity; new enum spellings must preserve its proof.
        internal const int MaximumEnumCharacters = 26;

        private static string Session(ObservedSession session)
        {
            return session == null ? "none" : "( id " + Quote(session.SessionId) + " occurrence " + Number(session.Occurrence) + " )";
        }

        internal static ImmutableArray<string> SessionParts(ObservedSession session, long maxBytes)
        {
            Require(MeasureSessionParts(session).Bytes, maxBytes);
            return ImmutableArray.Create(Session(session));
        }

        internal static TextAllocation MeasureSessionParts(ObservedSession session)
        { return new TextAllocation(1, checked(2 * ArrayBytes(1) + SessionPeakBytes(session))); }

        private static string Time(ObservationTime time)
        {
            return time == null ? "none" : Quote(time.ClockDomain) + ObservationTimeText.Format(time, string.Empty);
        }

        internal static ImmutableArray<string> TimeParts(ObservationTime time, long maxBytes)
        {
            Require(MeasureTimeParts(time).Bytes, maxBytes);
            return ImmutableArray.Create(Time(time));
        }

        internal static TextAllocation MeasureTimeParts(ObservationTime time)
        { return new TextAllocation(1, checked(2 * ArrayBytes(1) + TimePeakBytes(time))); }

        internal static string Flag(bool value) { return value ? "true" : "false"; }
        internal static string Number(long value) { return value.ToString(CultureInfo.InvariantCulture); }
        internal static string BrowserPrerequisite(BrowserRetirementPrerequisite value) { return "" + value; }
        // [Constraint] Count before allocation, then copy exactly once into a scalar buffer and its immutable string.
        //   No per-codeunit string fragments, culture formatting, normalization or iterator lifetime is introduced.
        private static string Quote(string value)
        {
            if (value == null) return "none";
            var buffer = new char[QuotedLength(value)];
            int at = 0;
            buffer[at++] = '"';
            for (int i = 0; i < value.Length;)
            {
                int point = CodePoint(value, i);
                i += point >= 0x10000 ? 2 : 1;
                if (point >= 0x20 && point <= 0x7E && point != '"' && point != '\\') buffer[at++] = (char)point;
                else
                {
                    buffer[at++] = '\\';
                    if (point == '"') buffer[at++] = '"';
                    else if (point == '\\') buffer[at++] = '\\';
                    else if (point == 9) buffer[at++] = 't';
                    else if (point == 10) buffer[at++] = 'n';
                    else if (point == 13) buffer[at++] = 'r';
                    else
                    {
                        buffer[at++] = 'u'; buffer[at++] = '{';
                        for (int shift = (HexDigits(point) - 1) * 4; shift >= 0; shift -= 4)
                            buffer[at++] = "0123456789ABCDEF"[(point >> shift) & 15];
                        buffer[at++] = '}';
                    }
                }
            }
            buffer[at] = '"';
            return new string(buffer);
        }

        internal static ImmutableArray<string> QuoteParts(string value, long maxBytes)
        {
            Require(MeasureQuoteParts(value).Bytes, maxBytes);
            return ImmutableArray.Create(Quote(value));
        }

        internal static TextAllocation MeasureQuoteParts(string value)
        { return new TextAllocation(1, checked(2 * ArrayBytes(1) + QuotePeakBytes(value))); }

        // [Constraint] The first pass reads only existing values and primitive arithmetic. Its conservative charge
        //   sums all child construction (including their copying arrays), so it bounds overlapping parent/child
        //   allocations without assuming when GC reclaims an old carrier. Every output allocation follows Require.
        internal static void Require(long bytes, long available)
        {
            if (bytes < 0 || bytes > available) throw new InvalidDataException("configured output allowance cannot admit formatter construction");
        }

        internal static long RawLength(string value) { return value == null ? 0 : value.Length; }
        internal static long DisplayLength(string value) { return string.IsNullOrEmpty(value) ? 4 : value.Length; }
        internal static long TextBytes(long characters) { return checked(32 + (checked(2 * characters) + 7) / 8 * 8); }
        internal static long ArrayBytes(int count) { return checked(32 + 8L * count); }

        internal static long SessionCharacters(ObservedSession value)
        { return value == null ? 4 : checked(19L + QuotedLength(value.SessionId) + 20); }
        internal static long SessionPeakBytes(ObservedSession value)
        { return value == null ? 0 : checked(QuotePeakBytes(value.SessionId) + TextBytes(20) + TextBytes(SessionCharacters(value)) + ArrayBytes(5)); }

        // [Constraint] Instant's nine fixed-width fields total 33 characters; Digits can hold its numeric text,
        //   zero padding and joined field. The final 17 operands include one sign-character string. Format has
        //   nine fields/17 operands: 3 signed Int64s, 2 instants, 2 bounded enums, a boolean and the supplied domain.
        internal static long InstantPeakBytes
        { get { return checked(3 * (TextBytes(4) + 7 * TextBytes(2) + TextBytes(7)) + TextBytes(33) + ArrayBytes(17) + TextBytes(1)); } }
        internal static long TimeCharacters(ObservationTime time, string domain)
        { return time == null ? 4 : checked(RawLength(domain) + 139 + 2 * MaximumEnumCharacters); }
        internal static long TimePeakBytes(ObservationTime time, string domain)
        { return time == null ? 0 : checked(3 * TextBytes(20) + 2 * InstantPeakBytes + 2 * (40 + TextBytes(MaximumEnumCharacters)) + TextBytes(TimeCharacters(time, domain)) + ArrayBytes(17)); }
        internal static long TimeCharacters(ObservationTime time)
        { return time == null ? 4 : checked(QuotedLength(time.ClockDomain) + TimeCharacters(time, string.Empty)); }
        internal static long TimePeakBytes(ObservationTime time)
        { return time == null ? 0 : checked(QuotePeakBytes(time.ClockDomain) + TimePeakBytes(time, string.Empty) + TextBytes(TimeCharacters(time)) + ArrayBytes(2)); }

        // [Constraint] Exact encoded character count in the declared fact-token grammar, before the scalar buffer.
        internal static int QuotedLength(string value)
        {
            if (value == null) return 4;
            int length = 2;
            for (int i = 0; i < value.Length;)
            {
                int point = CodePoint(value, i);
                i += point >= 0x10000 ? 2 : 1;
                int next = point >= 0x20 && point <= 0x7E && point != '"' && point != '\\' ? 1
                    : point == '"' || point == '\\' || point == 9 || point == 10 || point == 13 ? 2 : 4 + HexDigits(point);
                length = checked(length + next);
            }
            return length;
        }

        // [Constraint] Existing logical charge convention: 32-byte array/string carriers, 8-byte rounding. This is
        //   the scalar's char[] plus string peak only; source DTOs, composite arrays and writer/stage remain
        //   additional.
        internal static long QuotePeakBytes(string value)
        {
            if (value == null) return 0;
            long payload = checked(2L * QuotedLength(value));
            return checked(2 * (32 + (payload + 7) / 8 * 8));
        }

        private static int HexDigits(int value)
        {
            int digits = 1;
            while (value >= 16) { value >>= 4; digits++; }
            return digits;
        }

        private static int CodePoint(string value, int index)
        {
            char first = value[index];
            if (first >= '\uD800' && first <= '\uDBFF' && index + 1 < value.Length && value[index + 1] >= '\uDC00' && value[index + 1] <= '\uDFFF')
                return 0x10000 + ((first - 0xD800) << 10) + (value[index + 1] - 0xDC00);
            return first;
        }
    }
}
