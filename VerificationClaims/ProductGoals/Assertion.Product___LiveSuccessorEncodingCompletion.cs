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
    // [Constraint] Which public stage carries "outstanding", read from the producer rather than the enum's order: a
    //   WaitCondition performs no effect, so CommandStages.Issue refuses to issue it (NeedsEffect excludes
    //   WaitCondition/VerifyProperty/VerifyCollection and the local timeout commands) and Complete:91 takes such a
    //   command straight from Admitted to Completed. Admitted is therefore its durable outstanding stage; Issued is
    //   unreachable for it and is never required here.
    // [Constraint] Why the sandwich holds without any stage ordering: CommandStages builds every transition as a new
    //   fact at commands.Revision + 1 (Admit:30, Issue:58, Complete:93, MarkUncertain:121,126), while an exact
    //   idempotent re-call answers Existing(fact) unchanged. So reading the SAME admission with the SAME rendered
    //   revision, still Admitted, before and after A's completion establishes that the record for that command was
    //   never replaced in between — no claim that the enum is ordered, and no reading of Uncertain as a later stage.
    // [Constraint] What outstanding does NOT mean, stated plainly: Admitted is a durable record stage spanning the
    //   whole authored line — its dispatch, the provider's own polling and its completion-record settlement. It is
    //   NOT proof that a native Chrome instruction was executing at the instant A's job completed. This Fact claims
    //   no CPU parallelism, no internal completion timestamp, no process death time and no speedup. It does
    //   establish video completion inside an outstanding supported-command interval of the next execution.
    // [Constraint] Ordering comes from ONE observer reading the shipping live views in one thread, in a fixed order,
    //   under one monotonic course deadline; no clock domain is compared and no product instant is inferred.
    //   JobDisposition as a whole is NOT monotone (Processing may defer back to Pending), so the held hold plus a
    //   positive Processing read supply the before fact.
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

                // A: its own real accepted-video failure, released Failed (REQ-042) and disposed.
                Assert.Equal("OK", run.Answers[0]);
                Assert.StartsWith("Mega ", run.Answers[1]);
                Assert.StartsWith("Passed:", run.Answers[2]);
                Assert.StartsWith("Passed:", run.Answers[3]);
                Assert.StartsWith(SlimException, run.Answers[4]);
                Assert.Contains("FailedContinue:", run.Answers[4]);
                Assert.StartsWith("Released: Failed", run.Answers[5]);
                Assert.Equal(Void, run.Answers[6]);

                // B: the successor's own session, its supported wait actually passing, then an ordinary release.
                Assert.Equal("OK", run.Answers[7]);
                Assert.StartsWith("Mega ", run.Answers[8]);
                foreach (string row in run.Answers.Skip(9).Take(4)) Assert.StartsWith("Passed:", row);
                Assert.StartsWith("Released: Succeeded", run.Answers[13]);
                Assert.Equal(Void, run.Answers[14]);

                string videoExecution = Execution(run.Answers[1]), successorExecution = Execution(run.Answers[8]);
                Assert.NotEqual(videoExecution, successorExecution);
                Assert.Equal(videoExecution, witness.VideoExecution.ExecutionId);
                Assert.Equal(successorExecution, witness.SuccessorExecution.ExecutionId);

                // The armed stimulus: A's own accepted frame, held at its composed payload locator, and a real open
                // of it observed. The break is the positive sign that a product read actually arrived and is held.
                AssertCleanPage(witness.ArmRead);
                Assert.True(witness.HeldFrame != null && witness.HeldFrame.IsVideoInputUse, witness.Describe());
                Assert.True(witness.MarkerPublished && !string.IsNullOrEmpty(witness.HeldPayloadPath), witness.Describe());
                Assert.True(witness.BreakObserved, witness.Describe());

                // The ordered overlap, all from the one observer's own successive reads.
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

                // B's same admission later records its own completion: the authored operation really finished.
                SuccessorRead successorAfter = Rows(subject, witness.SuccessorExecution, "B after");
                AssertCleanPage(successorAfter);
                SuccessorCommandRow finished = SuccessorCommandRow.Parse(successorAfter.Run.Output)
                    .FirstOrDefault(command => command.Sequence == witness.OutstandingCommand.Sequence &&
                        string.Equals(command.AdmissionId, witness.OutstandingCommand.AdmissionId, StringComparison.Ordinal));
                Assert.True(finished != null, "B's own admission was missing from the later read: " + successorAfter.Describe());
                Assert.Equal(LiveSuccessorEncodingCompletionCase.CompletedStage, finished.Stage);
                Assert.True(finished.Revision > witness.OutstandingCommand.Revision, finished.Describe());

                // A's own settlement, then the full output-reference join: qualified reference, its VideoOutput index
                // entry, and one complete shipping export whose bytes match that reference. Exported-byte digest
                // equality only; decoding or playing the MP4 is a distinct, unmade claim.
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

        private static string Execution(string answer)
        {
            Assert.StartsWith("Mega ", answer);
            return answer.Substring("Mega ".Length);
        }
    }
}
