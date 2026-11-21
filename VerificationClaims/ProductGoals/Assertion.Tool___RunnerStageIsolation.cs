//◆ Scope: Checks that policy-editing runner arrangements leave the shared stage's deployed inputs untouched.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class RunnerStageIsolationToolTest
    {
        //◇ CiteReliedOnFact:
        //◇   Source:     The shipped sibling package layout that StockRunnerCase stages.
        //◇   Fact:       The fixture entry output sits beside this test output under this name.
        private const string EntryOutput = "Exposes_FitSharpFixture.Entry";
        private const string FailureVideoObligation = "obligation=FailureVideo,Required,ContinuedFailure";

        //◆ Scope:
        //◆   Covers:     A cohort built for a policy-editing caller, each runner's policy path and the shared stage's
        //◆               policy bytes after every runner's policy is rewritten as the real callers rewrite it.
        //◆   Excludes:   A runtime launch, or which policy a later run resolves.
        [Fact]
        public void PolicyEditingCohort_GivesEachRunnerItsOwnStage_AndLeavesTheSharedPolicyByteIdentical()
        {
            const int Runners = 2;
            var shared = new StockRunnerCase();
            byte[] published = File.ReadAllBytes(shared.SettingsFile);
            var cohort = ConcurrentRunnerIsolationCase.OwnStages(Runners, false);
            var policies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            policies.Add(Path.GetFullPath(shared.SettingsFile));
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Refuse a shared or repeated policy path before writing any runner's policy.
            //◇   Because:    A failing arrangement would otherwise rewrite the policy every other case in this process
            //◇               reads.
            for (int i = 0; i < Runners; i++)
                Assert.True(policies.Add(Path.GetFullPath(cohort.Runner(i).SettingsFile)), "runner " + i
                    + " of a policy-editing cohort deploys from a policy file another case also reads: "
                    + cohort.Runner(i).SettingsFile);
            for (int i = 0; i < Runners; i++)
                File.WriteAllText(cohort.Runner(i).SettingsFile, Edited(), new UTF8Encoding(false));
            string[] stages = new string[Runners];
            for (int i = 0; i < Runners; i++)
                stages[i] = Path.GetDirectoryName(cohort.Runner(i).Deployment);
            cohort.RemovePrivateStages();
            foreach (string stage in stages)
            {
                Assert.False(Directory.Exists(stage));
                Assert.False(File.Exists(StockRunnerCase.SettingsFileFor(stage)));
            }
            Assert.Equal(published, File.ReadAllBytes(shared.SettingsFile));
        }

        //◆ Scope:
        //◆   Covers:     A cohort whose caller edits no policy keeps every runner on the shared stage.
        //◆   Excludes:   Whether that shared policy is the published default; the shared stage itself checks it.
        [Fact]
        public void OrdinaryCohort_KeepsEveryRunnerOnTheSharedStage()
        {
            var shared = new StockRunnerCase();
            var cohort = new ConcurrentRunnerIsolationCase(2);
            for (int i = 0; i < 2; i++)
                Assert.Equal(Path.GetFullPath(shared.SettingsFile), Path.GetFullPath(cohort.Runner(i).SettingsFile));
        }

        //◆ Scope:
        //◆   Covers:     A private shared stage, keyed by its own staged image, whose published policy is rewritten
        //◆               and whose next case is then refused with the stage-ownership rule.
        //◆   Excludes:   The default shared stage, which other cases in this process read.
        [Fact]
        public void SharedStage_RefusesTheNextCase_WhenItsPublishedPolicyBytesChanged()
        {
            StockRunnerCase parent = PrivateStageParent();
            string image = parent.RuntimeImage;
            var first = new StockRunnerCase(PinnedStockRunner.Folder, Entry(), image);
            File.WriteAllText(first.SettingsFile, Edited(), new UTF8Encoding(false));
            AssertRefused(image);
            parent.RemovePrivateStage();
        }

        //◆ Scope:
        //◆   Covers:     A private shared stage that gains a stage fixture settings file after its first case.
        //◆   Excludes:   The default shared stage, which other cases in this process read.
        [Fact]
        public void SharedStage_RefusesTheNextCase_WhenAStageFixtureSettingsFileAppears()
        {
            StockRunnerCase parent = PrivateStageParent();
            string image = parent.RuntimeImage;
            var first = new StockRunnerCase(PinnedStockRunner.Folder, Entry(), image);
            string fixtureSettings = Path.GetDirectoryName(first.Deployment) + ".fixture.settings";
            Assert.False(File.Exists(fixtureSettings), fixtureSettings);
            File.WriteAllText(fixtureSettings, "MEGA-FIXTURE-SETTINGS-V1\nend\n", new UTF8Encoding(false));
            AssertRefused(image);
            parent.RemovePrivateStage();
        }

        //◆ Scope:        Refuse removal of a shared package or a no-image case root without changing either.
        [Fact]
        public void PrivateStageRemoval_RefusesSharedStagesAndCaseRoots_AndPreservesTheirBytes()
        {
            var shared = new StockRunnerCase();
            byte[] image = File.ReadAllBytes(shared.RuntimeImage);
            byte[] policy = File.ReadAllBytes(shared.SettingsFile);
            Assert.Throws<InvalidOperationException>(shared.RemovePrivateStage);
            Assert.Equal(image, File.ReadAllBytes(shared.RuntimeImage));
            Assert.Equal(policy, File.ReadAllBytes(shared.SettingsFile));

            StockRunnerCase absent = StockRunnerCase.WithoutHostPackage();
            string root = Path.GetDirectoryName(absent.Deployment);
            byte[] ownPolicy = File.ReadAllBytes(absent.SettingsFile);
            Assert.Throws<InvalidOperationException>(absent.RemovePrivateStage);
            Assert.True(Directory.Exists(root));
            Assert.Equal(ownPolicy, File.ReadAllBytes(absent.SettingsFile));
        }

        private static void AssertRefused(string image)
        {
            InvalidOperationException refused = Assert.Throws<InvalidOperationException>(
                () => new StockRunnerCase(PinnedStockRunner.Folder, Entry(), image));
            Assert.Contains("StockRunnerCase.OwnStage()", refused.Message);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Key the stage under test by an image no other case names.
        //◇   Because:    Rewriting the default shared stage would change every other case in this process.
        private static StockRunnerCase PrivateStageParent()
        {
            return StockRunnerCase.OwnStage();
        }

        private static string Entry()
        {
            return Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", EntryOutput));
        }

        private static string Edited()
        {
            var lines = new List<string>(StockRunnerCase.EvidenceSettings);
            lines.Insert(lines.Count - 1, FailureVideoObligation);
            return string.Join("\n", lines) + "\n";
        }
    }
}
