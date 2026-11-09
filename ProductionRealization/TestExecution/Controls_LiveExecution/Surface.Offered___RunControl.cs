//◆ Scope:        Owns one live execution from original activation through observed foreground release.
//◆ Best-known arts: single lifecycle owner; one original deadline; exact-request idempotency.
//◇ Minimal sufficiency: two append courses replace write grants; no next-test wait for background media.
using System.Threading;


namespace Mega.TestExecution.Controls_LiveExecution
{
    public interface IRunControl
    {
        //◆ Precondition: Settle the runner's predecessor before acquiring this execution. An accepted activation cannot
        //◆               restart on another host.
        RunActivationAnswer Activate(RunActivationRequest request, IScriptStop stop, CancellationToken cancellation);
        //◆ Duty:
        //◆   Actor:      Run control.
        //◆   Do:         Freeze one authored meaning and cut. Retry those exact values and permit a native effect only
        //◆               on fresh issuance.
        LineAnswer Execute(ExecuteRequest request, CancellationToken cancellation);
        ObservationAnswer ObserveBoundary(BoundaryObservationRequest request, CancellationToken cancellation);
        //◆ Duty:
        //◆   Actor:      Run control.
        //◆   Do:         Receive End before other work. Decide normal End or timeout by reading elapsed time against
        //◆               the original execution cut first.
        EndAnswer End(EndRequest request, CancellationToken cancellation);
        //◇ Meaning:
        //◇   From:       Released.
        //◇   Warrants:   The handoff is bound and all foreground handles and native custody have actually closed.
        //◇   Excludes:   A terminal or any video standing alone establishes no release.
        ReleaseAnswer AwaitRelease(AwaitReleaseRequest request, CancellationToken cancellation);
        RunRetireAnswer Retire(RunRetireRequest request, CancellationToken cancellation);
    }
}
