//◆ Checks start/continue/pause/defer decisions through the unit's real offer on supplied samples.
//◆ Best-known arts: decision-table tests; independently written expected outcomes.
//◇ Minimal sufficiency: controlled inputs prove policy, not real machine capacity.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity
{
    //◇ Controlled interval inputs (Guide.Procedure___ChangeProofAndReview.md, Test design standards S6): each sample is
    //◇  a value whose CPU share stands for one real H1 interval. The expected rows are literal, never computed by
    //◇  the subject's comparisons. Terms are start below 50, pause at 80 unless a case names others; max
    //◇  output 1000 bytes.
    public sealed class Admits_EncodingByHostCapacityUnitTest
    {
        private const long MaxOutput = 1000;
        private static readonly AdmissionTerms Terms = new AdmissionTerms(50, 80, "machine", TimeSpan.Zero);
        private readonly IEncodingAdmission _admission = UnitFactory.Create(@"C:\never-touched-by-decide", TimeProvider.System);

        [Fact]
        public void Decide_NotRunning_StartsOnlyStrictlyBelowTheStartPercent_ElseDefersCpuBusy_NeverPauses()
        {
            Expect(0.0, false, AdmissionDecisionKind.Start, VideoPendingReason.None);
            Expect(49.999, false, AdmissionDecisionKind.Start, VideoPendingReason.None);
            Expect(50.0, false, AdmissionDecisionKind.Defer, VideoPendingReason.Cpu);
            Expect(65.0, false, AdmissionDecisionKind.Defer, VideoPendingReason.Cpu);
            Expect(79.999, false, AdmissionDecisionKind.Defer, VideoPendingReason.Cpu);
            Expect(80.0, false, AdmissionDecisionKind.Defer, VideoPendingReason.Cpu);
            Expect(100.0, false, AdmissionDecisionKind.Defer, VideoPendingReason.Cpu);
        }

        [Fact]
        public void Decide_Running_ContinuesBelowThePausePercent_PausesAtOrAboveIt()
        {
            Expect(0.0, true, AdmissionDecisionKind.Continue, VideoPendingReason.None);
            Expect(50.0, true, AdmissionDecisionKind.Continue, VideoPendingReason.None);
            Expect(79.999, true, AdmissionDecisionKind.Continue, VideoPendingReason.None);
            Expect(80.0, true, AdmissionDecisionKind.Pause, VideoPendingReason.Cpu);
            Expect(100.0, true, AdmissionDecisionKind.Pause, VideoPendingReason.Cpu);
        }

        [Fact]
        public void Decide_UnknownOrInvalidCpuOrDisk_DefersResourcesUnknown_RunningOrNot()
        {
            foreach (bool running in new[] { false, true })
            {
                AssertDecision(AdmissionDecisionKind.Defer, VideoPendingReason.Unknown, Sample(new Measured<double>(Disposition.Unavailable, 0.0), Known(5000)), Terms, MaxOutput, running);
                AssertDecision(AdmissionDecisionKind.Defer, VideoPendingReason.Unknown, Sample(new Measured<double>(Disposition.Absent, 0.0), Known(5000)), Terms, MaxOutput, running);
                AssertDecision(AdmissionDecisionKind.Defer, VideoPendingReason.Unknown, Sample(Cpu(10.0), new Measured<long>(Disposition.Unavailable, 5000)), Terms, MaxOutput, running);
                AssertDecision(AdmissionDecisionKind.Defer, VideoPendingReason.Unknown, Sample(Cpu(10.0), new Measured<long>(Disposition.Absent, 5000)), Terms, MaxOutput, running);
                AssertDecision(AdmissionDecisionKind.Defer, VideoPendingReason.Unknown, Sample(Cpu(double.NaN), Known(5000)), Terms, MaxOutput, running);
                AssertDecision(AdmissionDecisionKind.Defer, VideoPendingReason.Unknown, Sample(Cpu(-0.5), Known(5000)), Terms, MaxOutput, running);
                AssertDecision(AdmissionDecisionKind.Defer, VideoPendingReason.Unknown, Sample(Cpu(100.5), Known(5000)), Terms, MaxOutput, running);
                AssertDecision(AdmissionDecisionKind.Defer, VideoPendingReason.Unknown, Sample(Cpu(double.PositiveInfinity), Known(5000)), Terms, MaxOutput, running);
                AssertDecision(AdmissionDecisionKind.Defer, VideoPendingReason.Unknown, Sample(Cpu(10.0), Known(-1)), Terms, MaxOutput, running);
                AssertDecision(AdmissionDecisionKind.Defer, VideoPendingReason.Unknown, null, Terms, MaxOutput, running);
                AssertDecision(AdmissionDecisionKind.Defer, VideoPendingReason.Unknown, Sample(Cpu(10.0), Known(5000)), null, MaxOutput, running);
                AssertDecision(AdmissionDecisionKind.Defer, VideoPendingReason.Unknown, Sample(Cpu(10.0), Known(5000)), Terms, -1, running);
                //◇ an unknown CPU is not overruled by a short disk: unknown is answered first.
                AssertDecision(AdmissionDecisionKind.Defer, VideoPendingReason.Unknown, Sample(new Measured<double>(Disposition.Unavailable, 0.0), Known(0)), Terms, MaxOutput, running);
            }
        }

        [Fact]
        public void Decide_FreeDiskBelowTheMaximumOutput_DefersDiskInsufficient_BeforeAnyCpuAnswer()
        {
            foreach (bool running in new[] { false, true })
            {
                AssertDecision(AdmissionDecisionKind.Defer, VideoPendingReason.Disk, Sample(Cpu(0.0), Known(999)), Terms, MaxOutput, running);
                AssertDecision(AdmissionDecisionKind.Defer, VideoPendingReason.Disk, Sample(Cpu(95.0), Known(0)), Terms, MaxOutput, running);
            }
            AssertDecision(AdmissionDecisionKind.Start, VideoPendingReason.None, Sample(Cpu(10.0), Known(1000)), Terms, MaxOutput, false);
            AssertDecision(AdmissionDecisionKind.Continue, VideoPendingReason.None, Sample(Cpu(10.0), Known(1000)), Terms, MaxOutput, true);
            AssertDecision(AdmissionDecisionKind.Start, VideoPendingReason.None, Sample(Cpu(10.0), Known(0)), Terms, 0, false);
        }

        [Fact]
        public void Decide_ExtremeTerms_FollowTheSameStrictAndInclusiveEdges()
        {
            var never = new AdmissionTerms(0, 0, "machine", TimeSpan.Zero);
            AssertDecision(AdmissionDecisionKind.Defer, VideoPendingReason.Cpu, Sample(Cpu(0.0), Known(5000)), never, MaxOutput, false);
            AssertDecision(AdmissionDecisionKind.Pause, VideoPendingReason.Cpu, Sample(Cpu(0.0), Known(5000)), never, MaxOutput, true);
            var always = new AdmissionTerms(100, 100, "machine", TimeSpan.Zero);
            AssertDecision(AdmissionDecisionKind.Start, VideoPendingReason.None, Sample(Cpu(99.999), Known(5000)), always, MaxOutput, false);
            AssertDecision(AdmissionDecisionKind.Defer, VideoPendingReason.Cpu, Sample(Cpu(100.0), Known(5000)), always, MaxOutput, false);
            AssertDecision(AdmissionDecisionKind.Continue, VideoPendingReason.None, Sample(Cpu(99.999), Known(5000)), always, MaxOutput, true);
            AssertDecision(AdmissionDecisionKind.Pause, VideoPendingReason.Cpu, Sample(Cpu(100.0), Known(5000)), always, MaxOutput, true);
        }

        private void Expect(double cpu, bool running, AdmissionDecisionKind kind, VideoPendingReason reason)
        {
            AssertDecision(kind, reason, Sample(Cpu(cpu), Known(5000)), Terms, MaxOutput, running);
        }

        private void AssertDecision(AdmissionDecisionKind kind, VideoPendingReason reason, MachineSample sample, AdmissionTerms terms, long maxOutput, bool running)
        {
            AdmissionDecision decision = _admission.Decide(sample, terms, maxOutput, running);
            string label = "cpu=" + (sample == null ? "no sample" : sample.CpuPercent.Disposition + "/" + sample.CpuPercent.Value) + " disk=" + (sample == null ? "-" : sample.FreeDiskBytes.Disposition + "/" + sample.FreeDiskBytes.Value) + " running=" + running;
            Assert.True(kind == decision.Kind && reason == decision.Reason, label + ": expected " + kind + "(" + reason + "), got " + decision.Kind + "(" + decision.Reason + ")");
        }

        private static Measured<double> Cpu(double percent) { return new Measured<double>(Disposition.Observed, percent); }

        private static Measured<long> Known(long bytes) { return new Measured<long>(Disposition.Observed, bytes); }

        private static MachineSample Sample(Measured<double> cpu, Measured<long> freeDisk)
        {
            var observed = new ObservationTime("mega-clock-test", true, 20000000, 20000000, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
            var busy = new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromSeconds(1));
            var capacity = new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromSeconds(2));
            var memory = new Measured<long>(Disposition.Observed, 1);
            return new MachineSample(cpu, busy, capacity, memory, memory, freeDisk, ImmutableArray<OwnProcessSample>.Empty, observed);
        }
    }
}
