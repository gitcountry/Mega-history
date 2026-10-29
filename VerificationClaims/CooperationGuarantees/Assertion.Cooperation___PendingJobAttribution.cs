// ◆ One actual accepted retirement-time job outlives its lost reply, remains owed through handoff, then completes.
using System.Linq;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.CooperationGuarantees
{
    public sealed class PendingJobAttributionCooperationTest
    {
        private readonly ITestOutputHelper _output;
        public PendingJobAttributionCooperationTest(ITestOutputHelper output) { _output = output; }

        // [Constraint] C supplies the real deadline/retirement/terminal and release; capture and inventory are real.
        //   The frame/line/kick stand-ins are explicit in the owned Setup. Replay here means duplicate window/job or
        //   false outcome after unknown acceptance, not replaying an authored browser operation.
        [Fact]
        public void PendingJobAttribution_NeverRefusesOrReplays_WhenAcceptReplyLostAtCaptureRetirement()
        {
            new PendingJobAttributionCase().Run(c =>
            {
                _output.WriteLine("C23 owned root " + c.Root);
                c.ReachRetirementReplyLoss();
                Assert.Equal(1, c.JobCalls);
                Assert.Equal(1, c.LostReplies);
                Assert.NotNull(c.AcceptedAnswer);
                Assert.Equal(AcceptStatus.Accepted, c.AcceptedAnswer.Status);
                JobSummary accepted = Assert.Single(c.DurableWitness.Jobs);
                Assert.Equal(PendingJobAttributionCase.Reference(c.AcceptedAnswer.Job), PendingJobAttributionCase.Reference(accepted.Job));
                Assert.Equal(PendingJobAttributionCase.Meaning(c.AcceptedRequest), PendingJobAttributionCase.Meaning(accepted));
                JobWindow acceptedWindow = Assert.Single(accepted.Windows);
                Assert.NotEmpty(acceptedWindow.Frames);
                Assert.Empty(acceptedWindow.Missing);
                Assert.False(acceptedWindow.Clamped);
                Assert.NotNull(c.LostRetirement.Terminal);
                Assert.Equal(c.Terminal.Identity, c.LostRetirement.Terminal.Identity);
                Assert.Equal(TriggerClass.ExecutionTimeout, c.LostRetirement.TerminalClass);
                Assert.Equal("deadline", c.Terminal.Basis.FactId);
                Assert.NotNull(c.FrameFence);
                Assert.NotNull(c.ResourceFence);
                Assert.True(c.LostAt < c.FrameFencedAt && c.FrameFencedAt < c.RetiredAt);
                Assert.True(c.LostAt < c.ResourceFencedAt && c.ResourceFencedAt < c.RetiredAt);
                Assert.Equal(0, c.Retired.WindowsTransferred);
                Assert.Equal(0, c.Retired.WindowsAbandoned);
                Assert.Equal(1, c.Retired.WindowsUnresolved);
                Assert.Equal(0, c.Retired.TemporaryFilesDeferred);
                Assert.Equal(0, c.Retired.TemporaryOperationsActing);
                Assert.Empty(c.FrameFence.FinalGaps);

                JobSummary pending = Assert.Single(c.Pending.Jobs);
                Assert.Equal(PendingJobAttributionCase.Reference(accepted.Job), PendingJobAttributionCase.Reference(pending.Job));
                Assert.Equal(PendingJobAttributionCase.Meaning(accepted), PendingJobAttributionCase.Meaning(pending));
                Assert.Equal(JobDisposition.Pending, pending.Disposition);
                Assert.Equal(PendingReason.NotStarted, pending.Pending);
                Assert.All(c.Pending.Producers, p => Assert.Equal(ProducerStanding.Retired, p.Standing));
                Assert.DoesNotContain(c.Pending.Gaps, g => g.Kind == GapKind.CandidateRefused || g.Kind == GapKind.ExpectedRecordMissing || g.Kind == GapKind.DeliveryUnconfirmed);
                JobFrame[] inputs = pending.Windows.SelectMany(w => w.Frames).ToArray();
                Assert.Equal(inputs.Length, c.PendingPayloads.Length);
                for (int i = 0; i < inputs.Length; i++)
                {
                    PayloadAnswer bytes = c.PendingPayloads[i];
                    Assert.Equal(PayloadStatus.Bytes, bytes.Status);
                    Assert.Equal(inputs[i].Item.Length, bytes.TotalLength);
                    Assert.Equal(inputs[i].Item.Sha256, bytes.Sha256);
                    Assert.Equal(c.GeneratedJpeg.ToArray(), bytes.Bytes.ToArray());
                }

                Assert.NotNull(c.Pending.Handoff);
                Assert.Equal(c.Terminal.Identity, c.Pending.Handoff.TerminalIdentity);
                Assert.Equal(1, c.Pending.Handoff.FrozenJobCount);
                OwedWork duty = Assert.Single(c.Pending.Handoff.Work.Where(w => w.Kind == OwedWorkKind.Job));
                Assert.Equal(PendingJobAttributionCase.Reference(pending.Job), PendingJobAttributionCase.Reference(duty.Job));
                Assert.Equal(inputs.Select(f => PendingJobAttributionCase.Reference(f.Item)), duty.Pins.Select(PendingJobAttributionCase.Reference));
                Assert.Equal(TenureStanding.Ended, c.OriginalTenure.Standing);
                Assert.Equal(1, c.ClosedKicks);
                int candidateCalls = c.CandidateCalls;
                var duplicate = c.DuplicateCaptureRetirement();
                Assert.Equal(c.Retired.Status, duplicate.Status);
                Assert.Equal(1, c.JobCalls);
                Assert.Equal(candidateCalls, c.CandidateCalls);
                Assert.Equal(1, c.Frames.Starts);

                c.ObservePendingSeal();
                Assert.NotNull(c.PendingSeal);
                Assert.Equal(SealStatus.NotReady, c.PendingSeal.Status);
                Assert.Contains(SealNotReadyReason.JobsNotTerminal, c.PendingSeal.NotReady);
                Assert.Null(c.PendingSeal.Manifest);
                c.CompleteSameJob();
                Assert.NotNull(c.Dispatch);
                Assert.Equal(DispatchExit.Idle, c.Dispatch.Exit);
                Assert.Equal<long?>(0L, c.Dispatch.LastSweepPending);
                JobSummary completed = Assert.Single(c.Completed.Jobs);
                Assert.Equal(PendingJobAttributionCase.Reference(pending.Job), PendingJobAttributionCase.Reference(completed.Job));
                Assert.Equal(PendingJobAttributionCase.Meaning(pending), PendingJobAttributionCase.Meaning(completed));
                Assert.Equal(JobDisposition.Completed, completed.Disposition);
                Assert.NotNull(completed.VerifiedOutput);
                Assert.Equal(PayloadStatus.Bytes, c.VerifiedPayload.Status);
                Assert.Equal(completed.VerifiedOutput.Length, c.VerifiedPayload.TotalLength);
                Assert.Equal(completed.VerifiedOutput.Length, (long)c.VerifiedPayload.Bytes.Length);
                Assert.Equal(completed.VerifiedOutput.Sha256, c.VerifiedPayload.Sha256);
                Assert.Equal(completed.VerifiedOutput.Sha256, PendingJobAttributionCase.HashBytes(c.VerifiedPayload.Bytes));
                Assert.NotEmpty(c.VerifiedPayload.Bytes);
                Assert.Equal(SourceStatus.Opened, c.SealedSource.Status);
                SealedJob sealedJob = Assert.Single(c.SealedSource.Manifest.Jobs);
                Assert.Equal(PendingJobAttributionCase.Reference(completed.Job), PendingJobAttributionCase.Reference(sealedJob.Job));
                Assert.Equal(PendingJobAttributionCase.Reference(completed.VerifiedOutput), PendingJobAttributionCase.Reference(sealedJob.VerifiedOutput));
                Assert.Equal(JobDisposition.Completed, sealedJob.Disposition);
                TriggerFact trigger = Assert.Single(c.SealedSource.Manifest.Triggers.Where(t => t.TriggerId == completed.Job.TriggerId));
                Assert.Equal(TriggerClass.ExecutionTimeout, trigger.TriggerClass);
                Assert.True(trigger.Terminal);
                Assert.Equal(TriggerSourceKind.Lifecycle, trigger.Source.Kind);
                Assert.Equal("deadline", trigger.Source.SourceId);
                Assert.Equal(PendingJobAttributionCase.Reference(completed.Job), PendingJobAttributionCase.Reference(Assert.Single(trigger.Jobs)));
                Assert.DoesNotContain(c.Completed.Gaps, g => g.Kind == GapKind.CandidateRefused || g.Kind == GapKind.ExpectedRecordMissing || g.Kind == GapKind.DeliveryUnconfirmed);
                Assert.Equal(1, c.JobCalls);

                // [Constraint] Pending bytes were proved above. Completed encoding-only inputs may be lawfully
                //   retired; their immutable references remain and the actual retirement is distinguished.
                foreach (JobFrame input in inputs)
                {
                    ItemSummary item = Assert.Single(c.Completed.Items.Where(i => i.Item.ItemId == input.Item.ItemId));
                    Assert.Equal(PendingJobAttributionCase.Reference(input.Item), PendingJobAttributionCase.Reference(item.Item));
                    PayloadAnswer after = c.ReadAfterCompletion(input.Item);
                    if (item.DeletionEstablished) { Assert.True(item.RetirementMarked); Assert.Equal(PayloadStatus.Retired, after.Status); }
                    else { Assert.Equal(PayloadStatus.Bytes, after.Status); Assert.Equal(input.Item.Sha256, after.Sha256); }
                }
                _output.WriteLine("C23 same job " + PendingJobAttributionCase.Reference(completed.Job) + " completed " + PendingJobAttributionCase.Reference(completed.VerifiedOutput));
            });
        }
    }
}
