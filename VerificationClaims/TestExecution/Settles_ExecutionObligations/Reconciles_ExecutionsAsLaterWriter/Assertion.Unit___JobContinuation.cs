// ◆ Unit cases for the reconciliation's job continuation: one held job per binding, replaced by the next hold and
//   removed by a clear.
using Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter;
using Xunit;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    public sealed class JobContinuationUnitTest
    {
        // [Constraint] a binding holds only its latest job; another binding's hold or clear never touches it; a clear
        //   leaves nothing held, so that binding's next pass starts from the first listed job.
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
