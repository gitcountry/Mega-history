//◆ Scope:        Controls exact owned process identities through acquisition and retirement.
//◆ Best-known arts: capability security; exact resource ownership.
//◇ Minimal sufficiency: pinned identities only; no executable-name cleanup.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_OwnedProcesses
{
    public interface IOwnedProcessControl
    {
        //◆ LaunchOwnedProcess [REQ-014, REQ-034]
        //◆ Duty:
        //◆   Actor:      The owned-process box
        //◆   Do:         Start one process in the requested scope with inheritance disabled or restricted to newly
        //◆               created stdio pipes. Retain its handle before reading its start identity. Never leak runner
        //◆               handles or adopt by name. Honor explicit ProcessContainment: for OwnedJob, create the root
        //◆               inside the scope’s one fresh Job before it runs, with no uncontained fallback.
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
        //◆ Meaning:
        //◆   From:       AlreadyExited
        //◆   Warrants:   The requested identity is not running now: its exit was observed, its PID is absent, or a
        //◆               different start time holds that PID. Leave that other process untouched.
        //◆   Excludes:   Exit time, code, cause, intervention, or any fact about another process, Job or tree.
        //◆ Meaning:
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
        //◆               request is no exit observation.
        //◆ Meaning:
        //◆   From:       Retired
        //◆   Warrants:   All scope resources were observed ended and released, and no acquisition or cleanup of the
        //◆               scope acts.
        //◆ Meaning:
        //◆   From:       Owed, Expired or Cancelled
        //◆   Warrants:   The answer lists established references still owned. Expired or Cancelled ends only the
        //◆               caller’s wait, elapsed first.
        //◆   Excludes:   Completed cleanup.
        RetireOwnedResult Retire(RetireOwnedRequest request, CancellationToken cancellation);

        //◆ ReleaseExitedPin [REQ-014, REQ-034]
        //◆ Duty:
        //◆   Actor:      The owned-process box
        //◆   Do:         Return the exact pin only after observing exit through that retained handle. Never kill,
        //◆               reopen, adopt or close scope admission. Apply elapsed before cancellation under the caller’s
        //◆               cut.
        //◆ Meaning:
        //◆   From:       NoPin
        //◆   Warrants:   No matching pin here.
        //◆   Excludes:   Process exit or execution cleanup.
        //◆ Meaning:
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
        //◆   Owns:       Membership of the scope’s own OwnedJob.
        //◆   Excludes:   Discovery by name, image, parent or caller-supplied PID, and any third process kind.
        ContainedMembersResult ObserveContainedMembers(OwnedScope scope, MonotonicCut cut, CancellationToken cancellation);
    }
}
