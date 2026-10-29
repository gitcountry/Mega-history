// ◆ A shipped recovery worker encounters a damaged owned inventory head while qualified sealed reads preserve
//   still/series truth; exact restoration lets the same worker and a fresh follow-up reach clean idle.
using System;
using System.Globalization;
using System.Linq;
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
                Assert.Equal(1L, CleanIdleAttempts(healthy));
                SealedEvidenceRead before = subject.ReadCorpus("before");
                Assert.Equal(produced.Identity, before.Identity);
                subject.FreezeSource();

                CommandRun adverse = subject.EncounterCorruptHead();
                Assert.True(adverse.Launch.NormalCompletion && adverse.Launch.ExitCode == 0, adverse.Describe());
                Assert.Contains("worker linger 0 ms, origin KickedFrozenPolicy", adverse.Output);
                CleanIdleAttempts(adverse);
                Assert.True(subject.EncounterEstablished, subject.Journal);
                Assert.True(subject.FaultSnapshotPreserved, subject.Journal);
                Assert.True(subject.RestoredSnapshotPreserved, subject.Journal);
                Assert.NotNull(subject.FaultedCorpus);
                Assert.Equal(before.Identity, subject.FaultedCorpus.Identity);

                SealedEvidenceRead after = subject.ReadCorpus("after");
                Assert.Equal(before.Identity, after.Identity);
                CommandRun followup = subject.RunHealthyWorker();
                Assert.Equal(1L, CleanIdleAttempts(followup));
                subject.VerifyRestoredSource("followup");
            });
        }

        private static long CleanIdleAttempts(CommandRun run)
        {
            Assert.True(run.Launch.NormalCompletion && run.Launch.ExitCode == 0, run.Describe());
            string line = Assert.Single(run.Output.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
                .Where(value => value.StartsWith("mega: dispatch ended ", StringComparison.Ordinal)));
            const string prefix = "mega: dispatch ended Idle, reconciliation attempts ";
            Assert.StartsWith(prefix, line);
            string[] observed = line.Substring(prefix.Length).Split(new[] { ", last sweep pending " }, StringSplitOptions.None);
            Assert.Equal(2, observed.Length);
            Assert.Equal("0", observed[1]);
            long attempts;
            Assert.True(long.TryParse(observed[0], NumberStyles.None, CultureInfo.InvariantCulture, out attempts), line);
            Assert.True(attempts > 0, line);
            return attempts;
        }
    }
}
