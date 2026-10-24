// ◆ One immutable validated history revision.
using System.Threading;

namespace Mega.TestExecution.Maintains_ExecutionRecord
{
    public interface IExecutionRead
    {
        // [Constraint] ReadExecution [REQ-019, REQ-022, REQ-042, REQ-008]: Return one settled revision with its pins
        //   satisfied, Changing only while a write of it in this process is still acting (after it returns, the current
        //   validated bytes are read: old or new revision, a typed Corrupt/IncompatibleFormat refusal, or Unavailable),
        //   and Unavailable when an expected record cannot be found; never repair on read or invent missing history.
        ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation);
    }
}
