// ◆ One stock runner drives execution A to a real accepted FailureVideo job, then successor execution B in the same
//   owned Job: A's own job is read Completed with its verified output while B's SAME authored supported command is
//   durably outstanding, and B then completes that actual operation and releases successfully.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] Composition: one StockRunnerCase (own data root, publication root, TEMP/TMP, settings file), one
    //   Slim child, one owned Job, two executions. A's release-kicked shared worker is launched uncontained, so it is
    //   a member of that one Job and keeps working while B runs; that is why A and B share one child rather than two
    //   runs. A accepts one real ContinuedFailure FailureVideo job from a ~2 s authored verification failure. B
    //   establishes its own Chrome session on this case's own page and waits, with a supported WaitCondition, for an
    //   element a real local timer appends after LatePageDelayMs.
    // [Constraint] What this Fact claims: A's accepted video became Completed and qualified inside an interval in
    //   which B's one authored supported command was durably outstanding, and B then completed that same authored
    //   operation and released successfully.
    // [Constraint] Which stage carries "outstanding" and what an unchanged revision establishes are owned by
    //   LiveSuccessorEncodingCompletionCase.OutstandingStage and SuccessorCommandRow.Revision; this Fact reads them
    //   and asserts no stage ordering of its own.
    // [Constraint] What outstanding does NOT mean, stated plainly: Admitted is a durable record stage spanning the
    //   whole authored line — its dispatch, the provider's own polling and its completion-record settlement. It is
    //   NOT proof that a native Chrome instruction was executing, or that the provider had been entered, at the
    //   instant A's job completed; for an effect-free intent the product records no issuance at all, so no public
    //   witness of dispatch exists and none is claimed. No CPU simultaneity, internal completion timestamp, process
    //   death time or speedup is claimed, and the export establishes byte and digest equality only, never that the
    //   MP4 decodes or plays. It does establish video completion inside an outstanding supported-command interval
    //   of the next execution.
    // [Constraint] Ordering comes from ONE observer reading the shipping live views in one thread, in a fixed order,
    //   under one monotonic course deadline; no clock domain is compared and no product instant is inferred.
    //   JobDisposition as a whole is NOT monotone, so the standing hold plus a positive Processing read, waited for
    //   on the same phase bound as every other phase, supply the before fact.
    // [Constraint] The hold is this case's own stimulus: an oplock on one of A's own accepted frame payloads, whose
    //   locator is composed from A's own public accepted reference and the current inventory adapter layout. That
    //   layout is a disclosed dependency of this case, never a product promise; a different storage adapter is an
    //   explicit unsupported prerequisite. No recovery call, no kick, no product API, grant or policy change.
    // [Constraint] A refused prerequisite is a red, never a weakened pass: no armed hold, no observed break, a job
    //   not positively Processing while held, an admission whose record moved or went missing, a stopped or
    //   deadlined observer course, an incomplete page, or an unsuccessful B operation each fail this Fact with what
    //   was actually read. The observer's own refusal and any cleanup refusal are reported separately.
    public sealed class LiveSuccessorEncodingCompletionProductTest
    {
        private const string Void = "/__VOID__/";
        private const string SlimException = "__EXCEPTION__:";
        private const int Answers = 15;

        [Fact]
        public void AcceptedVideoCompletes_WhileTheSuccessorExecutionsOwnAuthoredCommandIsOutstanding_ThenThatCommandPassesAndReleases()
        {
            using (var subject = new LiveSuccessorEncodingCompletionCase())
            {
                SlimRun run;
                try
                {
                    subject.Start();
                    run = subject.Runner.Run(Script(subject));
                }
                finally
                {
                    subject.Finish();
                }

                LiveSuccessorWitness witness = subject.Witness;
                Assert.True(witness.Refusal == null, "the observer refused: " + witness.Describe() + " | " + run.Describe());
                Assert.True(witness.CleanupRefusal == null, "the observer's own cleanup refused: " + witness.Describe());
                Assert.True(run.Launch.NormalCompletion && run.Launch.ExitCode == FixtureEntryChild.Completed, run.Describe());
                Assert.True(run.Transport == null && run.RunnerExit == "0" && run.Drained && run.Answers.Length == Answers, run.Describe());

                Assert.Equal("OK", run.Answers[0]);
                Assert.StartsWith("Mega ", run.Answers[1]);
                Assert.StartsWith("Passed:", run.Answers[2]);
                Assert.StartsWith("Passed:", run.Answers[3]);
                Assert.StartsWith(SlimException, run.Answers[4]);
                Assert.Contains("FailedContinue:", run.Answers[4]);
                Assert.StartsWith("Released: Failed", run.Answers[5]);
                Assert.Equal(Void, run.Answers[6]);

                Assert.Equal("OK", run.Answers[7]);
                Assert.StartsWith("Mega ", run.Answers[8]);
                foreach (string row in run.Answers.Skip(9).Take(4)) Assert.StartsWith("Passed:", row);
                Assert.StartsWith("Released: Succeeded", run.Answers[13]);
                Assert.Equal(Void, run.Answers[14]);

                string videoExecution = Execution(run.Answers[1]), successorExecution = Execution(run.Answers[8]);
                Assert.NotEqual(videoExecution, successorExecution);
                Assert.Equal(videoExecution, witness.VideoExecution.ExecutionId);
                Assert.Equal(successorExecution, witness.SuccessorExecution.ExecutionId);

                AssertCleanPage(witness.ArmRead);
                Assert.True(witness.HeldFrame != null && witness.HeldFrame.IsVideoInputUse, witness.Describe());
                AssertCapturedAtTheFrozenQuality(witness.HeldFrame, witness.HeldFrameBytes);
                Assert.True(witness.MarkerPublished && !string.IsNullOrEmpty(witness.HeldPayloadPath), witness.Describe());
                Assert.True(witness.BreakObserved, witness.Describe());

                AssertCleanPage(witness.OutstandingRead);
                Assert.True(witness.OutstandingCommand != null, witness.Describe());
                Assert.Equal(LiveSuccessorEncodingCompletionCase.OutstandingStage, witness.OutstandingCommand.Stage);
                Assert.Equal(LiveSuccessorEncodingCompletionCase.SuccessorWaitRow, witness.OutstandingCommand.Sequence);
                Assert.True(witness.OutstandingCommand.SelfConsistent, witness.OutstandingCommand.Describe());
                Assert.Equal(successorExecution, witness.OutstandingCommand.ExecutionId);

                AssertCleanPage(witness.PreCompletionRead);
                Assert.True(witness.PreCompletionJob != null, witness.Describe());
                Assert.Equal("Processing", witness.PreCompletionJob.Disposition);
                Assert.False(witness.PreCompletionJob.HasOutput, witness.PreCompletionJob.Describe());
                Assert.Equal(videoExecution, witness.PreCompletionJob.ExecutionId);

                Assert.True(witness.HoldReleased, witness.Describe());
                AssertCleanPage(witness.CompletedRead);
                Assert.True(witness.CompletedJob != null && witness.CompletedJob.Disposition == "Completed" && witness.CompletedJob.HasOutput, witness.Describe());
                Assert.Equal(witness.PreCompletionJob.QualifiedJobId, witness.CompletedJob.QualifiedJobId);

                AssertCleanPage(witness.StillOutstandingRead);
                Assert.True(witness.StillOutstandingCommand != null, witness.Describe());
                Assert.Equal(LiveSuccessorEncodingCompletionCase.OutstandingStage, witness.StillOutstandingCommand.Stage);
                Assert.Equal(witness.OutstandingCommand.AdmissionId, witness.StillOutstandingCommand.AdmissionId);
                Assert.Equal(witness.OutstandingCommand.Sequence, witness.StillOutstandingCommand.Sequence);
                Assert.Equal(witness.OutstandingCommand.Revision, witness.StillOutstandingCommand.Revision);

                SuccessorRead successorAfter = Rows(subject, witness.SuccessorExecution, "B after");
                AssertCleanPage(successorAfter);
                SuccessorCommandRow finished = SuccessorCommandRow.Parse(successorAfter.Run.Output)
                    .FirstOrDefault(command => command.Sequence == witness.OutstandingCommand.Sequence &&
                        string.Equals(command.AdmissionId, witness.OutstandingCommand.AdmissionId, StringComparison.Ordinal));
                Assert.True(finished != null, "B's own admission was missing from the later read: " + successorAfter.Describe());
                Assert.Equal(LiveSuccessorEncodingCompletionCase.CompletedStage, finished.Stage);
                Assert.True(finished.Revision > witness.OutstandingCommand.Revision, finished.Describe());

                string report = subject.Runner.NewFile("video-final-wait.txt");
                CommandRun wait = subject.Read("A final wait", LiveSuccessorEncodingCompletionCase.PostRunReadBoundMs,
                    "--mega-final-wait", "--report-file", report,
                    "--execution", videoExecution, witness.VideoExecution.ActivationId, "--timeout-seconds", "60", "--poll-ms", "500");
                string waited = File.Exists(report) ? File.ReadAllText(report) : "(no report)";
                Assert.True(wait.Launch.NormalCompletion && wait.Launch.ExitCode == 0 && waited.Contains("readiness: Published"),
                    wait.Describe() + " report: " + waited);

                SuccessorRead videoFinal = Rows(subject, witness.VideoExecution, "A final");
                AssertCleanPage(videoFinal);
                Assert.Equal("true", videoFinal.Final);
                SuccessorJobRow sealedJob = SuccessorJobRow.Parse(videoFinal.Run.Output)
                    .FirstOrDefault(job => job.QualifiedJobId == witness.CompletedJob.QualifiedJobId);
                Assert.True(sealedJob != null && sealedJob.Disposition == "Completed" && sealedJob.HasOutput, videoFinal.Describe());
                Assert.Equal(witness.CompletedJob.ItemId, sealedJob.ItemId);
                Assert.Equal(witness.CompletedJob.Generation, sealedJob.Generation);
                Assert.Equal(witness.CompletedJob.Length, sealedJob.Length);
                Assert.Equal(witness.CompletedJob.Sha256, sealedJob.Sha256);

                List<SuccessorIndexRow> output = SuccessorIndexRow.Parse(videoFinal.Run.Output).Where(item => item.ItemId == sealedJob.ItemId).ToList();
                Assert.True(output.Count == 1, "A's index does not list exactly one entry for its own output item: " + videoFinal.Describe());
                Assert.True(output[0].IsVideoOutputUse, "A's output item is not indexed under a VideoOutput use: " + videoFinal.Describe());
                Assert.Equal(sealedJob.InventoryRevision, output[0].InventoryRevision);
                Assert.Equal(sealedJob.Generation, output[0].Generation);
                Assert.Equal(sealedJob.Length, output[0].Length);
                Assert.Equal(sealedJob.Sha256, output[0].Sha256);

                string exported = subject.Runner.NewFile("exported-video.mp4");
                CommandRun evidence = subject.Read("A export", LiveSuccessorEncodingCompletionCase.PostRunReadBoundMs,
                    "--mega-review", "evidence", "--execution", videoExecution, witness.VideoExecution.ActivationId,
                    "--item-id", sealedJob.ItemId, "--inventory-revision", sealedJob.InventoryRevision, "--generation", sealedJob.Generation,
                    "--length", sealedJob.Length, "--sha256", sealedJob.Sha256, "--offset", "0", "--max-bytes", "23592960", "--out-file", exported);
                Assert.True(evidence.Launch.NormalCompletion && evidence.Launch.ExitCode == 0, evidence.Describe());
                Assert.True(File.Exists(exported), exported);
                byte[] bytes = File.ReadAllBytes(exported);
                Assert.Equal(long.Parse(sealedJob.Length, CultureInfo.InvariantCulture), bytes.LongLength);
                Assert.Equal(sealedJob.Sha256, LiveSuccessorEncodingCompletionCase.Sha256Hex(bytes), StringComparer.OrdinalIgnoreCase);
            }
        }

        // [Constraint] A's three authored rows, then this case's own barrier before A's release so the observer has
        //   armed the hold before the kick, then A's release and dispose; then B as a second ordinary Slim instance
        //   of the same runner, whose third authored row is the supported wait this Fact keeps outstanding. The
        //   barrier sends nothing and expects no outcome; it only waits for this case's own marker nonce.
        private static string[] Script(LiveSuccessorEncodingCompletionCase subject)
        {
            return new[]
            {
                StockRunnerCase.Step("make"),
                StockRunnerCase.Step("call", "BeginExecution", LiveSuccessorEncodingCompletionCase.VideoAttempt, "", "invocation-video-a",
                    LiveSuccessorEncodingCompletionCase.VideoRun, LiveSuccessorEncodingCompletionCase.VideoTest, "", "", ""),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "VideoA", "1", "Session", "SetOperationTimeout", "\t2000"),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "VideoA", "2", "Session", "EstablishSession", subject.Runner.Page),
                StockRunnerCase.Step("call", "ExecuteAuthoredRow", "VideoA", "3", "Session", "VerifyProperty", "#greeting\ttext\tGoodbye Mega"),
                StockRunnerCase.Step("await-marker", subject.MarkerPath, subject.Nonce,
                    LiveSuccessorEncodingCompletionCase.BarrierBoundMs.ToString(CultureInfo.InvariantCulture)),
                StockRunnerCase.Step("call", "EndExecution"),
                StockRunnerCase.Step("call", "Dispose"),
                StockRunnerCase.Step("make-as", "successor"),
                StockRunnerCase.Step("call-as", "successor", "BeginExecution", LiveSuccessorEncodingCompletionCase.SuccessorAttempt, "", "invocation-successor-b",
                    LiveSuccessorEncodingCompletionCase.SuccessorRun, LiveSuccessorEncodingCompletionCase.SuccessorTest, "", "", ""),
                StockRunnerCase.Step("call-as", "successor", "ExecuteAuthoredRow", "SuccessorB", "1", "Session", "SetOperationTimeout",
                    "\t" + LiveSuccessorEncodingCompletionCase.SuccessorWaitTimeoutMs.ToString(CultureInfo.InvariantCulture)),
                StockRunnerCase.Step("call-as", "successor", "ExecuteAuthoredRow", "SuccessorB", "2", "Session", "EstablishSession", subject.LatePage),
                StockRunnerCase.Step("call-as", "successor", "ExecuteAuthoredRow", "SuccessorB",
                    LiveSuccessorEncodingCompletionCase.SuccessorWaitRow.ToString(CultureInfo.InvariantCulture), "Session", "WaitCondition",
                    "#late\tVerification\ttext_equals/v1\tReady Mega"),
                StockRunnerCase.Step("call-as", "successor", "ExecuteAuthoredRow", "SuccessorB", "4", "Session", "EndSession", ""),
                StockRunnerCase.Step("call-as", "successor", "EndExecution"),
                StockRunnerCase.Step("call-as", "successor", "Dispose"),
            };
        }

        private static SuccessorRead Rows(LiveSuccessorEncodingCompletionCase subject, SuccessorBinding binding, string what)
        {
            return new SuccessorRead(what, subject.Read(what, LiveSuccessorEncodingCompletionCase.PostRunReadBoundMs,
                "--mega-review", "rows", "--execution", binding.ExecutionId, binding.ActivationId, "--max-items", "500"));
        }

        // [Constraint] One shipping read that actually answered Found over one complete page, with nothing excluded
        //   as unknown; an incomplete or filtered-away page establishes nothing and is never read as the whole view.
        private static void AssertCleanPage(SuccessorRead read)
        {
            Assert.True(read != null && read.CleanPage, read == null ? "a required read was never taken" : read.Describe());
        }

        // [Constraint] Nondefault JPEG quality reaches the real frame request: the settings' frozen jpeg-quality (not
        //   60) must equal the quality whose standard IJG luminance table (Annex K, scaled as libjpeg's
        //   jpeg_set_quality with baseline clamping) Chrome's encoder wrote into A's accepted frame, and 60's table must
        //   differ. That Chrome encodes screencast frames with libjpeg's standard scaled tables is the provider
        //   observation this relies on; the table is computed here, never read from the subject.
        private static void AssertCapturedAtTheFrozenQuality(SuccessorIndexRow frame, byte[] bytes)
        {
            string setting = StockRunnerCase.EvidenceSettings.Single(line => line.StartsWith("jpeg-quality=", StringComparison.Ordinal));
            int quality = int.Parse(setting.Substring("jpeg-quality=".Length), CultureInfo.InvariantCulture);
            Assert.NotEqual(60, quality);
            Assert.True(bytes != null, "A's held frame bytes were not exported");
            Assert.Equal(long.Parse(frame.Length, CultureInfo.InvariantCulture), bytes.LongLength);
            Assert.Equal(frame.Sha256, LiveSuccessorEncodingCompletionCase.Sha256Hex(bytes), StringComparer.OrdinalIgnoreCase);
            int[] written = LuminanceTable(bytes);
            Assert.Equal(ScaledLuminance(quality), written);
            Assert.NotEqual(ScaledLuminance(60), written);
        }

        // [Constraint] The DQT table with destination 0, in its stored (zigzag) order; 8- or 16-bit precision.
        private static int[] LuminanceTable(byte[] jpeg)
        {
            Assert.True(jpeg.Length > 4 && jpeg[0] == 0xFF && jpeg[1] == 0xD8, "not a JPEG stream");
            int at = 2;
            while (at + 4 <= jpeg.Length && jpeg[at] == 0xFF)
            {
                int marker = jpeg[at + 1], length = (jpeg[at + 2] << 8) | jpeg[at + 3];
                if (marker == 0xDA || length < 2) break;
                if (marker == 0xDB)
                {
                    int table = at + 4, end = at + 2 + length;
                    while (table < end)
                    {
                        int precision = jpeg[table] >> 4, destination = jpeg[table] & 0x0F, width = precision == 0 ? 1 : 2;
                        Assert.True(table + 1 + 64 * width <= end, "a truncated DQT table");
                        var values = new int[64];
                        for (int i = 0; i < 64; i++)
                            values[i] = width == 1 ? jpeg[table + 1 + i] : (jpeg[table + 1 + 2 * i] << 8) | jpeg[table + 2 + 2 * i];
                        if (destination == 0) return values;
                        table += 1 + 64 * width;
                    }
                }
                at += 2 + length;
            }
            throw new InvalidOperationException("the JPEG has no luminance quantization table before its scan");
        }

        // [Constraint] ITU-T T.81 Annex K.1 luminance table in zigzag order, scaled by quality q as IJG libjpeg does:
        //   scale = q < 50 ? 5000 / q : 200 - 2q; value = (base * scale + 50) / 100 clamped to 1..255.
        private static readonly int[] AnnexKLuminanceZigzag =
        {
            16, 11, 12, 14, 12, 10, 16, 14, 13, 14, 18, 17, 16, 19, 24, 40, 26, 24, 22, 22, 24, 49, 35, 37, 29, 40, 58, 51, 61, 60, 57, 51,
            56, 55, 64, 72, 92, 78, 64, 68, 87, 69, 55, 56, 80, 109, 81, 87, 95, 98, 103, 104, 103, 62, 77, 113, 121, 112, 100, 120, 92, 101, 103, 99,
        };

        private static int[] ScaledLuminance(int quality)
        {
            int scale = quality < 50 ? 5000 / quality : 200 - 2 * quality;
            return AnnexKLuminanceZigzag.Select(value => Math.Min(255, Math.Max(1, (value * scale + 50) / 100))).ToArray();
        }

        private static string Execution(string answer)
        {
            Assert.StartsWith("Mega ", answer);
            return answer.Substring("Mega ".Length);
        }
    }
}
