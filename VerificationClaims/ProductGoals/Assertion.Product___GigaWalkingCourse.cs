// ◆ The first real Mega-GIGA course: GIGA's external runner drove the transcribed walking-green path through the
//   shipping entry, and this decides it from the retained case evidence and, independently, from GIGA's own sealed
//   record. Distortion measurement, kills and concurrent GIGA runs remain owed and are not claimed here.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] Composition: GIGA's pinned launcher in external-runner mode started a fresh node GIGA server and
    //   this test executable as its external runner inside GIGA's own Job; the runner's GigaWalkingCourse built its
    //   own complete child environment, and the stock FitSharp 2022.11.13 runner over stdio Slim loaded the pinned
    //   fixture, which launched the shipping runtime EXE as the private host and the pinned Chrome image in the
    //   case's owned Job, nested inside GIGA's. This assertion starts nothing: it reads what that course retained.
    // [Constraint] This case is only selectable where its four explicit test-only inputs are supplied, and fails
    //   closed without them: MEGA_TEST_GIGA_ROOT (the pinned GIGA checkout, read only for the transcription's own
    //   byte identity), MEGA_TEST_GIGA_COURSE_ROOT (the course's retained case root), and
    //   MEGA_TEST_GIGA_ORACLE_RECORD with MEGA_TEST_GIGA_ORACLE_RECORD_SHA256 (the sealed record and the launcher's
    //   own receipt for it). No workstation path is assumed and no input is defaulted.
    // [Constraint] Oracle separation: expected truth is GigaWalkingTruth, transcribed from the pinned wiki before
    //   any run. The sealed record is read here only as a completed external file, which is what its envelope's one
    //   delivery seam admits for a post-run proving harness; ordinary Mega execution neither imports nor reads it,
    //   and no Mega contract or shared source package forms around it.
    // [Constraint] Proof limits: the record is read as the pinned pretty-printed UTF-8 JSON line form, because this
    //   framework profile references no JSON reader and no dependency may be added; the record's structural validity
    //   is GIGA's own validator's separate receipt.
    // [Constraint] A transcript with no end line at all is inconclusive, not a Mega failure, because GIGA's 200 s Job
    //   is the outer owner of the case's own Job and can end it before it records anything. A transcript whose end
    //   line records an inner fault is a real failure of this course and is reported as one, never as outer
    //   containment. Neither an unknown nor a fault is ever a pass, and the success criterion is unchanged.
    // [Constraint] Role boundary: GigaWalkingCourse's zero exit and the launcher's own green certify driver and
    //   envelope completion only. This Fact is the sole decisive Mega verdict, and it re-derives every expected value
    //   from GigaWalkingTruth and the retained primary evidence; it never reads that exit as an outcome.
    public sealed class GigaWalkingCourseProductTest
    {
        // [Constraint] The shipping fixture's retirement answer for a released execution. It is an expected value, so
        //   it lives with this oracle and not with the arrangement that recorded the answer.
        private const string Void = "/__VOID__/";

        // [Constraint] The reviewed transcription's fixed cardinality, held here as literals so it is anchored
        //   independently of whatever the executed Script object happens to hold: 39 authored rows, of which the
        //   arrangement rows are exactly those whose command is one of ArrangementCommands, leaving the business rows
        //   that transcribe the pinned wiki one for one.
        // [Constraint] What these counts do and do not catch: they catch a removed or added row and a drift in the
        //   arrangement command family. They cannot catch a same-count semantic weakening of a row, they are not a
        //   second transcription, and they manufacture no independent business truth. The actual wiki-to-transcription
        //   semantic comparison remains the independent source review's gate, not this Fact's.
        private const int AuthoredRows = 39;
        private const int ArrangementRows = 11;
        private const int BusinessRows = 28;
        private static readonly string[] ArrangementCommands = { "SetOperationTimeout", "WaitCondition", "EndSession" };

        [Fact]
        public void GigaDrivenWalkingCourse_PassesEveryTranscribedRowAndReleasesSucceeded_AndTheSealedGigaRecordShowsTheCompletedFinalState()
        {
            string wiki = Path.Combine(RequiredDirectory("MEGA_TEST_GIGA_ROOT"), GigaWalkingTruth.Wiki);
            Assert.True(File.Exists(wiki), "the pinned walking-green truth this course transcribes is absent: " + wiki);
            Assert.Equal(GigaWalkingTruth.WikiSha256, Sha256(wiki));

            CourseTranscript course = CourseTranscript.Read(RequiredDirectory("MEGA_TEST_GIGA_COURSE_ROOT"));
            Assert.Equal(GigaWalkingCourse.Schema, course.Token("course-schema"));
            string end = course.End;
            Assert.True(end != null,
                "INCONCLUSIVE, not a Mega failure and not a pass: the course recorded no end at all, so it was ended "
                + "from outside before it could record one. GIGA's Job is the outer owner of the case's own Job.");
            Assert.True(end == "complete",
                "the course recorded its own inner fault, which is a real failure of this course and not outer "
                + "containment: " + end);
            string runIdentity = course.Text("run-identity");
            string references = course.Text("references");
            string applicationUri = course.Text("application-uri");
            Assert.Equal(GigaWalkingCourse.ApplicationQuery(runIdentity), new Uri(applicationUri).Query);
            CourseScript script = GigaWalkingCourse.Script(applicationUri, runIdentity);
            Assert.Equal(GigaWalkingCourse.References(runIdentity), references);
            Assert.Equal(AuthoredRows, script.Rows.Count);
            Assert.Equal(ArrangementRows, script.Rows.Count(row => ArrangementCommands.Contains(row[0])));
            Assert.Equal(BusinessRows, script.Rows.Count(row => !ArrangementCommands.Contains(row[0])));
            Assert.Equal(script.Rows.Count, course.Count("rows"));
            Assert.Equal(script.Calls, course.Count("calls"));

            string launch = course.Text("launch");
            Assert.True(course.Truth("normal-completion"), launch);
            Assert.Equal(FixtureEntryChild.Completed.ToString(CultureInfo.InvariantCulture), course.Token("exit-code"));
            Assert.Equal(0, course.Count("live-members"));
            Assert.False(course.Truth("timed-out"), launch);
            Assert.True(course.Truth("drained"), launch);
            Assert.Null(course.Text("transport"));
            Assert.Equal("0", course.Text("runner-exit"));

            Assert.Equal(ShippingRuntimeCommand.Executable, Path.GetFileName(course.Text("runtime-image")));
            Assert.Equal(PinnedBrowserImage.Image, course.Text("browser-image"));
            Assert.Contains(course.MemberImages, image => string.Equals(image, course.Text("runtime-image"), StringComparison.OrdinalIgnoreCase));
            Assert.Contains(course.MemberImages, image => string.Equals(image, PinnedBrowserImage.Image, StringComparison.OrdinalIgnoreCase));

            Assert.Equal(script.Calls, course.Answers.Count);
            Assert.Equal("OK", course.Answers[0]);
            // [Constraint] A row's failure text names its index and command only, never its authored values: the
            //   login rows carry the closed lab credentials, and a receipt, TRX or stdout must not.
            for (int at = 0; at < script.Rows.Count; at++)
                Assert.True(course.Answers[at + 2].StartsWith("Passed: ", StringComparison.Ordinal),
                    "row " + (at + 1) + " " + script.Rows[at][0] + " answered: " + course.Answers[at + 2]);
            Assert.StartsWith("Released: Succeeded", course.Answers[script.Rows.Count + 2]);
            Assert.Equal(Void, course.Answers[script.Rows.Count + 3]);

            string[] execution = course.Execution;
            Assert.NotNull(execution);
            Assert.Equal("Mega " + execution[0], course.Answers[1]);
            Assert.Equal(1, course.Count("listed"));
            Assert.Contains("execution " + execution[0] + " " + execution[1] + "\r\n  references: " + references, course.LocateText);

            List<TimelineCommand> commands = TimelineText.Commands(course.RowsText);
            Assert.Equal(script.Rows.Count, commands.Count);
            for (int at = 0; at < commands.Count; at++)
            {
                TimelineNode meaning = commands[at].Fact["meaning"];
                Assert.Equal("Completed", commands[at].Stage);
                Assert.Equal("0", commands[at].Fact["soft-failures"].Value);
                Assert.Equal((at + 1).ToString(CultureInfo.InvariantCulture), meaning["authored-id"].Value);
                Assert.Equal(GigaWalkingCourse.Page, meaning["page"].Value);
                Assert.Equal(GigaWalkingCourse.Group, meaning["group"].Value);
                Assert.True(script.Rows[at].SequenceEqual(meaning["fields"].Items.Select(field => field.Value)),
                    "row " + (at + 1) + " " + script.Rows[at][0] + ": the recorded authored fields differ from the authored row");
            }

            // [Constraint] ReviewText.Overview writes one "overview: <status>" line, one "final: <true|false>" line
            //   and, when it holds an overview, exactly one spine line
            //   "spine: execution <id>, references run <r>, test <t>, attempt <a>, terminal <identity> <outcome>,
            //   completeness <completeness>, policy <kind>". Its live-summary line carries its own ", terminal … ,
            //   completeness …" too, so every spine fact is asserted on that one spine line rather than anywhere in
            //   the text. The terminal identity and the completeness value are the record's own and are not expected
            //   here; the outcome and the policy are.
            Assert.Equal("overview: Found", OnlyLine(course.OverviewText, "overview: "));
            Assert.Equal("final: true", OnlyLine(course.OverviewText, "final: "));
            string spine = OnlyLine(course.OverviewText, "spine: ");
            Assert.StartsWith("spine: execution " + execution[0] + ", references " + references + ", terminal ", spine);
            Assert.Contains(" Succeeded, completeness ", spine);
            Assert.EndsWith(", policy Resolved", spine);

            string record = RequiredFile("MEGA_TEST_GIGA_ORACLE_RECORD");
            string receipt = Required("MEGA_TEST_GIGA_ORACLE_RECORD_SHA256");
            Assert.Matches("^[0-9a-f]{64}$", receipt);
            Assert.Equal(receipt, Sha256(record));
            var sealedRecord = new List<string>(File.ReadAllLines(record));
            Assert.Contains("  \"schemaVersion\": \"giga-independent-oracle/v1\",", sealedRecord);
            Assert.Contains("  \"runIdentity\": \"" + runIdentity + "\",", sealedRecord);
            Assert.Contains("  \"gigaRepositoryCoordinate\": \"" + GigaWalkingTruth.RuntimeCoordinate + "\",", sealedRecord);
            Assert.Contains("  \"terminalDisposition\": \"COMPLETED\",", sealedRecord);
            Assert.Equal(new[]
            {
                "    \"id\": \"" + GigaWalkingTruth.ScenarioId + "\",",
                "    \"version\": " + GigaWalkingTruth.ScenarioVersion + ",",
                "    \"profile\": \"" + GigaWalkingTruth.RuntimeProfile + "\"",
            }, Block(sealedRecord, "scenario"));
            List<string> correlation = Block(sealedRecord, "correlation");
            Assert.Contains("    \"runIdentity\": \"" + runIdentity + "\",", correlation);
            Assert.Contains("    \"gigaRepositoryCoordinate\": \"" + GigaWalkingTruth.RuntimeCoordinate + "\"", correlation);
            List<string> completeness = Block(sealedRecord, "completeness");
            Assert.Contains("    \"status\": \"COMPLETE\",", completeness);
            Assert.Contains("    \"terminalEventPresent\": true,", completeness);
            List<string> finalState = Block(sealedRecord, "finalGigaState");
            foreach (KeyValuePair<string, string> fact in GigaWalkingTruth.FinalState())
                Assert.Contains("    \"" + fact.Key + "\": " + fact.Value + ",", finalState);
        }

        // [Constraint] The one line of a shipping review view that begins with this prefix, as ReviewText writes its
        //   CRLF-separated lines. Exactly one must; none and several both fail, so a fact is never read off a
        //   neighbouring line that happens to share a fragment.
        private static string OnlyLine(string view, string prefix)
        {
            string[] matched = view.Split(new[] { "\r\n" }, StringSplitOptions.None)
                .Where(line => line.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
            Assert.True(matched.Length == 1, "the review view holds " + matched.Length + " lines beginning \"" + prefix + "\"");
            return matched[0];
        }

        // [Constraint] One top-level object's own member lines, between its opening line and its own two-space close;
        //   a nested object or array stays inside because its lines are indented deeper. Throws when the object is
        //   not printed or not closed, so a changed record shape never reads as a satisfied expectation.
        private static List<string> Block(List<string> record, string name)
        {
            int opened = record.IndexOf("  \"" + name + "\": {");
            Assert.True(opened >= 0, "the sealed record prints no " + name + " object");
            var members = new List<string>();
            for (int at = opened + 1; at < record.Count; at++)
            {
                if (record[at] == "  }," || record[at] == "  }") return members;
                members.Add(record[at]);
            }
            throw new InvalidDataException("the sealed record's " + name + " object is unclosed");
        }

        private static string Required(string name)
        {
            string value = Environment.GetEnvironmentVariable(name);
            Assert.False(string.IsNullOrEmpty(value), "the mandatory explicit course input is missing: " + name);
            return value;
        }

        private static string RequiredDirectory(string name)
        {
            string path = Rooted(name);
            Assert.True(Directory.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0,
                name + " is not an existing ordinary directory: " + path);
            return path;
        }

        private static string RequiredFile(string name)
        {
            string path = Rooted(name);
            Assert.True(File.Exists(path), name + " is not an existing file: " + path);
            return path;
        }

        private static string Rooted(string name)
        {
            string value = Required(name);
            Assert.True(Path.IsPathRooted(value), name + " must be an absolute path: " + value);
            return Path.GetFullPath(value);
        }

        private static string Sha256(string path)
        {
            using (SHA256 hash = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
                return string.Concat(hash.ComputeHash(stream).Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        }
    }
}
