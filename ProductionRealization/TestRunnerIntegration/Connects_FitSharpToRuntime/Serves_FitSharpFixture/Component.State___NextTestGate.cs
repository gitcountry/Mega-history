// ◆ The originating runner's next-test gate, held for the runner process across fixture objects.
using System;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    // [Constraint] Closed by the invocation id before a fixture's first Activate frame is sent (only while open: a
    //   closed gate keeps its earlier predecessor, which the new Activate names), then refined to the execution binding
    //   once an answer names it. Opened only by a Released answer for that exact execution. ReleaseOwed, Expired,
    //   Cancelled, RuntimeGone, Refused, a fixture retired before Released, a channel that failed before any answer, or
    //   a fixture object FitSharp replaced all leave it Closed: none of them establishes cleanup or a durable handoff.
    // [Constraint] Lifetime: one per runner process, created by UnitFactory.CreateGate and carried outside this unit
    //   only as its opaque IRunnerGate (in the box composition's RunnerScope); only FixtureEndpoint, given it back,
    //   operates it.
    internal sealed class NextTestGate : IRunnerGate
    {
        internal RunnerPredecessor Read() { throw new NotImplementedException(); }
        internal bool TryCloseForInvocation(string invocationId, ProcessRef host) { throw new NotImplementedException(); }
        internal void CloseFor(ExecutionBinding activated) { throw new NotImplementedException(); }
        internal void RecordReportedTerminal(ExecutionBinding execution, string terminalIdentity) { throw new NotImplementedException(); }
        internal void OpenAfterRelease(ExecutionBinding released) { throw new NotImplementedException(); }
    }
}
