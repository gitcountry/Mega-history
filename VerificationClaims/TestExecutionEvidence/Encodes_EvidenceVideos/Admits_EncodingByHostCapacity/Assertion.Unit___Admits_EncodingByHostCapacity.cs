//◆ Scope: Checks start/continue/pause/defer decisions through the unit's real offer on supplied samples.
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
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Use controlled H1 interval samples and literal expected decisions under the test-design standards.
    //◇   Because:    They discriminate threshold policy independently of the subject's own comparisons. The samples
    //◇               stand in for measured intervals.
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
        public void Decide_ZeroTermsAlwaysHold_HundredTermsNeverHoldForCpu()
        {
            var never = new AdmissionTerms(0, 0, "machine", TimeSpan.Zero);
            AssertDecision(AdmissionDecisionKind.Defer, VideoPendingReason.Cpu, Sample(Cpu(0.0), Known(5000)), never, MaxOutput, false);
            AssertDecision(AdmissionDecisionKind.Pause, VideoPendingReason.Cpu, Sample(Cpu(0.0), Known(5000)), never, MaxOutput, true);
            var always = new AdmissionTerms(100, 100, "machine", TimeSpan.Zero);
            AssertDecision(AdmissionDecisionKind.Start, VideoPendingReason.None, Sample(Cpu(99.999), Known(5000)), always, MaxOutput, false);
            AssertDecision(AdmissionDecisionKind.Start, VideoPendingReason.None, Sample(Cpu(100.0), Known(5000)), always, MaxOutput, false);
            AssertDecision(AdmissionDecisionKind.Continue, VideoPendingReason.None, Sample(Cpu(99.999), Known(5000)), always, MaxOutput, true);
            AssertDecision(AdmissionDecisionKind.Continue, VideoPendingReason.None, Sample(Cpu(100.0), Known(5000)), always, MaxOutput, true);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Pair a start of 60 with a pause of 100.
        //◇   Because:    Only one threshold is exactly 100, so the rule must act on each threshold separately.
        [Fact]
        public void Decide_StartSixtyStillDefers_WhileOnlyThePauseIsExactlyHundred()
        {
            var mixed = new AdmissionTerms(60, 100, "machine", TimeSpan.Zero);
            AssertDecision(AdmissionDecisionKind.Start, VideoPendingReason.None, Sample(Cpu(59.999), Known(5000)), mixed, MaxOutput, false);
            AssertDecision(AdmissionDecisionKind.Defer, VideoPendingReason.Cpu, Sample(Cpu(60.0), Known(5000)), mixed, MaxOutput, false);
            AssertDecision(AdmissionDecisionKind.Defer, VideoPendingReason.Cpu, Sample(Cpu(100.0), Known(5000)), mixed, MaxOutput, false);
            AssertDecision(AdmissionDecisionKind.Continue, VideoPendingReason.None, Sample(Cpu(100.0), Known(5000)), mixed, MaxOutput, true);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Replay the 60 and 85 terms shipped before the exact-100 rule.
        //◇   Because:    Accepted work keeps the terms it froze, so those terms must defer and pause as before.
        [Fact]
        public void Decide_OlderAcceptedSixtyEightyFiveTerms_KeepTheirDeferAndPauseEdges()
        {
            var older = new AdmissionTerms(60, 85, "machine", TimeSpan.Zero);
            AssertDecision(AdmissionDecisionKind.Start, VideoPendingReason.None, Sample(Cpu(59.999), Known(5000)), older, MaxOutput, false);
            AssertDecision(AdmissionDecisionKind.Defer, VideoPendingReason.Cpu, Sample(Cpu(60.0), Known(5000)), older, MaxOutput, false);
            AssertDecision(AdmissionDecisionKind.Continue, VideoPendingReason.None, Sample(Cpu(84.999), Known(5000)), older, MaxOutput, true);
            AssertDecision(AdmissionDecisionKind.Pause, VideoPendingReason.Cpu, Sample(Cpu(85.0), Known(5000)), older, MaxOutput, true);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give 100 and 100 terms an unknown CPU reading and a disk below the maximum output.
        //◇   Because:    The exact-100 rule must not run before the unknown and disk checks.
        [Fact]
        public void Decide_HundredTerms_StillDeferUnknownAndLowDiskFirst()
        {
            var always = new AdmissionTerms(100, 100, "machine", TimeSpan.Zero);
            foreach (bool running in new[] { false, true })
            {
                AssertDecision(AdmissionDecisionKind.Defer, VideoPendingReason.Unknown, Sample(new Measured<double>(Disposition.Unavailable, 0.0), Known(5000)), always, MaxOutput, running);
                AssertDecision(AdmissionDecisionKind.Defer, VideoPendingReason.Disk, Sample(Cpu(0.0), Known(999)), always, MaxOutput, running);
            }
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
