//◆ Unit cases for the reconciliation's job continuation: one held job per binding, replaced by the next hold and
//◆  removed by a clear.
using Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter;
using Xunit;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    public sealed class JobContinuationUnitTest
    {
        [Fact]
        public void Hold_KeepsOnlyTheLatestJobPerBinding_UntilCleared()
        {
            var continuation = new JobContinuation();
            Assert.Null(continuation.Held("a"));
            continuation.Hold("a", RecoveryFacts.Job(1));
            continuation.Hold("a", RecoveryFacts.Job(2));
            continuation.Hold("b", RecoveryFacts.Job(3));
            Assert.Equal("job-2", continuation.Held("a").JobId);
            continuation.Clear("b");
            Assert.Equal("job-2", continuation.Held("a").JobId);
            Assert.Null(continuation.Held("b"));
            continuation.Clear("a");
            Assert.Null(continuation.Held("a"));
        }
    }
}
