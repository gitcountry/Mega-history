// ◆ A shipped recovery worker encounters a damaged owned inventory head without changing sealed still/series truth,
//   then exits normally after the fixture restores the exact original bytes.
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class PreserveSealedEvidenceProductTest
    {
        // [Constraint] The file-open gate and dispatch aggregate establish operational encounter/nonsettlement,
        //   never a requesting PID or typed corruption cause. The fresh corpus requires a real qualified still and
        //   nonempty series; no video, kill, operator-kick settlement or portable-reader claim is made.
        [Fact]
        public void PreserveSealedEvidence_RefusesCorruptSource_WhenRecoveryInventoryRuns()
        {
            SealedEvidenceRecoveryCase.WithCase(subject =>
            {
                SlimRun producer = subject.Produce();
                Assert.True(producer.Launch.NormalCompletion && producer.Launch.LauncherConsoleAttached,
                    producer.Describe());
                Assert.True(producer.Transport == null && producer.RunnerExit == "0" && producer.Drained,
                    producer.Describe());
                Assert.Equal(9, producer.Answers.Length);
                Assert.StartsWith("__EXCEPTION__:", producer.Answers[5]);
                Assert.Contains("System.ArgumentException: FailedContinue:", producer.Answers[5]);
                Assert.StartsWith("Passed:", producer.Answers[6]);
                Assert.StartsWith("Released: Failed", producer.Answers[7]);
                Assert.Equal("/__VOID__/", producer.Answers[8]);

                SealedEvidenceRead produced = subject.ReadCorpus("produced");
                Assert.True(produced.StillCount > 0 && produced.SeriesCount > 0, produced.Identity);
                Assert.Contains(" kind WaitExpired ", produced.Rows);
                Assert.Contains(" wait Verification ", produced.Rows);
                Assert.Contains(" classification ContinuationPermitted ", produced.Rows);
                Assert.Contains(" satisfied false observed ", produced.Rows);

                CommandRun healthy = subject.RunHealthyWorker();
                Assert.True(healthy.Launch.NormalCompletion && healthy.Launch.ExitCode == 0, healthy.Describe());
                Assert.Contains("worker linger 0 ms, origin KickedFrozenPolicy", healthy.Output);
                Assert.Contains("dispatch ended Idle, reconciled 1, still pending 0", healthy.Output);
                SealedEvidenceRead before = subject.ReadCorpus("before");
                Assert.Equal(produced.Identity, before.Identity);
                subject.FreezeSource();

                CommandRun adverse = subject.EncounterCorruptHead();
                Assert.True(adverse.Launch.NormalCompletion && adverse.Launch.ExitCode == 0, adverse.Describe());
                Assert.Contains("worker linger 0 ms, origin KickedFrozenPolicy", adverse.Output);
                Assert.Contains("dispatch ended Idle, reconciled 1, still pending 1", adverse.Output);
                Assert.True(subject.EncounterEstablished, subject.Journal);
                Assert.True(subject.FaultSnapshotPreserved, subject.Journal);
                Assert.True(subject.RestoredSnapshotPreserved, subject.Journal);

                SealedEvidenceRead after = subject.ReadCorpus("after");
                Assert.Equal(before.Identity, after.Identity);
            });
        }
    }
}
