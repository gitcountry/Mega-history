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
    // [Constraint] Activation acknowledgement, latched per exact retained predecessor: a past fact that the fixture
    //   received this predecessor's own successful activation, never a probe of whether it is active now.
    //   RecordActivationAcknowledged sets it only for the predecessor the gate holds for that exact binding (anything
    //   else changes nothing). Once set it survives a later Failed or Unavailable reply, a channel loss, a fixture
    //   object FitSharp replaced and any repeated unknown input; Read reports it in RunnerPredecessor's
    //   ActivationAcknowledged. It starts false whenever the held predecessor changes to a different invocation or
    //   binding, by whichever path, and is kept only while the same invocation is refined from its invocation id to
    //   its binding (CloseFor), so an earlier execution's true never carries into a new one. False means unknown,
    //   never that activation did not happen.
    // [Constraint] Lifetime: one per runner process, created by UnitFactory.CreateGate and carried outside this unit
    //   only as its opaque IRunnerGate (in the box composition's RunnerScope); only FixtureEndpoint, given it back,
    //   operates it. The acknowledgement adds no owner, store or lifetime: it lives in this gate's held predecessor.
    internal sealed class NextTestGate : IRunnerGate
    {
        internal RunnerPredecessor Read() { throw new NotImplementedException(); }
        internal bool TryCloseForInvocation(string invocationId, ProcessRef host) { throw new NotImplementedException(); }
        internal void CloseFor(ExecutionBinding activated) { throw new NotImplementedException(); }
        internal void RecordActivationAcknowledged(ExecutionBinding activated) { throw new NotImplementedException(); }
        internal void RecordReportedTerminal(ExecutionBinding execution, string terminalIdentity) { throw new NotImplementedException(); }
        internal void OpenAfterRelease(ExecutionBinding released) { throw new NotImplementedException(); }
    }
}
