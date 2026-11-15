//◆ Scope: Controls exact owned process identities through acquisition and retirement.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_OwnedProcesses
{
    public interface IOwnedProcessControl
    {
        //◆ LaunchOwnedProcess [REQ-014, REQ-034]
        //◆ Duty:
        //◆   Actor:      The owned-process box
        //◆   Do:         Start one process in the requested scope with inheritance disabled. Refuse OwnedPipes as
        //◆               Unsupported before native submission. Any supported stdio inheritance must be restricted to
        //◆               newly created pipes. Retain the process handle before reading its exact start identity.
        //◆               For OwnedJob, create the root inside the scope’s one fresh Job before it runs. Never fall
        //◆               back to uncontained creation, pass runner handles or adopt by name.
        LaunchResult Launch(LaunchRequest request, CancellationToken cancellation);

        //◆ RegisterOwnedProcess [REQ-014, REQ-015]
        //◆ Precondition:
        //◆   Requires:   Supply a previously established exact PID and start time.
        //◆   By:         The caller
        //◆ Duty:
        //◆   Actor:      The owned-process box
        //◆   Do:         Adopt only that exact process. Keep a separate pin in each scope, even for the same process.
        //◆               Never adopt by name or nearby time, transfer a pin between scopes, or act on or release the
        //◆               pin of a different scope.
        //◆ BoundInference:
        //◆   From:       AlreadyExited
        //◆   Warrants:   The requested identity is not running now: its exit was observed, its PID is absent, or a
        //◆               different start time holds that PID. Leave that other process untouched.
        //◆   LeavesOpen: Exit time, code, cause, intervention, or any fact about another process, Job or tree.
        //◆ BoundInference:
        //◆   From:       Unavailable
        //◆   Warrants:   Whether the exact identity is running could not be established, including when access was
        //◆               denied.
        RegisterResult Register(RegisterRequest request, CancellationToken cancellation);

        //◆ InterveneOwnedProcess [REQ-014, REQ-021]
        //◆ Duty:
        //◆   Actor:      The owned-process box
        //◆   Do:         Stop or kill only through the exact retained handle and report observed, failed or unknown.
        //◆               Never reopen by PID or release the pin here. Retire or ReleaseExited still owes its release.
        //◆               The current Stop request refuses Unsupported before native submission.
        InterveneResult Intervene(InterveneRequest request, CancellationToken cancellation);

        //◆ RetireOwnedProcesses [REQ-023, REQ-034]
        //◆ Duty:
        //◆   Actor:      The owned-process box
        //◆   Do:         On a valid request, close scope admission and irrevocably request nonblocking cleanup
        //◆               regardless of the caller’s cut or token. Stop every exact process and the OwnedJob without
        //◆               another caller. Each native attempt uses the box’s own finite budget. Release a pin after
        //◆               observed exit and the Job after observed emptiness. Keep stalled work owned. A returned stop
        //◆               request is no exit observation. Only StopAcceptedEndsWait lets the wait end at StopAccepted.
        //◆               Each attempt's budget bounds submission and observation. A true stop answer for the exact Job
        //◆               is kept whenever it returns. It claims no timely acceptance, empty Job, observed exit or
        //◆               completed retirement, and the caller's own cut decides what that caller receives.
        //◆ BoundInference:
        //◆   From:       Retired
        //◆   Warrants:   All scope resources were observed ended and released, and no acquisition or cleanup of the
        //◆               scope acts.
        //◆ BoundInference:
        //◆   From:       Owed, Expired or Cancelled
        //◆   Warrants:   The answer lists established references still owned. Expired or Cancelled ends only the
        //◆               caller’s wait, elapsed first.
        //◆   LeavesOpen: Completed cleanup.
        RetireOwnedResult Retire(RetireOwnedRequest request, CancellationToken cancellation);

        //◆ ReleaseExitedPin [REQ-014, REQ-034]
        //◆ Duty:
        //◆   Actor:      The owned-process box
        //◆   Do:         Return the exact pin only after observing exit through that retained handle. Never kill,
        //◆               reopen, adopt or close scope admission. Apply elapsed before cancellation under the caller’s
        //◆               cut.
        //◆ BoundInference:
        //◆   From:       NoPin
        //◆   Warrants:   No matching pin here.
        //◆   LeavesOpen: Process exit or execution cleanup.
        //◆ BoundInference:
        //◆   From:       Owed
        //◆   Warrants:   The pin remains owned while exit, exclusive native use or release remains unestablished.
        ExitPinRelease ReleaseExited(ProcessRef process, MonotonicCut cut, CancellationToken cancellation);

        //◆ ObserveContainedMembers [REQ-015, REQ-014]
        //◆ Duty:
        //◆   Actor:      The owned-process box
        //◆   Do:         Pin only members of the scope’s own OwnedJob that are not already held. The same handle
        //◆               confirms membership and supplies start time. Admit in-time pins as ordinary exact members that
        //◆               ReadMembers lists. Classify the answer after the last native call, elapsed first. Keep late
        //◆               pins owned but unpublished until observed exit and release through Retire or ReleaseExited. An
        //◆               expired or cancelled observation stops neither Job nor members.
        //◆ Scope:
        //◆   Covers:     Membership of the scope’s own OwnedJob.
        //◆   Excludes:   Discovery by name, image, parent or caller-supplied PID, and any third process kind.
        ContainedMembersResult ObserveContainedMembers(OwnedScope scope, MonotonicCut cut, CancellationToken cancellation);
    }
}
