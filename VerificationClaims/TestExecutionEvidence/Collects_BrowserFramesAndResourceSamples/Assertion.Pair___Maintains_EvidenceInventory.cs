//◆ Pair: actual capture submits frames, windows, stills and ticking resource samples to the actual inventory/store;
//◆  media cases use real JPEG qualification, and all cases assert their durable evidence and producer retirement.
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
    //◆ what capture sends is judged by the inventory's own rules and read back from its own ledgers; no
    //◆  stand-in answers on this edge. Media arrangements disclose their neighbours on CaptureInventoryPair; the
    //◆  resource-series arrangement uses ResourceSeriesInventoryPair's real host/owned readers and one clock fault.
    //◆  The real browser-stream, execution-record and authority joins remain separate proofs.
    public sealed class Maintains_EvidenceInventoryPairTest
    {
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
                PinnedInventoryLedgers ledgers = pair.ReadFresh();
                var stored = pair.ReadFreshSeries(ledgers.Series);
                var produced = pair.ProducedSamples;
                Assert.True(produced.Length >= 2);
                Assert.Equal(produced.Length, stored.Length);
                Assert.Equal(produced.Length, ledgers.Series.Count);
                Assert.Equal(Disposition.Unavailable, stored[0].CpuPercent.Disposition);
                Assert.False(stored[0].Observed.SourceKnown);
                Assert.All(stored[0].Own, own => Assert.Equal(Disposition.Unavailable, own.CpuPercentOfMachine.Disposition));
                Assert.NotEmpty(stored[0].Own);
                for (int i = 0; i < produced.Length; i++) AssertSamplePreserved(produced[i], stored[i]);

                string expectedId = ValueDigest.Of(ImmutableArray.Create(ExecutionId.ToLowerInvariant(), "capture-series", "start-late"));
                EvidenceGap gap = Assert.Single(ledgers.Gaps.Where(g => g.GapId == expectedId));
                Assert.Equal(GapKind.Degraded, gap.Kind);
                Assert.Equal(EvidenceSourceKind.ResourceSeries, gap.Obligation.Source);
                Assert.Equal(EvidenceRequirement.Required, gap.Requirement);
                Assert.Equal("series-start-late", gap.Stage);
                Assert.Null(gap.From);
                Assert.Null(gap.To);
                ProducerSummary producer = Assert.Single(ledgers.Producers);
                Assert.Equal(EvidenceSourceKind.ResourceSeries, producer.Producer.Source);
                Assert.Equal(ProducerStanding.Retired, producer.Standing);
                Assert.Empty(ledgers.Jobs);
                Assert.Empty(ledgers.Items);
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
                PinnedInventoryLedgers ledgers = pair.Read();
                JobSummary job = Assert.Single(ledgers.Jobs);
                Assert.Equal(ended.Job.JobId, job.Job.JobId);
                Assert.Equal(TriggerId("Command", "cmd-a"), job.Job.TriggerId);
                Assert.Equal(TriggerClass.BlockingFailure, job.TriggerClass);
                JobWindow window = Assert.Single(job.Windows);
                Assert.Equal(new[] { At(3).SourceTick, At(5).SourceTick, At(8).SourceTick, At(13).SourceTick }, window.Frames.Select(f => f.Occurrence.Captured.SourceTick).ToArray());
                Assert.Equal(4, ledgers.Items.Length);
                Assert.All(ledgers.Items, i => Assert.Contains(ledgers.UsesOf(i), u => u.Role == ItemRole.VideoInput && u.WindowId == window.WindowId));
                Assert.Equal(2, ledgers.Producers.Length);
                Assert.All(ledgers.Producers, p => Assert.Equal(ProducerStanding.Retired, p.Standing));
                Assert.All(ledgers.Producers, p => Assert.Equal(GrantPurpose.Live, p.RetiredBy));
                Assert.False(pair.TemporaryFilesRemain());
            });
        }

        [Fact]
        public void RetireCapture_RetiresBothProducersWithNoJobItemOrGap_WhenNoTerminalIsEstablished()
        {
            new CaptureInventoryPair(Terms()).Run(pair =>
            {
                OpenLine(pair, Command("cmd-a", 1), false);

                RetireCaptureAnswer retired = pair.Retire(null, null, 14);

                Assert.Equal(RetireCaptureStatus.Retired, retired.Status);
                Assert.Equal(1, retired.WindowsUnresolved);
                PinnedInventoryLedgers ledgers = pair.Read();
                Assert.Empty(ledgers.Jobs);
                Assert.Empty(ledgers.Items);
                Assert.Empty(ledgers.Gaps);
                Assert.Equal(2, ledgers.Producers.Length);
                Assert.All(ledgers.Producers, p => Assert.Equal(ProducerStanding.Retired, p.Standing));
                Assert.All(ledgers.Producers, p => Assert.Equal(GrantPurpose.Live, p.RetiredBy));
                Assert.False(pair.TemporaryFilesRemain());
            });
        }

        [Fact]
        public void RecordCommandBoundary_LeavesTheAcceptedStill_WhenAVerificationLineSucceeds()
        {
            new CaptureInventoryPair(Terms()).Run(pair =>
            {
                CommandReference verified = Command("cmd-s", 5);
                OpenLine(pair, verified, true);

                Assert.Equal(BoundaryStatus.Released, pair.Boundary(verified, BoundaryPhase.EndSucceeded, null, 13.5, true).Status);

                PinnedInventoryLedgers ledgers = pair.Read();
                ItemSummary still = Assert.Single(ledgers.Items);
                Assert.Equal(EvidenceSourceKind.BrowserFrames, still.Producer.Source);
                Assert.Equal(At(13).SourceTick, still.Occurrence.Captured.SourceTick);
                ItemUse use = Assert.Single(ledgers.UsesOf(still));
                Assert.Equal(ItemRole.AdmittedStill, use.Role);
                Assert.Equal("cmd-s", use.Command.AdmissionId);
                Assert.Equal(EvidenceRequirement.Optional, use.Requirement);
                Assert.Empty(ledgers.Jobs);
                Assert.Equal(RetireCaptureStatus.Retired, pair.Retire(null, null, 14).Status);
            });
        }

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

                PinnedInventoryLedgers ledgers = pair.Read();
                JobSummary accepted = Assert.Single(ledgers.Jobs);
                string expected = ValueDigest.Of(ImmutableArray.Create(ExecutionId.ToLowerInvariant(), "capture-use", "FailureVideo", "cmd-b", "BlockingFailure"));
                JobWindow acceptedWindow = Assert.Single(accepted.Windows);
                Assert.All(acceptedWindow.Missing, m => Assert.Contains(ledgers.Gaps, g => g.GapId == m.GapId));
                Assert.Equal(acceptedWindow.Missing.Length + 1, ledgers.Gaps.Length);
                EvidenceGap gap = Assert.Single(ledgers.Gaps, g => g.Kind == GapKind.CandidateRefused);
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
