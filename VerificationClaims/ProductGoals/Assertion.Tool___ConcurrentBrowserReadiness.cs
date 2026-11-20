//◆ Scope: Checks that concurrent fault injection requires a successful session answer and a complete marker.
using System;
using System.IO;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class ConcurrentBrowserReadinessToolTest
    {
        [Fact]
        public void BrowserReadiness_RequiresTheSessionAnswerAndReturnedMarker()
        {
            Assert.False(Ready(null));
            Assert.False(Ready(Marker));
            Assert.False(Ready(Answers("Passed: ")));
            Assert.False(Ready(Answers("Passed: ") + Marker.TrimEnd('\n')));
            Assert.True(Ready(Answers("Passed: ") + Marker));
            Assert.True(Ready("answer " + ChildText.Encode("extra prefix reply") + "\n"
                + Answers("Passed: ") + Marker, 4));
        }

        [Fact]
        public void BrowserReadiness_ReportsFailedStartupDespiteAMarkerAndLaterPassingAnswer()
        {
            string failure = "__EXCEPTION__:FailedStop: startup timed out";
            var observed = Assert.Throws<InvalidDataException>(() => Ready(
                Answers(failure) + "answer " + ChildText.Encode("Passed: ") + "\n" + Marker));
            Assert.Contains(failure, observed.Message);
            Assert.Contains("runner 2 report readiness.txt", observed.Message);
        }

        [Fact]
        public void BrowserReadiness_KeepsAnUnterminatedAnswerPending()
        {
            string report = Marker + Answers("Passed: ").TrimEnd('\n');
            Assert.False(Ready(report));
            Assert.True(Ready(report + "\n"));
        }

        private static bool Ready(string report, int sessionAnswerIndex = 3)
        {
            return ConcurrentRunnerIsolationCase.HasEstablishedBrowser(report, sessionAnswerIndex,
                "runner 2 report readiness.txt");
        }

        private static string Answers(string session)
        {
            return "answer " + ChildText.Encode("made") + "\nanswer " + ChildText.Encode("begun")
                + "\nanswer " + ChildText.Encode("execution") + "\nanswer " + ChildText.Encode(session) + "\n";
        }

        private static string Marker
        {
            get { return "driver-clock " + ChildText.Encode("session-start-returned") + " stamp\n"; }
        }
    }
}
