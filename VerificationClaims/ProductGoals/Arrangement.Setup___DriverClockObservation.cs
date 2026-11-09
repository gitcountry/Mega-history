//◆ Scope:        Reads optional driver-clock marks without inventing product occurrence times.
//◆ Best-known arts: clock-domain separation; explicit absence.
//◇ Minimal sufficiency: One same-domain duration avoids cross-clock subtraction.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Mega.Tests.ProductGoals
{
    internal static class DriverClockObservation
    {
        internal static DriverClockReading Read(IEnumerable<string> report, string label)
        {
            DriverClockReading found = null;
            foreach (string line in report)
            {
                if (!line.StartsWith("driver-clock ", StringComparison.Ordinal)) continue;
                string[] fields = line.Split(' ');
                if (fields.Length != 5) throw new InvalidDataException("a driver-clock mark needs four encoded fields");
                string name = ChildText.Decode(fields[1]), domain = ChildText.Decode(fields[2]);
                long timestamp, frequency;
                if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(domain) ||
                    !long.TryParse(ChildText.Decode(fields[3]), NumberStyles.None, CultureInfo.InvariantCulture, out timestamp) ||
                    !long.TryParse(ChildText.Decode(fields[4]), NumberStyles.None, CultureInfo.InvariantCulture, out frequency) || frequency <= 0)
                    throw new InvalidDataException("a driver-clock mark has an invalid identity, timestamp or frequency");
                if (!string.Equals(name, label, StringComparison.Ordinal)) continue;
                if (found != null) throw new InvalidDataException("duplicate driver-clock mark: " + label);
                found = new DriverClockReading(domain, timestamp, frequency);
            }
            if (found == null) throw new InvalidDataException("missing driver-clock mark: " + label);
            return found;
        }

        internal static double MillisecondsBetween(DriverClockReading first, DriverClockReading last)
        {
            if (!string.Equals(first.Domain, last.Domain, StringComparison.Ordinal) || first.Frequency != last.Frequency ||
                last.Timestamp < first.Timestamp)
                throw new InvalidDataException("driver-clock readings are not an ordered pair from one clock");
            return (last.Timestamp - first.Timestamp) * 1000.0 / first.Frequency;
        }
    }

    internal sealed class DriverClockReading
    {
        internal DriverClockReading(string domain, long timestamp, long frequency)
        {
            Domain = domain;
            Timestamp = timestamp;
            Frequency = frequency;
        }

        internal string Domain { get; }
        internal long Timestamp { get; }
        internal long Frequency { get; }
    }
}
