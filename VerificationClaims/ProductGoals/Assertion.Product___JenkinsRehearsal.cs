// ◆ Independent truth for the approved desktop Jenkins course. Green/red differ only in the controlled T10 value;
//   Report/cleanup complete before this ordinary Fact's aggregate assertion can make Jenkins red.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Text;
using System.Runtime.ExceptionServices;
using System.Text.Json.Nodes;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class JenkinsCourseProductTest
    {
        [Fact]
        public void ThreeStockRunners_ExerciseTheDeclaredLocalCourse_AndRetainExactRunEvidence()
        {
            JenkinsCourse course = null; Exception primary = null;
            try { course = new JenkinsCourse(); course.Run(CheckOccurrence); }
            catch (Exception found) { primary = found; }
            finally { if (course != null) primary = course.Finish(primary); }
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
            Assert.NotNull(course);
            Assert.True(course.GateFailures.Count == 0, "COURSE_ARTIFACT_GATE: " + string.Join(" | ", course.GateFailures));
            Assert.True(course.ReportCompleted, "COURSE_REPORT_GATE: final real Report did not complete");
            Assert.Equal(course.Red ? 6 : 12, course.Occurrences.Count);
            Assert.True(course.Occurrences.All(o => o.AssertionFailure == null), "COURSE_ASSERTION_FAILURE: " + string.Join(" | ", course.Occurrences.Where(o => o.AssertionFailure != null).Select(o => o.Name + " " + o.OccurrenceId + ": " + o.AssertionFailure.Message)));
        }

        // [Constraint] Offline reader control only: no runner/browser/server starts. A partial line/block cannot
        //   satisfy the live course barrier; exact PID/birth and decoded marker labels survive a completed record.
        [Fact]
        public void StockProgress_RequiresCompleteRecords_AndKeepsExactRunnerAndMemberBirths()
        {
            string root = Path.Combine(Path.GetTempPath(), "jenkins-progress-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root); string report = Path.Combine(root, "report.txt");
            const long birth = 638500000000000007;
            string prefix = "runner 321 " + birth.ToString(CultureInfo.InvariantCulture) + "\nobserve\nmember 456 " + birth.ToString(CultureInfo.InvariantCulture) + " " + ChildText.Encode("C:\\owned\\chrome.exe") + " " + ChildText.Encode("owned command 雪🙂") + "\nobserved";
            File.WriteAllText(report, prefix, new UTF8Encoding(false, true));
            StockRunnerProgress partial = StockRunnerProgress.Read(report);
            Assert.Equal(321, partial.RunnerPid); Assert.Equal(birth, partial.RunnerCreatedTicks); Assert.Empty(partial.Observations);
            File.AppendAllText(report, "\n", new UTF8Encoding(false, true));
            StockRunnerProgress complete = StockRunnerProgress.Read(report);
            SlimMember member = Assert.Single(Assert.Single(complete.Observations).Members);
            Assert.Equal(456, member.Pid); Assert.Equal(birth, member.CreatedTicks); Assert.Equal("owned command 雪🙂", member.CommandLine);
            string clock = "driver-clock " + ChildText.Encode("first-session-ready") + " " + ChildText.Encode("domain") + " " + ChildText.Encode("1") + " " + ChildText.Encode("10000000");
            File.AppendAllText(report, clock, new UTF8Encoding(false, true)); Assert.Empty(StockRunnerProgress.Read(report).ClockLabels);
            File.AppendAllText(report, "\n", new UTF8Encoding(false, true)); Assert.Equal("first-session-ready", Assert.Single(StockRunnerProgress.Read(report).ClockLabels));
        }

        private static void CheckOccurrence(JenkinsCourseOccurrence o)
        {
            int[] counts = { 4, 6, 6, 5, 7, 6, 4, 4, 4, 6 };
            Assert.Equal(counts[o.Script - 1], o.Commands.Count);
            Assert.Equal(counts[o.Script - 1] + 4, o.SlimAnswers.Length);
            Assert.Equal("OK", o.SlimAnswers[0]);
            Assert.Equal("Mega " + JenkinsCourse.S(o.Binding["executionId"]), o.SlimAnswers[1]);
            Assert.All(o.Commands, c => Assert.Equal("Completed", JenkinsCourse.S(c["stage"])));
            Assert.Equal("/__VOID__/", o.SlimAnswers.Last());
            JsonObject exact500 = Match(o.Http500, o), all5xx = Match(o.Http5xx, o);
            if (o.Script == 7)
            {
                Assert.Equal("1", JenkinsCourse.S(exact500["observedMatchingCount"]));
                Assert.Equal("1", JenkinsCourse.S(Match(o.EndpointQuery, o)["observedMatchingCount"]));
            }
            else if (o.Script == 8)
            {
                Assert.Equal("2", JenkinsCourse.S(exact500["observedMatchingCount"]));
                Assert.Equal("3", JenkinsCourse.S(all5xx["observedMatchingCount"]));
                Assert.Equal("2", JenkinsCourse.S(Match(o.EndpointQuery, o)["observedMatchingCount"]));
                Assert.Equal(2, exact500["responses"].AsArray().Select(r => r["payload"]["responseOrdinal"].ToJsonString()).Distinct(StringComparer.Ordinal).Count());
            }
            else if (o.Script == 9)
            {
                Assert.Equal("2", JenkinsCourse.S(exact500["observedMatchingCount"]));
                JsonObject idle = Match(o.EndpointQuery, o);
                Assert.Equal("1", JenkinsCourse.S(idle["observedMatchingCount"]));
                Assert.Equal("idle", JenkinsCourse.S(Assert.Single(idle["responses"].AsArray())["payload"]["association"]));
                Assert.Contains(exact500["responses"].AsArray(), r => JenkinsCourse.S(r["payload"]["association"]) == "establish");
                Assert.Contains("final unpersisted idle/crash/unanswered tail unknown", JenkinsCourse.S(exact500["scope"]));
            }
            else
            {
                Assert.Equal("0", JenkinsCourse.S(exact500["observedMatchingCount"]));
                Assert.Equal("0", JenkinsCourse.S(all5xx["observedMatchingCount"]));
            }
            if (o.Script == 10)
            {
                JsonNode[] console = o.Commands.SelectMany(JenkinsCourse.Diagnostics).Where(d => JenkinsCourse.S(d["kind"]) == "console.log").ToArray();
                Assert.Contains(console, d => JenkinsCourse.S(d["message"]) == "literal console 500");
                Assert.Contains(console, d => JenkinsCourse.S(d["message"]).Contains("responseOrdinal") && JenkinsCourse.S(d["message"]).Contains("sessionId"));
            }
            for (int row = 0; row < counts[o.Script - 1]; row++)
            {
                bool neutral = o.Script == 5 && row == 3 || o.Script == 10 && row == 4;
                Assert.StartsWith(neutral ? "Neutral: " : "Passed: ", o.SlimAnswers[row + 2]);
                if (neutral) Assert.Equal("WaitExpired", JenkinsCourse.S(o.Commands[row]["result"]["kind"]));
            }
            Assert.StartsWith("Released: Succeeded", o.SlimAnswers[counts[o.Script - 1] + 2]);
            Assert.Equal("Succeeded", JenkinsCourse.S(o.Overview["answer"]["overview"]["spine"]["terminal"]["outcome"]));
            if (o.Script == 2)
            {
                Assert.Equal(" Value 雪🙂 <&> ", Observed(o.Commands[2]).Single());
                Assert.Equal(" raw 雪🙂 <&> \n ", Observed(o.Commands[3]).Single());
                Assert.Equal("", Observed(o.Commands[4]).Single());
            }
            if (o.Script == 4)
            {
                Assert.Equal(new[] { "7", " Alpha 雪🙂 " }, Observed(o.Commands[2]));
                Assert.Equal("Empty key", Observed(o.Commands[3]).Single());
            }
            if (o.Script == 6)
            {
                JsonNode first = o.Commands[1]["result"]["observations"]["session"], second = o.Commands[3]["result"]["observations"]["session"];
                Assert.NotNull(first); Assert.NotNull(second); Assert.NotEqual(first.ToJsonString(), second.ToJsonString());
            }
            Assert.NotEmpty(o.Index);
            Assert.All(o.Input["evidence"].AsArray(), evidence => Assert.Equal("Available", JenkinsCourse.S(evidence["status"])));
        }

        private static JsonObject Match(JsonObject query, JenkinsCourseOccurrence occurrence)
        {
            Assert.Equal("Query", JenkinsCourse.S(query["operation"]));
            JsonNode match = Assert.Single(query["result"]["matches"].AsArray().Where(m => JenkinsCourse.S(m["occurrenceId"]) == occurrence.OccurrenceId));
            Assert.Equal(occurrence.Name, JenkinsCourse.S(match["testName"]));
            Assert.Equal(JenkinsCourse.S(occurrence.Binding["executionId"]), JenkinsCourse.S(match["executionId"]));
            Assert.Equal(JenkinsCourse.S(occurrence.Binding["activationId"]), JenkinsCourse.S(match["activationId"]));
            return match.AsObject();
        }
        private static string[] Observed(JsonNode command)
        {
            JsonNode observations = command["result"]?["observations"] ?? command["observations"];
            return observations["details"].AsArray().SelectMany(d => d["cells"].AsArray()).Select(c => JenkinsCourse.S(c["protectedObserved"])).ToArray();
        }
    }
}