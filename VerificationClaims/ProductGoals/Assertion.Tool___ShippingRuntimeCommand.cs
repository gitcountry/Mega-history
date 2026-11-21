//◆ Scope: Checks real test-root ownership and preservation of setup, primary and cleanup failures.
using System;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class ShippingRuntimeCommandSetupTest
    {
        //◆ Scope:        Remove a successful private package; preserve a failed one's original package and locator.
        [Fact]
        public void WithRoots_RemovesOnlyTheSuccessfulPrivateStage_AndRetainsTheFailedStageForDiagnosis()
        {
            string successPolicy = null;
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                command.StagePrivateRuntimePackage();
                successPolicy = command.DerivedSettingsFile;
                Assert.True(File.Exists(successPolicy));
            });
            string successStage = successPolicy.Substring(0, successPolicy.Length - ".evidence.settings".Length);
            Assert.False(Directory.Exists(successStage));
            Assert.False(File.Exists(successPolicy));

            ShippingRuntimeCommand failed = null;
            var primary = new InvalidOperationException("induced private-stage body failure");
            Assert.Same(primary, Assert.Throws<InvalidOperationException>(() =>
                ShippingRuntimeCommand.WithRoots("data", command =>
                {
                    failed = command;
                    command.StagePrivateRuntimePackage();
                    throw primary;
                })));
            string failedPolicy = failed.DerivedSettingsFile;
            string failedStage = failedPolicy.Substring(0, failedPolicy.Length - ".evidence.settings".Length);
            Assert.True(Directory.Exists(failedStage));
            Assert.True(File.Exists(failedPolicy));
            string[] roots = File.ReadAllLines(Path.Combine(failed.FailureEvidenceRoot, "roots.txt"));
            Assert.Contains(failedStage, roots);
            Assert.Contains(failedPolicy, roots);
            var cleanup = new List<Exception>();
            try { StockRunnerCase.RemoveOwnHostPackage(failedStage); }
            catch (Exception failure) { cleanup.Add(failure); }
            try { Directory.Delete(failed.FailureEvidenceRoot, true); }
            catch (Exception failure) { cleanup.Add(failure); }
            if (cleanup.Count != 0) throw new AggregateException("induced-failure control cleanup failed", cleanup);
            Assert.False(Directory.Exists(failedStage));
            Assert.False(File.Exists(failedPolicy));
            Assert.False(Directory.Exists(failed.FailureEvidenceRoot));
        }

        [Fact]
        public void WithRoots_PreservesTheAssertionAndAllEvidence_WhenPublicationCleanupAlsoFails()
        {
            ShippingRuntimeCommand command = null;
            FileStream held = null;
            var primary = new InvalidOperationException("induced primary assertion");
            string publication = null;
            string otherPublication = null;
            try
            {
                AggregateException failure = Assert.Throws<AggregateException>(() =>
                    ShippingRuntimeCommand.WithRoots("data", current =>
                    {
                        command = current;
                        publication = current.PublicationRoot;
                        otherPublication = current.PublicationRootOfLength(publication.Length + 1);
                        string file = Path.Combine(publication, "held.txt");
                        File.WriteAllText(file, "publication evidence");
                        File.WriteAllText(Path.Combine(current.DataRoot, "case.txt"), "case evidence");
                        held = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
                        throw primary;
                    }));
                Assert.Contains(failure.Flatten().InnerExceptions, error => ReferenceEquals(error, primary));
                Assert.Contains(failure.Flatten().InnerExceptions, error => error is IOException);
                Assert.False(Directory.Exists(command.Root));
                Assert.False(Directory.Exists(otherPublication));
                Assert.True(Directory.Exists(publication));
                Assert.Equal("publication evidence", File.ReadAllText(Path.Combine(command.FailureEvidenceRoot,
                    "publication-0", "held.txt")));
                Assert.Equal("case evidence", File.ReadAllText(Path.Combine(command.FailureEvidenceRoot,
                    "case", "data", "case.txt")));
            }
            finally
            {
                if (held != null) held.Dispose();
                if (command != null) command.Dispose();
            }
            Directory.Delete(command.FailureEvidenceRoot, true);
        }

        [Fact]
        public void Constructor_PreservesSetupFailureEvidence_AndRemovesTheCreatedCaseRoot()
        {
            ArgumentException failure = Assert.Throws<ArgumentException>(() => new ShippingRuntimeCommand("bad\0root"));
            string evidence = Assert.IsType<string>(failure.Data["ShippingRuntimeCommandFailureEvidence"]);
            string[] roots = File.ReadAllLines(Path.Combine(evidence, "roots.txt"));
            Assert.Single(roots);
            Assert.False(Directory.Exists(roots[0]));
            Assert.True(Directory.Exists(Path.Combine(evidence, "case")));
            Directory.Delete(evidence, true);
        }

        [Fact]
        public void WithRoots_KeepsAnotherInstanceHealthy_WhenOneBodyAndPublicationCleanupFail()
        {
            ShippingRuntimeCommand healthy = null;
            ShippingRuntimeCommand failing = null;
            FileStream held = null;
            var primary = new InvalidOperationException("induced overlapping-case failure");
            try
            {
                ShippingRuntimeCommand.WithRoots("healthy data", current =>
                {
                    healthy = current;
                    string report = Path.Combine(healthy.Root, "healthy-report.txt");
                    AggregateException failure = Assert.Throws<AggregateException>(() =>
                        ShippingRuntimeCommand.WithRoots("failing data", other =>
                        {
                            failing = other;
                            Assert.NotEqual(healthy.Root, failing.Root);
                            Assert.NotEqual(healthy.PublicationRoot, failing.PublicationRoot);
                            Assert.NotEqual(healthy.CompleteEnvironment()["TEMP"], failing.CompleteEnvironment()["TEMP"]);
                            Assert.True(Directory.Exists(healthy.Root) && Directory.Exists(failing.Root));
                            string file = Path.Combine(failing.PublicationRoot, "held.txt");
                            File.WriteAllText(file, "failed instance evidence");
                            held = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
                            CommandRun before = healthy.Run(healthy.CompleteEnvironment(), 30000,
                                "--mega-final-wait", "--empty", "--timeout-seconds", "0", "--poll-ms", "50",
                                "--report-file", report);
                            Assert.True(before.Launch.NormalCompletion && before.Launch.SingleProcess &&
                                before.Launch.ExitCode == 0, before.Describe());
                            Assert.Contains("exit: Ready (0)", File.ReadAllText(report));
                            throw primary;
                        }));
                    Assert.Contains(failure.Flatten().InnerExceptions, error => ReferenceEquals(error, primary));
                    Assert.Contains(failure.Flatten().InnerExceptions, error => error is IOException);
                    Assert.False(Directory.Exists(failing.Root));
                    Assert.True(Directory.Exists(failing.PublicationRoot));
                    Assert.Equal("failed instance evidence", File.ReadAllText(Path.Combine(failing.FailureEvidenceRoot,
                        "publication-0", "held.txt")));
                    Assert.True(Directory.Exists(healthy.Root));
                    byte[] reportBeforeRead = File.ReadAllBytes(report);
                    CommandRun after = healthy.Run(healthy.CompleteEnvironment(), 30000,
                        "--mega-review", "locate", "--max-items", "1", "--max-bytes", "1048576");
                    Assert.True(after.Launch.NormalCompletion && after.Launch.SingleProcess &&
                        after.Launch.ExitCode == 0, after.Describe());
                    Assert.Contains("items: 0", after.Output);
                    Assert.Equal(reportBeforeRead, File.ReadAllBytes(report));
                });
            }
            finally
            {
                if (held != null) held.Dispose();
                if (failing != null) failing.Dispose();
            }
            Assert.False(Directory.Exists(healthy.Root));
            Assert.False(Directory.Exists(healthy.PublicationRoot));
            Assert.False(Directory.Exists(failing.PublicationRoot));
            Directory.Delete(failing.FailureEvidenceRoot, true);
        }

        [Fact]
        public void NewDirectory_RefusesOccupiedNames_WithoutAdoptingOrDeletingThem()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                string parent = Path.Combine(command.Root, "collisions");
                Directory.CreateDirectory(parent);
                string names = "0123456789abcdef";
                foreach (char name in names)
                {
                    string path = Path.Combine(parent, name.ToString());
                    Assert.False(File.Exists(path) || Directory.Exists(path));
                    Directory.CreateDirectory(path);
                    using (var file = new FileStream(Path.Combine(path, "sentinel"), FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        file.WriteByte((byte)name);
                }
                Assert.Throws<IOException>(() => ShippingRuntimeCommand.NewDirectory(parent, 1, ""));
                foreach (char name in names)
                    Assert.Equal(new[] { (byte)name }, File.ReadAllBytes(Path.Combine(parent, name.ToString(), "sentinel")));
            });
        }
    }
}
