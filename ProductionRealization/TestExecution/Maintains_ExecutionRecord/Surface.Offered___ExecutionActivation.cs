// ◆ Durable activation of one invocation.
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord
{
    public interface IExecutionActivation
    {
        // [Constraint] ActivateExecution [REQ-001, REQ-033, REQ-035]: Durably freeze identity, settings, policy
        //   resolution and the original live tenure (the grant's epoch) and make it discoverable before acknowledging;
        //   a grant whose binding is not BindInvocation of the invocation is Refused(Invalid); an exact semantic retry
        //   under the original tenure's epoch answers Existing and changes nothing; the request Cut is this caller
        //   attempt's operation bound, excluded from frozen meaning/exact-retry comparison; the held policy, observed
        //   time and execution DeadlineCoordinates do not change; an exact retry under another epoch is
        //   Refused(OriginalTenureEnded), never live permission; conflicting reuse creates nothing.
        ActivateResult Activate(ActivateRequest request, CancellationToken cancellation);

        // [Constraint] BindInvocation [REQ-001, REQ-034]: Derive the stable binding of this invocation under the
        //   configured storage root: the execution and activation ids are digests of the invocation id, so the same
        //   invocation always yields the same binding and different invocations different ones; external run, test and
        //   attempt ids play no part; no read, write or allocation.
        ExecutionBinding BindInvocation(string invocationId);
    }
}
