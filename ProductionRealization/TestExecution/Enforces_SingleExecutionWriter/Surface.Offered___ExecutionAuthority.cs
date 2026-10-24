// ◆ Single-writer authority for one execution: acquire and release.
using System.Threading;

namespace Mega.TestExecution.Enforces_SingleExecutionWriter
{
    public interface IExecutionAuthority
    {
        // [Constraint] AcquireExecutionAuthority [REQ-034, REQ-001]: Take the process-held exclusion and durably
        //   advance the epoch before granting; the same live holder reuses its grant; never grant over a retained or
        //   acting writer.
        AcquireResult Acquire(AcquireRequest request, CancellationToken cancellation);

        // [Constraint] ReleaseExecutionAuthority [REQ-034]: Close admission atomically with reading what is still
        //   acting, answer Owed while anything acts, then release the exclusion and confirm it; never release on a
        //   caller's assertion.
        ReleaseResult Release(ReleaseRequest request, CancellationToken cancellation);
    }
}
