// ◆ The fixture side FitSharp calls; a fixture member returns normally only for its own operation's established answer,
//   and End returns only on release.
using System.Threading;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    public interface IScriptExecution
    {
        // [Constraint] StartOwnedRuntime [REQ-034, REQ-002]: Launch one private runtime host for this invocation and
        //   authenticate its exact process; no supervisor.
        StartRuntimeAnswer StartOwnedRuntime(StartRuntimeRequest request, CancellationToken cancellation);

        // [Constraint] ActivateScript [REQ-001, REQ-024, REQ-017]: Activate Mega before setup or test activity through
        //   the authenticated channel, naming this runner's unreleased predecessor while the runner gate is closed, so
        //   the runtime answers PredecessorUnsettled instead of starting this test.
        ScriptActivateAnswer Activate(ScriptActivateRequest request, CancellationToken cancellation);

        // [Constraint] ExecuteRow [REQ-024, REQ-041, REQ-022]: Translate one FitSharp row at the compatibility boundary
        //   and answer FitSharp from the runtime's line answer; no PFBN reuse.
        ScriptRowAnswer Execute(ScriptRowRequest request, CancellationToken cancellation);

        // [Constraint] EndScript [REQ-017, REQ-034]: Report the terminal, then confirm release; only Released opens the
        //   runner gate. RuntimeGone, ReleaseOwed, Expired and Cancelled are truthful answers that leave the gate
        //   closed: a dead runtime proves neither cleanup nor a durable handoff.
        ScriptEndAnswer EndExecution(ScriptEndRequest request, CancellationToken cancellation);

        // [Constraint] RetireScript [REQ-034]: Disconnect and retire the fixture side; never kill the runtime by name,
        //   and never open the runner gate.
        ScriptRetireAnswer Retire(ScriptRetireRequest request, CancellationToken cancellation);
    }
}
