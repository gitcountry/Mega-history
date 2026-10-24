// ◆ Authority standing as a read; confers no write permission.
using System.Threading;

namespace Mega.TestExecution.Enforces_SingleExecutionWriter
{
    public interface IAuthorityRead
    {
        // [Constraint] ReadAuthority [REQ-034, REQ-019]: Report the exact standing and epoch without waiting or
        //   acquiring; never clear Retained after a diagnostic failure.
        ReadAuthorityResult ReadAuthority(ReadAuthorityRequest request, CancellationToken cancellation);

        // [Constraint] ReadTenure [REQ-034, REQ-017]: Answer Ended for a named epoch only when no holder of that epoch
        //   can still act: the process-held exclusion is free (released, or its holder exited, which ends pending I/O),
        //   or the durable epoch has advanced past it; Held while that epoch's holder keeps the exclusion; never infer
        //   an end from a disconnect.
        TenureAnswer ReadTenure(ReadTenureRequest request, CancellationToken cancellation);
    }
}
