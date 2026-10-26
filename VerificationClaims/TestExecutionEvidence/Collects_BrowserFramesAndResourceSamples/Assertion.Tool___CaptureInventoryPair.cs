// ◆ The Pair arrangement's own teardown: an unjoined qualifier retains its root and diagnostic, while an assertion
//   failure stays visible beside incomplete cleanup. The retirement stand-in wraps the real inert qualifier.
using System;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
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
                File.WriteAllText(retained, "the native owner may still need this root");
                pair.Run(_ =>
                {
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
            var primary = new InvalidOperationException("primary Pair assertion failed");
            InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() => pair.Run(_ => { throw primary; }));
            Assert.Same(primary, failure);
            Assert.False(Directory.Exists(pair.RootPath));
        }

        [Fact]
        public void Run_PreservesThePrimaryFailureBesideTheUnjoinedQualifierAndItsRetainedRoot()
        {
            HeldQualificationRetirement held = null;
            var pair = new CaptureInventoryPair(CaptureValues.Terms(), actual => held = new HeldQualificationRetirement(actual, QualificationRetirement.Owed));
            var primary = new InvalidOperationException("primary Pair assertion failed");
            pair.Run(_ =>
            {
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
            Assert.False(Directory.Exists(pair.RootPath));
        }

        private sealed class HeldQualificationRetirement : IQualificationRetirement
        {
            private readonly IQualificationRetirement _actual;
            private readonly QualificationRetirement _answer;
            internal bool Release;
            internal int Calls;
            internal bool ActuallyRetired;

            internal HeldQualificationRetirement(IQualificationRetirement actual, QualificationRetirement answer)
            {
                _actual = actual;
                _answer = answer;
            }

            public QualificationRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
            {
                Calls++;
                if (!Release) return _answer;
                QualificationRetirement result = _actual.Retire(cut, cancellation);
                ActuallyRetired = result == QualificationRetirement.Retired;
                return result;
            }
        }
    }
}
