//◆ Controls exact owned process identities through acquisition and retirement.
//◆ Best-known arts: capability security; exact resource ownership.
//◇ Minimal sufficiency: pinned identities only; no executable-name cleanup.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_OwnedProcesses
{
    public interface IOwnedProcessControl
    {
        //◆ LaunchOwnedProcess [REQ-014, REQ-034]: Start one process in an owned scope with inheritance
        //◆  disabled or only newly created stdio pipes, pinning its handle before reading its start identity; never
        //◆  leak runner handles or adopt by name. Containment is the request's explicit choice (ProcessContainment):
        //◆  OwnedJob creates the root inside the scope's one fresh owned Job before it runs, never uncontained.
        LaunchResult Launch(LaunchRequest request, CancellationToken cancellation);

        //◆ RegisterOwnedProcess [REQ-014, REQ-015]: Adopt one exact process another library started, by PID
        //◆  plus expected start time; never adopt by name or nearby time. Each acquisition holds its own pin in its own
        //◆  scope: the same process may be held in two scopes, nothing is transferred between them, and operating or
        //◆  releasing one scope's pin never releases the other's (the owned-process unit's fact
        //◆  ReferenceClaims_StayInsideTheReferenceScope_ForTheSameProcessHeldInTwoScopes).
        //◆ The caller supplies a previously established exact identity. AlreadyExited answers only that
        //◆  this identity is not running now: its exit was observed, no process has its pid, or its pid is held by a
        //◆  process with another start time, which is never adopted or acted on. It states no exit time, code or
        //◆  cause, no intervention, and nothing about any other process, Job or tree; Unavailable when that cannot be
        //◆  established (access denied included).
        RegisterResult Register(RegisterRequest request, CancellationToken cancellation);

        //◆ InterveneOwnedProcess [REQ-014, REQ-021]: Stop or kill one exact owned process through its
        //◆  retained handle and report observed, failed or unknown; never reopen by PID. Intervene itself
        //◆  never releases that handle: the caller still owes Retire or ReleaseExited for it.
        InterveneResult Intervene(InterveneRequest request, CancellationToken cancellation);

        //◆ RetireOwnedProcesses [REQ-023, REQ-034]: A valid request closes the scope's admission and makes
        //◆  one irrevocable, nonblocking cleanup request that this box owns from then on, whatever the caller's cut or
        //◆  token: every exact process of the scope, and its OwnedJob, is stopped without another call, a pin released
        //◆  only after its process was observed exited and the Job only after it was observed empty, each native
        //◆  attempt under this box's own finite cleanup budget. A stalled stop stays owned, and a returned stop request
        //◆  is never an observed exit. The caller's cut and token bound only its wait and its answer: Retired only once
        //◆  every resource of the scope was observed ended and released and no acquisition or cleanup of it acts, else
        //◆  Owed, or Expired / Cancelled (elapsed first), with the established references still owned. Never claim
        //◆  cleanup from intent.
        RetireOwnedResult Retire(RetireOwnedRequest request, CancellationToken cancellation);

        //◆ ReleaseExitedPin [REQ-014, REQ-034]: Passively return this exact owned process's pin only after
        //◆  its exit was observed through that retained handle. Never kill, reopen, adopt or close scope admission.
        //◆  NoPin establishes only no matching pin here, never process exit or execution cleanup. Owed retains
        //◆  ownership while observation, another native-use claim or release is unestablished; elapsed precedes
        //◆  cancellation under the caller's cut.
        ExitPinRelease ReleaseExited(ProcessRef process, MonotonicCut cut, CancellationToken cancellation);

        //◆ ObserveContainedMembers [REQ-015, REQ-014]: In `scope`'s own OwnedJob only, pin each member of
        //◆  that exact Job not yet held, through one handle that confirms membership of that Job and then gives its
        //◆  start time, and admit each such member to the scope as an ordinary exact member, which ReadMembers then
        //◆  lists with its existing meaning. Never discovers by name, image, parent pid or a caller-supplied pid; no
        //◆  third process kind. The answer is classified after its last native call, elapsed first. A member pinned
        //◆  after the cut ended or the caller withdrew is never admitted or published, but stays owned by this box
        //◆  until its exit is observed and its pin released (by the scope's Retire, or ReleaseExited for its exact
        //◆  identity); a lapsed or withdrawn observation never stops the Job or any member.
        ContainedMembersResult ObserveContainedMembers(OwnedScope scope, MonotonicCut cut, CancellationToken cancellation);
    }
}
