// ◆ The shipping review rows timeline over a real record written through the stock runner, the live host and an owned
//   Chrome page: every printed command field read back exactly.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] Composition as StockRunnerBrowserSessionProductTest: the stock FitSharp runner over stdio Slim, the
    //   shipping host, the pinned Chrome image and the shipping review EXE, all in owned Jobs; observed only through
    //   Slim answers and the shipping reads, the rows text parsed by TimelineText (CommandFactText's grammar).
    public sealed class ReviewTimelineProductTest
    {
        private const string Value = "  Hello Mega 𝄞 ";
        private const string Page = "Page\tΩ ";
        private const string Group = " Group 𝄞";

        // [Constraint] THIS-host staged deployment profile: a fresh real stock producer supplies every required
        //   artifact. Whole copied publication reads use an empty configured source root; independent fault copies
        //   discriminate that route. Fresh browser courses decode the extracted media in separate roots.
        [Fact]
        public void OfflineReview_ReadsCopiedQualifiedArtifactsAndWholeSeries_WithoutSourceRecords_AndReloadsFromStage()
        {
            PortableReviewCase.WithCase(portable =>
            {
                CommandRun stage = portable.VerifyStage();
                AssertPortableCommand(stage, 0);
                Assert.Contains("PASS stage ", stage.Output);
                Assert.Contains("(equals the expected hash)", stage.Output);
                CommandRun stageFault = portable.VerifyFaultedStage();
                AssertPortableCommand(stageFault, 1);
                Assert.Contains("does not match stage-manifest.json", stageFault.Output);
                Assert.Contains("Encodes_EvidenceVideos.dll", stageFault.Output);
                Assert.Equal(1, portable.StageChangedFiles);

                SlimRun producer = portable.Produce();
                AssertPortableSlim(producer, portable.RuntimeImage);
                Assert.Equal(11, producer.Answers.Length);
                foreach (int answer in new[] { 2, 3, 4, 6, 8 }) Assert.StartsWith("Passed: ", producer.Answers[answer]);
                Assert.Equal("Neutral: ", producer.Answers[5]);
                Assert.Equal("FailedContinue: ", PortableArgumentMessage(producer.Answers[7]));
                Assert.Equal("Released: Failed", producer.Answers[9]);
                Assert.Equal("/__VOID__/", producer.Answers[10]);

                Located located = portable.Locate();
                AssertPortableCommand(located.Run, 0);
                LocatedExecution execution = located.ByReferences(portable.References);
                Assert.NotNull(execution);
                Assert.Equal("Mega " + execution.ExecutionId, producer.Answers[1]);
                portable.SetExecution(execution);
                AssertPortableCommand(portable.FinalWait(), 0);
                Assert.Contains("readiness: Published", portable.FinalWaitReport);

                PortableReviewSnapshot original = portable.ReadSource();
                AssertPortableSnapshot(original);
                Assert.Equal(7, original.Commands.Count);
                Assert.Equal("Neutral", original.Commands[3].Fact["classification"].Value);
                Assert.Equal("WaitExpired", original.Commands[3].Fact["result"]["kind"].Value);
                Assert.Equal("0", original.Commands[3].Fact["soft-failures"].Value);
                Assert.Equal("ContinuationPermitted", original.Commands[5].Fact["classification"].Value);
                Assert.Equal("WaitExpired", original.Commands[5].Fact["result"]["kind"].Value);
                Assert.Equal("1", original.Commands[5].Fact["soft-failures"].Value);
                Assert.Contains(" ContinuedFailure Completed output " + original.Video.Flags, original.Rows);

                PortableExport sourceStill = portable.ExportSource(original.Still, "source-still.jpg");
                PortableExport sourceVideo = portable.ExportSource(original.Video, "source-video.mp4");
                AssertPortableExport(sourceStill, original.Still);
                AssertPortableExport(sourceVideo, original.Video);
                portable.FreezeOriginalAndCopy();
                Assert.True(portable.ReceivingSourceIsEmpty());

                PortableReviewSnapshot received = portable.ReadReceiving();
                AssertPortableSnapshot(received);
                AssertPortableSame(original, received);
                PortableExport still = portable.ExportReceiving(original.Still, "received-still.jpg");
                PortableExport video = portable.ExportReceiving(original.Video, "received-video.mp4");
                AssertPortableExport(still, original.Still);
                AssertPortableExport(video, original.Video);
                Assert.Equal(sourceStill.Sha256, still.Sha256);
                Assert.Equal(sourceVideo.Sha256, video.Sha256);

                PortableAbsentReads absent = portable.ReadEmptyPublication();
                AssertPortableCommand(absent.Overview, 1);
                Assert.Contains("overview: Absent", absent.Overview.Output);
                AssertPortableCommand(absent.Rows, 1);
                Assert.Contains("rows: Absent", absent.Rows.Output);
                AssertPortableCommand(absent.Series, 1);
                Assert.Contains("series: Unavailable (ExpectedDataMissing)", absent.Series.Output);
                AssertPortableCommand(absent.Evidence.Command, 1);
                Assert.Contains("evidence: Missing", absent.Evidence.Command.Output);
                Assert.False(absent.Evidence.Exists);

                PortableExport substituted = portable.SubstituteReference();
                AssertPortableCommand(substituted.Command, 1);
                Assert.Contains("evidence: Missing", substituted.Command.Output);
                Assert.False(substituted.Exists);
                PortableExport payloadFault = portable.ReadFaultedPayload();
                AssertPortableCommand(payloadFault.Command, 1);
                Assert.Contains("evidence: Unavailable (DigestMismatch)", payloadFault.Command.Output);
                Assert.False(payloadFault.Exists);
                Assert.Equal(1, portable.PayloadChangedFiles);
                Assert.Equal(1, portable.PayloadChangedBytes);
                CommandRun seriesFault = portable.ReadFaultedSeries();
                AssertPortableCommand(seriesFault, 1);
                Assert.Contains("series: Unavailable (DigestMismatch)", seriesFault.Output);
                Assert.Equal(1, portable.SeriesChangedFiles);
                Assert.Equal(1, portable.SeriesChangedBytes);

                // [Constraint] Invalid-media arrangements must observe distinct decoder failure markers. DOM load
                //   or metadata alone cannot establish decoded media; verification uses the public text grammar.
                AssertPortableDecoder(portable.Decode(still.Path, video.Path, false), portable.RuntimeImage);
                AssertPortableDecoder(portable.Decode(still.Path, video.Path, true), portable.RuntimeImage);
                PortableReviewSnapshot reloaded = portable.ReadReceiving();
                AssertPortableSnapshot(reloaded);
                AssertPortableSame(original, reloaded);
                PortableExport reloadedStill = portable.ExportReceiving(original.Still, "reloaded-still.jpg");
                PortableExport reloadedVideo = portable.ExportReceiving(original.Video, "reloaded-video.mp4");
                AssertPortableExport(reloadedStill, original.Still);
                AssertPortableExport(reloadedVideo, original.Video);
                Assert.Equal(still.Sha256, reloadedStill.Sha256);
                Assert.Equal(video.Sha256, reloadedVideo.Sha256);
                AssertPortableDecoder(portable.Decode(reloadedStill.Path, reloadedVideo.Path, false), portable.RuntimeImage);

                portable.Audit();
                Assert.True(portable.OriginalUnchanged);
                Assert.True(portable.HealthyCopyUnchanged);
                Assert.True(portable.StageUnchanged);
                Assert.True(portable.ReceivingSourceIsEmpty());
                Assert.All(portable.Jobs, job => Assert.True(job.NormalCompletion && job.LauncherConsoleAttached &&
                    !job.MembershipChanged && job.RootExitEstablished && job.LiveMembers == 0 &&
                    !job.ForcedCleanup && job.CleanupConfirmed, job.Describe()));
            });
        }

        private static void AssertPortableCommand(CommandRun run, int exit)
        {
            Assert.True(run.Launch.NormalCompletion && run.Launch.ExitCode == exit, run.Describe());
        }

        private static void AssertPortableSlim(SlimRun run, string runtime)
        {
            Assert.True(run.Launch.NormalCompletion && run.Launch.ExitCode == FixtureEntryChild.Completed &&
                run.Transport == null && run.RunnerExit == "0" && run.Drained, run.Describe());
            Assert.Equal("OK", run.Answers[0]);
            SlimObservation observed = Assert.Single(run.Observations);
            Assert.Contains(observed.Members, member => string.Equals(member.Image, runtime, StringComparison.OrdinalIgnoreCase));
            Assert.Contains(observed.Members, member => string.Equals(member.Image, PinnedBrowserImage.Image, StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(null, observed.Mapped);
            string deployment = Path.Combine(run.CaseRoot, "runner");
            string folder = deployment.Substring(2) + "\\";
            var copied = new HashSet<string>(Directory.GetFiles(deployment).Select(Path.GetFileName), StringComparer.OrdinalIgnoreCase);
            var mapped = observed.Mapped.Where(path => copied.Contains(Path.GetFileName(path))).ToArray();
            Assert.Contains(mapped, path => string.Equals(Path.GetFileName(path), StockRunnerCase.FixtureAssembly, StringComparison.OrdinalIgnoreCase));
            Assert.All(mapped, path => Assert.True(path.EndsWith(folder + Path.GetFileName(path), StringComparison.OrdinalIgnoreCase), path));
            Assert.Equal(mapped.Length, mapped.Select(path => Path.GetFileName(path).ToUpperInvariant()).Distinct().Count());
            Assert.Null(run.Killed);
        }

        private static void AssertPortableDecoder(SlimRun run, string runtime)
        {
            AssertPortableSlim(run, runtime);
            Assert.Equal(10, run.Answers.Length);
            foreach (string answer in run.Answers.Skip(2).Take(6)) Assert.StartsWith("Passed: ", answer);
            Assert.Equal("Released: Succeeded", run.Answers[8]);
            Assert.Equal("/__VOID__/", run.Answers[9]);
        }

        private static void AssertPortableSnapshot(PortableReviewSnapshot snapshot)
        {
            AssertPortableCommand(snapshot.Overview, 0);
            Assert.Contains("overview: Found", snapshot.Overview.Output);
            Assert.Contains("final: true", snapshot.Overview.Output);
            Assert.Contains(" Failed, completeness Complete, policy Resolved", snapshot.Overview.Output);
            Assert.Equal("WaitCondition", snapshot.FrameIntent);
            Assert.Equal("ContinuationPermitted", snapshot.FrameClassification);
            Assert.Equal("WaitExpired", snapshot.FrameResult);
            Assert.Equal(TimeSpan.FromSeconds(2).Ticks, snapshot.FrameTimeout);
            Assert.True(snapshot.FrameElapsed.HasValue && snapshot.FrameElapsed.Value >= snapshot.FrameTimeout, snapshot.FrameWitnessDescription);
            Assert.False(string.IsNullOrEmpty(snapshot.FrameDomain));
            Assert.False(string.IsNullOrEmpty(snapshot.FrameWindow));
            Assert.NotNull(snapshot.FrameInput);
            Assert.True(snapshot.FrameReceipt > snapshot.FrameInteriorFrom && snapshot.FrameReceipt < snapshot.FrameInteriorTo, snapshot.FrameWitnessDescription);
            Assert.Contains(snapshot.FrameInput, snapshot.FrameWindowRows);
            Assert.NotEmpty(snapshot.FrameWindowPages);
            Assert.All(snapshot.FrameWindowPages, page => { AssertPortableCommand(page, 0); Assert.Contains("rows: Found", page.Output); Assert.Contains("final: true", page.Output); });
            Assert.Matches("^[0-9a-f]{64}$", snapshot.ManifestDigest ?? "");
            Assert.Matches("^[0-9a-f]{64}$", snapshot.FoundationDigest ?? "");
            Assert.True(snapshot.SeriesCount > 0);
            Assert.NotEmpty(snapshot.RowPages);
            Assert.All(snapshot.RowPages, page => { AssertPortableCommand(page, 0); Assert.Contains("rows: Found", page.Output); Assert.Contains("final: true", page.Output); });
            Assert.All(snapshot.SeriesPages, page => { AssertPortableCommand(page, 0); Assert.Contains("series: Read", page.Output); });
            Assert.Equal(snapshot.SeriesCount, (long)snapshot.Samples.Count);
            // [Constraint] every recorded sample declares its own-process count through the shipping read, and this
            //   real series records at least one own process (the loop samples Self first), so the projection carries
            //   actual recorded data and not only count rows. The shape pins the sample index, the ordinal, the
            //   recorded identity and each value's own disposition; a value a correct renderer never emits (the
            //   literal "Observed" standing in for the number it would otherwise print) is rejected, only a number or
            //   Absent/Unavailable is legitimate.
            Assert.Equal(snapshot.SeriesCount, (long)snapshot.OwnProcesses.Count(line => line.StartsWith("own-processes ", StringComparison.Ordinal)));
            string[] entries = snapshot.OwnProcesses.Where(line => line.StartsWith("own-process ", StringComparison.Ordinal)).ToArray();
            Assert.NotEmpty(entries);
            Assert.All(entries, line => Assert.Matches(
                @"^own-process [0-9]+ [0-9]+ identity (none|\( pid [0-9]+ start-ticks [0-9]+ start-offset-ticks -?[0-9]+ scope (none|""[^""]*"") scope-kind (none|[A-Za-z]+) \))"
                + @" cpu-permille (-?[0-9]+|Absent|Unavailable) processor-time-ticks (-?[0-9]+|Absent|Unavailable)"
                + @" private-bytes (-?[0-9]+|Absent|Unavailable) io-read-bytes (-?[0-9]+|Absent|Unavailable)"
                + @" io-write-bytes (-?[0-9]+|Absent|Unavailable)$", line));
            Assert.All(snapshot.OwnProcesses.Where(line => line.StartsWith("own-processes ", StringComparison.Ordinal)),
                line => Assert.Matches(@"^own-processes [0-9]+ (missing|count [0-9]+)$", line));
            // [Constraint] a course prerequisite for this particular real portable series, not a universal guarantee
            //   that every OS read always succeeds: the cadence loop samples Self with a real identity, so this run
            //   must show at least one entry with an actual identity block and at least one actual numeric metric, or
            //   the projection would falsely pass on nothing but "none"/Unavailable rows. Unknown values stay legal
            //   elsewhere (a denied or unreadable field, or an entry the loop could not identify).
            Assert.Contains(entries, line => line.Contains("identity ( pid "));
            Assert.Contains(entries, line => Regex.IsMatch(line, @"(cpu-permille|processor-time-ticks|private-bytes|io-read-bytes|io-write-bytes) -?[0-9]+"));
            // [Constraint] the distinct prefixes keep the existing consumers honest: no own row is counted as a
            //   sample row, and the sample rows carry no own-process field.
            Assert.DoesNotContain(snapshot.OwnProcesses, line => line.StartsWith("sample ", StringComparison.Ordinal));
            Assert.All(snapshot.Samples, line => Assert.DoesNotContain("own-process", line));
            Assert.NotNull(snapshot.Still);
            Assert.NotNull(snapshot.Video);
            string completedJob = snapshot.Lines.Single(line => line.StartsWith("job ", StringComparison.Ordinal) && line.Contains(" ContinuedFailure Completed output " + snapshot.Video.Flags));
            Assert.Contains(completedJob, snapshot.FrameWindowRows);
            Assert.True(snapshot.Still.Length > 0 && snapshot.Video.Length > 0);
            Assert.Contains(snapshot.Still.IndexLine, snapshot.Lines);
            Assert.Contains(" payload Present review-copy true", snapshot.Still.IndexLine);
            Assert.Contains(" use AdmittedStill ", snapshot.Still.IndexLine);
            Assert.Contains(" payload Present review-copy true", snapshot.Video.IndexLine);
            Assert.Contains(" use VideoOutput ", snapshot.Video.IndexLine);
            // [Constraint] The shipping/portable leg of the bounded AttemptSummary disclosure, qualified by the SAME
            //   job identity as completedJob (never by adjacency or count alone). An intended healthy/uninterrupted
            //   run does not bound resource deferrals: the stock admission's own CpuBusy pending report can defer
            //   before any attempt opens (incrementing DeferralsBeforeFirst), and a mid-attempt pause can defer an
            //   open attempt and require a fresh opening to complete (incrementing Opened/LatestNumber together) --
            //   both legitimate on a perfectly healthy course. Pinning those to a literal would false-red a valid
            //   run; this course asserts only the producer-justified relations: a positive opened count, the latest
            //   attempt's Number coherent with that same count (never assumed to be one), State Completed, and no
            //   attempt ever found unclosed here -- this course never interrupts a worker, so it establishes that
            //   fact directly rather than deferring to another scenario's course.
            PortableAttemptSummary attempts = ParseJobAttempts(snapshot.Lines, JobIdentity(completedJob));
            Assert.True(attempts.Opened >= 1, "expected at least one opened attempt for " + JobIdentity(completedJob));
            Assert.Equal(0, attempts.FoundOpenCount);
            Assert.True(attempts.LatestPresent, "expected a present latest attempt for " + JobIdentity(completedJob));
            Assert.Equal(attempts.Opened, attempts.LatestNumber);
            Assert.Equal("Completed", attempts.LatestState);
            Assert.False(attempts.LastFoundOpenPresent, "expected no found-unclosed attempt for " + JobIdentity(completedJob));
        }

        private static void AssertPortableSame(PortableReviewSnapshot expected, PortableReviewSnapshot actual)
        {
            Assert.Equal(expected.Overview.Output, actual.Overview.Output);
            Assert.Equal(expected.ManifestDigest, actual.ManifestDigest);
            Assert.Equal(expected.FoundationDigest, actual.FoundationDigest);
            Assert.Equal(expected.Lines.ToArray(), actual.Lines.ToArray());
            Assert.Equal(expected.SeriesFlags, actual.SeriesFlags);
            Assert.Equal(expected.Samples.ToArray(), actual.Samples.ToArray());
            // [Constraint] the recorded own-process projection survives source, copy and reload exactly: same rows,
            //   same order, same sample indexes and ordinals, same recorded identities and the same Measured
            //   dispositions. The whole page text is not compared here, so this is its own named promise.
            Assert.Equal(expected.OwnProcesses.ToArray(), actual.OwnProcesses.ToArray());
            Assert.Equal(expected.Still.Flags, actual.Still.Flags);
            Assert.Equal(expected.Video.Flags, actual.Video.Flags);
            // [Constraint] Exact source/receiving equality for the job-attempts line, qualified by each side's own
            //   completed-job identity (not by position in Lines): the whole-Lines equality above already implies
            //   this, but the job-attempts line is pinned here explicitly, by identity, as its own named promise.
            string expectedJob = expected.Lines.Single(line => line.StartsWith("job ", StringComparison.Ordinal) && line.Contains(" ContinuedFailure Completed output " + expected.Video.Flags));
            string actualJob = actual.Lines.Single(line => line.StartsWith("job ", StringComparison.Ordinal) && line.Contains(" ContinuedFailure Completed output " + actual.Video.Flags));
            string expectedIdentity = JobIdentity(expectedJob);
            string actualIdentity = JobIdentity(actualJob);
            Assert.Equal(expectedIdentity, actualIdentity);
            Assert.Equal(SingleJobAttemptsLine(expected.Lines, expectedIdentity), SingleJobAttemptsLine(actual.Lines, actualIdentity));
        }

        // [Constraint] The job's identity as the rows grammar writes it: "<execution>/<job> trigger <trigger>".
        //   Owned by this scenario only; not shared with AcceptedVideoWorkerLossProductTest's own, separate parser.
        private static string JobIdentity(string jobLine)
        {
            string[] parts = jobLine.Split(' ');
            return parts[1] + " trigger " + parts[3];
        }

        private static string SingleJobAttemptsLine(List<string> lines, string jobIdentity)
        {
            string prefix = "job-attempts " + jobIdentity + " ";
            string[] found = lines.Where(line => line.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
            Assert.True(found.Length == 1, "expected exactly one job-attempts line for " + jobIdentity);
            return found[0];
        }

        // [Constraint] A light, bounded read of the settled grammar's summary counts and the latest attempt's
        //   number/state only: "job-attempts <execution>/<job> trigger <trigger> opened <count> found-open-count
        //   <count> deferrals-before-first <count> latest <AttemptFact-or-none> last-found-open
        //   <AttemptFact-or-none>", or the typed "unavailable" in place of the whole summary, recognized and named
        //   explicitly since this course positively requires an available summary. This scenario never interrupts
        //   a worker, so it reads no pid/birth/instant field; DeferralsBeforeFirst is parsed only to keep the
        //   cursor aligned -- an intended healthy run does not bound it, so the Fact asserts no value for it.
        private struct PortableAttemptSummary
        {
            internal int Opened, FoundOpenCount, DeferralsBeforeFirst, LatestNumber;
            internal bool LatestPresent, LastFoundOpenPresent;
            internal string LatestState;
        }

        private static PortableAttemptSummary ParseJobAttempts(List<string> lines, string jobIdentity)
        {
            string[] tokens = SingleJobAttemptsLine(lines, jobIdentity).Split(' ');
            // [Constraint] skips "job-attempts", "<execution>/<job>", "trigger", "<triggerId>".
            int i = 4;
            Assert.False(tokens.Length > i && tokens[i] == "unavailable",
                "this course requires an available attempt summary for " + jobIdentity + ", but the job-attempts line reports it unavailable");
            Assert.Equal("opened", tokens[i++]);
            var summary = new PortableAttemptSummary { Opened = int.Parse(tokens[i++], CultureInfo.InvariantCulture) };
            Assert.Equal("found-open-count", tokens[i++]);
            summary.FoundOpenCount = int.Parse(tokens[i++], CultureInfo.InvariantCulture);
            Assert.Equal("deferrals-before-first", tokens[i++]);
            summary.DeferralsBeforeFirst = int.Parse(tokens[i++], CultureInfo.InvariantCulture);
            Assert.Equal("latest", tokens[i++]);
            summary.LatestPresent = tokens[i] != "none";
            if (summary.LatestPresent)
            {
                Assert.Equal("number", tokens[i++]);
                summary.LatestNumber = int.Parse(tokens[i++], CultureInfo.InvariantCulture);
                i = SkipAttemptTail(tokens, i, out summary.LatestState);
            }
            else i++;
            Assert.Equal("last-found-open", tokens[i++]);
            summary.LastFoundOpenPresent = tokens[i] != "none";
            if (summary.LastFoundOpenPresent)
            {
                string unused;
                Assert.Equal("number", tokens[i++]);
                // [Constraint] the number value is skipped; this scenario does not need it.
                i++;
                i = SkipAttemptTail(tokens, i, out unused);
            }
            else i++;
            Assert.Equal(tokens.Length, i);
            return summary;
        }

        // [Constraint] Past "number <n>": "id <id> pid <pid> birth <instant> <state> opened <OT-or-none>
        //   found-open <OT-or-none>", where an OT is nine space-separated fields or the literal "none". Skips
        //   id/pid/birth/opened/found-open positionally; only State is read, since this scenario asserts no exit,
        //   cause or death-time meaning from any of the others.
        private static int SkipAttemptTail(string[] tokens, int i, out string state)
        {
            Assert.Equal("id", tokens[i++]); i++;
            Assert.Equal("pid", tokens[i++]); i++;
            Assert.Equal("birth", tokens[i++]); i++;
            state = tokens[i++];
            Assert.Equal("opened", tokens[i++]); i = tokens[i] == "none" ? i + 1 : i + 9;
            Assert.Equal("found-open", tokens[i++]); i = tokens[i] == "none" ? i + 1 : i + 9;
            return i;
        }

        private static void AssertPortableExport(PortableExport export, PortableEvidenceReference reference)
        {
            AssertPortableCommand(export.Command, 0);
            Assert.Contains("evidence: Bytes", export.Command.Output);
            Assert.True(export.Exists);
            Assert.Equal(reference.Length, export.Length);
            Assert.Equal(reference.Sha256, export.Sha256);
        }

        private static string PortableArgumentMessage(string answer)
        {
            Assert.StartsWith("__EXCEPTION__:", answer);
            const string marker = "System.ArgumentException: ";
            int at = answer.IndexOf(marker, StringComparison.Ordinal);
            Assert.True(at >= 0, answer);
            return answer.Substring(at + marker.Length).Split(new[] { "\r\n", "\n" }, StringSplitOptions.None)[0];
        }

        // [Constraint] Oracle (REQ-022, REQ-038): after a passing script, the rows view prints one command line per
        //   forwarded row, in order, each Completed and Continue, whose fact holds: the located execution and the
        //   prefix's admission; the meaning's authored id and row as authored, the intent and command, the target
        //   (empty where the row has none), group and page exactly (TAB, untrimmed text and a supplementary
        //   character), the fields exactly the command followed by the TAB-split fields (a trailing TAB's empty
        //   cell kept), the session ("" before and while establishing, then the established session's id), wait
        //   NotAWait, row key none, the effective timeout and its source (the "default" 10 s before the setting, then
        //   the "set" 30 s); continuation-permitted classification for verifications and blocking for every other
        //   line; a start time; increasing admission revisions; an issuance (attempt, reason First, a later revision)
        //   for the session and text-entry lines, which ask an attempt, and none for the others; result
        //   Succeeded with, for a verification, its one observed detail whose cell compares expected and actual
        //   exactly and matched; uncertainty None, no uncertain observations, no soft failure. An absent value is
        //   none, never an empty string. Its lifecycle lines (REQ-040) parse completely: exactly one participant,
        //   since the session's Open reports only the Chrome root it launched, printed as a "BrowserMember" (the
        //   browser box names no process as Chrome) with boundary and observation None, no command, source, session
        //   or authority end, and the exact pid and start time of the pinned Chrome root (no --type= switch) the
        //   case's Job held while the session was open; the terminal delivery prints Delivered; a NormalEnd is
        //   printed; no boundary loss is.
        [Fact]
        public void OfflineReview_RowsPrintEveryCommandField_OverARealRecord()
        {
            var live = new StockRunnerCase();
            var rows = new[]
            {
                new[] { "1", "SetOperationTimeout", "\t30000" },
                new[] { "2", "EstablishSession", live.Page },
                new[] { "3", "EnterText", "#field\t" + Value },
                new[] { "4", "VerifyProperty", "#field\tvalue\t" + Value },
                new[] { "5", "VerifyProperty", "#empty\ttext\t" },
                new[] { "6", "EndSession", "" },
            };
            var steps = new List<string>
            {
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", "attempt-T", "", "invocation-T", "runner-T", "script-T", "", "", ""),
            };
            foreach (string[] row in rows)
            {
                steps.Add(StockRunnerCase.Step("call", "ExecuteAuthoredRow", Page, row[0], Group, row[1], row[2]));
                if (row[1] == "EstablishSession") steps.Add(StockRunnerCase.Step("observe"));
            }
            steps.Add(StockRunnerCase.Step("call", "EndExecution"));
            steps.Add(StockRunnerCase.Step("call", "Dispose"));
            SlimRun run = live.Run(steps.ToArray());
            Assert.True(run.Launch.NormalCompletion && run.Transport == null && run.RunnerExit == "0" && run.Drained && run.Answers.Length == steps.Count - 1, run.Describe());
            foreach (string answer in run.Answers.Skip(2).Take(rows.Length)) Assert.True(answer.StartsWith("Passed: ", StringComparison.Ordinal), run.Describe());
            Assert.StartsWith("Released: Succeeded", run.Answers[2 + rows.Length]);

            Located located = live.Locate();
            LocatedExecution execution = located.ByReferences("run runner-T, test script-T, attempt attempt-T");
            Assert.True(located.Executions.Count == 1 && execution != null, run.Describe() + " locate: " + located.Run.Describe());
            CommandRun view = live.Command("--mega-review", "rows", "--execution", execution.ExecutionId, execution.ActivationId, "--max-items", "100");
            Assert.True(view.Launch.NormalCompletion && view.Launch.ExitCode == 0, view.Describe());
            List<TimelineCommand> commands = TimelineText.Commands(view.Output);
            Assert.True(commands.Count == rows.Length, view.Output);

            string session = null;
            long revision = 0;
            for (int i = 0; i < rows.Length; i++)
            {
                TimelineCommand command = commands[i];
                TimelineNode fact = command.Fact;
                string[] cells = new[] { rows[i][1] }.Concat(rows[i][2].Split('\t')).ToArray();
                string intent = rows[i][1];
                bool verification = intent == "VerifyProperty";
                bool effect = intent == "EstablishSession" || intent == "EnterText" || intent == "EndSession";
                string where = "row " + rows[i][0] + ": " + command.Line;

                Assert.True(command.Sequence == i + 1 && command.Stage == "Completed" && command.Continuation == "Continue", where);
                Assert.Equal(execution.ExecutionId, fact["execution"].Value);
                Assert.Equal(command.Admission, fact["admission"].Value);

                TimelineNode meaning = fact["meaning"];
                Assert.Equal(rows[i][0], meaning["authored-id"].Value);
                Assert.Equal(rows[i][0], meaning["row"].Value);
                Assert.Equal(intent, meaning["intent"].Value);
                Assert.Equal(intent, meaning["command"].Value);
                Assert.Equal("text", meaning["target"].Kind);
                Assert.Equal(cells[1], meaning["target"].Value);
                Assert.Equal(Group, meaning["group"].Value);
                Assert.Equal(Page, meaning["page"].Value);
                Assert.Equal(cells, meaning["fields"].Items.Select(f => f.Value).ToArray());
                Assert.All(meaning["fields"].Items, f => Assert.Equal("text", f.Kind));
                Assert.Equal(i < 2 ? "" : session, meaning["session"].Value);
                Assert.Equal("NotAWait", meaning["wait"].Value);
                Assert.True(meaning["row-key"].IsNone, where);
                Assert.Equal(i == 0 ? "100000000" : "300000000", meaning["timeout-ticks"].Value);
                Assert.Equal(i == 0 ? "default" : "set", meaning["timeout-source"].Value);

                Assert.Equal(verification ? "ContinuationPermitted" : "Blocking", fact["classification"].Value);
                Assert.True(fact["started"].Kind == "time" && fact["started"].TimeFields[0].Length > 0, where);
                long admitted = long.Parse(fact["admission-revision"].Value);
                Assert.True(admitted > revision, where);
                revision = admitted;
                if (effect)
                {
                    TimelineNode issuance = fact["issuance"];
                    Assert.True(issuance.Kind == "group" && !string.IsNullOrEmpty(issuance["attempt"].Value) && issuance["reason"].Value == "First" && long.Parse(issuance["revision"].Value) > admitted, where);
                }
                else Assert.True(fact["issuance"].IsNone, where);

                TimelineNode result = fact["result"];
                Assert.Equal("Succeeded", result["kind"].Value);
                TimelineNode observations = result["observations"];
                if (intent == "EstablishSession")
                {
                    session = observations["session"]["id"].Value;
                    Assert.True(!string.IsNullOrEmpty(session) && observations["session"]["occurrence"].Value == "1", where);
                }
                if (verification)
                {
                    TimelineNode detail = observations["details"].Items.Single();
                    TimelineNode cell = detail["cells"].Items.Single();
                    Assert.Equal(cells[1], detail["id"].Value);
                    Assert.Equal(cells[3], cell["expected"].Value);
                    Assert.Equal(cells[3], cell["actual"].Value);
                    Assert.Equal("ordinal-equals", cell["matcher"].Value);
                    Assert.Equal("true", cell["matched"].Value);
                    Assert.Equal("true", observations["completion-observed"].Value);
                    Assert.NotEmpty(observations["polls"].Items);
                }
                Assert.Equal("None", fact["uncertainty"].Value);
                Assert.True(fact["fact-observations"].IsNone, where);
                Assert.Equal("0", fact["soft-failures"].Value);
            }

            List<TimelineLifecycle> lifecycle = TimelineText.Lifecycles(view.Output);
            Assert.All(lifecycle.Where(e => e.Kind == "Participant"), e => Assert.Equal("BrowserMember", e.Fact["participant"]["role"].Value));
            var participants = lifecycle.Where(e => e.Kind == "Participant").ToList();
            Assert.True(participants.Count == 1, view.Output);
            foreach (TimelineLifecycle entry in participants)
            {
                TimelineNode participant = entry.Fact["participant"];
                long utcTicks = long.Parse(participant["start-ticks"].Value) - long.Parse(participant["start-offset-ticks"].Value);
                Assert.True(entry.Fact["boundary"].Value == "None" && entry.Fact["observation"].Value == "None" && entry.Fact["delivery"].Value == "None", entry.Line);
                Assert.True(entry.Fact["command"].IsNone && entry.Fact["source"].IsNone && entry.Fact["session"].IsNone && entry.Fact["authority-end"].IsNone, entry.Line);
                Assert.Contains(run.Observations.Single().Members, m => m.Pid.ToString() == participant["pid"].Value && m.CreatedTicks == utcTicks && string.Equals(m.Image, PinnedBrowserImage.Image, StringComparison.OrdinalIgnoreCase) && m.CommandLine != null && !m.CommandLine.Contains("--type="));
            }
            TimelineLifecycle delivery = lifecycle.Single(e => e.Kind == "TerminalDelivery");
            Assert.True(delivery.Fact["delivery"].Value == "Delivered" && delivery.Fact["boundary"].Value == "None" && delivery.Fact["observation"].Value == "None" && delivery.Fact["participant"].IsNone, delivery.Line);
            Assert.Contains(lifecycle, e => e.Kind == "NormalEnd");
            Assert.DoesNotContain(lifecycle, e => e.Kind == "BoundaryObservation");
        }
    }
}
