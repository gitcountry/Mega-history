//◆ Scope:        Defines fixture activation, typed rows and exact next-test release outcomes.
//◆ Best-known arts: boundary adapter; explicit protocol outcomes.
//◇ Minimal sufficiency: one fixture boundary; no workflow or test-result inference.
using System.Threading;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    public interface IScriptExecution
    {
        //◆ StartOwnedRuntime [REQ-034, REQ-002]
        //◆ Duty:
        //◆   Actor:      Fixture execution.
        //◆   Do:         Launch one private runtime host for the invocation and authenticate that exact process.

        //◆ Scope:
        //◆   Owns:       Launching and authenticating the fixture's private host.
        //◆   Excludes:   Supervising the host's execution.
        StartRuntimeAnswer StartOwnedRuntime(StartRuntimeRequest request, CancellationToken cancellation);

        //◆ ActivateScript [REQ-001, REQ-024, REQ-017]
        //◆ Duty:
        //◆   When:       Before setup or test activity.
        //◆   Actor:      Fixture execution.
        //◆   Do:         Activate Mega through the authenticated channel and name the runner's unreleased predecessor.
        //◆ Duty:
        //◆   Actor:      Runtime.
        //◆   Do:         Admit the successor only after that exact predecessor settles. Keep lapse and withdrawal
        //◆               as their own answers.
        //◆ Meaning:
        //◆   From:       Runtime PredecessorUnsettled.
        //◆   Warrants:   The dispatched activation did not establish predecessor settlement.
        //◆   Excludes:   The separate fixture-local refusal without dispatch.

        //◆ Duty:
        //◆   When:       An activation reply was lost or unknown with an older predecessor held, leaving a potentially
        //◆               started invocation without a named binding.
        //◆   Actor:      Fixture execution.
        //◆   Do:         Refuse every other invocation as PredecessorUnsettled without dispatching Activate. Keep that
        //◆               hold until a later Activate for the same invocation names its binding.
        ScriptActivateAnswer Activate(ScriptActivateRequest request, CancellationToken cancellation);

        //◆ ExecuteRow [REQ-024, REQ-041, REQ-022]
        //◆ Duty:
        //◆   Actor:      Fixture execution.
        //◆   Do:         Translate one FitSharp row at the compatibility boundary and preserve the distinct runtime
        //◆               result in ScriptRowAnswer.Status, independently of the diagnostic text.

        //◆ Scope:
        //◆   Owns:       Translation through Mega's own compatibility boundary.
        //◆   Excludes:   Reuse of PFBN execution mechanisms.
        ScriptRowAnswer Execute(ScriptRowRequest request, CancellationToken cancellation);

        //◆ EndScript [REQ-017, REQ-034]
        //◆ Duty:
        //◆   Actor:      Fixture execution.
        //◆   Do:         Preserve the terminal observed in End, then confirm release. Open a held gate only for
        //◆               Released on its exact binding.

        //◆ Meaning:
        //◆   From:       Released.
        //◆   Warrants:   Release was confirmed.
        //◆   Excludes:   OutcomeKnown without an observed terminal.

        //◆ Meaning:
        //◆   From:       RuntimeGone, ReleaseOwed, Expired or Cancelled.
        //◆   Warrants:   This answer does not discharge a held gate.
        //◆   Excludes:   Cleanup or durable handoff inferred from runtime loss.
        ScriptEndAnswer EndExecution(ScriptEndRequest request, CancellationToken cancellation);

        //◆ RetireScript [REQ-034]
        //◆ Duty:
        //◆   Actor:      Fixture execution.
        //◆   Do:         Disconnect and retire the fixture side. Leave runner-gate standing unchanged and never target
        //◆               a runtime by process name.
        ScriptRetireAnswer Retire(ScriptRetireRequest request, CancellationToken cancellation);
    }
}
