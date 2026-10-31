//◆ Checks exact neutral driver-clock parsing, scope and an actual bounded authored pause.
//◆ Best-known arts: independent clock fixtures; same-domain arithmetic.
//◇ Minimal sufficiency: Clock tooling needs no Mega instance or browser.
using System;
using System.Globalization;
using System.IO;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class DriverClockObservationToolTest
    {
        [Fact]
        public void ClockMarks_KeepOneDriverDomainAndFrequency_AroundAnAuthoredPause_AndExitNormally()
        {
            var subject = new StockRunnerCase();
            SlimRun run = subject.Run(StockRunnerCase.Step("observe-clock", "before pause"),
                StockRunnerCase.Step("pause", "125"), StockRunnerCase.Step("observe-clock", "after pause"));
            Assert.True(run.Launch.NormalCompletion && run.Launch.ExitCode == FixtureEntryChild.Completed, run.Describe());
            Assert.True(run.Transport == null && run.RunnerExit == "0" && run.Drained, run.Describe());
            Assert.Empty(run.Answers);
            DriverClockReading before = DriverClockObservation.Read(run.Report, "before pause");
            DriverClockReading after = DriverClockObservation.Read(run.Report, "after pause");
            double milliseconds = DriverClockObservation.MillisecondsBetween(before, after);
            Assert.True(milliseconds >= 100 && milliseconds < run.Launch.ElapsedMs,
                "driver interval=" + milliseconds.ToString(CultureInfo.InvariantCulture) + " " + run.Describe());
        }

        [Fact]
        public void Duration_RefusesAnotherDomainOrFrequency_AndBackwardsReadings()
        {
            DriverClockReading first = Read("first", "driver-a", 100, 1000);
            Assert.Throws<InvalidDataException>(() => DriverClockObservation.MillisecondsBetween(first, Read("last", "driver-b", 200, 1000)));
            Assert.Throws<InvalidDataException>(() => DriverClockObservation.MillisecondsBetween(first, Read("last", "driver-a", 200, 2000)));
            Assert.Throws<InvalidDataException>(() => DriverClockObservation.MillisecondsBetween(first, Read("last", "driver-a", 99, 1000)));
        }

        [Fact]
        public void Read_RefusesMissingDuplicateAndInvalidClockMarks()
        {
            string valid = Line("mark", "driver-a", 100, 1000);
            Assert.Throws<InvalidDataException>(() => DriverClockObservation.Read(new string[0], "mark"));
            Assert.Throws<InvalidDataException>(() => DriverClockObservation.Read(new[] { valid, valid }, "mark"));
            Assert.Throws<InvalidDataException>(() => DriverClockObservation.Read(new[] { Line("mark", "driver-a", 100, 0) }, "mark"));
            Assert.Throws<InvalidDataException>(() => DriverClockObservation.Read(new[] { "driver-clock broken" }, "mark"));
            Assert.Equal(100.0, DriverClockObservation.MillisecondsBetween(Read("a", "one", 100, 1000), Read("b", "one", 200, 1000)));
        }

        private static DriverClockReading Read(string label, string domain, long timestamp, long frequency)
        {
            return DriverClockObservation.Read(new[] { Line(label, domain, timestamp, frequency) }, label);
        }

        private static string Line(string label, string domain, long timestamp, long frequency)
        {
            return "driver-clock " + ChildText.Encode(label) + " " + ChildText.Encode(domain) + " " +
                ChildText.Encode(timestamp.ToString(CultureInfo.InvariantCulture)) + " " +
                ChildText.Encode(frequency.ToString(CultureInfo.InvariantCulture));
        }
    }
}
