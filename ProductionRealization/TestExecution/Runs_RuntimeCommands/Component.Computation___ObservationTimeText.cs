// ◆ The operator text of one stored ObservationTime: nine exact fields, no clock, culture or UTC conversion guess.
using System;
using System.Globalization;
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal static class ObservationTimeText
    {
        internal const int FieldCount = 9;
        private const long MaxUtcTicks = 3155378975999999999L;

        // [Constraint] Fields in order: ClockDomain (nonempty), SourceKnown (true|false), SourceTick and ReceiptTick
        //   (signed Int64 decimal), UtcDisposition and Shape (exact enum names), UtcBefore and UtcAfter (round-trip
        //   text yyyy-MM-ddTHH:mm:ss.fffffff+HH:mm, the offset kept as written), Precision as signed Int64 ticks. Any
        //   other text is null, never a default.
        internal static ObservationTime Parse(string[] fields, int start)
        {
            if (fields == null || start < 0 || fields.Length - start < FieldCount) return null;
            string domain = fields[start];
            string known = fields[start + 1];
            long? sourceTick = Signed(fields[start + 2]), receiptTick = Signed(fields[start + 3]), precision = Signed(fields[start + 8]);
            DateTimeOffset? before = Instant(fields[start + 5]), after = Instant(fields[start + 6]);
            string disposition = fields[start + 4], shape = fields[start + 7];
            if (string.IsNullOrEmpty(domain) || (known != "true" && known != "false") || !sourceTick.HasValue || !receiptTick.HasValue || !precision.HasValue || !before.HasValue || !after.HasValue) return null;
            if (disposition != "Observed" && disposition != "Absent" && disposition != "Unavailable") return null;
            if (shape != "Point" && shape != "Interval") return null;
            return new ObservationTime(domain, known == "true", sourceTick.Value, receiptTick.Value,
                disposition == "Observed" ? Disposition.Observed : disposition == "Absent" ? Disposition.Absent : Disposition.Unavailable,
                before.Value, after.Value, shape == "Point" ? TimeShape.Point : TimeShape.Interval, new TimeSpan(precision.Value));
        }

        // [Constraint] The same nine fields, space separated, that Parse accepts back.
        internal static string Format(ObservationTime time)
        {
            if (time == null) return "none";
            return time.ClockDomain + " " + (time.SourceKnown ? "true" : "false") + " " + time.SourceTick.ToString(CultureInfo.InvariantCulture) + " " +
                time.ReceiptTick.ToString(CultureInfo.InvariantCulture) + " " + time.UtcDisposition + " " + Instant(time.UtcBefore) + " " +
                Instant(time.UtcAfter) + " " + time.Shape + " " + time.Precision.Ticks.ToString(CultureInfo.InvariantCulture);
        }

        // [Constraint] An optional '-' then ASCII digits; a value beyond Int64 is null, never wrapped.
        internal static long? Signed(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            bool negative = text[0] == '-';
            int first = negative ? 1 : 0;
            if (first == text.Length) return null;
            long value = 0;
            for (int i = first; i < text.Length; i++)
            {
                char c = text[i];
                if (c < '0' || c > '9') return null;
                int digit = c - '0';
                if (negative ? value < (long.MinValue + digit) / 10 : value > (long.MaxValue - digit) / 10) return null;
                value = negative ? value * 10 - digit : value * 10 + digit;
            }
            return value;
        }

        private static string Instant(DateTimeOffset value)
        {
            long ticks = value.Ticks;
            long civil = Civil(ticks / TimeSpan.TicksPerDay - 719162), within = ticks % TimeSpan.TicksPerDay;
            long offset = value.Offset.Ticks / TimeSpan.TicksPerMinute;
            char sign = offset < 0 ? '-' : '+';
            if (offset < 0) offset = -offset;
            return Digits(civil / 10000, 4) + "-" + Digits(civil / 100 % 100, 2) + "-" + Digits(civil % 100, 2) + "T" + Digits(within / TimeSpan.TicksPerHour, 2) + ":" +
                Digits(within / TimeSpan.TicksPerMinute % 60, 2) + ":" + Digits(within / TimeSpan.TicksPerSecond % 60, 2) + "." +
                Digits(within % TimeSpan.TicksPerSecond, 7) + sign + Digits(offset / 60, 2) + ":" + Digits(offset % 60, 2);
        }

        private static DateTimeOffset? Instant(string text)
        {
            if (text == null || text.Length != 33 || text[4] != '-' || text[7] != '-' || text[10] != 'T' || text[13] != ':' || text[16] != ':' || text[19] != '.' || (text[27] != '+' && text[27] != '-') || text[30] != ':') return null;
            long year = Number(text, 0, 4), month = Number(text, 5, 2), day = Number(text, 8, 2), hour = Number(text, 11, 2), minute = Number(text, 14, 2);
            long second = Number(text, 17, 2), fraction = Number(text, 20, 7), offsetHours = Number(text, 28, 2), offsetMinutes = Number(text, 31, 2);
            if (year < 1 || month < 1 || month > 12 || day < 1 || day > DaysIn(year, month) || hour < 0 || hour > 23 || minute < 0 || minute > 59 || second < 0 || second > 59 || fraction < 0 || offsetHours < 0 || offsetMinutes < 0 || offsetMinutes > 59) return null;
            long offset = (offsetHours * 60 + offsetMinutes) * TimeSpan.TicksPerMinute * (text[27] == '-' ? -1 : 1);
            if (offset > 14 * TimeSpan.TicksPerHour || offset < -14 * TimeSpan.TicksPerHour) return null;
            long ticks = (Days(year, month, day) + 719162) * TimeSpan.TicksPerDay + hour * TimeSpan.TicksPerHour + minute * TimeSpan.TicksPerMinute + second * TimeSpan.TicksPerSecond + fraction;
            long utc = ticks - offset;
            if (ticks < 0 || ticks > MaxUtcTicks || utc < 0 || utc > MaxUtcTicks) return null;
            return new DateTimeOffset(ticks, new TimeSpan(offset));
        }

        // [Constraint] -1 when any character is not an ASCII digit.
        private static long Number(string text, int start, int length)
        {
            long value = 0;
            for (int i = start; i < start + length; i++)
            {
                char c = text[i];
                if (c < '0' || c > '9') return -1;
                value = value * 10 + (c - '0');
            }
            return value;
        }

        private static string Digits(long value, int width)
        {
            string text = value.ToString(CultureInfo.InvariantCulture);
            return text.Length >= width ? text : new string('0', width - text.Length) + text;
        }

        private static long DaysIn(long year, long month)
        {
            if (month == 2) return year % 4 == 0 && (year % 100 != 0 || year % 400 == 0) ? 29 : 28;
            return month == 4 || month == 6 || month == 9 || month == 11 ? 30 : 31;
        }

        // [Constraint] Days from 1970-01-01 in the proleptic Gregorian calendar (the civil-days algorithm).
        private static long Days(long year, long month, long day)
        {
            long y = year - (month <= 2 ? 1 : 0);
            long era = (y >= 0 ? y : y - 399) / 400;
            long yearOfEra = y - era * 400;
            long dayOfYear = (153 * (month + (month > 2 ? -3 : 9)) + 2) / 5 + day - 1;
            long dayOfEra = yearOfEra * 365 + yearOfEra / 4 - yearOfEra / 100 + dayOfYear;
            return era * 146097 + dayOfEra - 719468;
        }

        // [Constraint] The inverse of Days, packed as year * 10000 + month * 100 + day.
        private static long Civil(long days)
        {
            long shifted = days + 719468;
            long era = (shifted >= 0 ? shifted : shifted - 146096) / 146097;
            long dayOfEra = shifted - era * 146097;
            long yearOfEra = (dayOfEra - dayOfEra / 1460 + dayOfEra / 36524 - dayOfEra / 146096) / 365;
            long dayOfYear = dayOfEra - (365 * yearOfEra + yearOfEra / 4 - yearOfEra / 100);
            long monthPart = (5 * dayOfYear + 2) / 153;
            long day = dayOfYear - (153 * monthPart + 2) / 5 + 1;
            long month = monthPart < 10 ? monthPart + 3 : monthPart - 9;
            long year = yearOfEra + era * 400 + (month <= 2 ? 1 : 0);
            return year * 10000 + month * 100 + day;
        }
    }
}
