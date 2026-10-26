// ◆ The exact text values of the rows timeline's fact lines: strings, lists, times, numbers and sessions.
using System.Globalization;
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
        internal static string Session(ObservedSession session)
        {
            return session == null ? "none" : "( id " + Quote(session.SessionId) + " occurrence " + Number(session.Occurrence) + " )";
        }

        // [Constraint] One copy of the whole list into one array: concatenating item by item is quadratic in its size.
        internal static string List(string[] items)
        {
            int length = 3;
            for (int i = 0; i < items.Length; i++) length += 1 + items[i].Length;
            var buffer = new char[length];
            int at = 0;
            buffer[at++] = '[';
            for (int i = 0; i < items.Length; i++)
            {
                buffer[at++] = ' ';
                string item = items[i];
                for (int k = 0; k < item.Length; k++) buffer[at++] = item[k];
            }
            buffer[at++] = ' ';
            buffer[at++] = ']';
            return new string(buffer);
        }

        internal static string Time(ObservationTime time)
        {
            return time == null ? "none" : ObservationTimeText.Format(time, Quote(time.ClockDomain));
        }

        internal static string Flag(bool value)
        {
            return value ? "true" : "false";
        }

        internal static string Number(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        internal static string Quote(string value)
        {
            if (value == null) return "none";
            int length = 2;
            for (int i = 0; i < value.Length; i++)
            {
                int point = CodePoint(value, i);
                length += Width(point);
                if (point >= 0x10000) i++;
            }
            var buffer = new char[length];
            int at = 0;
            buffer[at++] = '"';
            for (int i = 0; i < value.Length; i++)
            {
                int point = CodePoint(value, i);
                if (point >= 0x10000) i++;
                if (point == '"' || point == '\\') { buffer[at++] = '\\'; buffer[at++] = (char)point; }
                else if (point == 9) { buffer[at++] = '\\'; buffer[at++] = 't'; }
                else if (point == 10) { buffer[at++] = '\\'; buffer[at++] = 'n'; }
                else if (point == 13) { buffer[at++] = '\\'; buffer[at++] = 'r'; }
                else if (point >= 0x20 && point <= 0x7E) buffer[at++] = (char)point;
                else
                {
                    buffer[at++] = '\\'; buffer[at++] = 'u'; buffer[at++] = '{';
                    for (int shift = (Digits(point) - 1) * 4; shift >= 0; shift -= 4)
                    {
                        int nibble = (point >> shift) & 15;
                        buffer[at++] = (char)(nibble < 10 ? '0' + nibble : 'A' + nibble - 10);
                    }
                    buffer[at++] = '}';
                }
            }
            buffer[at++] = '"';
            return new string(buffer);
        }

        private static int CodePoint(string value, int index)
        {
            char first = value[index];
            if (first >= '\uD800' && first <= '\uDBFF' && index + 1 < value.Length && value[index + 1] >= '\uDC00' && value[index + 1] <= '\uDFFF')
                return 0x10000 + ((first - 0xD800) << 10) + (value[index + 1] - 0xDC00);
            return first;
        }

        private static int Width(int point)
        {
            if (point == '"' || point == '\\' || point == 9 || point == 10 || point == 13) return 2;
            if (point >= 0x20 && point <= 0x7E) return 1;
            return 4 + Digits(point);
        }

        private static int Digits(int point)
        {
            int digits = 1;
            for (int rest = point >> 4; rest != 0; rest >>= 4) digits++;
            return digits;
        }
    }
}
