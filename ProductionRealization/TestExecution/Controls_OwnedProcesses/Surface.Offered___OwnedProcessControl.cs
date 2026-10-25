// ◆ Exact owned processes: launch, adopt, intervene and retire by pinned identity only.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_OwnedProcesses
{
    public interface IOwnedProcessControl
    {
        // [Constraint] LaunchOwnedProcess [REQ-014, REQ-034]: Start one process in an owned scope with inheritance
        //   disabled or only newly created stdio pipes, pinning its handle before reading its start identity; never
        //   leak runner handles or adopt by name.
        LaunchResult Launch(LaunchRequest request, CancellationToken cancellation);

        // [Constraint] RegisterOwnedProcess [REQ-014, REQ-015]: Adopt one exact process another library started, by PID
        //   plus expected start time; never adopt by name or nearby time. Each acquisition holds its own pin in its own
        //   scope: the same process may be held in two scopes, nothing is transferred between them, and operating or
        //   releasing one scope's pin never releases the other's (the owned-process unit's fact
        //   ReferenceClaims_StayInsideTheReferenceScope_ForTheSameProcessHeldInTwoScopes).
        RegisterResult Register(RegisterRequest request, CancellationToken cancellation);

        // [Constraint] InterveneOwnedProcess [REQ-014, REQ-021]: Stop or kill one exact owned process through its
        //   retained handle and report observed, failed or unknown; never reopen by PID.
        InterveneResult Intervene(InterveneRequest request, CancellationToken cancellation);

        // [Constraint] RetireOwnedProcesses [REQ-023, REQ-034]: Terminate every exact process of one scope, releasing
        //   its pin only after observed exit; Owed for any not observed to exit or acquisition/release still acting.
        //   Never claim cleanup from intent.
        RetireOwnedResult Retire(RetireOwnedRequest request, CancellationToken cancellation);

        // [Constraint] ReleaseExitedPin [REQ-014, REQ-034]: Passively return this exact owned process's pin only after
        //   its exit was observed through that retained handle. Never kill, reopen, adopt or close scope admission.
        //   NoPin establishes only no matching pin here, never process exit or execution cleanup. Owed retains
        //   ownership while observation, another native-use claim or release is unestablished; elapsed precedes
        //   cancellation under the caller's cut.
        ExitPinRelease ReleaseExited(ProcessRef process, MonotonicCut cut, CancellationToken cancellation);
    }
}
