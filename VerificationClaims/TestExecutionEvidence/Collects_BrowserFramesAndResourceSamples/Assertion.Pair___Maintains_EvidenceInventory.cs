// ◆ Pair: actual capture submits frames, windows, stills and ticking resource samples to the actual inventory/store;
//   media cases use real JPEG qualification, and all cases assert their durable evidence and producer retirement.
using System;
using System.Collections.Immutable;
using System.Linq;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;
using static Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.CaptureValues;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    // [Constraint] what capture sends is judged by the inventory's own rules and read back from its own record; no
    //   stand-in answers on this edge. Media arrangements disclose their neighbours on CaptureInventoryPair; the
    //   resource-series arrangement uses ResourceSeriesInventoryPair's real host/owned readers and one clock fault.
    //   The real browser-stream, execution-record and authority joins remain separate proofs.
    public sealed class Maintains_EvidenceInventoryPairTest
    {
        // [Constraint] the real sampler, submission and inventory cooperate after an induced first-start clock
        //   failure. Actual host samples, including the first unavailable CPU interval, survive inventory read-back;
        //   retirement retains the one late-start gap and joins the source under its original execution cut.
        [Fact]
        public void RetireCapture_PreservesActualTickingSamplesAndOneLateStartGap_WhenTheSeriesStartsOnItsRetry()
        {
            new ResourceSeriesInventoryPair().Run(pair =>
            {
                Assert.Equal(CaptureStatus.Degraded, pair.Start().Status);
                Assert.Equal(1, pair.ClockFaults);
                Assert.Empty(pair.ProducedSamples);
                Assert.Equal(CaptureStatus.Started, pair.Start().Status);
                Assert.True(pair.AwaitRecordedSamples(2), "two actual sampler ticks did not reach the inventory within the original execution cut");

                Assert.Equal(RetireCaptureStatus.Retired, pair.Retire().Status);
                EvidenceSnapshot record = pair.ReadFresh();
                var stored = pair.ReadFreshSeries(record.Series);
                var produced = pair.ProducedSamples;
                Assert.True(produced.Length >= 2);
                Assert.Equal(produced.Length, stored.Length);
                Assert.Equal(produced.Length, record.Series.Count);
                Assert.Equal(Disposition.Unavailable, stored[0].CpuPercent.Disposition);
                Assert.False(stored[0].Observed.SourceKnown);
                Assert.All(stored[0].Own, own => Assert.Equal(Disposition.Unavailable, own.CpuPercentOfMachine.Disposition));
                Assert.NotEmpty(stored[0].Own);
                for (int i = 0; i < produced.Length; i++) AssertSamplePreserved(produced[i], stored[i]);

                string expectedId = ValueDigest.Of(ImmutableArray.Create(ExecutionId.ToLowerInvariant(), "capture-series", "start-late"));
                EvidenceGap gap = Assert.Single(record.Gaps.Where(g => g.GapId == expectedId));
                Assert.Equal(GapKind.Degraded, gap.Kind);
                Assert.Equal(EvidenceSourceKind.ResourceSeries, gap.Obligation.Source);
                Assert.Equal(EvidenceRequirement.Required, gap.Requirement);
                Assert.Equal("series-start-late", gap.Stage);
                Assert.Null(gap.From);
                Assert.Null(gap.To);
                ProducerSummary producer = Assert.Single(record.Producers);
                Assert.Equal(EvidenceSourceKind.ResourceSeries, producer.Producer.Source);
                Assert.Equal(ProducerStanding.Retired, producer.Standing);
                Assert.Empty(record.Jobs);
                Assert.Empty(record.Items);
                Assert.Equal(0, pair.FrameStarts);
                Assert.Equal(RetireCaptureStatus.Retired, pair.Retire().Status);
                Assert.Single(pair.ReadFresh().Gaps.Where(g => g.GapId == expectedId));
            });
        }

        private static void AssertSamplePreserved(MachineSample produced, MachineSample stored)
        {
            Assert.Equal(produced.CpuPercent, stored.CpuPercent);
            Assert.Equal(produced.CpuBusyTime, stored.CpuBusyTime);
            Assert.Equal(produced.CpuCapacityTime, stored.CpuCapacityTime);
            Assert.Equal(produced.MemoryInUseBytes, stored.MemoryInUseBytes);
            Assert.Equal(produced.MemoryAvailableBytes, stored.MemoryAvailableBytes);
            Assert.Equal(produced.FreeDiskBytes, stored.FreeDiskBytes);
            Assert.Equal(produced.Observed.ClockDomain, stored.Observed.ClockDomain);
            Assert.Equal(produced.Observed.SourceKnown, stored.Observed.SourceKnown);
            Assert.Equal(produced.Observed.SourceTick, stored.Observed.SourceTick);
            Assert.Equal(produced.Observed.ReceiptTick, stored.Observed.ReceiptTick);
            Assert.Equal(produced.Observed.UtcDisposition, stored.Observed.UtcDisposition);
            Assert.Equal(produced.Observed.UtcBefore, stored.Observed.UtcBefore);
            Assert.Equal(produced.Observed.UtcAfter, stored.Observed.UtcAfter);
            Assert.Equal(produced.Observed.Shape, stored.Observed.Shape);
            Assert.Equal(produced.Observed.Precision, stored.Observed.Precision);
            Assert.Equal(produced.Own.Length, stored.Own.Length);
            for (int i = 0; i < produced.Own.Length; i++)
            {
                OwnProcessSample before = produced.Own[i], after = stored.Own[i];
                Assert.Equal(before.Process.Pid, after.Process.Pid);
                Assert.Equal(before.Process.StartTime, after.Process.StartTime);
                Assert.Equal(before.Process.Scope.ScopeId, after.Process.Scope.ScopeId);
                Assert.Equal(before.Process.Scope.Kind, after.Process.Scope.Kind);
                Assert.Equal(before.CpuPercentOfMachine, after.CpuPercentOfMachine);
                Assert.Equal(before.ProcessorTime, after.ProcessorTime);
                Assert.Equal(before.PrivateBytes, after.PrivateBytes);
                Assert.Equal(before.IoReadBytes, after.IoReadBytes);
                Assert.Equal(before.IoWriteBytes, after.IoWriteBytes);
            }
        }

        // [Constraint] frames sampled at 1, 3, 5 and 8 s, the line started at 12 s (protected from 2 s), then frames
        //   at 13 and 15 s.
        private static void OpenLine(CaptureInventoryPair pair, CommandReference command, bool verification)
        {
            CaptureAnswer startup = pair.Start();
            Assert.Equal(CaptureStatus.Degraded, startup.Status);
            Assert.Equal("series-closed", startup.DegradedStage);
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
            new CaptureInventoryPair(Terms()).Run(pair =>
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
            });
        }

        // [Constraint] with no established terminal, capture's physical retirement still retires both producers in the
        //   inventory's record by the live grant, while the open line leaves no job, item or gap there: nothing
        //   terminal-derived and no success is recorded, and the protection ends Unresolved on capture's side.
        [Fact]
        public void RetireCapture_RetiresBothProducersWithNoJobItemOrGap_WhenNoTerminalIsEstablished()
        {
            new CaptureInventoryPair(Terms()).Run(pair =>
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
            });
        }

        // [Constraint] a succeeded verification line's still reaches the inventory as one accepted item of the
        //   BrowserFrames producer with an AdmittedStill use of its command, the per-run obligation's requirement as
        //   the inventory assigns it, no window and no job.
        [Fact]
        public void RecordCommandBoundary_LeavesTheAcceptedStill_WhenAVerificationLineSucceeds()
        {
            new CaptureInventoryPair(Terms()).Run(pair =>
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
            });
        }

        // [Constraint] the inventory's own bound refuses a second job (MaxVideoJobs 1): capture abandons that window
        //   and records its CandidateRefused footage gap, which the inventory accepts under the BrowserFrames producer
        //   with capture's stable use-gap id and the FailureVideo obligation; the first window's job stands, and its
        //   JobWindow.Missing gaps, committed with that job, are the record's only other gaps.
        [Fact]
        public void RecordCommandBoundary_RecordsCandidateRefusedInTheInventory_WhenItRefusesTheWindowJob()
        {
            new CaptureInventoryPair(Terms(1000000, 16, 1, BlockingVideo, TimeoutVideo, Series, RunStill)).Run(pair =>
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
            });
        }
    }
}
