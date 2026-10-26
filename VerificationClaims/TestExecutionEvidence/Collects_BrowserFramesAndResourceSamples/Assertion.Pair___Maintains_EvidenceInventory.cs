// ◆ Pair: capture's use of the evidence inventory it submits to, with the actual capture box and the actual inventory
//   box (store on one owned root, real JPEG qualification): windows, stills, refusals and producer retirement.
using System;
using System.Collections.Immutable;
using System.Linq;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;
using static Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.CaptureValues;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    // [Constraint] what capture sends is judged by the inventory's own rules and read back from its own record; no
    //   stand-in answers on this edge. Disclosed stand-ins are listed on CaptureInventoryPair; the real frame-stream
    //   join, the real execution record and the real authority stay separate proofs.
    public sealed class Maintains_EvidenceInventoryPairTest
    {
        // [Constraint] frames sampled at 1, 3, 5 and 8 s, the line started at 12 s (protected from 2 s), then frames
        //   at 13 and 15 s.
        private static void OpenLine(CaptureInventoryPair pair, CommandReference command, bool verification)
        {
            Assert.Equal(CaptureStatus.Started, pair.Start().Status);
            foreach (double at in new[] { 1.0, 3.0, 5.0, 8.0 }) pair.Offer(at);
            Assert.Equal(BoundaryStatus.Protected, pair.Boundary(command, BoundaryPhase.Start, null, 12, verification).Status);
            pair.Offer(13);
            pair.Offer(15);
        }

        // [Constraint] a failed line's window reaches the inventory as one accepted job under the command's trigger,
        //   pinning exactly the frames sampled in the window, each an accepted item with a VideoInput use of that
        //   window; retirement under the established terminal then leaves both producers retired by the live grant in
        //   the inventory's record and the temporary frames removed.
        [Fact]
        public void RetireCapture_LeavesTheAcceptedWindowJobAndBothRetiredProducers_UnderAnEstablishedTerminal()
        {
            using (var pair = new CaptureInventoryPair(Terms()))
            {
                CommandReference failed = Command("cmd-a", 1);
                OpenLine(pair, failed, false);

                BoundaryAnswer ended = pair.Boundary(failed, BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, 13.5, false);
                RetireCaptureAnswer retired = pair.Retire(Terminal(TerminalOutcome.Failed, BasisKind.Command, "cmd-a", 13.5), TriggerClass.BlockingFailure, 14);

                Assert.Equal(BoundaryStatus.WindowDelivered, ended.Status);
                Assert.Equal(RetireCaptureStatus.Retired, retired.Status);
                Assert.Equal(1, retired.WindowsTransferred);
                EvidenceSnapshot record = pair.Read();
                JobSummary job = Assert.Single(record.Jobs);
                Assert.Equal(ended.Job.JobId, job.Job.JobId);
                Assert.Equal(TriggerId("Command", "cmd-a"), job.Job.TriggerId);
                Assert.Equal(TriggerClass.BlockingFailure, job.TriggerClass);
                JobWindow window = Assert.Single(job.Windows);
                Assert.Equal(new[] { At(3).SourceTick, At(5).SourceTick, At(8).SourceTick, At(13).SourceTick }, window.Frames.Select(f => f.Occurrence.Captured.SourceTick).ToArray());
                Assert.Equal(4, record.Items.Length);
                Assert.All(record.Items, i => Assert.Contains(i.Uses, u => u.Role == ItemRole.VideoInput && u.WindowId == window.WindowId));
                Assert.Equal(2, record.Producers.Length);
                Assert.All(record.Producers, p => Assert.Equal(ProducerStanding.Retired, p.Standing));
                Assert.All(record.Producers, p => Assert.Equal(GrantPurpose.Live, p.RetiredBy));
                Assert.False(pair.TemporaryFilesRemain());
            }
        }

        // [Constraint] with no established terminal, capture's physical retirement still retires both producers in the
        //   inventory's record by the live grant, while the open line leaves no job, item or gap there: nothing
        //   terminal-derived and no success is recorded, and the protection ends Unresolved on capture's side.
        [Fact]
        public void RetireCapture_RetiresBothProducersWithNoJobItemOrGap_WhenNoTerminalIsEstablished()
        {
            using (var pair = new CaptureInventoryPair(Terms()))
            {
                OpenLine(pair, Command("cmd-a", 1), false);

                RetireCaptureAnswer retired = pair.Retire(null, null, 14);

                Assert.Equal(RetireCaptureStatus.Retired, retired.Status);
                Assert.Equal(1, retired.WindowsUnresolved);
                EvidenceSnapshot record = pair.Read();
                Assert.Empty(record.Jobs);
                Assert.Empty(record.Items);
                Assert.Empty(record.Gaps);
                Assert.Equal(2, record.Producers.Length);
                Assert.All(record.Producers, p => Assert.Equal(ProducerStanding.Retired, p.Standing));
                Assert.All(record.Producers, p => Assert.Equal(GrantPurpose.Live, p.RetiredBy));
                Assert.False(pair.TemporaryFilesRemain());
            }
        }

        // [Constraint] a succeeded verification line's still reaches the inventory as one accepted item of the
        //   BrowserFrames producer with an AdmittedStill use of its command, the per-run obligation's requirement as
        //   the inventory assigns it, no window and no job.
        [Fact]
        public void RecordCommandBoundary_LeavesTheAcceptedStill_WhenAVerificationLineSucceeds()
        {
            using (var pair = new CaptureInventoryPair(Terms()))
            {
                CommandReference verified = Command("cmd-s", 5);
                OpenLine(pair, verified, true);

                Assert.Equal(BoundaryStatus.Released, pair.Boundary(verified, BoundaryPhase.EndSucceeded, null, 13.5, true).Status);

                EvidenceSnapshot record = pair.Read();
                ItemSummary still = Assert.Single(record.Items);
                Assert.Equal(EvidenceSourceKind.BrowserFrames, still.Producer.Source);
                Assert.Equal(At(13).SourceTick, still.Occurrence.Captured.SourceTick);
                ItemUse use = Assert.Single(still.Uses);
                Assert.Equal(ItemRole.AdmittedStill, use.Role);
                Assert.Equal("cmd-s", use.Command.AdmissionId);
                Assert.Equal(EvidenceRequirement.Optional, use.Requirement);
                Assert.Empty(record.Jobs);
                Assert.Equal(RetireCaptureStatus.Retired, pair.Retire(null, null, 14).Status);
            }
        }

        // [Constraint] the inventory's own bound refuses a second job (MaxVideoJobs 1): capture abandons that window
        //   and records its CandidateRefused footage gap, which the inventory accepts under the BrowserFrames producer
        //   with capture's stable use-gap id and the FailureVideo obligation; the first window's job stands, and its
        //   JobWindow.Missing gaps, committed with that job, are the record's only other gaps.
        [Fact]
        public void RecordCommandBoundary_RecordsCandidateRefusedInTheInventory_WhenItRefusesTheWindowJob()
        {
            using (var pair = new CaptureInventoryPair(Terms(1000000, 16, 1, BlockingVideo, TimeoutVideo, Series, RunStill)))
            {
                CommandReference first = Command("cmd-a", 1), second = Command("cmd-b", 2);
                OpenLine(pair, first, false);
                Assert.Equal(BoundaryStatus.Protected, pair.Boundary(second, BoundaryPhase.Start, null, 12.5, false).Status);

                Assert.Equal(BoundaryStatus.WindowDelivered, pair.Boundary(first, BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, 13.5, false).Status);
                Assert.Equal(BoundaryStatus.WindowAbandoned, pair.Boundary(second, BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, 14, false).Status);

                EvidenceSnapshot record = pair.Read();
                JobSummary accepted = Assert.Single(record.Jobs);
                string expected = ValueDigest.Of(ImmutableArray.Create(ExecutionId.ToLowerInvariant(), "capture-use", "FailureVideo", "cmd-b", "BlockingFailure"));
                JobWindow acceptedWindow = Assert.Single(accepted.Windows);
                Assert.All(acceptedWindow.Missing, m => Assert.Contains(record.Gaps, g => g.GapId == m.GapId));
                Assert.Equal(acceptedWindow.Missing.Length + 1, record.Gaps.Length);
                EvidenceGap gap = Assert.Single(record.Gaps, g => g.Kind == GapKind.CandidateRefused);
                Assert.Equal(expected, gap.GapId);
                Assert.Equal(GapKind.CandidateRefused, gap.Kind);
                Assert.Equal(EvidenceSourceKind.FailureVideo, gap.Obligation.Source);
                Assert.Equal(TriggerClass.BlockingFailure, gap.Obligation.TriggerClass);
                RetireCaptureAnswer retired = pair.Retire(null, null, 15);
                Assert.Equal(RetireCaptureStatus.Retired, retired.Status);
                Assert.Equal(1, retired.WindowsAbandoned);
                Assert.Equal(1, retired.WindowsTransferred);
            }
        }
    }
}
