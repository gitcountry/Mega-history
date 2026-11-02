//◆ Defines fixture activation, typed rows and exact next-test release outcomes.
//◆ Best-known arts: boundary adapter; explicit protocol outcomes.
//◇ Minimal sufficiency: one fixture boundary; no workflow or test-result inference.
using System.Threading;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    public interface IScriptExecution
    {
        //◆ StartOwnedRuntime [REQ-034, REQ-002]: Launch one private runtime host for this invocation and
        //◆  authenticate its exact process; no supervisor.
        StartRuntimeAnswer StartOwnedRuntime(StartRuntimeRequest request, CancellationToken cancellation);

        //◆ ActivateScript [REQ-001, REQ-024, REQ-017]: Activate Mega before setup or test activity through
        //◆  the authenticated channel, naming this runner's unreleased predecessor while the runner gate is closed, so
        //◆  the runtime answers PredecessorUnsettled instead of starting this test. If an earlier Activate's reply was
        //◆  lost or unknown while an older predecessor was held, so that a newer invocation may have started that no
        //◆  answer named, the fixture itself answers PredecessorUnsettled to every other invocation without sending an
        //◆  Activate, and the runner process stays blocked until a later Activate for that same invocation id has an
        //◆  answer that names its binding; there is no other recovery within the runner.
        ScriptActivateAnswer Activate(ScriptActivateRequest request, CancellationToken cancellation);

        //◆ ExecuteRow [REQ-024, REQ-041, REQ-022]: Translate one FitSharp row at the compatibility boundary
        //◆  and preserve the runtime's distinct result in ScriptRowAnswer.Status, not only diagnostic text; no PFBN
        //◆  reuse.
        ScriptRowAnswer Execute(ScriptRowRequest request, CancellationToken cancellation);

        //◆ EndScript [REQ-017, REQ-034]: Preserve any terminal reported by End, then confirm release; only Released opens the
        //◆  runner gate. RuntimeGone, ReleaseOwed, Expired and Cancelled are truthful answers that leave the gate
        //◆  closed: a dead runtime proves neither cleanup nor a durable handoff.
        //◆  Release can finish after End answered without a terminal; Released alone does not establish OutcomeKnown.
        ScriptEndAnswer EndExecution(ScriptEndRequest request, CancellationToken cancellation);

        //◆ RetireScript [REQ-034]: Disconnect and retire the fixture side; never kill the runtime by name,
        //◆  and never open the runner gate.
        ScriptRetireAnswer Retire(ScriptRetireRequest request, CancellationToken cancellation);
    }
}
