// ◆ A real admitted ER history continuation excludes replacement authority until its owned native tail ends.
using System.Linq;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.CooperationGuarantees
{
    public sealed class WriterHandoffCooperationTest
    {
        private readonly ITestOutputHelper _output;
        public WriterHandoffCooperationTest(ITestOutputHelper output) { _output = output; }

        // [Constraint] Actual A1+ER public compositions; controlled admitted pre-native boundary, not held kernel I/O,
        //   process death or cross-process replacement. No unused B1 participant is constructed.
        [Fact]
        public void WriterHandoff_NeverGrantsReplacement_WhenOldWriteCanStillAct()
        {
            new WriterHandoffParticipants().Run(p =>
            {
                _output.WriteLine("WriterHandoff owned root " + p.Root);
                p.ObserveHeldWriteAndDrain();
                Assert.Equal(BeginTailStatus.Admitted, p.Barrier.ActualStatus);
                Assert.True(p.Barrier.ActualTailWasNonNull);
                Assert.True(p.HeldWriteIncomplete);
                Assert.True(p.OriginalCutLiveDuringProbe);
                Assert.True(p.CutLiveWhenGateOpened);
                Assert.True(p.GateOpenedWithoutLiveReplacement);
                Assert.Equal(p.Activation.Activation.Revision, p.HeldRead.Revision);
                Assert.Null(p.HeldRead.Terminal);
                Assert.DoesNotContain(p.HeldRead.Events, f => f.Identity == "writer-normal-end");
                Assert.Equal(AcquireStatus.Busy, p.ReplacementWhileHeld.Status);
                Assert.Null(p.ReplacementWhileHeld.Grant);
                Assert.Equal(AuthorityReleaseStatus.Owed, p.ReleaseWhileHeld.Status);
                Assert.Equal(1, p.ReleaseWhileHeld.Acting);
                Assert.Equal(BeginTailStatus.Closed, p.ClosedAdmission);
                Assert.False(p.AdmissionProbeHadTail);
                Assert.True(p.Barrier.Returned);
                Assert.Equal(LifecycleStatus.Accepted, p.OldWrite.Status);
                Assert.Equal(TerminalOutcome.Succeeded, p.AfterOldWrite.Terminal.Outcome);
                Assert.Equal("writer-normal-end", p.AfterOldWrite.Terminal.Basis.FactId);
                Assert.Single(p.AfterOldWrite.Events.Where(f => f.Identity == "writer-normal-end"));
                Assert.True(p.AfterOldWrite.Revision > p.HeldRead.Revision);
                Assert.Equal(AuthorityReleaseStatus.Released, p.OldRelease.Status);
                Assert.Equal(0, p.OldRelease.Acting);
                Assert.Equal(TenureStanding.Ended, p.OldTenure.Standing);

                p.WriteWithNewEpochAndProbeOldGrant();
                Assert.Equal(AcquireStatus.Acquired, p.HealthyReplacement.Status);
                Assert.True(p.HealthyReplacement.Grant.Epoch > p.OldEpoch);
                Assert.Equal(GrantPurpose.Recovery, p.HealthyReplacement.Grant.Purpose);
                Assert.Equal(AuthorityReadStatus.Found, p.HealthyAuthority.Status);
                Assert.Equal(AuthorityStanding.Valid, p.HealthyAuthority.Standing);
                Assert.Null(p.BeforeClosure.RecordingClosure);
                Assert.Equal(CloseRecordingStatus.Closed, p.NewClosure.Status);
                Assert.NotNull(p.AfterClosure.RecordingClosure);
                Assert.True(p.AfterClosure.Revision > p.BeforeClosure.Revision);
                Assert.True(p.AfterClosure.RecordingClosure.Revision > p.BeforeClosure.Revision);
                Assert.Equal(p.AfterOldWrite.Terminal.Identity, p.AfterClosure.Terminal.Identity);
                Assert.Equal(p.AfterOldWrite.Activation.MeaningDigest, p.AfterClosure.Activation.MeaningDigest);
                Assert.Equal(LifecycleStatus.StaleAuthority, p.StaleProbe.Status);
                Assert.Equal(p.AfterClosure.Revision, p.AfterStaleProbe.Revision);
                Assert.DoesNotContain(p.AfterStaleProbe.Events, f => f.Identity == "writer-stale-delivery");
                Assert.Equal(TenureStanding.Ended, p.FinalReplacementTenure.Standing);
                _output.WriteLine("WriterHandoff same old write revision " + p.AfterOldWrite.Revision + ", actual replacement epoch " + p.HealthyReplacement.Grant.Epoch + ", new closure revision " + p.AfterClosure.Revision);
            });
        }
    }
}
