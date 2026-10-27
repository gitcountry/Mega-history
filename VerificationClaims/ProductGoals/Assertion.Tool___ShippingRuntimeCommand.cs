// ◆ Tests the shipping-command arrangement's failure preservation, cleanup and exclusive directory ownership.
using System;
using System.IO;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class ShippingRuntimeCommandSetupTest
    {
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
