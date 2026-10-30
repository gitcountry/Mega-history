// ◆ The Pair arrangement's own teardown: an unjoined qualifier retains its root and diagnostic, while an assertion
//   failure stays visible beside incomplete cleanup. The retirement stand-in
//   (Arrangement.Substitute___HeldQualificationRetirement) wraps the real inert qualifier.
using System;
using System.IO;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    public sealed class CaptureInventoryPairToolTest
    {
        [Fact]
        public void Dispose_RetainsTheRootAndReportsUnjoinedQualification_ThenDeletesOnlyAfterActualRetirement()
        {
            foreach (QualificationRetirement answer in new[] { QualificationRetirement.Owed, QualificationRetirement.Expired })
            {
                HeldQualificationRetirement held = null;
                var pair = new CaptureInventoryPair(CaptureValues.Terms(), actual => held = new HeldQualificationRetirement(actual, answer));
                string retained = Path.Combine(pair.RootPath, "retained.txt");
                pair.Run(_ =>
                {
                    File.WriteAllText(retained, "the native owner may still need this root");
                    try
                    {
                        Exception observed = Record.Exception(() => pair.Dispose());
                        Assert.Equal(1, held.Calls);
                        Assert.True(File.Exists(retained));
                        Assert.True(Directory.Exists(pair.RootPath));
                        InvalidOperationException failure = Assert.IsType<InvalidOperationException>(observed);
                        Assert.Contains(answer.ToString(), failure.Message);
                        Assert.Contains(pair.RootPath, failure.Message);
                    }
                    finally
                    {
                        held.Release = true;
                    }
                });
                Assert.False(Directory.Exists(pair.RootPath));
                Assert.True(held.ActuallyRetired);
            }
        }

        [Fact]
        public void Run_PreservesTheOriginalPrimaryFailure_WhenActualQualificationRetirementCompletes()
        {
            var pair = new CaptureInventoryPair(CaptureValues.Terms());
            string retained = Path.Combine(pair.RootPath, "primary-input.txt");
            var primary = new InvalidOperationException("primary Pair assertion failed");
            InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() => pair.Run(_ =>
            {
                File.WriteAllText(retained, "retain the available primary-failure input");
                throw primary;
            }));
            Assert.Same(primary, failure);
            Assert.True(Directory.Exists(pair.RootPath));
            Assert.Equal("retain the available primary-failure input", File.ReadAllText(retained));
        }

        [Fact]
        public void Run_PreservesThePrimaryFailureBesideTheUnjoinedQualifierAndItsRetainedRoot()
        {
            HeldQualificationRetirement held = null;
            var pair = new CaptureInventoryPair(CaptureValues.Terms(), actual => held = new HeldQualificationRetirement(actual, QualificationRetirement.Owed));
            string retained = Path.Combine(pair.RootPath, "primary-cleanup-input.txt");
            var primary = new InvalidOperationException("primary Pair assertion failed");
            pair.Run(_ =>
            {
                File.WriteAllText(retained, "retain through later cleanup success");
                try
                {
                    AggregateException failure = Assert.Throws<AggregateException>(() => pair.Run(__ => { throw primary; }));
                    Assert.Same(primary, failure.InnerExceptions[0]);
                    Exception cleanup = failure.InnerExceptions[1];
                    Assert.Contains("Owed", cleanup.Message);
                    Assert.Contains(pair.RootPath, cleanup.Message);
                    Assert.True(Directory.Exists(pair.RootPath));
                    Assert.Equal(1, held.Calls);
                }
                finally
                {
                    held.Release = true;
                }
            });
            Assert.True(Directory.Exists(pair.RootPath));
            Assert.True(held.ActuallyRetired);
            Assert.Equal("retain through later cleanup success", File.ReadAllText(retained));
        }
    }
}
