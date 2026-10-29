// ◆ The exact text values of the rows timeline's fact lines: strings, lists, times, numbers and sessions.
using System.Collections.Generic;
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
        internal static string Session(ObservedSession session) { return string.Concat(SessionParts(session)); }

        internal static IEnumerable<string> SessionParts(ObservedSession session)
        {
            if (session == null) { yield return "none"; yield break; }
            yield return "( id ";
            foreach (string part in QuoteParts(session.SessionId)) yield return part;
            yield return " occurrence " + Number(session.Occurrence) + " )";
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

        internal static string Time(ObservationTime time) { return string.Concat(TimeParts(time)); }

        internal static IEnumerable<string> TimeParts(ObservationTime time)
        {
            if (time == null) { yield return "none"; yield break; }
            foreach (string part in QuoteParts(time.ClockDomain)) yield return part;
            yield return ObservationTimeText.Format(time, string.Empty);
        }

        internal static string Flag(bool value) { return value ? "true" : "false"; }
        internal static string Number(long value) { return value.ToString(CultureInfo.InvariantCulture); }
        internal static string Quote(string value) { return string.Concat(QuoteParts(value)); }

        // [Constraint] Emit bounded ASCII runs or one escaped code point; no scalar-sized temporary storage.
        internal static IEnumerable<string> QuoteParts(string value)
        {
            if (value == null) { yield return "none"; yield break; }
            yield return "\"";
            for (int i = 0; i < value.Length;)
            {
                int from = i;
                while (i < value.Length && i - from < 1024 && value[i] >= 0x20 && value[i] <= 0x7E && value[i] != '"' && value[i] != '\\') i++;
                if (i != from) { yield return value.Substring(from, i - from); continue; }
                int point = CodePoint(value, i);
                i += point >= 0x10000 ? 2 : 1;
                if (point == '"') yield return "\\\"";
                else if (point == '\\') yield return "\\\\";
                else if (point == 9) yield return "\\t";
                else if (point == 10) yield return "\\n";
                else if (point == 13) yield return "\\r";
                else yield return "\\u{" + point.ToString("X", CultureInfo.InvariantCulture) + "}";
            }
            yield return "\"";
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
