//◆ Scope: Defines fixture activation, typed rows and exact next-test release outcomes.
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
        //◆   Covers:     Launching and authenticating the fixture's private host.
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
        //◆ BoundInference:
        //◆   From:       Runtime PredecessorUnsettled.
        //◆   Warrants:   The runtime received Activate and did not establish predecessor settlement.
        //◆ Duty:
        //◆   When:       An activation reply was lost or unknown with an older predecessor held, leaving a potentially
        //◆               started invocation without a named binding.
        //◆   Actor:      Fixture execution.
        //◆   Do:         Refuse every other invocation as PredecessorUnsettled without dispatching Activate. Keep that
        //◆               hold until a later Activate for the same invocation names its binding.
        ScriptActivateAnswer Activate(ScriptActivateRequest request, CancellationToken cancellation);

        //◆ ExecuteRow [REQ-024, REQ-022]
        //◆ Duty:
        //◆   Actor:      Fixture execution.
        //◆   Do:         Translate one FitSharp row at the fixture boundary and preserve the distinct runtime
        //◆               result in ScriptRowAnswer.Status, independently of the diagnostic text.
        //◆ Scope:
        //◆   Covers:     Translation of Mega vocabulary at the FitSharp boundary.
        //◆   Excludes:   Application-specific row vocabulary and UI workflows.
        ScriptRowAnswer Execute(ScriptRowRequest request, CancellationToken cancellation);

        //◆ Duty:
        //◆   Actor:      Fixture execution.
        //◆   Do:         Take an entry-local rejection into the same row latch without dispatching it. Return the
        //◆               existing entry diagnostic or the already established stop. Only an active row is numbered.
        string RejectEntryRow(string message, int? sourceRow);
        string EntryRowStopMessage { get; }

        //◆ EndScript [REQ-017, REQ-034]
        //◆ Duty:
        //◆   Actor:      Fixture execution.
        //◆   Do:         Preserve the terminal observed in End, then confirm release. Open a held gate only for
        //◆               Released on its exact binding.
        //◆ BoundInference:
        //◆   From:       Released.
        //◆   Warrants:   Release was confirmed. OutcomeKnown still requires a terminal observed on End.
        //◆ BoundInference:
        //◆   From:       RuntimeGone, ReleaseOwed, Expired or Cancelled.
        //◆   Warrants:   This answer does not discharge a held gate.
        //◆   LeavesOpen: Cleanup and durable handoff after runtime loss.
        ScriptEndAnswer EndExecution(ScriptEndRequest request, CancellationToken cancellation);

        //◆ RetireScript [REQ-034]
        //◆ Duty:
        //◆   Actor:      Fixture execution.
        //◆   Do:         Disconnect and retire the fixture side. Leave runner-gate standing unchanged and never target
        //◆               a runtime by process name.
        //◆ BoundInference:
        //◆   From:       Retired.
        //◆   Warrants:   The fixture's channel close and its private host's launch retirement were both observed.
        //◆ BoundInference:
        //◆   From:       Released.
        //◆   Warrants:   This fixture's acknowledged activation was confirmed released and its channel closed.
        //◆   LeavesOpen: Host exit and launch retirement, which stay in the launch owner's passive custody.
        ScriptRetireAnswer Retire(ScriptRetireRequest request, CancellationToken cancellation);
    }
}
